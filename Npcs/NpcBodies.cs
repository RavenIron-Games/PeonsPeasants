using System;
using System.Collections.Generic;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    /// <summary>What a body provider is given for one NPC that just woke up on this client.</summary>
    internal sealed class NpcBodyHost
    {
        /// <summary>The NPC's component (PeonsNpc).</summary>
        internal readonly MonoBehaviour Npc;
        /// <summary>The body id the NPC wants (its PeonsPeasants_Body key): "commoner_f", "smith_m".</summary>
        internal readonly string BodyId;
        internal readonly string Role;

        internal NpcBodyHost(MonoBehaviour npc, string bodyId, string role)
        {
            Npc = npc; BodyId = bodyId; Role = role;
        }

        internal Transform Root => Npc.transform;

        /// <summary>The NPC's own stable id from its ZDO ("harbourtown.jeweler.2"), "" when it has none. A provider that gives an NPC one of several looks chooses by it, so the same NPC wears the same look on every load and every client.</summary>
        internal string Id
        {
            get
            {
                ZNetView nview = Root.GetComponent<ZNetView>();
                return nview != null && nview.IsValid() ? nview.GetZDO().GetString(NpcKeys.Id, "") : "";
            }
        }

        /// <summary>
        /// Hides the donor's own body: its renderers and its LOD groups are disabled, never deactivated or destroyed. Unity's LOD system owns
        /// Renderer.enabled and the game's own visual code can re-enable renderers, so a provider calls this again from time to time; the donor's
        /// animator stays alive. The provider's own body (keep) is left alone.
        /// </summary>
        internal void HideDonor(Transform keep = null)
        {
            foreach (Renderer r in Root.GetComponentsInChildren<Renderer>(true))
                if (keep == null || !r.transform.IsChildOf(keep)) r.enabled = false;
            foreach (LODGroup g in Root.GetComponentsInChildren<LODGroup>(true))
                if (keep == null || !g.transform.IsChildOf(keep)) g.enabled = false;
        }
    }

    /// <summary>A source of NPC bodies: a provider that has a body for an id attaches it and hides the placeholder.</summary>
    internal interface INpcBodyProvider
    {
        bool Handles(string bodyId);
        /// <summary>Puts the body on the NPC (client only). False leaves the placeholder as it is.</summary>
        bool Attach(NpcBodyHost host);
    }

    // THE BODY LAYER. Every town NPC wants a body by id (its PeonsPeasants_Body key, from the NPC file: the kit and the sex, "commoner_f", "smith_m").
    // Without a provider for it the placeholder stays: the stander keeps Haldor's or Hildir's body (NpcPrefabs). The real bodies come from the body
    // bundle carried inside the DLL (MeshyBodies): instantiated as the NPC's last child with its own PlayableGraph, the donor's renderers and LOD
    // groups hidden (NpcBodyHost.HideDonor), and one material per body that is a copy of the donor's own. A provider registers itself here; nothing
    // else in the NPC code changes.
    internal static class NpcBodies
    {
        private static readonly List<INpcBodyProvider> Providers = new List<INpcBodyProvider>();
        private static readonly HashSet<string> Reported = new HashSet<string>();

        internal static void Register(INpcBodyProvider provider)
        {
            if (provider != null && !Providers.Contains(provider)) Providers.Add(provider);
        }

        /// <summary>Called once when an NPC wakes up on a client. Never throws.</summary>
        internal static void Apply(MonoBehaviour npc, string bodyId, string role)
        {
            if (string.IsNullOrEmpty(bodyId)) return;
            try
            {
                var host = new NpcBodyHost(npc, bodyId, role);
                foreach (INpcBodyProvider p in Providers)
                    if (p.Handles(bodyId) && p.Attach(host)) return;
                if (PeonsConfig.NpcDiagnostics.Value && Reported.Add(bodyId))
                    Plugin.Log.LogInfo($"[npcs] no body provider for \"{bodyId}\": the placeholder body stays");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[npcs] body \"{bodyId}\" for {npc.name}: {e.Message}");
            }
        }
    }
}
