using System;
using System.Collections.Generic;

namespace PeonsPeasants.Npcs
{
    // WHAT AN NPC DOES AT ITS POST, BY ITS TRADE. Pure rules, shared with the off-game harness (Tests/ links this file): no Unity here.
    //
    // The bundle has one work loop per body, so on its own the loop would follow the LOOK: cooks and waiters in the saw look would saw, every man in the
    // tool look would hoe and every woman fish. So the trade decides: carpenters, shipwrights and bowyers saw; blacksmiths, weaponsmiths and armorers
    // hammer; fishermen fish; farmers hoe; cooks, butchers, waiters and tavern staff wipe their counter; the few left over take the nearest fit (animal
    // trainers sweep, harbor masters and artists write). Every other trade does the work of its look, which fits it already (the commoners sweep, the
    // robed trades read and write, the smiths hammer, the criers ring, the hirelings check their swords, the nobles swagger). The look still comes from
    // the NPC file (BodyChoice), so the variety stays.
    //
    // A loop made on one body plays on another: every body is a Humanoid rig, and a Humanoid clip is retargeted through the wearer's own Humanoid rig (as the
    // shared "h." clips are). The clip is taken from the body of the NPC's own sex where one has it (a woman saws with apron_f_b's take, a man with
    // apron_m_b's); fishing was made on a woman only and hoeing on a man only, so both sexes use that one. The tool follows the loop (PropChoice.ForLoop).
    internal static class WorkChoice
    {
        /// <summary>Each body's own work loop, by its base asset (an alternate "_b" look has its own entry where its loop differs).</summary>
        internal static readonly Dictionary<string, string> LoopOfAsset = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "smith_m", "hammer" }, { "smith_f", "hammer" },
            { "apron_m", "wipe" }, { "apron_f", "wipe" },
            { "apron_m_b", "saw" }, { "apron_f_b", "saw" },
            { "tool_m", "hoe" }, { "tool_f", "fish" },
            { "commoner_m", "sweep" }, { "commoner_f", "sweep" }, { "commoner_m_b", "sweep" }, { "commoner_f_b", "sweep" },
            { "crier_m", "cry_news" }, { "crier_f", "cry_news" },
            { "hireling_m", "weapon_check" }, { "hireling_f", "weapon_check" }, { "hireling_m_b", "weapon_check" },
            { "noble_m", "swagger" }, { "noble_f", "swagger" },
            { "robe_m", "read_book" }, { "robe_f", "read_book" }, { "robe_m_b", "write" },
        };

        /// <summary>The trades (role names, as the NPC table has them) whose work is not the work of the look they wear.</summary>
        internal static readonly Dictionary<string, string> TradeLoops = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Carpenter", "saw" }, { "Shipwright", "saw" }, { "Bowyer", "saw" },
            { "Blacksmith", "hammer" }, { "BlacksmithGuildmaster", "hammer" }, { "Weaponsmith", "hammer" }, { "Armorer", "hammer" },
            { "Fisherman", "fish" },
            { "Farmer", "hoe" },
            { "Cook", "wipe" }, { "Butcher", "wipe" }, { "Waiter", "wipe" }, { "Barkeeper", "wipe" }, { "TavernKeeper", "wipe" },
            { "AnimalTrainer", "sweep" },
            { "HarborMaster", "write" }, { "Artist", "write" },
        };

        /// <summary>Whose clip plays a loop: the man's body and the woman's (the same body when the loop was made on one only).</summary>
        internal static readonly Dictionary<string, KeyValuePair<string, string>> LoopSource = new Dictionary<string, KeyValuePair<string, string>>(StringComparer.Ordinal)
        {
            { "hammer", Pair("smith_m", "smith_f") },
            { "saw", Pair("apron_m_b", "apron_f_b") },
            { "wipe", Pair("apron_m", "apron_f") },
            { "fish", Pair("tool_f", "tool_f") },
            { "hoe", Pair("tool_m", "tool_m") },
            { "sweep", Pair("commoner_m", "commoner_f") },
            { "cry_news", Pair("crier_m", "crier_f") },
            { "weapon_check", Pair("hireling_m", "hireling_f") },
            { "swagger", Pair("noble_m", "noble_f") },
            { "read_book", Pair("robe_m", "robe_f") },
            { "write", Pair("robe_m_b", "robe_m_b") },
        };

        private static KeyValuePair<string, string> Pair(string man, string woman) => new KeyValuePair<string, string>(man, woman);

        /// <summary>The work loop of a body (null for one that has none here).</summary>
        internal static string LoopOf(string asset) => asset != null && LoopOfAsset.TryGetValue(asset, out string loop) ? loop : null;

        /// <summary>The loop an NPC works at its post: its trade's, else its look's. Null for a body this does not cover.</summary>
        internal static string LoopFor(string role, string asset)
        {
            string own = LoopOf(asset);
            if (own == null) return null;
            return role != null && TradeLoops.TryGetValue(role, out string trade) ? trade : own;
        }

        /// <summary>A woman's body: "apron_f", "apron_f_b", "tool_f".</summary>
        internal static bool IsFemale(string asset) =>
            asset != null && (asset.EndsWith("_f", StringComparison.Ordinal) || asset.IndexOf("_f_", StringComparison.Ordinal) >= 0);

        /// <summary>
        /// The body whose "Work" clip this NPC plays: its own when its trade does its look's work; else the loop's body of the NPC's sex, else of
        /// the other sex, as long as the bundle has that clip (hasWork); else its own (a bundle without the clip: the old behaviour).
        /// </summary>
        internal static string ClipAsset(string role, string asset, Func<string, bool> hasWork)
        {
            string loop = LoopFor(role, asset);
            if (loop == null || loop == LoopOf(asset) || !LoopSource.TryGetValue(loop, out KeyValuePair<string, string> source)) return asset;
            string mine = IsFemale(asset) ? source.Value : source.Key, other = IsFemale(asset) ? source.Key : source.Value;
            if (hasWork == null || hasWork(mine)) return mine;
            if (hasWork(other)) return other;
            return asset;
        }
    }
}
