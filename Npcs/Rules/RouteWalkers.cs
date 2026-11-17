#nullable disable
using System;
using System.Collections.Generic;

namespace PeonsPeasants.Npcs
{
    // THE WALKERS' ITINERARIES, on the server (the user, 2026-10-11: "2-3 full town wanderers, and 1-2 world walkers"). Pure: the harness runs it on the real
    // routes file. Valheim simulates nothing in a zone no player is near, so a world walker is not walked by anyone then; the server advances it along its
    // route by time instead (Advance, a few times a minute), and when a player's machine owns it that machine walks the polyline it is given (Chunk).
    //
    //   a world walker: leaves a town for the next along a road, rests in it a few minutes, goes on to another town (not the one it came from, if the town
    //     has another road), for ever. It stays on its piece of land because only the roads of one piece join its towns. Where it is, is its ZDO's position.
    //   a town wanderer: from where it stands to another meeting place of its town by the streets, rests there, again (Wander). The server keeps nothing for it;
    //     a town with no player in it has no wanderer on show.
    internal sealed class WorldWalkerState
    {
        public string Id;
        /// <summary>The town it is in or last left, the one it came from, and the one it is walking to (null while it rests in a town).</summary>
        public string AtTown, PrevTown, GoalTown;
        public RoutePath Plan;
        public float S;
        /// <summary>Seconds on the server's clock until which it rests.</summary>
        public double RestUntil, LastAdvance;
        public bool Synced;

        public const float ArriveWithin = 25f, SnapMax = 160f;

        public WorldWalkerState(string id, string atTown) { Id = id; AtTown = atTown; }

        /// <summary>Where the walker is after it has been given the ZDO's position (what a client left, or the compile's post): nothing is kept across a restart but the town it was heading for.</summary>
        public void Sync(RouteBook book, double now, float x, float z, string goalFromZdo, Func<float> rnd)
        {
            if (!Synced)
            {
                Synced = true;
                LastAdvance = now;
                if (!string.IsNullOrEmpty(goalFromZdo) && book.CentreOf(goalFromZdo) >= 0) GoalTown = goalFromZdo;
            }
            if (Plan != null)
            {
                float s = Plan.Project(x, z, S, 1500f, out float d);
                if (d > 150f) Plan = null;                      // somebody carried it away from the plan (a client's walk drifted): plan again from here
                else S = s;
            }
        }

        private void Choose(RouteBook book, float x, float z, double now, Func<float> rnd)
        {
            Plan = null;
            if (GoalTown == null || book.CentreOf(GoalTown) < 0)
            {
                var near = book.RoadNeighbours(AtTown);
                if (near.Count == 0) { RestUntil = now + 120; return; }
                var pool = near.FindAll(t => t != PrevTown);
                if (pool.Count == 0) pool = near;
                GoalTown = pool[Math.Min(pool.Count - 1, (int)(rnd() * pool.Count))];
            }
            int goal = book.CentreOf(GoalTown);
            // from where it stands: onto the nearest street or road within 160 m, or, failing that, within WorldPostMax (800 m: it walks to the street first)
            if (!book.Plan(x, z, goal, null, SnapMax, out var pts) && !book.Plan(x, z, goal, null, RouteBook.WorldPostMax, out pts)) { RestUntil = now + 60; GoalTown = null; return; }
            Plan = new RoutePath(pts);
            S = 0f;
        }

        /// <summary>
        /// Moves the walker along its plan by the time since the last call (never more than <paramref name="maxSeconds"/>) at <paramref name="speed"/> metres a
        /// second; resting in a town, planning the next stretch. Returns true with the new place when it moved.
        /// </summary>
        public bool Advance(RouteBook book, double now, float speed, float restMin, float restMax, float maxSeconds, Func<float> rnd, ref float x, ref float z, out float yaw)
        {
            yaw = 0f;
            float dt = (float)Math.Max(0, Math.Min(maxSeconds, now - LastAdvance));
            LastAdvance = now;
            if (now < RestUntil) return false;
            if (Plan == null)
            {
                Choose(book, x, z, now, rnd);
                if (Plan == null) return false;
            }
            S += speed * dt;
            if (S >= Plan.Length - 1f)
            {
                // arrived: it rests in the town, and chooses its next road when the rest is over
                Plan.PointAt(Plan.Length, out x, out z, out yaw);
                Arrive(now, restMin, restMax, rnd);
                return true;
            }
            Plan.PointAt(S, out x, out z, out yaw);
            return true;
        }

