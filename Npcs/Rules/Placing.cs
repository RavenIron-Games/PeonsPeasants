#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PeonsPeasants.Npcs
{
    // PLACING PEOPLE BY HAND: the pure parts, shared with the off-game harness (Tests/ links this folder). No Unity, no game state.
    //   PlaceArgs     the key=value arguments the pp_ commands and the Infinity Hammer tools hand over
    //   RoleCatalog   which roles can be placed, and what each one is: its body kit, its family of talk, its title, how it moves, its hammer icon
    //   HammerTools   the Infinity Hammer tool file: building it, finding a tool in it, and IH's own default file
    //   PlacedPerson / PlacedFile   a person placed by an admin, and the world's peonspeasants-placed.json
    //   PlacedPick    the placed person nearest an aim point, and the remove tool's confirm

    internal static class PlaceArgs
    {
        /// <summary>key=value arguments after the command name (args[0]), case-insensitive keys. A bare word is kept under its position ("#1", "#2" ...).</summary>
        internal static Dictionary<string, string> KeyValues(string[] args)
        {
            var kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (args == null) return kv;
            for (int i = 1; i < args.Length; i++)
            {
                string a = args[i] ?? "";
                int eq = a.IndexOf('=');
                if (eq > 0) kv[a.Substring(0, eq)] = a.Substring(eq + 1);
                else if (a.Length > 0) kv["#" + i.ToString(CultureInfo.InvariantCulture)] = a;
            }
            return kv;
        }

        /// <summary>Infinity Hammer formats every number with the invariant culture; so does this, whatever the machine's locale.</summary>
        internal static bool TryFloat(Dictionary<string, string> kv, string key, out float value)
        {
            value = 0f;
            return kv != null && kv.TryGetValue(key, out string s)
                   && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                   && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>1/0, true/false, yes/no, f/m (for female=); false when absent or unreadable.</summary>
        internal static bool TryBool(Dictionary<string, string> kv, string key, out bool value)
        {
            value = false;
            if (kv == null || !kv.TryGetValue(key, out string s) || s == null) return false;
            switch (s.Trim().ToLowerInvariant())
            {
                case "1": case "true": case "yes": case "y": case "f": case "female": case "woman": value = true; return true;
                case "0": case "false": case "no": case "n": case "m": case "male": case "man": value = false; return true;
                default: return false;
            }
        }

        internal static string Get(Dictionary<string, string> kv, string key) => kv != null && kv.TryGetValue(key, out string s) ? s : null;

        /// <summary>A name as typed: underscores become spaces (a console argument cannot hold a space), no markup, trimmed, at most 32 characters.</summary>
        internal static string CleanName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace('_', ' ').Trim();
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) if (!char.IsControl(c) && c != '<' && c != '>') sb.Append(c);
            s = sb.ToString().Trim();
            return s.Length > 32 ? s.Substring(0, 32).TrimEnd() : s;
        }

        /// <summary>How a placed person moves: "stand" (stays put), "pace" (about its post) or "wander" (about the town); null for anything else.</summary>
        internal static string Roam(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "stand": case "still": return "stand";
                case "pace": return "pace";
                case "wander": return "wander";
                default: return null;
            }
        }
    }

    /// <summary>What a role is, for a person placed by hand: its body kit, its family of talk (NpcDialogue), and whether it wanders by default.</summary>
    internal sealed class RoleSpec
    {
        internal readonly string Role, Kit, Family, Title, Icon;
        internal readonly bool Wanders;

        internal RoleSpec(string role, string kit, string family, bool wanders = false, string title = null, string icon = null)
        {
            Role = role; Kit = kit; Family = family; Wanders = wanders; Title = title; Icon = icon;
        }
    }

    internal static class RoleCatalog
    {
        /// <summary>The icon of a tool whose role the catalogue does not know (a vanilla item, as every icon here is).</summary>
        internal const string GenericIcon = "Hammer";

        private static readonly RoleSpec[] Known =
        {
            // the trades (the roles the vendor table gives a shop, and a few more)
            new RoleSpec("Alchemist", "robe", "Magic & medicine", icon: "MeadHealthMinor"),
            new RoleSpec("AnimalTrainer", "tool", "Services", icon: "SaddleLox"),
            new RoleSpec("Architect", "commoner", "Building, tools & sea", icon: "BronzeNails"),
            new RoleSpec("Armorer", "apron", "Metalwork", icon: "ArmorBronzeChest"),
            new RoleSpec("Artist", "apron", "Townsfolk", true, icon: "Feathers"),
            new RoleSpec("Baker", "commoner", "Food & farm", icon: "Bread"),
            new RoleSpec("Banker", "commoner", "Money", icon: "Coins"),
            new RoleSpec("Bard", "commoner", "Services", icon: "MeadTasty"),
            new RoleSpec("Barkeeper", "apron", "Inn & tavern", icon: "MeadTasty"),
            new RoleSpec("Beekeeper", "commoner", "Food & farm", icon: "Honey"),
            new RoleSpec("Blacksmith", "smith", "Metalwork", icon: "Bronze"),
            new RoleSpec("BlacksmithGuildmaster", "smith", "Guildmaster", icon: "Bronze"),
            new RoleSpec("Bowyer", "tool", "Building, tools & sea", icon: "Bow"),
            new RoleSpec("Butcher", "apron", "Food & farm", icon: "RawMeat"),
            new RoleSpec("Carpenter", "apron", "Building, tools & sea", icon: "Wood"),
            new RoleSpec("Cobbler", "commoner", "Textile & leather", icon: "ArmorLeatherLegs"),
            new RoleSpec("Cook", "apron", "Food & farm", icon: "CookedMeat"),
            new RoleSpec("CustomHairstylist", "robe", "Services", title: "the hairstylist", icon: "Feathers"),
            new RoleSpec("Farmer", "tool", "Food & farm", true, icon: "Cultivator"),
            new RoleSpec("Fisherman", "tool", "Food & farm", title: "the fisher", icon: "Fish1"),
            new RoleSpec("Furtrader", "commoner", "Textile & leather", title: "the fur trader", icon: "DeerHide"),
            new RoleSpec("HarborMaster", "tool", "Townsfolk", true, "the harbour master", icon: "FishingRod"),
            new RoleSpec("Healer", "robe", "Healer", icon: "MeadHealthMinor"),
            new RoleSpec("Herbalist", "commoner", "Magic & medicine", icon: "Dandelion"),
            new RoleSpec("InnKeeper", "commoner", "Inn & tavern", title: "the innkeeper", icon: "MeadTasty"),
            new RoleSpec("Jeweler", "commoner", "Services", icon: "Ruby"),
            new RoleSpec("Mage", "robe", "Magic & medicine", icon: "Crystal"),
            new RoleSpec("MageGuildmaster", "robe", "Guildmaster", icon: "Crystal"),
            new RoleSpec("Mapmaker", "commoner", "Building, tools & sea", icon: "Feathers"),
            new RoleSpec("Minter", "commoner", "Money", icon: "Coins"),
            new RoleSpec("Provisioner", "commoner", "Building, tools & sea", icon: "Torch"),
            new RoleSpec("Rancher", "commoner", "Food & farm", true, icon: "Carrot"),
            new RoleSpec("Scribe", "robe", "Magic & medicine", icon: "Feathers"),
            new RoleSpec("Shipwright", "tool", "Building, tools & sea", icon: "FineWood"),
            new RoleSpec("Tailor", "commoner", "Textile & leather", icon: "ArmorRagsChest"),
            new RoleSpec("TailorGuildmaster", "commoner", "Guildmaster", icon: "ArmorRagsChest"),
            new RoleSpec("Tanner", "commoner", "Textile & leather", icon: "LeatherScraps"),
            new RoleSpec("TavernKeeper", "apron", "Inn & tavern", title: "the tavern keeper", icon: "MeadTasty"),
            new RoleSpec("Tinker", "commoner", "Building, tools & sea", icon: "Hammer"),
            new RoleSpec("TinkerGuildmaster", "commoner", "Guildmaster", icon: "Hammer"),
            new RoleSpec("Waiter", "apron", "Inn & tavern", icon: "MeadTasty"),
            new RoleSpec("Weaponsmith", "apron", "Metalwork", icon: "SwordBronze"),
            new RoleSpec("Weaver", "commoner", "Textile & leather", icon: "LinenThread"),
            // the townsfolk who keep no shop
            new RoleSpec("TownCrier", "crier", "Townsfolk", false, "the town crier", icon: "Torch"),
            new RoleSpec("Hireling", "hireling", "Hireling", true, null, icon: "SwordBronze"),
            new RoleSpec("Noble", "noble", "Escort giver", true, null, icon: "SilverNecklace"),
            new RoleSpec("Merchant", "noble", "Escort giver", true, null, icon: "Coins"),
            new RoleSpec("Traveller", "noble", "Escort giver", true, null, icon: "CapeDeerHide"),
            new RoleSpec("Peasant", "commoner", "Townsperson", true, null, icon: "Turnip"),
            new RoleSpec("Beggar", "commoner", "Townsperson", true, null, icon: "Raspberry"),
            new RoleSpec("Townsperson", "commoner", "Townsperson", true, null, icon: "Wood"),
        };

        private static readonly Dictionary<string, RoleSpec> ByRole = Index();

        private static Dictionary<string, RoleSpec> Index()
        {
            var d = new Dictionary<string, RoleSpec>(StringComparer.OrdinalIgnoreCase);
            foreach (RoleSpec r in Known) d[r.Role] = r;
            return d;
        }

        /// <summary>The roles this mod knows how to dress, in the catalogue's order.</summary>
        internal static IEnumerable<string> KnownRoles
        {
            get { foreach (RoleSpec r in Known) yield return r.Role; }
        }

        /// <summary>
        /// Every role an admin may place: every role the vendor table gives a shop (one the catalogue does not know is dressed as a commoner), then the
        /// catalogue's other roles. Each part sorted.
        /// </summary>
        internal static List<string> Placeable(IEnumerable<string> shopRoles)
        {
            var shops = new SortedSet<string>(StringComparer.Ordinal);
            if (shopRoles != null) foreach (string r in shopRoles) if (!string.IsNullOrEmpty(r)) shops.Add(r);
            var rest = new SortedSet<string>(StringComparer.Ordinal);
            foreach (RoleSpec r in Known) if (!shops.Contains(r.Role)) rest.Add(r.Role);
            var list = new List<string>(shops);
            list.AddRange(rest);
            return list;
        }

        /// <summary>The placeable role a word names, in its own spelling ("baker" -> "Baker"), or null.</summary>
        internal static string Find(string word, IEnumerable<string> placeable)
        {
            if (string.IsNullOrEmpty(word) || placeable == null) return null;
            foreach (string r in placeable) if (string.Equals(r, word, StringComparison.OrdinalIgnoreCase)) return r;
            return null;
        }

        /// <summary>A role's spec; a role the catalogue does not know is a commoner of the Services family.</summary>
        internal static RoleSpec Spec(string role) =>
            role != null && ByRole.TryGetValue(role, out RoleSpec s) ? s : new RoleSpec(role ?? "", "commoner", "Services");

        /// <summary>The body key a role and sex get: the kit and "_f" or "_m" ("commoner_f"). BodyChoice gives about half of them their kit's alternate look.</summary>
        internal static string BodyKey(string role, bool female) => Spec(role).Kit + (female ? "_f" : "_m");

        /// <summary>"the baker", "the town crier", "the tailor guildmistress": the catalogue's own title, else the role's words in lower case.</summary>
        internal static string Title(string role, bool female)
        {
            RoleSpec s = Spec(role);
            string t = s.Title ?? "the " + Words(role).ToLowerInvariant();
            if (female) t = t.Replace("guildmaster", "guildmistress");
            return t;
        }

        /// <summary>"TavernKeeper" -> "Tavern Keeper".</summary>
        internal static string Words(string role)
        {
            if (string.IsNullOrEmpty(role)) return "";
            var sb = new StringBuilder(role.Length + 4);
            for (int i = 0; i < role.Length; i++)
            {
                char c = role[i];
                if (i > 0 && char.IsUpper(c) && role[i - 1] != ' ' && (char.IsLower(role[i - 1]) || (i + 1 < role.Length && char.IsLower(role[i + 1])))) sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>
        /// The icon of a role's hammer tool: a hand-picked, long-standing vanilla item (the catalogue's), never one of the vendor table's own rows (those may be a
        /// modded prefab, which shows no icon in a game without that mod); Hammer for a role the catalogue does not know.
        /// </summary>
        internal static string Icon(string role)
        {
            string own = role != null && ByRole.TryGetValue(role, out RoleSpec s) ? s.Icon : null;
            return string.IsNullOrEmpty(own) ? GenericIcon : own;
        }

        /// <summary>Every icon the catalogue can write, the generic one included.</summary>
        internal static IEnumerable<string> AllIcons
        {
            get
            {
                var seen = new HashSet<string>(StringComparer.Ordinal) { GenericIcon };
                yield return GenericIcon;
                foreach (RoleSpec r in Known) if (!string.IsNullOrEmpty(r.Icon) && seen.Add(r.Icon)) yield return r.Icon;
            }
        }

        /// <summary>The default roam of a placed person of this role: "wander" for the ones who go about the town, else "pace".</summary>
        internal static string DefaultRoam(string role) => Spec(role).Wanders ? "wander" : "pace";

        /// <summary>A sex for a person placed without one: stable from its id.</summary>
        internal static bool FemaleFor(string id) => ((BodyChoice.Hash("sex:" + (id ?? "")) >> 3) & 1u) == 1u;
    }

    /// <summary>One placeable role as a hammer tool: its role, what it sells (item names, for the description), and its icon.</summary>
    internal sealed class RoleTool
    {
        internal string Role, Icon;
        internal List<string> Sells = new List<string>();
    }

    /// <summary>
    /// The console commands this mod registers (one list, so the code and the harness agree). The three the hammer tools run are CHEAT commands (they
    /// work only with devcommands on); the rest are not. Either way the server checks the admin list on every change.
    /// </summary>
    internal static class CommandNames
    {
        internal const string Npc = "pp_npc", NpcAt = "pp_npc_at", NpcServer = "pp_npc_server", NpcMotion = "pp_npc_motion";
        internal const string Place = "pp_place", RemoveAt = "pp_remove_at", EditAt = "pp_edit_at", Set = "pp_set", Here = "pp_here", List = "pp_list",
                              Remove = "pp_remove", Roles = "pp_roles";

        internal static readonly string[] All = { Npc, NpcAt, NpcServer, NpcMotion, Place, RemoveAt, EditAt, Set, Here, List, Remove, Roles };

        /// <summary>
        /// The commands the hammer tools run. Cheat commands: Infinity Hammer's tools need devcommands on anyway, and a cheat command runs only for someone who
        /// can cheat (the server still checks the admin list on every change).
        /// </summary>
        internal static readonly string[] HammerFacing = { Place, RemoveAt, EditAt };

        internal static bool IsCheat(string name) => Array.IndexOf(HammerFacing, name) >= 0;
    }

    internal static class HammerTools
    {
        internal const string FileName = "infinity_tools_peonspeasants.yaml";
        /// <summary>First line of a file this mod owns. Remove it and the file is yours; the mod stops rewriting it.</summary>
        internal const string ManagedMarker = "# Managed by Peons & Peasants";
        internal const string ToolPrefix = "Peon ";

        /// <summary>
        /// The yaml key the tools sit under: Infinity Hammer's "equipment", and the name of their tab in its Tools menu (Menu, Tools, "peons"). IH also adds a
        /// key's tools to the BUILD MENU of the piece table of the same name (CustomMenu.AddTools: "_HammerPieceTable" is "hammer", its own item's
        /// "_InfinityHammerPieceTable" is "infinityhammer"), so 0.1.0's "hammer" put all 53 tools into the normal hammer's build menu, its All tab too.
        /// No piece table is called "peons": the tools live in the Infinity Hammer's Tools menu and nowhere else. `tool Peon Baker` still finds them (IH
        /// looks a name up under the held hammer's key, then under every key).
        /// </summary>
        internal const string EquipmentKey = "peons";
        internal const string RemoveTool = "Peon remove";
        internal const string EditTool = "Peon edit";
        /// <summary>The remove and edit tools' icons: vanilla items, like every role's.</summary>
        internal const string RemoveIcon = "SledgeStagbreaker", EditIcon = "Feathers";
        internal const string RemoveCommand = CommandNames.RemoveAt + " x=<x> z=<z>";
        internal const string EditCommand = CommandNames.EditAt + " x=<x> z=<z>";

        // Everything written into the file is built from a whitelist, never copied from the vendor table or a role name as it stands: Server Devcommands reads
        // the whole file strictly and, on any YAML error, drops EVERY tool in it. Names and icons are letters, digits and spaces (an icon: and _); descriptions
        // sit in |- blocks and hold letters, digits, spaces, commas and full stops; commands hold no ';' (IH splits commands on it) and no keys=.

        /// <summary>The command word of a command line as Infinity Hammer runs it ("pp_place role=Baker x=1" gives "pp_place"); "" for none.</summary>
        internal static string Verb(string commandLine)
        {
            if (string.IsNullOrEmpty(commandLine)) return "";
            string s = commandLine.Trim();
            int end = 0;
            while (end < s.Length && !char.IsWhiteSpace(s[end]) && s[end] != ';') end++;
            return s.Substring(0, end).ToLowerInvariant();
        }

        /// <summary>Whether a role name can be a tool: letters and digits only (it goes into a tool's name and its command).</summary>
        internal static bool SafeRole(string role)
        {
            if (string.IsNullOrEmpty(role) || role.Length > 40) return false;
            foreach (char c in role) if (!(c < 128 && char.IsLetterOrDigit(c))) return false;
            return true;
        }

        /// <summary>The place command of a role's tool: the aim point and the ghost's turn, no &lt;r&gt;, &lt;w&gt; or &lt;d&gt; (so no ruler).</summary>
        internal static string PlaceCommand(string role) => CommandNames.Place + " role=" + role + " x=<x> y=<y> z=<z> a=<a>";

        /// <summary>"Peon Tavern Keeper": letters, digits and single spaces.</summary>
        internal static string ToolName(string role) => ToolPrefix + Plain(RoleCatalog.Words(role), allowComma: false);

        /// <summary>Text with only letters, digits, spaces (and commas and full stops, when allowed), single-spaced and trimmed.</summary>
        internal static string Plain(string s, bool allowComma = true)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            bool space = false;
            foreach (char c in s)
            {
                bool keep = char.IsLetterOrDigit(c) || (allowComma && (c == ',' || c == '.'));
                if (keep)
                {
                    if (space && sb.Length > 0) sb.Append(' ');
                    space = false;
                    sb.Append(c);
                }
                else if (c == ' ' || c == '-' || c == '_' || c == '/') space = true;   // apostrophes and other marks are dropped
            }
            return sb.ToString().Trim();
        }

        private static string SafeIcon(string icon)
        {
            if (string.IsNullOrEmpty(icon)) return RoleCatalog.GenericIcon;
            foreach (char c in icon) if (!(c < 128 && (char.IsLetterOrDigit(c) || c == '_'))) return RoleCatalog.GenericIcon;
            return icon;
        }

        /// <summary>The whole tool file: the marker line, then a place tool per role, then remove and edit. Roles that are not SafeRole, or repeat a name, are left out.</summary>
        internal static string Build(IEnumerable<RoleTool> roles)
        {
            var sb = new StringBuilder();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { RemoveTool, EditTool };
            sb.Append(ManagedMarker).Append(" - delete this line to take the file over.\n");
            sb.Append("# Peons and Peasants townsfolk tools. Admins only, the server decides every change.\n");
            sb.Append(EquipmentKey).Append(":\n");
            if (roles != null)
                foreach (RoleTool t in roles)
                {
                    if (t == null || !SafeRole(t.Role)) continue;
                    string name = ToolName(t.Role);
                    if (name.Length <= ToolPrefix.Length || !names.Add(name)) continue;
                    string what = Plain(RoleCatalog.Words(t.Role), allowComma: false).ToLowerInvariant();
                    sb.Append("- name: ").Append(name).Append('\n');
                    sb.Append("  description: |-\n");
                    sb.Append("    Places ").Append(Article(what)).Append(" here, facing the way the ghost turns.\n");
                    var sells = new List<string>();
                    foreach (string item in t.Sells)
                    {
                        string plain = Plain(item, allowComma: false);
                        if (plain.Length > 0 && !sells.Contains(plain)) sells.Add(plain);
                        if (sells.Count == 5) break;
                    }
                    if (sells.Count > 0)
                        sb.Append("    Sells ").Append(string.Join(", ", sells.GetRange(0, Math.Min(4, sells.Count)))).Append(t.Sells.Count > 4 ? " and more" : "").Append(".\n");
                    else sb.Append("    Keeps no shop.\n");
                    sb.Append("    Change name, sex and roam with Peon edit or pp_set.\n");
                    sb.Append("  icon: ").Append(SafeIcon(t.Icon)).Append('\n');
                    sb.Append("  command: ").Append(PlaceCommand(t.Role)).Append('\n');
                    sb.Append("  snapGround: true\n");
                }
            sb.Append("- name: ").Append(RemoveTool).Append('\n');
            sb.Append("  description: |-\n");
            sb.Append("    Removes the placed person nearest the aim point.\n");
            sb.Append("    Place it twice on the same person to confirm.\n");
            sb.Append("  icon: ").Append(RemoveIcon).Append('\n');
            sb.Append("  command: ").Append(RemoveCommand).Append('\n');
            sb.Append("- name: ").Append(EditTool).Append('\n');
            sb.Append("  description: |-\n");
            sb.Append("    Shows the placed person nearest the aim point,\n");
            sb.Append("    and how to change them with pp_set.\n");
            sb.Append("  icon: ").Append(EditIcon).Append('\n');
            sb.Append("  command: ").Append(EditCommand).Append('\n');
            return sb.ToString();
        }

        private static string Article(string words) => (words.Length > 0 && "aeiou".IndexOf(words[0]) >= 0 ? "an " : "a ") + words;

        /// <summary>
        /// Whether IH would find a tool of this name in this yaml: a "name:" key, its value (unquoted) compared as IH's `tool` compares names - ignoring case.
        /// </summary>
        internal static bool DefinesTool(string yaml, string tool)
        {
            if (string.IsNullOrEmpty(yaml) || string.IsNullOrEmpty(tool)) return false;
            foreach (string raw in yaml.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("-", StringComparison.Ordinal)) line = line.Substring(1).TrimStart();
                if (!line.StartsWith("name:", StringComparison.Ordinal)) continue;

                string value = line.Substring(5).Trim();
                int comment = value.IndexOf(" #", StringComparison.Ordinal);
                if (comment >= 0) value = value.Substring(0, comment).TrimEnd();
                if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[value.Length - 1] == value[0])
                    value = value.Substring(1, value.Length - 2);
                if (string.Equals(value, tool, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>
        /// Infinity Hammer's own default tool definitions (its InitialData). Seeded when infinity_tools.yaml is missing or empty and IH's own CreateFile cannot
        /// be reached: IH writes its defaults only when no infinity_tools*.yaml defines a tool, so our file alone would hide its pipettes and hoe tools for good.
        /// </summary>
        internal const string DefaultInfinityHammerToolsYaml = @"hammer:
- name: Pipette
  description: |-
    Press <mod1> to pick up.
    Press <mod2> to freeze.
  icon: hammer
  command: hammer pick=<mod1> freeze=<mod2>
  index: 1
- name: Building pipette
  description: |-
    Select entire buildings.
    Press <mod1> to pick up.
    Press <mod2> to freeze.
  icon: hammer
  command: hammer connect pick=<mod1> freeze=<mod2>
- name: Area pipette
  description: |-
    Select multiple objects.
    Press <mod1> to pick up.
    Press <mod2> to freeze.
  icon: hammer
  command: hammer pick=<mod1> freeze=<mod2> height=<h> <area>
  initialHeight: 0
  highlight: true
hoe:
- name: Level
  description: |-
    Flattens terrain.
    Hold <mod1> to smooth.
    Hold <mod2> for free mode.
    Hold <alt> for player height.
  icon: mud_road
  command: terrain level smooth=<mod1>?.5:0 <area>
  index: 10
  terrainGrid: -<mod2>
  playerHeight: <alt>
- name: Raise
  description: |-
    Raises terrain.
    Hold <mod1> to smooth.
    Hold <mod2> for free mode.
  icon: raise
  command: terrain raise=<h> smooth=<mod1>?.5:0 <area>
  initialHeight: 0.2
  terrainGrid: -<mod2>
  snapGround : true
- name: Pave
  description: |-
    Paves terrain.
    Hold <mod1> for single use.
    Hold <mod2> for free mode.
  icon: paved_road
  command: terrain paint=paved <area>
  continuous: -<mod1>
  terrainGrid: -<mod2>
  snapGround : true
- name: Grass
  description: |-
    Grass.
    Hold <mod1> for single use.
    Hold <mod2> for free mode.
  icon: replant
  command: terrain paint=grass <area>
  continuous: -<mod1>
  terrainGrid: -<mod2>
  snapGround : true
- name: Dirt
  description: |-
    Dirt.
    Hold <mod1> for single use.
    Hold <mod2> for free mode.
  icon: Hoe
  command: terrain paint=dirt <area>
  continuous: -<mod1>
  terrainGrid: -<mod2>
  snapGround : true
- name: Cultivate
  description: |-
    Cultivates terrain.
    Hold <mod1> for single use.
    Hold <mod2> for free mode.
  icon: cultivate
  command: terrain paint=cultivated <area>
  continuous: -<mod1>
  terrainGrid: -<mod2>
  snapGround : true
- name: DarkGrass
  description: |-
    Dark Grass.
    Hold <mod1> for single use.
    Hold <mod2> for free mode.
  icon: trophyabomination
  command: terrain paint=grass_dark <area>
  continuous: -<mod1>
  terrainGrid: -<mod2>
  snapGround : true
- name: PatchyGrass
  description: |-
    Patchy Grass.
    Hold <mod1> for single use.
    Hold <mod2> for free mode.
  icon: iron_wall_2x2
  command: terrain paint=patches <area>
  continuous: -<mod1>
  terrainGrid: -<mod2>
  snapGround : true
- name: MossyPaving
  description: |-
    Paving with moss.
    Hold <mod1> for single use.
    Hold <mod2> for free mode.
  icon: trophygreydwarfshaman
  command: terrain paint=paved_moss <area>
  continuous: -<mod1>
  terrainGrid: -<mod2>
  snapGround : true
- name: DarkPaving
  description: |-
    Dark Paving.
    Hold <mod1> for single use.
    Hold <mod2> for free mode.
  icon: tar
  command: terrain paint=paved_dark <area>
  continuous: -<mod1>
  terrainGrid: -<mod2>
  snapGround : true
- name: Reset
  description: |-
    Resets terrain.
    Hold <mod1> for single use.
    Hold <mod2> for free mode.
  icon: Hoe
  command: terrain reset <area>
  continuous: -<mod1>
  terrainGrid: -<mod2>
  snapGround : true
- name: Slope
  description: Slope between you and aim point.
  icon: wood_wall_roof_45
  command: terrain slope <to>
  targetEdge: true
  initialShape: rectangle
- name: Remove
  description: |-
    Removes objects.
    Hold <mod1> to also reset the terrain.
  icon: softdeath
  commands:
  - command: object remove id=* <area>
  - command: terrain reset <area>
    keys: <mod1>
  highlight: true
- name: Tame
  description: |-
    Tames creatures.
    Hold <mod1> to untame
  icon: Carrot
  commands:
  - command: object tame <area>
    keys: -<mod1>
  - command: object wild <area>
    keys: <mod1>
";
    }

    /// <summary>A person an admin placed (peonspeasants-placed.json). Roam: "stand", "pace" or "wander".</summary>
    internal sealed class PlacedPerson
    {
        internal string Id = "", Role = "", Name = "", Body = "", Roam = "pace", Town = "";
        internal bool Female;
        internal float X, Y, Z, Yaw;

        internal string Title => RoleCatalog.Title(Role, Female);
        internal string DisplayName => Name + " " + Title;
    }

    internal sealed class PlacedFile
    {
        internal int Next = 1;
        internal readonly List<PlacedPerson> People = new List<PlacedPerson>();

        /// <summary>A fresh id ("placed.&lt;n&gt;"), never one the file holds.</summary>
        internal string NewId()
        {
            for (;;)
            {
                string id = "placed." + Next.ToString(CultureInfo.InvariantCulture);
                Next++;
                if (Find(id) == null) return id;
            }
        }

        internal PlacedPerson Find(string id) => string.IsNullOrEmpty(id) ? null : People.Find(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

        internal static PlacedFile Parse(string json)
        {
            var f = new PlacedFile();
            if (string.IsNullOrWhiteSpace(json)) return f;
            var root = NpcJson.Obj(NpcJson.Parse(json));
            int format = NpcJson.Int(root, "format", 1);
            if (format != 1) throw new FormatException($"the placed people file is format {format}; this reads format 1");
            f.Next = Math.Max(1, NpcJson.Int(root, "next", 1));
            foreach (object o in NpcJson.Arr(root.TryGetValue("people", out object pv) ? pv : null))
            {
                var j = NpcJson.Obj(o);
                string role = NpcJson.Str(j, "role");
                var p = new PlacedPerson
                {
                    Id = NpcJson.Str(j, "id"), Role = role, Name = NpcJson.Str(j, "name"), Body = NpcJson.Str(j, "body"),
                    Roam = PlaceArgs.Roam(NpcJson.Str(j, "roam")) ?? RoleCatalog.DefaultRoam(role), Town = NpcJson.Str(j, "town"),
                    Female = NpcJson.Bool(j, "female"),
                    X = (float)NpcJson.Num(j, "x"), Y = (float)NpcJson.Num(j, "y"), Z = (float)NpcJson.Num(j, "z"), Yaw = (float)NpcJson.Num(j, "yaw"),
                };
                if (p.Id.Length == 0 || p.Role.Length == 0 || f.Find(p.Id) != null) continue;
                f.People.Add(p);
            }
            return f;
        }

        internal string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"format\": 1,\n  \"next\": ").Append(Next.ToString(CultureInfo.InvariantCulture)).Append(",\n  \"people\": [");
            for (int i = 0; i < People.Count; i++)
            {
                PlacedPerson p = People[i];
                sb.Append(i == 0 ? "\n" : ",\n");
                sb.Append("    { \"id\": ").Append(Str(p.Id)).Append(", \"role\": ").Append(Str(p.Role)).Append(", \"name\": ").Append(Str(p.Name))
                  .Append(", \"female\": ").Append(p.Female ? "true" : "false").Append(", \"body\": ").Append(Str(p.Body)).Append(", \"roam\": ").Append(Str(p.Roam))
                  .Append(", \"town\": ").Append(Str(p.Town))
                  .Append(", \"x\": ").Append(Num(p.X)).Append(", \"y\": ").Append(Num(p.Y)).Append(", \"z\": ").Append(Num(p.Z)).Append(", \"yaw\": ").Append(Num(p.Yaw)).Append(" }");
            }
            sb.Append(People.Count > 0 ? "\n  ]\n}\n" : "]\n}\n");
            return sb.ToString();
        }

        private static string Num(float v) => Math.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture);

        private static string Str(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }

    internal static class PlacedPick
    {
        /// <summary>How far (metres, on the ground) from the aim point a placed person may stand and still be the one aimed at.</summary>
        internal const float Reach = 4f;

        /// <summary>The remove tool's confirm window (seconds).</summary>
        internal const double ConfirmSeconds = 6.0;

        /// <summary>The placed person nearest (x, z) within <paramref name="max"/> metres, or null.</summary>
        internal static PlacedPerson Nearest(IEnumerable<PlacedPerson> people, float x, float z, float max = Reach)
        {
            if (people == null) return null;
            PlacedPerson best = null;
            float bestD = max * max;
            foreach (PlacedPerson p in people)
            {
                if (p == null) continue;
                float dx = p.X - x, dz = p.Z - z, d = dx * dx + dz * dz;
                if (d <= bestD) { bestD = d; best = p; }
            }
            return best;
        }

        /// <summary>The remove tool's confirm: the second use must name the same person the first use armed, within the confirm time.</summary>
        internal static bool Confirms(string armedId, double armedAt, double now, string targetId, double seconds = ConfirmSeconds) =>
            !string.IsNullOrEmpty(armedId) && string.Equals(armedId, targetId, StringComparison.Ordinal) && now >= armedAt && now - armedAt <= seconds;
    }
}
