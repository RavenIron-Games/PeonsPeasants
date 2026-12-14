using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // ADMIN COMMANDS FOR TESTING THE NPCS. A console command runs on the machine it is typed on, never on the server, and a dedicated server has no
    // player to stand anywhere. So the command an admin types reads what only the client knows (its own position) and hands the work to a server-side
    // command through ZNet.RemoteCommand, which the server accepts only from a name on its adminlist.txt. On a single-player world or a listen host the
    // same server-side command just runs here.
    //
    //   pp_npc spawn [stander|female] [name]   a test NPC three metres in front of you (persistent: clear them when done)
    //   pp_npc list [metres]                   the town NPCs this client has near it (default 40 m), nearest first
    //   pp_npc roam [metres]                   how each stander near you moves about (kind, radius, who owns it, walking or resting)
    //   pp_npc clear                           removes every test NPC
    //   pp_npc status                          the NPC table and the NPC objects in the world
    //   pp_npc marks                           the marks the townsfolk carry on this screen: sources, how many show, the settings
    //   pp_npc_motion <bundle|valheim> [metres|all]   where the bundle bodies near you take their idle, walk and run (this screen only)
    internal static class NpcCommands
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static void Register()
        {
            new Terminal.ConsoleCommand(CommandNames.Npc, "pp_npc spawn [stander|female] [name] | list [metres] | roam [metres] | clear | status | marks (Peons & Peasants' town NPCs, for testing; admins)", Run, isCheat: false);
            new Terminal.ConsoleCommand(CommandNames.NpcAt, "pp_npc_at <kind> <x> <y> <z> <yaw> [name]: the server's half of pp_npc spawn", RunAt, isCheat: false, onlyServer: true);
            new Terminal.ConsoleCommand(CommandNames.NpcServer, "pp_npc_server <clear|status>: the server's half of pp_npc clear and status", RunServer, isCheat: false, onlyServer: true);
            new Terminal.ConsoleCommand(CommandNames.NpcMotion, "pp_npc_motion <bundle|valheim> [metres|all]: where the bundle bodies near you take their idle, walk and run (this screen only)", RunMotion, isCheat: false);
        }

        // Switches the bundle bodies within the radius (default 30 m), or every body and the default for bodies made later ("all"), between the bundle's
        // clips and Valheim's own (MeshyBodies.MotionSource). It only changes what this client draws, so it needs no server and no admin.
        private static void RunMotion(Terminal.ConsoleEventArgs args)
        {
            try
            {
                string word = args.Length >= 2 ? args[1] : "";
                if (word.Equals("bundle", StringComparison.OrdinalIgnoreCase)) word = nameof(MeshyBodies.MotionSource.Meshy);
                if (word.Length == 0 || !Enum.TryParse(word, true, out MeshyBodies.MotionSource source))
                {
                    Say(args, "pp_npc_motion <bundle|valheim> [metres|all]");
                    return;
                }
                bool all = args.Length >= 3 && args[2].Equals("all", StringComparison.OrdinalIgnoreCase);
                float metres = !all && args.Length >= 3 && float.TryParse(args[2], NumberStyles.Float, Inv, out float m) ? m : 30f;
                Vector3 at = Player.m_localPlayer != null ? Player.m_localPlayer.transform.position : Vector3.zero;
                if (all) MeshyBodies.DefaultMotion = source;
                int switched = 0, refused = 0;
                foreach (MeshyBody body in UnityEngine.Object.FindObjectsByType<MeshyBody>(FindObjectsSortMode.None))
                {
                    if (!all && Vector3.Distance(body.transform.position, at) > metres) continue;
                    if (body.SetMotion(source)) switched++; else refused++;
                }
                string name = source == MeshyBodies.MotionSource.Meshy ? "the bundle" : "Valheim";
                Say(args, $"pp_npc_motion: {switched} body(ies) now play {name}'s motions" + (refused > 0 ? $", {refused} could not (not a Humanoid rig)" : "") +
                          (all ? $"; bodies made from now on play {name}'s" : $" (within {metres:0} m)"));
            }
            catch (Exception e)
            {
                Say(args, "pp_npc_motion: " + e.Message);
            }
        }

        private static void Say(Terminal.ConsoleEventArgs args, string text) => args.Context.AddString(text);

        private static bool IsServer => ZNet.instance != null && ZNet.instance.IsServer();

        // runs the line here when this machine is the server, else sends it to the server (which checks adminlist.txt)
        private static void ToServer(Terminal.ConsoleEventArgs args, string line)
        {
            if (ZNet.instance == null) { Say(args, "not in a world"); return; }
            if (IsServer) { Console.instance.TryRunCommand(line); return; }
            ZNet.instance.RemoteCommand(line);
            Say(args, "sent to the server; its answer prints in the server's console: " + line);
        }

        private static void Run(Terminal.ConsoleEventArgs args)
        {
            string sub = args.Length > 1 ? args[1].ToLowerInvariant() : "help";
            switch (sub)
            {
                case "spawn": Spawn(args); break;
                case "list": List(args); break;
                case "roam": Roam(args); break;
                case "clear": ToServer(args, "pp_npc_server clear"); break;
                case "status": ToServer(args, "pp_npc_server status"); break;
                case "marks": Say(args, NpcMarks.Describe()); Say(args, QuestLink.Describe()); break;       // this screen only: marks are each player's own
                default:
                    Say(args, "pp_npc spawn [stander|female] [name] | list [metres] | roam [metres] | clear | status | marks");
                    break;
            }
        }

        private static void Spawn(Terminal.ConsoleEventArgs args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) { Say(args, "no local player: stand in the world first"); return; }
            string kind = args.Length > 2 ? args[2].ToLowerInvariant() : "stander";
            if (kind != "stander" && kind != "female" && kind != "f") { Say(args, "kind is stander or female"); return; }
            string name = args.Length > 3 ? string.Join(" ", args.Args.Skip(3)) : "Test";
            Vector3 at = p.transform.position + p.transform.forward * 3f;
            float yaw = p.transform.eulerAngles.y + 180f;
            ToServer(args, string.Format(Inv, "pp_npc_at {0} {1} {2} {3} {4} {5}", kind, at.x, at.y, at.z, yaw, name));
        }

        private static void RunAt(Terminal.ConsoleEventArgs args)
        {
            try
            {
                if (args.Length < 6) { Say(args, "pp_npc_at <kind> <x> <y> <z> <yaw> [name]"); return; }
                if (ZDOMan.instance == null || ZNetScene.instance == null) { Say(args, "no world"); return; }
                var pos = new Vector3(float.Parse(args[2], Inv), float.Parse(args[3], Inv), float.Parse(args[4], Inv));
                float yaw = float.Parse(args[5], Inv);
                string name = args.Length > 6 ? string.Join(" ", args.Args.Skip(6)) : "Test";
                ZDO z = NpcSeeder.CreateTest(args[1].ToLowerInvariant(), pos, yaw, name);
                Say(args, z != null ? $"made {z.GetString(NpcKeys.Id, "?")} ({z.GetString(NpcKeys.Role, "?")}) at {pos}; ZDO {z.m_uid}" : "no NPC made: the prefab is not registered (see the log)");
            }
            catch (Exception e)
            {
                Say(args, "pp_npc_at: " + e.Message);
            }
        }

        private static void List(Terminal.ConsoleEventArgs args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) { Say(args, "no local player"); return; }
            float range = 40f;
            if (args.Length > 2) float.TryParse(args[2], NumberStyles.Float, Inv, out range);
            List<NpcRef> near = PeonsNpcs.Near(p.transform.position, range);
            Say(args, $"{near.Count} town NPC(s) within {range:0} m ({PeonsNpc.Live.Count} loaded on this client):");
            foreach (NpcRef n in near.Take(60))
                Say(args, $"  {n.Id,-30} {n.DisplayName,-34} {n.Role,-20} {n.Town,-12} {Vector3.Distance(n.Position, p.transform.position),6:0.0} m");
            if (near.Count > 60) Say(args, $"  ... and {near.Count - 60} more");
        }

        private static void Roam(Terminal.ConsoleEventArgs args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) { Say(args, "no local player"); return; }
            float range = 30f;
            if (args.Length > 2) float.TryParse(args[2], NumberStyles.Float, Inv, out range);
            var near = PeonsNpc.Live.Where(n => n != null && Vector3.Distance(n.transform.position, p.transform.position) <= range)
                                      .OrderBy(n => Vector3.Distance(n.transform.position, p.transform.position)).ToList();
            Say(args, $"{near.Count} stander(s) within {range:0} m; moving about is {(NpcMoveConfig.Enabled.Value ? "on" : "OFF (" + NpcMoveConfig.Section + ", Move About)")}:");
            foreach (PeonsNpc n in near.Take(40))
                Say(args, $"  {n.Id,-28} {Vector3.Distance(n.transform.position, p.transform.position),5:0.0} m  {n.RoamInfo}");
            if (near.Count > 40) Say(args, $"  ... and {near.Count - 40} more");
        }

        private static void RunServer(Terminal.ConsoleEventArgs args)
        {
            string sub = args.Length > 1 ? args[1].ToLowerInvariant() : "status";
            if (ZDOMan.instance == null) { Say(args, "no world"); return; }
            if (sub == "clear")
            {
                Say(args, $"removed {NpcSeeder.ClearTests()} test NPC(s)");
                return;
            }
            NpcTable t = NpcTable.Current;
            Say(args, t == null ? "no NPC table in this world (made before the NPC file, or none given)" : $"table: {t.Npcs.Count} NPCs in {t.Towns.Count} towns (revision {t.Revision}, landmass {t.Landmass}, era {t.Era})");
            var counts = new SortedDictionary<string, int>();
            foreach (ZDO z in NpcSeeder.AllZdos())
            {
                string n = z.GetPrefab() == NpcPrefabHash.Stander ? NpcKeys.Stander : NpcKeys.StanderFemale;
                if (z.GetBool(NpcKeys.Test, false)) n += " (test)";
                counts[n] = counts.TryGetValue(n, out int c) ? c + 1 : 1;
            }
            Say(args, "NPC objects in the world: " + (counts.Count == 0 ? "none" : string.Join(", ", counts.Select(kv => $"{kv.Value} {kv.Key}"))));
            // the walkers the routes file names, and where the server has the world walkers now
            foreach (string line in RouteNet.Report()) Say(args, line);
            if (t != null)
                foreach (TownDef town in t.Towns)
                    Say(args, $"  {town.Name,-18} {town.Npcs,4} NPCs");
        }
    }
}
