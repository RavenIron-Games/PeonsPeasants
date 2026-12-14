using BepInEx.Configuration;

namespace PeonsPeasants
{
    /// <summary>Peons &amp; Peasants' settings (wubarrk.peonspeasants.cfg). The gameplay ones are the server's, locked to admins (PeonsSync.cs says which stay on each machine).</summary>
    internal static class PeonsConfig
    {
        internal const string NpcSection = "1 NPCs";
        internal const string VendorSection = "2 Vendors";
        internal const string WindowsSection = "3 Windows";

        internal static ConfigEntry<bool> NpcsEnabled;
        internal static ConfigEntry<float> NpcGreetRange;
        internal static ConfigEntry<bool> NpcSnapToFloor;
        internal static ConfigEntry<bool> NpcDiagnostics;
        internal static ConfigEntry<bool> NpcMeshyBodies;
        internal static ConfigEntry<float> NpcBodyTurn;
        internal static ConfigEntry<bool> Vendors;
        internal static ConfigEntry<float> VendorPriceScale;
        internal static ConfigEntry<int> VendorPurse;
        internal static ConfigEntry<bool> VendorDiagnostics;
        internal static ConfigEntry<bool> WriteHammerTools;
        internal static ConfigEntry<bool> ShowMarks;
        internal static ConfigEntry<float> MarkSize;
        internal static ConfigEntry<float> MarkDistance;
        internal static ConfigEntry<bool> RuneTwirl;
        internal static ConfigEntry<float> StoreX;
        internal static ConfigEntry<float> StoreY;

        internal static void Init(ConfigFile cfg)
        {
            NpcsEnabled = cfg.Bind(NpcSection, "Seed Town NPCs", true,
                "On the server: put the world's town NPCs (peonspeasants-npcs.json: shopkeepers, guildmasters, criers, hirelings) into the world when a zone is first generated. " +
                "Off seeds no more; the NPCs a world already has stay and work.");
            NpcGreetRange = cfg.Bind(NpcSection, "Greet Range", 4f,
                new ConfigDescription("How near (metres) you come before a town NPC greets you with a speech bubble.", new AcceptableValueRange<float>(1f, 12f)));
            NpcSnapToFloor = cfg.Bind(NpcSection, "Snap To Floor", true,
                "Each client settles a town NPC onto the floor or ground under it, once a second, in case the seeded height is off (a town's ground and floors can arrive after the NPC).");
            NpcMeshyBodies = cfg.Bind(NpcSection, "Meshy Bodies", true,
                "Town NPCs wear the bodies carried inside the mod (22 looks; each NPC of a kit with two looks wears the same one on every client) instead of the placeholder. " +
                "Off shows the placeholders again (Haldor's and Hildir's bodies). Takes effect for NPCs that wake up after the change.");
            NpcBodyTurn = cfg.Bind(NpcSection, "Body Turn", 0f,
                new ConfigDescription("An extra turn of a body on its NPC, in degrees, on top of the facing measured from the body's own bones (0: as measured).", new AcceptableValueRange<float>(-180f, 180f)));
            NpcDiagnostics = cfg.Bind(NpcSection, "NPC Diagnostics", true,
                "Log the NPC prefabs' components, each zone's seeding and the first NPCs that wake up.");
            WriteHammerTools = cfg.Bind(NpcSection, "Write Hammer Tools", true,
                "When Infinity Hammer is installed on this machine, keep 'infinity_tools_peonspeasants.yaml' in the config folder: a 'Peon <role>' place tool for every " +
                "role, 'Peon remove' and 'Peon edit' (admins only; the server decides; needs Server Devcommands' devcommands on). Delete the file's first line to take " +
                "it over and stop the mod rewriting it. Read at start.");
            ShowMarks = cfg.Bind(NpcSection, "Show Marks", true,
                "Your own screen: mark a townsperson, with a ring at their feet, when another mod has something for you there (an offer, something ready to hand in, " +
                "something in progress). Marks are personal: each player sees their own. They hide with the HUD. Off draws none.");
            MarkSize = cfg.Bind(NpcSection, "Mark Size", 1f,
                new ConfigDescription("Your own screen: how large the ring at a marked townsperson's feet is drawn (1: as designed).", new AcceptableValueRange<float>(0.5f, 2f)));
            MarkDistance = cfg.Bind(NpcSection, "Mark Distance", 30f,
                new ConfigDescription("Your own screen: how far away (metres) a townsperson's mark is drawn. Nobody farther is asked or drawn.", new AcceptableValueRange<float>(5f, 60f)));
            RuneTwirl = cfg.Bind(NpcSection, "Rune Twirl", true,
                "Your own screen: the runes that twirl round a marked townsperson. Off keeps the ring at their feet and the glow that rises up them, " +
                "without the twirl.");
            RuneTwirl.SettingChanged += (_, __) => Npcs.NpcMarks.Dirty();
            Npcs.NpcMoveConfig.Init(cfg);   // "Move About" and its radii, beside the code that reads them (Npcs/NpcMoveConfig.cs)

            Vendors = cfg.Bind(VendorSection, "Town Vendors", true,
                "The townsfolk whose trade keeps a shop sell their own trade's goods and buy them back (peonspeasants-vendors.json beside the DLL): E on a " +
                "vendor opens its store (Shift + E when another mod has the use key on it). Off on the server: every shop is closed. Off on a client: the vendors " +
                "only talk.");
            VendorPriceScale = cfg.Bind(VendorSection, "Vendor Price Scale", 1f,
                new ConfigDescription("Server: every vendor price is the table's times this (1: the table's own). What a vendor pays " +
                                      "for your goods follows it.", new AcceptableValueRange<float>(0.1f, 10f)));
            VendorPurse = cfg.Bind(VendorSection, "Vendor Purse", 1000,
                new ConfigDescription("Server: the coins each vendor has to buy players' goods with, refilled with its stock each game day.",
                                      new AcceptableValueRange<int>(0, 1000000)));
            VendorDiagnostics = cfg.Bind(VendorSection, "Vendor Diagnostics", true,
                "Log each store that opens and closes, and every deal the server settles.");
            // Menus schema rule 3: where the store window was left, this machine's own (-1: centred). Written once, when a drag is let go
            // and when the window closes, never every frame.
            StoreX = cfg.Bind(WindowsSection, "Store X", -1f, "Where the store window was left: its left edge in pixels (-1: centred). Your own, not synced.");
            StoreY = cfg.Bind(WindowsSection, "Store Y", -1f, "Where the store window was left: its top edge in pixels (-1: centred). Your own, not synced.");
        }
    }
}
