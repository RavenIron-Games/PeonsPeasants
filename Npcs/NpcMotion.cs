using System;
using System.Collections.Generic;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE SERVER'S HALF OF HOW THE NPCS MOVE ABOUT. The clients move a stander (NpcStroll) from three numbers in its ZDO: how it goes about (pace or
    // wander), how far from its home, and where its home is. The numbers come from the NPC file's home and walking ranges (RoamRules.FromRanges) and from
    // the town's bounds (the radius is shortened until a circle of it round the post lies inside the bounds: an NPC never goes out of its town), and only
    // the machine that runs the world has the table they are worked out from (NpcTable.Current), so that machine writes them:
    //
    //   - a stander made now gets them when it is made (NpcSeeder.CreateStander);
    //   - a stander the world already has (a world seeded before a rule changed) gets them once, a few zones a frame from the moment the world is up,
    //     by id from the table. Only a ZDO nobody owns, or this machine owns, is written: a
    //     peer that owns a ZDO sends its whole state, which would put back what a non-owner changed, so one owned elsewhere waits and is tried again.
    //
    // The keys carry RoamRules.Revision, so a later change of the rules is a new revision and every stander is given its roam again.
    internal static class NpcMotion
    {
        private const int ZonesPerFrame = 4;
        private const float StartAfter = 4f, RetryEvery = 15f;
        private const int MaxRetries = 20;

        private static string _world;
        private static List<long> _zones;
        private static int _cursor, _retries;
        private static float _startAt, _retryAt;
        private static int _written, _already;
        private static readonly List<ZDOID> Busy = new List<ZDOID>();
        private static readonly List<ZDO> Scratch = new List<ZDO>();
        private static bool _failed;

        // ---- the numbers ------------------------------------------------------------------------------------------------------------------------

        /// <summary>The kind and radius (metres, before the settings' caps) for a table entry.</summary>
        internal static void Describe(NpcTable table, NpcDef d, out RoamKind kind, out float radius)
        {
            // the routes file names the NPCs that walk the whole town's streets or the roads between towns; the settings are read when the NPC moves, so the
            // keys are written whichever way they are set
            if (d.Still)
            {
                kind = RoamKind.Stand;
                radius = 0f;
                return;
            }
            RouteBook book = RouteBookStore.Current;
            // a walker whose post is no way from the streets or the roads (a post out in the countryside, a kilometre from its town's streets) keeps the roam
            // its ranges give it; with no way to walk it would pace in four metres, which is worse than the wander it had
            if (book != null && book.Walkers.TryGetValue(d.Id, out RouteWalker w) && book.PostReaches(w, d.X, d.Z))
            {
                kind = w.World ? RoamKind.World : RoamKind.Town;
                radius = RoamRules.RouteRestRadius;
                return;
            }
            RoamRules.FromRanges(d.Move, d.Home, d.Walk, d.Lens.Length > 0, out kind, out float metres);
            if (d.RoamMetres > 0f) metres = d.RoamMetres;
            radius = KeepInTown(table, d, metres);
        }

        // shortened, two metres at a time, until a circle round the post lies inside the town's bounds; a post outside them (the countryside round a
        // town) is left to the settings' caps
        private static float KeepInTown(NpcTable table, NpcDef d, float metres)
        {
            TownDef town = table != null ? table.Town(d.Town) : null;
            if (town == null || town.Zone.Count == 0 || !town.Contains(new Vector3(d.X, 0f, d.Z))) return metres;
            for (float r = metres; r > 2f; r -= 2f)
                if (CircleIn(town, d.X, d.Z, r)) return r;
            return 2f;
        }

        private static bool CircleIn(TownDef town, float x, float z, float r)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = i * (Mathf.PI * 2f / 16f);
                if (!town.Contains(new Vector3(x + Mathf.Cos(a) * r, 0f, z + Mathf.Sin(a) * r))) return false;
            }
            return true;
        }

        /// <summary>Writes the roam into a stander's ZDO (the caller owns it, or nobody does).</summary>
        internal static void Write(ZDO z, NpcTable table, NpcDef d)
        {
            Describe(table, d, out RoamKind kind, out float radius);
            Write(z, d, kind, radius);
        }

        private static void Write(ZDO z, NpcDef d, RoamKind kind, float radius)
        {
            // a walker the routes file no longer names (a newer file) is a shopkeeper or a wanderer again: back at its post and on its own ground, however far it has got
            if (kind < RoamKind.Town && z.GetInt(NpcKeys.RoamKind, 0) >= (int)RoamKind.Town)
            {
                z.SetPosition(new Vector3(d.X, NpcSeeder.PostY(d), d.Z));
                z.Set(NpcKeys.Ground, d.Ground);
            }
            z.Set(NpcKeys.RoamKind, (int)kind);
            z.Set(NpcKeys.Roam, radius);
            z.Set(NpcKeys.RoamHome, new Vector3(d.X, NpcSeeder.PostY(d), d.Z));
            z.Set(NpcKeys.RoamRev, RoamRules.Revision);
            // a walker on the streets and roads is on the ground (the server puts a world walker there by the world's own height)
            if (kind >= RoamKind.Town) z.Set(NpcKeys.Ground, "terrain");
        }

        // ---- the standers the world already has ------------------------------------------------------------------------------------------

        private static float _nextTick;

        /// <summary>
        /// From NpcDriver, five times a second at most (a call within a fifth of a second of the last is ignored). Does nothing on a machine that does
        /// not run the world.
        /// </summary>
        internal static void Tick()
        {
            if (Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + 0.15f;
            try
            {
                if (ZNet.instance == null || ZDOMan.instance == null || ZNetScene.instance == null || ZoneSystem.instance == null) { _world = null; return; }
                if (!PeonsConfig.NpcsEnabled.Value) return;
                NpcTable table = NpcTable.Current;       // null unless this machine runs the world and the world has a table
                if (table == null) return;
                string world = ZNet.World != null ? ZNet.World.m_worldName : "";
                if (_world != world) Begin(table, world);
                if (Time.realtimeSinceStartup < _startAt) return;
                if (_cursor < _zones.Count)
                {
                    for (int n = 0; n < ZonesPerFrame && _cursor < _zones.Count; n++, _cursor++) Process(table, _zones[_cursor]);
                    if (_cursor >= _zones.Count) Summary(table);
                    return;
                }
                int extrasWant = NpcMoveConfig.ExtraTownsfolk.Value ? 1 : 0;
                if (_extrasFor != extrasWant) { _extrasFor = extrasWant; Extras(table); }
                if (Busy.Count > 0 && _retries < MaxRetries && Time.realtimeSinceStartup >= _retryAt) Retry(table);
            }
            catch (Exception e)
            {
                if (!_failed) Plugin.Log.LogError($"[npcs] giving the standers their roam failed (logged once): {e}");
                _failed = true;
            }
        }

        // the generic townsfolk the routes file offers: made when the setting is on, removed when it goes off (run once the roam is given, and again when the setting changes)
        private static int _extrasFor = -1;

        private static void Extras(NpcTable table)
        {
            RouteBook book = RouteBookStore.Current;
            if (book == null) return;                                   // no routes file for this world: nothing to go by (they are left as they are)
            if (!NpcMoveConfig.ExtraTownsfolk.Value)
            {
                int removed = NpcSeeder.RemoveExtras();
                if (removed > 0) Plugin.Log.LogInfo($"[npcs] the townsfolk wanderers the routes file added are off: {removed} removed");
                return;
            }
            // one the file no longer offers (a newer file, a town without a street to walk) has no way to walk: it goes
            var offered = new HashSet<string>(StringComparer.Ordinal);
            foreach (RouteExtra x in book.Extras) offered.Add(x.Id);
            int stale = NpcSeeder.RemoveExtras(offered.Contains);
            if (stale > 0) Plugin.Log.LogInfo($"[npcs] {stale} townsfolk wanderer(s) the routes file no longer offers: removed");
            var have = new HashSet<string>(StringComparer.Ordinal);
            foreach (ZDO z in NpcSeeder.AllZdos())
                if (z.GetBool(NpcKeys.Extra, false)) have.Add(z.GetString(NpcKeys.Id, ""));
            int made = 0;
            foreach (RouteExtra x in book.Extras)
                if (!have.Contains(x.Id) && NpcSeeder.CreateExtra(table, x) != null) made++;
            Plugin.Log.LogInfo($"[npcs] townsfolk wanderers: {made} made, {have.Count} already in the world, of {book.Extras.Count} the routes file offers");
        }

        private static void Begin(NpcTable table, string world)
        {
            _world = world;
            _extrasFor = -1;
            _cursor = _retries = 0;
            _written = _already = 0;
            _startAt = Time.realtimeSinceStartup + StartAfter;     // the world's ZDOs are loaded well before this
            _retryAt = _startAt + RetryEvery;
            Busy.Clear();
            var seen = new HashSet<long>();
            _zones = new List<long>();
            foreach (NpcDef d in table.Npcs)
            {
                long key = ((long)NpcTable.ZoneOf(d.X) << 32) ^ (uint)NpcTable.ZoneOf(d.Z);
                if (seen.Add(key)) _zones.Add(key);
            }
            // a walker is not in its post's zone any more, and a newer routes file may not name it: the zones the walkers are in now are looked at too (once, here)
            foreach (ZDO z in NpcSeeder.AllZdos())
            {
                if (z.GetInt(NpcKeys.RoamKind, 0) < (int)RoamKind.Town) continue;
                Vector3 p = z.GetPosition();
                long key = ((long)NpcTable.ZoneOf(p.x) << 32) ^ (uint)NpcTable.ZoneOf(p.z);
                if (seen.Add(key)) _zones.Add(key);
            }
        }

        private static void Process(NpcTable table, long key)
        {
            int zx = (int)(key >> 32), zy = (int)(uint)(key & 0xFFFFFFFFL);
            Scratch.Clear();
            ZDOMan.instance.FindSectorObjects(new Vector2s(zx, zy), new SimulationDistance(0, 0, true), Scratch);
            foreach (ZDO z in Scratch)
            {
                int h = z.GetPrefab();
                if (h != NpcPrefabHash.Stander && h != NpcPrefabHash.StanderFemale) continue;
                string id = z.GetString(NpcKeys.Id, "");
                if (id.Length == 0 || !table.ById.TryGetValue(id, out NpcDef d)) continue;
                Give(z, table, d);
            }
        }

        // whether the ZDO already has exactly this roam: the revision of the rules, the kind and the radius (the kind changes when the routes file names it a walker, or no longer does)
        private static bool Has(ZDO z, RoamKind kind, float radius) =>
            z.GetInt(NpcKeys.RoamRev, 0) == RoamRules.Revision && z.GetInt(NpcKeys.RoamKind, 0) == (int)kind && Mathf.Abs(z.GetFloat(NpcKeys.Roam, 0f) - radius) < 0.01f;

        private static void Give(ZDO z, NpcTable table, NpcDef d)
        {
            Describe(table, d, out RoamKind kind, out float radius);
            if (Has(z, kind, radius)) { _already++; return; }
            if (z.HasOwner() && !z.IsOwner())
            {
                if (!Busy.Contains(z.m_uid)) Busy.Add(z.m_uid);
                return;
            }
            Write(z, d, kind, radius);
            _written++;
        }

        private static void Retry(NpcTable table)
        {
            _retries++;
            _retryAt = Time.realtimeSinceStartup + RetryEvery;
            for (int i = Busy.Count - 1; i >= 0; i--)
            {
                ZDO z = ZDOMan.instance.GetZDO(Busy[i]);
                if (z == null || !z.IsValid()) { Busy.RemoveAt(i); continue; }
                string id = z.GetString(NpcKeys.Id, "");
                if (!table.ById.TryGetValue(id, out NpcDef d)) { Busy.RemoveAt(i); continue; }
                Describe(table, d, out RoamKind kind, out float radius);
                if (Has(z, kind, radius)) { Busy.RemoveAt(i); continue; }
                if (z.HasOwner() && !z.IsOwner()) continue;
                Write(z, d, kind, radius);
                _written++;
                Busy.RemoveAt(i);
            }
            if (Busy.Count == 0 || _retries >= MaxRetries)
                Plugin.Log.LogInfo($"[npcs] roam: {Busy.Count} stander(s) still owned by another machine after {_retries} tries" + (Busy.Count == 0 ? " (all done)" : "; they stand until their owner lets go"));
        }

        private static void Summary(NpcTable table)
        {
            Plugin.Log.LogInfo($"[npcs] roam: world \"{_world}\": {_written} stander(s) given how they move about, {_already} already had it, {Busy.Count} owned by another machine (tried again), " +
                               $"from {table.Npcs.Count} in the table over {_zones.Count} zone(s); standers in zones not yet generated get theirs when they are made");
        }
    }

    /// <summary>
    /// The NPC module's own per-frame hook on the server and the clients: made once, in the ZNetScene.Awake that registers the prefabs (NpcPrefabs), so the
    /// module needs nothing from Plugin.cs to be called. It gives the standers their roam and moves the world walkers, and keeps the marks at
    /// the townsfolk's feet (NpcMarks).
    /// </summary>
    internal sealed class NpcDriver : MonoBehaviour
    {
        private float _next;
        private bool _marksFailed;

        // five times a second is all either needs (the RPCs are registered within a fifth of a second of a session starting; the rest is clocks of seconds)
        private void Update()
        {
            Marks(false);       // a clock compare on most frames; it asks twice a second
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;
            NpcMotion.Tick();
            RouteNet.Tick();
            PlaceCommands.EnsureRegistered();
            QuestLink.Tick();           // a quest mod's door, looked for at each world start; nothing when there is none
        }

        // after the bodies have moved this frame: the rings that are showing follow their people
        private void LateUpdate() => Marks(true);

        // a fault in the marks is logged once and never reaches the walkers above
        private void Marks(bool late)
        {
            try
            {
                if (late) NpcMarks.LateTick();
                else NpcMarks.Tick();
            }
            catch (System.Exception e)
            {
                if (!_marksFailed) Plugin.Log.LogError($"[marks] {e}");
                _marksFailed = true;
            }
        }
    }

    /// <summary>The stander prefabs' hashes, worked out once.</summary>
    internal static class NpcPrefabHash
    {
        internal static readonly int Stander = NpcKeys.Stander.GetStableHashCode();
        internal static readonly int StanderFemale = NpcKeys.StanderFemale.GetStableHashCode();
    }
}
