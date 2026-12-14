using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using ServerSync;

namespace PeonsPeasants
{
    // SERVER AUTHORITY FOR THE SETTINGS: ONE ConfigSync (ServerSync, libs-Tools/ServerSync.cs, compiled in).
    //   - Every gameplay setting is the SERVER's: a client that joins takes the server's values for as long as it is connected (its own file is
    //     left as it is and comes back at disconnect).
    //   - LOCKED: only the server, or an admin from adminlist.txt, can change a synced value.
    //   - Local: what is about one player's own screen (the NPC bodies' looks, the marks at their feet), and each machine's own logs.
    //   - The server's cfg is watched: an admin's edit is read at once and reaches every client (Tick, from Plugin.Update).
    internal static class PeonsSync
    {
        internal static readonly ConfigSync Instance = new ConfigSync(Plugin.Guid)
        {
            DisplayName = Plugin.Name,
            CurrentVersion = PeonsBuild.Version,
            // REQUIRED, with 0.1.2 as the floor (the owner, 2026-12-14: "012 floor"). A client without the mod, or with 0.1.1 or older, is
            // refused at the door by ServerSync's version check; a client with it is refused by a server without it (ServerSync works both
            // ways: libs-Tools PEERINFO-HOLD-AND-SERVERSYNC-FACTS.md). Until 0.1.2 this was false, and a client without the mod got in and saw
            // nobody, logged "Missing prefab hash" for each townsperson near it, and froze the walkers it came to own (ZNetScene.cs:95-99,
            // ZDOMan.cs:952-977). The minimum is written out, not left to follow CurrentVersion, so a later version does not raise it unasked.
            ModRequired = true,
            MinimumRequiredVersion = "0.1.2",
            IsLocked = true
        };

        private static readonly HashSet<string> LocalKeys = new HashSet<string>
        {
            PeonsConfig.NpcSection + "|Meshy Bodies", PeonsConfig.NpcSection + "|Body Turn", PeonsConfig.NpcSection + "|NPC Diagnostics", PeonsConfig.NpcSection + "|Write Hammer Tools",
            PeonsConfig.NpcSection + "|Show Marks", PeonsConfig.NpcSection + "|Mark Size", PeonsConfig.NpcSection + "|Mark Distance", PeonsConfig.NpcSection + "|Rune Twirl",
            PeonsConfig.VendorSection + "|Vendor Diagnostics",
            PeonsConfig.WindowsSection + "|Store X", PeonsConfig.WindowsSection + "|Store Y",
        };

        internal static bool IsLocal(ConfigDefinition d) => LocalKeys.Contains(d.Section + "|" + d.Key);

        private static ConfigFile s_cfg;
        private static FileSystemWatcher s_watcher;
        private static volatile bool s_changed;
        private static DateTime s_changedAt;

        // after every setting is bound (PeonsConfig.Init)
        internal static void Init(ConfigFile cfg)
        {
            s_cfg = cfg;
            var add = typeof(ConfigSync).GetMethod(nameof(ConfigSync.AddConfigEntry));
            int synced = 0, local = 0;
            foreach (ConfigDefinition d in new List<ConfigDefinition>(cfg.Keys))
            {
                if (IsLocal(d)) { local++; continue; }
                ConfigEntryBase e = cfg[d];
                add.MakeGenericMethod(e.SettingType).Invoke(Instance, new object[] { e });
                synced++;
            }
            Plugin.Log.LogInfo($"[sync] {synced} settings are the server's (locked: admins only), {local} stay on this machine");
            try
            {
                s_watcher = new FileSystemWatcher(Path.GetDirectoryName(cfg.ConfigFilePath), Path.GetFileName(cfg.ConfigFilePath))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                    IncludeSubdirectories = false,
                    EnableRaisingEvents = true
                };
                s_watcher.Changed += OnFile;
                s_watcher.Created += OnFile;
                s_watcher.Renamed += OnFile;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[sync] the cfg is not watched ({e.Message}): edits are read at the next start"); }
        }

        private static void OnFile(object sender, FileSystemEventArgs e) { s_changedAt = DateTime.UtcNow; s_changed = true; }

        // main thread: half a second after the last write, the source of truth (the server, a host, or a client before it joins) reads its file
        // again; a joined client never does, so its server's values stay
        internal static void Tick()
        {
            if (!s_changed || (DateTime.UtcNow - s_changedAt).TotalSeconds < 0.5) return;
            s_changed = false;
            if (s_cfg == null || !File.Exists(s_cfg.ConfigFilePath) || !Instance.IsSourceOfTruth) return;
            try
            {
                s_cfg.Reload();
                Plugin.Log.LogInfo("[sync] the cfg changed on disk and was read again" + (ZNet.instance != null && ZNet.instance.IsServer() ? ": the players get the new values" : ""));
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[sync] the cfg could not be read again: {e.Message}"); }
        }
    }
}
