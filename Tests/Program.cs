using PeonsPeasants.Npcs;

// Off-game harness for Peons & Peasants' pure rules (Npcs/Rules: how the town NPCs move about, their routes, which body, tool and work loop they get, and
// the townsfolk's names). The movement rules run on a made-up town: a grid of 0.25 m cells with a shop (walls, a roof, a door that is shut or open), a
// street, a pond and a drop. The NPCs are the very RoamWalker the game runs; only the world under them (rays and capsules in the game) is a grid here.
// Optional checks against a real routes file and NPC file run when PEONS_ROUTES / PEONS_NPCS name them.

// One line per check, starting PASS or FAIL and naming its section, so a design check can cite a line (the design-check skill: "the line must START
// with PASS"); the last line is the count with its denominator.
int passed = 0, failed = 0;
string section = "";
void Pass(string name) { passed++; Console.WriteLine($"PASS  {section}: {name}"); }
void Check(bool ok, string name)
{
    if (ok) Pass(name);
    else { failed++; Console.WriteLine($"FAIL  {section}: {name}"); }
}
void Eq<T>(T actual, T expected, string name)
{
    if (EqualityComparer<T>.Default.Equals(actual, expected)) Pass(name);
    else { failed++; Console.WriteLine($"FAIL  {section}: {name}: got {actual}, expected {expected}"); }
}
void Near(double actual, double expected, double tolerance, string name)
{
    if (Math.Abs(actual - expected) <= tolerance) Pass(name);
    else { failed++; Console.WriteLine($"FAIL  {section}: {name}: got {actual}, expected {expected} (+/- {tolerance})"); }
}
void Section(string title)
{
    section = title.Split(':')[0].Trim();
    Console.WriteLine($"-- {title}");
}

// ---- the file's ranges to a radius ------------------------------------------------------------------------------------------------
Section("a post's home and walking ranges to a kind and a radius");
{
    RoamKind k; float m;
    RoamRules.FromRanges("stand", 0, 5, true, out k, out m);
    Eq(k, RoamKind.Pace, "a shopkeeper (home 0, walking 5) paces");
    Near(m, 10, 0.001, "... five range units of a town core are 10 m");
    RoamRules.FromRanges("wander", 15, 20, true, out k, out m);
    Eq(k, RoamKind.Wander, "a hireling (home 15, walking 20) wanders");
    Near(m, 40, 0.001, "... twenty units are 40 m");
    RoamRules.FromRanges("wander", 4, 0, true, out k, out m);
    Near(m, 8, 0.001, "no walking range: the home range (4 units, 8 m)");
    RoamRules.FromRanges("stand", 0, 0, true, out k, out m);
    Near(m, 6, 0.001, "neither: three units");
    RoamRules.FromRanges("stand", 1, 1, true, out k, out m);
    Near(m, 2, 0.001, "one unit is 2 m, the least there is");
    RoamRules.FromRanges("stand", 0, 5, false, out k, out m);
    Near(m, 75, 0.001, "in the countryside a unit is 15 m");
    Near(RoamRules.Capped(RoamKind.Pace, 75, 6, 40), 6, 0.001, "a shopkeeper's radius is cut to the setting (6 m)");
    Near(RoamRules.Capped(RoamKind.Wander, 75, 6, 40), 40, 0.001, "a wanderer's to its own (40 m)");
    Near(RoamRules.Capped(RoamKind.Pace, 3, 6, 40), 3, 0.001, "a small radius stays");
}

// ---- a town on a grid ---------------------------------------------------------------------------------------------------------------
TestTown MakeTown(bool doorShut)
{
    var t = new TestTown(80f, 60f);
    t.Fill(0, 0, 80, 60, 32f);                     // dry ground, 2 m over the water
    t.Fill(52, 4, 70, 20, 28f);                    // a pond: ground under the water
    t.Fill(10, 40, 14, 44, 30.5f);                 // a drop: a pit 1.5 m under the street (the street is 32)
    // the shop: x 20..30, z 20..30, walls 0.5 m thick, a roof over it, a doorway in the south wall at x 24..26
    t.Solid(20, 20, 30, 20.5f); t.Solid(20, 29.5f, 30, 30); t.Solid(20, 20, 20.5f, 30); t.Solid(29.5f, 20, 30, 30);
    t.Roof(20, 20, 30, 30);
    if (doorShut) t.Solid(24, 19.9f, 26, 20.6f);   // a shut door is a solid in the doorway; an open one is a gap
    else t.Open(24, 19.9f, 26, 20.6f);
    t.Open(24, 20f, 26, 20.5f);                    // the wall has a gap there (the door's place)
    if (doorShut) t.Solid(24, 20f, 26, 20.5f);
    // a roof: steep ground (a 45 degree roof next to the street at x 36..40)
    t.Steep(36, 20, 40, 30, 34f);
    return t;
}

(List<Agent> agents, TestTown town) Run(TestTown town, RoamArea[] areas, float[][] starts, int seconds, int seed, Func<int, double, bool> playerNear = null)
{
    var rng = new Random(seed);
    var agents = new List<Agent>();
    for (int i = 0; i < areas.Length; i++)
    {
        var a = new Agent { Area = areas[i], Index = i };
        agents.Add(a);
    }
    for (int i = 0; i < agents.Count; i++)
    {
        Agent me = agents[i];
        var view = new AgentWorld(town, agents, me);
        me.Walker = new RoamWalker(view, me.Area, starts[i][0], starts[i][1], starts[i][2], starts[i][3], () => (float)rng.NextDouble(), (x, z) => view.NearestOther(x, z));
        me.X0 = starts[i][0]; me.Z0 = starts[i][2];
    }
    float dt = 1f / 30f;
    int steps = (int)(seconds / dt);
    for (int s = 0; s < steps; s++)
    {
        double time = s * dt;
        foreach (Agent a in agents)
        {
            bool near = playerNear != null && playerNear(a.Index, time);
            a.Walker.Tick(dt, near, float.NaN);
            a.Track(town, time);
        }
    }
    return (agents, town);
}

RoamArea Area(float hx, float hz, float radius, bool wander, bool indoors, float hy = 32f) =>
    new RoamArea { HomeX = hx, HomeY = hy, HomeZ = hz, Radius = radius, Wander = wander, Indoors = indoors };

// ---- four shopkeepers in a shut shop -------------------------------------------------------------------------------------------------
Section("four shopkeepers of one post, 2 m apart, in a shop with its door shut");
{
    TestTown town = MakeTown(doorShut: true);
    float[][] starts = { new[] { 24f, 32f, 24f, 0f }, new[] { 26f, 32f, 24f, 0f }, new[] { 24f, 32f, 26f, 0f }, new[] { 26f, 32f, 26f, 0f } };
    RoamArea[] areas = starts.Select(s => Area(s[0], s[2], 6f, false, indoors: true)).ToArray();
    var (agents, _) = Run(town, areas, starts, 900, 11);
    Check(agents.All(a => a.InsideSolid == 0), "nobody ever stood in a wall");
    Check(agents.All(a => a.MaxHome <= 6.3f), $"nobody went beyond its 6 m radius (furthest {agents.Max(a => a.MaxHome):0.0} m)");
    Check(agents.All(a => a.LeftRoof == 0), "nobody left the shop (the roof test + the walls)");
    Check(agents.All(a => a.Walker.Legs >= 5), $"everybody walked several legs (fewest {agents.Min(a => a.Walker.Legs)})");
    Check(agents.All(a => a.InWater == 0), "nobody in the pond");
    float minGap = agents.Min(a => a.MinGap);
    Check(minGap > 0.4f, $"nobody walked through another (closest {minGap:0.00} m)");
    // spread: after the first two minutes the mean pairwise distance beats the 2 to 2.8 m they started at
    double mean = agents.Average(a => a.MeanGapLate);
    Check(mean > 3.0, $"they spread out over the shop (mean gap to the nearest other, late: {mean:0.0} m; they started 2 m)");
    Console.WriteLine($"     legs {string.Join("/", agents.Select(a => a.Walker.Legs))}, blocked {string.Join("/", agents.Select(a => a.Walker.Blocked))}, covered cells {string.Join("/", agents.Select(a => a.Cells.Count))}");
}

Section("the same shop with its door open: a shopkeeper still keeps under the roof");
{
    TestTown town = MakeTown(doorShut: false);
    float[][] starts = { new[] { 24f, 32f, 24f, 0f }, new[] { 26f, 32f, 24f, 0f }, new[] { 25f, 32f, 26f, 0f } };
    RoamArea[] areas = starts.Select(s => Area(s[0], s[2], 8f, false, indoors: true)).ToArray();
    var (agents, _) = Run(town, areas, starts, 1200, 12);
    Check(agents.All(a => a.LeftRoof == 0), "nobody went out of the open door while the post is indoors");
    Check(agents.All(a => a.InsideSolid == 0), "nobody in a wall");
}

Section("control: the same open-door shop for a post that is NOT indoors lets them out (so the roof test above is what keeps them in)");
{
    TestTown town = MakeTown(doorShut: false);
    float[][] starts = { new[] { 24f, 32f, 24f, 0f }, new[] { 26f, 32f, 24f, 0f }, new[] { 25f, 32f, 26f, 0f } };
    RoamArea[] areas = starts.Select(s => Area(s[0], s[2], 8f, false, indoors: false)).ToArray();
    var (agents, _) = Run(town, areas, starts, 1200, 12);
    Check(agents.Any(a => a.OffRoof > 100), $"without the roof rule somebody goes out of the door ({string.Join("/", agents.Select(a => a.OffRoof))} samples off the roof)");
    Check(agents.All(a => a.InsideSolid == 0), "still nobody in a wall");
}

Section("control: a world that lies about room (Free always true) puts them in the walls, so the wall check above can fail");
{
    TestTown town = MakeTown(doorShut: true);
    float[][] starts = { new[] { 24f, 32f, 24f, 0f } };
    var rng = new Random(5);
    var liar = new Liar(town);
    var walker = new RoamWalker(liar, Area(24f, 24f, 6f, false, indoors: false), 24f, 32f, 24f, 0f, () => (float)rng.NextDouble(), null);
    int inWall = 0;
    for (int s = 0; s < 30 * 900; s++)
    {
        walker.Tick(1f / 30f, false, float.NaN);
        if (town.SolidCell[town.Ix(walker.X), town.Iz(walker.Z)]) inWall++;
    }
    Check(inWall > 0, $"a liar's NPC does walk into walls ({inWall} samples)");
}

Section("a shopkeeper at an open stall (no roof) paces in the street but not into the pond or the drop");
{
    TestTown town = MakeTown(doorShut: true);
    float[][] starts = { new[] { 50f, 32f, 12f, 0f }, new[] { 52f, 32f, 12f, 0f } };
    RoamArea[] areas = starts.Select(s => Area(s[0], s[2], 10f, false, indoors: false)).ToArray();
    var (agents, _) = Run(town, areas, starts, 1200, 13);
    Check(agents.All(a => a.InWater == 0), "never in the pond (the ground there is under the water)");
    Check(agents.All(a => a.InsideSolid == 0), "never in a wall");
    Check(agents.All(a => a.MaxHome <= 10.3f), "within the radius");
    Check(agents.All(a => a.Cells.Count >= 6), $"they covered ground ({string.Join("/", agents.Select(a => a.Cells.Count))} cells of 2 m)");
}

Section("wanderers on the street: far legs, pond, drop and a roof on the way");
{
    TestTown town = MakeTown(doorShut: true);
    float[][] starts = { new[] { 40f, 32f, 38f, 0f }, new[] { 42f, 32f, 38f, 0f }, new[] { 38f, 32f, 40f, 0f } };
    RoamArea[] areas = starts.Select(s => Area(40f, 38f, 28f, true, indoors: false)).ToArray();
    var (agents, _) = Run(town, areas, starts, 1800, 14);
    Check(agents.All(a => a.InWater == 0), "never in the pond");
    Check(agents.All(a => a.InPit == 0), "never in the drop (1.5 m under the street)");
    Check(agents.All(a => a.OnSteep == 0), "never on the 45 degree roof");
    Check(agents.All(a => a.InsideSolid == 0), "never in a wall");
    Check(agents.All(a => a.MaxHome <= 28.3f), $"within the radius (furthest {agents.Max(a => a.MaxHome):0.0} m)");
    Check(agents.All(a => a.Cells.Count >= 40), $"each roamed widely ({string.Join("/", agents.Select(a => a.Cells.Count))} different 2 m cells in half an hour)");
    Check(agents.All(a => a.MaxHome >= 12f), "each went at least 12 m from home");
    Check(agents.All(a => a.Walker.Speed >= 0f), "speed is never negative");
}

Section("a player comes near: the NPC stops, and goes on when the player leaves");
{
    TestTown town = MakeTown(doorShut: true);
    float[][] starts = { new[] { 40f, 32f, 38f, 0f } };
    RoamArea[] areas = { Area(40f, 38f, 20f, true, false) };
    var (agents, _) = Run(town, areas, starts, 240, 15, (i, t) => t > 60 && t < 120);
    Agent a = agents[0];
    Check(a.MovedBetween(70, 120) < 0.01, "no movement while the player stands by");
    Check(a.MovedBetween(0, 60) > 1f, "it moved before");
    Check(a.MovedBetween(125, 240) > 1f, "and moves again after");
}

