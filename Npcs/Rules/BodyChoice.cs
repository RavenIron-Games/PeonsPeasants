using System;
using System.Collections.Generic;
using System.Text;

namespace PeonsPeasants.Npcs
{
    // WHICH BODY AN NPC WEARS. Pure rules, shared with the off-game harness (Tests/ links this file): no Unity here.
    //
    // The NPC file gives every NPC a body KEY (its PeonsPeasants_Body: 8 kits x 2 sexes). Each key has a base body in the body bundle carried inside
    // the DLL (MeshyBodies); six keys also have an ALTERNATE look, a second body of the same kind, so that two dozen shopkeepers of one key do not all
    // look the same. About half of the NPCs wearing such a key get the alternate, chosen STABLY per NPC: from the NPC's own id (the
    // PeonsPeasants_NpcId in its ZDO, "harbourtown.jeweler.2"), so the same NPC has the same look on every load and on every client, whichever
    // machine draws it. The hash is spelt out here (FNV-1a over the id's UTF-8 bytes, then a murmur finish) because string.GetHashCode differs
    // between runtimes and processes. Every asset named here is one of the bundle's 22 bodies; a key the table does not know keeps the placeholder.
    internal static class BodyChoice
    {
        /// <summary>The body key -> the base body's asset in the bundle (each named after its key).</summary>
        internal static readonly Dictionary<string, string> Assets = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "commoner_m", "commoner_m" }, { "commoner_f", "commoner_f" },
            { "apron_m", "apron_m" }, { "apron_f", "apron_f" },
            { "robe_m", "robe_m" }, { "robe_f", "robe_f" },
            { "hireling_m", "hireling_m" }, { "hireling_f", "hireling_f" },
            { "tool_m", "tool_m" }, { "tool_f", "tool_f" },
            { "noble_m", "noble_m" }, { "noble_f", "noble_f" },
            { "smith_m", "smith_m" }, { "smith_f", "smith_f" },
            { "crier_m", "crier_m" }, { "crier_f", "crier_f" },
        };

        /// <summary>The body key -> its alternate look's asset (the six most-worn keys).</summary>
        internal static readonly Dictionary<string, string> Alternates = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "commoner_m", "commoner_m_b" }, { "commoner_f", "commoner_f_b" },
            { "apron_f", "apron_f_b" }, { "apron_m", "apron_m_b" },
            { "robe_m", "robe_m_b" }, { "hireling_m", "hireling_m_b" },
        };

        internal static bool Handles(string bodyKey) => bodyKey != null && Assets.ContainsKey(bodyKey);

        /// <summary>A stable 32-bit hash of an NPC id: the same on every runtime, process and machine.</summary>
        internal static uint Hash(string id)
        {
            uint h = 2166136261u;
            foreach (byte b in Encoding.UTF8.GetBytes(id ?? ""))
            {
                h ^= b;
                h *= 16777619u;
            }
            h ^= h >> 16; h *= 0x85ebca6bu; h ^= h >> 13; h *= 0xc2b2ae35u; h ^= h >> 16;   // murmur3's finish: every bit of the result is as good as any
            return h;
        }

        /// <summary>Whether this NPC wears the alternate look of its key (when the key has one): about half do, the same ones every time.</summary>
        internal static bool WearsAlternate(string npcId) => !string.IsNullOrEmpty(npcId) && (Hash(npcId) & 1u) == 1u;

        /// <summary>
        /// The asset an NPC wears: the alternate for the half the id picks, else the base. `has` says whether the bundle holds a body (an alternate that is
        /// not in the bundle, or a base that is not, falls back to the other; null when neither is there).
        /// </summary>
        internal static string Choose(string bodyKey, string npcId, Func<string, bool> has)
        {
            if (!Assets.TryGetValue(bodyKey ?? "", out string baseAsset)) return null;
            bool baseThere = has == null || has(baseAsset);
            if (Alternates.TryGetValue(bodyKey, out string alt))
            {
                bool altThere = has == null || has(alt);
                if (altThere && (WearsAlternate(npcId) || !baseThere)) return alt;
            }
            return baseThere ? baseAsset : null;
        }
    }
}
