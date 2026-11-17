#nullable disable
using System;
using System.Collections.Generic;

namespace PeonsPeasants.Npcs
{
    // HOW A TOWN NPC MOVES ABOUT (so that NPCs posted together do not stand in a knot). The rules are pure (no Unity), so the off-game harness (Tests/)
    // runs the very code the game runs, on a made-up town with walls, water and a locked door.
    //
    // The NPC file gives each post two ranges in the file's own range units: a HOME range (how spread out the post is) and a WALKING range (how far the
    // NPC may go from its post; it walks back when it is further). The walking range counts when it is above 0, else the home range. So a shopkeeper
    // (home 0, walking 5) is not a statue: it moves about its shop. A hireling or a farmer (home 4 to 20) goes about the town.
    //
    //   - Pace: the NPCs the file calls "stand" (home 3 or less). Short legs round the post, long rests; if the post has a roof over it the NPC
    //     keeps under a roof, which is the shop it stands in.
    //   - Wander: the NPCs the file calls "wander" (home above 3). Longer legs, shorter rests, a radius of the walking range.
    //
    // Nothing here knows physics. The world is asked three things (IRoamWorld): the ground at a point, whether a body fits there, and whether a roof is
    // over it. The game answers with rays and capsules (NpcStroll); the harness with a grid.
    //
    // Two more kinds follow a route the server gives them (RouteBook, RouteNet) instead of picking their own legs: a town wanderer (Town) goes about its
    // town's streets from meeting place to meeting place, a world walker (World) walks the roads between towns. RoamWalker.SetRoute walks a polyline
    // with the same ground and room tests as a leg, goes round what is in its way, and hops ahead along the route when it is stuck for a while (a river
    // where the town pack has built no bridge, a tree in a road).
    internal enum RoamKind { Stand = 0, Pace = 1, Wander = 2, Town = 3, World = 4 }

    /// <summary>What a roaming NPC may do: where its home is and how far from it it goes.</summary>
    internal sealed class RoamArea
    {
        public float HomeX, HomeY, HomeZ;
        public float Radius;
        public bool Wander;
        /// <summary>The home has a roof over it, so the NPC keeps under a roof (a shopkeeper stays in the shop). Never for a wanderer.</summary>
        public bool Indoors;
        /// <summary>How far above or below the home's ground the NPC may stand (stairs and roofs are out of reach).</summary>
        public float Band = 2.5f;
    }

    internal interface IRoamWorld
    {
        /// <summary>
        /// The walkable ground at (x, z) near <paramref name="hintY"/>: false when there is none, when it is too steep to walk (a roof), wet, or a step
        /// up or down that a person would not take from hintY.
        /// </summary>
        bool Ground(float x, float z, float hintY, out float y);
        /// <summary>Whether a body stands at (x, y, z) with nothing solid in it (a wall, a counter, another NPC, a closed door).</summary>
        bool Free(float x, float y, float z);
        /// <summary>Whether a roof is over (x, y, z).</summary>
        bool Covered(float x, float y, float z);
    }

    internal static class RoamRules
    {
        /// <summary>Revision of these rules: a ZDO that carries an older one is given its roam again (NpcMotion).</summary>
        internal const int Revision = 2;

        /// <summary>Metres of one range unit at a post: 2 inside a town's core (a post with a lens), 15 in the countryside.</summary>
        internal const float CoreUnitMetres = 2f, CountryUnitMetres = 15f;

        /// <summary>The kind and the radius (metres) a post's ranges give it: the walking range in range units, else the home range, else 3.</summary>
        internal static void FromRanges(string move, int home, int walk, bool inCore, out RoamKind kind, out float metres)
        {
            kind = move == "wander" ? RoamKind.Wander : RoamKind.Pace;
            int units = walk > 0 ? walk : (home > 0 ? home : 3);
            metres = Math.Max(2f, units * (inCore ? CoreUnitMetres : CountryUnitMetres));
        }

