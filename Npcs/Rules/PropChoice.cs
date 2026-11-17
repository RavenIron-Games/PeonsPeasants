using System;
using System.Collections.Generic;

namespace PeonsPeasants.Npcs
{
    // WHICH TOOL A WORKING NPC HOLDS: every bundle body that plays a work loop at its post holds the tool of its trade while it plays it, and not
    // otherwise. Pure rules, shared with the off-game harness (Tests/ links this file): no Unity here.
    //
    // The tool is the GAME'S OWN item model wherever the game has one, put in the right hand the way VisEquipment puts an item on a player's: Hammer for
    // the smiths, FishingRod for the angler, Hoe for the farmer, SwordIron for the hirelings' weapon check, the Bell for the town crier when the game's
    // Bell can be held. The game has NO saw, broom, book or quill: the saw and the broom (and a hand bell, if the game's cannot be held) are small models
    // of our own, carried in the body bundle as "props/prop_<name>" with a little colour palette each; the plugin dresses them in the body's own material
    // (MeshyBodies.PropMaterial). No paid model, nothing from another mod.
    //
    // A tool is held in a fist, and a bundle hand has no fingers, so how it sits in the hand is a measured and tuned grip (Npcs/NpcProps.cs): its shaft
    // lies at TILT degrees from the thumb's way toward the way the fingers point (0: across the fist on the thumb side, 90: straight out along the
    // forearm's line), ROLLED by ROLL degrees about the shaft, the fist closed ALONG metres up the shaft from where the player's own grip would be. The
    // numbers were tuned by eye against each loop; a loop whose hands do not hold a tool (wiping a counter, a noble's swagger) has no prop.
    internal sealed class PropSpec
    {
        /// <summary>A name for the logs and the pictures: "hammer", "saw" ...</summary>
        internal readonly string Name;
        /// <summary>The game's item prefab whose "attach" model is held (ObjectDB), or null for a model of our own.</summary>
        internal readonly string Item;
        /// <summary>Our own model in the bundle ("saw": props/prop_saw.fbx): the tool itself when there is no game item, or the stand-in when the game's item is missing or
        /// not a size a hand can hold (NpcProp.Usable).</summary>
        internal readonly string Own;
        /// <summary>Degrees from the thumb's way toward the fingers' way: where the shaft points. Roll: degrees about the shaft. Along: metres from the player's grip.</summary>
        internal readonly float Tilt, Roll, Along;
        /// <summary>The longest side (metres) of a game item that a hand can hold; a bigger one (the Bell may be a church bell) gives way to our own model.</summary>
        internal readonly float MaxSize;
        /// <summary>1: the tool is in the right hand only. 2: both hands are on it (a broom): the left hand's fist is found too, and where the two hands are apart the tool lies along the line through
        /// them, its head at the lower hand's end; where they are together (under 0.15 m) it is held as a one-hand grip is.</summary>
        internal readonly int Hands;
        /// <summary>The tool hangs from the fist by its handle under gravity (a hand bell): its head points down whatever the hand does, and swings a little as the hand moves.</summary>
        internal readonly bool Hangs;

        internal PropSpec(string name, string item, string own, float tilt, float roll, float along, float maxSize = 3f, int hands = 1, bool hangs = false)
        {
            Name = name; Item = item; Own = own; Tilt = tilt; Roll = roll; Along = along; MaxSize = maxSize; Hands = hands; Hangs = hangs;
        }

        internal PropSpec With(float tilt, float roll, float along, int hands = 0) => new PropSpec(Name, Item, Own, tilt, roll, along, MaxSize, hands > 0 ? hands : Hands, Hangs);

        public override string ToString() => $"{Name} ({(Item != null ? "the game's " + Item + (Own != null ? ", else own prop_" + Own : "") : "own prop_" + Own)}, tilt {Tilt:0}, roll {Roll:0}, along {Along:0.00} m, {Hands} hand(s))";
    }

    internal static class PropChoice
    {
        // the tools of the trades (the numbers are tuned by look walks; see above)
        internal static readonly PropSpec Hammer = new PropSpec("hammer", "Hammer", null, 0f, 0f, 0f);
        internal static readonly PropSpec Rod = new PropSpec("fishing rod", "FishingRod", null, 45f, 0f, 0f);
        internal static readonly PropSpec Hoe = new PropSpec("hoe", "Hoe", null, 75f, 0f, 0f, hands: 2);
        internal static readonly PropSpec Sword = new PropSpec("sword", "SwordIron", null, 35f, 0f, 0f);
        internal static readonly PropSpec Bell = new PropSpec("bell", "Bell", "bell", 160f, 0f, 0f, 0.35f, hangs: true);
        internal static readonly PropSpec Saw = new PropSpec("saw", null, "saw", 35f, 0f, 0f);
        internal static readonly PropSpec Broom = new PropSpec("broom", null, "broom", 90f, 0f, 0f, hands: 2);

        /// <summary>The body asset (without its alternate's "_b") -> the tool its work loop uses. Assets that are not here hold nothing: wiping a counter (apron_f,
        /// apron_m), a noble's swagger, reading and writing.</summary>
        internal static readonly Dictionary<string, PropSpec> ByAsset = new Dictionary<string, PropSpec>(StringComparer.Ordinal)
        {
            { "smith_m", Hammer }, { "smith_f", Hammer },
            { "tool_f", Rod }, { "tool_m", Hoe },
            { "hireling_m", Sword }, { "hireling_f", Sword },
            { "crier_m", Bell }, { "crier_f", Bell },
            { "apron_f_b", Saw }, { "apron_m_b", Saw },
            { "commoner_m", Broom }, { "commoner_f", Broom }, { "commoner_m_b", Broom }, { "commoner_f_b", Broom },
        };

        /// <summary>The tool a body holds while it works its OWN loop, or null. hireling_m_b is the alternate of hireling_m and holds its sword too.</summary>
        internal static PropSpec For(string asset)
        {
            if (string.IsNullOrEmpty(asset)) return null;
            if (ByAsset.TryGetValue(asset, out PropSpec spec)) return spec;
            if (asset.EndsWith("_b", StringComparison.Ordinal) && ByAsset.TryGetValue(asset.Substring(0, asset.Length - 2), out spec)) return spec;
            return null;
        }

        /// <summary>The work loop -> its tool (the tool follows the work, and the work follows the trade, WorkChoice).</summary>
        internal static readonly Dictionary<string, PropSpec> ByLoop = new Dictionary<string, PropSpec>(StringComparer.Ordinal)
        {
            { "hammer", Hammer }, { "saw", Saw }, { "fish", Rod }, { "hoe", Hoe }, { "sweep", Broom }, { "weapon_check", Sword }, { "cry_news", Bell },
        };

        /// <summary>The tool for a work loop, or null (wiping a counter, the swagger, reading and writing hold nothing).</summary>
        internal static PropSpec ForLoop(string loop) => loop != null && ByLoop.TryGetValue(loop, out PropSpec spec) ? spec : null;

        /// <summary>The own models the bundle must hold ("saw", "broom" ...): one per spec that has no game item.</summary>
        internal static IEnumerable<string> OwnModels()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (PropSpec s in ByAsset.Values)
                if (s.Own != null && seen.Add(s.Own)) yield return s.Own;
        }
    }
}
