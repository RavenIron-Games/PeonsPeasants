using BepInEx.Configuration;

namespace PeonsPeasants.Npcs
{
    // THE SETTINGS OF HOW THE TOWN NPCS MOVE ABOUT (section "1 NPCs", bound from PeonsConfig.Init with one line). They are the server's like every
    // gameplay setting (PeonsSync): the machine that owns an NPC moves it, so every machine must read the same numbers.
    internal static class NpcMoveConfig
    {
        internal const string Section = PeonsConfig.NpcSection;

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> PaceMetres;
        internal static ConfigEntry<float> WanderMetres;
        internal static ConfigEntry<float> StopRange, StopSeconds;
        internal static ConfigEntry<bool> TownWanderers;
        internal static ConfigEntry<bool> WorldWalkers;
        internal static ConfigEntry<float> WalkerPace;
        internal static ConfigEntry<bool> ExtraTownsfolk;

        internal static void Init(ConfigFile cfg)
        {
            Enabled = cfg.Bind(Section, "Move About", true,
                "Town NPCs move about: a shopkeeper paces round its shop, a hireling, a farmer or a noble goes about the town, and NPCs posted together spread out " +
                "instead of standing in a knot. Off leaves them standing at their posts. An NPC given no roam (the server writes it once per NPC, from the NPC file's walking range) stands.");
            PaceMetres = cfg.Bind(Section, "Shopkeeper Roam Metres", 6f,
                new ConfigDescription("How far (metres) a shopkeeper, guildmaster or banker goes from its post at most. A post under a roof keeps under it, so this is mostly " +
                                      "the size of the shop.", new AcceptableValueRange<float>(1f, 20f)));
            WanderMetres = cfg.Bind(Section, "Wanderer Roam Metres", 40f,
                new ConfigDescription("How far (metres) a wandering NPC (a hireling, farmer, rancher, noble, escort) goes from its post at most. " +
                                      "The server also keeps the radius inside the town's bounds.", new AcceptableValueRange<float>(5f, 100f)));
            TownWanderers = cfg.Bind(Section, "Town Wanderers", true,
                "A few NPCs per town (named in peonspeasants-routes.json: criers, beggars, minstrels, nobles, travellers, hirelings) walk the whole town " +
                "by its streets, from one meeting place to another, resting a while at each. Server: they are marked in their ZDOs once (like the roam above). Off: they pace or wander as the others. " +
                "Needs the world's routes file.");
            ExtraTownsfolk = cfg.Bind(Section, "Add Townsfolk Wanderers", false,
                "Most towns have only one or two NPCs of the kinds that wander. On: the server adds the generic townsfolk the routes file offers (new NPCs, " +
                "\"the townsman\" and \"the townswoman\") so each town has a few people walking its streets, starting at a meeting place of the town, walking like the other wanderers. " +
                "They are kept in the world's save; turning this off again removes them. Off by default: it adds people to the world. Needs the world's routes file.");
            WorldWalkers = cfg.Bind(Section, "World Walkers", true,
                "A few NPCs (a seeker of adventure, a hireling...) walk the roads between the towns of their own landmass, resting a few minutes " +
                "in each. Nobody simulates a zone that no player is near, so the server moves them along their road by the clock (Walker Pace) and, when a player's machine owns one, " +
                "that machine walks it. Never across the sea. Off: they pace about their post.");
            WalkerPace = cfg.Bind(Section, "Walker Pace Metres Per Second", 2f,
                new ConfigDescription("How fast the server moves a world walker along its road while no player is near it (a person walks about 1.7 m/s).",
                                      new AcceptableValueRange<float>(0.5f, 20f)));
            StopRange = cfg.Bind(Section, "Stop For Players Metres", 4f,
                new ConfigDescription("A moving NPC stands still while a player is nearer than this (metres), so it can be talked to, and goes on a moment after the player leaves.",
                                      new AcceptableValueRange<float>(1.5f, 12f)));
            StopSeconds = cfg.Bind(Section, "Stop For Players Seconds", RoamRules.Patience,
                new ConfigDescription("How long (seconds) a player who only stands near holds an NPC still: after that it goes about the town again (a player who talks to it, with the use key, " +
                                      "holds it for a minute each time). Without this a player who stays by a group of NPCs would see none of them move.",
                                      new AcceptableValueRange<float>(1f, 600f)));
        }
    }
}