        /// <summary>The radius the game settles on: what the ranges give, cut to the settings' limits.</summary>
        internal static float Capped(RoamKind kind, float metres, float paceMax, float wanderMax) =>
            Math.Max(0f, Math.Min(metres, kind == RoamKind.Wander ? wanderMax : paceMax));

        // a person's gait: the Player's own walk clip is authored for about 2 m/s and blends down to 1 m/s
        internal const float PaceSpeed = 1.3f, WanderSpeed = 1.7f;
        internal const float TurnRate = 260f;          // degrees a second
        internal const float ProbeStep = 0.5f;         // spacing of the samples along a planned leg
        internal const float ArriveWithin = 0.25f;
        internal const float RouteLookahead = 5f, RouteArrive = 2.5f;
        /// <summary>The radius an NPC that follows routes paces round its resting place (a world walker in a town, a wanderer at a meeting place).</summary>
        internal const float RouteRestRadius = 4f;

        /// <summary>
        /// How long (seconds) a player who only stands near holds an NPC still before it goes on about the town (2026-10-11, walk 59: a look walk stood inside the stop
        /// range of three of four NPCs and none of them moved in two minutes); and how long one who talks to it (presses E) does, counted again at each press.
        /// </summary>
        internal const float Patience = 12f, TalkHold = 60f;

        /// <summary>Whether a player <paramref name="dist"/> metres off is near an NPC: nearer than <paramref name="stop"/>, or, once near, until a metre further.</summary>
        internal static bool Near(float dist, bool wasNear, float stop) => dist < stop || (wasNear && dist < stop + 1f);

        /// <summary>
        /// Whether the players hold an NPC still now: one who has been near for less than <paramref name="patience"/> seconds does, one who talked to it
        /// lately does (<paramref name="talkLeft"/> seconds of the hold are left), one who has only stood there for longer does not.
        /// </summary>
        internal static bool Holds(bool near, float nearFor, float patience, float talkLeft) => talkLeft > 0f || (near && nearFor < patience);
    }

    internal static class RoamPlanner
    {
        /// <summary>
        /// A place to walk to from (x, y, z): a few random legs are tried, each walked on paper along its line (ground under every half metre, room for a
        /// body, a roof where the NPC must stay under one), and of those that pass the one that takes the NPC furthest from the others wins
        /// (<paramref name="crowd"/> is the distance to the nearest other NPC at a point), which is what spreads three NPCs of one shop over the shop.
        /// </summary>
        internal static bool Pick(IRoamWorld w, RoamArea a, float x, float y, float z, Func<float> rnd, Func<float, float, float> crowd,
            out float tx, out float ty, out float tz)
        {
            tx = x; ty = y; tz = z;
            if (a.Radius < 0.5f) return false;
            float dh = Dist(x, z, a.HomeX, a.HomeZ);
            bool far = dh > 0.7f * a.Radius;
            float homeAngle = (float)Math.Atan2(a.HomeZ - z, a.HomeX - x);
            float minLeg = a.Wander ? 3f : 1.2f;
            float maxLeg = Math.Max(minLeg + 0.5f, Math.Min(a.Wander ? 16f : 5f, a.Radius));
            float bestScore = float.NegativeInfinity;
            bool found = false;
            int valid = 0;
            for (int attempt = 0; attempt < 14 && valid < 4; attempt++)
            {
                float ang = far && rnd() < 0.75f ? homeAngle + (rnd() - 0.5f) * 2.4f : rnd() * 6.2831853f;
                float len = minLeg + rnd() * (maxLeg - minLeg);
                float ex = x + (float)Math.Cos(ang) * len, ez = z + (float)Math.Sin(ang) * len;
                // inside the radius; an NPC that is outside it (pushed, or moved by a lag) may only take a leg that brings it back
                float endHome = Dist(ex, ez, a.HomeX, a.HomeZ);
                if (endHome > a.Radius && endHome > dh - 1f) continue;
                if (!Walkable(w, a, x, y, z, ex, ez, out float ey)) continue;
                valid++;
                float spread = crowd != null ? Math.Min(crowd(ex, ez), 8f) : 0f;
                float score = spread + rnd() * 2f + len * 0.15f;
                if (score > bestScore) { bestScore = score; tx = ex; ty = ey; tz = ez; found = true; }
            }
            return found;
        }

