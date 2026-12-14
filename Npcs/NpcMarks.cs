using System;
using System.Collections.Generic;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE MARKS THE TOWNSFOLK CARRY (0.1.2). Another mod says which mark a person shows to the player whose game asks (PeonsNpcs.MarkerFor,
    // PeonsNpcs.AddMarkSource); this draws it. Peons & Peasants does not know why a mark is there.
    //
    // THE PERSON IS MARKED, NOT THE AIR (the owner, 2026-12-13): a ring lies on the ground at their feet and goes where they go. Nothing floats
    // over a head. On open ground the ring leans with the slope (one look at the terrain per showing ring per asking, never per frame); on a
    // floor, and on ground steeper than MarkRules.MaxTiltDegrees, it lies level.
    //
    // ON EACH CLIENT, FOR ITSELF. Who sees a mark is personal (my offer is not yours), so nothing here is sent, saved or written into a ZDO, and a
    // dedicated server (no local player) never asks and draws nothing. A mark changes nothing in the world and nothing for another player, so there
    // is nothing for a server to decide about it; the three settings are personal screen choices and stay on each machine (PeonsSync.LocalKeys).
    //
    // CHEAP.
    //   - Twice a second (MarkRules.PollSeconds), or at once after PeonsNpcs.MarkersChanged(), the people this client has built (PeonsNpc.Live, the
    //     list they keep themselves: nothing is searched for) within the Mark Distance of the local player are asked. A person out of range is not asked.
    //   - A mark's object is taken from a pool the first time its person needs one and goes back when they need none; a change of kind swaps a
    //     shared material. When an answer is what it was, nothing is touched.
    //   - Each frame only the rings that are showing are moved: a position, a rotation and a scale each. No allocation in either loop.
    //   - With no mod plugged in (MarkerFor still its default, no source added) nobody is asked at all.
    internal static class NpcMarks
    {
        /// <summary>A mark's object and its renderer, kept together so nothing is looked up again.</summary>
        internal sealed class Mark
        {
            internal GameObject Object;
            internal Transform Transform;
            /// <summary>The ring's renderer, and the ring itself (it turns; the root only leans).</summary>
            internal MeshRenderer Renderer;
            internal Transform Ring;
            /// <summary>The rune mark only (MarkLook): the dark band and the pool of light under the ring, and the twirl round the body.</summary>
            internal MeshRenderer Band, Pool;
            internal MarkTwirl Twirl;
            /// <summary>The rune mark only: the glow that rises up the person (MarkRise).</summary>
            internal MarkRise Rise;
        }

        private static readonly List<PeonsNpc> Shown = new List<PeonsNpc>();
        private static readonly Stack<Mark> Pool = new Stack<Mark>();
        private static readonly List<MarkSource> Added = new List<MarkSource>();
        private static MarkSource s_field;          // PeonsNpcs.MarkerFor as it is now, guarded
        private static Transform s_pool;
        private static float s_nextPoll;
        private static bool s_dirty, s_hudHidden, s_saidFirst, s_saidReplaced;
        private static int s_made;
        private static float[] s_near = new float[16];       // the showing marks' distances, to find who is near enough for a twirl

        // ---- what the tests and the admin command read ---------------------------------------------------------------------------------

        internal static int ShownCount => Shown.Count;
        internal static int MadeCount => s_made;
        internal static int PooledCount => Pool.Count;
        internal static int SourceCount => Added.Count + (FieldSource() != null ? 1 : 0);
        internal static int Polls { get; private set; }
        internal static int Asked { get; private set; }
        /// <summary>How many showing marks have a twirl running now (the nearest MarkRules.TwirlCap at most).</summary>
        internal static int TwirlCount { get; private set; }

        // ---- the sources ------------------------------------------------------------------------------------------------------------------

        internal static void Dirty() => s_dirty = true;

        internal static void Add(Func<string, int> source)
        {
            if (source == null) return;
            foreach (MarkSource s in Added) if (s.Ask == source) return;
            Added.Add(new MarkSource(source));
            s_dirty = true;
        }

        internal static void Remove(Func<string, int> source)
        {
            for (int i = Added.Count - 1; i >= 0; i--) if (Added[i].Ask == source) Added.RemoveAt(i);
            s_dirty = true;
        }

        // the field another mod sets (the 0.1.0 contract), wrapped once per delegate: a mod that sets a new one starts with no faults
        private static MarkSource FieldSource()
        {
            Func<string, int> now = PeonsNpcs.MarkerFor;
            if (now == null || ReferenceEquals(now, PeonsNpcs.NoMarker)) return s_field = null;
            if (s_field == null || !ReferenceEquals(s_field.Ask, now))
            {
                // one slot, as in 0.1.0: whoever sets the field last has it. Said once, so two mods that both set it are found in the log.
                if (s_field != null && !s_saidReplaced)
                {
                    s_saidReplaced = true;
                    Plugin.Log.LogInfo("[marks] PeonsNpcs.MarkerFor was set to a different delegate: the one before it is no longer asked. " +
                                       "A mod that wants its marks drawn beside another mod's adds a source with PeonsNpcs.AddMarkSource instead.");
                }
                s_field = new MarkSource(now);
            }
            return s_field;
        }

        private static int Ask(MarkSource field, string id)
        {
            int kind = MarkRules.None;
            if (field != null) kind = AskOne(field, id, "PeonsNpcs.MarkerFor");
            for (int i = 0; i < Added.Count; i++) kind = MarkRules.Stronger(kind, AskOne(Added[i], id, "a source added with PeonsNpcs.AddMarkSource"));
            return kind;
        }

        // a source that throws never breaks the person or the frame: said once, counted, and dropped at the limit (also said once)
        private static int AskOne(MarkSource source, string id, string what)
        {
            MarkAsk how = source.Answer(id, out int kind);
            if (how == MarkAsk.Answered || how == MarkAsk.Silent || how == MarkAsk.Fault) { if (how == MarkAsk.Answered) Asked++; return kind; }
            if (how == MarkAsk.FirstFault)
                Plugin.Log.LogWarning($"[marks] {what} threw for \"{id}\" ({source.LastFault.GetType().Name}: {source.LastFault.Message}); no mark is drawn for an answer that throws, " +
                                      $"and after {MarkRules.FaultLimit} it is asked no more");
            else
                Plugin.Log.LogWarning($"[marks] {what} threw {MarkRules.FaultLimit} times and is asked no more this session ({source.LastFault.GetType().Name}: {source.LastFault.Message})");
            return MarkRules.None;
        }

        // ---- twice a second: who shows what ---------------------------------------------------------------------------------------------

        /// <summary>From NpcDriver, every frame: does nothing but compare a clock until the next asking is due.</summary>
        internal static void Tick()
        {
            if (!s_dirty && Time.unscaledTime < s_nextPoll) return;
            Poll();
        }

        private static void Poll()
        {
            s_dirty = false;
            s_nextPoll = Time.unscaledTime + MarkRules.PollSeconds;
            Player me = Player.m_localPlayer;
            MarkSource field = FieldSource();
            s_hudHidden = Hud.IsUserHidden();
            if (me == null || !PeonsConfig.ShowMarks.Value || s_hudHidden || (field == null && Added.Count == 0) || !MarkVisuals.Ready())
            {
                if (Shown.Count > 0) HideAll();
                return;
            }
            Polls++;
            if (EnvMan.instance != null) MarkLook.Light(MarkRules.LightGain(EnvMan.instance.GetDayFraction()));   // EnvMan.cs:950
            Vector3 at = me.transform.position;
            float range = PeonsConfig.MarkDistance.Value;
            List<PeonsNpc> live = PeonsNpc.Live;
            for (int i = 0; i < live.Count; i++)
            {
                PeonsNpc n = live[i];
                if (n == null || n.Id.Length == 0) continue;
                bool shown = n.MarkKind != MarkRules.None;
                int kind = MarkRules.InRange((n.transform.position - at).sqrMagnitude, range, shown) ? Ask(field, n.Id) : MarkRules.None;
                if (kind != n.MarkKind) Set(n, kind);
                if (kind != MarkRules.None) n.MarkUp = GroundUp(n);
            }
            Twirls(at);
        }

        // Who gets a twirl: the MarkRules.TwirlCap marked people nearest the player, two heads within MarkRules.TwirlNear and one beyond; the
        // rest keep the ring alone. Worked out at each asking (twice a second) from a buffer that is kept, so nothing is allocated.
        private static void Twirls(Vector3 at)
        {
            int count = Shown.Count, twirls = 0;
            if (s_near.Length < count) s_near = new float[Mathf.NextPowerOfTwo(count)];
            for (int i = 0; i < count; i++) s_near[i] = Shown[i] != null ? (Shown[i].transform.position - at).sqrMagnitude : float.MaxValue;
            for (int i = 0; i < count; i++) { PeonsNpc n = Shown[i]; if (n != null) n.MarkSqr = s_near[i]; }
            MarkRules.SortAscending(s_near, count);                     // not Array.Sort: it made a delegate at every asking (about 86 B; M28, M37)
            float cap = count > MarkRules.TwirlCap ? s_near[MarkRules.TwirlCap - 1] : float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                PeonsNpc n = Shown[i];
                if (n == null) continue;
                int heads = MarkRules.TwirlHeads(n.MarkSqr, cap, twirls);
                n.MarkNear = heads > 0;                                    // the nearest: they get the twirl, and the rising motes
                n.TwirlHeads = PeonsConfig.RuneTwirl.Value ? heads : 0;    // "Rune Twirl" off (the player's own choice): no twirl, all else stays
                if (heads > 0) twirls++;
            }
            TwirlCount = PeonsConfig.RuneTwirl.Value ? twirls : 0;
        }

        private static void Set(PeonsNpc n, int kind)
        {
            bool was = n.MarkKind != MarkRules.None;
            n.MarkKind = kind;
            if (kind == MarkRules.None)
            {
                Release(n);
                Shown.Remove(n);
                return;
            }
            if (n.Mark == null) n.Mark = Take(n);
            MarkVisuals.Apply(n.Mark, kind);
            if (!was)
            {
                n.MarkUp = GroundUp(n);
                Place(n);                               // where it belongs before it is first seen
                n.Mark.Object.SetActive(true);
                Shown.Add(n);
            }
            if (!s_saidFirst && PeonsConfig.NpcDiagnostics.Value)
            {
                s_saidFirst = true;
                Plugin.Log.LogInfo($"[marks] the first mark of this session: {n.Id} shows mark {kind}" );
            }
        }

        private static Mark Take(PeonsNpc n)
        {
            if (Pool.Count > 0) return Pool.Pop();
            if (s_pool == null)
            {
                var root = new GameObject("PeonsPeasants_Marks");
                UnityEngine.Object.DontDestroyOnLoad(root);
                s_pool = root.transform;
            }
            var m = new Mark();
            MarkVisuals.Make(s_pool, m, n.MarkPhase * Mathf.PI * 2f);
            s_made++;
            return m;
        }

        private static void Release(PeonsNpc n)
        {
            Mark m = n.Mark;
            if (m == null) return;
            n.Mark = null;
            if (m.Object == null) return;       // the pool's root was destroyed with the game
            if (m.Twirl != null) m.Twirl.Stop();
            if (m.Rise != null) m.Rise.Stop();
            m.Object.SetActive(false);
            Pool.Push(m);
        }

        private static void HideAll()
        {
            for (int i = 0; i < Shown.Count; i++)
            {
                PeonsNpc n = Shown[i];
                if (n == null) continue;
                n.MarkKind = MarkRules.None;
                Release(n);
            }
            Shown.Clear();
        }

        /// <summary>From PeonsNpc.OnDestroy: its mark goes back to the pool.</summary>
        internal static void Forget(PeonsNpc n)
        {
            if (n.MarkKind == MarkRules.None && n.Mark == null) return;
            n.MarkKind = MarkRules.None;
            Release(n);
            Shown.Remove(n);
        }

        // ---- every frame: the marks that are showing ------------------------------------------------------------------------------------

        /// <summary>From NpcDriver.LateUpdate, after the bodies have moved: each showing ring at its person's feet, turning slowly.</summary>
        internal static void LateTick()
        {
            // the HUD was hidden or shown (Ctrl + F3): the marks go and come with it at once, not at the next asking
            if (Hud.IsUserHidden() != s_hudHidden) Poll();
            Camera cam = Utils.GetMainCamera();
            s_eye = cam != null ? cam.transform.position : Vector3.zero;     // once a frame: the lights stand on the side this camera sees
            for (int i = 0; i < Shown.Count; i++) Place(Shown[i]);
        }

        private static Vector3 s_eye;

        // the ring goes where its person goes (it is theirs, not their post's): on the ground under them, lifted a little, leaning as the ground does
        private static void Place(PeonsNpc n)
        {
            if (n == null || n.Mark == null) return;
            Vector3 up = n.MarkUp;
            float scale = MarkRules.Scale(PeonsConfig.MarkSize.Value);
            Transform t = n.Mark.Transform;
            t.position = n.transform.position + up * MarkRules.Lift;
            t.rotation = Quaternion.FromToRotation(Vector3.up, up);                         // the root leans with the ground
            t.localScale = new Vector3(scale, scale, scale);
            n.Mark.Ring.localRotation = Quaternion.AngleAxis(MarkRules.Turn(Time.time, n.MarkPhase), Vector3.up);     // the ring turns on it
            if (n.Mark.Twirl != null) n.Mark.Twirl.Step(Time.deltaTime, n.TwirlHeads);
            if (n.Mark.Rise != null) n.Mark.Rise.Step(n.MarkNear, s_eye - n.transform.position);
        }

        // Which way is up for a person's ring: the terrain's own normal under them when they stand on open ground (ZoneSystem.GetGroundData, a
        // heightmap lookup with no physics ray; libs-Tools Decompiled_1.0.32 ZoneSystem.cs:2903), straight up on a floor or where the ground is too
        // steep or not loaded. Asked once per showing ring per asking (twice a second), never per frame.
        private static Vector3 GroundUp(PeonsNpc n)
        {
            if (!n.OnTerrain || ZoneSystem.instance == null) return Vector3.up;
            Vector3 p = n.transform.position;
            ZoneSystem.instance.GetGroundData(ref p, out Vector3 normal, out _, out _, out Heightmap map);
            if (map == null) return Vector3.up;
            return MarkRules.Follows(Vector3.Dot(Vector3.up, normal)) ? normal : Vector3.up;
        }

        /// <summary>For the admin command <c>pp_npc marks</c>: what is drawn now.</summary>
        internal static string Describe()
        {
            MarkSource field = FieldSource();
            int dropped = field != null && field.Dropped ? 1 : 0;
            foreach (MarkSource s in Added) if (s.Dropped) dropped++;
            return $"marks: {(PeonsConfig.ShowMarks.Value ? "on" : "off")}, {SourceCount} source(s) ({dropped} dropped), {Shown.Count} showing of {PeonsNpc.Live.Count} people here, " +
                   $"{s_made} object(s) made, {Pool.Count} in the pool, asked {Polls} time(s); distance {PeonsConfig.MarkDistance.Value:0} m, size {PeonsConfig.MarkSize.Value:0.0}" +
                   $"; {TwirlCount} twirl(s) running";
        }
    }
}
