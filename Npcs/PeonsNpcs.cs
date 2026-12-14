using System;
using System.Collections.Generic;
using UnityEngine;
using PeonsPeasants.Npcs;

namespace PeonsPeasants
{
    /// <summary>
    /// A town NPC as another mod sees it: a stable id, its role, its town, its name, and where it stands. Built from the NPC's ZDO (so it works on a
    /// client for any NPC in range) or from the world's NPC table (on the server, for any NPC).
    /// </summary>
    public sealed class NpcRef
    {
        /// <summary>Unique in the world and stable across restarts and re-seeds: "harbourtown.towncrier", "harbourtown.baker.2".</summary>
        public string Id { get; }
        /// <summary>The role name the NPC file gives it ("TownCrier", "Baker", "WarriorGuildmaster"); the vendor table keys its shops by it.</summary>
        public string Role { get; }
        /// <summary>The town's id ("harbourtown").</summary>
        public string Town { get; }
        /// <summary>The first name ("Aslak").</summary>
        public string Name { get; }
        /// <summary>The label under the name ("the town crier").</summary>
        public string Title { get; }
        public bool Female { get; }
        /// <summary>The NPC's ZDO; <c>ZDOID.None</c> for a reference made from the NPC table.</summary>
        public ZDOID Zdo { get; }
        public Vector3 Position { get; }

        /// <summary>"Aslak the town crier".</summary>
        public string DisplayName => Title.Length > 0 ? Name + " " + Title : Name;

        public NpcRef(string id, string role, string town, string name, string title, bool female, ZDOID zdo, Vector3 position)
        {
            Id = id ?? ""; Role = role ?? ""; Town = town ?? ""; Name = name ?? ""; Title = title ?? ""; Female = female; Zdo = zdo; Position = position;
        }

        public override string ToString() => $"{Id} ({DisplayName}, {Role}, {Town})";
    }

    /// <summary>
    /// Peons &amp; Peasants' town NPCs for other mods (a quest mod, a bank, a reputation system): who stands where, what the local player is talking to,
    /// and the hooks they plug into. The members are the contract; every delegate has a safe default.
    /// <para>
    /// The store is wired in internally: on a townsperson whose role keeps a shop (peonspeasants-vendors.json), the use key opens the store unless
    /// <see cref="InteractHandler"/> took the interaction, and the alternate use key (Shift + E) always opens the store, so a mod that claims the use
    /// key for its own dialog leaves the shop one key away.
    /// </para>
    /// </summary>
    public static class PeonsNpcs
    {
        /// <summary>The ZDO string key that holds an NPC's stable id.</summary>
        public const string IdKey = NpcKeys.Id;

        // ---- events and hooks, on the client -------------------------------------------------------------------------------------------

        /// <summary>
        /// Raised on the client when the local player presses the use key (E; <c>alt</c> for the alternate use key) on a town NPC, before anything handles
        /// it. The NPC says its stock line afterwards unless <see cref="InteractHandler"/> or the store took the interaction.
        /// </summary>
        public static event Action<NpcRef, bool> Interacted;

        /// <summary>
        /// A mod that opens its own dialog on an interaction sets this and returns true for the NPCs it handles. It is asked before the store on the plain
        /// use key, and after it on the alternate use key of a shopkeeper. Its return value true skips the stock line.
        /// </summary>
        public static Func<NpcRef, bool, bool> InteractHandler;

        /// <summary>The player used an inventory item on an NPC (a hand-in). Return true to take it; false lets the game say it cannot be used.</summary>
        public static Func<NpcRef, Humanoid, ItemDrop.ItemData, bool> UseItemHandler;

        /// <summary>An extra line under the NPC's name in the hover text, or null. Called every frame while the NPC is hovered: keep it cheap.</summary>
        public static Func<NpcRef, string> HoverExtra;

