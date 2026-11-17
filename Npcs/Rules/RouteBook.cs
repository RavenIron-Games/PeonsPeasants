#nullable disable
using System;
using System.Collections.Generic;

namespace PeonsPeasants.Npcs
{
    // THE TOWNS' STREETS AND THE WORLD'S ROADS (peonspeasants-routes.json): per town a centre and a few meeting places joined by streets, and the towns of
    // one landmass joined by roads, each edge a polyline in world metres that follows the world's own streets and roads. Pure, so the harness (Tests/) runs it,
    // on a made-up map and on a real file when one is given.
    // Only the server holds the book: a client that owns a walking NPC asks for its way (RouteNet) and walks the polyline it is given.
    internal sealed class RouteNode
    {
        public string Id, Town;
        public float X, Z;
        public bool Centre;
        public readonly List<int> Edges = new List<int>();
    }

    internal sealed class RouteEdge
    {
        public int A, B;
        public bool Road;
        public float Len;
        /// <summary>x, z, x, z ... from A to B.</summary>
        public float[] Pts;
        public float[] Cum;   // metres along, per point
    }

    /// <summary>An NPC the book makes walk: a town wanderer (all over its town's streets) or a world walker (the roads between towns).</summary>
    internal sealed class RouteWalker
    {
        public string Id, Town, Role;
        public bool World;
        public int Piece;
    }

    /// <summary>A generic townsperson the routes file adds to a town that has too few wanderers (made only when the world's setting asks).</summary>
    internal sealed class RouteExtra
    {
        public string Id, Town, Name;
        public bool Female;
        public float X, Z;
    }

    internal sealed class RouteData
    {
        public List<RouteExtra> Extras = new List<RouteExtra>();
        public List<(string Id, string Town, bool Centre, float X, float Z)> Nodes = new List<(string, string, bool, float, float)>();
        public List<(string A, string B, bool Road, float[] Pts)> Edges = new List<(string, string, bool, float[])>();
        public List<RouteWalker> Walkers = new List<RouteWalker>();
        public string Landmass = "", Era = "";
    }

    /// <summary>A point on an edge: which edge, how far along it, where, and how far the asker is from it.</summary>
    internal struct EdgePoint
    {
        public int Edge;
        public float S, X, Z, Dist;
    }

    internal sealed class RouteBook
    {
        internal readonly List<RouteNode> Nodes = new List<RouteNode>();
        internal readonly List<RouteEdge> Edges = new List<RouteEdge>();
        internal readonly Dictionary<string, RouteWalker> Walkers = new Dictionary<string, RouteWalker>(StringComparer.Ordinal);
        internal readonly List<RouteExtra> Extras = new List<RouteExtra>();
        private readonly Dictionary<string, int> _node = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _centre = new Dictionary<string, int>(StringComparer.Ordinal);
        internal string Landmass = "", Era = "";

        internal static RouteBook From(RouteData d)
        {
            var b = new RouteBook { Landmass = d.Landmass, Era = d.Era };
            foreach (var n in d.Nodes)
            {
                if (b._node.ContainsKey(n.Id)) continue;
                b._node[n.Id] = b.Nodes.Count;
                b.Nodes.Add(new RouteNode { Id = n.Id, Town = n.Town, Centre = n.Centre, X = n.X, Z = n.Z });
                if (n.Centre) b._centre[n.Town] = b.Nodes.Count - 1;
            }
            foreach (var e in d.Edges)
            {
                if (!b._node.TryGetValue(e.A, out int a) || !b._node.TryGetValue(e.B, out int bb) || e.Pts == null || e.Pts.Length < 4) continue;
                var edge = new RouteEdge { A = a, B = bb, Road = e.Road, Pts = e.Pts, Cum = new float[e.Pts.Length / 2] };
                for (int i = 1; i < edge.Cum.Length; i++) edge.Cum[i] = edge.Cum[i - 1] + Dist(e.Pts[2 * i - 2], e.Pts[2 * i - 1], e.Pts[2 * i], e.Pts[2 * i + 1]);
                edge.Len = edge.Cum[edge.Cum.Length - 1];
                b.Nodes[a].Edges.Add(b.Edges.Count);
                b.Nodes[bb].Edges.Add(b.Edges.Count);
                b.Edges.Add(edge);
            }
            foreach (var w in d.Walkers) b.Walkers[w.Id] = w;
            // the extras walk their town like any wanderer (the server answers their asks), though no NPC of the table is them
            foreach (var x in d.Extras)
            {
                b.Extras.Add(x);
                b.Walkers[x.Id] = new RouteWalker { Id = x.Id, Town = x.Town, Role = "Townsperson", World = false, Piece = 0 };
            }
            return b;
        }

