using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PeonsPeasants.Npcs
{
    // WHAT PEONS & PEASANTS TELLS A QUEST MOD ABOUT ITS PEOPLE: the rules, with no Unity in them (the off-game harness compiles this file as it is).
    //
    // The quest mod (QuestyMcTreasureface) has one public door, QuestMod.QuestingQuestAPI, and calls nobody: Peons & Peasants finds it and plugs
    // itself in (Npcs/QuestLink.cs). On the server it hands over who its townsfolk are and where each stands; these two rules are that hand-over.
    internal struct GiverRow
    {
        internal string Id, Role, Town, Name;
        internal float X, Y, Z;
    }

    internal static class QuestLinkRules
    {
        /// <summary>The quest mod's plugin id and the type behind its door. Both are permanent on its side from its first release.</summary>
        internal const string PluginId = "wubarrk.questymctreasureface";
        internal const string TypeName = "QuestMod.QuestingQuestAPI";

        /// <summary>The contract this build was written against (QUESTINGQUEST-API.contract.txt, ApiVersion 1).</summary>
        internal const int ApiVersion = 1;

        /// <summary>How Peons &amp; Peasants names itself as the owner of its givers.</summary>
        internal const string Owner = "Peons & Peasants";

        /// <summary>A live position is believed this far outside a person's own roam radius, in metres (the last step before a turn).</summary>
        internal const float RoamSlack = 3f;

        /// <summary>A hand-over that has thrown this many times is tried no more this session (the house rule for a foreign call).</summary>
        internal const int FaultLimit = 5;

        /// <summary>
        /// The people as the contract's JSON array: { "id", "role", "town", "name", "x", "y", "z" } each, x y z the POST in world metres. Numbers are
        /// written the same in every country; a quote, a backslash or a control character in a name cannot break the document.
        /// </summary>
        internal static string PeopleJson(IReadOnlyList<GiverRow> rows)
        {
            if (rows == null || rows.Count == 0) return "[]";
            var sb = new StringBuilder(rows.Count * 96 + 2);
            sb.Append('[');
            for (int i = 0; i < rows.Count; i++)
            {
                GiverRow r = rows[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"id\":"); Quote(sb, r.Id);
                sb.Append(",\"role\":"); Quote(sb, r.Role);
                sb.Append(",\"town\":"); Quote(sb, r.Town);
                sb.Append(",\"name\":"); Quote(sb, r.Name);
                sb.Append(",\"x\":").Append(Num(r.X)).Append(",\"y\":").Append(Num(r.Y)).Append(",\"z\":").Append(Num(r.Z)).Append('}');
            }
            return sb.Append(']').ToString();
        }

        private static string Num(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return "0";
            string s = Math.Round(v, 2).ToString("0.##", CultureInfo.InvariantCulture);
            return s == "-0" ? "0" : s;         // a hair under nothing is nothing
        }

        private static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            if (s != null)
            {
                foreach (char c in s)
                {
                    if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                    else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                }
            }
            sb.Append('"');
        }

        /// <summary>
        /// Whether the server answers with where a person IS (true) or with their post (false). A person who walks is moved by the client that
        /// owns them, as any owned thing in this game, so their place is believed only inside their own roam radius of their home, which the
        /// server's own table gives: nobody can carry a giver farther than that. One who walks the town's streets is believed anywhere inside
        /// their own town's bounds (the table's) and nowhere else. A road walker (no radius: it walks between towns) is believed as it is; the
        /// quest server itself believes no live position more than 50 m from a post, so a road walker gives quests only near its post.
        /// </summary>
        internal static bool BelieveLive(float liveX, float liveZ, float homeX, float homeZ, float roamRadius, bool roadWalker, bool streetWalker = false, bool insideOwnTown = false)
        {
            if (float.IsNaN(liveX) || float.IsNaN(liveZ) || float.IsInfinity(liveX) || float.IsInfinity(liveZ)) return false;
            if (roadWalker) return true;
            if (streetWalker) return insideOwnTown;
            float r = (roamRadius > 0f ? roamRadius : 0f) + RoamSlack;
            float dx = liveX - homeX, dz = liveZ - homeZ;
            return dx * dx + dz * dz <= r * r;
        }
    }
}
