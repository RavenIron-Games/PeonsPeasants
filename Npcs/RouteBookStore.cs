using System;
using System.Collections.Generic;
using System.IO;

namespace PeonsPeasants.Npcs
{
    // THE ROUTES FILE ON THE SERVER (peonspeasants-routes.json): the towns' streets and the roads between them, for the same map as the world's NPC file
    // (the same landmass and era labels as its peonspeasants-npcs.json). It is read from the world's own folder when the world has a copy, else from a map
    // folder (MapFolder): it is derived data, not a record of what the world was made with, so a newer file reaches a world that already exists. Only the
    // machine that runs the world reads it; a client never has the book (RouteNet).
    // A file whose landmass or era is not the NPC table's, or none at all, means no walkers and no complaint but one line in the log.
    internal static class RouteBookStore
    {
        internal const string FileName = "peonspeasants-routes.json";

        private static RouteBook _current;
        private static string _world;
        private static bool _reported;

        /// <summary>A book a test driver puts in place of the world's (a run with no NPC table); null in play.</summary>
        internal static RouteBook Override = null;      // set by reflection (a test driver): the compiler cannot see that

        /// <summary>This world's routes; null when this machine does not run the world, the world has no NPC table, or no routes file fits it.</summary>
        internal static RouteBook Current
        {
            get
            {
                if (Override != null) return Override;
                NpcTable table = NpcTable.Current;
                if (table == null) { _world = null; _current = null; return null; }
                World world = ZNet.World;
                if (world == null) return null;
                if (_world != world.m_worldName) Load(world, table);
                return _current;
            }
        }

        private static void Load(World world, NpcTable table)
        {
            _world = world.m_worldName;
            _current = null;
            _reported = false;
            try
            {
                string own = Path.Combine(world.GetSaveDirectory(world.m_fileSource), FileName);
                string file = File.Exists(own) ? own : MapFolder.FileFor(FileName);
                if (file == null) { Report($"[routes] world \"{_world}\": no {FileName} in its folder or a map folder (looked in: {MapFolder.Describe()}): no town wanderers, no world walkers"); return; }
                RouteBook book = RouteBook.From(Read(File.ReadAllText(file)));
                if (!string.Equals(book.Landmass, table.Landmass, StringComparison.Ordinal) || !string.Equals(book.Era, table.Era, StringComparison.Ordinal))
                {
                    Report($"[routes] {file} is for {book.Landmass}/{book.Era}, this world's NPC table is {table.Landmass}/{table.Era}: not used");
                    return;
                }
                // only NPCs the table has, and towns it has
                int dropped = 0;
                var extraIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (RouteExtra x in book.Extras) extraIds.Add(x.Id);
                foreach (string id in new List<string>(book.Walkers.Keys))
                    if (!table.ById.ContainsKey(id) && !extraIds.Contains(id)) { book.Walkers.Remove(id); dropped++; }
                _current = book;
                int world2 = 0;
                foreach (RouteWalker w in book.Walkers.Values) if (w.World) world2++;
                Report($"[routes] world \"{_world}\": {book.Nodes.Count} nodes, {book.Edges.Count} edges, {book.Walkers.Count - world2 - book.Extras.Count} town wanderers and {world2} world walkers from {file}"
                       + (book.Extras.Count > 0 ? $" ({book.Extras.Count} generic townsfolk it could add)" : "") + (dropped > 0 ? $" ({dropped} NPCs the table does not have, left out)" : ""));
            }
            catch (Exception e)
            {
                _current = null;
                Plugin.Log.LogError($"[routes] could not read the routes file of world \"{_world}\": {e.Message}");
            }
        }

        private static void Report(string line)
        {
            if (_reported) return;
            _reported = true;
            Plugin.Log.LogInfo(line);
        }

        internal static RouteData Read(string json)
        {
            var root = NpcJson.Obj(NpcJson.Parse(json));
            if (NpcJson.Int(root, "format") != 1) throw new FormatException("the routes file is not format 1");
            var d = new RouteData { Landmass = NpcJson.Str(root, "landmass"), Era = NpcJson.Str(root, "era") };
            foreach (object o in NpcJson.Arr(root.TryGetValue("nodes", out object nv) ? nv : null))
            {
                var j = NpcJson.Obj(o);
                d.Nodes.Add((NpcJson.Str(j, "id"), NpcJson.Str(j, "town"), NpcJson.Str(j, "kind") == "centre", (float)NpcJson.Num(j, "x"), (float)NpcJson.Num(j, "z")));
            }
            foreach (object o in NpcJson.Arr(root.TryGetValue("edges", out object ev) ? ev : null))
            {
                var j = NpcJson.Obj(o);
                var pts = NpcJson.Arr(j.TryGetValue("pts", out object pv) ? pv : null);
                var f = new float[pts.Count];
                for (int i = 0; i < f.Length; i++) f[i] = pts[i] is double v ? (float)v : 0f;
                d.Edges.Add((NpcJson.Str(j, "a"), NpcJson.Str(j, "b"), NpcJson.Str(j, "kind") == "road", f));
            }
            foreach (object o in NpcJson.Arr(root.TryGetValue("extras", out object xv) ? xv : null))
            {
                var j = NpcJson.Obj(o);
                d.Extras.Add(new RouteExtra { Id = NpcJson.Str(j, "id"), Town = NpcJson.Str(j, "town"), Name = NpcJson.Str(j, "name"), Female = NpcJson.Bool(j, "female"), X = (float)NpcJson.Num(j, "x"), Z = (float)NpcJson.Num(j, "z") });
            }
            foreach (object o in NpcJson.Arr(root.TryGetValue("walkers", out object wv) ? wv : null))
            {
                var j = NpcJson.Obj(o);
                d.Walkers.Add(new RouteWalker { Id = NpcJson.Str(j, "id"), Town = NpcJson.Str(j, "town"), Role = NpcJson.Str(j, "role"), World = NpcJson.Str(j, "kind") == "world", Piece = NpcJson.Int(j, "piece") });
            }
            return d;
        }
    }
}