        /// <summary>Whether the straight line from (x, y, z) to (ex, ez) can be walked, and the ground height at its end.</summary>
        internal static bool Walkable(IRoamWorld w, RoamArea a, float x, float y, float z, float ex, float ez, out float ey)
        {
            ey = y;
            float len = Dist(x, z, ex, ez);
            int steps = Math.Max(1, (int)Math.Ceiling(len / RoamRules.ProbeStep));
            float py = y;
            for (int s = 1; s <= steps; s++)
            {
                float t = (float)s / steps;
                float sx = x + (ex - x) * t, sz = z + (ez - z) * t;
                if (!w.Ground(sx, sz, py, out float gy)) return false;
                if (Math.Abs(gy - a.HomeY) > a.Band) return false;
                if (!w.Free(sx, gy, sz)) return false;
                if (a.Indoors && (s % 2 == 0 || s == steps) && !w.Covered(sx, gy, sz)) return false;
                py = gy;
            }
            ey = py;
            return true;
        }

        internal static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>
    /// One roaming NPC's mind: rests, picks a leg, turns to it and walks it, stopping when a player comes near and when anything is in the way. It
    /// moves the numbers X, Y, Z and Yaw; the game puts them on the NPC's transform (and its ZDO), the harness reads them.
    /// </summary>
    internal sealed class RoamWalker
    {
        internal float X, Y, Z, Yaw;
        /// <summary>Metres a second right now (0 at rest): the animation follows the displacement, this is what produces it.</summary>
        internal float Speed;
        internal bool Walking => _mode == Mode.Walk || _route != null;
        internal int Legs, Blocked;

        private enum Mode { Rest, Walk }
        private readonly IRoamWorld _w;
        private readonly RoamArea _a;
        private readonly Func<float> _rnd;
        private readonly Func<float, float, float> _crowd;
        private readonly float _cruise;
        private Mode _mode = Mode.Rest;
        private float _clock, _restUntil, _legEndX, _legEndZ, _stuckAt, _stuckBase;
        // a route (SetRoute)
        private RoutePath _route;
        private float _rs, _routeBlocked, _rsMark, _rsMarkAt;
        private int _hopFails;

        /// <summary>It is walking a route the server gave it.</summary>
        internal bool RouteActive => _route != null;
        /// <summary>The route has been walked to its end, or given up on (set once; the owner reads and clears them).</summary>
        internal bool RouteArrived, RouteFailed;
        internal int Hops;

        internal RoamWalker(IRoamWorld world, RoamArea area, float x, float y, float z, float yaw, Func<float> rnd, Func<float, float, float> crowd)
        {
            _w = world; _a = area; _rnd = rnd; _crowd = crowd;
            X = x; Y = y; Z = z; Yaw = yaw;
            _cruise = area.Wander ? RoamRules.WanderSpeed : RoamRules.PaceSpeed;
            // each NPC its own first moment, so a whole shop does not set off together
            _restUntil = 0.5f + rnd() * (area.Wander ? 3f : 8f);
        }

        internal void SetPosition(float x, float y, float z, float yaw)
        {
            X = x; Y = y; Z = z; Yaw = yaw;
            _mode = Mode.Rest; Speed = 0f;
            _restUntil = _clock + 0.5f + _rnd() * 2f;
        }

        /// <summary>Walks this polyline (x, z pairs) from where the NPC is, instead of picking legs.</summary>
        internal void SetRoute(IList<float> pts)
        {
            RouteArrived = RouteFailed = false;
            _routeBlocked = 0f;
            _hopFails = 0;
            if (pts == null || pts.Count < 4) { _route = null; return; }
            _route = new RoutePath(pts);
            _rs = _route.Project(X, Z, 0f, 40f, out _);
            _rsMark = _rs;
            _rsMarkAt = _clock;
            _mode = Mode.Rest;
            Speed = 0f;
        }

