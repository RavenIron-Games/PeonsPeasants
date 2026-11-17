using System.Collections.Generic;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE STOCK LINES (our own texts). A town NPC greets a player who comes near, says a line of its trade when talked to, and says farewell when the
    // player goes. Another mod can take over the talking through PeonsNpcs.InteractHandler; these are what an NPC says when nobody has.
    internal static class NpcDialogue
    {
        private static readonly string[] Greetings = { "Well met.", "Good day to you.", "Greetings, traveller.", "Hail." };
        private static readonly string[] Farewells = { "Safe travels.", "Fare well.", "Come again." };

        private static readonly Dictionary<string, string[]> Talk = new Dictionary<string, string[]>
        {
            ["Guildmaster"] = new[] { "The guild keeps its doors open to anyone who wants to learn a trade.", "Practice makes the master. Come back when you have earned your title.", "A good name in the guild opens doors across the realm." },
            ["Metalwork"] = new[] { "Good steel is made, not found. What do you need?", "My forge never cools. Mind the sparks.", "A sharp edge and a sound rivet: that is all a soldier asks." },
            ["Textile & leather"] = new[] { "Cloth, hides and a steady needle. Have a look.", "The best cloaks come from honest wool.", "Nobody walks far in poor boots." },
            ["Food & farm"] = new[] { "Fresh and honest. Take what you need.", "The harvest was kind this year.", "A good meal fixes most troubles." },
            ["Inn & tavern"] = new[] { "Welcome, friend. A bed, a meal, a mug?", "The road is long. Rest a while.", "Keep your voice down and your coin in your purse." },
            ["Magic & medicine"] = new[] { "Reagents, scrolls and a little patience.", "Magic is mostly study. The rest is nerve.", "Careful with that bottle. It is not for drinking." },
            ["Healer"] = new[] { "Hold still. You look worse than you feel.", "Peace be with you. Are you hurt?", "Rest and clean water do half the work." },
            ["Building, tools & sea"] = new[] { "Good work needs good tools.", "A fair wind and a sound hull will carry you far.", "Every road and every ship begins on a map." },
            ["Money"] = new[] { "Your coin is safe here.", "A fair rate, honestly struck.", "Count it twice. I always do." },
            ["Services"] = new[] { "At your service, traveller.", "Come back any time. There is always work.", "A word of advice costs nothing." },
            ["Townsperson"] = new[] { "Fine day for a walk through town.", "Mind the road after dark, if you leave by the gate.", "The bakers are up before the sun, you know.", "I have lived here all my life, and I still find a new lane each year.", "If you are looking for work, ask the criers." },
            ["Townsfolk"] = new[] { "Hear ye, good people, hear ye!", "Travellers are always welcome here.", "Mind the road after dark." },
            ["Escort giver"] = new[] { "I need to reach another town, and I would rather not walk alone.", "These roads are not safe. Could you guide me?", "I would pay well for a steady sword." },
            ["Hireling"] = new[] { "I am for hire, if the price is fair.", "Steady work, steady pay. That is all I ask.", "Tell me where, and I will follow." },
        };

        private static string Pick(string[] lines, string id, int salt) => lines[(int)((Hash(id) + (uint)salt) % (uint)lines.Length)];

        private static uint Hash(string s)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h *= 16777619; }
            return h;
        }

        internal static string Greeting(string id) => Pick(Greetings, id, 0);
        internal static string Farewell(string id) => Pick(Farewells, id, 0);

        private static int _round;

        /// <summary>The next line of an NPC's trade; it cycles, so asking again gets another.</summary>
        internal static string Line(string family, string id)
        {
            if (!Talk.TryGetValue(family ?? "", out string[] lines)) lines = Talk["Services"];
            return Pick(lines, id, _round++);
        }

        /// <summary>A speech bubble over an NPC (Valheim's own, as Haldor's).</summary>
        internal static void Say(GameObject npc, string text, float height = 2.2f)
        {
            if (Chat.instance == null || Hud.instance == null || string.IsNullOrEmpty(text)) return;
            Chat.instance.SetNpcText(npc, Vector3.up * height, 20f, 5f, "", text, false);
        }
    }
}
