using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Newtonsoft.Json;

namespace PeonsPeasants.Vendors
{
    // THE SERVER'S SHOPS. Each vendor (a town NPC whose role keeps a shop) has a shelf: how many of each item it has, and a purse for buying from
    // players (its own trade's goods, at the table's buy-back share of the price). A shelf fills to the table's stock and the purse to "Vendor Purse"
    // at the first visit of each game day (restockGameDays). What a shop sells stops at its town's tier, and its prices are the table's times the
    // "Vendor Price Scale" setting (1 by default). The shelves live in a file beside the world, <world>.peonspeasants-shops.json, saved with the world.
    //
    // A deal is checked line by line against the shelf as it is NOW: the item is on sale here, the shelf holds enough, the price is the one the
    // player was shown, the vendor buys what is offered and its purse covers it. Only then does the shelf change and the answer say yes; the
    // player's machine changes its own bag after that (VendorClient). The player's coins are the player's machine's to check: Valheim keeps a
    // player's inventory on the player's machine.
    internal static class VendorServer
    {
        private sealed class Shelf
        {
            public int day = int.MinValue;
            public int purse;
            public Dictionary<string, int> stock = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        private sealed class ShelvesFile
        {
            public int format = 1;
            public string world = "";
            public Dictionary<string, Shelf> shelves = new Dictionary<string, Shelf>(StringComparer.Ordinal);
        }

        private const int MaxCount = 9999;
        private static ShelvesFile s_state;
        private static string s_path;
        private static bool s_dirty, s_readOnly;
        private static readonly Dictionary<long, float> s_lastAsk = new Dictionary<long, float>();

        private static bool IsServer => ZNet.instance != null && ZNet.instance.IsServer();

        // ---- the requests ----------------------------------------------------------------------------------------------------------------

        internal static void RPC_Open(long sender, ZPackage pkg)
        {
            if (!IsServer) return;
            try
            {
                string id = pkg.ReadString();
                if (TooSoon(sender)) return;
                ShopShelf shelf = BuildShelf(id, out string why);
                var answer = new ShopAnswer { Nonce = 0, Reason = shelf == null ? why : "", Shelf = shelf };
                if (shelf == null)
                {
                    Send(sender, VendorNet.AnswerRpc, answer.Pack());
                    return;
                }
                Send(sender, VendorNet.ShelfRpc, shelf.Pack());
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[vendors] a shop request from {sender} failed: {e.Message}");
            }
        }

        internal static void RPC_Deal(long sender, ZPackage pkg)
        {
            if (!IsServer) return;
            try
            {
                ShopDeal deal = ShopDeal.Read(pkg);
                if (deal == null) return;
                if (TooSoon(sender)) return;
                ShopAnswer answer = Settle(deal);
                if (PeonsConfig.VendorDiagnostics.Value)
                    Plugin.Log.LogInfo($"[vendors] deal #{deal.Nonce} at {deal.NpcId} from {sender}: " +
                                       (answer.Ok ? $"yes, {deal.Buy.Count} bought, {deal.Sell.Count} sold, coins {answer.CoinsDelta:+#;-#;0}" : "no: " + answer.Reason));
                Send(sender, VendorNet.AnswerRpc, answer.Pack());
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[vendors] a deal from {sender} failed: {e.Message}");
            }
        }

        // ten requests a second per player at most: the rest are dropped without an answer
        private static bool TooSoon(long sender)
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (s_lastAsk.TryGetValue(sender, out float last) && now - last < 0.1f) return true;
            s_lastAsk[sender] = now;
            return false;
        }

        private static void Send(long target, string rpc, ZPackage pkg)
        {
            if (ZRoutedRpc.instance != null) ZRoutedRpc.instance.InvokeRoutedRPC(target, rpc, pkg);
        }

        // ---- the shelf ---------------------------------------------------------------------------------------------------------------------

        private static int Price(VendorRow r) => Math.Max(1, (int)Math.Round(r.price * Math.Max(0.01f, PeonsConfig.VendorPriceScale.Value)));

        private static int Pays(VendorRow r)
        {
            float back = VendorTable.Current != null ? VendorTable.Current.buyBack : 0.5f;
            return back <= 0f ? 0 : Math.Max(1, (int)Math.Floor(Price(r) * back));
        }

        private static double DayLength => EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 60 ? EnvMan.instance.m_dayLengthSec : 1800.0;

        private static int Today => (int)Math.Floor(ZNet.instance.GetTimeSeconds() / DayLength);