        internal void ClearRoute() { _route = null; Speed = 0f; }

        /// <param name="playerNear">a player is close enough to talk to: the NPC stops and stays</param>
        /// <param name="faceYaw">the way to look while resting (a player in sight), NaN for none</param>
        internal void Tick(float dt, bool playerNear, float faceYaw)
        {
            _clock += dt;
            if (_route != null) { RouteTick(dt, playerNear, faceYaw); return; }
            if (_mode == Mode.Walk)
            {
                if (playerNear) { Stop(1.5f + _rnd() * 2f); }
                else { Walk(dt); return; }
            }
            Speed = 0f;
            if (!float.IsNaN(faceYaw)) Turn(dt, faceYaw);
            if (playerNear)
            {
                if (_restUntil < _clock + 1f) _restUntil = _clock + 1f;   // it stays while someone is by
                return;
            }
            if (_clock < _restUntil) return;
            if (!RoamPlanner.Pick(_w, _a, X, Y, Z, _rnd, _crowd, out float tx, out float ty, out float tz))
            {
                Blocked++;
                _restUntil = _clock + 1.5f + _rnd() * 2f;
                return;
            }
            _legEndX = tx; _legEndZ = tz;
            _mode = Mode.Walk;
            _stuckAt = _clock + 1.5f;
            _stuckBase = RoamPlanner.Dist(X, Z, tx, tz);
            Legs++;
        }

        // ---- a route -------------------------------------------------------------------------------------------------------------------

        private static readonly float[] Swerves = { 0f, 30f, -30f, 60f, -60f, 90f, -90f };

        private void RouteTick(float dt, bool playerNear, float faceYaw)
        {
            if (playerNear)
            {
                Speed = 0f;
                if (!float.IsNaN(faceYaw)) Turn(dt, faceYaw);
                _rsMark = _rs; _rsMarkAt = _clock; _routeBlocked = 0f;     // standing for a talk is not being stuck
                return;
            }
            _rs = _route.Project(X, Z, _rs, 60f, out float off);
            if (off > 150f) { _route = null; Speed = 0f; RouteFailed = true; return; }
            if (_route.Length - _rs < RoamRules.RouteArrive)
            {
                _route = null; Speed = 0f; RouteArrived = true;
                _restUntil = _clock + 1f;
                return;
            }
            // a watchdog: twelve seconds that bring it less than two metres further along the route (it walks back and forth along a shore, round and
            // round a tree) are as good as being stuck
            if (_clock - _rsMarkAt > 12f)
            {
                bool slow = _rs - _rsMark < 2f;
                _rsMark = _rs; _rsMarkAt = _clock;
                if (slow) { Hop(); if (_route == null) return; }
            }
            // the carrot: a point a few metres ahead on the route (the way back when the NPC is off it)
            _route.PointAt(Math.Min(_route.Length, _rs + RoamRules.RouteLookahead), out float cx, out float cz, out _);
            float want = (float)(Math.Atan2(cx - X, cz - Z) * 57.29578);
            // the first heading, of the carrot's and a few swerves either side, whose next step has ground and room
            float pick = float.NaN;
            float gyPick = Y;
            foreach (float sw in Swerves)
            {
                float h = want + sw;
                float hx = X + (float)Math.Sin(h / 57.29578) * 0.8f, hz = Z + (float)Math.Cos(h / 57.29578) * 0.8f;
                if (_w.Ground(hx, hz, Y, out float gy) && _w.Free(hx, gy, hz)) { pick = h; gyPick = gy; break; }
            }
            if (float.IsNaN(pick))
            {
                Speed = 0f;
                _routeBlocked += dt;
                Turn(dt, want);
                if (_routeBlocked > 4f) Hop();
                return;
            }
            Turn(dt, pick);
            if (Math.Abs(Delta(Yaw, pick)) > 35f) { Speed = 0f; return; }
            float remain = (float)Math.Sqrt((cx - X) * (cx - X) + (cz - Z) * (cz - Z));
            float step = Math.Min(RoamRules.WanderSpeed * dt, Math.Max(remain, 0.05f));
            float nx = X + (float)Math.Sin(pick / 57.29578) * step, nz = Z + (float)Math.Cos(pick / 57.29578) * step;
            if (!_w.Ground(nx, nz, Y, out float ngy) || !_w.Free(nx, ngy, nz)) { Speed = 0f; _routeBlocked += dt; if (_routeBlocked > 4f) Hop(); return; }
            X = nx; Z = nz;
            Y = Y + Clamp(ngy - Y, -4f * dt - 0.02f, 4f * dt + 0.02f);
            Speed = step / Math.Max(dt, 1e-4f);
            _routeBlocked = Math.Max(0f, _routeBlocked - dt * 2f);
        }

