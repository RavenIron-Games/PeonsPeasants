using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;

namespace PeonsPeasants
{
    // WHERE A WORLD'S DATA FILES ARE (its map folder): the world's NPC and routes files (peonspeasants-npcs.json, peonspeasants-routes.json) sit beside
    // its maps. Each world then keeps its own copy of the NPC file in its save folder (the callers' rule); this is where that copy comes from.
    //   1. Better Worlds 0.11.0+: the world's own folder, BepInEx/config/BetterWorlds/worlds/<safeName>_<uid>/ (WorldConfigStore.ActiveWorldDir: known
    //      once the world's config is loaded, null at the menu);
    //   2. Better Worlds' templates folder, BepInEx/config/BetterWorlds/ (flat: where staging puts a new world's files);
    //   3. Better Continents: the folder its config's "Directory = ..." line names.
    // A file is taken from the first of these that has it. Read on the machine that runs the world (the server, or the host).
    internal static class MapFolder
    {
        internal sealed class Place
        {
            internal string Dir;
            internal string Label;
        }

        /// <summary>The folder that holds <paramref name="fileName"/>, or null; <paramref name="label"/> names it for the log.</summary>
        internal static string DirectoryFor(string fileName, out string label)
        {
            foreach (Place p in Places())
            {
                if (File.Exists(Path.Combine(p.Dir, fileName)))
                {
                    label = $"{p.Label} ({p.Dir})";
                    return p.Dir;
                }
            }
            label = "no map folder";
            return null;
        }

        internal static string DirectoryFor(string fileName) => DirectoryFor(fileName, out _);

        /// <summary>The full path of <paramref name="fileName"/> in the map folder that has it, or null.</summary>
        internal static string FileFor(string fileName)
        {
            string dir = DirectoryFor(fileName);
            return dir != null ? Path.Combine(dir, fileName) : null;
        }

        /// <summary>The places looked in, in order, for the log ("Better Worlds' world folder, then ...").</summary>
        internal static string Describe()
        {
            var parts = new List<string>();
            foreach (Place p in Places()) parts.Add($"{p.Label} ({p.Dir})");
            return parts.Count > 0 ? string.Join(", then ", parts) : "no map folder (neither Better Worlds nor Better Continents' Directory setting)";
        }

        internal static List<Place> Places()
        {
            var list = new List<Place>();
            string bwWorld = BetterWorldsWorldDirectory();
            if (bwWorld != null) list.Add(new Place { Dir = bwWorld, Label = "Better Worlds' world folder" });
            string bwTemplates = BetterWorldsTemplatesDirectory();
            if (bwTemplates != null) list.Add(new Place { Dir = bwTemplates, Label = "Better Worlds' templates folder" });
            string bc = BetterContinentsDirectory();
            if (bc != null) list.Add(new Place { Dir = bc, Label = "Better Continents' map folder" });
            return list;
        }

        // Better Continents' map folder: the "Directory = ..." line of its own config file
        internal static string BetterContinentsDirectory()
        {
            try
            {
                string cfg = Path.Combine(Paths.ConfigPath, "BetterContinents.cfg");
                if (!File.Exists(cfg)) return null;
                foreach (string raw in File.ReadAllLines(cfg))
                {
                    string line = raw.Trim();
                    if (!line.StartsWith("Directory", StringComparison.Ordinal)) continue;
                    int eq = line.IndexOf('=');
                    if (eq < 0 || line.Substring(0, eq).Trim() != "Directory") continue;
                    string value = line.Substring(eq + 1).Trim();
                    return value.Length > 0 && Directory.Exists(value) ? value : null;
                }
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"[maps] BetterContinents.cfg could not be read: {e.Message}");
            }
            return null;
        }

        // Better Worlds' folders, by reflection (no build reference): BetterWorlds.Director.Core.WorldConfigStore (BetterWorlds.Director.dll, GUID
        // com.wubarrk.betterworlds), static ActiveWorldDir (set in the Director's prefix on WorldGenerator.Initialize, null at the menu; on a
        // remote client it may not exist on disk) and GlobalDir (= BepInEx/config/BetterWorlds). Our files are not in BW's synced registry,
        // so on a remote client both are only that machine's own folders: these files are read where the world runs.
        private static bool s_bwTried;
        private static PropertyInfo s_bwActive, s_bwGlobal;

        private static string BetterWorldsProperty(bool active)
        {
            try
            {
                if (!s_bwTried)
                {
                    s_bwTried = true;
                    Type store = AccessTools.TypeByName("BetterWorlds.Director.Core.WorldConfigStore");
                    if (store != null)
                    {
                        s_bwActive = AccessTools.Property(store, "ActiveWorldDir");
                        s_bwGlobal = AccessTools.Property(store, "GlobalDir");
                        if (s_bwActive == null || s_bwGlobal == null)
                            Plugin.Log?.LogWarning("[maps] Better Worlds' WorldConfigStore has no ActiveWorldDir/GlobalDir as 0.11.0 has them: its folders are not looked in");
                    }
                }
                PropertyInfo prop = active ? s_bwActive : s_bwGlobal;
                string dir = prop?.GetValue(null) as string;
                return !string.IsNullOrEmpty(dir) && Directory.Exists(dir) ? dir : null;
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"[maps] Better Worlds' folders could not be read: {(e.InnerException ?? e).Message}");
                return null;
            }
        }

        internal static string BetterWorldsWorldDirectory() => BetterWorldsProperty(true);

        internal static string BetterWorldsTemplatesDirectory() => BetterWorldsProperty(false);
    }
}