        // the vendor's NPC entry and its stock rows, or why not
        private static bool Find(string id, out NpcRef npc, out List<VendorRow> rows, out string why)
        {
            rows = null;
            why = VendorNet.NoShop;
            npc = null;
            if (!PeonsConfig.Vendors.Value) { why = VendorNet.Off; return false; }
            if (string.IsNullOrEmpty(id) || !PeonsNpcs.TryGet(id, out npc) || !VendorTable.HasShop(npc.Role)) return false;
            rows = VendorTable.Stock(npc.Role);
            return rows.Count > 0;
        }

        private static Shelf ShelfFor(string id, List<VendorRow> rows)
        {
            EnsureLoaded();
            if (!s_state.shelves.TryGetValue(id, out Shelf s) || s == null)
            {
                s = new Shelf();
                s_state.shelves[id] = s;
            }
            int every = Math.Max(1, VendorTable.Current != null ? VendorTable.Current.restockGameDays : 1);
            int today = Today;
            if (s.day == int.MinValue || today - s.day >= every || today < s.day)
            {
                s.day = today;
                s.purse = Math.Max(0, PeonsConfig.VendorPurse.Value);
                s.stock.Clear();
                foreach (VendorRow r in rows) s.stock[r.prefab] = Math.Max(0, r.stock);
                s_dirty = true;
            }
            return s;
        }

        private static bool Known(string prefab) => ObjectDB.instance != null && ObjectDB.instance.GetItemPrefab(prefab) != null;

        private static ShopShelf BuildShelf(string id, out string why)
        {
            if (!Find(id, out NpcRef npc, out List<VendorRow> rows, out why)) return null;
            Shelf s = ShelfFor(id, rows);
            int townTier = VendorTable.TownTier(npc.Town);
            int every = Math.Max(1, VendorTable.Current.restockGameDays);
            double next = (s.day + every) * DayLength - ZNet.instance.GetTimeSeconds();
            var shelf = new ShopShelf
            {
                NpcId = id, Title = npc.DisplayName, Tier = VendorTable.TierName(townTier), Purse = s.purse, RestockInSeconds = Math.Max(0.0, next),
            };
            foreach (VendorRow r in rows)
            {
                if (!Known(r.prefab)) continue;
                bool onSale = VendorTable.TierIndex(r.tier) <= townTier;
                shelf.Lines.Add(new ShelfLine
                {
                    Prefab = r.prefab, Price = onSale ? Price(r) : 0, Stock = onSale && s.stock.TryGetValue(r.prefab, out int n) ? n : 0, Pays = Pays(r),
                });
            }
            return shelf;
        }