        internal int NodeIndex(string id) => id != null && _node.TryGetValue(id, out int i) ? i : -1;
        internal int CentreOf(string town) => town != null && _centre.TryGetValue(town, out int i) ? i : -1;

        internal static float Dist(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The towns a town's roads lead to (one road each), in the order the book lists them.</summary>
        internal List<string> RoadNeighbours(string town)
        {
            var res = new List<string>();
            int c = CentreOf(town);
            if (c < 0) return res;
            foreach (int ei in Nodes[c].Edges)
            {
                RouteEdge e = Edges[ei];
                if (!e.Road) continue;
                string other = Nodes[e.A == c ? e.B : e.A].Town;
                if (other != town && !res.Contains(other)) res.Add(other);
            }
            return res;
        }

        internal List<int> NodesOfTown(string town)
        {
            var res = new List<int>();
            for (int i = 0; i < Nodes.Count; i++) if (Nodes[i].Town == town) res.Add(i);
            return res;
        }

        private readonly Dictionary<string, float> _span = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>How far apart a town's two furthest meeting places are, in metres (0 for a town with fewer than two): how much street a wanderer there has.</summary>
        internal float TownSpan(string town)
        {
            if (town == null) return 0f;
            if (_span.TryGetValue(town, out float known)) return known;
            float best = 0f;
            List<int> ns = NodesOfTown(town);
            for (int i = 0; i < ns.Count; i++)
                for (int j = i + 1; j < ns.Count; j++)
                    best = Math.Max(best, Dist(Nodes[ns[i]].X, Nodes[ns[i]].Z, Nodes[ns[j]].X, Nodes[ns[j]].Z));
            _span[town] = best;
            return best;
        }

        /// <summary>Whether one of a town's streets is within <paramref name="max"/> metres of a point.</summary>
        internal bool StreetsWithin(string town, float x, float z, float max) =>
            Snap(x, z, e => !e.Road && Nodes[e.A].Town == town, max, out _);

        /// <summary>The farthest (metres) a world walker may be from the nearest street or road and still be sent onto it (WorldWalkerState.Choose).</summary>
        internal const float WorldPostMax = 800f;

        /// <summary>
        /// Whether a walker whose post is at (x, z) has a way to walk: a town wanderer's post is within TownWander.ApproachMax of its town's streets, a world walker's within
        /// WorldPostMax of a street or road. A file may put some wanderers in the countryside round a town (a kilometre or more from its streets): with no way to walk
        /// such an NPC would pace in four metres, so NpcMotion leaves it the roam its ranges give it.
        /// </summary>
        internal bool PostReaches(RouteWalker w, float x, float z) =>
            w.World ? Snap(x, z, null, WorldPostMax, out _) : StreetsWithin(w.Town, x, z, TownWander.ApproachMax);

        // ---- the nearest point on the edges ----------------------------------------------------------------------------------------------

        internal bool Snap(float x, float z, Func<RouteEdge, bool> allow, float maxDist, out EdgePoint best)
        {
            best = new EdgePoint { Edge = -1, Dist = float.MaxValue };
            for (int ei = 0; ei < Edges.Count; ei++)
            {
                RouteEdge e = Edges[ei];
                if (allow != null && !allow(e)) continue;
                float[] p = e.Pts;
                for (int i = 0; i + 3 < p.Length; i += 2)
                {
                    float ax = p[i], az = p[i + 1], bx = p[i + 2], bz = p[i + 3];
                    float dx = bx - ax, dz = bz - az, l2 = dx * dx + dz * dz;
                    float t = l2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((x - ax) * dx + (z - az) * dz) / l2));
                    float qx = ax + dx * t, qz = az + dz * t;
                    float d = Dist(x, z, qx, qz);
                    if (d < best.Dist)
                        best = new EdgePoint { Edge = ei, Dist = d, X = qx, Z = qz, S = e.Cum[i / 2] + t * (float)Math.Sqrt(l2) };
                }
            }
            return best.Edge >= 0 && best.Dist <= maxDist;
        }