        /// <summary>
        /// The word after the use key in the hover text, or null for the default ("Trade" on a shopkeeper, else the game's "Interact"). Called every
        /// frame while hovered. A shopkeeper whose use key another mod takes shows the store on the alternate use key.
        /// </summary>
        public static Func<NpcRef, string> UseVerb;

        // MarkerFor's default, kept so the marks can tell "no mod has plugged in" (nobody is asked at all) from a mod's own delegate. It stands
        // ABOVE the field that takes it: static fields are set in the order they are written.
        internal static readonly Func<string, int> NoMarker = _ => 0;

        /// <summary>
        /// The mark an NPC should show (since 0.1.2 a ring at its feet; nothing floats over a head), by id: 0 none, 1 an offer, 2 something ready to hand in, 3 in progress (any other answer draws
        /// nothing). Since 0.1.2 Peons &amp; Peasants draws it itself, on each client, for the local player: it asks about the people within the player's
        /// Mark Distance twice a second, so keep the answer a cheap lookup, and call <see cref="MarkersChanged"/> when your answers change to have
        /// them drawn at once. An answer that throws draws nothing; a delegate that has thrown five times is asked no more.
        /// A second mod should not overwrite this field: use <see cref="AddMarkSource"/>.
        /// </summary>
        public static Func<string, int> MarkerFor = NoMarker;

        /// <summary>The values <see cref="MarkerFor"/> and a mark source answer with.</summary>
        public const int MarkNone = MarkRules.None, MarkOffer = MarkRules.Offer, MarkReady = MarkRules.Ready, MarkInProgress = MarkRules.InProgress;

        /// <summary>Tell the marks that your answers have changed (a job was taken, a hand-in became ready): they are asked again on the next frame.</summary>
        public static void MarkersChanged() => NpcMarks.Dirty();

        /// <summary>
        /// Adds one more source of marks beside <see cref="MarkerFor"/>, so several mods can mark the townsfolk without overwriting each other. Asked
        /// like MarkerFor. When sources disagree about a person, ready to hand in wins over an offer, and an offer over in progress.
        /// </summary>
        public static void AddMarkSource(Func<string, int> source) => NpcMarks.Add(source);

        /// <summary>Takes a source added with <see cref="AddMarkSource"/> away again.</summary>
        public static void RemoveMarkSource(Func<string, int> source) => NpcMarks.Remove(source);

        // ---- the NPC table, on the server ----------------------------------------------------------------------------------------------

        /// <summary>Every town NPC of this world's NPC table, even one whose zone has never been generated. Empty on a client and in a world without the table.</summary>
        public static IReadOnlyList<NpcRef> All()
        {
            var list = new List<NpcRef>();
            NpcTable t = NpcTable.Current;
            if (t == null) return list;
            foreach (NpcDef d in t.Npcs) list.Add(Of(d));
            return list;
        }

        /// <summary>The table's entry for an id (server).</summary>
        public static bool TryGet(string id, out NpcRef npc)
        {
            npc = null;
            NpcTable t = NpcTable.Current;
            if (t == null || string.IsNullOrEmpty(id)) return false;
            if (t.ById.TryGetValue(id, out NpcDef d)) { npc = Of(d); return true; }
            return false;
        }

        /// <summary>The live ZDO of an NPC by id, on the server (found by a scan, cached for a few seconds); false when it has not been seeded yet or is gone.</summary>
        public static bool TryGetZdo(string id, out ZDO zdo) => NpcSeeder.TryFindZdo(id, out zdo);

        /// <summary>Where an NPC stands now: its live ZDO's position when it has one, else its post in the table. The server's way to measure a "reach".</summary>
        public static bool TryGetPosition(string id, out Vector3 position)
        {
            position = Vector3.zero;
            if (TryGetZdo(id, out ZDO z)) { position = z.GetPosition(); return true; }
            if (TryGet(id, out NpcRef n)) { position = n.Position; return true; }
            return false;
        }