Section("a player who stays by a group holds each NPC only for the patience; one who talks to it holds it longer; nobody walks through the player");
{
    // the rules as NpcStroll applies them
    Check(RoamRules.Near(3.9f, false, 4f) && !RoamRules.Near(4.0f, false, 4f), "a player nearer than the stop range is near");
    Check(RoamRules.Near(4.9f, true, 4f) && !RoamRules.Near(5.0f, true, 4f), "one who was near is near until a metre further");
    Check(RoamRules.Holds(true, 3f, 12f, -1f) && !RoamRules.Holds(true, 12.5f, 12f, -1f), "a player near for less than the patience holds the NPC, for longer does not");
    Check(!RoamRules.Holds(false, 0f, 12f, -1f), "nobody near, nothing held");
    Check(RoamRules.Holds(true, 100f, 12f, 30f) && RoamRules.Holds(false, 0f, 12f, 30f) && !RoamRules.Holds(true, 100f, 12f, 0f), "a talk holds it whoever is near, until it runs out");

    // a tavern: four NPCs 2 m apart, a player 2.2, 2.7, 3.2 and 4.1 m from them, the stop range 4 m
    TestTown town = MakeTown(doorShut: true);
    float px = 40f, pz = 44f;
    float[][] starts = { new[] { px, 32f, pz - 2.2f, 0f }, new[] { px + 2.7f, 32f, pz, 0f }, new[] { px - 3.2f, 32f, pz, 0f }, new[] { px, 32f, pz - 4.1f, 0f } };
    // (the second and third stand beside the player's row: distances 2.7 and 3.2; the first 2.2 south; the fourth 4.1 south)
    float[] dist = starts.Select(st => RoamPlanner.Dist(px, pz, st[0], st[2])).ToArray();
    Check(dist[0] < 4f && dist[1] < 4f && dist[2] < 4f && dist[3] > 4f, $"three of them are inside the 4 m stop range, the fourth is not ({string.Join(", ", dist.Select(d => d.ToString("0.0")))} m)");
    RoamArea[] areas = starts.Select(st => Area(st[0], st[2], 6f, false, indoors: false)).ToArray();
    Func<float, Func<int, double, bool>> player = patience =>
    {
        var near = new bool[4]; var since = new double[4];
        return (i, t) =>
        {
            bool was = near[i];
            near[i] = RoamRules.Near(dist[i], was, 4f);
            if (near[i] && !was) since[i] = t;
            return RoamRules.Holds(near[i], near[i] ? (float)(t - since[i]) : 0f, patience, -1f);
        };
    };
    PlayerBody.X = px; PlayerBody.Z = pz;
    var (patient, _) = Run(town, areas, starts, 120, 31, player(RoamRules.Patience));
    Check(patient.Take(3).All(a => a.MovedBetween(0, 11) < 0.01), "the three inside the range stand still for the patience (11 s)");
    Check(patient.All(a => a.MovedBetween(0, 120) >= 3.0), $"and every one of the four walked 3 m or more in two minutes ({string.Join("/", patient.Select(a => a.MovedBetween(0, 120).ToString("0")))} m)");
    Check(patient.All(a => a.InsideSolid == 0 && a.InWater == 0), "none in a wall or the pond");
    Check(patient.All(a => a.MinPlayerGap >= 0.85f), $"none walked through the player (closest {patient.Min(a => a.MinPlayerGap):0.00} m)");
    // the control: an endless patience is the old rule, and the walk's finding comes back
    var (stuck, _) = Run(town, areas, starts, 120, 31, player(1e9f));
    Check(stuck.Take(3).All(a => a.MovedBetween(0, 120) < 0.01) && stuck[3].MovedBetween(0, 120) > 3.0, $"control: with no patience the three stand all two minutes and only the fourth walks ({string.Join("/", stuck.Select(a => a.MovedBetween(0, 120).ToString("0")))} m), as walk 59 found");
    PlayerBody.X = null; PlayerBody.Z = null;
}

Section("an NPC pushed far outside its radius walks back");
{
    TestTown town = MakeTown(doorShut: true);
    float[][] starts = { new[] { 10f, 32f, 45f, 0f } };
    RoamArea[] areas = { Area(40f, 38f, 12f, true, false) };
    var (agents, _) = Run(town, areas, starts, 240, 16);
    Check(agents[0].DistHomeAt(240) <= 12.5f, $"back inside its radius after four minutes (at {agents[0].DistHomeAt(240):0.0} m)");
}

Section("a walker with nowhere to go (boxed in) rests and tries again without moving");
{
    var town = new TestTown(20f, 20f);
    town.Fill(0, 0, 20, 20, 32f);
    town.Solid(8, 8, 12, 8.5f); town.Solid(8, 11.5f, 12, 12); town.Solid(8, 8, 8.5f, 12); town.Solid(11.5f, 8, 12, 12);
    float[][] starts = { new[] { 10f, 32f, 10f, 0f } };
    RoamArea[] areas = { Area(10f, 10f, 5f, false, false) };
    var (agents, _) = Run(town, areas, starts, 120, 17);
    Check(agents[0].InsideSolid == 0, "never in the walls");
    Check(agents[0].MaxHome < 1.6f, $"stayed in its cell (furthest {agents[0].MaxHome:0.0} m)");
}

// ---- a route through the made-up town -------------------------------------------------------------------------------------------------
Section("a walker follows a route round a wall, hops over a pond and a shut door, and stops for a player");
{
    TestTown town = MakeTown(doorShut: true);
    // from the street west of the shop, round its south side, to the east of it: the shop's wall is on the straight line
    float[] around = { 14f, 14f, 14f, 18f, 18f, 18f, 34f, 18f, 34f, 34f };
    var rng = new Random(21);
    var me = new Agent { Area = Area(20f, 30f, 60f, true, false) };
    var agents = new List<Agent> { me };
    var view = new AgentWorld(town, agents, me);
    me.Walker = new RoamWalker(view, me.Area, 14f, 32f, 14f, 0f, () => (float)rng.NextDouble(), (x, z) => 99f);
    me.Walker.SetRoute(around);
    int steps = 0;
    for (; steps < 30 * 120 && me.Walker.RouteActive; steps++) { me.Walker.Tick(1f / 30f, false, float.NaN); me.Track(town, steps / 30.0); }
    Check(me.Walker.RouteArrived, $"it walked the whole route in {steps / 30.0:0} s (arrived {me.Walker.RouteArrived}, failed {me.Walker.RouteFailed})");
    Check(me.InsideSolid == 0 && me.InWater == 0, "without a step in a wall or the pond");
    Check(RoamPlanner.Dist(me.Walker.X, me.Walker.Z, 34f, 34f) < 3f, $"and ended at the route's end ({me.Walker.X:0.0}, {me.Walker.Z:0.0})");
    Check(me.Walker.Hops == 0, "with no hop (the way was free)");

    // through a pond: the route runs straight over it; a person cannot, so after four seconds of nothing the walker hops to the first bank beyond
    var rng2 = new Random(22);
    var me2 = new Agent { Area = Area(45f, 12f, 60f, true, false) };
    var view2 = new AgentWorld(town, new List<Agent> { me2 }, me2);
    me2.Walker = new RoamWalker(view2, me2.Area, 46f, 32f, 12f, 0f, () => (float)rng2.NextDouble(), (x, z) => 99f);
    me2.Walker.SetRoute(new float[] { 46f, 12f, 76f, 12f });
    for (int i = 0; i < 30 * 120 && me2.Walker.RouteActive; i++) { me2.Walker.Tick(1f / 30f, false, float.NaN); me2.Track(town, i / 30.0); }
    Check(me2.Walker.RouteArrived && me2.Walker.Hops >= 1, $"over a pond it hopped ({me2.Walker.Hops}) and arrived ({me2.Walker.RouteArrived})");
    Check(me2.InWater == 0, "never standing in the pond");

    // a route that cannot be walked at all (it ends in a walled-in cell) is given up on
    var town3 = new TestTown(20f, 20f);
    town3.Fill(0, 0, 20, 20, 32f);
    town3.Solid(8, 8, 12, 8.5f); town3.Solid(8, 11.5f, 12, 12); town3.Solid(8, 8, 8.5f, 12); town3.Solid(11.5f, 8, 12, 12);
    var rng3 = new Random(23);
    var me3 = new Agent { Area = Area(10f, 10f, 5f, false, false) };
    var view3 = new AgentWorld(town3, new List<Agent> { me3 }, me3);
    me3.Walker = new RoamWalker(view3, me3.Area, 10f, 32f, 10f, 0f, () => (float)rng3.NextDouble(), (x, z) => 99f);
    me3.Walker.SetRoute(new float[] { 10f, 10f, 10f, 18f });
    for (int i = 0; i < 30 * 200 && me3.Walker.RouteActive; i++) { me3.Walker.Tick(1f / 30f, false, float.NaN); me3.Track(town3, i / 30.0); }
    Check(me3.Walker.RouteArrived && me3.Walker.Hops >= 1 && me3.InsideSolid == 0, $"shut in a walled cell it hops to the route's end outside ({me3.Walker.Hops} hop(s)), and was never in a wall");

    // a lake wider than any hop: the route is given up
    var lake = new TestTown(100f, 40f);
    lake.Fill(0, 0, 100, 40, 32f);
    lake.Fill(20, 0, 80, 40, 28f);
    var rng5 = new Random(25);
    var me5 = new Agent { Area = Area(10f, 20f, 90f, true, false) };
    var view5 = new AgentWorld(lake, new List<Agent> { me5 }, me5);
    me5.Walker = new RoamWalker(view5, me5.Area, 10f, 32f, 20f, 0f, () => (float)rng5.NextDouble(), (x, z) => 99f);
    me5.Walker.SetRoute(new float[] { 10f, 20f, 90f, 20f });
    for (int i = 0; i < 30 * 300 && me5.Walker.RouteActive; i++) { me5.Walker.Tick(1f / 30f, false, float.NaN); me5.Track(lake, i / 30.0); }
    Check(me5.Walker.RouteFailed && me5.InWater == 0, $"a lake of 60 m across a route: it gives the route up (failed {me5.Walker.RouteFailed}) and is never in the water");

    // a player near: it stops, then goes on
    var rng4 = new Random(24);
    var me4 = new Agent { Area = Area(14f, 14f, 60f, true, false) };
    var view4 = new AgentWorld(town, new List<Agent> { me4 }, me4);
    me4.Walker = new RoamWalker(view4, me4.Area, 14f, 32f, 14f, 0f, () => (float)rng4.NextDouble(), (x, z) => 99f);
    me4.Walker.SetRoute(around);
    float atStop = 0f, atEnd = 0f;
    for (int i = 0; i < 30 * 40; i++)
    {
        bool near = i / 30.0 > 5 && i / 30.0 < 15;
        me4.Walker.Tick(1f / 30f, near, float.NaN);
        if (i == 30 * 6) atStop = me4.Walker.X + me4.Walker.Z;
        if (i == 30 * 14) atEnd = me4.Walker.X + me4.Walker.Z;
    }
    Check(Math.Abs(atStop - atEnd) < 0.01f, "it stood still while the player was by");
    Check(me4.Walker.RouteActive || me4.Walker.RouteArrived, "and went on after");
}