        // ---- a way from a point to a node -------------------------------------------------------------------------------------------------

        /// <summary>
        /// The polyline (x, z, x, z ...) from (x, z) to a node: onto the nearest allowed edge, along edges (Dijkstra on their lengths) to the node. False
        /// when there is no edge within <paramref name="maxSnap"/> metres or no way.
        /// </summary>
        internal bool Plan(float x, float z, int target, Func<RouteEdge, bool> allow, float maxSnap, out List<float> pts)
        {
            pts = null;
            if (target < 0 || target >= Nodes.Count) return false;
            if (!Snap(x, z, allow, maxSnap, out EdgePoint s)) return false;
            RouteEdge se = Edges[s.Edge];
            int n = Nodes.Count;
            var dist = new float[n];
            var prevEdge = new int[n];
            var prevNode = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prevEdge[i] = -1; prevNode[i] = -1; }
            // the two ends of the edge the asker is on
            dist[se.A] = s.S; prevEdge[se.A] = -2;
            dist[se.B] = se.Len - s.S; prevEdge[se.B] = -3;
            if (se.A == se.B) dist[se.B] = Math.Min(dist[se.B], dist[se.A]);
            for (int iter = 0; iter < n; iter++)
            {
                int u = -1;
                for (int i = 0; i < n; i++) if (!done[i] && dist[i] < float.MaxValue && (u < 0 || dist[i] < dist[u])) u = i;
                if (u < 0) break;
                done[u] = true;
                if (u == target) break;
                foreach (int ei in Nodes[u].Edges)
                {
                    RouteEdge e = Edges[ei];
                    if (allow != null && !allow(e)) continue;
                    int v = e.A == u ? e.B : e.A;
                    if (done[v]) continue;
                    float nd = dist[u] + e.Len;
                    if (nd < dist[v]) { dist[v] = nd; prevEdge[v] = ei; prevNode[v] = u; }
                }
            }
            if (!done[target] && dist[target] == float.MaxValue) return false;
            // back from the target to the edge's end it came through
            var chain = new List<int>();            // edges, target first
            int cur = target;
            while (prevEdge[cur] >= 0) { chain.Add(prevEdge[cur]); cur = prevNode[cur]; }
            int entry = cur;                        // the node of the asker's own edge where the way leaves it
            var res = new List<float> { x, z };
            Add(res, s.X, s.Z);
            // along the asker's edge to that end
            if (entry == se.A && prevEdge[entry] == -2) AppendRange(res, se, s.S, 0f);
            else AppendRange(res, se, s.S, se.Len);
            // then the edges, in order
            int at = entry;
            for (int k = chain.Count - 1; k >= 0; k--)
            {
                RouteEdge e = Edges[chain[k]];
                if (e.A == at) { AppendRange(res, e, 0f, e.Len); at = e.B; }
                else { AppendRange(res, e, e.Len, 0f); at = e.A; }
            }
            Add(res, Nodes[target].X, Nodes[target].Z);
            pts = res;
            return true;
        }

        // the points of an edge between two distances along it, in the order from -> to (the exact cut points included)
        private static void AppendRange(List<float> res, RouteEdge e, float from, float to)
        {
            float[] p = e.Pts;
            int count = p.Length / 2;
            Point(e, from, out float fx, out float fz);
            Add(res, fx, fz);
            if (from <= to)
                for (int i = 0; i < count; i++) { if (e.Cum[i] > from + 0.01f && e.Cum[i] < to - 0.01f) Add(res, p[2 * i], p[2 * i + 1]); }
            else
                for (int i = count - 1; i >= 0; i--) { if (e.Cum[i] < from - 0.01f && e.Cum[i] > to + 0.01f) Add(res, p[2 * i], p[2 * i + 1]); }
            Point(e, to, out float tx, out float tz);
            Add(res, tx, tz);
        }

        private static void Point(RouteEdge e, float s, out float x, out float z)
        {
            s = Math.Max(0f, Math.Min(e.Len, s));
            int n = e.Cum.Length;
            int i = 1;
            while (i < n - 1 && e.Cum[i] < s) i++;
            float seg = e.Cum[i] - e.Cum[i - 1];
            float t = seg < 1e-6f ? 0f : (s - e.Cum[i - 1]) / seg;
            x = e.Pts[2 * i - 2] + (e.Pts[2 * i] - e.Pts[2 * i - 2]) * t;
            z = e.Pts[2 * i - 1] + (e.Pts[2 * i + 1] - e.Pts[2 * i - 1]) * t;
        }

        private static void Add(List<float> res, float x, float z)
        {
            int n = res.Count;
            if (n >= 2 && Dist(res[n - 2], res[n - 1], x, z) < 0.3f) return;
            res.Add(x); res.Add(z);
        }
    }

    /// <summary>A polyline walked by distance: where a walker is on it, and what is left.</summary>
    internal sealed class RoutePath
    {
        internal readonly float[] Pts;
        internal readonly float[] Cum;
        internal float Length => Cum[Cum.Length - 1];

        internal RoutePath(IList<float> pts)
        {
            Pts = new float[pts.Count];
            for (int i = 0; i < pts.Count; i++) Pts[i] = pts[i];
            Cum = new float[Pts.Length / 2];
            for (int i = 1; i < Cum.Length; i++) Cum[i] = Cum[i - 1] + RouteBook.Dist(Pts[2 * i - 2], Pts[2 * i - 1], Pts[2 * i], Pts[2 * i + 1]);
        }

        /// <summary>The point at a distance along the path, and the way it runs there (a Unity yaw in degrees).</summary>
        internal void PointAt(float s, out float x, out float z, out float yaw)
        {
            s = Math.Max(0f, Math.Min(Length, s));
            int n = Cum.Length;
            int i = 1;
            while (i < n - 1 && Cum[i] < s) i++;
            if (n < 2) { x = Pts[0]; z = Pts[1]; yaw = 0f; return; }
            float seg = Cum[i] - Cum[i - 1];
            float t = seg < 1e-6f ? 0f : (s - Cum[i - 1]) / seg;
            float dx = Pts[2 * i] - Pts[2 * i - 2], dz = Pts[2 * i + 1] - Pts[2 * i - 1];
            x = Pts[2 * i - 2] + dx * t;
            z = Pts[2 * i - 1] + dz * t;
            yaw = (float)(Math.Atan2(dx, dz) * 57.29578);
        }

        /// <summary>The distance along the path of the point nearest (x, z), looking only from <paramref name="fromS"/> (up to <paramref name="window"/> metres ahead and a little back) so a path that doubles back is not short-cut.</summary>
        internal float Project(float x, float z, float fromS, float window, out float dist)
        {
            float best = float.MaxValue, bestS = fromS;
            int n = Cum.Length;
            for (int i = 1; i < n; i++)
            {
                if (Cum[i] < fromS - 6f) continue;
                if (Cum[i - 1] > fromS + window) break;
                float ax = Pts[2 * i - 2], az = Pts[2 * i - 1], bx = Pts[2 * i], bz = Pts[2 * i + 1];
                float dx = bx - ax, dz = bz - az, l2 = dx * dx + dz * dz;
                float t = l2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((x - ax) * dx + (z - az) * dz) / l2));
                float d = RouteBook.Dist(x, z, ax + dx * t, az + dz * t);
                if (d < best) { best = d; bestS = Cum[i - 1] + t * (Cum[i] - Cum[i - 1]); }
            }
            dist = best;
            return Math.Max(bestS, fromS - 6f);
        }

        /// <summary>The points of the path from a distance on, up to <paramref name="maxLen"/> metres, as x, z pairs (the cut points included).</summary>
        internal List<float> Slice(float from, float maxLen)
        {
            var res = new List<float>();
            float to = Math.Min(Length, from + maxLen);
            PointAt(from, out float x, out float z, out _);
            res.Add(x); res.Add(z);
            for (int i = 0; i < Cum.Length; i++)
                if (Cum[i] > from + 0.01f && Cum[i] < to - 0.01f) { res.Add(Pts[2 * i]); res.Add(Pts[2 * i + 1]); }
            PointAt(to, out x, out z, out _);
            if (RouteBook.Dist(res[res.Count - 2], res[res.Count - 1], x, z) > 0.05f) { res.Add(x); res.Add(z); }
            return res;
        }
    }
}
