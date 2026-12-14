using System.Collections.Generic;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE STOCK LINES (our own texts). A town NPC greets a player who comes near, says a line of its trade when talked to, and says farewell when the
    // player goes. Another mod can take over the talking through PeonsNpcs.InteractHandler; these are what an NPC says when nobody has.
    internal static class NpcDialogue
    {
        // 9L: each line is a "pp_" token (PeonsLocalization.cs); the English is there, and the line is said in the player's game language. The family
        // names are what the NPC file and the ZDO carry ("Textile & leather"): stored text, so they stay English.
        private static readonly string[] Greetings = { "pp_greet_1", "pp_greet_2", "pp_greet_3", "pp_greet_4" };
        private static readonly string[] Farewells = { "pp_bye_1", "pp_bye_2", "pp_bye_3" };

        private static readonly Dictionary<string, string[]> Talk = new Dictionary<string, string[]>
        {
            ["Guildmaster"] = new[] { "pp_talk_guildmaster_1", "pp_talk_guildmaster_2", "pp_talk_guildmaster_3" },
            ["Metalwork"] = new[] { "pp_talk_metalwork_1", "pp_talk_metalwork_2", "pp_talk_metalwork_3" },
            ["Textile & leather"] = new[] { "pp_talk_textile_1", "pp_talk_textile_2", "pp_talk_textile_3" },
            ["Food & farm"] = new[] { "pp_talk_food_1", "pp_talk_food_2", "pp_talk_food_3" },
            ["Inn & tavern"] = new[] { "pp_talk_inn_1", "pp_talk_inn_2", "pp_talk_inn_3" },
            ["Magic & medicine"] = new[] { "pp_talk_magic_1", "pp_talk_magic_2", "pp_talk_magic_3" },
            ["Healer"] = new[] { "pp_talk_healer_1", "pp_talk_healer_2", "pp_talk_healer_3" },
            ["Building, tools & sea"] = new[] { "pp_talk_building_1", "pp_talk_building_2", "pp_talk_building_3" },
            ["Money"] = new[] { "pp_talk_money_1", "pp_talk_money_2", "pp_talk_money_3" },
            ["Services"] = new[] { "pp_talk_services_1", "pp_talk_services_2", "pp_talk_services_3" },
            ["Townsperson"] = new[] { "pp_talk_townsperson_1", "pp_talk_townsperson_2", "pp_talk_townsperson_3", "pp_talk_townsperson_4", "pp_talk_townsperson_5" },
            ["Townsfolk"] = new[] { "pp_talk_townsfolk_1", "pp_talk_townsfolk_2", "pp_talk_townsfolk_3" },
            ["Escort giver"] = new[] { "pp_talk_escort_1", "pp_talk_escort_2", "pp_talk_escort_3" },
            ["Hireling"] = new[] { "pp_talk_hireling_1", "pp_talk_hireling_2", "pp_talk_hireling_3" },
        };

        private static string Pick(string[] lines, string id, int salt) => lines[(int)((Hash(id) + (uint)salt) % (uint)lines.Length)];

        private static uint Hash(string s)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h *= 16777619; }
            return h;
        }

        // the token of the line an NPC says (which line is the same as before 9L: chosen from the id), and the line in the player's language
        internal static string GreetingKey(string id) => Pick(Greetings, id, 0);
        internal static string FarewellKey(string id) => Pick(Farewells, id, 0);
        internal static string Greeting(string id) => PeonsText.L(GreetingKey(id));
        internal static string Farewell(string id) => PeonsText.L(FarewellKey(id));

        private static int _round;

        /// <summary>The next line of an NPC's trade; it cycles, so asking again gets another.</summary>
        internal static string Line(string family, string id)
        {
            if (!Talk.TryGetValue(family ?? "", out string[] lines)) lines = Talk["Services"];
            return PeonsText.L(Pick(lines, id, _round++));
        }

        /// <summary>A speech bubble over an NPC (Valheim's own, as Haldor's). The text is already in the player's language.</summary>
        internal static void Say(GameObject npc, string text, float height = 2.2f)
        {
            if (Chat.instance == null || Hud.instance == null || string.IsNullOrEmpty(text)) return;
            Chat.instance.SetNpcText(npc, Vector3.up * height, 20f, 5f, "", text, false);
        }
    }
}