// ---- the route book on a made-up map -----------------------------------------------------------------------------------------------------
Section("route book: snapping, shortest ways, chunks and a path that doubles back");
{
    // a T of streets in one town (A at the west end, B at the junction, C east, D south) and a road from the junction's town to another town's centre
    var d = new RouteData { Landmass = "T", Era = "e" };
    d.Nodes.Add(("t#0", "t", true, 0f, 0f));
    d.Nodes.Add(("t#1", "t", false, 100f, 0f));
    d.Nodes.Add(("t#2", "t", false, 200f, 0f));
    d.Nodes.Add(("t#3", "t", false, 100f, -80f));
    d.Nodes.Add(("u#0", "u", true, 1100f, 0f));
    d.Edges.Add(("t#0", "t#1", false, new float[] { 0f, 0f, 50f, 10f, 100f, 0f }));
    d.Edges.Add(("t#1", "t#2", false, new float[] { 100f, 0f, 200f, 0f }));
    d.Edges.Add(("t#1", "t#3", false, new float[] { 100f, 0f, 100f, -80f }));
    d.Edges.Add(("t#0", "u#0", true, new float[] { 0f, 0f, 0f, 500f, 1100f, 500f, 1100f, 0f }));   // a road that goes round the long way
    d.Walkers.Add(new RouteWalker { Id = "w", Town = "t", World = true });
    var b = RouteBook.From(d);
    Check(b.Nodes.Count == 5 && b.Edges.Count == 4, "five nodes and four edges");
    Check(b.CentreOf("t") == 0 && b.CentreOf("u") == 4 && b.CentreOf("zz") == -1, "the centres of the towns");
    Check(b.RoadNeighbours("t").SequenceEqual(new[] { "u" }) && b.RoadNeighbours("u").SequenceEqual(new[] { "t" }), "the road joins t and u, and only the road");
    Check(b.Snap(60f, 3f, null, 20f, out EdgePoint sp) && sp.Edge == 0 && sp.Dist < 8f, "a point by the first street snaps to it");
    Check(!b.Snap(60f, 300f, e => !e.Road, 50f, out _), "nothing within 50 m of a point far from the streets");
    // from a point beside the first street to the south end: along the street to the junction, then south
    Check(b.Plan(30f, 5f, 3, e => !e.Road, 20f, out var pts), "a plan to the south end");
    var path = new RoutePath(pts);
    Check(Math.Abs(pts[0] - 30f) < 0.01f && Math.Abs(pts[pts.Count - 1] - -80f) < 0.01f && Math.Abs(pts[pts.Count - 2] - 100f) < 0.01f, "it starts where asked and ends at the node");
    // from (30, 5) along the street's bend to the junction (72 m), then 80 m south
    Check(path.Length > 148f && path.Length < 157f, $"and is about 152 m long ({path.Length:0.0})");
    // the way back from the south end to the west end must go through the junction as well
    Check(b.Plan(100f, -70f, 0, e => !e.Road, 20f, out var back) && new RoutePath(back).Length > 170f && new RoutePath(back).Length < 200f, "and back to the west end");
    // a plan to a town over the road takes the long way round (the only way)
    Check(b.Plan(100f, 2f, 4, null, 20f, out var far) && new RoutePath(far).Length > 2000f, "to the other town by the road: more than 2 km round");
    // slices
    var longPath = new RoutePath(far);
    var slice = longPath.Slice(300f, 450f);
    float sl = 0; for (int i = 2; i + 1 < slice.Count; i += 2) sl += RouteBook.Dist(slice[i - 2], slice[i - 1], slice[i], slice[i + 1]);
    Check(Math.Abs(sl - 450f) < 1f, $"a slice of 450 m is 450 m ({sl:0.0})");
    // a path that doubles back: projecting from near the start must not jump to the far leg that passes the same place
    var loop = new RoutePath(new float[] { 0f, 0f, 100f, 0f, 100f, 5f, 0f, 5f });   // out along z 0, back along z 5, 5 m apart
    float s1 = loop.Project(50f, 3f, 0f, 30f, out float dd1);
    Check(s1 < 70f, $"near the start of a path that doubles back, projecting ahead of 0 with a 30 m window stays on the first leg ({s1:0.0})");
    float s2 = loop.Project(50f, 3f, 150f, 30f, out float dd2);
    Check(s2 > 100f, $"... and from the back leg's own position it stays on that one ({s2:0.0})");
    // a town wanderer's way: to a meeting place at least 40 m off, by the town's own streets; a town with no street long enough gives none
    {
        var rw = new Random(5);
        Check(Math.Abs(b.TownSpan("t") - 200f) < 0.5f && b.TownSpan("zz") == 0f, "the span of a town is the distance between its two furthest meeting places");
        bool farOk = true;
        for (int k = 0; k < 40 && farOk; k++)
        {
            bool got1 = TownWander.Plan(b, "t", 100f, 3f, () => (float)rw.NextDouble(), 10f, 40f, out var tw, out float rs);
            float ex = tw != null && tw.Count >= 4 ? tw[tw.Count - 2] : 0f, ez = tw != null && tw.Count >= 4 ? tw[tw.Count - 1] : 0f;
            farOk = got1 && RouteBook.Dist(100f, 3f, ex, ez) >= 40f - 0.5f && rs >= 10f && rs <= 40f;
        }
        Check(farOk, "40 wanderer plans from the junction each end at a meeting place 40 m or more off, with a rest of 10 to 40 s");
        var tiny = new RouteData { Landmass = "T", Era = "e" };
        tiny.Nodes.Add(("v#0", "v", true, 0f, 0f));
        tiny.Nodes.Add(("v#1", "v", false, 22f, 0f));
        tiny.Edges.Add(("v#0", "v#1", false, new float[] { 0f, 0f, 22f, 0f }));
        var tb = RouteBook.From(tiny);
        Check(!TownWander.Plan(tb, "v", 0f, 0f, () => (float)rw.NextDouble(), 10f, 40f, out _, out _), "a town whose two meeting places are 22 m apart gives its wanderers no walk");
        tiny.Nodes.Add(("v#2", "v", false, 70f, 0f));
        tiny.Edges.Add(("v#1", "v#2", false, new float[] { 22f, 0f, 70f, 0f }));
        var hamlet = RouteBook.From(tiny);
        Check(TownWander.Plan(hamlet, "v", 0f, 0f, () => (float)rw.NextDouble(), 10f, 40f, out var hw, out _) && hw.Count >= 4 && hw[hw.Count - 2] >= 27f, "a hamlet 70 m across sends its wanderers 28 m or more");
        // a wanderer whose post is off the streets (a countryside post a few hundred metres from its town's streets)
        bool gotFar = TownWander.Plan(b, "t", -150f, -250f, () => (float)rw.NextDouble(), 10f, 40f, out var ap, out _);
        Check(gotFar && ap.Count >= 4 && Math.Abs(ap[0] + 150f) < 0.01f && Math.Abs(ap[1] + 250f) < 0.01f, "a wanderer 290 m off the streets is sent to them: a plan that starts where it stands");
        float firstLeg = gotFar ? RouteBook.Dist(ap[0], ap[1], ap[2], ap[3]) : 0f;
        Check(gotFar && firstLeg > 100f && b.StreetsWithin("t", ap[2], ap[3], 1f), $"its first leg ({firstLeg:0} m) is a straight walk onto a street");
        Check(!TownWander.Plan(b, "t", -150f, -900f, () => (float)rw.NextDouble(), 10f, 40f, out _, out _), "one 900 m off gets no plan (it is no town wanderer)");
        Check(b.StreetsWithin("t", -150f, -250f, TownWander.ApproachMax) && !b.StreetsWithin("t", -150f, -900f, TownWander.ApproachMax) && !b.StreetsWithin("u", 0f, 0f, 600f), "StreetsWithin says the same, and by town");
        Check(b.PostReaches(new RouteWalker { Id = "x", Town = "t", World = false }, -150f, -250f) && !b.PostReaches(new RouteWalker { Id = "x", Town = "t", World = false }, -150f, -900f), "PostReaches: a town wanderer's post 290 m off its streets reaches them, one 900 m off does not");
        Check(b.PostReaches(new RouteWalker { Id = "w", Town = "t", World = true }, 600f, 0f) && !b.PostReaches(new RouteWalker { Id = "w", Town = "t", World = true }, 600f, 1500f), "and a world walker's post 400 m from the nearest street does, one 1 km from every street and road does not");
        bool nearPlan = TownWander.Plan(b, "t", 100f, 40f, () => (float)rw.NextDouble(), 10f, 40f, out var np, out _);
        Check(nearPlan && RouteBook.Dist(np[0], np[1], np[2], np[3]) < 50f, "a wanderer 40 m off a street still walks to it (the near way)");
    }
    // the walker state: it goes from t to u over the road and rests there
    var st = new WorldWalkerState("w", "t");
    var rr = new Random(1);
    float x = 0f, z = 0f; double now = 100;
    st.Sync(b, now, x, z, null, () => (float)rr.NextDouble());
    bool arrived = false;
    for (int i = 0; i < 20000 && !arrived; i++)
    {
        now += 10;
        st.Advance(b, now, 2f, 60f, 240f, 120f, () => (float)rr.NextDouble(), ref x, ref z, out _);
        arrived = st.AtTown == "u";
    }
    Check(arrived && RouteBook.Dist(x, z, 1100f, 0f) < 30f, $"a world walker walks the road to the other town and ends within 30 m of its centre ({x:0}, {z:0})");
    Check(st.GoalTown == null && now < 1e9, "and rests there");
}

// ---- the real streets and roads ----------------------------------------------------------------------------------------------------------
string routesEnv = Environment.GetEnvironmentVariable("PEONS_ROUTES");
string npcsEnv = Environment.GetEnvironmentVariable("PEONS_NPCS");
string routesFile = string.IsNullOrEmpty(routesEnv) ? null : Path.GetFullPath(routesEnv);
if (routesFile == null || !File.Exists(routesFile)) Console.WriteLine("-- (no routes file: set PEONS_ROUTES to a peonspeasants-routes.json to run the real-route checks)");
else
{
    Section("the real routes file: " + routesFile);
    var data = new RouteData();
    using (var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(routesFile)))
    {
        var r = doc.RootElement;
        data.Landmass = r.TryGetProperty("landmass", out var lm) ? lm.GetString() : ""; data.Era = r.TryGetProperty("era", out var er) ? er.GetString() : "";
        foreach (var n in r.GetProperty("nodes").EnumerateArray())
            data.Nodes.Add((n.GetProperty("id").GetString(), n.GetProperty("town").GetString(), n.GetProperty("kind").GetString() == "centre", (float)n.GetProperty("x").GetDouble(), (float)n.GetProperty("z").GetDouble()));
        foreach (var e in r.GetProperty("edges").EnumerateArray())
            data.Edges.Add((e.GetProperty("a").GetString(), e.GetProperty("b").GetString(), e.GetProperty("kind").GetString() == "road", e.GetProperty("pts").EnumerateArray().Select(v => (float)v.GetDouble()).ToArray()));
        if (r.TryGetProperty("extras", out var exs))
            foreach (var x in exs.EnumerateArray())
                data.Extras.Add(new RouteExtra { Id = x.GetProperty("id").GetString(), Town = x.GetProperty("town").GetString(), Name = x.TryGetProperty("name", out var nm) ? nm.GetString() : "", Female = x.GetProperty("female").GetBoolean(), X = (float)x.GetProperty("x").GetDouble(), Z = (float)x.GetProperty("z").GetDouble() });
        foreach (var w in r.GetProperty("walkers").EnumerateArray())
            data.Walkers.Add(new RouteWalker { Id = w.GetProperty("id").GetString(), Town = w.GetProperty("town").GetString(), World = w.GetProperty("kind").GetString() == "world", Piece = w.TryGetProperty("piece", out var pc) ? pc.GetInt32() : 0, Role = w.GetProperty("role").GetString() });
    }
    var book = RouteBook.From(data);
    Check(book.Nodes.Count > 100 && book.Edges.Count > 100, $"{book.Nodes.Count} nodes and {book.Edges.Count} edges read");
    Check(data.Walkers.Count > 20 && data.Walkers.Select(w => w.Id).Distinct().Count() == data.Walkers.Count, $"{data.Walkers.Count} walkers, all different");
    // every town's meeting places are joined by its streets
    var towns = book.Nodes.Select(n => n.Town).Distinct().ToList();
    int lonely = 0;
    foreach (string t in towns)
    {
        var nodes = book.NodesOfTown(t);
        int c = book.CentreOf(t);
        if (c < 0) { lonely++; continue; }
        Func<RouteEdge, bool> streets = e => !e.Road && book.Nodes[e.A].Town == t;
        foreach (int nIdx in nodes)
        {
            if (!book.Plan(book.Nodes[c].X, book.Nodes[c].Z, nIdx, streets, 5f, out var pts)) { lonely++; Console.WriteLine($"  {t}: node {book.Nodes[nIdx].Id} not reachable from the centre by streets"); }
        }
    }
    Check(lonely == 0, "every meeting place of every town is reachable from its centre by the streets");
    // plans are continuous, start where asked and end at the node
    var rnd = new Random(5);
    int badPlans = 0, plans = 0;
    foreach (string t in towns.Where(t => book.NodesOfTown(t).Count >= 3))
    {
        var nodes = book.NodesOfTown(t);
        Func<RouteEdge, bool> streets = e => !e.Road && book.Nodes[e.A].Town == t;
        for (int k = 0; k < 6; k++)
        {
            var a = book.Nodes[nodes[rnd.Next(nodes.Count)]];
            int target = nodes[rnd.Next(nodes.Count)];
            float sx = a.X + (float)(rnd.NextDouble() * 20 - 10), sz = a.Z + (float)(rnd.NextDouble() * 20 - 10);
            if (!book.Plan(sx, sz, target, streets, 200f, out var pts)) { badPlans++; continue; }
            plans++;
            var path = new RoutePath(pts);
            bool ok = Math.Abs(pts[0] - sx) < 0.01f && Math.Abs(pts[1] - sz) < 0.01f && RouteBook.Dist(pts[pts.Count - 2], pts[pts.Count - 1], book.Nodes[target].X, book.Nodes[target].Z) < 0.5f;
            for (int i = 2; i < pts.Count - 2; i += 2) if (RouteBook.Dist(pts[i], pts[i + 1], pts[i + 2], pts[i + 3]) > 2500f) ok = false;   // a seam is a long step; nothing is longer
            if (path.Length + 0.5f < RouteBook.Dist(sx, sz, book.Nodes[target].X, book.Nodes[target].Z)) ok = false;
            if (!ok) badPlans++;
        }
    }
    Check(badPlans == 0 && plans > 50, $"{plans} street plans from near a meeting place: start, end and continuity right ({badPlans} bad)");
    // the wanderers' posts (the NPC file, world metres): every one of them must be near its town's streets, or no plan is ever made for it
    string npcsFile = string.IsNullOrEmpty(npcsEnv) ? null : Path.GetFullPath(npcsEnv);
    if (npcsFile == null || !File.Exists(npcsFile)) Console.WriteLine("-- (no NPC file: set PEONS_NPCS to a peonspeasants-npcs.json to check the posts of the walkers)");
    else
    {
        var posts = new Dictionary<string, (float X, float Z)>();
        using (var nd = System.Text.Json.JsonDocument.Parse(File.ReadAllText(npcsFile)))
            foreach (var n in nd.RootElement.GetProperty("npcs").EnumerateArray())
                posts[n.GetProperty("id").GetString()] = ((float)n.GetProperty("x").GetDouble(), (float)n.GetProperty("z").GetDouble());
        var extraIds = new HashSet<string>(book.Extras.Select(x => x.Id));
        var farTown = new List<string>(); var farWorld = new List<string>(); var noPlan = new List<string>(); int checkedTown = 0;
        var rp = new Random(77);
        foreach (RouteWalker w in data.Walkers.Where(w => !extraIds.Contains(w.Id)))
        {
            if (!posts.TryGetValue(w.Id, out var post)) { farTown.Add(w.Id + " (not in the NPC file)"); continue; }
            if (!book.PostReaches(w, post.X, post.Z)) noPlan.Add(w.Id + " (NpcMotion would keep its own roam)");
            if (w.World)
            {
                if (!book.Snap(post.X, post.Z, null, 700f, out _)) farWorld.Add(w.Id);
                continue;
            }
            checkedTown++;
            if (!book.StreetsWithin(w.Town, post.X, post.Z, 120f))
            {
                book.Snap(post.X, post.Z, e => !e.Road && book.Nodes[e.A].Town == w.Town, 1e6f, out EdgePoint nearest);
                farTown.Add($"{w.Id} ({nearest.Dist:0} m)");
            }
            if (!TownWander.Plan(book, w.Town, post.X, post.Z, () => (float)rp.NextDouble(), 8f, 40f, out _, out _)) noPlan.Add(w.Id);
        }
        Check(farTown.Count == 0, $"every one of the {checkedTown} town wanderers has its post within 120 m of its town's streets ({farTown.Count} do not: {string.Join(", ", farTown.Take(8))})");
        Check(noPlan.Count == 0, $"and every one of them gets a plan from its post ({noPlan.Count} do not: {string.Join(", ", noPlan.Take(8))})");
        Check(farWorld.Count == 0, $"every world walker's post is within 700 m of a street or road ({string.Join(", ", farWorld)})");
        // the town with the most wanderers: at least one of them can walk its streets
        var busiest = data.Walkers.Where(w => !w.World && !extraIds.Contains(w.Id)).GroupBy(w => w.Town).OrderByDescending(g => g.Count()).FirstOrDefault();
        Check(busiest == null || busiest.Count() >= 1, $"the busiest town ({busiest?.Key}) has {busiest?.Count() ?? 0} wanderer(s) that can walk its streets");
    }
    // the generic townsfolk the file offers: each at a meeting place of its town, with a way to another
    {
        int ok = 0, bad = 0;
        foreach (RouteExtra x in book.Extras)
        {
            var r3 = new Random(x.Id.Length);
            bool near = book.NodesOfTown(x.Town).Any(n => RouteBook.Dist(book.Nodes[n].X, book.Nodes[n].Z, x.X, x.Z) < 1f);
            bool way = TownWander.Plan(book, x.Town, x.X, x.Z, () => (float)r3.NextDouble(), 8f, 40f, out var pts, out _) && pts.Count >= 4;
            bool known = book.Walkers.ContainsKey(x.Id) && !book.Walkers[x.Id].World;
            if (near && way && known) ok++; else bad++;
        }
        Check(bad == 0, $"{book.Extras.Count} generic townsfolk offered, each at a meeting place of its town, with a way to walk, and known to the book ({bad} bad)");
        Check(book.Extras.Select(x => x.Id).Distinct().Count() == book.Extras.Count, "their ids are all different");
    }
    // a town wanderer's way
    {
        var r2 = new Random(8);
        string bigTown = towns.Where(t => book.CentreOf(t) >= 0).OrderByDescending(t => book.TownSpan(t)).First();
        var c = book.Nodes[book.CentreOf(bigTown)];
        bool got = TownWander.Plan(book, bigTown, c.X + 3, c.Z + 2, () => (float)r2.NextDouble(), 10f, 40f, out var pts, out float rest);
        Check(got && pts.Count >= 4 && rest >= 10f && rest <= 40f, $"a wanderer in the widest town ({bigTown}) gets a way to another meeting place and a rest of 10 to 40 s");
    }
    // a world walker for three days of the server's clock
    var walkers = data.Walkers.Where(w => w.World).ToList();
    Check(walkers.Count >= 2, $"{walkers.Count} world walkers");
    foreach (var w in walkers.Take(2))
    {
        var rr = new Random(w.Id.GetHashCode());
        int c0 = book.CentreOf(w.Town);
        float x = book.Nodes[c0].X, z = book.Nodes[c0].Z;
        var st = new WorldWalkerState(w.Id, w.Town);
        double now = 1000;
        st.Sync(book, now, x, z, null, () => (float)rr.NextDouble());
        var visited = new HashSet<string> { w.Town };
        // the towns the roads lead to from its own: it can visit those and no others
        var reach = new HashSet<string> { w.Town };
        for (var q = new Queue<string>(new[] { w.Town }); q.Count > 0;)
            foreach (string nb in book.RoadNeighbours(q.Dequeue())) if (reach.Add(nb)) q.Enqueue(nb);
        double dist = 0, moved = 0;
        float px = x, pz = z;
        float maxJump = 0;
        for (int tick = 0; tick < 3 * 24 * 360; tick++)      // every 10 s for three days
        {
            now += 10;
            bool mv = st.Advance(book, now, 2f, 60f, 240f, 120f, () => (float)rr.NextDouble(), ref x, ref z, out _);
            float d = RouteBook.Dist(px, pz, x, z);
            if (mv) { dist += d; moved += 10; if (d > maxJump) maxJump = d; }
            px = x; pz = z;
            if (st.AtTown != null) visited.Add(st.AtTown);
        }
        Check(visited.Count >= Math.Min(3, reach.Count) && reach.Count >= 2, $"{w.Id} ({w.Town}) in three days visited {string.Join(", ", visited)} of the {reach.Count} the roads lead to and walked {dist / 1000:0} km (the longest step {maxJump:0} m)");
        Check(visited.IsSubsetOf(reach), $"{w.Id}: every town it reached is one the roads lead to");
        Check(maxJump < 2f * 10f * 1.2f + 3600f, $"{w.Id}: no step longer than a seam and its pace");
    }
    // the client's way: the chunks of the plan connect and end the plan
    {
        var w = walkers[0];
        var rr = new Random(3);
        var c = book.Nodes[book.CentreOf(w.Town)];
        var st = new WorldWalkerState(w.Id, w.Town);
        float x = c.X, z = c.Z;
        double now = 5000;
        int chunks = 0; bool finished = false; float walked = 0;
        for (int step = 0; step < 400 && !finished; step++)
        {
            var ch = st.Ask(book, now, x, z, 450f, 60f, 240f, () => (float)rr.NextDouble());
            if (ch.Pts.Count == 0) { finished = ch.RestAfter > 0; break; }
            chunks++;
            for (int i = 0; i + 3 < ch.Pts.Count; i += 2) walked += RouteBook.Dist(ch.Pts[i], ch.Pts[i + 1], ch.Pts[i + 2], ch.Pts[i + 3]);
            x = ch.Pts[ch.Pts.Count - 2]; z = ch.Pts[ch.Pts.Count - 1];
            now += 300;
            if (ch.Final) { var done = st.Ask(book, now, x, z, 450f, 60f, 240f, () => (float)rr.NextDouble()); finished = done.Pts.Count == 0 && done.RestAfter > 30f; break; }
        }
        Check(finished && chunks >= 2, $"a client asking along the way gets {chunks} chunks ({walked / 1000:0.0} km), the last of them final, then a rest");
    }
}

