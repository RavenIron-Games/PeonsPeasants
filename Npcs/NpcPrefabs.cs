using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE NPC PREFABS, registered with the game on every machine in a ZNetScene.Awake postfix. Two prefabs cover every town NPC; what differs from one
    // NPC to the next (id, name, role, body, post) lives in its ZDO keys (NpcKeys), written when it is seeded.
    //
    //   PeonsPeasants_Stander / PeonsPeasants_StanderFemale: a clone of Haldor's body or Hildir's (the placeholder bodies), stripped of what a vendor
    //     does (its shop, its terrain-only snap to the ground) and given PeonsNpc. No Character, no AI, no rigidbody: it cannot be hit, cannot fall and
    //     cannot get lost, and costs one skinned mesh and one animator. NpcStroll walks it about its post (a shopkeeper about its shop, a hireling about
    //     the town) as the NPC file's ranges say; the body's walk is NpcGait's, or the bundle body's own (MeshyBodies).
    //
    // Bodies and materials: nothing in this file puts a donor's material on a mesh of ours. Every placeholder keeps its own meshes and its own
    // materials; a bundle body is dressed in a copy of the donor's own material (MeshyBodies).
    internal static class NpcPrefabs
    {
        private static GameObject _box, _driver;
        private static readonly Dictionary<string, GameObject> Built = new Dictionary<string, GameObject>();
        private static readonly string[] Names = { NpcKeys.Stander, NpcKeys.StanderFemale };
        private static bool _described;

        [HarmonyPatch(typeof(ZNetScene), "Awake")]
        internal static class RegisterPatch
        {
            private static void Postfix(ZNetScene __instance)
            {
                try
                {
                    Register(__instance);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError($"[npcs] could not register the NPC prefabs: {e}");
                }
            }
        }

        // Each world session builds a new ZNetScene, which knows none of ours: they are added again, from the clones made once and kept.
        internal static void Register(ZNetScene zns)
        {
            if (zns == null || zns.m_prefabs.Count == 0) return;
            if (_box == null)
            {
                _box = new GameObject("PeonsPeasants_NpcPrefabs");
                _box.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_box);
            }
            if (_driver == null)
            {
                _driver = new GameObject("PeonsPeasants_NpcDriver");
                UnityEngine.Object.DontDestroyOnLoad(_driver);
                _driver.AddComponent<NpcDriver>();
            }
            var added = new List<string>();
            foreach (string name in Names)
            {
                if (!Built.TryGetValue(name, out GameObject go) || go == null)
                {
                    go = Build(zns, name);
                    if (go == null) continue;
                    Built[name] = go;
                }
                if (!zns.m_prefabs.Contains(go)) zns.m_prefabs.Add(go);
                zns.m_namedPrefabs[name.GetStableHashCode()] = go;
                added.Add(name);
            }
            Plugin.Log.LogInfo($"[npcs] registered {added.Count} of {Names.Length} NPC prefabs: {string.Join(", ", added)}");
            if (!_described && PeonsConfig.NpcDiagnostics.Value)
            {
                _described = true;
                foreach (var kv in Built)
                    Plugin.Log.LogInfo($"[npcs]   {kv.Key}: {string.Join(" ", kv.Value.GetComponents<Component>().Select(c => c.GetType().Name).Distinct())}");
            }
        }

        private static GameObject Build(ZNetScene zns, string name)
        {
            switch (name)
            {
                case NpcKeys.Stander: return BuildStander(zns, name, "Haldor");
                case NpcKeys.StanderFemale: return BuildStander(zns, name, "Hildir");
                default: return null;
            }
        }

        private static void Strip<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
        }

        private static GameObject BuildStander(ZNetScene zns, string name, string donorName)
        {
            GameObject donor = zns.GetPrefab(donorName);
            if (donor == null)
            {
                Plugin.Log.LogWarning($"[npcs] {name}: the body \"{donorName}\" is not in this game, so those NPCs will not appear");
                return null;
            }
            GameObject go = UnityEngine.Object.Instantiate(donor, _box.transform, false);
            go.name = name;
            // what a vendor does that ours must not: open a shop (Trader), and snap to the ground with a ray that sees terrain only (SnapToGround buries
            // an NPC standing on a floor and writes the wrong height into its ZDO)
            Strip<Trader>(go);
            Strip<SnapToGround>(go);
            // a donor that carries a second, inactive copy of its model (Haldor does) could confuse the animator lookup
            for (int i = go.transform.childCount - 1; i >= 0; i--)
            {
                Transform c = go.transform.GetChild(i);
                if (!c.gameObject.activeSelf && c.GetComponentInChildren<Animator>(true) != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            }
            ZNetView nv = go.GetComponent<ZNetView>();
            nv.m_persistent = true;
            nv.m_distant = false;
            nv.m_type = ZDO.ObjectType.Default;
            nv.m_syncInitialScale = false;
            go.AddComponent<PeonsNpc>();
            go.AddComponent<NpcStroll>();    // walks the root about its post when the ZDO carries a roam; a stander without one stands
            return go;
        }
    }
}
