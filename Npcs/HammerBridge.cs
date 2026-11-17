using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;

namespace PeonsPeasants.Npcs
{
    /// <summary>
    /// Placing, removing and editing townsfolk with Infinity Hammer - with no code reference to Infinity Hammer at all. IH is for PLACEMENT only: nothing a
    /// player experiences depends on it, and every change is decided by the server (PlaceCommands).
    /// </summary>
    /// <remarks>
    /// Infinity Hammer's tool system loads every BepInEx/config/infinity_tools*.yaml and watches the folder, so a file dropped there becomes hammer tools within
    /// moments. A tool is a console command with placeholders; on placement IH puts in the ghost's position (&lt;x&gt; &lt;y&gt; &lt;z&gt;) and turn (&lt;a&gt;) and runs it
    /// on the admin's own machine. A tool whose command has no &lt;r&gt;/&lt;w&gt;/&lt;d&gt; gets no ruler, just the aim point. The tools need Server Devcommands' devcommands on.
    ///
    /// IH writes its own default file (pipettes, hoe tools) only when no infinity_tools*.yaml defines any tool, so ours would hide them for good on a clean
    /// profile: IH's default file is made first (its own CreateFile by reflection, else the same default content written here).
    /// </remarks>
    internal static class HammerBridge
    {
        internal const string Guid = "infinity_hammer";

        internal static bool Installed => Chainloader.PluginInfos.ContainsKey(Guid);

        internal static string ToolFilePath => Path.Combine(Paths.ConfigPath, HammerTools.FileName);

        /// <summary>From Plugin.Start, after the chainloader: keeps the tool file up to date while IH is installed and the setting is on.</summary>
        internal static void EnsureToolFile()
        {
            if (!Installed || !PeonsConfig.WriteHammerTools.Value) return;
            try
            {
                // 1. IH's own default file first (see above)
                EnsureInfinityHammerDefaultTools();

                // 2. ours, unless an admin has taken it over (removed the marker line)
                string content = HammerTools.Build(RoleTools());
                string path = ToolFilePath;
                if (File.Exists(path))
                {
                    string existing = File.ReadAllText(path);
                    if (!existing.StartsWith(HammerTools.ManagedMarker, StringComparison.Ordinal))
                    {
                        Plugin.Log.LogInfo($"[place] {HammerTools.FileName} has been taken over by hand (no '{HammerTools.ManagedMarker}' first line): left alone");
                        return;
                    }
                    if (existing == content) return;
                }
                File.WriteAllText(path, content);
                Plugin.Log.LogInfo($"[place] wrote the Infinity Hammer townsfolk tools to {path}");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[place] could not write the Infinity Hammer tool file (pp_here still places people): {ex.Message}");
            }
        }

        /// <summary>One place tool per placeable role, with what it sells and its catalogue icon (a vanilla item).</summary>
        internal static List<RoleTool> RoleTools()
        {
            var tools = new List<RoleTool>();
            foreach (string role in RoleCatalog.Placeable(Vendors.VendorTable.Current != null ? Vendors.VendorTable.Current.roles.Keys : null))
            {
                List<Vendors.VendorRow> rows = Vendors.VendorTable.Stock(role);
                var t = new RoleTool { Role = role, Icon = RoleCatalog.Icon(role) };
                foreach (Vendors.VendorRow r in rows) t.Sells.Add(string.IsNullOrEmpty(r.name) ? r.prefab : r.name);
                tools.Add(t);
            }
            return tools;
        }

        private static void EnsureInfinityHammerDefaultTools()
        {
            try
            {
                string defaultPath = Path.Combine(Paths.ConfigPath, "infinity_tools.yaml");
                string toolsSubdirPath = Path.Combine(Paths.ConfigPath, "tools", "infinity_tools.yaml");
                bool HasDefault() => (File.Exists(defaultPath) && new FileInfo(defaultPath).Length > 0) ||
                                     (File.Exists(toolsSubdirPath) && new FileInfo(toolsSubdirPath).Length > 0);
                if (HasDefault()) return;

                // IH's own CreateFile, found by reflection (no build reference)
                bool created = false;
                Type toolManager = null;
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try { toolManager = asm.GetType("InfinityTools.ToolManager") ?? asm.GetType("InfinityHammer.ToolManager"); }
                    catch { toolManager = null; }
                    if (toolManager != null) break;
                }
                MethodInfo create = toolManager?.GetMethod("CreateFile", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (create != null && create.GetParameters().Length == 0)
                {
                    create.Invoke(null, null);
                    created = HasDefault();
                    if (created) Plugin.Log.LogInfo("[place] Infinity Hammer's own CreateFile made its default infinity_tools.yaml");
                }
                if (!created)
                {
                    // Where IH itself keeps its default file (ToolManager.GetFolderPath): in config/tools/ when that folder exists, else in config/.
                    // Writing to config/ while config/tools/ exists would work for one session only: at the next start IH's ConsolidateDefaultFile
                    // finds both files, keeps the (empty) one in the folder and DELETES ours, and its own tools are hidden again for good.
                    string toolsDir = Path.GetDirectoryName(toolsSubdirPath);
                    string target = Directory.Exists(toolsDir) ? toolsSubdirPath : defaultPath;
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.WriteAllText(target, HammerTools.DefaultInfinityHammerToolsYaml);
                    Plugin.Log.LogInfo("[place] wrote Infinity Hammer's default infinity_tools.yaml, so its own tools are not hidden by ours");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[place] could not check or seed the default infinity_tools.yaml: {ex.Message}");
            }
        }
    }
}