        // stuck for four seconds with nowhere to step: the next place on the route a body fits is stepped to (a river, a tree, a fence in the way)
        private void Hop()
        {
            _routeBlocked = 0f;
            foreach (float ahead in new[] { 4f, 7f, 11f, 16f, 24f })
            {
                _route.PointAt(Math.Min(_route.Length, _rs + ahead), out float hx, out float hz, out _);
                foreach (float lift in new[] { 0f, 1f, -1f, 2f, -2f })
                    if (_w.Ground(hx, hz, Y + lift, out float gy) && _w.Free(hx, gy, hz))
                    {
                        X = hx; Z = hz; Y = gy;
                        Hops++;
                        _hopFails = 0;
                        _rs = _route.Project(X, Z, _rs, 60f, out _);
                        return;
                    }
            }
            if (++_hopFails >= 3) { _route = null; RouteFailed = true; }
        }

        private void Stop(float rest)
        {
            _mode = Mode.Rest;
            Speed = 0f;
            _restUntil = _clock + rest;
        }

        private void Walk(float dt)
        {
            float dx = _legEndX - X, dz = _legEndZ - Z;
            float remain = (float)Math.Sqrt(dx * dx + dz * dz);
            if (remain < RoamRules.ArriveWithin)
            {
                Stop(_a.Wander ? 1.5f + _rnd() * 4f : 3f + _rnd() * 7f);
                return;
            }
            float want = (float)(Math.Atan2(dx, dz) * 57.29578);   // Unity's yaw: 0 looks along +Z
            Turn(dt, want);
            if (Math.Abs(Delta(Yaw, want)) > 35f) { Speed = 0f; return; }   // turns on the spot first
            float step = Math.Min(_cruise * dt, remain);
            float nx = X + dx / remain * step, nz = Z + dz / remain * step;
            if (!_w.Ground(nx, nz, Y, out float gy) || !_w.Free(nx, gy, nz))
            {
                Blocked++;
                Stop(0.4f + _rnd() * 1.1f);
                return;
            }
            X = nx; Z = nz;
            Y = Y + Clamp(gy - Y, -4f * dt - 0.02f, 4f * dt + 0.02f);
            Speed = step / Math.Max(dt, 1e-4f);
            if (_clock >= _stuckAt)
            {
                // no progress in a second and a half: something is in the way that the ground and room tests do not see
                float now = RoamPlanner.Dist(X, Z, _legEndX, _legEndZ);
                if (_stuckBase - now < 0.15f) { Blocked++; Stop(0.8f + _rnd()); return; }
                _stuckBase = now;
                _stuckAt = _clock + 1.5f;
            }
        }

        private void Turn(float dt, float toYaw)
        {
            float d = Delta(Yaw, toYaw);
            float max = RoamRules.TurnRate * dt;
            Yaw = Wrap(Yaw + Clamp(d, -max, max));
        }

        private static float Delta(float from, float to)
        {
            float d = (to - from) % 360f;
            if (d > 180f) d -= 360f;
            if (d < -180f) d += 360f;
            return d;
        }

        private static float Wrap(float a)
        {
            a %= 360f;
            return a < 0f ? a + 360f : a;
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
