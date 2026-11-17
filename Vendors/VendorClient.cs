using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PeonsPeasants.Vendors
{
    // The player's side of the store: asking for a shelf, sending a deal, and changing the player's own bag once the server has said yes.
    // Selling takes only plain items: not equipped, not upgraded (a vendor pays the plain price, and a player's worn or upgraded sword is never
    // sold by accident). Bought goods go in by whole stacks, after a check that the bag has room for all of them.
    internal static class VendorClient
    {
        internal const string CoinsPrefab = "Coins";
        private static int s_nonce;

        /// <summary>The last shelf and answer that arrived (for the logs and tests).</summary>
        internal static ShopShelf LastShelf { get; private set; }
        internal static ShopAnswer LastAnswer { get; private set; }

        // ---- the exchange ----------------------------------------------------------------------------------------------------------------

        internal static void AskShelf(string npcId)
        {
            if (ZRoutedRpc.instance == null) return;
            var p = new ZPackage();
            p.Write(npcId);
            ZRoutedRpc.instance.InvokeRoutedRPC(VendorNet.OpenRpc, p);   // to the server
        }

        /// <summary>
        /// Sends a deal; <paramref name="sending"/> hears its nonce BEFORE it goes. On a host or in single player the server is this process and
        /// answers inside the send (ZRoutedRpc hands a message for itself straight to its handler), so whoever waits for the answer must know the
        /// nonce before the call, not after it (else the answer comes, is not recognised, and the bag never changes).
        /// </summary>
        internal static int SendDeal(ShopDeal d, Action<int> sending)
        {
            d.Nonce = ++s_nonce;
            sending?.Invoke(d.Nonce);
            ZRoutedRpc.instance?.InvokeRoutedRPC(VendorNet.DealRpc, d.Pack());
            return d.Nonce;
        }

        internal static void RPC_Shelf(long sender, ZPackage pkg)
        {
            try
            {
                ShopShelf s = ShopShelf.Read(pkg);
                if (s == null) return;
                LastShelf = s;
                VendorWindow.OnShelf(s);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[vendors] a shelf from the server could not be read: {e.Message}");
            }
        }

        internal static void RPC_Answer(long sender, ZPackage pkg)
        {
            try
            {
                ShopAnswer a = ShopAnswer.Read(pkg);
                if (a == null) return;
                LastAnswer = a;
                if (a.Shelf != null) LastShelf = a.Shelf;
                VendorWindow.OnAnswer(a);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[vendors] an answer from the server could not be read: {e.Message}");
            }
        }

        // ---- the bag ---------------------------------------------------------------------------------------------------------------------

        internal static GameObject Prefab(string name) => ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(name) : null;

        internal static ItemDrop.ItemData Data(string name)
        {
            GameObject go = Prefab(name);
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            return d != null ? d.m_itemData : null;
        }

        // the inventory and every carried backpack (PackReach): goods and coins in a backpack sell and pay like any others
        private static IEnumerable<KeyValuePair<PackReach.Bag, ItemDrop.ItemData>> Plain(Inventory inv, string prefab) =>
            PackReach.Items(inv).Where(kv => kv.Value.m_dropPrefab != null && kv.Value.m_dropPrefab.name == prefab && kv.Value.m_quality <= 1 && !kv.Value.m_equipped);

        /// <summary>How many plain (unequipped, unupgraded) items of a prefab the bag and its backpacks hold.</summary>
        internal static int Count(Inventory inv, string prefab) => inv == null ? 0 : Plain(inv, prefab).Sum(kv => kv.Value.m_stack);

        internal static bool Remove(Inventory inv, string prefab, long count)
        {
            foreach (KeyValuePair<PackReach.Bag, ItemDrop.ItemData> kv in Plain(inv, prefab).ToList())
            {
                if (count <= 0) break;
                int n = (int)Math.Min(count, kv.Value.m_stack);
                if (PackReach.Remove(kv.Key, kv.Value, n)) count -= n;
            }
            return count <= 0;
        }

        private static bool Add(Inventory inv, GameObject prefab, int count)
        {
            ItemDrop.ItemData d = prefab.GetComponent<ItemDrop>().m_itemData;
            int max = Math.Max(1, d.m_shared.m_maxStackSize);
            while (count > 0)
            {
                int n = Math.Min(count, max);
                if (!inv.AddItem(prefab, n)) return false;
                count -= n;
            }
            return true;
        }

        /// <summary>
        /// Whether the bag can take this deal: the goods and coins it gives are there, and the goods and coins it gets fit. Null for yes, else the
        /// refusal word (the window says it in the vendor's words). Counted as the bag is before the deal, so it is a little strict: goods that
        /// leave do not make room for goods that come.
        /// </summary>
        internal static string CanApply(Inventory inv, IList<DealLine> buy, IList<DealLine> sell, long coinsDelta)
        {
            if (inv == null) return "no_bag";
            foreach (DealLine l in sell)
                if (Count(inv, l.Prefab) < l.Count) return "missing_goods";
            if (coinsDelta < 0 && Count(inv, CoinsPrefab) < -coinsDelta) return "short_of_coins";
            int slots = inv.GetEmptySlots();
            var coming = new List<(string prefab, long count)>();
            foreach (DealLine l in buy) coming.Add((l.Prefab, l.Count));
            if (coinsDelta > 0) coming.Add((CoinsPrefab, coinsDelta));
            foreach ((string prefab, long count) in coming)
            {
                ItemDrop.ItemData d = Data(prefab);
                if (d == null) return "unknown_item";
                long left = count - inv.FindFreeStackSpace(d.m_shared.m_name, Game.m_worldLevel);
                if (left <= 0) continue;
                long max = Math.Max(1, d.m_shared.m_maxStackSize);
                slots -= (int)((left + max - 1) / max);
                if (slots < 0) return "bag_full";
            }
            return null;
        }

        /// <summary>The server said yes: the goods and coins given leave the bag, the goods and coins got go in.</summary>
        internal static bool Apply(Inventory inv, ShopAnswer a)
        {
            bool ok = true;
            foreach (DealLine l in a.Sell) ok &= Remove(inv, l.Prefab, l.Count);
            if (a.CoinsDelta < 0) ok &= Remove(inv, CoinsPrefab, -a.CoinsDelta);
            foreach (DealLine l in a.Buy)
            {
                GameObject go = Prefab(l.Prefab);
                ok &= go != null && Add(inv, go, l.Count);
            }
            if (a.CoinsDelta > 0)
            {
                GameObject coins = Prefab(CoinsPrefab);
                ok &= coins != null && Add(inv, coins, a.CoinsDelta);
            }
            if (!ok) Plugin.Log.LogWarning($"[vendors] deal #{a.Nonce}: the bag did not take all of it (it changed after the check)");
            return ok;
        }
    }
}
