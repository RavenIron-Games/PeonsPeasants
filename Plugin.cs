using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace PeonsPeasants
{
    // Peons & Peasants - town NPCs and their shops.
    //   Npcs/     the townsfolk: shopkeepers, guildmasters, criers, hirelings, nobles, wanderers and world walkers, seeded from the world's own NPC file
    //             (peonspeasants-npcs.json) and walking its streets and roads (peonspeasants-routes.json), wearing the bodies carried inside the DLL.
    //   Vendors/  the shops: a townsperson whose role keeps a shop sells its trade's goods and buys them back (peonspeasants-vendors.json beside the DLL).
    // Other mods plug in through PeonsNpcs (InteractHandler, UseItemHandler, HoverExtra, UseVerb, MarkerFor, Interacted).
    [BepInPlugin(Guid, Name, PeonsBuild.Version)]
    [BepInDependency("BetterContinents", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.wubarrk.betterworlds", BepInDependency.DependencyFlags.SoftDependency)]   // MapFolder.cs reads its world folder
    [BepInDependency("infinity_hammer", BepInDependency.DependencyFlags.SoftDependency)]   // the Peon tools (Npcs/HammerBridge.cs); never a build reference
    [BepInDependency(Npcs.QuestLinkRules.PluginId, BepInDependency.DependencyFlags.SoftDependency)]   // a quest mod's public door (Npcs/QuestLink.cs); never a build reference
    [BepInIncompatibility("wubarrk.valtimaonline")]   // that mod carries these same NPCs: both loaded would double every townsperson
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "wubarrk.peonspeasants";
        public const string Name = "Peons & Peasants";

        internal static Plugin Instance { get; private set; }
        internal static ManualLogSource Log { get; private set; }

        private Harmony _harmony;
        private bool _vendorsFailed;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            PeonsConfig.Init(Config);
            // the gameplay settings are the server's, locked to admins (PeonsSync.cs)
            PeonsSync.Init(Config);

            _harmony = new Harmony(Guid);
            int failed = 0;
            // the town NPCs (Npcs/): the prefabs and the seeding
            failed += Patch(typeof(Npcs.NpcPrefabs.RegisterPatch));
            failed += Patch(typeof(Npcs.NpcSeeder.SeedPatch));
            // the shops (Vendors/): the shelves' save and close, and the store window's input gate
            failed += Patch(typeof(Vendors.VendorServer.SavePatch));
            failed += Patch(typeof(Vendors.VendorServer.ShutdownPatch));
            failed += Patch(typeof(Vendors.VendorWindow.GatePatch));
            // 9L: the mod's words in the player's language (PeonsLocalization.cs). The files are read once here; a Localization that is already
            // up gets the words now, a later one (and every change of language) from the SetupLanguage postfix.
            failed += Patch(typeof(PeonsLocalization.SetupLanguagePatch));
            try
            {
                PeonsLocalization.Init();
            }
            catch (Exception e)
            {
                Log.LogError($"[localization] {e}");
            }
            try
            {
                Npcs.NpcCommands.Register();
                Npcs.PlaceCommands.Register();
            }
            catch (Exception e)
            {
                Log.LogError($"[npcs] commands: {e}");
            }
            try
            {
                Npcs.NpcBodies.Register(new Npcs.MeshyBodies());
            }
            catch (Exception e)
            {
                Log.LogError($"[npcs] bodies: {e}");
            }

            Log.LogInfo($"{Name} {PeonsBuild.Version} loaded" +
                        (failed > 0 ? $" - {failed} patch class(es) failed to bind, see errors above." : "."));
        }

        // After the chainloader has finished, so Infinity Hammer's presence is known either way.
        private void Start() => Npcs.HammerBridge.EnsureToolFile();

        // One class at a time, so a game update that breaks one patch costs that feature and not the whole plugin (never PatchAll).
        private int Patch(Type patchClass)
        {
            try
            {
                _harmony.CreateClassProcessor(patchClass).Patch();
                return 0;
            }
            catch (Exception e)
            {
                Log.LogError($"patch {patchClass.Name} failed to bind: {e}");
                return 1;
            }
        }

        // Per frame: the cfg watcher, then the store's RPCs and window. (The NPCs' own per-frame work runs on NpcDriver, made with the prefabs.)
        // A failure is logged once, not every frame.
        private void Update()
        {
            PeonsSync.Tick();
            try
            {
                Vendors.VendorNet.EnsureRegistered();
                Vendors.VendorWindow.Tick(UnityEngine.Time.deltaTime);
            }
            catch (Exception e)
            {
                if (!_vendorsFailed) Log.LogError($"[vendors] {e}");
                _vendorsFailed = true;
            }
        }

        // the store window (IMGUI, in the shared gilt frame): drawn only while it is open
        private void OnGUI() => Vendors.VendorWindow.Draw();

        private void OnDestroy() => _harmony?.UnpatchSelf();
    }
}
