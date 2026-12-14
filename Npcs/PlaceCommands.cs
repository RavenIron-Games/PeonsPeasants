using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // PLACING PEOPLE: the console commands and the wire. None is a cheat command: a client on a dedicated server can never pass vanilla's cheat gate, and none
    // needs to. Each command only carries a request to the server (PlaceAsk), and the SERVER decides: it answers an admin (its adminlist.txt, or the host of
    // the game) and refuses anyone else (PlaceAnswer). Infinity Hammer's tools (HammerBridge) run these same commands with the aim point filled in.
    //
    //   pp_place role=<role> x= y= z= [a=] [name=] [female=0/1] [roam=]   what a "Peon <role>" hammer tool runs
    //   pp_remove_at x= z=     what "Peon remove" runs: the first use names the placed person nearest the aim point, the same person again within 6 s removes them
    //   pp_edit_at x= z=       what "Peon edit" runs: shows the placed person nearest the aim point, and how to change them
    //   pp_set <id> name= role= female=0/1 body= roam=stand|pace|wander
    //   pp_here <role> [name=] [female=0/1] [roam=]   places a person where you stand, facing your way (no hammer needed)
    //   pp_list [radius|all]   the people placed by hand near you (default 50 m), or all of them
    //   pp_remove <id>         removes a placed person at once
    //   pp_roles               the roles that can be placed, and what each sells
    internal static class PlaceCommands
    {
        internal const string AskRpc = "PeonsPeasants_PlaceAsk", AnswerRpc = "PeonsPeasants_PlaceAnswer";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static ZRoutedRpc _registeredOn;

        // the remove tool's first use: the person it named, and when
        private static string _armedId = "";
        private static double _armedAt = -1000.0;

        internal static void Register()
        {
            new Terminal.ConsoleCommand(CommandNames.Place, "role=<role> x=<x> z=<z> [y=] [a=] [name=] [female=0/1] [roam=stand|pace|wander] - places a townsperson (what the Peon hammer tools run). A cheat command: devcommands on. Admins.", Place, isCheat: true);
            new Terminal.ConsoleCommand(CommandNames.RemoveAt, "x=<x> z=<z> - what the 'Peon remove' hammer tool runs: names the placed person nearest that spot, and removes them on a second use within 6 s. A cheat command: devcommands on. Admins.", RemoveAt, isCheat: true);
            new Terminal.ConsoleCommand(CommandNames.EditAt, "x=<x> z=<z> - what the 'Peon edit' hammer tool runs: shows the placed person nearest that spot and how to change them. A cheat command: devcommands on. Admins.", args => Send("edit_at", Kv(args)), isCheat: true);
            new Terminal.ConsoleCommand(CommandNames.Set, "<id> [name=] [role=] [female=0/1] [body=] [roam=stand|pace|wander] - changes a person placed by hand. Admins.", Set, isCheat: false);
            new Terminal.ConsoleCommand(CommandNames.Here, "<role> [name=] [female=0/1] [roam=stand|pace|wander] - places a townsperson where you stand, facing your way. Admins.", Here, isCheat: false);
            new Terminal.ConsoleCommand(CommandNames.List, "[radius | all] - the people placed by hand near you (50 m), or all of them. Admins.", List, isCheat: false);
            new Terminal.ConsoleCommand(CommandNames.Remove, "<id> - removes a person placed by hand (pp_list shows the ids). Admins.", Remove, isCheat: false);
            new Terminal.ConsoleCommand(CommandNames.Roles, "The roles that can be placed, and what each one sells.", Roles, isCheat: false);
        }

        // ---- the commands (on the admin's own machine) -------------------------------------------------------------------------------------

        private static Dictionary<string, string> Kv(Terminal.ConsoleEventArgs args) => PlaceArgs.KeyValues(args.Args);

        private static void Place(Terminal.ConsoleEventArgs args)
        {
            Dictionary<string, string> kv = Kv(args);
            if (!kv.ContainsKey("x") || !kv.ContainsKey("z")) { Print("pp_place needs role=, x= and z= (the Peon hammer tools fill them in); pp_here places where you stand."); return; }
            Send("place", kv);
        }

        private static void RemoveAt(Terminal.ConsoleEventArgs args)
        {
            Dictionary<string, string> kv = Kv(args);
            double now = Time.realtimeSinceStartupAsDouble;
            // the second use within the confirm time names the person the first one armed; the server removes them only if the aim lands on them again
            if (_armedId.Length > 0 && now - _armedAt <= PlacedPick.ConfirmSeconds) kv["confirm"] = _armedId;
            Send("remove_at", kv);
        }

        private static void Set(Terminal.ConsoleEventArgs args)
        {
            Dictionary<string, string> kv = Kv(args);
            if (!kv.ContainsKey("#1")) { Print("Usage: pp_set <id> name=<name> role=<role> female=0/1 body=<body> roam=stand|pace|wander   (pp_list shows the ids; '_' in a name is a space)"); return; }
            Send("set", kv);
        }

        private static void Here(Terminal.ConsoleEventArgs args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) { Print("You need to be in the world."); return; }
            Dictionary<string, string> kv = Kv(args);
            if (!kv.ContainsKey("#1") && !kv.ContainsKey("role")) { Print("Usage: pp_here <role> [name=] [female=0/1] [roam=stand|pace|wander]   (pp_roles lists the roles)"); return; }
            if (!kv.ContainsKey("role")) kv["role"] = kv["#1"];
            Vector3 at = p.transform.position;
            kv["x"] = at.x.ToString("R", Inv);
            kv["y"] = at.y.ToString("R", Inv);
            kv["z"] = at.z.ToString("R", Inv);
            kv["a"] = p.transform.eulerAngles.y.ToString("R", Inv);
            Send("place", kv);
        }

        private static void List(Terminal.ConsoleEventArgs args)
        {
            Dictionary<string, string> kv = Kv(args);
            Player p = Player.m_localPlayer;
            string first = PlaceArgs.Get(kv, "#1");
            if (p != null && !string.Equals(first, "all", StringComparison.OrdinalIgnoreCase))
            {
                kv["x"] = p.transform.position.x.ToString("R", Inv);
                kv["z"] = p.transform.position.z.ToString("R", Inv);
                if (first != null && float.TryParse(first, NumberStyles.Float, Inv, out float r)) kv["r"] = r.ToString("R", Inv);
            }
            Send("list", kv);
        }

        private static void Remove(Terminal.ConsoleEventArgs args)
        {
            Dictionary<string, string> kv = Kv(args);
            if (!kv.ContainsKey("#1")) { Print("Usage: pp_remove <id>   (pp_list shows the ids)"); return; }
            Send("remove", kv);
        }

        private static void Roles(Terminal.ConsoleEventArgs args)
        {
            List<string> roles = RoleCatalog.Placeable(Vendors.VendorTable.Current != null ? Vendors.VendorTable.Current.roles.Keys : null);
            Print($"{roles.Count} roles can be placed (pp_here <role>, or the 'Peon <role>' hammer tools):");
            foreach (string role in roles)
            {
                List<Vendors.VendorRow> rows = Vendors.VendorTable.Stock(role);
                string sells = rows.Count == 0 ? "keeps no shop" : "sells " + string.Join(", ", rows.Take(5).Select(r => string.IsNullOrEmpty(r.name) ? r.prefab : r.name)) + (rows.Count > 5 ? $" and {rows.Count - 5} more" : "");
                Print($"  {role,-22} {RoleCatalog.Title(role, false),-26} {sells}");
            }
        }

        // ---- the wire ----------------------------------------------------------------------------------------------------------------------

        /// <summary>From NpcDriver: the two RPCs, registered against each session's ZRoutedRpc once.</summary>
        internal static void EnsureRegistered()
        {
            ZRoutedRpc rpc = ZRoutedRpc.instance;
            if (rpc == null || ReferenceEquals(rpc, _registeredOn)) return;
            _registeredOn = rpc;
            try
            {
                rpc.Register<ZPackage>(AskRpc, RPC_Ask);
                rpc.Register<ZPackage>(AnswerRpc, RPC_Answer);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[place] RPCs: register failed: {e.Message}");
            }
        }

        private static void Send(string op, Dictionary<string, string> kv)
        {
            if (ZNet.instance == null || ZRoutedRpc.instance == null) { Print("Not in a world."); return; }
            EnsureRegistered();
            var pkg = new ZPackage();
            pkg.Write(1);
            pkg.Write(op);
            pkg.Write(kv.Count);
            foreach (var e in kv)
            {
                pkg.Write(e.Key);
                pkg.Write(e.Value ?? "");
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(AskRpc, pkg);   // to the server (on a host or in single player, straight to this machine's own handler)
        }

        // the server: an admin's request, decided here
        private static void RPC_Ask(long sender, ZPackage pkg)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
            string op = "?";
            try
            {
                if (pkg.ReadInt() != 1) return;
                op = pkg.ReadString();
                int n = pkg.ReadInt();
                if (n < 0 || n > 32) return;
                var kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < n; i++) kv[pkg.ReadString()] = pkg.ReadString();

                string who = Who(sender, out bool admin);
                if (!admin)
                {
                    Plugin.Log.LogWarning($"[place] refused {op} from {who}: not an admin");
                    Answer(sender, false, PeonsText.En("pp_wire_admins_only"), "");
                    return;
                }
                bool ok;
                string armed = "";
                string text;
                switch (op)
                {
                    case "place": text = PlacedPeople.Place(kv, out ok); break;
                    case "remove_at": text = PlacedPeople.RemoveAt(kv, out ok, out armed); break;
                    case "remove": text = PlacedPeople.Remove(PlaceArgs.Get(kv, "#1"), out ok); break;
                    case "edit_at": text = PlacedPeople.EditAt(kv, out ok); break;
                    case "set": text = PlacedPeople.Set(kv, out ok); break;
                    case "list": text = PlacedPeople.List(kv, out ok); break;
                    default: text = PeonsText.En("pp_wire_unknown_request", op); ok = false; break;
                }
                if (ok && op != "list" && op != "edit_at")
                {
                    Plugin.Log.LogInfo($"[place] {who}: {text.Split('\n')[0]}");
                    if (op != "remove_at" || armed.Length == 0) QuestLink.PeopleChanged();      // a quest mod is told the townsfolk changed
                }
                Answer(sender, ok, text, armed);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[place] a {op} request from {sender} failed: {e}");
                Answer(sender, false, PeonsText.En("pp_wire_server_failed"), "");
            }
        }

        // the host of a listen server (or a single-player game) owns the world; everyone else is judged by the server's adminlist.txt against their connection
        private static string Who(long sender, out bool admin)
        {
            admin = false;
            if (sender == ZDOMan.GetSessionID())
            {
                admin = true;
                return "the host";
            }
            ZNetPeer peer = ZNet.instance.GetPeer(sender);
            if (peer == null) return $"peer {sender}";
            try
            {
                string host = peer.m_socket?.GetHostName();
                admin = !string.IsNullOrEmpty(host) && ZNet.instance.IsAdmin(host);
            }
            catch
            {
                admin = false;
            }
            return $"{peer.m_playerName} ({sender})";
        }

        private static void Answer(long target, bool ok, string text, string armed)
        {
            if (ZRoutedRpc.instance == null) return;
            var pkg = new ZPackage();
            pkg.Write(1);
            pkg.Write(ok);
            pkg.Write(text ?? "");
            pkg.Write(armed ?? "");
            ZRoutedRpc.instance.InvokeRoutedRPC(target, AnswerRpc, pkg);
        }

        // the admin's machine: the server's word, on screen and in the console. 9L: the server's word is English; the line on screen is put into
        // the admin's language when it is one of the mod's own (PeonsText.FromWire), and the console prints it as it came, as every command does
        private static void RPC_Answer(long sender, ZPackage pkg)
        {
            try
            {
                if (pkg.ReadInt() != 1) return;
                bool ok = pkg.ReadBool();
                string text = pkg.ReadString();
                string armed = pkg.ReadString();
                if (armed.Length > 0)
                {
                    _armedId = armed;
                    _armedAt = Time.realtimeSinceStartupAsDouble;
                }
                else if (ok) _armedId = "";
                string[] lines = text.Split('\n');
                Say(PeonsText.FromWire(lines[0]));
                foreach (string line in lines) Print(line);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[place] an answer from the server could not be read: {e.Message}");
            }
        }

        private static void Say(string text)
        {
            try { MessageHud.instance?.ShowMessage(MessageHud.MessageType.Center, text); }
            catch { }
        }

        internal static void Print(string text)
        {
            try { Console.instance?.Print("[Peons] " + text); }
            catch { }
            Plugin.Log.LogInfo("[place] " + text);
        }
    }
}
