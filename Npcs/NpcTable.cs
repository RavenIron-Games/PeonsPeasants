using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    /// <summary>A town NPC's post, as the world's NPC file gives it (peonspeasants-npcs.json, <c>npcs[]</c>): who stands where.</summary>
    internal sealed class NpcDef
    {
        internal string Id = "", Role = "", Town = "", Name = "", Title = "", Family = "", Kit = "", Body = "", Prop = "", Archetype = "S", Move = "stand", Ground = "terrain";
        /// <summary>The town core the post lies in (its "lens"); empty for a post in the countryside. Inside a core the ground is the town's own.</summary>
        internal string Lens = "";
        internal bool Female;
        internal float X, Y, Z, Yaw;
        internal int Home, Walk;
        /// <summary>A person an admin placed (PlacedPeople), not one of the NPC file's.</summary>
        internal bool Placed;
        /// <summary>Y is world metres (a placed person's), not metres above the water.</summary>
        internal bool AbsoluteY;
        /// <summary>It does not move about at all (a placed person set to "stand").</summary>
        internal bool Still;
        /// <summary>Its roam radius in metres, in place of the one its ranges give (0: the ranges').</summary>
        internal float RoamMetres;
        internal string DisplayName => Title.Length > 0 ? Name + " " + Title : Name;
    }

    /// <summary>A town: its bounds (rectangles in world metres: x, z, half x, half z). The NPCs that move about keep inside them.</summary>
    internal sealed class TownDef
    {
        internal string Id = "", Name = "";
        internal readonly List<float[]> Zone = new List<float[]>();
        internal int Npcs;

        internal bool Contains(Vector3 p)
        {
            foreach (float[] r in Zone)
                if (Mathf.Abs(p.x - r[0]) <= r[2] && Mathf.Abs(p.z - r[1]) <= r[3]) return true;
            return false;
        }
    }

    // THE TOWN NPCS' TABLE ON THE SERVER. The world's NPC file (peonspeasants-npcs.json) lists each town NPC's post: its role, name, body and place in world
    // metres, and each town's bounds. A world keeps its own copy in its save folder (worlds_local/<world>/), taken from a map folder (MapFolder) only while
    // the world has never been saved: an older world never gets NPCs that its map was not made for. Only the server reads it.
    internal sealed class NpcTable
    {
        internal const string FileName = "peonspeasants-npcs.json";

        internal readonly List<TownDef> Towns = new List<TownDef>();
        internal readonly List<NpcDef> Npcs = new List<NpcDef>();
        internal readonly Dictionary<string, NpcDef> ById = new Dictionary<string, NpcDef>(StringComparer.Ordinal);
        /// <summary>The file's landmass and era labels: free text, compared with the routes file's so that a routes file made for another map is not used.</summary>
        internal string Landmass = "", Era = "";
        /// <summary>A number from the file's text: it goes into every seeded NPC (PeonsPeasants_Rev), so a later pass can tell which file made it.</summary>
        internal int Revision;

        private readonly Dictionary<long, List<NpcDef>> _npcsByZone = new Dictionary<long, List<NpcDef>>();

        private static long Key(int zx, int zy) => ((long)zx << 32) ^ (uint)zy;
        internal static int ZoneOf(float metres) => Mathf.FloorToInt((metres + 32f) / 64f);

        private static readonly List<NpcDef> NoNpcs = new List<NpcDef>();

        internal List<NpcDef> NpcsIn(int zx, int zy) => _npcsByZone.TryGetValue(Key(zx, zy), out var l) ? l : NoNpcs;

        /// <summary>Adds an NPC (or puts it in place of the one with its id): a placed person joins the table this way.</summary>
        internal void Put(NpcDef d)
        {
            if (d == null || d.Id.Length == 0) return;
            Remove(d.Id);
            Npcs.Add(d);
            ById[d.Id] = d;
            long key = Key(ZoneOf(d.X), ZoneOf(d.Z));
            if (!_npcsByZone.TryGetValue(key, out var l)) _npcsByZone[key] = l = new List<NpcDef>();
            l.Add(d);
        }

        /// <summary>Takes an NPC out of the table by id. False when it has none.</summary>
        internal bool Remove(string id)
        {
            if (string.IsNullOrEmpty(id) || !ById.TryGetValue(id, out NpcDef d)) return false;
            ById.Remove(id);
            Npcs.Remove(d);
            long key = Key(ZoneOf(d.X), ZoneOf(d.Z));
            if (_npcsByZone.TryGetValue(key, out var l)) l.Remove(d);
            return true;
        }

        /// <summary>The town whose bounds hold a world point, or null. A point in two towns belongs to the first town listed.</summary>
        internal TownDef TownAt(Vector3 p)
        {
            foreach (TownDef t in Towns)
                if (t.Contains(p)) return t;
            return null;
        }

        internal TownDef Town(string id)
        {
            foreach (TownDef t in Towns)
                if (t.Id == id) return t;
            return null;
        }

        internal static NpcTable Parse(string json)
        {
            var root = NpcJson.Obj(NpcJson.Parse(json));
            int format = NpcJson.Int(root, "format");
            if (format != 1) throw new FormatException($"the NPC file is format {format}; Peons & Peasants reads format 1");
            var t = new NpcTable { Landmass = NpcJson.Str(root, "landmass"), Era = NpcJson.Str(root, "era"), Revision = Fnv(json) };
            foreach (object o in NpcJson.Arr(root.TryGetValue("towns", out object tv) ? tv : null))
            {
                var j = NpcJson.Obj(o);
                var town = new TownDef { Id = NpcJson.Str(j, "id"), Name = NpcJson.Str(j, "name"), Npcs = NpcJson.Int(j, "npcs") };
                foreach (object r in NpcJson.Arr(j.TryGetValue("zone", out object zv) ? zv : null))
                {
                    var a = NpcJson.Arr(r);
                    if (a.Count >= 4 && a[0] is double && a[1] is double && a[2] is double && a[3] is double)
                        town.Zone.Add(new[] { (float)(double)a[0], (float)(double)a[1], (float)(double)a[2], (float)(double)a[3] });
                }
                t.Towns.Add(town);
            }
            foreach (object o in NpcJson.Arr(root.TryGetValue("npcs", out object nv) ? nv : null))
            {
                var j = NpcJson.Obj(o);
                var d = new NpcDef
                {
                    Id = NpcJson.Str(j, "id"), Role = NpcJson.Str(j, "role"), Town = NpcJson.Str(j, "town"), Name = NpcJson.Str(j, "name"), Title = NpcJson.Str(j, "title"),
                    Female = NpcJson.Bool(j, "female"), Family = NpcJson.Str(j, "family"), Kit = NpcJson.Str(j, "kit"), Body = NpcJson.Str(j, "body"), Prop = NpcJson.Str(j, "prop"),
                    Archetype = NpcJson.Str(j, "archetype", "S"), Move = NpcJson.Str(j, "move", "stand"), Ground = NpcJson.Str(j, "ground", "terrain"), Lens = NpcJson.Str(j, "lens"),
                    X = (float)NpcJson.Num(j, "x"), Y = (float)NpcJson.Num(j, "y"), Z = (float)NpcJson.Num(j, "z"), Yaw = (float)NpcJson.Num(j, "yaw"),
                    Home = NpcJson.Int(j, "home"), Walk = NpcJson.Int(j, "walk"),
                };
                if (d.Id.Length == 0 || t.ById.ContainsKey(d.Id)) continue;
                t.Npcs.Add(d);
                t.ById[d.Id] = d;
                long key = Key(ZoneOf(d.X), ZoneOf(d.Z));
                if (!t._npcsByZone.TryGetValue(key, out var l)) t._npcsByZone[key] = l = new List<NpcDef>();
                l.Add(d);
            }
            return t;
        }

        private static int Fnv(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s) { h ^= c; h *= 16777619; }
                return (int)(h & 0x7fffffff);
            }
        }

        // ---- the world's own copy ------------------------------------------------------------------------------------------------------

        private static NpcTable _current;
        private static string _world;
        private static bool _reported;

        /// <summary>
        /// This world's NPC table; null when the world has none (a world made before the file), when no world is loaded, and on a client that joined
        /// somebody else's world: only the machine that runs the world reads the file and, for a new world, takes its copy.
        /// </summary>
        internal static NpcTable Current
        {
            get
            {
                if (ZNet.instance == null || !ZNet.instance.IsServer()) return null;
                World world = ZNet.World;
                if (world == null || world.m_menu) return null;
                if (_world != world.m_worldName) Load(world);
                return _current;
            }
        }

        private static void Load(World world)
        {
            _world = world.m_worldName;
            _current = null;
            _reported = false;
            string dir = null;
            try
            {
                dir = world.GetSaveDirectory(world.m_fileSource);
                string own = Path.Combine(dir, FileName);
                if (!File.Exists(own))
                {
                    string source = MapFolder.DirectoryFor(FileName, out string where);
                    string file = source != null ? Path.Combine(source, FileName) : null;
                    if (file == null || !File.Exists(file))
                        Report($"[npcs] world \"{_world}\": no {FileName} here or in a map folder (looked in: {MapFolder.Describe()}); only the people placed by hand");
                    else if (WasSaved(dir))
                        Report($"[npcs] world \"{_world}\" was made before its NPC file: only the people placed by hand (the file's NPCs come only with a new world from {where})");
                    else
                    {
                        Directory.CreateDirectory(dir);
                        File.Copy(file, own);
                        Plugin.Log.LogInfo($"[npcs] world \"{_world}\" is new: NPC file copied from {file}");
                    }
                }
                if (File.Exists(own))
                {
                    _current = Parse(File.ReadAllText(own));
                    Report($"[npcs] world \"{_world}\": {_current.Npcs.Count} NPCs in {_current.Towns.Count} towns from {own} (revision {_current.Revision})");
                }
            }
            catch (Exception e)
            {
                _current = null;
                Plugin.Log.LogError($"[npcs] could not read the NPC file of world \"{_world}\": {e.Message}");
            }
            // a world without the file (or whose file could not be read) still has the people an admin placed: an empty table carries them
            if (_current == null) _current = new NpcTable();
            if (dir != null) PlacedPeople.Load(dir, _current);
        }

        private static void Report(string line)
        {
            if (_reported) return;
            _reported = true;
            Plugin.Log.LogInfo(line);
        }

        // a world folder with any database or chunk file has been saved at least once
        private static bool WasSaved(string dir)
        {
            if (!Directory.Exists(dir)) return false;
            foreach (string f in Directory.GetFiles(dir))
            {
                string n = Path.GetFileName(f);
                if (n.EndsWith(".db2", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".db", StringComparison.OrdinalIgnoreCase)
                    || n.EndsWith(".chunk", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".chunks", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