        private static ShopAnswer Settle(ShopDeal d)
        {
            var answer = new ShopAnswer { Nonce = d.Nonce, Buy = d.Buy, Sell = d.Sell };
            if (!Find(d.NpcId, out NpcRef npc, out List<VendorRow> rows, out string why))
            {
                answer.Reason = why;
                return answer;
            }
            Shelf s = ShelfFor(d.NpcId, rows);
            int townTier = VendorTable.TownTier(npc.Town);
            var byPrefab = new Dictionary<string, VendorRow>(StringComparer.Ordinal);
            foreach (VendorRow r in rows) byPrefab[r.prefab] = r;

            string refuse = null;
            if (d.Buy.Count + d.Sell.Count == 0) refuse = VendorNet.BadDeal;
            var wanted = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (DealLine l in d.Buy)
            {
                if (refuse != null) break;
                if (l == null || l.Count < 1 || l.Count > MaxCount || !byPrefab.TryGetValue(l.Prefab ?? "", out VendorRow r) || !Known(r.prefab)) { refuse = VendorNet.BadDeal; break; }
                if (VendorTable.TierIndex(r.tier) > townTier) { refuse = VendorNet.NotSold; break; }
                if (l.Unit != Price(r)) { refuse = VendorNet.PriceMoved; break; }
                wanted[r.prefab] = (wanted.TryGetValue(r.prefab, out int had) ? had : 0) + l.Count;
                if (!s.stock.TryGetValue(r.prefab, out int have) || have < wanted[r.prefab]) refuse = VendorNet.SoldOut;
            }
            long pay = 0;
            foreach (DealLine l in d.Sell)
            {
                if (refuse != null) break;
                if (l == null || l.Count < 1 || l.Count > MaxCount || !byPrefab.TryGetValue(l.Prefab ?? "", out VendorRow r)) { refuse = VendorNet.NotBought; break; }
                int pays = Pays(r);
                if (pays <= 0) { refuse = VendorNet.NotBought; break; }
                if (l.Unit != pays) { refuse = VendorNet.PriceMoved; break; }
                pay += (long)l.Count * pays;
            }
            if (refuse == null && pay > s.purse) refuse = VendorNet.PurseEmpty;
            if (refuse != null)
            {
                answer.Reason = refuse;
                answer.Shelf = BuildShelf(d.NpcId, out _);
                return answer;
            }
            long cost = 0;
            foreach (DealLine l in d.Buy)
            {
                s.stock[l.Prefab] -= l.Count;
                cost += (long)l.Count * l.Unit;
            }
            s.purse -= (int)pay;
            s_dirty = true;
            answer.CoinsDelta = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, pay - cost));
            answer.Shelf = BuildShelf(d.NpcId, out _);
            return answer;
        }

        // ---- the file beside the world -------------------------------------------------------------------------------------------------------

        private static void EnsureLoaded()
        {
            if (s_state != null) return;
            s_state = new ShelvesFile();
            s_readOnly = false;
            try
            {
                World world = ZNet.instance != null ? ZNet.instance.GetWorld() : null;
                if (world == null) { s_readOnly = true; return; }
                s_state.world = world.m_name;
                s_path = Path.Combine(SaveSystem.GetWorldsSaveRootPath(world.m_fileSource), world.m_name + ".peonspeasants-shops.json");
                if (File.Exists(s_path))
                {
                    ShelvesFile f = JsonConvert.DeserializeObject<ShelvesFile>(File.ReadAllText(s_path));
                    if (f != null && f.shelves != null)
                    {
                        s_state = f;
                        s_state.shelves = new Dictionary<string, Shelf>(f.shelves, StringComparer.Ordinal);
                    }
                }
                Plugin.Log.LogInfo($"[vendors] the shops of world {world.m_name}: {s_state.shelves.Count} shelves from {s_path}");
            }
            catch (Exception e)
            {
                // a file we cannot read is never written over: the shops run from fresh shelves and save nothing this session
                s_readOnly = true;
                Plugin.Log.LogError($"[vendors] {s_path} could not be read ({e.Message}): the shops start fresh and nothing is saved this session");
            }
        }

        internal static void Save(string why)
        {
            if (s_state == null || !s_dirty || s_readOnly || string.IsNullOrEmpty(s_path)) return;
            try
            {
                string tmp = s_path + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(s_state, Formatting.Indented));
                if (File.Exists(s_path)) File.Replace(tmp, s_path, null);
                else File.Move(tmp, s_path);
                s_dirty = false;
                if (PeonsConfig.VendorDiagnostics.Value) Plugin.Log.LogInfo($"[vendors] saved {s_state.shelves.Count} shelves ({why})");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[vendors] could not save {s_path}: {e.Message}");
            }
        }

        internal static void Stop()
        {
            Save("the world closed");
            s_state = null;
            s_path = null;
            s_dirty = false;
            s_lastAsk.Clear();
        }

        // the world's own save writes the shelves too, and a world session's end saves and lets go
        [HarmonyPatch(typeof(ZNet), nameof(ZNet.Save))]
        internal static class SavePatch
        {
            private static void Postfix()
            {
                try { if (IsServer) Save("world save"); }
                catch (Exception e) { Plugin.Log.LogError($"[vendors] saving with the world failed: {e.Message}"); }
            }
        }

        [HarmonyPatch(typeof(ZNet), nameof(ZNet.Shutdown))]
        internal static class ShutdownPatch
        {
            private static void Postfix()
            {
                try { Stop(); }
                catch (Exception e) { Plugin.Log.LogError($"[vendors] closing the shops failed: {e.Message}"); }
            }
        }

        /// <summary>For the console and tests: a vendor's shelf as the server sees it.</summary>
        internal static string Describe(string id)
        {
            if (!IsServer) return "not the server";
            ShopShelf s = BuildShelf(id, out string why);
            if (s == null) return $"{id}: no shop ({why})";
            int forSale = 0;
            foreach (ShelfLine l in s.Lines) if (l.Price > 0) forSale++;
            return $"{id} ({s.Title}): tier {s.Tier}, {forSale} of {s.Lines.Count} items for sale, purse {s.Purse}, restock in {s.RestockInSeconds:0} s";
        }
    }
}