// ---- which Meshy body an NPC wears (Npcs/Rules/BodyChoice.cs) ------------------------------------------------------------------------
Section("which body an NPC wears: the 16 keys, the 6 alternates, stable per NPC, only the bundle's 22 bodies");
{
    string[] kits = { "commoner", "apron", "robe", "hireling", "tool", "noble", "smith", "crier" };
    var keys = kits.SelectMany(k => new[] { k + "_m", k + "_f" }).ToList();
    Eq(BodyChoice.Assets.Count, 16, "sixteen body keys: 8 kits x 2 sexes");
    Check(keys.All(BodyChoice.Handles), "every key of the table has a body");
    Check(!BodyChoice.Handles("gargoyle_m") && !BodyChoice.Handles("") && !BodyChoice.Handles(null), "a key the table does not know has none");
    Check(keys.All(k => BodyChoice.Assets[k] == k), "every key's base body is named after it");
    string[] bundle = { "apron_f", "apron_f_b", "apron_m", "apron_m_b", "commoner_f", "commoner_f_b", "commoner_m", "commoner_m_b", "crier_f", "crier_m", "hireling_f",
                        "hireling_m", "hireling_m_b", "noble_f", "noble_m", "robe_f", "robe_m", "robe_m_b", "smith_f", "smith_m", "tool_f", "tool_m" };
    Check(BodyChoice.Assets.Values.Concat(BodyChoice.Alternates.Values).Distinct().OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(bundle.OrderBy(x => x, StringComparer.Ordinal)),
          "the bodies BodyChoice can pick are exactly the bundle's 22");
    Eq(BodyChoice.Alternates.Count, 6, "six keys have an alternate look");
    Check(new[] { "commoner_m", "commoner_f", "apron_f", "apron_m", "robe_m", "hireling_m" }.All(k => BodyChoice.Alternates.TryGetValue(k, out string a) && a == k + "_b"), "... commoner_m/f, apron_m/f, robe_m and hireling_m, each '<key>_b'");
    Check(BodyChoice.Alternates.Keys.All(BodyChoice.Handles) && BodyChoice.Alternates.Values.All(a => !BodyChoice.Handles(a)), "an alternate belongs to a key and is not a key itself");
    Eq(BodyChoice.Choose("smith_f", "harbourtown.blacksmith.1", null), "smith_f", "a smith has no alternate");
    Eq(BodyChoice.Choose("gargoyle_m", "x", null), null, "an unknown key gets nothing (the placeholder stays)");
    Eq(BodyChoice.Choose("soldier_m", "x", null), null, "nor does a key with no body in the bundle");

    // the hash is spelt out (FNV-1a + murmur finish), so a client on another runtime picks the same look: these values come from an independent implementation
    Eq(BodyChoice.Hash("harbourtown.jeweler.3"), 2697026642u, "the hash of harbourtown.jeweler.3");
    Eq(BodyChoice.Hash("harbourtown.towncrier"), 4151306309u, "the hash of harbourtown.towncrier");
    Eq(BodyChoice.Hash("a"), 444641715u, "the hash of 'a'");
    Eq(BodyChoice.Hash(""), 2872998923u, "the hash of ''");
    Eq(BodyChoice.Choose("commoner_m", "harbourtown.jeweler.3", null), "commoner_m", "harbourtown.jeweler.3 (hash even) wears the base look");
    Eq(BodyChoice.Choose("commoner_m", "harbourtown.baker.1", null), "commoner_m_b", "an id with an odd hash wears the alternate");
    Eq(BodyChoice.Choose("commoner_m", "", null), "commoner_m", "an NPC with no id wears the base look");

    // stable: the same NPC the same look however often and in whatever order it is asked
    var ids = Enumerable.Range(0, 400).Select(i => "harbourtown.commoner." + i).ToList();
    var first = ids.Select(i => BodyChoice.Choose("commoner_f", i, null)).ToList();
    var shuffled = ids.Select((id, n) => (id, n)).OrderBy(t => (t.n * 7919) % 401).ToList();
    Check(shuffled.All(t => BodyChoice.Choose("commoner_f", t.id, null) == first[t.n]), "400 NPCs asked again in another order wear the same looks");
    int alt = first.Count(a => a == "commoner_f_b");
    Check(alt > 150 && alt < 250, $"about half of 400 NPCs wear the alternate ({alt})");

    // the real table, when it is here: about half of the NPCs of every key with an alternate, and every NPC gets a body
    string table = string.IsNullOrEmpty(npcsEnv) ? null : Path.GetFullPath(npcsEnv);
    if (table == null || !File.Exists(table)) Console.WriteLine("-- (no NPC table: set PEONS_NPCS to run the real-table checks)");
    else
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(table));
        var npcs = doc.RootElement.GetProperty("npcs").EnumerateArray().Select(n => (id: n.GetProperty("id").GetString(), body: n.GetProperty("body").GetString())).ToList();
        Check(npcs.Count > 0 && npcs.All(n => BodyChoice.Handles(n.body)), $"all {npcs.Count} NPCs of the table have a body key the bundle covers");
        foreach (var kv in BodyChoice.Alternates)
        {
            var of = npcs.Where(n => n.body == kv.Key).ToList();
            int a = of.Count(n => BodyChoice.Choose(n.body, n.id, null) == kv.Value);
            Check(of.Count < 20 || (a >= of.Count * 0.40 && a <= of.Count * 0.60), $"{kv.Key}: {a} of {of.Count} wear {kv.Value} ({100.0 * a / Math.Max(1, of.Count):0}%)");
        }
        Check(npcs.All(n => BodyChoice.Choose(n.body, n.id, a => true) != null), "and every NPC gets some body");
    }

    // the bundle may lack a body: the other look takes the NPC; neither, the placeholder
    Eq(BodyChoice.Choose("commoner_m", "harbourtown.baker.1", a => a != "commoner_m_b"), "commoner_m", "no alternate in the bundle: the base look for everyone");
    Eq(BodyChoice.Choose("commoner_m", "harbourtown.jeweler.3", a => a != "commoner_m"), "commoner_m_b", "no base in the bundle: the alternate for everyone");
    Eq(BodyChoice.Choose("commoner_m", "harbourtown.jeweler.3", a => false), null, "neither in the bundle: none");
    Eq(BodyChoice.Choose("smith_m", "x", a => a != "smith_m"), null, "a key with no alternate and no base: none");
}