        // ---- the NPCs around the local player ----------------------------------------------------------------------------------------

        /// <summary>The town NPCs this client has instantiated within <paramref name="range"/> metres of a point, nearest first.</summary>
        public static List<NpcRef> Near(Vector3 point, float range)
        {
            var list = new List<(float, NpcRef)>();
            foreach (PeonsNpc n in PeonsNpc.Live)
            {
                if (n == null) continue;
                float d = Vector3.Distance(n.transform.position, point);
                if (d <= range) list.Add((d, n.AsRef()));
            }
            list.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            var res = new List<NpcRef>(list.Count);
            foreach (var (_, r) in list) res.Add(r);
            return res;
        }

        // ---- internals ----------------------------------------------------------------------------------------------------------------------------

        // world positions: the same heights the seeder puts them at
        private static NpcRef Of(NpcDef d) => new NpcRef(d.Id, d.Role, d.Town, d.Name, d.Title, d.Female, ZDOID.None, new Vector3(d.X, NpcSeeder.PostY(d), d.Z));

        internal static void RaiseInteracted(NpcRef npc, bool alt)
        {
            Action<NpcRef, bool> handlers = Interacted;
            if (handlers == null) return;
            foreach (Delegate d in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<NpcRef, bool>)d)(npc, alt);
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogWarning($"[npcs] a PeonsNpcs.Interacted handler threw: {e.Message}");
                }
            }
        }

        // the other mod's handler, guarded
        private static bool External(NpcRef npc, bool alt)
        {
            try
            {
                return InteractHandler != null && InteractHandler(npc, alt);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"[npcs] PeonsNpcs.InteractHandler threw: {e.Message}");
                return false;
            }
        }

        private static string ExternalVerb(NpcRef npc)
        {
            try
            {
                return UseVerb?.Invoke(npc);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"[npcs] PeonsNpcs.UseVerb threw: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Whether something took the interaction: on a shopkeeper the alternate use key opens the store first; then a quest mod's door (QuestLink);
        /// then the other mod's handler; then the store on the plain use key. False: the NPC says its own line.
        /// </summary>
        internal static bool Handled(NpcRef npc, bool alt)
        {
            if (alt && PeonsWiring.TryOpenShop(npc)) return true;
            if (QuestLink.Talk(npc.Id)) return true;        // a quest mod's door (QuestLink): asked before another mod's handler, after the shop's own key
            if (External(npc, alt)) return true;
            return !alt && PeonsWiring.TryOpenShop(npc);
        }

        // 9L: "Trade" in the player's language, from the mod's own lookup (PeonsLocalization.cs), so it reads right even if the game's dictionary
        // could not be given the mod's words. Another mod's verb is shown as that mod gave it.
        internal static string Verb(NpcRef npc) => QuestLink.UseVerb(npc.Id) ?? ExternalVerb(npc) ?? (PeonsWiring.Shop(npc) ? PeonsText.L("pp_hover_trade") : null);

        internal static string Extra(NpcRef npc)
        {
            string extra;
            try
            {
                extra = HoverExtra?.Invoke(npc);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"[npcs] PeonsNpcs.HoverExtra threw: {e.Message}");
                extra = null;
            }
            // a quest mod's line comes first (QuestLink; it is already in the player's language)
            string quest = QuestLink.HoverLine(npc.Id);
            if (!string.IsNullOrEmpty(quest)) extra = string.IsNullOrEmpty(extra) ? quest : quest + "\n" + extra;
            // another mod, or a quest, has the use key on a shopkeeper: the store is on the alternate use key
            if (PeonsWiring.Shop(npc) && (QuestLink.UseVerb(npc.Id) != null || ExternalVerb(npc) != null))
            {
                string trade = "[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] " + PeonsText.L("pp_hover_trade");
                extra = string.IsNullOrEmpty(extra) ? trade : extra + "\n" + trade;
            }
            return extra;
        }
    }
}
