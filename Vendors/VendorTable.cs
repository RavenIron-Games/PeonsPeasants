using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace PeonsPeasants.Vendors
{
    // THE VENDOR TABLE: peonspeasants-vendors.json beside the DLL (tools/build_vendors.py builds it from the pack's own item catalogue), so each vendor
    // sells only its own trade's goods: the oven's dishes are the baker's and raw meat is the butcher's. Each role that keeps a shop names the stock
    // lists it sells; a row is an item, its price in coins, how many a vendor has after a restock and the progression tier it belongs to. The optional
    // "towns" map names the highest tier a town's shops sell (town id -> tier; a town it does not name sells up to the default, the Black Forest), so
    // travel opens the shops, not bosses. The server reads it for the stock and the prices; every machine reads it to know which townsfolk keep a shop.
    // An admin may edit it: a prefab the game does not know is skipped.
    // filled by Newtonsoft from the file, never by our code (CS0649 off for these two)
#pragma warning disable CS0649
    internal sealed class VendorRow
    {
        public string prefab = "";
        public string name = "";
        public int price;
        public int stock;
        public string tier = "Unrestricted";
    }

    internal sealed class VendorFile
    {
        public int format;
        public float buyBack = 0.5f;
        public int restockGameDays = 1;
        public int purse = 1000;
        public Dictionary<string, List<string>> roles = new Dictionary<string, List<string>>();
        public Dictionary<string, string> towns = new Dictionary<string, string>();
        public Dictionary<string, List<VendorRow>> lists = new Dictionary<string, List<VendorRow>>();
    }
#pragma warning restore CS0649

    internal static class VendorTable
    {
        internal const string FileName = "peonspeasants-vendors.json";
        // the progression ladder the table's tiers come from (the biomes in order; Wonderland's progression_tiers.json uses the same names)
        internal static readonly string[] Tiers = { "Meadows", "BlackForest", "Swamp", "Mountain", "Plains", "Mistlands", "Ashlands", "DeepNorth" };
        private const int DefaultTownTier = 1;   // Black Forest: a town the table does not name sells what the starting towns sell

        private static VendorFile s_file;
        private static bool s_tried;
        private static readonly Dictionary<string, List<VendorRow>> s_byRole = new Dictionary<string, List<VendorRow>>(StringComparer.Ordinal);

        internal static VendorFile Current
        {
            get
            {
                if (!s_tried) Load();
                return s_file;
            }
        }

        internal static string PathOnDisk => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? "", FileName);

        internal static void Load()
        {
            s_tried = true;
            s_byRole.Clear();
            s_file = null;
            string path = PathOnDisk;
            try
            {
                if (!File.Exists(path))
                {
                    Plugin.Log.LogWarning($"[vendors] {path} is missing: the townsfolk keep no shops");
                    return;
                }
                VendorFile f = JsonConvert.DeserializeObject<VendorFile>(File.ReadAllText(path));
                if (f == null || f.roles == null || f.lists == null)
                {
                    Plugin.Log.LogWarning($"[vendors] {path} holds no roles or lists: the townsfolk keep no shops");
                    return;
                }
                f.towns = f.towns ?? new Dictionary<string, string>();
                s_file = f;
                int rows = 0;
                foreach (List<VendorRow> l in f.lists.Values) rows += l != null ? l.Count : 0;
                Plugin.Log.LogInfo($"[vendors] {FileName}: {f.roles.Count} trades keep a shop, {f.lists.Count} stock lists, {rows} rows, {f.towns.Count} towns' tiers; " +
                                   $"buy-back {f.buyBack:0.##}, restock every {f.restockGameDays} game day(s), purse {f.purse}");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[vendors] {path} could not be read: {e.Message}");
            }
        }

        internal static bool HasShop(string role) => role != null && Current != null && Current.roles.ContainsKey(role);

        /// <summary>Every row a role sells: its lists joined in order; an item in two lists counts once, at its first price.</summary>
        internal static List<VendorRow> Stock(string role)
        {
            if (role == null || Current == null) return new List<VendorRow>();
            if (s_byRole.TryGetValue(role, out List<VendorRow> had)) return had;
            var rows = new List<VendorRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (Current.roles.TryGetValue(role, out List<string> lists) && lists != null)
                foreach (string name in lists)
                    if (name != null && Current.lists.TryGetValue(name, out List<VendorRow> list) && list != null)
                        foreach (VendorRow r in list)
                            if (r != null && !string.IsNullOrEmpty(r.prefab) && seen.Add(r.prefab)) rows.Add(r);
            s_byRole[role] = rows;
            return rows;
        }

        /// <summary>A row's tier on Wonderland's ladder: -1 for Unrestricted (always on sale), int.MaxValue for a name the ladder does not know.</summary>
        internal static int TierIndex(string tier)
        {
            if (string.IsNullOrEmpty(tier) || tier == "Unrestricted") return -1;
            int i = Array.IndexOf(Tiers, tier);
            return i >= 0 ? i : int.MaxValue;
        }

        /// <summary>The highest tier a town's shops sell (V1, "by town").</summary>
        internal static int TownTier(string town)
        {
            if (town != null && Current != null && Current.towns.TryGetValue(town, out string t))
            {
                int i = Array.IndexOf(Tiers, t);
                if (i >= 0) return i;
            }
            return DefaultTownTier;
        }

        internal static string TierName(int i) => i >= 0 && i < Tiers.Length ? Tiers[i] : "";
    }
}