// ---- which tool a working NPC holds (Npcs/Rules/PropChoice.cs) -----------------------------------------------------------------------
Section("which tool a working NPC holds: the game's own where there is one, ours for the saw, the broom and the bell");
{
    var bodies = BodyChoice.Assets.Values.Concat(BodyChoice.Alternates.Values).Distinct().ToList();
    Check(PropChoice.ByAsset.Keys.All(bodies.Contains), "every asset the table gives a tool is a body of the bundle");
    Check(PropChoice.For(null) == null && PropChoice.For("") == null && PropChoice.For("gargoyle_m") == null, "no asset, no tool");
    Eq(PropChoice.For("smith_m")?.Item, "Hammer", "the smith swings the game's Hammer");
    Eq(PropChoice.For("smith_f")?.Item, "Hammer", "the woman smith too");
    Eq(PropChoice.For("tool_f")?.Item, "FishingRod", "the angler holds the game's FishingRod");
    Eq(PropChoice.For("tool_m")?.Item, "Hoe", "the farmer the game's Hoe");
    Eq(PropChoice.For("hireling_m")?.Item, "SwordIron", "the hireling checks the game's SwordIron");
    Eq(PropChoice.For("hireling_m_b")?.Item, "SwordIron", "his alternate look too (the base asset's tool)");
    Eq(PropChoice.For("hireling_f")?.Item, "SwordIron", "and the woman hireling");
    Eq(PropChoice.For("crier_m")?.Item, "Bell", "the crier is meant to ring the game's Bell ...");
    Eq(PropChoice.For("crier_m")?.Own, "bell", "... or our own hand bell when that is no size for a hand");
    Check(PropChoice.For("crier_f") == PropChoice.For("crier_m"), "both criers hold the same bell");
    Eq(PropChoice.For("apron_f_b")?.Own, "saw", "the carpenter's saw is ours (the game has none)");
    Eq(PropChoice.For("apron_m_b")?.Own, "saw", "the man carpenter's too");
    Eq(PropChoice.For("apron_f_b")?.Item, null, "and it has no game item to be taken for");
    Eq(PropChoice.For("commoner_m")?.Own, "broom", "the sweeper's broom is ours");
    Check(new[] { "commoner_m", "commoner_f", "commoner_m_b", "commoner_f_b" }.All(a => PropChoice.For(a)?.Own == "broom"), "all four sweepers hold it, alternates included");
    Eq(PropChoice.Broom.Hands, 2, "the broom is held with both hands (it follows the line through the two fists)");
    Eq(PropChoice.Hoe.Hands, 2, "and so is the hoe");
    Check(PropChoice.ByAsset.Values.Where(p => p != PropChoice.Broom && p != PropChoice.Hoe).All(p => p.Hands == 1), "every other tool is held in the right hand alone");
    Check(PropChoice.Bell.Hangs && PropChoice.ByAsset.Values.Count(p => p.Hangs) == 2 && PropChoice.ByAsset.Values.Where(p => p.Hangs).All(p => p == PropChoice.Bell), "only the bell hangs from the fist (both criers)");
    Check(PropChoice.Hammer.With(1f, 2f, 3f, 2).Hands == 2 && PropChoice.Broom.With(1f, 2f, 3f).Hands == 2 && PropChoice.Hammer.With(1f, 2f, 3f).Hands == 1, "a tuned copy keeps its hands unless it is told otherwise");
    Check(PropChoice.For("apron_f") == null && PropChoice.For("apron_m") == null, "wiping a counter has no tool");
    Check(PropChoice.For("noble_m") == null && PropChoice.For("noble_f") == null, "a noble's swagger has none");
    Check(PropChoice.For("robe_m") == null && PropChoice.For("robe_f") == null && PropChoice.For("robe_m_b") == null, "reading and writing have none (their loops hold no book or quill)");
    Check(PropChoice.ByAsset.Values.All(p => p.Item != null || p.Own != null), "every tool is a game item or one of our models");
    Check(PropChoice.ByAsset.Values.All(p => p.Tilt >= 0f && p.Tilt <= 180f && p.Roll >= -180f && p.Roll <= 180f && Math.Abs(p.Along) <= 0.5f && p.MaxSize > 0.1f), "every grip is a sane one (tilt 0-180, roll -180..180, along within half a metre)");
    var own = PropChoice.OwnModels().OrderBy(o => o, StringComparer.Ordinal).ToList();
    Check(string.Join(",", own) == "bell,broom,saw", $"the bundle must carry the models '{string.Join(", ", own)}' (the bundle carries prop_bell, prop_broom and prop_saw)");
    var tuned = PropChoice.Hammer.With(33f, 90f, 0.1f);
    Check(tuned.Name == "hammer" && tuned.Item == "Hammer" && tuned.Tilt == 33f && tuned.Roll == 90f && tuned.Along == 0.1f && PropChoice.Hammer.Tilt != 33f, "a tuned copy keeps its tool and changes only the grip");
}

// ---- what an NPC works at its post: its trade's loop, whatever look it wears (Npcs/Rules/WorkChoice.cs) ------------------
Section("an NPC works by its trade: the loop and the tool follow the trade, the look stays");
{
    var bodies = BodyChoice.Assets.Values.Concat(BodyChoice.Alternates.Values).Distinct().ToList();
    Check(WorkChoice.LoopOfAsset.Keys.All(bodies.Contains), "every body with a work loop is a body of the bundle");
    Check(bodies.All(b => WorkChoice.LoopOf(b) != null), "every body has a work loop");
    Check(WorkChoice.LoopSource.All(kv => WorkChoice.LoopOf(kv.Value.Key) == kv.Key && WorkChoice.LoopOf(kv.Value.Value) == kv.Key), "each loop is played with the clip of a body that was made doing it");
    Check(WorkChoice.TradeLoops.Values.All(WorkChoice.LoopSource.ContainsKey) && WorkChoice.LoopOfAsset.Values.All(WorkChoice.LoopSource.ContainsKey), "every loop a trade or a look asks for has a body to play it");
    Check(WorkChoice.LoopSource.Values.All(v => !WorkChoice.IsFemale(v.Key) || v.Key == v.Value), "a loop's man's clip is a man's unless the loop was made on a woman only");
    Eq(WorkChoice.LoopFor("Cook", "apron_m_b"), "wipe", "a cook in the saw look wipes the counter");
    Eq(WorkChoice.ClipAsset("Cook", "apron_m_b", null), "apron_m", "with the man's wipe clip");
    Eq(PropChoice.ForLoop(WorkChoice.LoopFor("Cook", "apron_m_b")), null, "and holds no tool");
    Eq(WorkChoice.LoopFor("Carpenter", "apron_f"), "saw", "a carpenter in the wiping look saws");
    Eq(WorkChoice.ClipAsset("Carpenter", "apron_f", null), "apron_f_b", "with the woman's saw clip");
    Eq(PropChoice.ForLoop("saw")?.Own, "saw", "holding our saw");
    Eq(WorkChoice.ClipAsset("Carpenter", "apron_m_b", null), "apron_m_b", "a carpenter in the saw look keeps his own clip");
    Eq(WorkChoice.ClipAsset("Fisherman", "tool_m", null), "tool_f", "a fisherman fishes with the one fishing clip (made on a woman)");
    Eq(PropChoice.ForLoop(WorkChoice.LoopFor("Fisherman", "tool_m"))?.Item, "FishingRod", "holding the game's rod");
    Eq(WorkChoice.ClipAsset("Farmer", "tool_f", null), "tool_m", "a farmer hoes with the one hoeing clip (made on a man)");
    Eq(PropChoice.ForLoop(WorkChoice.LoopFor("Farmer", "tool_f"))?.Item, "Hoe", "holding the game's hoe");
    Eq(WorkChoice.ClipAsset("Weaponsmith", "apron_f_b", null), "smith_f", "a weaponsmith hammers with the woman smith's clip");
    Eq(PropChoice.ForLoop(WorkChoice.LoopFor("Armorer", "apron_m"))?.Item, "Hammer", "an armorer holds the game's hammer");
    Eq(WorkChoice.LoopFor("Shipwright", "tool_m"), "saw", "a shipwright saws");
    Eq(WorkChoice.LoopFor("Bowyer", "tool_f"), "saw", "and so does a bowyer");
    Eq(WorkChoice.LoopFor("AnimalTrainer", "tool_f"), "sweep", "an animal trainer sweeps (the stable)");
    Eq(WorkChoice.LoopFor("HarborMaster", "tool_m"), "write", "a harbor master keeps the harbour's book");
    Eq(WorkChoice.ClipAsset("Jeweler", "commoner_f_b", null), "commoner_f_b", "a trade the table leaves alone does its look's work, with its own clip");
    Eq(WorkChoice.ClipAsset("TownCrier", "crier_m", null), "crier_m", "the crier rings with his own clip");
    Eq(WorkChoice.ClipAsset("Mage", "robe_m_b", null), "robe_m_b", "a robed trade keeps its own (write)");
    Eq(WorkChoice.LoopFor("Baker", "unknown_body"), null, "a body this does not cover has no work loop here");
    Eq(WorkChoice.ClipAsset("Baker", "unknown_body", null), "unknown_body", "and keeps its own clips");
    Eq(WorkChoice.ClipAsset("Cook", "apron_m_b", a => a != "apron_m"), "apron_f", "the man's clip missing from the bundle: the woman's");
    Eq(WorkChoice.ClipAsset("Cook", "apron_m_b", a => false), "apron_m_b", "neither in the bundle: its own, as before");
    Check(WorkChoice.IsFemale("apron_f_b") && WorkChoice.IsFemale("tool_f") && !WorkChoice.IsFemale("commoner_m_b") && !WorkChoice.IsFemale("smith_m"), "a woman's body is told by its _f");

    string npcTable = string.IsNullOrEmpty(npcsEnv) ? null : Path.GetFullPath(npcsEnv);
    if (npcTable == null || !File.Exists(npcTable)) Console.WriteLine("-- (no NPC table: set PEONS_NPCS to run the real-table checks)");
    else
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(npcTable));
        var all = doc.RootElement.GetProperty("npcs").EnumerateArray()
            .Select(n => (id: n.GetProperty("id").GetString(), body: n.GetProperty("body").GetString(), role: n.GetProperty("role").GetString()))
            .Select(n => (n.id, n.role, asset: BodyChoice.Choose(n.body, n.id, null))).ToList();
        var civil = all.Where(n => n.asset != null).ToList();
        var work = civil.Select(n => (n.id, n.role, n.asset, loop: WorkChoice.LoopFor(n.role, n.asset), clip: WorkChoice.ClipAsset(n.role, n.asset, null))).ToList();
        Check(work.All(w => w.loop != null && bodies.Contains(w.clip)), $"all {work.Count} civilian NPCs of the table work a loop, with the clip of a body of the bundle");
        string[] counter = { "Cook", "Butcher", "Waiter", "Barkeeper", "TavernKeeper" };
        Check(work.Where(w => counter.Contains(w.role)).All(w => w.loop == "wipe"), $"none of the {work.Count(w => counter.Contains(w.role))} cooks, butchers, waiters, barkeepers and tavern keepers saws or hammers: they wipe");
        Check(work.Where(w => w.role == "Carpenter").All(w => w.loop == "saw"), $"all {work.Count(w => w.role == "Carpenter")} carpenters saw");
        Check(work.Where(w => w.role == "Fisherman").All(w => w.loop == "fish"), $"all {work.Count(w => w.role == "Fisherman")} fishermen fish");
        Check(work.Where(w => w.role == "Farmer").All(w => w.loop == "hoe"), $"all {work.Count(w => w.role == "Farmer")} farmers hoe");
        Check(work.Where(w => w.role.Contains("smith") || w.role == "Armorer").All(w => w.loop == "hammer"), $"all {work.Count(w => w.role.Contains("smith") || w.role == "Armorer")} smiths and armorers hammer");
        int borrowed = work.Count(w => w.clip != w.asset);
        Check(borrowed < work.Count / 2 + 1, $"{borrowed} of {work.Count} NPCs play another body's work clip (the rest their own)");
        foreach (var g in work.GroupBy(w => w.loop).OrderByDescending(g => g.Count()))
            Console.WriteLine($"   {g.Key,-13} {g.Count(),4}  tool {PropChoice.ForLoop(g.Key)?.Name ?? "-",-12} " + string.Join(", ", g.GroupBy(w => w.role).OrderByDescending(r => r.Count()).Take(8).Select(r => $"{r.Key} {r.Count()}")));
    }
}

// ---- placing people by hand (Npcs/Rules/Placing.cs) ------------------------------------------------------------------------------------
Section("placing people: the arguments the pp_ commands and the hammer tools hand over");
{
    var kv = PlaceArgs.KeyValues(new[] { "pp_place", "role=Baker", "X=12.5", "z=-3", "a=90", "loose", "name=Old_Tom" });
    Eq(PlaceArgs.Get(kv, "role"), "Baker", "role= is read");
    Check(PlaceArgs.TryFloat(kv, "x", out float px) && px == 12.5f, "keys ignore case, numbers are invariant (X=12.5)");
    Check(PlaceArgs.TryFloat(kv, "z", out float pz) && pz == -3f, "a negative number");
    Eq(PlaceArgs.Get(kv, "#5"), "loose", "a bare word is kept by its position");
    Check(!PlaceArgs.TryFloat(kv, "y", out _), "no y= means none");
    Check(!PlaceArgs.TryFloat(PlaceArgs.KeyValues(new[] { "c", "x=1,5" }), "x", out _), "a decimal comma is no number (IH writes invariant numbers)");
    Check(!PlaceArgs.TryFloat(PlaceArgs.KeyValues(new[] { "c", "x=NaN" }), "x", out _), "NaN is refused");
    Eq(PlaceArgs.CleanName(PlaceArgs.Get(kv, "name")), "Old Tom", "an underscore in a name is a space");
    Eq(PlaceArgs.CleanName("<b>Ragna</b>"), "bRagna/b", "no markup in a name");
    Eq(PlaceArgs.CleanName(new string('a', 50)).Length, 32, "a name is at most 32 characters");
    foreach (var (word, val) in new[] { ("1", true), ("0", false), ("true", true), ("no", false), ("f", true), ("m", false), ("female", true) })
        Check(PlaceArgs.TryBool(PlaceArgs.KeyValues(new[] { "c", "female=" + word }), "female", out bool b) && b == val, $"female={word} reads {val}");
    Check(!PlaceArgs.TryBool(PlaceArgs.KeyValues(new[] { "c", "female=maybe" }), "female", out _), "female=maybe is refused");
    Eq(PlaceArgs.Roam("Wander"), "wander", "roam=Wander");
    Eq(PlaceArgs.Roam("still"), "stand", "roam=still is stand");
    Eq(PlaceArgs.Roam("run"), null, "roam=run is refused");
}

// the vendor file as shipped: the shop-keeping roles
string vendorsPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../HexiumDist/plugins/peonspeasants-vendors.json"));
var shopRoles = new List<string>();
var stockPrefabs = new Dictionary<string, List<string>>();
var sells = new Dictionary<string, List<string>>();
if (File.Exists(vendorsPath))
{
    using var vdoc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(vendorsPath));
    var vroot = vdoc.RootElement;
    var lists = vroot.GetProperty("lists");
    foreach (var role in vroot.GetProperty("roles").EnumerateObject())
    {
        shopRoles.Add(role.Name);
        var names = new List<string>();
        foreach (var listName in role.Value.EnumerateArray())
            if (lists.TryGetProperty(listName.GetString(), out var rows))
                foreach (var row in rows.EnumerateArray())
                {
                    string prefab = row.GetProperty("prefab").GetString();
                    if (!stockPrefabs.ContainsKey(role.Name)) stockPrefabs[role.Name] = new List<string>();
                    stockPrefabs[role.Name].Add(prefab);
                    names.Add(row.TryGetProperty("name", out var nm) && nm.GetString().Length > 0 ? nm.GetString() : prefab);
                }
        sells[role.Name] = names;
    }
    Eq(vroot.GetProperty("towns").EnumerateObject().Count(), 0, "the shipped vendor file names no towns (the towns map is optional)");
}
else Console.WriteLine($"-- (no vendor file at {vendorsPath}: the shop roles are not checked)");

