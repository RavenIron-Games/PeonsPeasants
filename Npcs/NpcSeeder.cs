using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE NPCS IN THE WORLD. The server seeds them when Valheim generates a zone, the way vanilla seeds the zone's own controller: in a ZoneSystem.PlaceZoneCtrl postfix, so it happens once per zone and world and the NPCs are saved with the world.
    // An NPC is DATA ONLY here: a persistent ZDO written key by key, never an instantiated object. A dedicated server pins its reference position a
    // million metres away and instantiates nothing, so authoring the ZDO is the only way an NPC can come into being there. The clients instantiate it from the ZDO when they come near, and the engine hands a persistent ZDO to the nearest peer.
    //
    // The recipe, each line a trap met before:
    //   - ZDOMan.CreateNewZDO does not store the prefab hash: SetPrefab is a separate call;
    //   - only a persistent ZDO is ever given an owner by the engine, and ZNetView.Awake does not apply m_persistent to a ZDO it adopts: set it here;
    //   - an NPC is keyed by the string id it carries, never by its ZDOID (a ZDOID is renumbered when a world loads);
    //   - nothing may escape the postfix: an exception there would abort SpawnZone before SetZoneGenerated, and the zone would be generated again;
    //   - a prefab the clients cannot resolve is retried by them for ever, so a missing prefab is checked here and the NPC is skipped, loudly.
    internal static class NpcSeeder
    {
        [HarmonyPatch(typeof(ZoneSystem), "PlaceZoneCtrl")]
        internal static class SeedPatch
        {
            private static void Postfix(Vector2s zoneID, ZoneSystem.SpawnMode mode)
            {
                if (mode != ZoneSystem.SpawnMode.Full && mode != ZoneSystem.SpawnMode.Ghost) return;
                try
                {
                    SeedZone(zoneID.x, zoneID.y);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError($"[npcs] zone {zoneID.x},{zoneID.y}: its NPCs were not seeded: {e}");
                }
            }
        }

        private static int _seeded, _skipped, _zones;
        private static string _seededWorld;

        private static int Hash(string prefab) => prefab.GetStableHashCode();

        internal static bool IsNpcPrefab(int hash) => hash == NpcPrefabHash.Stander || hash == NpcPrefabHash.StanderFemale;

        // ---- seeding a zone -----------------------------------------------------------------------------------------------------------------

        internal static void SeedZone(int zx, int zy)
        {
            if (!PeonsConfig.NpcsEnabled.Value || ZDOMan.instance == null || ZNetScene.instance == null) return;
            // loaded at the first zone of a world, so a new world takes its copy of the NPC file before it can be saved
            NpcTable table = NpcTable.Current;
            if (table == null) return;
            if (_seededWorld != ZNet.World?.m_worldName) { _seededWorld = ZNet.World?.m_worldName; _seeded = _skipped = _zones = 0; _groundGap = 0f; }
            var npcs = table.NpcsIn(zx, zy);
            if (npcs.Count == 0) return;

            // the ids already in this zone (a zone a world tool regenerates keeps the NPCs of its first generation): an NPC is never made twice
            var here = IdsIn(zx, zy);
            int made = 0;
            foreach (NpcDef d in npcs)
            {
                if (here.Contains(d.Id)) { _skipped++; continue; }
                if (CreateStander(table, d) != null) made++;
            }
            _seeded += made;
            _zones++;
            if (PeonsConfig.NpcDiagnostics.Value || _zones <= 3)
                Plugin.Log.LogInfo($"[npcs] zone {zx},{zy}: {made} NPC(s) seeded ({npcs.Count} in the table); {_seeded} in all this session in {_zones} zone(s); "
                    + $"town ground vs the world's at the posts: up to {_groundGap:0.0} m");
        }

        private static HashSet<string> IdsIn(int zx, int zy)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<ZDO>();
            ZDOMan.instance.FindSectorObjects(new Vector2s(zx, zy), new SimulationDistance(0, 0, true), list);
            foreach (ZDO z in list)
                if (IsNpcPrefab(z.GetPrefab())) ids.Add(z.GetString(NpcKeys.Id, ""));
            return ids;
        }

        // the world's own ground (the world generator's height) at a point. Inside a town core the clients' ground may be the town's own instead (a world
        // mod's town layer, which the file's heights follow), and the two can differ by metres on a slope: _groundGap keeps the largest
        private static float WaterY => ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
        private static float GroundY(float x, float z) => WorldGenerator.instance != null ? WorldGenerator.instance.GetHeight(x, z) : WaterY;

        /// <summary>The world's own ground height at a point (the world generator's): what a walker the server moves is put at.</summary>
        internal static float GroundHeightAt(float x, float z) => GroundY(x, z);

        /// <summary>Where a stander's post is in this world (y in world metres), as the seeder puts it; PeonsNpcs.All() reports the same.</summary>
        internal static float PostY(NpcDef d) => d.AbsoluteY ? d.Y : d.Ground == "terrain" && d.Lens.Length == 0 ? GroundY(d.X, d.Z) + 0.05f : WaterY + d.Y;

        private static float _groundGap;
        private static void NoteGap(float townY, float worldY) => _groundGap = Mathf.Max(_groundGap, Mathf.Abs(townY - worldY));

        // ---- one NPC ------------------------------------------------------------------------------------------------------------------------

        /// <summary>Authors a persistent ZDO: the prefab, the place, and keys the caller fills in. Null when the prefab is not registered.</summary>
        private static ZDO Author(string prefab, Vector3 pos, float yaw, Action<ZDO> keys)
        {
            int hash = Hash(prefab);
            if (!ZNetScene.instance.HasPrefab(hash))
            {
                Plugin.Log.LogWarning($"[npcs] prefab {prefab} is not registered: its NPCs are skipped");
                return null;
            }
            ZDO z = ZDOMan.instance.CreateNewZDO(pos, hash);
            z.SetPrefab(hash);                                    // CreateNewZDO does not store it
            z.SetPosition(pos);
            z.SetRotation(Quaternion.Euler(0f, yaw, 0f));
            z.Persistent = true;                                  // ZNetView.Awake does not re-apply the prefab's flag to a ZDO it adopts
            z.Distant = false;
            z.Type = ZDO.ObjectType.Default;
            keys(z);
            ZDOMan.instance.SetDirtySector(z);
            return z;
        }

        internal static ZDO CreateStander(NpcTable table, NpcDef d)
        {
            // the post's height: a floor, a fixed height the file gives, and the ground inside a town core (the town's own, see GroundY) are metres above the
            // water as the file has them; open ground outside a core is the world's own
            bool onGround = d.Ground == "terrain" && d.Lens.Length == 0;
            float y = PostY(d);
            if (!onGround && d.Ground == "terrain") NoteGap(y, GroundY(d.X, d.Z));
            // a post on the ground under the sea is no post: the NPC would stand on the seabed
            if (onGround && y < WaterY - 0.5f)
            {
                Plugin.Log.LogWarning($"[npcs] {d.Id} would stand under water at ({d.X:0}, {d.Z:0}): not seeded");
                return null;
            }
            return Author(d.Female ? NpcKeys.StanderFemale : NpcKeys.Stander, new Vector3(d.X, y, d.Z), d.Yaw, z =>
            {
                z.Set(NpcKeys.Id, d.Id);
                z.Set(NpcKeys.Name, d.Name);
                z.Set(NpcKeys.Title, d.Title);
                z.Set(NpcKeys.Role, d.Role);
                z.Set(NpcKeys.Town, d.Town);
                z.Set(NpcKeys.Body, d.Body);
                z.Set(NpcKeys.Family, d.Family);
                z.Set(NpcKeys.Female, d.Female);
                z.Set(NpcKeys.Ground, d.Ground);
                z.Set(NpcKeys.Rev, table != null ? table.Revision : 0);
                NpcMotion.Write(z, table, d);                          // how far it moves about its post (the file's walking range)
            });
        }

        /// <summary>
        /// A generic townsperson the routes file adds to a town (NpcMotion, when the world's setting asks): a stander that walks the town's streets from the
        /// first (RoamKind Town). It is not in the NPC table, so other mods and the store do not know it; its talk is the townspeople's. Its name is one of
        /// our own (TownsfolkNames), chosen by its id so it is the same on every load (a name the routes file carries is not used).
        /// </summary>
        internal static ZDO CreateExtra(NpcTable table, RouteExtra e)
        {
            float y = GroundY(e.X, e.Z) + 0.05f;
            if (y < WaterY - 0.5f) return null;
            uint h = 2166136261;
            foreach (char c in e.Id) { h ^= c; h *= 16777619; }
            return Author(e.Female ? NpcKeys.StanderFemale : NpcKeys.Stander, new Vector3(e.X, y, e.Z), h % 360, z =>
            {
                z.Set(NpcKeys.Id, e.Id);
                z.Set(NpcKeys.Name, TownsfolkNames.For(e.Id, e.Female));
                z.Set(NpcKeys.Title, e.Female ? "the townswoman" : "the townsman");
                z.Set(NpcKeys.Role, "Townsperson");
                z.Set(NpcKeys.Town, e.Town);
                z.Set(NpcKeys.Body, e.Female ? "commoner_f" : "commoner_m");
                z.Set(NpcKeys.Family, "Townsperson");
                z.Set(NpcKeys.Female, e.Female);
                z.Set(NpcKeys.Ground, "terrain");
                z.Set(NpcKeys.Rev, table != null ? table.Revision : 0);
                z.Set(NpcKeys.Extra, true);
                z.Set(NpcKeys.RoamKind, (int)RoamKind.Town);
                z.Set(NpcKeys.Roam, RoamRules.RouteRestRadius);
                z.Set(NpcKeys.RoamHome, new Vector3(e.X, y, e.Z));
                z.Set(NpcKeys.RoamRev, RoamRules.Revision);
            });
        }

        /// <summary>Removes the generic townsfolk (NpcKeys.Extra), all of them or, given <paramref name="keep"/>, those whose id it does not name. Returns how many.</summary>
        internal static int RemoveExtras(Func<string, bool> keep = null)
        {
            int n = 0;
            foreach (ZDO z in AllZdos())
            {
                if (!z.GetBool(NpcKeys.Extra, false)) continue;
                if (keep != null && keep(z.GetString(NpcKeys.Id, ""))) continue;
                z.SetOwner(ZDOMan.GetSessionID());                  // DestroyZDO does nothing for a ZDO this peer does not own
                ZDOMan.instance.DestroyZDO(z);
                n++;
            }
            IdCache.Clear();
            return n;
        }

        /// <summary>An NPC for testing, made by an admin command: a stander of either sex, not in the NPC table (PeonsPeasants_NpcTest).</summary>
        internal static ZDO CreateTest(string kind, Vector3 pos, float yaw, string name)
        {
            string stamp = (DateTime.UtcNow.Ticks / 10000L % 1000000L).ToString();
            string id = "test." + stamp;
            bool female = kind == "female" || kind == "f";
            return Author(female ? NpcKeys.StanderFemale : NpcKeys.Stander, pos, yaw, z =>
            {
                z.Set(NpcKeys.Id, id);
                z.Set(NpcKeys.Name, name);
                z.Set(NpcKeys.Title, "the tester");
                z.Set(NpcKeys.Role, "Tester");
                z.Set(NpcKeys.Town, "test");
                z.Set(NpcKeys.Family, "Services");
                z.Set(NpcKeys.Body, female ? "commoner_f" : "commoner_m");
                z.Set(NpcKeys.Female, female);
                z.Set(NpcKeys.Ground, "terrain");
                z.Set(NpcKeys.Test, true);
                z.Set(NpcKeys.Rev, 0);
            });
        }

        // ---- finding NPCs by id -------------------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, ZDOID> IdCache = new Dictionary<string, ZDOID>(StringComparer.Ordinal);
        private static float _scanned = -100f;

        /// <summary>The live ZDO of an NPC by its id: a cache of one scan of the server's ZDOs, rescanned at most every five seconds on a miss.</summary>
        internal static bool TryFindZdo(string id, out ZDO zdo)
        {
            zdo = null;
            if (ZDOMan.instance == null || string.IsNullOrEmpty(id)) return false;
            if (IdCache.TryGetValue(id, out ZDOID zid))
            {
                zdo = ZDOMan.instance.GetZDO(zid);
                if (zdo != null && zdo.IsValid()) return true;
                IdCache.Remove(id);
                zdo = null;
            }
            if (Time.realtimeSinceStartup - _scanned < 5f) return false;
            _scanned = Time.realtimeSinceStartup;
            IdCache.Clear();
            foreach (ZDO z in ZDOMan.instance.m_objectsByID.Values)
                if (IsNpcPrefab(z.GetPrefab()))
                {
                    string zi = z.GetString(NpcKeys.Id, "");
                    if (zi.Length > 0) IdCache[zi] = z.m_uid;
                }
            if (!IdCache.TryGetValue(id, out zid)) return false;
            zdo = ZDOMan.instance.GetZDO(zid);
            return zdo != null && zdo.IsValid();
        }

        /// <summary>Every NPC ZDO in the world (both prefabs): for the admin commands.</summary>
        internal static List<ZDO> AllZdos()
        {
            var list = new List<ZDO>();
            if (ZDOMan.instance == null) return list;
            foreach (ZDO z in ZDOMan.instance.m_objectsByID.Values)
                if (IsNpcPrefab(z.GetPrefab())) list.Add(z);
            return list;
        }

        /// <summary>Destroys every NPC ZDO that carries this id (a placed person removed or changed). Returns how many.</summary>
        internal static int DestroyById(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            int n = 0;
            foreach (ZDO z in AllZdos())
            {
                if (!string.Equals(z.GetString(NpcKeys.Id, ""), id, StringComparison.Ordinal)) continue;
                z.SetOwner(ZDOMan.GetSessionID());                  // DestroyZDO does nothing for a ZDO this peer does not own
                ZDOMan.instance.DestroyZDO(z);
                n++;
            }
            IdCache.Clear();
            return n;
        }

        /// <summary>Removes every NPC an admin command made (PeonsPeasants_NpcTest). Returns how many.</summary>
        internal static int ClearTests()
        {
            int n = 0;
            foreach (ZDO z in AllZdos())
            {
                if (!z.GetBool(NpcKeys.Test, false)) continue;
                z.SetOwner(ZDOMan.GetSessionID());                  // DestroyZDO does nothing for a ZDO this peer does not own
                ZDOMan.instance.DestroyZDO(z);
                n++;
            }
            IdCache.Clear();
            return n;
        }
    }
}
