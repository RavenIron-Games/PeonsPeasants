using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // WHERE PEONS & PEASANTS MEETS A QUEST MOD (0.1.2). The quest mod (QuestyMcTreasureface) has one public door, QuestMod.QuestingQuestAPI, and
    // calls nobody (the owner, 2026-12-13: "maybe it should all be a QuestingQuestAPI"). So this mod finds that door and plugs itself in:
    //
    //   ON THE SERVER  it registers its townsfolk as quest givers (who they are, from the world's own table; where each stands, by the server's own
    //                  data) and says when a person is placed, changed or removed. Nothing a client says about a place is used: a client only ever
    //                  asks the quest server to "talk to this giver", and the quest server measures the reach itself.
    //   ON A CLIENT    the use key on a townsperson asks the quest mod first (Talk); the hover shows its line and its verb; and its marks come in as
    //                  one more mark source, on the same path as PeonsNpcs.AddMarkSource, so the ring is drawn by the code that draws every mark.
    //
    // NEVER COMPILED AGAINST. The type is found by reflection through the quest mod's plugin id, late (at each world start, not in Awake), and its
    // members are bound to delegates once, so a call costs what a delegate costs. With the quest mod absent nothing is found, nothing is registered,
    // nothing is drawn and nothing is logged: the mod behaves as 0.1.1. A feature the quest mod says it does not do yet (Has("givers"),
    // Has("marks") false) is treated as absent, silently. A call that throws is caught here, said once, and after five the member is used no more
    // this session; a townsperson never breaks because of it. The contract this was written against is the quest mod's
    // docs/QUESTINGQUEST-API.contract.txt (ApiVersion 1); the rig keeps a copy and fails if a DLL differs from it.
    internal static class QuestLink
    {
        private static bool s_bound, s_refused, s_givers, s_marks, s_registered, s_marksHooked;
        private static string s_world;          // the world the door was last looked for in
        private static int s_peopleVersion, s_jsonVersion = -1, s_toldVersion = -1;
        private static string s_json = "[]";
        private static int s_faults;
        private static bool s_saidFault;

        private static Func<string, bool> s_has, s_talk;
        private static Func<string, string> s_hover, s_verb;
        private static Func<string, int> s_markFor;
        private static Func<string, Func<string>, Func<string, float[]>, bool> s_register;
        private static Action<string> s_giversChanged;
        private static Action<Action> s_addMarksChanged;

        // made once: the delegates handed to the quest mod and to the marks
        private static readonly Func<string> PeopleJsonDelegate = PeopleJson;
        private static readonly Func<string, float[]> PositionOfDelegate = PositionOf;
        private static readonly Func<string, int> MarkSource = MarkFor;
        private static readonly Action OnMarksChanged = NpcMarks.Dirty;

        // ---- what the tests and the admin command read -----------------------------------------------------------------------------------

        internal static bool Bound => s_bound;
        internal static bool Givers => s_bound && s_givers;
        internal static bool Marks => s_bound && s_marks;
        internal static bool Registered => s_registered;
        internal static int Faults => s_faults;

        internal static string Describe() =>
            !s_bound ? (s_refused ? "quest mod: found, but its API is not version " + QuestLinkRules.ApiVersion + " (not used)" : "quest mod: not installed")
                     : $"quest mod: API {QuestLinkRules.ApiVersion}, givers {(s_givers ? "on" : "not yet")}, marks {(s_marks ? "on" : "not yet")}" +
                       (s_registered ? ", this server's townsfolk are registered" : "") + (s_faults > 0 ? $", {s_faults} fault(s)" : "");

        // ---- finding the door, late ----------------------------------------------------------------------------------------------------------

        /// <summary>From NpcDriver, five times a second: at each world start the door is looked for once and each feature asked about again.</summary>
        internal static void Tick()
        {
            World world = ZNet.instance != null ? ZNet.World : null;
            string name = world != null && !world.m_menu ? world.m_worldName : null;
            if (name == null) { s_world = null; return; }
            if (name != s_world)
            {
                s_world = name;
                s_peopleVersion++;                  // another world: another table
                if (!s_bound && !s_refused) Bind();
                if (s_bound) Features();
            }
            if (s_bound && s_givers && ZNet.instance.IsServer()) Serve();
        }

        private static void Bind()
        {
            try
            {
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(QuestLinkRules.PluginId, out BepInEx.PluginInfo info) || info.Instance == null) return;
                Type api = info.Instance.GetType().Assembly.GetType(QuestLinkRules.TypeName, false);
                if (api == null) return;
                FieldInfo version = api.GetField("ApiVersion", BindingFlags.Public | BindingFlags.Static);
                int v = version != null ? Convert.ToInt32(version.IsLiteral ? version.GetRawConstantValue() : version.GetValue(null)) : 0;
                if (v != QuestLinkRules.ApiVersion)
                {
                    s_refused = true;
                    Plugin.Log.LogWarning($"[quests] the quest mod's API is version {v}; this Peons & Peasants was written for {QuestLinkRules.ApiVersion}. Its townsfolk give no quests " +
                                          "and show no marks until one of the two is updated.");
                    return;
                }
                s_has = Make<Func<string, bool>>(api, "Has", typeof(string));
                s_talk = Make<Func<string, bool>>(api, "Talk", typeof(string));
                s_hover = Make<Func<string, string>>(api, "HoverLine", typeof(string));
                s_verb = Make<Func<string, string>>(api, "UseVerb", typeof(string));
                s_markFor = Make<Func<string, int>>(api, "MarkFor", typeof(string));
                s_register = Make<Func<string, Func<string>, Func<string, float[]>, bool>>(api, "RegisterGivers", typeof(string), typeof(Func<string>), typeof(Func<string, float[]>));
                s_giversChanged = Make<Action<string>>(api, "GiversChanged", typeof(string));
                s_addMarksChanged = Make<Action<Action>>(api, "add_MarksChanged", typeof(Action));
                if (s_has == null || s_talk == null || s_hover == null || s_verb == null || s_markFor == null || s_register == null || s_giversChanged == null || s_addMarksChanged == null)
                {
                    s_refused = true;
                    Plugin.Log.LogWarning("[quests] the quest mod's API says version 1 but a member this mod uses is missing or has another shape: it is not used.");
                    return;
                }
                s_bound = true;
            }
            catch (Exception e)
            {
                s_refused = true;
                Plugin.Log.LogWarning($"[quests] the quest mod's API could not be bound ({e.GetType().Name}: {e.Message}): it is not used.");
            }
        }

        private static T Make<T>(Type api, string name, params Type[] args) where T : Delegate
        {
            MethodInfo m = api.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, args, null);
            return m == null ? null : Delegate.CreateDelegate(typeof(T), m, false) as T;
        }

        // which of its halves the quest mod does in this build: asked at each world start; false is "not yet", silently
        private static void Features()
        {
            bool givers = false, marks = false;
            try
            {
                givers = s_has("givers");
                marks = s_has("marks");
            }
            catch (Exception e) { Fault("Has", e); }
            s_givers = givers;
            if (marks && !s_marksHooked)
            {
                try
                {
                    s_addMarksChanged(OnMarksChanged);         // its event only sets our flag: the people in range are asked again on the next frame
                    s_marksHooked = true;
                }
                catch (Exception e) { Fault("MarksChanged", e); marks = false; }
            }
            if (marks != s_marks)
            {
                s_marks = marks;
                if (marks) NpcMarks.Add(MarkSource);            // the same path as PeonsNpcs.AddMarkSource: one thing draws every mark
                else NpcMarks.Remove(MarkSource);
            }
        }

        // ---- the server: who the givers are, and where each stands by the server's own data ----------------------------------------------------

        /// <summary>From the three places that place, change and remove a person: the quest server is told to ask again.</summary>
        internal static void PeopleChanged() => s_peopleVersion++;

        private static void Serve()
        {
            try
            {
                if (!s_registered) s_registered = s_register(QuestLinkRules.Owner, PeopleJsonDelegate, PositionOfDelegate);
                // "my people changed": once when this world's table is there, and after every place, change and remove
                if (s_registered && s_toldVersion != s_peopleVersion && NpcTable.Current != null)
                {
                    s_toldVersion = s_peopleVersion;
                    s_giversChanged(QuestLinkRules.Owner);
                }
            }
            catch (Exception e) { Fault("RegisterGivers", e); }
        }

        // asked by the quest server when its quests load and after GiversChanged: built once per change of the table and kept
        private static string PeopleJson()
        {
            NpcTable t = NpcTable.Current;          // null on a client and before a world: nobody
            if (t == null) return "[]";
            if (s_jsonVersion == s_peopleVersion) return s_json;
            var rows = new List<GiverRow>(t.Npcs.Count);
            foreach (NpcDef d in t.Npcs)
                rows.Add(new GiverRow { Id = d.Id, Role = d.Role, Town = d.Town, Name = d.Name, X = d.X, Y = NpcSeeder.PostY(d), Z = d.Z });
            s_json = QuestLinkRules.PeopleJson(rows);
            s_jsonVersion = s_peopleVersion;
            return s_json;
        }

        // asked by the quest server when it measures a reach: where the person is, if that can be believed, else their post; null for nobody
        private static float[] PositionOf(string id)
        {
            NpcTable t = NpcTable.Current;
            if (t == null || string.IsNullOrEmpty(id) || !t.ById.TryGetValue(id, out NpcDef d)) return null;
            float px = d.X, py = NpcSeeder.PostY(d), pz = d.Z;
            if (NpcSeeder.TryFindZdo(id, out ZDO z))
            {
                Vector3 live = z.GetPosition();
                Vector3 home = z.GetVec3(NpcKeys.RoamHome, new Vector3(px, py, pz));
                int kind = z.GetInt(NpcKeys.RoamKind, 0);
                bool street = kind == (int)RoamKind.Town, inTown = false;
                if (street)
                    foreach (TownDef town in t.Towns)
                        if (town.Id == d.Town) { inTown = town.Contains(live); break; }
                if (QuestLinkRules.BelieveLive(live.x, live.z, home.x, home.z, z.GetFloat(NpcKeys.Roam, 0f), kind == (int)RoamKind.World, street, inTown))
                    return new[] { live.x, live.y, live.z };
            }
            return new[] { px, py, pz };
        }

        // ---- a client: the use key, the hover text, the marks ----------------------------------------------------------------------------------

        /// <summary>The use key on a townsperson: true when the quest mod took it (it has something for this player and sent its request).</summary>
        internal static bool Talk(string id)
        {
            if (!s_bound || !s_givers || s_talk == null) return false;
            try { return s_talk(id); }
            catch (Exception e) { Fault("Talk", e); return false; }
        }

        /// <summary>The quest mod's line under the name, already in the player's language, or null.</summary>
        internal static string HoverLine(string id)
        {
            if (!s_bound || !s_givers || s_hover == null) return null;
            try { return s_hover(id); }
            catch (Exception e) { Fault("HoverLine", e); return null; }
        }

        /// <summary>The quest mod's word after the use key, or null.</summary>
        internal static string UseVerb(string id)
        {
            if (!s_bound || !s_givers || s_verb == null) return null;
            try { return s_verb(id); }
            catch (Exception e) { Fault("UseVerb", e); return null; }
        }

        // the internal mark source: NpcMarks guards it as it guards every source (first fault said once, dropped after five)
        private static int MarkFor(string id) => s_markFor(id);

        // a member of the quest mod threw: said once; at the limit the giver half is switched off for the session (the marks have their own guard)
        private static void Fault(string member, Exception e)
        {
            s_faults++;
            if (!s_saidFault)
            {
                s_saidFault = true;
                Plugin.Log.LogWarning($"[quests] the quest mod's {member} threw ({e.GetType().Name}: {e.Message}); the townsperson carries on as if it had nothing. " +
                                      $"After {QuestLinkRules.FaultLimit} such faults it is asked no more this session.");
            }
            if (s_faults == QuestLinkRules.FaultLimit)
            {
                s_givers = false;
                s_talk = null; s_hover = null; s_verb = null;
                Plugin.Log.LogWarning($"[quests] the quest mod threw {QuestLinkRules.FaultLimit} times and is asked no more this session.");
            }
        }
    }
}