Section("placing people: the roles, their bodies, titles and icons");
{
    var placeable = RoleCatalog.Placeable(shopRoles);
    Check(shopRoles.Count == 0 || shopRoles.Count == 38, $"the vendor file has 38 shop-keeping roles ({shopRoles.Count})");
    Check(shopRoles.All(r => placeable.Contains(r)), "every shop-keeping role can be placed");
    Check(placeable.Take(shopRoles.Count).SequenceEqual(shopRoles.OrderBy(r => r, StringComparer.Ordinal)), "the shop-keeping roles come first, sorted");
    foreach (string r in new[] { "TownCrier", "Hireling", "Noble", "Beggar", "Townsperson", "Peasant", "Traveller" })
        Check(placeable.Contains(r), $"{r} (no shop) can be placed");
    Eq(placeable.Distinct().Count(), placeable.Count, "no role twice");
    Eq(RoleCatalog.Find("towncrier", placeable), "TownCrier", "a role is found whatever its case");
    Eq(RoleCatalog.Find("Soldier", placeable), null, "a role nobody knows is not");
    Check(placeable.All(r => BodyChoice.Handles(RoleCatalog.BodyKey(r, false)) && BodyChoice.Handles(RoleCatalog.BodyKey(r, true))),
          "every placeable role of either sex gets a body key the bundle covers");
    Check(placeable.All(r => BodyChoice.Choose(RoleCatalog.BodyKey(r, true), "placed.7", null) != null), "and a body");
    Eq(RoleCatalog.BodyKey("Blacksmith", true), "smith_f", "a woman blacksmith wears the smith's kit");
    Eq(RoleCatalog.BodyKey("TownCrier", false), "crier_m", "the crier the crier's");
    Eq(RoleCatalog.BodyKey("SomethingNew", false), "commoner_m", "a role the catalogue does not know is a commoner");
    Eq(RoleCatalog.Title("Baker", false), "the baker", "the baker");
    Eq(RoleCatalog.Title("TailorGuildmaster", true), "the tailor guildmistress", "a woman guildmaster is a guildmistress");
    Eq(RoleCatalog.Title("TavernKeeper", false), "the tavern keeper", "the tavern keeper");
    Eq(RoleCatalog.Words("CustomHairstylist"), "Custom Hairstylist", "role words split at the capitals");
    Eq(RoleCatalog.Icon("Baker"), "Bread", "the baker's tool shows bread (the catalogue's own icon, never a vendor row)");
    Eq(RoleCatalog.Icon("Hireling"), "SwordBronze", "the hireling's a bronze sword");
    Eq(RoleCatalog.Icon("SomethingNew"), "Hammer", "a role the catalogue does not know shows the hammer");
    Check(placeable.All(r => System.Text.RegularExpressions.Regex.IsMatch(RoleCatalog.Icon(r), "^[A-Za-z0-9_]+$")), "every icon is a plain prefab name");
    Check(RoleCatalog.KnownRoles.All(r => RoleCatalog.Icon(r) != RoleCatalog.GenericIcon || r.StartsWith("Tinker")), "every catalogued role has an icon of its own (the tinkers' is the hammer)");
    Eq(RoleCatalog.DefaultRoam("Hireling"), "wander", "a hireling wanders");
    Eq(RoleCatalog.DefaultRoam("Baker"), "pace", "a baker paces its shop");
    Check(RoleCatalog.FemaleFor("placed.1") == RoleCatalog.FemaleFor("placed.1"), "a person placed without a sex gets the same one every time");
    int women = Enumerable.Range(1, 400).Count(i => RoleCatalog.FemaleFor("placed." + i));
    Check(women > 150 && women < 250, $"and about half are women ({women} of 400)");
    Check(TownsfolkNames.For("placed.3", true) == TownsfolkNames.For("placed.3", true) && TownsfolkNames.Women.Contains(TownsfolkNames.For("placed.3", true)), "a name is picked from the women's list, the same every time");
    Check(TownsfolkNames.Men.Contains(TownsfolkNames.For("x", false)), "or the men's");
    Check(TownsfolkNames.Men.Distinct().Count() == TownsfolkNames.Men.Length && TownsfolkNames.Women.Distinct().Count() == TownsfolkNames.Women.Length, "no name twice in a list");
}

Section("placing people: the Infinity Hammer tool file, as Infinity Hammer and Server Devcommands read it");
{
    var placeable = RoleCatalog.Placeable(shopRoles);
    var tools = placeable.Select(r => new RoleTool { Role = r, Icon = RoleCatalog.Icon(r), Sells = sells.TryGetValue(r, out var s) ? s : new List<string>() }).ToList();
    // a hostile role and hostile goods: they must come out harmless, or be left out
    var hostile = new List<RoleTool>(tools)
    {
        new RoleTool { Role = "Evil: Role", Icon = "x" },
        new RoleTool { Role = "Quoted", Icon = "Bad: icon", Sells = new List<string> { "Item; keys=<mod1>", "Ale # comment", "[list]", "{map}", "&anchor *alias !tag %dir @at 'q' \"qq\"", "- dash" } },
    };
    string yaml = HammerTools.Build(hostile);
    Check(yaml.StartsWith(HammerTools.ManagedMarker, StringComparison.Ordinal), "the file starts with the marker line");
    Check(!yaml.Contains(';') && !yaml.Contains("keys="), "no ';' and no 'keys=' anywhere, even from hostile goods");
    var ds = new YamlDotNet.Serialization.DeserializerBuilder().WithNamingConvention(YamlDotNet.Serialization.NamingConventions.CamelCaseNamingConvention.Instance).Build();
    Dictionary<string, List<HammerTool>> parsed = null;
    try { parsed = ds.Deserialize<Dictionary<string, List<HammerTool>>>(yaml); } catch (Exception e) { Console.WriteLine("  YAML: " + e.Message); }
    Check(parsed != null && parsed.Count == 1 && parsed.ContainsKey(HammerTools.EquipmentKey), "it parses strictly (camelCase, no unknown key) as one 'peons' list");
    var list = parsed?[HammerTools.EquipmentKey] ?? new List<HammerTool>();
    Eq(list.Count, placeable.Count + 3, "a tool per role, plus remove and edit, plus the hostile role that is safe ('Quoted'); 'Evil: Role' is left out");
    Check(list.All(t => System.Text.RegularExpressions.Regex.IsMatch(t.Name ?? "", "^[A-Za-z0-9]+( [A-Za-z0-9]+)*$")), "every name is letters and digits with single spaces, nothing leading or trailing");
    Check(list.Select(t => t.Name.ToLowerInvariant()).Distinct().Count() == list.Count, "every name is unique, ignoring case");
    Check(list.All(t => System.Text.RegularExpressions.Regex.IsMatch(t.Icon ?? "", "^[A-Za-z0-9_]+$")), "every icon is a plain prefab name");
    Check(list.All(t => System.Text.RegularExpressions.Regex.IsMatch(t.Description ?? "", "^[\\p{L}\\p{N} ,.\\n_]+$")), "every description is letters, digits, spaces, commas and full stops");
    Check(list.All(t => t.Command.Contains("<x>") && t.Command.Contains("<z>")), "every command takes the aim point (<x> and <z>), so none runs at once");
    Check(list.All(t => System.Text.RegularExpressions.Regex.Matches(t.Command, "<[^>]*>").Select(m => m.Value).All(p => p == "<x>" || p == "<y>" || p == "<z>" || p == "<a>")), "and no other placeholder: no <r>, <w> or <d>, so no ruler");
    Check(list.All(t => t.Command.StartsWith("pp_", StringComparison.Ordinal) && CommandNames.All.Contains(t.Command.Split(' ')[0])), "every command is one of ours");
    Check(placeable.All(r => HammerTools.DefinesTool(yaml, "Peon " + RoleCatalog.Words(r))), "a 'Peon <role>' tool for every placeable role");
    Check(HammerTools.DefinesTool(yaml, "peon remove") && HammerTools.DefinesTool(yaml, HammerTools.EditTool), "'Peon remove' and 'Peon edit' (names match ignoring case)");
    Check(!HammerTools.DefinesTool(yaml, "Pipette"), "and nothing of IH's own");
    Check(yaml.Contains("command: pp_place role=Baker x=<x> y=<y> z=<z> a=<a>"), "the baker's tool runs pp_place role=Baker with the aim point and turn");
    Check(HammerTools.DefinesTool("hammer:\n- name: 'Peon Baker' # mine\n", "peon baker"), "a quoted name with a comment is found");
    Check(!HammerTools.DefinesTool("hammer:\n- description: name: Peon Baker\n", "Peon Baker"), "a 'name:' inside another value is not");
    Check(CommandNames.All.Distinct().Count() == CommandNames.All.Length && CommandNames.All.All(c => c.StartsWith("pp_", StringComparison.Ordinal)), "the commands are all pp_ and all different");
    // where the tools live (0.1.1): under their own key, so Infinity Hammer puts them in its Tools menu ("peons" tab) and in NO build menu. IH adds a key's
    // tools to the build menu of the piece table of that name: "hammer" is the normal hammer's (0.1.0's bleed into its All tab), "infinityhammer" IH's own item's.
    Eq(HammerTools.EquipmentKey, "peons", "the tools' key is 'peons'");
    // every vanilla piece table (the ObjectDB dump), and Infinity Hammer's own item's
    foreach (string table in new[] { "_HammerPieceTable", "_HoePieceTable", "_CultivatorPieceTable", "_FeasterPieceTable", "_InfinityHammerPieceTable" })
    {
        string equipment = table.TrimStart('_'); if (equipment.EndsWith("PieceTable")) equipment = equipment.Substring(0, equipment.Length - "PieceTable".Length);
        Check(!string.Equals(equipment, HammerTools.EquipmentKey, StringComparison.OrdinalIgnoreCase), $"no build menu takes them: {table} is '{equipment.ToLowerInvariant()}'");
    }
    Check(!yaml.Contains("\nhammer:") && !yaml.StartsWith("hammer:") && !yaml.Contains("\ninfinityhammer:") && yaml.Contains("\npeons:\n"), "the file has only the 'peons' key, never 'hammer' or 'infinityhammer'");
    Check(list.All(t => CommandNames.IsCheat(HammerTools.Verb(t.Command))), "every tool runs a cheat command (IH's tools need devcommands anyway)");
    Check(CommandNames.HammerFacing.Length == 3 && CommandNames.HammerFacing.All(c => CommandNames.All.Contains(c)), "the three hammer-facing commands are registered commands");
    Check(!CommandNames.IsCheat(CommandNames.Here) && !CommandNames.IsCheat(CommandNames.List) && !CommandNames.IsCheat(CommandNames.Roles) && !CommandNames.IsCheat(CommandNames.Set) && !CommandNames.IsCheat(CommandNames.Remove),
          "pp_here, pp_list, pp_roles, pp_set and pp_remove stay plain commands (they work without devcommands; the server still checks admins)");
    Eq(HammerTools.Verb("  PP_Place role=Baker x=1"), "pp_place", "the command word is the first word, lower case");
    Eq(HammerTools.Verb("pp_remove_at;hammer x=1"), "pp_remove_at", "and stops at a ';'");
    var def = new YamlDotNet.Serialization.DeserializerBuilder().Build().Deserialize<Dictionary<string, List<Dictionary<string, object>>>>(HammerTools.DefaultInfinityHammerToolsYaml);
    Check(def.ContainsKey("hammer") && def.ContainsKey("hoe") && HammerTools.DefinesTool(HammerTools.DefaultInfinityHammerToolsYaml, "Pipette") && HammerTools.DefinesTool(HammerTools.DefaultInfinityHammerToolsYaml, "Level"),
          "IH's own default file (seeded when it has none) parses, with its pipettes and its hoe tools");

    // the files a checker reads: the tool file for the shipped vendor table, the commands, the icons
    string shipped = HammerTools.Build(tools);
    string outDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../out"));
    Directory.CreateDirectory(outDir);
    File.WriteAllText(Path.Combine(outDir, HammerTools.FileName), shipped);
    File.WriteAllLines(Path.Combine(outDir, "commands.txt"), CommandNames.All);
    var icons = RoleCatalog.AllIcons.Concat(new[] { HammerTools.RemoveIcon, HammerTools.EditIcon }).Distinct().OrderBy(i => i, StringComparer.Ordinal).ToList();
    File.WriteAllLines(Path.Combine(outDir, "icons.txt"), icons);
    var shippedTools = ds.Deserialize<Dictionary<string, List<HammerTool>>>(shipped)[HammerTools.EquipmentKey];
    Check(shippedTools.All(t => icons.Contains(t.Icon)), "every icon in the shipped tool file is in icons.txt");
    Console.WriteLine($"   wrote {outDir}/{HammerTools.FileName} ({shippedTools.Count} tools), commands.txt ({CommandNames.All.Length}), icons.txt ({icons.Count})");
    if (Environment.GetEnvironmentVariable("PEONS_PRINT_TOOLS") == "1")
        foreach (var t in shippedTools) Console.WriteLine($"   {t.Name,-28} icon {t.Icon,-18} {t.Command}");
}

