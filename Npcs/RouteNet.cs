using System;
using System.Collections.Generic;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE WALKERS' WAYS, between the server and the machine that walks an NPC (the user, 2026-10-11: "2-3 full town wanderers, and 1-2 world walkers").
    // The server has the book (RouteBookStore: the towns' streets and the roads between towns); a client does not. Two things go over the wire:
    //
    //   - a client that OWNS a walker asks (route_ask: the NPC's id and where it stands) and is given the way ahead (route_give: a polyline, whether it is the
    //     end of the plan and how long to rest there). The server decides everything: where a town wanderer goes next, which road a world walker takes; the
    //     client only walks the polyline with its own ground and room tests (NpcStroll, RoamWalker.SetRoute);
    //   - nobody owns a walker when no player is near it, and nothing simulates there, so the server advances each world walker along its road by the clock
    //     (WorldWalkerState.Advance, every 10 seconds) and writes where it has got to into its ZDO: the walker is where a player finds it, as if it had walked.
    //     That costs a few ZDO writes a minute and nothing per frame. A ZDO a client owns is never written here (the owner sends its whole state, which would
    //     put back what a non-owner wrote): the server takes ownership for the moment of the write and gives it back, which is how a ZDO nobody owns is written.
    //
    // Both RPC names carry the mod's own prefix, and are registered against each session's ZRoutedRpc once.
    internal static class RouteNet
    {
        internal const string AskRpc = "PeonsPeasants_RouteAsk", GiveRpc = "PeonsPeasants_RouteGive";
        private const float AdvanceEvery = 10f, ChunkMetres = 450f, RestMin = 60f, RestMax = 240f, WanderRestMin = 8f, WanderRestMax = 40f;

        /// <summary>The world walkers' rests in a town are RestMin..RestMax seconds times this: 1 in play, less in a test that cannot wait four minutes.</summary>
        internal static float RestScale = 1f;

        private static ZRoutedRpc _registeredOn;
        private static readonly System.Random Rng = new System.Random();
        private static float Rnd() => (float)Rng.NextDouble();

        /// <summary>The RPCs are registered on this session: a client may ask.</summary>
        internal static bool Ready => ZRoutedRpc.instance != null && ReferenceEquals(ZRoutedRpc.instance, _registeredOn);

        internal static void EnsureRegistered()
        {
            ZRoutedRpc rpc = ZRoutedRpc.instance;
            if (rpc == null || ReferenceEquals(rpc, _registeredOn)) return;
            try
            {
                rpc.Register<string, Vector3>(AskRpc, RPC_Ask);
                rpc.Register<string, ZPackage>(GiveRpc, RPC_Give);
                LastAsk.Clear();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[routes] RPCs: register failed: {e.Message}");
            }
            _registeredOn = rpc;
        }

        // ---- the client's side ---------------------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, NpcStroll> Askers = new Dictionary<string, NpcStroll>(StringComparer.Ordinal);

        /// <summary>A machine that owns a walker asks the server for its way.</summary>
        internal static bool Ask(NpcStroll who, string id, Vector3 at)
        {
            if (!Ready || who == null || string.IsNullOrEmpty(id)) return false;
            Askers[id] = who;
            ZRoutedRpc.instance.InvokeRoutedRPC(AskRpc, id, at);   // to the server
            return true;
        }

        private static void RPC_Give(long sender, string id, ZPackage pkg)
        {
            try
            {
                if (!Askers.TryGetValue(id, out NpcStroll who) || who == null) return;
                Askers.Remove(id);
                int version = pkg.ReadInt();
                bool final = pkg.ReadBool();
                float rest = pkg.ReadSingle();
                int n = pkg.ReadInt();
                var pts = new List<float>(n * 2);
                for (int i = 0; i < n * 2 && i < 20000; i++) pts.Add(pkg.ReadSingle());
                if (version != 1) return;
                who.OnPlan(pts, final, rest);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[routes] a way from the server could not be read: {e.Message}");
            }
        }

        // ---- the server's side ---------------------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, float> LastAsk = new Dictionary<string, float>(StringComparer.Ordinal);
        private static readonly Dictionary<string, WorldWalkerState> Worlds = new Dictionary<string, WorldWalkerState>(StringComparer.Ordinal);
        private static readonly Dictionary<string, ZDOID> Found = new Dictionary<string, ZDOID>(StringComparer.Ordinal);
        private static float _nextAdvance, _nextLog;
        private static string _forWorld;

        private static double Now => Time.realtimeSinceStartupAsDouble;

        private static bool ServerReady => ZNet.instance != null && ZNet.instance.IsServer() && ZDOMan.instance != null;

        private static WorldWalkerState StateOf(RouteWalker w)
        {
            if (!Worlds.TryGetValue(w.Id, out WorldWalkerState st)) Worlds[w.Id] = st = new WorldWalkerState(w.Id, w.Town);
            return st;
        }

        private static void RPC_Ask(long sender, string id, Vector3 at)
        {
            try
            {
                if (!ServerReady || string.IsNullOrEmpty(id)) return;
                RouteBook book = RouteBookStore.Current;
                if (book == null || !book.Walkers.TryGetValue(id, out RouteWalker w)) return;
                float now = Time.time;
                if (LastAsk.TryGetValue(id, out float last) && now - last < 0.8f) return;
                LastAsk[id] = now;
                if (w.World && !NpcMoveConfig.WorldWalkers.Value) return;
                if (!w.World && !NpcMoveConfig.TownWanderers.Value) return;
                var pkg = new ZPackage();
                if (w.World)
                {
                    WorldWalkerState.Chunk c = StateOf(w).Ask(book, Now, at.x, at.z, ChunkMetres, RestMin * RestScale, RestMax * RestScale, Rnd);
                    Write(pkg, c.Final, c.RestAfter, c.Pts);
                }
                else
                {
                    if (TownWander.Plan(book, w.Town, at.x, at.z, Rnd, WanderRestMin, WanderRestMax, out List<float> pts, out float rest)) Write(pkg, true, rest, pts);
                    else Write(pkg, true, 20f, new List<float>());
                }
                ZRoutedRpc.instance.InvokeRoutedRPC(sender, GiveRpc, id, pkg);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[routes] a walker's way for {id}: {e.Message}");
            }
        }

        private static void Write(ZPackage pkg, bool final, float rest, List<float> pts)
        {
            pkg.Write(1);
            pkg.Write(final);
            pkg.Write(rest);
            pkg.Write(pts.Count / 2);
            foreach (float f in pts) pkg.Write(f);
        }

        /// <summary>Every frame, from the NPC module's driver: registers the RPCs, and on the server moves the world walkers nobody owns, every ten seconds.</summary>
        internal static void Tick()
        {
            EnsureRegistered();
            if (!ServerReady || Time.time < _nextAdvance) return;
            _nextAdvance = Time.time + AdvanceEvery;
            try
            {
                if (!NpcMoveConfig.WorldWalkers.Value || !PeonsConfig.NpcsEnabled.Value) return;
                RouteBook book = RouteBookStore.Current;
                string world = ZNet.World != null ? ZNet.World.m_worldName : "";
                if (_forWorld != world) { _forWorld = world; Worlds.Clear(); Found.Clear(); }
                if (book == null || ZNetScene.instance == null || ZoneSystem.instance == null) return;
                double now = Now;
                foreach (RouteWalker w in book.Walkers.Values)
                {
                    if (!w.World) continue;
                    ZDO z = Locate(w.Id);
                    if (z == null) continue;
                    WorldWalkerState st = StateOf(w);
                    if (z.HasOwner() && OwnerNear(z)) { st.LastAdvance = now; continue; }   // a player's machine (this one too, on a host) walks it
                    if (z.GetInt(NpcKeys.RoamKind, 0) != (int)RoamKind.World) continue;     // not given its roam yet (NpcMotion)
                    Vector3 p = z.GetPosition();
                    float x = p.x, zz = p.z;
                    st.Sync(book, now, x, zz, z.GetString(NpcKeys.RouteGoal, ""), Rnd);
                    if (!st.Advance(book, now, NpcMoveConfig.WalkerPace.Value, RestMin * RestScale, RestMax * RestScale, 120f, Rnd, ref x, ref zz, out float yaw)) continue;
                    Put(z, x, zz, yaw, st);
                }
                if (PeonsConfig.NpcDiagnostics.Value && Time.time >= _nextLog)
                {
                    _nextLog = Time.time + 600f;
                    foreach (RouteWalker w in book.Walkers.Values)
                        if (w.World && Found.TryGetValue(w.Id, out ZDOID zid) && ZDOMan.instance.GetZDO(zid) is ZDO zd)
                            Plugin.Log.LogInfo($"[routes] {w.Id}: ({zd.GetPosition().x:0}, {zd.GetPosition().z:0}), " + (Worlds.TryGetValue(w.Id, out var s) ? $"at {s.AtTown}, {(s.GoalTown != null ? "walking to " + s.GoalTown : "resting")}" : "not planned yet") + (zd.HasOwner() ? ", a player's machine has it" : ""));
                }
            }
            catch (Exception e)
            {
                if (_failures++ == 0) Plugin.Log.LogError($"[routes] moving the world walkers failed (logged once): {e}");
            }
        }

        private static int _failures;

        // The engine lets go of a ZDO only while its owner is within a few zones of it (ZDOMan.ReleaseNearbyZDOS), so one whose owner went through a portal, or
        // is gone, stays "owned" for ever: such an owner does not count, and the server moves the walker as if nobody had it.
        private static bool OwnerNear(ZDO z)
        {
            long owner = z.GetOwner();
            Vector3 p = z.GetPosition();
            if (owner == ZDOMan.GetSessionID()) return ZNetScene.InActiveArea(p, ZNet.instance.GetReferencePosition());
            ZNetPeer peer = ZNet.instance.GetPeer(owner);
            return peer != null && ZNetScene.InActiveArea(p, peer.GetRefPos());
        }

        private static ZDO Locate(string id)
        {
            if (Found.TryGetValue(id, out ZDOID zid))
            {
                ZDO z = ZDOMan.instance.GetZDO(zid);
                if (z != null && z.IsValid()) return z;
                Found.Remove(id);
            }
            if (NpcSeeder.TryFindZdo(id, out ZDO f)) { Found[id] = f.m_uid; return f; }
            return null;
        }

        // the server takes the ZDO for the moment of the write: a ZDO a peer owns is that peer's to write
        private static void Put(ZDO z, float x, float zz, float yaw, WorldWalkerState st)
        {
            long me = ZDOMan.GetSessionID();
            float y = NpcSeeder.GroundHeightAt(x, zz) + 0.05f;
            bool mine = z.IsOwner();
            if (!mine) z.SetOwner(me);
            z.SetPosition(new Vector3(x, y, zz));
            z.SetRotation(Quaternion.Euler(0f, yaw, 0f));
            z.Set(NpcKeys.RouteGoal, st.GoalTown ?? "");
            if (!mine) z.SetOwner(0L);
        }

        /// <summary>Admin: where the world walkers are, by the server's own account.</summary>
        internal static List<string> Report()
        {
            var lines = new List<string>();
            RouteBook book = ServerReady ? RouteBookStore.Current : null;
            if (book == null) { lines.Add("no routes book here (this machine does not run the world, or the world has no routes file)"); return lines; }
            int towners = 0;
            foreach (RouteWalker w in book.Walkers.Values) if (!w.World) towners++;
            lines.Add($"routes: {book.Nodes.Count} nodes, {book.Edges.Count} edges, {towners} town wanderers, {book.Walkers.Count - towners} world walkers");
            foreach (RouteWalker w in book.Walkers.Values)
            {
                if (!w.World) continue;
                ZDO z = Locate(w.Id);
                if (z == null) { lines.Add($"  {w.Id} ({w.Role}, from {w.Town}): no ZDO yet"); continue; }
                Worlds.TryGetValue(w.Id, out WorldWalkerState s);
                Vector3 p = z.GetPosition();
                lines.Add($"  {w.Id} ({w.Role}, from {w.Town}): ({p.x:0}, {p.z:0}), " + (s != null ? $"in {s.AtTown ?? "?"}, {(s.GoalTown != null ? "walking to " + s.GoalTown + $" ({(s.Plan != null ? s.Plan.Length - s.S : 0):0} m to go)" : "resting")}" : "not planned") + (z.HasOwner() ? $", owned by {z.GetOwner()}" : ", nobody owns it"));
            }
            return lines;
        }
    }
}