        private void Arrive(double now, float restMin, float restMax, Func<float> rnd)
        {
            if (GoalTown != null && GoalTown != AtTown) PrevTown = AtTown;
            if (GoalTown != null) AtTown = GoalTown;
            GoalTown = null;
            Plan = null;
            RestUntil = now + restMin + rnd() * (restMax - restMin);
        }

        public struct Chunk
        {
            public List<float> Pts;
            public bool Final;
            public float RestAfter;
        }

        /// <summary>
        /// What a client that owns the walker is told: the way ahead from (x, z), up to <paramref name="maxLen"/> metres of it; at the end of the plan, that it is
        /// final and how long to rest; while the walker rests, no points and the rest left.
        /// </summary>
        public Chunk Ask(RouteBook book, double now, float x, float z, float maxLen, float restMin, float restMax, Func<float> rnd)
        {
            Sync(book, now, x, z, null, rnd);
            if (now < RestUntil) return new Chunk { Pts = new List<float>(), Final = true, RestAfter = (float)(RestUntil - now) };
            if (Plan == null) Choose(book, x, z, now, rnd);
            if (Plan == null) return new Chunk { Pts = new List<float>(), Final = true, RestAfter = (float)Math.Max(10, RestUntil - now) };
            float s = Plan.Project(x, z, S, 1500f, out float d);
            if (d > 150f) { Choose(book, x, z, now, rnd); if (Plan == null) return new Chunk { Pts = new List<float>(), Final = true, RestAfter = 30f }; s = 0f; }
            S = s;
            if (S >= Plan.Length - ArriveWithin)
            {
                Arrive(now, restMin, restMax, rnd);
                return new Chunk { Pts = new List<float>(), Final = true, RestAfter = (float)(RestUntil - now) };
            }
            var pts = Plan.Slice(S, maxLen);
            return new Chunk { Pts = pts, Final = S + maxLen >= Plan.Length - 1f, RestAfter = 0f };
        }
    }

    internal static class TownWander
    {
        /// <summary>A wanderer's walk is to a meeting place at least MinGo metres off, or 0.4 of the town's span where that is less; under MinWalk the town has no street to walk.</summary>
        internal const float MinGo = 40f, MinWalk = 12f;

        /// <summary>
        /// The farthest (metres) a wanderer may be from its town's streets and still be sent to them: a wanderer's post may lie in the countryside round a town (a few
        /// hundred metres from its streets), and one of them walks in along a straight leg first. Further than this it is no town wanderer (NpcMotion keeps its own roam).
        /// </summary>
        internal const float ApproachMax = 600f;

        /// <summary>
        /// A way for a town wanderer: from (x, z) to another meeting place of the town, at least 40 m off (less where the town's streets are shorter than 100 m end
        /// to end), by the town's streets; the points and how long to rest at the end. False when the town has no street near it or none long enough to walk.
        /// </summary>
        public static bool Plan(RouteBook book, string town, float x, float z, Func<float> rnd, float restMin, float restMax, out List<float> pts, out float rest)
        {
            pts = null;
            rest = restMin + rnd() * (restMax - restMin);
            var nodes = book.NodesOfTown(town);
            if (nodes.Count < 2) return false;
            float go = Math.Min(MinGo, book.TownSpan(town) * 0.4f);
            if (go < MinWalk) return false;
            Func<RouteEdge, bool> streets = e => !e.Road && book.Nodes[e.A].Town == town;
            // the streets are near, or the way starts with a straight walk onto the nearest of them (the first leg of the plan)
            float snap = book.Snap(x, z, streets, WorldWalkerState.SnapMax, out _) ? WorldWalkerState.SnapMax : ApproachMax;
            var far = new List<int>();
            foreach (int n in nodes)
                if (RouteBook.Dist(x, z, book.Nodes[n].X, book.Nodes[n].Z) >= go) far.Add(n);
            while (far.Count > 0)
            {
                int k = Math.Min(far.Count - 1, (int)(rnd() * far.Count));
                int target = far[k];
                far.RemoveAt(k);
                if (book.Plan(x, z, target, streets, snap, out pts) && pts.Count >= 4) return true;
            }
            pts = null;
            return false;
        }
    }
}