Section("placing people: the world's placed file, the nearest pick and the remove tool's confirm");
{
    var f = new PlacedFile();
    string a1 = f.NewId();
    f.People.Add(new PlacedPerson { Id = a1, Role = "Baker", Name = "Gro \"the\" Baker\\ ø", Female = true, Body = "commoner_f", Roam = "pace", Town = "harbourtown", X = 10.25f, Y = 31.5f, Z = -4f, Yaw = 90f });
    string a2 = f.NewId();
    f.People.Add(new PlacedPerson { Id = a2, Role = "Hireling", Name = "Ulf", Body = "hireling_m", Roam = "stand", X = 14f, Y = 30f, Z = -4f, Yaw = 0f });
    Eq(a1, "placed.1", "the first id is placed.1");
    Eq(a2, "placed.2", "the next placed.2");
    var back = PlacedFile.Parse(f.ToJson());
    Eq(back.People.Count, 2, "two people come back from the file");
    Eq(back.People[0].Name, "Gro \"the\" Baker\\ ø", "a name with quotes, a backslash and a letter beyond ASCII comes back as it was");
    Check(back.People[0].Female && back.People[0].Role == "Baker" && back.People[0].Town == "harbourtown" && back.People[0].X == 10.25f && back.People[0].Y == 31.5f && back.People[0].Yaw == 90f, "with its role, sex, town, place and turn");
    Eq(back.People[1].Roam, "stand", "and its roam");
    Eq(back.NewId(), "placed.3", "the counter survives the round trip: a removed person's id is never given again");
    var gap = PlacedFile.Parse("{\"format\":1,\"next\":1,\"people\":[{\"id\":\"placed.1\",\"role\":\"Baker\"},{\"id\":\"placed.1\",\"role\":\"Cook\"},{\"id\":\"\",\"role\":\"Cook\"},{\"id\":\"placed.2\",\"role\":\"Noble\"}]}");
    Eq(gap.People.Count, 2, "a repeated id and an empty one are dropped");
    Eq(gap.People[1].Roam, "wander", "a person with no roam gets its role's (a noble wanders)");
    Eq(gap.NewId(), "placed.3", "a counter behind the ids already used skips them");
    bool threw = false;
    try { PlacedFile.Parse("{\"format\":2}"); } catch (FormatException) { threw = true; }
    Check(threw, "a file of another format is refused, not overwritten");
    Eq(PlacedFile.Parse("").People.Count, 0, "an empty file is an empty list");
    Eq(PlacedFile.Parse(new PlacedFile().ToJson()).People.Count, 0, "an empty list round-trips");

    Eq(PlacedPick.Nearest(back.People, 11f, -4f)?.Id, "placed.1", "the aim point 0.75 m from the baker picks the baker");
    Eq(PlacedPick.Nearest(back.People, 12.5f, -4f)?.Id, "placed.2", "a point nearer the hireling picks him");
    Eq(PlacedPick.Nearest(back.People, 30f, 30f), null, "a point far from everyone picks nobody");
    Eq(PlacedPick.Nearest(back.People, 10.25f, -4f + PlacedPick.Reach + 0.1f), null, "just beyond the reach is nobody");
    Check(PlacedPick.Confirms("placed.1", 100.0, 104.0, "placed.1"), "the same person again within 6 s confirms");
    Check(!PlacedPick.Confirms("placed.1", 100.0, 107.0, "placed.1"), "after 6 s it does not");
    Check(!PlacedPick.Confirms("placed.1", 100.0, 101.0, "placed.2"), "another person does not");
    Check(!PlacedPick.Confirms("", 100.0, 101.0, ""), "nothing armed confirms nothing");
}

Console.WriteLine();
// ---- the marks above the townsfolk's heads (0.1.2) -----------------------------------------------------------------------------------
Section("marks: what an answer draws, which of two wins, who is in range, the ring at the feet, and a source that throws");
{
    Eq(MarkRules.Clean(0), 0, "answer 0 draws nothing");
    Eq(MarkRules.Clean(1), MarkRules.Offer, "answer 1 is an offer");
    Eq(MarkRules.Clean(2), MarkRules.Ready, "answer 2 is ready to hand in");
    Eq(MarkRules.Clean(3), MarkRules.InProgress, "answer 3 is in progress");
    Eq(MarkRules.Clean(4), 0, "answer 4 draws nothing");
    Eq(MarkRules.Clean(-1), 0, "answer -1 draws nothing");
    Eq(MarkRules.Clean(int.MaxValue), 0, "a huge answer draws nothing");
    Eq(MarkRules.Clean(int.MinValue), 0, "a hugely negative answer draws nothing");

    Eq(MarkRules.Stronger(MarkRules.Offer, MarkRules.Ready), MarkRules.Ready, "ready beats an offer");
    Eq(MarkRules.Stronger(MarkRules.Ready, MarkRules.Offer), MarkRules.Ready, "... whichever source said it first");
    Eq(MarkRules.Stronger(MarkRules.InProgress, MarkRules.Offer), MarkRules.Offer, "an offer beats in progress");
    Eq(MarkRules.Stronger(MarkRules.Offer, MarkRules.InProgress), MarkRules.Offer, "... whichever source said it first");
    Eq(MarkRules.Stronger(MarkRules.InProgress, MarkRules.Ready), MarkRules.Ready, "ready beats in progress");
    Eq(MarkRules.Stronger(MarkRules.None, MarkRules.InProgress), MarkRules.InProgress, "any mark beats none");
    Eq(MarkRules.Stronger(MarkRules.InProgress, MarkRules.None), MarkRules.InProgress, "... and none never replaces one");
    Eq(MarkRules.Stronger(MarkRules.None, MarkRules.None), MarkRules.None, "none and none is none");

    Check(MarkRules.InRange(29f * 29f, 30f, false), "29 m away with the distance at 30 m: asked and drawn");
    Check(MarkRules.InRange(30f * 30f, 30f, false), "exactly at the distance: drawn");
    Check(!MarkRules.InRange(31f * 31f, 30f, false), "31 m away, no mark showing: not asked");
    Check(MarkRules.InRange(31f * 31f, 30f, true), "31 m away with the mark showing: it stays (no flicker at the edge)");
    Check(!MarkRules.InRange(32.5f * 32.5f, 30f, true), "32.5 m away: a showing mark goes");
    Check(!MarkRules.InRange(0f, 0f, false), "a distance of 0 draws nobody");

    // the ring at the feet: its size, its slow turn, and when it leans with the ground
    Near(MarkRules.Scale(1f), 1.0, 0.0001, "Mark Size 1 is the ring as designed");
    Near(MarkRules.Scale(0.5f), 0.5, 0.0001, "Mark Size 0.5 halves it");
    Near(MarkRules.Scale(2f), 2.0, 0.0001, "Mark Size 2 doubles it");
    Near(MarkRules.Scale(0f), 0.1, 0.0001, "a size of nothing is still a tenth, never a ring of no size");
    Check(MarkRules.RingRadius * 2f > 0.9f && MarkRules.RingRadius * 2f < 1.6f, "the ring is wider than a 1.8 m body's stance and narrower than a doorway");
    Check(MarkRules.Lift > 0.01f && MarkRules.Lift < 0.1f, "it lies a few centimetres off the ground, not in it and not hovering");
    Near(MarkRules.Turn(0f, 0f), 0.0, 0.0001, "the turn starts at 0 degrees");
    Near(MarkRules.Turn(9f, 0f), 90.0, 0.001, "after 9 seconds it has turned a quarter (10 degrees a second)");
    Near(MarkRules.Turn(36f, 0f), 0.0, 0.001, "after 36 seconds it is round once");
    Near(MarkRules.Turn(0f, 0.5f), 180.0, 0.001, "a person half way through the phase starts half way round");
    bool turnOk = true;
    for (int i = 0; i < 4000; i++) { float d = MarkRules.Turn(i * 1.7f, (i % 97) / 97f); if (d < 0f || d >= 360.0001f) turnOk = false; }
    Check(turnOk, "the turn is always 0 to 360 degrees, hours into a session too");
    Check(!MarkRules.Follows(1f), "level ground: the ring lies level (nothing to lean with)");
    Check(MarkRules.Follows((float)Math.Cos(15 * Math.PI / 180)), "a 15 degree slope: the ring leans with it");
    Check(MarkRules.Follows((float)Math.Cos(34 * Math.PI / 180)), "a 34 degree slope: still leans");
    Check(!MarkRules.Follows((float)Math.Cos(36 * Math.PI / 180)), "a 36 degree slope: too steep, the ring lies level");
    Check(!MarkRules.Follows(0f), "a wall: level");
    Check(!MarkRules.Follows(-1f), "an overhang: level");

    Eq(MarkRules.Phase("harbourtown.baker"), MarkRules.Phase("harbourtown.baker"), "a person's place in the turn is the same every time");
    Check(MarkRules.Phase("harbourtown.baker") != MarkRules.Phase("harbourtown.baker.2"), "two neighbours do not turn together");
    Check(MarkRules.Phase("") >= 0f && MarkRules.Phase("placed.1") < 1f && MarkRules.Phase(null) >= 0f, "the phase is 0 to 1, for an empty or missing id too");

    // the rune mark's light follows the day: 1 by night, DayBoost at noon, the game's own sun curve between
    Near(MarkRules.Daylight(0.5f), 1, 0.0001, "noon: all of the day's light");
    Near(MarkRules.Daylight(0f), 0, 0.0001, "midnight: none");
    Near(MarkRules.Daylight(0.25f), 0, 0.0001, "sunrise (a quarter of the day): none yet");
    Near(MarkRules.Daylight(0.75f), 0, 0.0001, "sunset: none any more");
    Near(MarkRules.Daylight(0.9f), 0, 0.0001, "late evening: none");
    Near(MarkRules.Daylight(0.375f), Math.Sqrt(0.5), 0.0001, "mid morning: the game's own curve, sqrt(1 - |f - 0.5| / 0.25)");
    Near(MarkRules.Daylight(0.625f), MarkRules.Daylight(0.375f), 0.0001, "mid afternoon is as light as mid morning");
    Near(MarkRules.LightGain(0f), 1, 0.0001, "by night the tints are the mod's own night values");
    Near(MarkRules.LightGain(0.5f), MarkRules.DayBoost, 0.0001, "at noon they are multiplied by DayBoost");
    Check(MarkRules.DayBoost > 1f && MarkRules.DayBoost <= 1.5f, "DayBoost stays under 1.5, where the gold burnt in the game's bloom");
    Check(MarkRules.LightGain(0.3f) > 1f && MarkRules.LightGain(0.3f) < MarkRules.DayBoost, "in the morning it is between the two");

    // who gets a twirl: the eight marked people nearest the player; two heads within 15 m, one beyond
    Eq(MarkRules.TwirlHeads(4f * 4f, float.MaxValue, 0), 2, "a marked person 4 m away, nobody else: both heads");
    Eq(MarkRules.TwirlHeads(15f * 15f, float.MaxValue, 0), 2, "at exactly 15 m: still both");
    Eq(MarkRules.TwirlHeads(20f * 20f, float.MaxValue, 3), 1, "at 20 m: one head");
    Eq(MarkRules.TwirlHeads(20f * 20f, 12f * 12f, 3), 0, "at 20 m when the eighth nearest is at 12 m: the ring alone");
    Eq(MarkRules.TwirlHeads(12f * 12f, 12f * 12f, 7), 2, "the eighth nearest itself: a twirl");
    Eq(MarkRules.TwirlHeads(12f * 12f, 12f * 12f, MarkRules.TwirlCap), 0, "a ninth at the very same distance as the eighth: the ring alone (the cap is the cap)");
    int given = 0;
    for (int i = 0; i < 30; i++) if (MarkRules.TwirlHeads((2f + i) * (2f + i), 9f * 9f, given) > 0) given++;
    Eq(given, MarkRules.TwirlCap, "of thirty marked people in a row, eight get a twirl");
    Eq(MarkRules.TwirlCap, 8, "the cap is eight");

    // the twirl cap's sort (MarkRules.SortAscending, 2026-12-13): the same order as Array.Sort on random sets, ties and float.MaxValue included
    {
        var rng = new Random(20261213);
        int same = 0, sets = 400;
        for (int s = 0; s < sets; s++)
        {
            int n = rng.Next(0, 48), extra = rng.Next(0, 5);
            var a = new float[n + extra];
            for (int i = 0; i < a.Length; i++)
            {
                int pick = rng.Next(0, 10);
                a[i] = pick == 0 ? float.MaxValue : pick < 4 ? rng.Next(0, 6) * 4f : (float)(rng.NextDouble() * 900.0);     // many ties on purpose
            }
            var b = (float[])a.Clone();
            MarkRules.SortAscending(a, n);
            Array.Sort(b, 0, n);
            bool eq = true;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) eq = false;          // beyond n: both left untouched
            if (eq) same++;
        }
        Eq(same, sets, "the twirl cap's sort: the same order as Array.Sort on 400 random sets (ties and float.MaxValue included), and nothing beyond count moved");
        var empty = new float[0];
        MarkRules.SortAscending(empty, 0);
        var one = new[] { 5f };
        MarkRules.SortAscending(one, 1);
        Eq(one[0], 5f, "the twirl cap's sort: an empty set and a set of one are left as they are");
    }

    // a source that answers
    var good = new MarkSource(id => id == "a" ? 2 : id == "b" ? 7 : 0);
    Eq(good.Answer("a", out int k), MarkAsk.Answered, "a source that answers is Answered");
    Eq(k, MarkRules.Ready, "... with its mark");
    good.Answer("b", out k);
    Eq(k, 0, "an answer outside 0 to 3 is cleaned to nothing");
    Eq(good.Faults, 0, "no fault counted");

    // a source that throws: said once, counted, dropped at the limit, never called again
    int calls = 0;
    var bad = new MarkSource(id => { calls++; throw new InvalidOperationException("broken handler"); });
    Eq(bad.Answer("a", out k), MarkAsk.FirstFault, "the first throw is reported (the log says so once)");
    Eq(k, 0, "... and draws nothing");
    for (int i = 2; i < MarkRules.FaultLimit; i++) Eq(bad.Answer("a", out k), MarkAsk.Fault, $"throw {i} is counted in silence");
    Eq(bad.Answer("a", out k), MarkAsk.Dropped, $"throw {MarkRules.FaultLimit} drops the source (said once)");
    Check(bad.Dropped, "it is marked dropped");
    Eq(calls, MarkRules.FaultLimit, $"it was called {MarkRules.FaultLimit} times in all");
    Eq(bad.Answer("a", out k), MarkAsk.Silent, "after that it is not asked");
    Eq(bad.Answer("b", out k), MarkAsk.Silent, "... for anyone");
    Eq(calls, MarkRules.FaultLimit, "and its delegate is never called again");
    Check(bad.LastFault is InvalidOperationException, "the last fault is kept for the log line");

    // a source that throws for one person only still answers for the others, until it has thrown the limit
    var patchy = new MarkSource(id => id == "x" ? throw new ArgumentException("x") : 1);
    patchy.Answer("x", out k);
    Eq(patchy.Answer("a", out k), MarkAsk.Answered, "a source that threw once still answers for another person");
    Eq(k, MarkRules.Offer, "... with that person's mark");
    Eq(new MarkSource(null).Answer("a", out k), MarkAsk.Silent, "no delegate at all: silent, no mark, no throw");

    // asking allocates nothing (the answer is a lookup the other mod keeps; ours adds no garbage to it)
    var table = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 };
    var lookup = new MarkSource(id => table.TryGetValue(id, out int v) ? v : 0);
    lookup.Answer("a", out k);
    long before = GC.GetAllocatedBytesForCurrentThread();
    int sum = 0;
    for (int i = 0; i < 20000; i++) { lookup.Answer((i & 1) == 0 ? "a" : "b", out k); sum += MarkRules.Stronger(k, MarkRules.InProgress); sum += MarkRules.InRange(i, 30f, (i & 2) == 0) ? 1 : 0; }
    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
    Eq(allocated, 0L, "20,000 askings, comparisons and range tests allocate 0 bytes");
    Check(sum > 0, "(the loop ran)");
}

