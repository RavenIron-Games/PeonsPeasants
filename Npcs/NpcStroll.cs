using System;
using System.Collections.Generic;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // A TOWN NPC THAT MOVES ABOUT (so that NPCs posted together do not stand in a knot). The stander is still a trader's
    // body with a capsule and no Character, no AI and no rigidbody; this component walks its root, the way a lift moves a platform. What it does
    // (the choices are RoamPlanner and RoamWalker's, Npcs/Rules/NpcRoam.cs, which the off-game harness runs on a made-up town):
    //
    //   - the owner decides. A stander is a persistent ZDO and the engine hands it to the nearest peer, whose machine runs this; every other machine
    //     draws it from the ZDO (position and rotation, written five times a second while it moves, with its velocity so a screen can carry on between
    //     two updates). The server only writes the roam into a stander's ZDO once (NpcMotion). No ZSyncTransform: it would move a stander that has no
    //     roam, against PeonsNpc.TrySnap, and it would not tell the others which way the NPC is going;
    //   - it walks on what is there. The ground under every step is a ray on the terrain and the town's colliders, its width a capsule, and its roof an
    //     upward ray, so it keeps to floors, goes round walls, counters and each other, stays out of water and drops, and a shopkeeper stays under its
    //     shop's roof. If the colliders are not there (a chunk that has not come yet) there is no ground and the NPC stays;
    //   - it stops for a player who comes near, looks at them, and goes on a moment after they leave;
    //   - it only moves when its body can walk: a bundle body, or NpcGait on the placeholder (PeonsNpc.EnsureWalk). Else it would glide;
    //   - a town wanderer or a world walker (RoamKind Town and World, 2026-10-11) does not pick legs: the owner asks the server for its way (RouteNet), is given
    //     a polyline along the town's streets or the road to the next town, and walks it (RoamWalker.SetRoute), pacing where it stands while it waits and
    //     while it rests at the end. Where the server has no routes, or the setting is off, it paces (a world walker) or wanders (a town wanderer) as the others.
    internal sealed class NpcStroll : MonoBehaviour
    {
        private const float SendEvery = 0.2f, SettleEvery = 1f, MeasureEvery = 0.5f;

        private ZNetView _nview;
        private PeonsNpc _npc;
        private bool _known, _canWalk, _warned, _homeReady, _wasOwner;
        private int _unmeasured;
        private RoamKind _kind, _areaKind;
        private float _uoRadius;
        // a route: when to ask the server, whether it has been asked, what the last answer said
        private float _askAt, _askedAt, _lastRest;
        private bool _asked, _lastFinal, _routeInit;
        private Vector3 _home;
        private RoamArea _area;
        private RoamWalker _walker;
        private PhysWorld _world;
        private float _recheck, _recheckWalk, _settleAt, _nextSend, _nextMeasure, _nextNear, _sentAt;
        // the players: one is near (and since when), and the time up to which a talk holds the NPC
        private bool _near, _playerClose;
        private float _nearSince = -1f, _talkUntil;
        private const string TalkRpc = "PeonsPeasants_NpcTalk";
        private float _faceYaw = float.NaN;
        private Vector3 _sentPos, _sentVel;
        private float _sentYaw;
        // the others' side
        private uint _seenRev;
        private float _seenAt;

        /// <summary>It has a roam, the settings let it move, and its body can walk.</summary>
        internal bool Moves => _known && _canWalk && NpcMoveConfig.Enabled != null && NpcMoveConfig.Enabled.Value;

        /// <summary>
        /// Somebody owns it and it has a roam: this component places it (the owner walks it, the others draw it from the ZDO), so PeonsNpc does not
        /// settle it on the ground by itself. Not on the owner's machine when its body cannot walk there: nothing would place it.
        /// </summary>
        internal bool Drives
        {
            get
            {
                if (!_known || NpcMoveConfig.Enabled == null || !NpcMoveConfig.Enabled.Value || _nview == null || !_nview.IsValid()) return false;
                ZDO z = _nview.GetZDO();
                return z.HasOwner() && (!z.IsOwner() || _canWalk);
            }
        }

        internal string Describe() =>
            !_known ? "stands" : $"{_kind} r={Radius:0.#} m of {_uoRadius:0.#}, " +
                                 (_nview != null && _nview.IsValid() ? (_nview.IsOwner() ? "owned here, " + (_walker == null ? "no walker yet" : _walker.Walking ? "walking" : "resting") : _nview.GetZDO().HasOwner() ? "owned elsewhere" : "unowned") : "no zdo")
                                 + (_area != null && _homeReady ? $", home y {_area.HomeY:0.0}{(_area.Indoors ? ", indoors" : "")}" : ", home not measured")
                                 + (_walker != null && _walker.RouteActive ? $", on a route ({_walker.Hops} hop(s))" : OnRoute && _homeReady ? (_asked ? ", asked the server for its way" : $", asks again in {Mathf.Max(0f, _askAt - Time.time):0} s") : "")
                                 + (_nview != null && _nview.IsValid() && _nview.IsOwner() && Holding ? ", held by a player" : "");

        // the kind it acts as now: a town wanderer or world walker whose setting is off, or that the server cannot give routes, goes about like the others
        private RoamKind Effective =>
            _kind == RoamKind.Town ? (NpcMoveConfig.TownWanderers.Value && RouteNet.Ready ? RoamKind.Town : RoamKind.Wander)
            : _kind == RoamKind.World ? (NpcMoveConfig.WorldWalkers.Value && RouteNet.Ready ? RoamKind.World : RoamKind.Pace)
            : _kind;

        private bool OnRoute => Effective == RoamKind.Town || Effective == RoamKind.World;

        private float Radius
        {
            get
            {
                switch (Effective)
                {
                    case RoamKind.Town: case RoamKind.World: return RoamRules.RouteRestRadius;     // paced round where it waits and rests
                }
                if (_kind == RoamKind.Town) return NpcMoveConfig.WanderMetres.Value;               // the fallbacks
                if (_kind == RoamKind.World) return NpcMoveConfig.PaceMetres.Value;
                return RoamRules.Capped(_kind, _uoRadius, NpcMoveConfig.PaceMetres.Value, NpcMoveConfig.WanderMetres.Value);
            }
        }

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _npc = GetComponent<PeonsNpc>();
        }

        private void Start()
        {
            // a talk is told to the machine that walks the NPC (the one who pressed the use key may not be it)
            if (_nview != null && _nview.IsValid()) _nview.Register<float>(TalkRpc, RPC_Talk);
        }

        /// <summary>A player talked to the NPC (the use key, on that player's machine): whoever walks it holds it still for a minute.</summary>
        internal void Talk()
        {
            if (_nview == null || !_nview.IsValid()) return;
            if (_nview.IsOwner()) _talkUntil = Time.time + RoamRules.TalkHold;
            else _nview.InvokeRPC(TalkRpc, RoamRules.TalkHold);
        }

        private void RPC_Talk(long sender, float seconds)
        {
            if (seconds > 0f && seconds <= 600f) _talkUntil = Time.time + seconds;
        }

        private void Update()
        {
            if (_nview == null || !_nview.IsValid() || _npc == null) return;
            if (NpcMoveConfig.Enabled == null || !NpcMoveConfig.Enabled.Value) return;
            ZDO z = _nview.GetZDO();
            if (!_known && !Learn(z)) return;
            if (!_canWalk && Time.time >= _recheckWalk) { _recheckWalk = Time.time + 2f; _canWalk = _npc.EnsureWalk(); }
            if (!z.HasOwner()) { _wasOwner = false; return; }          // nobody runs it: it stands, and PeonsNpc settles it on the ground
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            try
            {
                if (z.IsOwner())
                {
                    if (_canWalk) Drive(z, dt);                        // else it stays where it is, and PeonsNpc settles it
                }
                else Follow(z, dt);
            }
            catch (Exception e)
            {
                if (!_warned) Plugin.Log.LogWarning($"[npcs] {_npc.Id} moving about: {e}");
                _warned = true;
            }
        }

        // ---- what the ZDO says -------------------------------------------------------------------------------------------------------------

        private bool Learn(ZDO z)
        {
            if (Time.time < _recheck) return false;
            _recheck = Time.time + 1f;
            if (z.GetInt(NpcKeys.RoamRev, 0) < 1) return false;
            int kind = z.GetInt(NpcKeys.RoamKind, 0);
            float radius = z.GetFloat(NpcKeys.Roam, 0f);
            if (kind <= 0 || radius < 1f) return false;
            _kind = (RoamKind)kind;
            _uoRadius = radius;
            _home = z.GetVec3(NpcKeys.RoamHome, transform.position);
            _known = true;
            _canWalk = _npc.EnsureWalk();            // a body that cannot walk (no Player controller to borrow the walk from) is still drawn where its owner has it
            return true;
        }

        // ---- the owner ------------------------------------------------------------------------------------------------------------------------

        private void Drive(ZDO z, float dt)
        {
            if (!_wasOwner)
            {
                // this machine has just been given the NPC: it takes up where the last owner left it (the ZDO)
                _wasOwner = true;
                Vector3 at = z.GetPosition();
                if ((transform.position - at).sqrMagnitude > 0.0025f) transform.position = at;
                transform.rotation = z.GetRotation();
                _walker = null;
                _homeReady = false;
                _sentPos = transform.position;
                _sentYaw = transform.eulerAngles.y;
                _sentVel = Vector3.zero;
            }
            if (_world == null) _world = new PhysWorld(transform);
            if (!_homeReady)
            {
                if (Time.time >= _settleAt) { _settleAt = Time.time + SettleEvery; _npc.Settle(); }
                if (Time.time >= _nextMeasure) { _nextMeasure = Time.time + MeasureEvery; MeasureHome(); }
                if (!_homeReady) return;
            }
            if (_areaKind != Effective)
            {
                // a setting changed (or the server's routes came): it takes up the new way of moving from where it stands
                _areaKind = Effective;
                _walker = null;
                _homeReady = false;
                _routeInit = false;
                return;
            }
            _area.Radius = Radius;
            if (_walker == null)
            {
                Vector3 p = transform.position;
                _walker = new RoamWalker(_world, _area, p.x, p.y, p.z, transform.eulerAngles.y, Rnd, Crowd);
            }
            UpdateNear();
            if (OnRoute) RouteStep();
            bool resting = !_walker.Walking;
            if (resting)
            {
                // somebody may have set it down (the settling, an admin): the walker takes its place from the transform
                Vector3 p = transform.position;
                _walker.X = p.x; _walker.Y = p.y; _walker.Z = p.z;
                if (Time.time >= _settleAt)
                {
                    _settleAt = Time.time + SettleEvery;
                    RestOnGround();
                    _walker.Y = transform.position.y;
                }
            }
            bool hold = Holding;
            _walker.Tick(dt, hold, hold ? _faceYaw : float.NaN);
            // only a change is written: moving a collider's transform costs the physics a sync even when it is the same place
            Vector3 np = new Vector3(_walker.X, _walker.Y, _walker.Z);
            if ((np - transform.position).sqrMagnitude > 1e-8f) transform.position = np;
            Quaternion nr = Quaternion.Euler(0f, _walker.Yaw, 0f);
            if (Quaternion.Angle(transform.rotation, nr) > 0.01f) transform.rotation = nr;
            Send(z);
        }

        // At rest the NPC takes the height of what is under it (a ray on the terrain and the town's colliders: a floor, a step, a porch). PeonsNpc's own
        // settling takes the terrain's height for a post on "terrain" ground, which would sink an NPC that has walked up onto a floor piece; it is only
        // the way in (before the home is measured) and the fallback when no collider is under the NPC.
        private void RestOnGround()
        {
            Vector3 p = transform.position;
            if (_world.Ground(p.x, p.z, p.y, out float gy))
            {
                if (Mathf.Abs(gy - p.y) > 0.02f) { p.y = gy; transform.position = p; }
            }
            else _npc.Settle();
        }

        // where the NPC's ground and roof are, measured where this machine can see them (once; again when the NPC changes hands)
        private void MeasureHome()
        {
            Vector3 p = transform.position;
            RoamKind kind = Effective;
            bool route = kind == RoamKind.Town || kind == RoamKind.World;
            // a walker on a route rests where it stands, and so does one whose setting is off (it may be kilometres from its post by now); the others keep to their post
            Vector3 home = route || _kind >= RoamKind.Town ? p : _home;
            float hint = Mathf.Abs(p.x - home.x) + Mathf.Abs(p.z - home.z) < 6f ? p.y : home.y;
            if (!_world.Ground(home.x, home.z, hint, out float gy))
            {
                // A post under a rock stands, as it always did. A walker on a route does not: the server put it down by the world's height alone (RouteNet.Put), which knows nothing
                // of the tree or the rock at that spot, and an NPC that never measures its ground never walks (the lean run, 2026-10-12: a world walker a player had come back to
                // stood in the road, "home not measured", for 40 s). After a few tries (the colliders may not be there yet) it goes on from where it stands: its route's own hop
                // takes it to the first place ahead where a body fits.
                if (!route || ++_unmeasured < 6) return;
                gy = hint;
            }
            _unmeasured = 0;
            bool wander = kind == RoamKind.Wander;
            _area = new RoamArea
            {
                HomeX = home.x, HomeY = gy, HomeZ = home.z, Radius = Radius, Wander = wander,
                // a shopkeeper keeps under the roof its post is under; a wanderer is not held to one
                Indoors = kind == RoamKind.Pace && _world.Covered(home.x, gy, home.z),
                Band = route ? 3f : 2.5f + 0.05f * Mathf.Min(_uoRadius, 40f),
            };
            _areaKind = kind;
            _homeReady = true;
            _routeInit = false;
            if (PeonsConfig.NpcDiagnostics.Value && s_logged++ < 10)
                Plugin.Log.LogInfo($"[npcs] {_npc.Id} moves about: {kind}" + (route ? " (routes from the server)" : $", {Radius:0.#} m round ({home.x:0.#}, {gy:0.##}, {home.z:0.#})") + (_area.Indoors ? ", under a roof, so it keeps to it" : ""));
        }

        private static int s_logged;

        // UnityEngine.Random's next number in [0, 1), for the pure rules
        private static float Rnd() => UnityEngine.Random.value;

        // the nearest other stander's distance at a point (the planner prefers legs that take the NPC away from the rest)
        private float Crowd(float x, float z)
        {
            float best = 99f;
            foreach (PeonsNpc o in PeonsNpc.Live)
            {
                if (o == null || o == _npc) continue;
                Vector3 q = o.transform.position;
                float dx = q.x - x, dz = q.z - z;
                if (Mathf.Abs(dx) > 12f || Mathf.Abs(dz) > 12f) continue;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < best) best = d;
            }
            return best;
        }

        // a player nearer than the stop range holds it still, for the patience (the settings' seconds), and it looks at them; it goes on when they are a metre further than
        // that, or when the patience is over; one who talks to it (Talk) holds it for a minute. Walk 59 (2026-10-11) had a player standing 2 to 4 m from four NPCs: the
        // three inside the range never moved in two minutes, and a player who lingers by a group is what the user saw when they said the NPCs stood grouped up.
        private void UpdateNear()
        {
            if (Time.time < _nextNear) return;
            _nextNear = Time.time + 0.2f;
            float stop = NpcMoveConfig.StopRange.Value;
            Player p = Player.GetClosestPlayer(transform.position, stop + 3f);
            _playerClose = p != null;
            if (p == null) { _near = false; _nearSince = -1f; _faceYaw = float.NaN; return; }
            Vector3 d = p.transform.position - transform.position;
            float dist = new Vector2(d.x, d.z).magnitude;
            bool was = _near;
            _near = RoamRules.Near(dist, was, stop);
            if (_near && !was) _nearSince = Time.time;
            else if (!_near) _nearSince = -1f;
            _faceYaw = dist < stop + 3f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : float.NaN;
        }

        /// <summary>The players hold it still: one near it for less than the patience, or one who talked to it lately and is still by (within the stop range and three metres more).</summary>
        private bool Holding => RoamRules.Holds(_near, _near && _nearSince >= 0f ? Time.time - _nearSince : 0f, NpcMoveConfig.StopSeconds.Value, _playerClose ? _talkUntil - Time.time : 0f);

        private void Send(ZDO z)
        {
            if (Time.time < _nextSend) return;
            float elapsed = Time.time - _sentAt;
            _nextSend = Time.time + SendEvery;
            _sentAt = Time.time;
            Vector3 pos = transform.position;
            float yaw = transform.eulerAngles.y;
            Vector3 delta = pos - _sentPos;
            if (delta.sqrMagnitude > 0.0001f) z.SetPosition(pos);
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, _sentYaw)) > 0.5f) z.SetRotation(Quaternion.Euler(0f, yaw, 0f));
            Vector3 vel = elapsed > 0.01f && elapsed < 0.8f && _walker.Walking ? delta / elapsed : Vector3.zero;
            if ((vel - _sentVel).sqrMagnitude > 0.01f) { z.Set(NpcKeys.RoamVel, vel); _sentVel = vel; }
            _sentPos = pos;
            _sentYaw = yaw;
        }

        // ---- the routes -----------------------------------------------------------------------------------------------------------------------

        // A town wanderer or world walker asks the server for its way when it has none, walks it, and rests where it ends (the server says for how long).
        // While it waits for an answer, or rests, the walker paces round where it stands, as a shopkeeper does.
        private void RouteStep()
        {
            if (!_routeInit)
            {
                _routeInit = true;
                _asked = false;
                _askAt = Time.time + 1f + UnityEngine.Random.value * 5f;     // each its own first moment
            }
            if (_walker.RouteArrived) { _walker.RouteArrived = false; RouteEnded(false); }
            if (_walker.RouteFailed) { _walker.RouteFailed = false; RouteEnded(true); }
            if (_walker.RouteActive) return;
            if (_asked && Time.time > _askedAt + 12f) { _asked = false; _askAt = Time.time + 8f; }     // the server did not answer: pace, try again
            if (!_asked && Time.time >= _askAt)
            {
                _asked = RouteNet.Ask(this, _npc.Id, transform.position);
                _askedAt = Time.time;
                if (!_asked) _askAt = Time.time + 5f;
            }
        }

        /// <summary>The server's answer (RouteNet): the way ahead as x, z pairs; whether it is the end of the plan; how long to rest there.</summary>
        internal void OnPlan(List<float> pts, bool final, float rest)
        {
            _asked = false;
            if (_walker == null || !_homeReady || !OnRoute) { _askAt = Time.time + 3f; return; }
            _lastFinal = final;
            _lastRest = rest;
            if (pts.Count >= 4)
            {
                _walker.SetRoute(pts);
                if (PeonsConfig.NpcDiagnostics.Value && s_routes++ < 8)
                    Plugin.Log.LogInfo($"[npcs] {_npc.Id} is given a way of {pts.Count / 2} points, {Length(pts):0} m{(final ? " to its end" : "")}");
            }
            else
            {
                _askAt = Time.time + Mathf.Max(3f, rest);
                Rehome();
            }
        }

        private static int s_routes;

        private static float Length(List<float> pts)
        {
            float l = 0f;
            for (int i = 2; i + 1 < pts.Count; i += 2) l += Mathf.Sqrt((pts[i] - pts[i - 2]) * (pts[i] - pts[i - 2]) + (pts[i + 1] - pts[i - 1]) * (pts[i + 1] - pts[i - 1]));
            return l;
        }

        private void RouteEnded(bool failed)
        {
            if (failed) { _askAt = Time.time + 20f; Rehome(); return; }
            if (_lastFinal) { _askAt = Time.time + _lastRest; Rehome(); }    // the end of the plan: it rests here
            else _askAt = Time.time;                                        // the next stretch of a long road
        }

        // it paces round where it stands now
        private void Rehome()
        {
            if (_area == null) return;
            Vector3 p = transform.position;
            _area.HomeX = p.x; _area.HomeY = p.y; _area.HomeZ = p.z;
        }

        // ---- everybody else -------------------------------------------------------------------------------------------------------------------

        private void Follow(ZDO z, float dt)
        {
            if (_wasOwner) { _wasOwner = false; _walker = null; _homeReady = false; }
            if (z.DataRevision != _seenRev) { _seenRev = z.DataRevision; _seenAt = Time.time; }
            Vector3 target = z.GetPosition() + z.GetVec3(NpcKeys.RoamVel, Vector3.zero) * Mathf.Min(Time.time - _seenAt, 0.6f);
            Vector3 p = transform.position;
            Vector3 np = (target - p).sqrMagnitude > 36f ? target : Vector3.Lerp(p, target, 1f - Mathf.Exp(-14f * dt));
            if ((np - p).sqrMagnitude > 1e-8f) transform.position = np;
            Quaternion goal = z.GetRotation();
            if (Quaternion.Angle(transform.rotation, goal) > 0.05f) transform.rotation = Quaternion.Slerp(transform.rotation, goal, 1f - Mathf.Exp(-10f * dt));
        }

        // ---- the world under the NPC, as the game has it --------------------------------------------------------------------------------

        private sealed class PhysWorld : IRoamWorld
        {
            // what can be stood on, and what is in the way (the terrain and the town's colliders are on terrain, piece and static_solid)
            private static readonly int GroundMask = LayerMask.GetMask("terrain", "static_solid", "Default", "Default_small", "piece");
            private static readonly int BlockMask = LayerMask.GetMask("terrain", "static_solid", "Default", "Default_small", "piece", "blocker", "pathblocker", "vehicle");
            private static readonly int RoofMask = LayerMask.GetMask("static_solid", "Default", "Default_small", "piece", "vehicle");   // the game's own roof test (Cover) less the terrain
            private static readonly RaycastHit[] Hits = new RaycastHit[8];
            private static readonly Collider[] Cols = new Collider[16];
            private readonly Transform _self;

            internal PhysWorld(Transform self) { _self = self; }

            private static float WaterY => ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;

            public bool Ground(float x, float z, float hintY, out float y)
            {
                y = hintY;
                int n = Physics.RaycastNonAlloc(new Vector3(x, hintY + 1.1f, z), Vector3.down, Hits, 2.8f, GroundMask, QueryTriggerInteraction.Ignore);
                float best = float.NegativeInfinity, normalY = 0f;
                for (int i = 0; i < n; i++)
                {
                    Collider c = Hits[i].collider;
                    if (c == null || c.attachedRigidbody != null || c.transform.IsChildOf(_self) || c.GetComponentInParent<PeonsNpc>() != null) continue;
                    if (Hits[i].point.y > best) { best = Hits[i].point.y; normalY = Hits[i].normal.y; }
                }
                if (float.IsNegativeInfinity(best)) return false;
                float dy = best - hintY;
                if (dy > 0.35f || dy < -0.6f) return false;        // a step a person would not take
                if (normalY < 0.8f) return false;                  // steeper than about 37 degrees: a roof, a bank
                if (best < WaterY + 0.15f) return false;           // wet
                y = best;
                return true;
            }

            public bool Free(float x, float y, float z)
            {
                // a body 0.64 m across from 18 cm over the ground to 1.55 m: a curb is stepped over, a counter and a bench are not
                int n = Physics.OverlapCapsuleNonAlloc(new Vector3(x, y + 0.5f, z), new Vector3(x, y + 1.23f, z), 0.32f, Cols, BlockMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    Collider c = Cols[i];
                    if (c == null || c.transform.IsChildOf(_self)) continue;
                    return false;
                }
                // a player is in the way too (the players' bodies are on a layer the mask above does not hold: an NPC set free by the patience must not walk through one)
                return Player.GetClosestPlayer(new Vector3(x, y, z), 0.9f) == null;
            }

            public bool Covered(float x, float y, float z) =>
                Physics.Raycast(new Vector3(x, y + 1.8f, z), Vector3.up, 8f, RoofMask, QueryTriggerInteraction.Ignore);
        }
    }
}
