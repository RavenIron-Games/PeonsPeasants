using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // PEOPLE PLACED BY HAND, ON THE SERVER. An admin places a townsperson of any placeable role (RoleCatalog) with an Infinity Hammer tool or a pp_ command;
    // the request comes to the server (PlaceNet), which alone decides: only an admin (the server's adminlist.txt, or the host) may place, remove or change
    // anyone, and only people placed by hand: the NPC file's people are never touched.
    //
    // A placed person is kept in the world's own folder (beside the world's copy of the NPC file) as peonspeasants-placed.json, and joins the in-memory NPC
    // table as an NpcDef (Placed) on load and on every change, so it is seeded, walked, greeted, hovered, given its shop and listed exactly as the file's
    // people are (NpcSeeder, NpcMotion, PeonsNpcs.All/TryGet, the store). A person placed in a zone already generated is seeded at once; one removed has its
    // ZDO destroyed at once; one changed is destroyed and seeded again with its new keys.
    //
    // 9L: what the server answers is ENGLISH (it travels to the admin's machine, a 0.1.1 client reads it as it is, and the console and the log
    // print it). Each line is built from its "pp_wire_" English (PeonsText.En), so the admin's machine can match it back to its key and show the
    // line on screen in the admin's language (PlaceCommands.RPC_Answer, PeonsText.FromWire). The words in the holes (ids, names, roles) go as they are.
    internal static class PlacedPeople
    {
        internal const string FileName = "peonspeasants-placed.json";

        // what Spawn adds to an answer when the person is not standing there yet (English, as the whole answer is)
        private const string SeedLater = " (they appear when that ground is first visited)", SeedFailed = " (but could not be seeded: see the server's log)";

        private static PlacedFile _file;
        private static string _path;
        private static NpcTable _table;

        /// <summary>The people placed in this world (server); empty elsewhere.</summary>
        internal static IReadOnlyList<PlacedPerson> All
        {
            get
            {
                NpcTable t = NpcTable.Current;   // loads the world's table and, with it, its placed people
                return t != null && _file != null && ReferenceEquals(t, _table) ? _file.People : (IReadOnlyList<PlacedPerson>)Array.Empty<PlacedPerson>();
            }
        }

        // ---- the file ------------------------------------------------------------------------------------------------------------------------

        /// <summary>From NpcTable.Load: reads the world's placed people and puts them into its table.</summary>
        internal static void Load(string worldDir, NpcTable table)
        {
            _table = table;
            _path = Path.Combine(worldDir, FileName);
            _file = new PlacedFile();
            try
            {
                if (File.Exists(_path)) _file = PlacedFile.Parse(File.ReadAllText(_path));
            }
            catch (Exception e)
            {
                // a file we cannot read is never written over: this session places nothing (Writable)
                Plugin.Log.LogError($"[place] {_path} could not be read ({e.Message}): placing is off for this session, and the file is left as it is");
                _file = null;
                return;
            }
            foreach (PlacedPerson p in _file.People) table.Put(ToDef(p, table));
            if (_file.People.Count > 0) Plugin.Log.LogInfo($"[place] {_file.People.Count} people placed by hand, from {_path}");
        }

        private static bool Writable => _file != null && _path != null;

        private static void Save()
        {
            string tmp = _path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            File.WriteAllText(tmp, _file.ToJson());
            if (File.Exists(_path)) File.Replace(tmp, _path, null);
            else File.Move(tmp, _path);
        }

        /// <summary>A placed person as the table holds it.</summary>
        internal static NpcDef ToDef(PlacedPerson p, NpcTable table)
        {
            RoleSpec spec = RoleCatalog.Spec(p.Role);
            string roam = PlaceArgs.Roam(p.Roam) ?? RoleCatalog.DefaultRoam(p.Role);
            return new NpcDef
            {
                Id = p.Id, Role = p.Role, Town = p.Town ?? "", Name = p.Name, Title = RoleCatalog.Title(p.Role, p.Female), Family = spec.Family,
                Kit = spec.Kit, Body = BodyChoice.Handles(p.Body) ? p.Body : RoleCatalog.BodyKey(p.Role, p.Female), Female = p.Female,
                Move = roam == "wander" ? "wander" : "stand", Ground = "floor", Placed = true, AbsoluteY = true, Still = roam == "stand",
                RoamMetres = roam == "wander" ? 30f : 6f,
                X = p.X, Y = p.Y, Z = p.Z, Yaw = p.Yaw,
            };
        }

        // ---- what an admin asks for (PlaceNet hands each request here, on the server, after the admin check) --------------------------------------

        /// <summary>The roles an admin may place on this server: the vendor table's shops and the catalogue's townsfolk.</summary>
        internal static List<string> PlaceableRoles() =>
            RoleCatalog.Placeable(Vendors.VendorTable.Current != null ? Vendors.VendorTable.Current.roles.Keys : null);

        internal static string Place(Dictionary<string, string> kv, out bool ok)
        {
            ok = false;
            NpcTable table = NpcTable.Current;
            if (table == null) return PeonsText.En("pp_wire_no_world");
            if (!Writable) return PeonsText.En("pp_wire_unreadable_place", FileName);
            string role = RoleCatalog.Find(PlaceArgs.Get(kv, "role") ?? PlaceArgs.Get(kv, "#1"), PlaceableRoles());
            if (role == null) return PeonsText.En("pp_wire_unknown_role", PlaceArgs.Get(kv, "role") ?? PlaceArgs.Get(kv, "#1"));
            if (!PlaceArgs.TryFloat(kv, "x", out float x) || !PlaceArgs.TryFloat(kv, "z", out float z)) return PeonsText.En("pp_wire_needs_xz");
            float y = PlaceArgs.TryFloat(kv, "y", out float yy) ? yy : NpcSeeder.GroundHeightAt(x, z) + 0.05f;
            float yaw = PlaceArgs.TryFloat(kv, "a", out float a) ? a : 0f;
            string id = _file.NewId();
            bool female = PlaceArgs.TryBool(kv, "female", out bool f) ? f : RoleCatalog.FemaleFor(id);
            string name = PlaceArgs.CleanName(PlaceArgs.Get(kv, "name"));
            var p = new PlacedPerson
            {
                Id = id, Role = role, Female = female, Name = name.Length > 0 ? name : TownsfolkNames.For(id, female),
                Body = RoleCatalog.BodyKey(role, female), Roam = PlaceArgs.Roam(PlaceArgs.Get(kv, "roam")) ?? RoleCatalog.DefaultRoam(role),
                Town = table.TownAt(new Vector3(x, 0f, z))?.Id ?? "", X = x, Y = y, Z = z, Yaw = yaw,
            };
            _file.People.Add(p);
            if (!TrySave(out string why)) { _file.People.Remove(p); return why; }
            NpcDef d = ToDef(p, table);
            table.Put(d);
            string seeded = Spawn(table, d);
            ok = true;
            string key = seeded == SeedLater ? "pp_wire_placed_later" : seeded == SeedFailed ? "pp_wire_placed_unseeded" : "pp_wire_placed";
            return PeonsText.En(key, p.Id, p.DisplayName, role + (p.Town.Length > 0 ? ", " + p.Town : "") + ", " + p.Roam);
        }

        internal static string RemoveAt(Dictionary<string, string> kv, out bool ok, out string armed)
        {
            ok = false;
            armed = "";
            if (NpcTable.Current == null) return PeonsText.En("pp_wire_no_world");
            if (!PlaceArgs.TryFloat(kv, "x", out float x) || !PlaceArgs.TryFloat(kv, "z", out float z)) return PeonsText.En("pp_wire_needs_xz");
            PlacedPerson p = PlacedPick.Nearest(All, x, z);
            if (p == null) return PeonsText.En("pp_wire_nobody_near", PlacedPick.Reach.ToString("0", CultureInfo.InvariantCulture), F(x), F(z));
            // the client says which person its first use armed; only the same person, aimed at again within the confirm time, goes
            if (!string.Equals(PlaceArgs.Get(kv, "confirm"), p.Id, StringComparison.Ordinal))
            {
                armed = p.Id;
                return PeonsText.En("pp_wire_remove_confirm", p.DisplayName, p.Id, PlacedPick.ConfirmSeconds.ToString("0", CultureInfo.InvariantCulture));
            }
            return Remove(p.Id, out ok);
        }

        internal static string Remove(string id, out bool ok)
        {
            ok = false;
            NpcTable table = NpcTable.Current;
            if (table == null) return PeonsText.En("pp_wire_no_world");
            if (!Writable) return PeonsText.En("pp_wire_unreadable_remove", FileName);
            PlacedPerson p = _file.Find(id);
            if (p == null) return table.ById.ContainsKey(id ?? "") ? PeonsText.En("pp_wire_from_file_remove", id) : PeonsText.En("pp_wire_nobody_called", id);
            _file.People.Remove(p);
            if (!TrySave(out string why)) { _file.People.Add(p); return why; }
            table.Remove(p.Id);
            int gone = NpcSeeder.DestroyById(p.Id);
            ok = true;
            return gone > 0 ? PeonsText.En("pp_wire_removed", p.Id, p.DisplayName) : PeonsText.En("pp_wire_removed_unseeded", p.Id, p.DisplayName);
        }

        internal static string EditAt(Dictionary<string, string> kv, out bool ok)
        {
            ok = false;
            if (NpcTable.Current == null) return PeonsText.En("pp_wire_no_world");
            if (!PlaceArgs.TryFloat(kv, "x", out float x) || !PlaceArgs.TryFloat(kv, "z", out float z)) return PeonsText.En("pp_wire_needs_xz");
            PlacedPerson p = PlacedPick.Nearest(All, x, z);
            if (p == null) return PeonsText.En("pp_wire_nobody_near", PlacedPick.Reach.ToString("0", CultureInfo.InvariantCulture), F(x), F(z));
            ok = true;
            // a record's own line and a command to type: shown as they are, in every language
            return Describe(p) + "\nChange with: pp_set " + p.Id + " name=<name> role=<role> female=0/1 body=<body> roam=stand|pace|wander";
        }

        internal static string Set(Dictionary<string, string> kv, out bool ok)
        {
            ok = false;
            NpcTable table = NpcTable.Current;
            if (table == null) return PeonsText.En("pp_wire_no_world");
            if (!Writable) return PeonsText.En("pp_wire_unreadable_change", FileName);
            string id = PlaceArgs.Get(kv, "id") ?? PlaceArgs.Get(kv, "#1");
            PlacedPerson p = _file.Find(id);
            if (p == null) return table.ById.ContainsKey(id ?? "") ? PeonsText.En("pp_wire_from_file_change", id) : PeonsText.En("pp_wire_nobody_called", id);
            var was = new PlacedPerson { Id = p.Id, Role = p.Role, Name = p.Name, Female = p.Female, Body = p.Body, Roam = p.Roam, Town = p.Town, X = p.X, Y = p.Y, Z = p.Z, Yaw = p.Yaw };
            bool autoBody = p.Body == RoleCatalog.BodyKey(p.Role, p.Female);
            var changed = new List<string>();
            string roleWord = PlaceArgs.Get(kv, "role");
            if (roleWord != null)
            {
                string role = RoleCatalog.Find(roleWord, PlaceableRoles());
                if (role == null) return PeonsText.En("pp_wire_unknown_role", roleWord);
                p.Role = role;
                changed.Add("role");
            }
            if (kv.ContainsKey("female"))
            {
                if (!PlaceArgs.TryBool(kv, "female", out bool f)) return PeonsText.En("pp_wire_female_takes");
                p.Female = f;
                changed.Add("sex");
            }
            string name = PlaceArgs.Get(kv, "name");
            if (name != null)
            {
                name = PlaceArgs.CleanName(name);
                p.Name = name.Length > 0 ? name : TownsfolkNames.For(p.Id, p.Female);
                changed.Add("name");
            }
            string body = PlaceArgs.Get(kv, "body");
            if (body != null)
            {
                if (!BodyChoice.Handles(body)) return PeonsText.En("pp_wire_unknown_body", body, string.Join(", ", BodyChoice.Assets.Keys.OrderBy(k => k, StringComparer.Ordinal)));
                p.Body = body;
                changed.Add("body");
            }
            else if (autoBody) p.Body = RoleCatalog.BodyKey(p.Role, p.Female);   // a body never chosen by hand follows the role and the sex
            string roamWord = PlaceArgs.Get(kv, "roam");
            if (roamWord != null)
            {
                string roam = PlaceArgs.Roam(roamWord);
                if (roam == null) return PeonsText.En("pp_wire_roam_takes");
                p.Roam = roam;
                changed.Add("roam");
            }
            if (changed.Count == 0) return PeonsText.En("pp_wire_nothing_to_change", "pp_set " + p.Id + " name=<name> role=<role> female=0/1 body=<body> roam=stand|pace|wander");
            if (!TrySave(out string why))
            {
                int i = _file.People.IndexOf(p);
                _file.People[i] = was;
                return why;
            }
            NpcSeeder.DestroyById(p.Id);
            NpcDef d = ToDef(p, table);
            table.Put(d);
            string seeded = Spawn(table, d);
            ok = true;
            return PeonsText.En("pp_wire_changed", string.Join(", ", changed), Describe(p) + seeded);
        }

        internal static string List(Dictionary<string, string> kv, out bool ok)
        {
            ok = true;
            IReadOnlyList<PlacedPerson> all = All;
            if (all.Count == 0) return PeonsText.En("pp_wire_list_none");
            bool everyone = string.Equals(PlaceArgs.Get(kv, "#1"), "all", StringComparison.OrdinalIgnoreCase) || !kv.ContainsKey("x");
            float radius = PlaceArgs.TryFloat(kv, "r", out float r) ? r : 50f;
            PlaceArgs.TryFloat(kv, "x", out float x);
            PlaceArgs.TryFloat(kv, "z", out float z);
            var rows = all.Select(p => (p, d: Mathf.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z))))
                          .Where(t => everyone || t.d <= radius).OrderBy(t => everyone ? 0f : t.d).ThenBy(t => t.p.Id, StringComparer.Ordinal).ToList();
            var lines = new List<string> { everyone ? PeonsText.En("pp_wire_list_all", rows.Count) : PeonsText.En("pp_wire_list_near", rows.Count, all.Count, radius.ToString("0", CultureInfo.InvariantCulture)) };
            foreach (var (p, d) in rows.Take(60))
                lines.Add($"  {p.Id,-12} {p.DisplayName,-36} {p.Role,-20} {p.Roam,-7}" + (everyone ? $" at ({F(p.X)}, {F(p.Z)})" : $" {d,6:0.0} m"));
            if (rows.Count > 60) lines.Add($"  ... and {rows.Count - 60} more");
            return string.Join("\n", lines);
        }

        // ---- helpers ---------------------------------------------------------------------------------------------------------------------------

        private static bool TrySave(out string why)
        {
            why = null;
            try
            {
                Save();
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[place] could not save {_path}: {e.Message}");
                why = PeonsText.En("pp_wire_save_failed", FileName, e.Message);
                return false;
            }
        }

        // seeds the person now when its zone is already generated (the seeder only seeds a zone as it is generated); later otherwise
        private static string Spawn(NpcTable table, NpcDef d)
        {
            try
            {
                if (ZoneSystem.instance == null || ZDOMan.instance == null || ZNetScene.instance == null) return "";
                var zone = new Vector2s(NpcTable.ZoneOf(d.X), NpcTable.ZoneOf(d.Z));
                if (!ZoneSystem.instance.IsZoneGenerated(zone)) return SeedLater;
                if (NpcSeeder.CreateStander(table, d) == null) return SeedFailed;
                return "";
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[place] seeding {d.Id}: {e}");
                return SeedFailed;
            }
        }

        private static string Describe(PlacedPerson p) =>
            $"{p.Id}: {p.DisplayName} - role {p.Role}, {(p.Female ? "female" : "male")}, body {p.Body}, roam {p.Roam}" +
            $"{(string.IsNullOrEmpty(p.Town) ? "" : ", town " + p.Town)}, at ({F(p.X)}, {F(p.Y)}, {F(p.Z)}) facing {F(p.Yaw)}";

        private static string F(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