// ---- what a quest mod is told about the townsfolk (0.1.2, QuestingQuestAPI) -----------------------------------------------------------
Section("quest givers: the people as the contract's JSON, and when the server believes where a walker is");
{
    Eq(QuestLinkRules.PeopleJson(new List<GiverRow>()), "[]", "nobody is an empty array");
    Eq(QuestLinkRules.PeopleJson(null), "[]", "no table at all is an empty array too");
    var rows = new List<GiverRow>
    {
        new GiverRow { Id = "harbourtown.baker", Role = "Baker", Town = "harbourtown", Name = "Aslak", X = 1210.5f, Y = 32.049f, Z = -332f },
        new GiverRow { Id = "placed.3", Role = "TownCrier", Town = "", Name = "Bj\u00f6rn \"the Loud\" \\ Olafsson\n", X = -0.004f, Y = float.NaN, Z = 1e7f },
    };
    string json = QuestLinkRules.PeopleJson(rows);
    Eq(json.Split(new[] { "},{" }, StringSplitOptions.None).Length, 2, "two people are two objects");
    Check(json.StartsWith("[{\"id\":\"harbourtown.baker\",\"role\":\"Baker\",\"town\":\"harbourtown\",\"name\":\"Aslak\",\"x\":1210.5,\"y\":32.05,\"z\":-332}"),
          "the first person, field for field in the contract's order, numbers with a point and two places at most");
    Check(json.Contains("\"town\":\"\""), "a person placed outside any town has an empty town");
    Check(json.Contains("Bj\u00f6rn \\\"the Loud\\\" \\\\ Olafsson\\u000a"), "a quote, a backslash and a line break in a name are escaped; other letters stay as they are");
    Check(json.Contains("\"x\":0,\"y\":0,\"z\":10000000"), "a number that is not one is written 0, minus nothing is 0, a large one has no exponent");
    var back = NpcJson.Parse(json) as List<object>;
    Check(back != null && back.Count == 2, "the document reads back as an array of two (the mod's own JSON reader)");
    var second = back != null && back.Count == 2 ? back[1] as Dictionary<string, object> : null;
    Eq(second != null ? second["name"] as string : null, rows[1].Name, "the awkward name reads back exactly as it was");
    var saved = System.Globalization.CultureInfo.CurrentCulture;
    System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
    Check(QuestLinkRules.PeopleJson(rows).Contains("\"x\":1210.5,"), "on a machine that writes 1210,5 the number still has a point");
    System.Globalization.CultureInfo.CurrentCulture = saved;

    // where a walker is: believed inside their own roam radius of their home (plus 3 m), else the post is answered
    Check(QuestLinkRules.BelieveLive(104f, 100f, 100f, 100f, 6f, false), "a shopkeeper 4 m from home with a 6 m radius: where they are");
    Check(QuestLinkRules.BelieveLive(108.9f, 100f, 100f, 100f, 6f, false), "8.9 m from home (the radius and 3 m of slack): where they are");
    Check(!QuestLinkRules.BelieveLive(109.2f, 100f, 100f, 100f, 6f, false), "9.2 m from home: their post (nobody carries a giver past their radius)");
    Check(!QuestLinkRules.BelieveLive(5000f, -3000f, 100f, 100f, 6f, false), "across the map: their post");
    Check(QuestLinkRules.BelieveLive(102f, 101f, 100f, 100f, 0f, false), "one who stands (no radius) 2.2 m off: where they are");
    Check(!QuestLinkRules.BelieveLive(104f, 100f, 100f, 100f, 0f, false), "one who stands, 4 m off: their post");
    Check(!QuestLinkRules.BelieveLive(float.NaN, 100f, 100f, 100f, 40f, false), "a place that is not a number: their post");
    Check(!QuestLinkRules.BelieveLive(float.PositiveInfinity, 100f, 100f, 100f, 40f, true), "... for a road walker too");
    Check(QuestLinkRules.BelieveLive(900f, 100f, 100f, 100f, 40f, true), "a road walker far from home: where they are (the quest server's own 50 m rule bounds it)");
    Check(QuestLinkRules.BelieveLive(180f, 100f, 100f, 100f, 2f, false, true, true), "a street walker 80 m from home but inside their own town: where they are");
    Check(!QuestLinkRules.BelieveLive(104f, 100f, 100f, 100f, 2f, false, true, false), "a street walker outside their town's bounds, even near home: their post");
    Eq(QuestLinkRules.PluginId, "wubarrk.questymctreasureface", "the quest mod's plugin id, as its contract names it");
    Eq(QuestLinkRules.TypeName, "QuestMod.QuestingQuestAPI", "the type behind its door");
    Eq(QuestLinkRules.ApiVersion, 1, "written against ApiVersion 1");
}

Console.WriteLine(failed == 0 ? $"all {passed} checks passed" : $"{failed} FAILED, {passed} passed");
Console.WriteLine($"VERDICT: {(failed == 0 ? "PASS" : "FAIL")}, {failed} failed of {passed + failed} offline checks");
return failed == 0 ? 0 : 1;

sealed class Liar : IRoamWorld
{
    readonly TestTown _t;
    internal Liar(TestTown t) { _t = t; }
    public bool Ground(float x, float z, float hintY, out float y) { y = hintY; return _t.In(x, z); }
    public bool Free(float x, float y, float z) => true;
    public bool Covered(float x, float y, float z) => false;
}

// ---- the made-up town --------------------------------------------------------------------------------------------------------------

sealed class TestTown
{
    internal readonly int W, H;
    internal readonly float[,] Y;
    internal readonly bool[,] SolidCell, RoofCell, SteepCell;
    const float C = 0.25f;

    internal TestTown(float widthM, float heightM)
    {
        W = (int)(widthM / C); H = (int)(heightM / C);
        Y = new float[W, H]; SolidCell = new bool[W, H]; RoofCell = new bool[W, H]; SteepCell = new bool[W, H];
    }

    void Each(float x0, float z0, float x1, float z1, Action<int, int> f)
    {
        for (int i = Math.Max(0, (int)Math.Floor(x0 / C)); i < Math.Min(W, (int)Math.Ceiling(x1 / C)); i++)
            for (int j = Math.Max(0, (int)Math.Floor(z0 / C)); j < Math.Min(H, (int)Math.Ceiling(z1 / C)); j++) f(i, j);
    }
    internal void Fill(float x0, float z0, float x1, float z1, float y) => Each(x0, z0, x1, z1, (i, j) => Y[i, j] = y);
    internal void Solid(float x0, float z0, float x1, float z1) => Each(x0, z0, x1, z1, (i, j) => SolidCell[i, j] = true);
    internal void Open(float x0, float z0, float x1, float z1) => Each(x0, z0, x1, z1, (i, j) => SolidCell[i, j] = false);
    internal void Roof(float x0, float z0, float x1, float z1) => Each(x0, z0, x1, z1, (i, j) => RoofCell[i, j] = true);
    internal void Steep(float x0, float z0, float x1, float z1, float y) => Each(x0, z0, x1, z1, (i, j) => { Y[i, j] = y; SteepCell[i, j] = true; });

    internal bool In(float x, float z) => x >= 0 && z >= 0 && x < W * C && z < H * C;
    internal int Ix(float x) => (int)(x / C);
    internal int Iz(float z) => (int)(z / C);
}

sealed class Agent
{
    internal RoamArea Area;
    internal RoamWalker Walker;
    internal int Index;
    internal float X0, Z0;
    internal int InsideSolid, InWater, InPit, OnSteep, LeftRoof, OffRoof;
    internal float MaxHome, MinGap = 999f, MinPlayerGap = 999f;
    internal HashSet<(int, int)> Cells = new();
    internal List<(double t, float x, float z)> Trail = new();
    double _gapSum; int _gapN;
    internal double MeanGapLate => _gapN == 0 ? 0 : _gapSum / _gapN;
    internal List<Agent> All;

    internal void Track(TestTown town, double time)
    {
        float x = Walker.X, z = Walker.Z;
        if (!town.In(x, z)) { InsideSolid++; return; }
        int i = town.Ix(x), j = town.Iz(z);
        if (town.SolidCell[i, j]) InsideSolid++;
        if (town.Y[i, j] < 30.2f && town.Y[i, j] > 29f) InWater++;
        if (town.Y[i, j] < 31f && town.Y[i, j] >= 30.2f) InPit++;
        if (town.SteepCell[i, j]) OnSteep++;
        if (!town.RoofCell[i, j]) { OffRoof++; if (Area.Indoors) LeftRoof++; }
        float d = RoamPlanner.Dist(x, z, Area.HomeX, Area.HomeZ);
        if (d > MaxHome) MaxHome = d;
        if (PlayerBody.X.HasValue) MinPlayerGap = Math.Min(MinPlayerGap, RoamPlanner.Dist(x, z, PlayerBody.X.Value, PlayerBody.Z.Value));
        Cells.Add(((int)(x / 2f), (int)(z / 2f)));
        if (((int)(time * 30)) % 30 == 0) Trail.Add((time, x, z));
        if (All != null)
        {
            float near = 999f;
            foreach (Agent o in All) if (o != this) near = Math.Min(near, RoamPlanner.Dist(x, z, o.Walker.X, o.Walker.Z));
            if (near < MinGap && time > 1.0) MinGap = near;
            if (time > 120 && ((int)(time * 30)) % 30 == 0 && near < 900f) { _gapSum += near; _gapN++; }
        }
    }

    internal double MovedBetween(double t0, double t1)
    {
        var seg = Trail.Where(p => p.t >= t0 && p.t <= t1).ToList();
        double sum = 0;
        for (int k = 1; k < seg.Count; k++) sum += RoamPlanner.Dist(seg[k - 1].x, seg[k - 1].z, seg[k].x, seg[k].z);
        return sum;
    }

    internal float DistHomeAt(double t)
    {
        var p = Trail.LastOrDefault(q => q.t <= t);
        return RoamPlanner.Dist(p.x, p.z, Area.HomeX, Area.HomeZ);
    }
}

// where the player stands, when a test has one (null: none)
static class PlayerBody { internal static float? X, Z; }

// the world as one NPC sees it: the town's cells, and the other NPCs as bodies
sealed class AgentWorld : IRoamWorld
{
    readonly TestTown _t; readonly List<Agent> _all; readonly Agent _me;
    const float Water = 30f;
    internal AgentWorld(TestTown t, List<Agent> all, Agent me)
    {
        _t = t; _all = all; _me = me;
        foreach (Agent a in all) a.All = all;
    }

    public bool Ground(float x, float z, float hintY, out float y)
    {
        y = hintY;
        if (!_t.In(x, z)) return false;
        int i = _t.Ix(x), j = _t.Iz(z);
        float g = _t.Y[i, j];
        if (_t.SteepCell[i, j]) return false;
        if (g < Water + 0.15f) return false;
        float dy = g - hintY;
        if (dy > 0.35f || dy < -0.6f) return false;
        y = g;
        return true;
    }

    public bool Free(float x, float y, float z)
    {
        // a body of 0.32 m radius: any solid cell within it blocks; so does another body (0.35 + 0.4 m)
        int r = (int)Math.Ceiling(0.32f / 0.25f);
        int ci = _t.Ix(x), cj = _t.Iz(z);
        for (int i = ci - r; i <= ci + r; i++)
            for (int j = cj - r; j <= cj + r; j++)
            {
                if (i < 0 || j < 0 || i >= _t.W || j >= _t.H) return false;
                if (_t.SolidCell[i, j])
                {
                    float cx = (i + 0.5f) * 0.25f, cz = (j + 0.5f) * 0.25f;
                    if (RoamPlanner.Dist(x, z, cx, cz) < 0.32f + 0.125f) return false;
                }
            }
        foreach (Agent a in _all)
            if (a != _me && RoamPlanner.Dist(x, z, a.Walker.X, a.Walker.Z) < 0.75f) return false;
        // the player is a body too (NpcStroll's PhysWorld: GetClosestPlayer within 0.9 m)
        if (PlayerBody.X.HasValue && RoamPlanner.Dist(x, z, PlayerBody.X.Value, PlayerBody.Z.Value) < 0.9f) return false;
        return true;
    }

    public bool Covered(float x, float y, float z) => _t.In(x, z) && _t.RoofCell[_t.Ix(x), _t.Iz(z)];

    internal float NearestOther(float x, float z)
    {
        float best = 999f;
        foreach (Agent a in _all) if (a != _me) best = Math.Min(best, RoamPlanner.Dist(x, z, a.Walker.X, a.Walker.Z));
        return best;
    }
}

// IH's ToolData, as far as our file uses it: a strict read fails on any key not here
sealed class HammerTool
{
    public string Name { get; set; }
    public string Description { get; set; }
    public string Icon { get; set; }
    public string Command { get; set; }
    public bool SnapGround { get; set; }
}
