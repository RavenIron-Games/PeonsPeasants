using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace PeonsPeasants.Npcs
{
    // THE BUNDLE BODIES: the real town bodies (made with Meshy, rigged and baked in Unity), carried in peonspeasants-bodies.bundle, which is EMBEDDED in
    // the DLL. Here, on each client:
    // - the bundle is opened once from the DLL's resource stream and never unloaded (an unload takes the mesh out from under every body; the stream stays
    //   open as long as the bundle); a body's prefab and maps are loaded the first time an NPC wears it. BodyChoice (Npcs/Rules) says which body: the
    //   key's base look, or for half the NPCs of six keys the alternate, chosen stably from the NPC's id;
    // - a body is the whole rigged prefab, instantiated as the NPC's LAST child (the donor's Animator stays first), turned to face the NPC's forward as
    //   measured from its own bones (FacingTurn; plus "Body Turn") and lifted so its lowest POSED vertex is on the ground (BakeMesh: a skinned mesh's
    //   bind-pose box lies about its up axis); once its idle clip has posed it, its soles are put on the ground again and its feet are planted each frame
    //   after the clips (MeshyBody.LateUpdate);
    // - it is dressed in a COPY of the donor's own material (Valheim's character shader, lit as the game lights it; Unity's Standard from a bundle is lit
    //   only by direct light) with our albedo and normal in it, the donor's other maps and glow cleared, and its metal and gloss held at cloth's;
    // - the donor's renderers and LOD groups are switched off, never destroyed, and again every 2 s (the game's visual code can turn them back on);
    // - MeshyBody plays the clips through its own PlayableGraph: where it stands at its post its work loop (sweeping, hammering, ringing a bell), idle
    //   elsewhere, its own walk when it moves.
    // - EVERY BODY IS A HUMANOID: Unity's Humanoid mapping of the rig's 24 bones, its own clips "<id>.Walk" and "<id>.Work", and the shared clips "h.<Name>"
    //   ("h.Idle", "h.Talk" ...) that every body plays through its own Humanoid rig (Clip(asset, name)).
    // - TOOLS: a body that plays its work loop at its post holds its trade's tool in its right hand while it does (NpcProp, PropChoice): the game's own
    //   item model where there is one, else our own small model from the bundle's props (PropPrefab, PropMaterial).
    // The bundle's asset contract: bodies are prefabs named by body id, maps "<id>_albedo" / "<id>_normal", props "prop_<name>" (with "prop_<name>_albedo").
    // Asset paths inside the bundle do not matter: everything is found by file name. Body ids without a bundle body keep their placeholder (NpcBodies).
    internal sealed class MeshyBodies : INpcBodyProvider
    {
        /// <summary>The body bundle's name as an embedded resource of this DLL (PeonsPeasants.csproj).</summary>
        internal const string BundleResource = "peonspeasants-bodies.bundle";
        internal const string ChildName = "PeonsBody";

        // The shared clips' prefix in the bundle: Humanoid clips every body plays through its own Humanoid rig. A body's own clips are "<asset>.Walk" and
        // "<asset>.Work".
        private const string SharedPrefix = "h.";

        private static bool s_tried;
        private static AssetBundle s_bundle;
        // the resource stream the bundle is read from: kept open for as long as the bundle is (never: the bundle is never unloaded)
        private static Stream s_stream;
        // the bodies the bundle holds (by FBX name); a prefab and its maps are loaded the first time a body is worn, not all at once
        private static readonly HashSet<string> s_available = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, GameObject> s_prefabs = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, bool> s_humanoid = new Dictionary<string, bool>();
        private static readonly Dictionary<string, Texture2D> s_textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, AnimationClip> s_clips = new Dictionary<string, AnimationClip>();
        private static readonly Dictionary<string, Material> s_materials = new Dictionary<string, Material>();
        // our own tool models in the bundle (prop_<name>): "saw", "broom", "bell" ...; their prefabs are loaded the first time a tool is held
        private static readonly HashSet<string> s_props = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, GameObject> s_propPrefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> s_worn = new Dictionary<string, int>();

        /// <summary>A clip by its full name in the bundle ("commoner_m.Work", "h.Idle"), or null.</summary>
        internal static AnimationClip Clip(string name) => name != null && s_clips.TryGetValue(name, out var c) ? c : null;

        /// <summary>
        /// The clip a body plays under a name: its own ("commoner_m.Walk", "commoner_m.Work") first; then, for a Humanoid body, the shared one
        /// ("h.Idle", "h.Talk" ...); a body that is not Humanoid would look for a plain name (the bundle has none). A body never falls back to
        /// another body's Walk: every NPC walks with its own walk and nothing else.
        /// </summary>
        internal static AnimationClip Clip(string asset, string name)
        {
            if (name == null) return null;
            if (asset != null && s_clips.TryGetValue(asset + "." + name, out var own)) return own;
            if (asset != null && s_humanoid.TryGetValue(asset, out bool human) && human)
                return s_clips.TryGetValue(SharedPrefix + name, out var shared) ? shared : null;
            return s_clips.TryGetValue(name, out var plain) ? plain : null;
        }

        // ---- the motions. A Humanoid body can play Valheim's OWN motions instead of the bundle's: the Player's controller (the same one NpcGait mixes into
        // the placeholder bodies) holds Humanoid clips, and a Humanoid clip plays on any Humanoid rig. Used from the game at run time, never copied into
        // our files. pp_npc_motion switches bodies near the player (NpcCommands); Valheim's is the default.
        internal enum MotionSource { Meshy, Valheim }
        // Every body idles, walks and runs with Valheim's own motions by default; the work loops stay the bundle's.
        internal static MotionSource DefaultMotion = MotionSource.Valheim;
        private static Dictionary<string, AnimationClip> s_valheimClips;

        /// <summary>One of the Player controller's own clips by name ("IdleTweaked", "Walk New", "Run New"), or null.</summary>
        internal static AnimationClip ValheimClip(string name)
        {
            if (s_valheimClips == null)
            {
                s_valheimClips = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
                GameObject player = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("Player") : null;
                Animator a = player != null ? player.GetComponentInChildren<Animator>(true) : null;
                if (a != null && a.runtimeAnimatorController != null)
                    foreach (AnimationClip c in a.runtimeAnimatorController.animationClips)
                        if (c != null && !s_valheimClips.ContainsKey(c.name)) s_valheimClips[c.name] = c;
                Plugin.Log.LogInfo($"[npcs] Valheim's own motions for the bodies: {s_valheimClips.Count} clips in the Player's controller");
            }
            return name != null && s_valheimClips.TryGetValue(name, out var clip) ? clip : null;
        }

        /// <summary>Whether the bundle holds this body.</summary>
        internal static bool Has(string asset) => Load() && s_available.Contains(asset);

        /// <summary>One line for the logs: how many NPCs wear each body on this client so far.</summary>
        internal static string Summary() => s_worn.Count == 0 ? "no Meshy bodies worn yet" : string.Join(", ", s_worn.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key} {k.Value}"));

        public bool Handles(string bodyId) => BodyChoice.Handles(bodyId);

        public bool Attach(NpcBodyHost host)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !PeonsConfig.NpcMeshyBodies.Value) return false;
            if (!BodyChoice.Handles(host.BodyId) || !Load()) return false;
            // the key's base look, or the alternate for the half of the NPCs its id picks (stable: the same NPC wears the same body on every client)
            string npcId = host.Id;
            string asset = BodyChoice.Choose(host.BodyId, npcId, s_available.Contains);
            GameObject prefab = asset != null ? Prefab(asset) : null;
            if (prefab == null) return false;
            Transform root = host.Root;
            Transform had = root.Find(ChildName);
            if (had != null)
            {
                if (had.GetComponent<MeshyBody>() != null) return true;
                UnityEngine.Object.Destroy(had.gameObject);
            }
            GameObject go = UnityEngine.Object.Instantiate(prefab);
            go.name = ChildName;
            go.transform.SetParent(root, false);   // the prefab's own scales (an armature's 0.01) are right: never "fixed"
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            float turn = FacingTurn(root, go, asset) + PeonsConfig.NpcBodyTurn.Value;
            go.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            go.layer = root.gameObject.layer;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.gameObject.layer;
            int stray = Dress(go, asset, root);
            float lift = MeasureLift(root, go);
            go.transform.localPosition = new Vector3(0f, lift, 0f);
            host.HideDonor(go.transform);
            var body = go.AddComponent<MeshyBody>();
            body.Bind(host, asset);
            s_worn[asset] = (s_worn.TryGetValue(asset, out int n) ? n : 0) + 1;
            if (PeonsConfig.NpcDiagnostics.Value && (n == 0 || s_attached % 25 == 24))
                Plugin.Log.LogInfo($"[npcs] Meshy body {asset} on {root.name} ({host.BodyId}, {(string.IsNullOrEmpty(npcId) ? "no id" : npcId)}): lifted {lift:0.###} m, turned {turn:0} deg, " +
                                   $"{stray} stray renderer(s) off, {body.ClipsBound} clip(s) bound ({(IsHumanoid(asset) ? "Humanoid" : "Generic")}); worn so far: {Summary()}");
            s_attached++;
            return true;
        }

        internal static bool IsHumanoid(string asset) => asset != null && s_humanoid.TryGetValue(asset, out bool h) && h;

        // a body's prefab, loaded the first time it is worn (null when the bundle lacks it: logged once)
        private static GameObject Prefab(string asset)
        {
            if (s_prefabs.TryGetValue(asset, out GameObject have)) return have;
            GameObject go = s_available.Contains(asset) ? s_bundle.LoadAsset<GameObject>(asset) : null;
            if (go == null) Plugin.Log.LogWarning($"[npcs] {BundleResource} has no body '{asset}'");
            s_prefabs[asset] = go;
            if (go != null)
            {
                Animator animator = go.GetComponentInChildren<Animator>(true);
                s_humanoid[asset] = animator != null && animator.isHuman;
            }
            return go;
        }

        // an albedo or normal map of the bundle, loaded when a body is first dressed (null when there is none)
        private static Texture2D Tex(string name)
        {
            if (s_textures.TryGetValue(name, out Texture2D have)) return have;
            Texture2D t = s_bundle != null ? s_bundle.LoadAsset<Texture2D>(name) : null;
            s_textures[name] = t;
            return t;
        }

        private static int s_attached;
        private static readonly HashSet<string> s_facingLogged = new HashSet<string>();

        // The turn (degrees about the NPC's up) that makes a body face its NPC's forward, measured from the body's BIND pose (the pose its mesh
        // was skinned in, from the mesh's bindposes): its right runs from the left hip to the right (or shoulder to shoulder), its forward is
        // right x up, checked against the head's front bone where the rig has one. Measured, not assumed: one export faces backwards and the
        // next forwards. And never from the bones as the prefab holds them: that is a frame of a clip, with the hips some degrees off the head,
        // and the body would walk crabwise.
        private static float FacingTurn(Transform root, GameObject go, string asset)
        {
            SkinnedMeshRenderer smr = go.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r != null && r.sharedMesh != null && r.bones != null && r.bones.Length > 0 && r.sharedMesh.bindposes.Length == r.bones.Length)
                .OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault();
            if (smr == null)
            {
                if (s_facingLogged.Add(asset)) Plugin.Log.LogWarning($"[npcs] Meshy body {asset}: no skinned mesh with a bind pose, so its facing is not measured (Body Turn alone)");
                return 0f;
            }
            Transform[] bones = smr.bones;
            Matrix4x4[] binds = smr.sharedMesh.bindposes;
            // a bone's place in the bind pose, in the NPC's space
            Vector3? Bound(string name)
            {
                int i = Array.FindIndex(bones, b => b != null && b.name == name);
                if (i < 0) return null;
                return root.InverseTransformPoint(smr.transform.TransformPoint(binds[i].inverse.MultiplyPoint3x4(Vector3.zero)));
            }
            Vector3? left = Bound("LeftUpLeg") ?? Bound("LeftArm"), right = Bound("RightUpLeg") ?? Bound("RightArm");
            if (left == null || right == null)
            {
                if (s_facingLogged.Add(asset)) Plugin.Log.LogWarning($"[npcs] Meshy body {asset}: no left and right hip or shoulder bones, so its facing is not measured (Body Turn alone)");
                return 0f;
            }
            Vector3 forward = Vector3.Cross(right.Value - left.Value, Vector3.up);
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-8f) return 0f;
            forward.Normalize();
            Vector3? head = Bound("Head"), front = Bound("headfront");
            string check = "";
            if (head != null && front != null)
            {
                Vector3 face = front.Value - head.Value;
                face.y = 0f;
                if (face.sqrMagnitude > 1e-8f)
                {
                    float agree = Vector3.Dot(face.normalized, forward);
                    check = $"; the head's front agrees {agree:0.00}";
                    if (agree < -0.5f) forward = -forward;   // the hips say one way and the face the other: the face wins
                }
            }
            float turn = -Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            if (s_facingLogged.Add(asset)) Plugin.Log.LogInfo($"[npcs] Meshy body {asset}: faces {(-turn):0} deg from its NPC's forward in its bind pose, so it is turned {turn:0} deg{check}");
            return turn;
        }

        private static bool Load()
        {
            if (s_bundle != null) return true;
            if (s_tried) return false;
            s_tried = true;
            try
            {
                Stream stream = typeof(Plugin).Assembly.GetManifestResourceStream(BundleResource);
                if (stream == null)
                {
                    Plugin.Log.LogInfo($"[npcs] this build carries no {BundleResource}: the placeholder bodies stay");
                    return false;
                }
                s_bundle = AssetBundle.LoadFromStream(stream);
                if (s_bundle == null)
                {
                    stream.Dispose();
                    Plugin.Log.LogError($"[npcs] the embedded {BundleResource} could not be opened: the placeholder bodies stay");
                    return false;
                }
                s_stream = stream;   // the bundle reads from it for as long as it is loaded, which is for good
                // the bodies in it are the FBXes (a body's id is its file's name, wherever it lies in the bundle); its clips are loaded now (small),
                // its prefabs and maps when worn
                foreach (string name in s_bundle.GetAllAssetNames())
                {
                    if (!name.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                    string id = Path.GetFileNameWithoutExtension(name);
                    // a tool's model is "prop_<name>" ("prop_saw"); everything else is a body
                    if (id.StartsWith("prop_", StringComparison.OrdinalIgnoreCase)) s_props.Add(id.Substring(5));
                    else s_available.Add(id);
                }
                foreach (var c in s_bundle.LoadAllAssets<AnimationClip>())
                    if (c != null && !c.name.StartsWith("__preview", StringComparison.Ordinal)) s_clips[c.name] = c;
                int shared = s_clips.Keys.Count(k => k.StartsWith(SharedPrefix, StringComparison.Ordinal));
                Plugin.Log.LogInfo($"[npcs] {BundleResource}: {s_available.Count} body(ies) ({string.Join(", ", s_available.OrderBy(k => k, StringComparer.Ordinal))}), " +
                                   $"{s_clips.Count} clip(s) of which {shared} shared, {s_props.Count} tool model(s) ({string.Join(", ", s_props.OrderBy(k => k, StringComparer.Ordinal))})");
                return s_available.Count > 0;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[npcs] {BundleResource}: {e}");
                return false;
            }
        }

        // The donor's own maps are authored on ITS UVs (they would print its detail on our mesh); its glow is a colour gated by a mask, and
        // without the mask it lights the whole body (a body comes out a glowing silhouette).
        private static readonly string[] DonorMapsToClear = { "_BumpMap", "_SkinBumpMap", "_MetallicGlossMap", "_EmissionMap", "_ChestTex", "_LegsTex", "_MaskTex" };
        private static readonly string[] DonorGlow = { "_EmissionColor", "_EmissiveColor", "_GlowColor" };
        private const float ClothGloss = 0.12f;

        /// <summary>One of our own tool models ("saw", "broom" ...), loaded the first time a tool is held; null when the bundle lacks it.</summary>
        internal static GameObject PropPrefab(string own)
        {
            if (own == null || !Load()) return null;
            if (s_propPrefabs.TryGetValue(own, out GameObject have)) return have;
            GameObject go = s_props.Contains(own) ? s_bundle.LoadAsset<GameObject>("prop_" + own) : null;
            s_propPrefabs[own] = go;
            return go;
        }

        private const float PropGloss = 0.12f;

        /// <summary>
        /// The material of one of our own tools: a copy of the body's own dressed material (Valheim's character shader, lit as the game lights it, cloth: no metal) with the
        /// tool's colour palette in place of the body's albedo and no normal map; null when the body has no material to copy.
        /// </summary>
        internal static Material PropMaterial(string own, Material body)
        {
            string key = "prop|" + own;
            if (s_materials.TryGetValue(key, out var have) && have != null) return have;
            if (body == null) return null;
            var m = new Material(body) { name = "Peons prop " + own };
            foreach (string p in DonorMapsToClear) if (m.HasProperty(p)) m.SetTexture(p, null);
            Texture2D palette = Tex("prop_" + own + "_albedo");
            if (palette != null)
            {
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", palette); else m.mainTexture = palette;
            }
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            foreach (string p in DonorGlow) if (m.HasProperty(p)) m.SetColor(p, Color.black);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_MetalGloss")) m.SetFloat("_MetalGloss", 0f);
            foreach (string p in new[] { "_Glossiness", "_Smoothness", "_GlossMapScale" })
                if (m.HasProperty(p)) m.SetFloat(p, PropGloss);
            m.DisableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            s_materials[key] = m;
            Plugin.Log.LogInfo($"[npcs] tool {own} dressed in a copy of the body's material (shader {(m.shader != null ? m.shader.name : "?")}), palette {(palette != null ? palette.width + "x" + palette.height : "missing")}");
            return m;
        }

        private static Material MaterialFor(string asset, Transform root, Transform ours)
        {
            Material donor = null;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r == null || r.transform.IsChildOf(ours)) continue;
                if (r.sharedMaterial != null) { donor = r.sharedMaterial; break; }
            }
            return Dressed(asset, donor);
        }

        private static readonly HashSet<string> s_dumped = new HashSet<string>(), s_dressedDumped = new HashSet<string>();

        // every property of a material, for the log (which scalar makes a body shiny)
        private static string Dump(Material m)
        {
            var sb = new System.Text.StringBuilder();
            Shader sh = m.shader;
            for (int i = 0; i < sh.GetPropertyCount(); i++)
            {
                string n = sh.GetPropertyName(i);
                switch (sh.GetPropertyType(i))
                {
                    case ShaderPropertyType.Float: case ShaderPropertyType.Range: sb.Append($"{n}={m.GetFloat(n):0.###} "); break;
                    case ShaderPropertyType.Color: sb.Append($"{n}={m.GetColor(n)} "); break;
                    case ShaderPropertyType.Vector: sb.Append($"{n}={m.GetVector(n)} "); break;
                    case ShaderPropertyType.Texture: { Texture t = m.GetTexture(n); sb.Append($"{n}={(t != null ? t.name : "-")} "); break; }
                }
            }
            return sb.ToString().TrimEnd();
        }

        // mean luminance, the share of texels above 0.8 and the brightest one of a texture, as the screen would show it (a blit to a small sRGB target):
        // the diagnostics compare a body's albedo with its donor's own
        private static string AlbedoStats(Texture t)
        {
            if (t == null) return "none";
            RenderTexture rt = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Texture2D read = null;
            try
            {
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                read = new Texture2D(256, 256, TextureFormat.RGB24, false);
                read.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                Color32[] px = read.GetPixels32();
                double sum = 0;
                int hi = 0;
                float max = 0f;
                foreach (Color32 c in px)
                {
                    float l = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
                    sum += l;
                    if (l > 0.8f) hi++;
                    if (l > max) max = l;
                }
                return $"mean luminance {sum / px.Length:0.000}, {100.0 * hi / px.Length:0}% above 0.80, brightest {max:0.00}";
            }
            catch (Exception e) { return "not measured: " + e.Message; }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                if (read != null) UnityEngine.Object.Destroy(read);
            }
        }

        // cached per asset and donor shader
        private static Material Dressed(string asset, Material donor)
        {
            string key = asset + "|" + (donor != null && donor.shader != null ? donor.shader.name : "");
            if (s_materials.TryGetValue(key, out var m) && m != null) return m;
            if (donor == null) return null;
            m = new Material(donor) { name = "Peons body " + asset };
            if (PeonsConfig.NpcDiagnostics.Value && s_dumped.Add(donor.name)) Plugin.Log.LogInfo($"[npcs] donor material '{donor.name}' ({donor.shader.name}) as made: {Dump(donor)}");
            foreach (string p in DonorMapsToClear) if (m.HasProperty(p)) m.SetTexture(p, null);
            Texture2D albedo = Tex(asset + "_albedo");
            if (albedo != null)
            {
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", albedo); else m.mainTexture = albedo;
            }
            Texture2D normal = Tex(asset + "_normal");
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                m.EnableKeyword("_NORMALMAP");
            }
            foreach (string p in DonorGlow) if (m.HasProperty(p)) m.SetColor(p, Color.black);
            // CLOTH, NOT METAL. Custom/Creature's metal is the scalar _Metallic (with _MetalColor and _MetalGloss) and its smoothness _Glossiness, used whether
            // or not a metal map is bound: Hildir's body carries _Metallic 1 and _MetalGloss 0.83 for her jewellery, and without her metal map to mask it every
            // woman would come out as chrome. A townsperson is skin and cloth, so whatever donor it is dressed from its metal goes to 0 and its gloss is held
            // at a cloth's.
            if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") > 0f) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_MetalGloss")) m.SetFloat("_MetalGloss", 0f);
            foreach (string p in new[] { "_Glossiness", "_Smoothness", "_GlossMapScale" })
                if (m.HasProperty(p) && m.GetFloat(p) > ClothGloss) m.SetFloat(p, ClothGloss);
            m.DisableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            s_materials[key] = m;
            Plugin.Log.LogInfo($"[npcs] body {asset} dressed in a copy of the donor's material '{donor.name}' (shader {(donor.shader != null ? donor.shader.name : "?")}), " +
                               $"albedo {(albedo != null ? albedo.width + "x" + albedo.height : "missing")}, normal {(normal != null ? "yes" : "no")}");
            if (PeonsConfig.NpcDiagnostics.Value && s_dressedDumped.Add(asset))
                Plugin.Log.LogInfo($"[npcs] body {asset}'s material as dressed: {Dump(m)}; its albedo: {AlbedoStats(albedo)}; the donor's own '{(donor.mainTexture != null ? donor.mainTexture.name : "-")}': {AlbedoStats(donor.mainTexture)}");
            return m;
        }

        // Our skinned renderers get the dressed material; anything else in the prefab (leftover source geometry) is switched off.
        private static int Dress(GameObject go, string asset, Transform root) => Dress(go, MaterialFor(asset, root, go.transform));

        private static int Dress(GameObject go, Material dressed)
        {
            int off = 0;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!(r is SkinnedMeshRenderer smr))
                {
                    if (r.enabled) { r.enabled = false; off++; }
                    continue;
                }
                smr.updateWhenOffscreen = true;    // Unity culls by the bind-pose box, which is wrong on these assets
                smr.shadowCastingMode = ShadowCastingMode.On;
                smr.receiveShadows = true;
                if (dressed != null)
                {
                    var mats = smr.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = dressed;
                    smr.sharedMaterials = mats;
                }
            }
            return off;
        }

        // How far to lift the body so its lowest POSED vertex sits on the NPC's origin (BakeMesh; refused past 3 m: a broken bake)
        private static float MeasureLift(Transform parent, GameObject go)
        {
            float lowest = Lowest(parent, go, out bool any);
            if (!any) return 0f;
            float lift = -lowest;
            if (Mathf.Abs(lift) > 3f)
            {
                Plugin.Log.LogWarning($"[npcs] a body wants a {lift:0.###} m lift: a broken bake, so it stands at 0");
                return 0f;
            }
            return lift;
        }

        // The height of a body's lowest posed vertex in its parent's space, from every baked vertex. Never the baked mesh's own box: it is
        // not the pose's (the box can put the idle soles centimetres away from the vertices)
        internal static float Lowest(Transform parent, GameObject go, out bool any)
        {
            any = false;
            float lowest = 0f;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                var baked = new Mesh();
                try
                {
                    smr.BakeMesh(baked);
                    Matrix4x4 toParent = parent.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                    foreach (Vector3 v in baked.vertices)
                    {
                        float y = toParent.MultiplyPoint3x4(v).y;
                        if (!any || y < lowest) { lowest = y; any = true; }
                    }
                }
                catch (Exception e) { Plugin.Log.LogWarning($"[npcs] BakeMesh failed on {smr.name}: {e.Message}"); }
                finally { UnityEngine.Object.Destroy(baked); }
            }
            return lowest;
        }
    }


    // Plays one bundle body's clips: its idle, its walk and run from the body's own displacement, its work loop at its post.
    internal sealed class MeshyBody : MonoBehaviour
    {
        private enum Slot { Idle, Walk, Run, Work, Count }
        private const float Blend = 0.15f, RehideSeconds = 2f;

        private Animator _animator;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _players = new AnimationClipPlayable[(int)Slot.Count];
        private readonly bool[] _have = new bool[(int)Slot.Count];
        private readonly float[] _weights = new float[(int)Slot.Count];
        private readonly float[] _lengths = new float[(int)Slot.Count];
        private readonly string[] _clipNames = new string[(int)Slot.Count];
        private NpcBodyHost _host;
        private Vector3 _last;
        private bool _hasLast;
        private float _speed, _rehide;
        private int _throws;
        // the post: a body stands to its work within PostRadius of the home the server wrote into its ZDO, else of the place it first woke; elsewhere it idles
        private const float PostRadius = 3f;
        private Vector3 _wokeAt;
        private ZNetView _nview;
        private float _postCheckAt;
        private bool _atPost = true;

        // the feet: the first frame the idle clip poses the body puts its soles on the NPC's origin, and from then on each frame, after the clips, the body
        // is moved so its feet stay on the ground
        private const float PlantSeconds = 0.06f, PlantReach = 0.35f;
        private static readonly HashSet<string> s_plantLogged = new HashSet<string>();
        private static readonly string[] FootBones = { "LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase" };
        private readonly List<Transform> _feet = new List<Transform>();

        // Each foot, for the stance and the IK. A rig need not be symmetric (one shin or foot bone longer than the other), so in the walk one foot can stand
        // higher than the other through its stance: planting the body on its lowest foot bone would leave it floating on every other step. Each frame after
        // the clips: a foot is planted while it moves back under the body with little vertical speed (both, standing); the body goes down until the highest
        // planted sole is on the ground under it (a ray per foot, so slopes too); a foot then below its ground is lifted onto it by bending its knee (two-bone
        // IK; the foot keeps its turn)
        private sealed class Leg
        {
            public Transform Hip, Knee, Ankle, Toe;
            public Vector3 Last;         // the toe in the body's own space last frame
            public bool HasLast, Planted;
            public float Above;          // the lower of its ankle and toe bones over its own sole, in the idle pose (each foot its own)
        }
        private Leg _left, _right;
        private SkinnedMeshRenderer[] _skins;
        private static readonly int GroundMask = LayerMask.GetMask("terrain", "static_solid", "Default", "Default_small", "piece");
        // The bundle's walk: its planted foot moves back under the body at 0.77 m/s on the reference rig, so the walk plays at the body's speed over that,
        // and a planted foot stays where it was put
        private const float WalkStride = 0.77f;
        // the walk is the same motion on every rig, scaled to it: the stride follows the legs. The reference rig's hips stand 1.05 m up; a body's are
        // measured where its idle pose is first measured (MeasureFeetCore)
        private const float ReferenceHipsHeight = 1.05f;
        private float _strideScale = 1f;
        private string _asset;
        // the work at its post follows its trade, not its look (WorkChoice): the loop, and the body whose "Work" clip plays it
        private string _workLoop, _workAsset;
        private static readonly HashSet<string> s_workLogged = new HashSet<string>(StringComparer.Ordinal);
        private float _footAboveSoles, _standLift;
        private bool _measured, _planted;
        private int _age;
        // the tool a working NPC holds while its loop plays (NpcProp; PropChoice says which, if any)
        private NpcProp _prop;
        private bool _propTried, _labFrozen;

        internal int ClipsBound { get; private set; }

        // where this body's idle, walk and run come from (a Humanoid body only)
        private MeshyBodies.MotionSource _motion = MeshyBodies.DefaultMotion;
        internal MeshyBodies.MotionSource Motion => _motion;
        // Valheim's "Walk New" is authored for about 2 m/s at the Player's size (NpcGait: played at half speed for 1 m/s)
        private const float ValheimWalkMps = 2f, ValheimRunMps = 6f;
        private bool ValheimMotion => _motion == MeshyBodies.MotionSource.Valheim && MeshyBodies.IsHumanoid(_asset);

        /// <summary>Switches where the idle, walk and run come from, and rebuilds the graph (the feet are measured again in the new idle pose).
        /// False when the body cannot (a body that is not Humanoid asked for Valheim's motions).</summary>
        internal bool SetMotion(MeshyBodies.MotionSource source)
        {
            if (source == MeshyBodies.MotionSource.Valheim && !MeshyBodies.IsHumanoid(_asset)) return false;
            if (source == _motion) return true;
            _motion = source;
            try
            {
                if (_graph.IsValid()) _graph.Destroy();
                for (int i = 0; i < (int)Slot.Count; i++) { _have[i] = false; _weights[i] = 0f; _lengths[i] = 0f; _clipNames[i] = null; }
                ClipsBound = 0;
                _measured = false; _planted = false; _age = 0;
                BuildGraph();
            }
            catch (Exception e) { Complain("switching its motions", e); }
            return true;
        }

        internal void Bind(NpcBodyHost host, string asset)
        {
            _host = host;
            _asset = asset;
            string role = host != null ? host.Role : null;
            _workLoop = WorkChoice.LoopFor(role, asset);
            _workAsset = WorkChoice.ClipAsset(role, asset, a => MeshyBodies.Clip(a + ".Work") != null);
            if (_workAsset != asset && s_workLogged.Add(role + "|" + asset))
                Plugin.Log.LogInfo($"[npcs] {role} in the {asset} look works by its trade: '{_workLoop}', {_workAsset}'s clip, " +
                                   $"{(PropChoice.ForLoop(_workLoop) != null ? "holding the " + PropChoice.ForLoop(_workLoop).Name : "no tool")}");
            _rehide = RehideSeconds;
            _wokeAt = transform.position;
            _nview = transform.parent != null ? transform.parent.GetComponent<ZNetView>() : null;
            try { BuildGraph(); }
            catch (Exception e) { Complain("building the animation graph", e); }
        }

        private void BuildGraph()
        {
            _animator = GetComponentInChildren<Animator>(true);
            if (_animator == null) _animator = gameObject.AddComponent<Animator>();
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // until the feet are measured in the idle pose (LateUpdate), then culled
            _animator.logWarnings = false;
            _graph = PlayableGraph.Create("PeonsPeasants.MeshyBody");
            _mixer = AnimationMixerPlayable.Create(_graph, (int)Slot.Count);
            var output = AnimationPlayableOutput.Create(_graph, "body", _animator);
            output.SetSourcePlayable(_mixer);
            for (int i = 0; i < (int)Slot.Count; i++)
            {
                AnimationClip clip = Pick((Slot)i);
                if (clip == null) continue;
                _players[i] = AnimationClipPlayable.Create(_graph, clip);
                _players[i].SetApplyFootIK(false);
                _graph.Connect(_players[i], 0, _mixer, i);
                _have[i] = true;
                _lengths[i] = Mathf.Max(clip.length, 0.1f);
                _clipNames[i] = clip.name;
                ClipsBound++;
                // the standing loops start each body at its own moment and pace, so thirty shopkeepers do not sweep in step
                if (i == (int)Slot.Work || i == (int)Slot.Idle)
                {
                    _players[i].SetTime(UnityEngine.Random.value * _lengths[i]);
                    _players[i].SetSpeed(0.92f + UnityEngine.Random.value * 0.16f);
                }
            }
            _weights[(int)Slot.Idle] = 1f;
            Apply();
            _graph.Play();
        }

        private AnimationClip Pick(Slot s)
        {
            if (ValheimMotion)
            {
                // Valheim's set: the Player's own idle, walk and run; the work loop stays the bundle's
                AnimationClip own = s == Slot.Idle ? MeshyBodies.ValheimClip("IdleTweaked") : s == Slot.Walk ? MeshyBodies.ValheimClip("Walk New")
                                  : s == Slot.Run ? MeshyBodies.ValheimClip("Run New") : null;
                if (own != null) return own;
            }
            switch (s)
            {
                case Slot.Idle: return MeshyBodies.Clip(_asset, "Idle") ?? MeshyBodies.Clip(_asset, "IdleSway");
                // every body walks with its own walk ("<id>.Walk") and nothing else; a body without one stands in its idle when it moves rather than take another's
                case Slot.Walk: return MeshyBodies.Clip(_asset, "Walk");
                // where it stands at its post: its work loop (sweeping, hammering, ringing a bell)
                case Slot.Work: return MeshyBodies.Clip(_workAsset ?? _asset, "Work");
                case Slot.Run: return MeshyBodies.Clip(_asset, "Run");
                default: return null;
            }
        }

        // Whether its NPC stands at its post (read twice a second): within PostRadius of the home the server wrote into its ZDO (NpcKeys.RoamHome), else of
        // the place it first woke. Anyone far from the post (a wanderer resting in the street) idles.
        private bool AtPost()
        {
            if (Time.time < _postCheckAt) return _atPost;
            _postCheckAt = Time.time + 0.5f;
            try
            {
                Transform root = transform.parent;
                if (root == null) return _atPost = true;
                Vector3 home = _wokeAt;
                if (_nview != null && _nview.IsValid()) home = _nview.GetZDO().GetVec3(NpcKeys.RoamHome, _wokeAt);
                _atPost = Utils.DistanceXZ(home, root.position) <= PostRadius;
            }
            catch (Exception e) { _atPost = true; Complain("finding its post", e); }
            return _atPost;
        }

        /// <summary>The body's asset ("commoner_m_b"), for the logs.</summary>
        internal string Asset => _asset;

        /// <summary>What it is doing now, for the logs: the clips with weight ("Work 0.98"), its speed and whether it stands at its post.</summary>
        internal string State()
        {
            var on = new List<string>();
            for (int i = 0; i < (int)Slot.Count; i++)
                if (_have[i] && _weights[i] > 0.02f) on.Add($"{(Slot)i} {_weights[i]:0.00}");
            return $"{(on.Count > 0 ? string.Join(", ", on) : "nothing")}; motions {_motion}; speed {_speed:0.00} m/s; {(_atPost ? "at its post" : "away from its post")}; stride scale {_strideScale:0.00}; {ClipsBound} clip(s): " +
                   string.Join(" ", Enumerate()) + (_prop != null ? $"; tool {_prop.State}, {_prop.Drawn} renderer(s) drawn" : "") + (_labFrozen ? "; held at one moment" : "");
        }

        private IEnumerable<string> Enumerate() => Enumerable.Range(0, (int)Slot.Count).Where(i => _have[i]).Select(i => $"{(Slot)i}={_clipNames[i]}");

        /// <summary>The tool it holds (null: none).</summary>
        internal NpcProp Prop => _prop;

        /// <summary>TUNING ONLY: holds the work loop at one moment, 0..1 of its length, so that a row of NPCs holding different grips can be compared pose for pose.</summary>
        internal void LabFreeze(float t01)
        {
            if (!_have[(int)Slot.Work]) return;
            _labFrozen = true;
            _players[(int)Slot.Work].SetTime(Mathf.Clamp01(t01) * _lengths[(int)Slot.Work]);
            _players[(int)Slot.Work].SetSpeed(0.0);
        }

        private void Update()
        {
            try
            {
                float dt = Mathf.Min(Time.deltaTime, 0.25f);
                Vector3 now = transform.position;
                if (_hasLast && dt > 0.0001f)
                {
                    Vector3 moved = now - _last;
                    moved.y = 0f;
                    _speed = Mathf.Lerp(_speed, moved.magnitude / dt, 1f - Mathf.Exp(-dt / 0.15f));
                }
                _last = now;
                _hasLast = true;

                // still: at its post its work loop, else its idle; moving: its own walk (its run when it is fast)
                Slot loco = _speed < 0.15f ? (_have[(int)Slot.Work] && AtPost() ? Slot.Work : Slot.Idle) : (_speed < 3.2f || !_have[(int)Slot.Run]) ? Slot.Walk : Slot.Run;
                if (!_have[(int)loco] || !_measured) loco = Slot.Idle;   // the feet are measured in the IDLE pose (LateUpdate, three frames in): nothing else plays before that
                bool vm = ValheimMotion;
                if (_have[(int)Slot.Walk]) _players[(int)Slot.Walk].SetSpeed(Mathf.Clamp(_speed / ((vm ? ValheimWalkMps : WalkStride) * _strideScale), 0.5f, 2.4f));
                if (_have[(int)Slot.Run]) _players[(int)Slot.Run].SetSpeed(Mathf.Clamp(_speed / (vm ? ValheimRunMps * _strideScale : 5f), 0.6f, 1.5f));
                float step = 1f - Mathf.Exp(-dt / (Blend * 0.5f));
                for (int i = 0; i < (int)Slot.Count; i++)
                    _weights[i] = Mathf.Lerp(_weights[i], i == (int)loco ? 1f : 0f, step);
                Apply();
                // its tool is in the hand while its work loop plays, and away otherwise (the walk, the idle)
                if (_prop != null)
                {
                    try { _prop.Tick(dt, _weights[(int)Slot.Work] > 0.5f); }
                    catch (Exception e) { _prop = null; Complain("moving the tool", e); }
                }

                _rehide -= dt;
                if (_rehide <= 0f && _host != null)
                {
                    _rehide = RehideSeconds;
                    _host.HideDonor(transform);
                }
            }
            catch (Exception e) { Complain("ticking", e); }
        }

        private void LateUpdate()
        {
            if (!_measured)
            {
                if (++_age >= 3) MeasureFeet();   // two frames in, the idle clip has surely posed it
                return;
            }
            if (!Visible()) return;
            float dt = Mathf.Min(Time.deltaTime, 0.25f);
            if (dt <= 0f) return;
            if (_planted) PlantFeet(dt);
            // a two-handed tool (the broom) follows both hands as they are after the feet
            if (_prop != null)
            {
                try { _prop.Follow(); }
                catch (Exception e) { _prop = null; Complain("moving the tool with both hands", e); }
            }
        }

        private void PlantFeet(float dt)
        {
            try
            {
                Transform root = transform.parent;
                if (_left == null || _right == null)
                {
                    // no legs to work with: the body on its lowest foot bone
                    float soles = LowestFoot() - _footAboveSoles;
                    if (Mathf.Abs(soles) < 0.002f) return;
                    Vector3 q = transform.localPosition;
                    q.y = Mathf.Clamp(q.y - soles * (1f - Mathf.Exp(-dt / PlantSeconds)), _standLift - PlantReach, _standLift + PlantReach);
                    transform.localPosition = q;
                    return;
                }
                // 1. which feet stand: moving back under the body (or still), not rising or falling fast
                Stance(_left, dt);
                Stance(_right, dt);
                // 2. the body down (or up) until the highest planted sole is on its ground
                float need = float.NegativeInfinity;
                foreach (Leg leg in new[] { _left, _right })
                    if (leg.Planted) need = Mathf.Max(need, Sole(leg, root) - Ground(leg, root));
                if (!float.IsNegativeInfinity(need) && Mathf.Abs(need) > 0.002f)
                {
                    Vector3 p = transform.localPosition;
                    p.y = Mathf.Clamp(p.y - need * (1f - Mathf.Exp(-dt / PlantSeconds)), _standLift - PlantReach, _standLift + PlantReach);
                    transform.localPosition = p;
                }
                // 3. a foot under its ground comes up onto it
                foreach (Leg leg in new[] { _left, _right })
                {
                    float under = Ground(leg, root) - Sole(leg, root);
                    if (under > 0.003f) Raise(leg, under * root.lossyScale.y);
                }
            }
            catch (Exception e) { _planted = false; Complain("planting the feet", e); }
        }

        private bool Visible()
        {
            if (_skins == null) _skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in _skins) if (r != null && r.isVisible) return true;
            return false;
        }

        private void Stance(Leg leg, float dt)
        {
            Vector3 now = transform.InverseTransformPoint(leg.Toe.position);   // the body's own space: the lift does not count as motion
            if (leg.HasLast)
            {
                Vector3 v = transform.localRotation * ((now - leg.Last) / dt);   // in the NPC's axes (+z its forward)
                leg.Planted = v.z < 0.15f && Mathf.Abs(v.y) < 0.3f;
            }
            leg.Last = now;
            leg.HasLast = true;
        }

        // a foot's sole over the NPC's origin: its lower bone, less the height the feet stood over the soles in the idle pose
        private static float Sole(Leg leg, Transform root) =>
            Mathf.Min(root.InverseTransformPoint(leg.Ankle.position).y, root.InverseTransformPoint(leg.Toe.position).y) - leg.Above;

        // the ground under a foot over the NPC's origin (the origin's own level where no ray lands, and never more than 0.3 m off it)
        private static float Ground(Leg leg, Transform root)
        {
            Vector3 at = leg.Toe.position;
            if (!Physics.Raycast(at + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.4f, GroundMask, QueryTriggerInteraction.Ignore)) return 0f;
            return Mathf.Clamp(root.InverseTransformPoint(hit.point).y, -0.3f, 0.3f);
        }

        // lifts the ankle by d metres (world) by bending the knee and swinging the thigh; the foot keeps its turn in the world
        private static void Raise(Leg leg, float d)
        {
            Vector3 h = leg.Hip.position, k = leg.Knee.position, a = leg.Ankle.position;
            Vector3 target = a + Vector3.up * d;
            float la = (k - h).magnitude, lb = (a - k).magnitude;
            if (la < 1e-4f || lb < 1e-4f) return;
            float lt = Mathf.Clamp((target - h).magnitude, Mathf.Abs(la - lb) + 1e-4f, la + lb - 1e-4f);
            Quaternion foot = leg.Ankle.rotation;
            Vector3 axis = Vector3.Cross(h - k, a - k);
            if (axis.sqrMagnitude > 1e-12f)
            {
                float cur = Vector3.Angle(h - k, a - k);
                float want = Mathf.Acos(Mathf.Clamp((la * la + lb * lb - lt * lt) / (2f * la * lb), -1f, 1f)) * Mathf.Rad2Deg;
                leg.Knee.rotation = Quaternion.AngleAxis(want - cur, axis.normalized) * leg.Knee.rotation;
            }
            leg.Hip.rotation = Quaternion.FromToRotation(leg.Ankle.position - h, target - h) * leg.Hip.rotation;
            leg.Ankle.rotation = foot;
        }

        // the first frame after the idle clip posed the body: soles on the ground, and how high the feet stand over them; then the tool goes in its hand
        private void MeasureFeet()
        {
            try { MeasureFeetCore(); }
            catch (Exception e) { _planted = false; Complain("measuring the feet", e); }
            if (transform.parent == null || _propTried) return;
            // its tool (hidden until its loop plays at its post)
            _propTried = true;
            PropSpec spec = _workLoop != null ? PropChoice.ForLoop(_workLoop) : PropChoice.For(_asset);
            if (spec == null) return;
            try { _prop = NpcProp.Attach(transform.parent, gameObject, _asset, _host != null ? _host.Id : null, spec); }
            catch (Exception e) { _prop = null; Complain("putting the tool in its hand", e); }
        }

        private void MeasureFeetCore()
        {
            _measured = true;
            if (_animator != null) _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            Transform root = transform.parent;
            if (root == null) return;
            float soles = MeshyBodies.Lowest(root, gameObject, out bool any);
            if (!any) return;
            float restLift = transform.localPosition.y;
            if (Mathf.Abs(soles) > 1f)
            {
                if (s_plantLogged.Add(_asset ?? "?")) Plugin.Log.LogWarning($"[npcs] body {_asset}: its idle pose puts the soles {soles:0.###} m off the ground, so its feet are left as they are");
                return;
            }
            Vector3 p = transform.localPosition;
            p.y -= soles;
            transform.localPosition = p;
            _standLift = p.y;
            // the walk's stride follows the legs: the hips' height over the soles against the reference rig's
            Transform hips = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Hips");
            if (hips != null)
            {
                float hipsHeight = root.InverseTransformPoint(hips.position).y;
                if (hipsHeight > 0.4f && hipsHeight < 2f) _strideScale = Mathf.Clamp(hipsHeight / ReferenceHipsHeight, 0.7f, 1.25f);
            }
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (Array.IndexOf(FootBones, t.name) >= 0) _feet.Add(t);
            if (_feet.Count > 0)
            {
                _footAboveSoles = LowestFoot();
                _planted = true;
                _left = MakeLeg("Left");
                _right = MakeLeg("Right");
                if (_left != null && _right != null) MeasureSoles(root);
            }
            if (s_plantLogged.Add(_asset ?? "?"))
                Plugin.Log.LogInfo($"[npcs] body {_asset}: its idle pose stood the soles {soles:0.###} m above the ground on the rest pose's lift of {restLift:0.###} m, " +
                                   $"so it stands {_standLift:0.###} m up; " + (_planted ? $"its feet are planted each frame on {_feet.Count} foot bone(s), the lowest {_footAboveSoles:0.###} m over the soles; " +
                                                                                        (_left != null && _right != null ? "both legs found for the stance and the knee IK" : "NOT both legs (no IK)")
                                                                                      : "no foot bones, so it stays at that height"));
        }

        // each foot's sole in the idle pose: the lowest baked vertices near the ground, each given to the nearer foot (one offset for both feet would put
        // the body into the ground when one foot bone sits higher over its sole than the other)
        private void MeasureSoles(Transform root)
        {
            float lowL = float.MaxValue, lowR = float.MaxValue;
            Vector3 l = root.InverseTransformPoint((_left.Ankle.position + _left.Toe.position) * 0.5f), r = root.InverseTransformPoint((_right.Ankle.position + _right.Toe.position) * 0.5f);
            var baked = new Mesh();
            try
            {
                foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                    smr.BakeMesh(baked);
                    Matrix4x4 m = root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                    foreach (Vector3 v0 in baked.vertices)
                    {
                        Vector3 v = m.MultiplyPoint3x4(v0);
                        if (v.y > 0.3f) continue;
                        float dl = (v.x - l.x) * (v.x - l.x) + (v.z - l.z) * (v.z - l.z), dr = (v.x - r.x) * (v.x - r.x) + (v.z - r.z) * (v.z - r.z);
                        if (dl <= dr) lowL = Mathf.Min(lowL, v.y);
                        else lowR = Mathf.Min(lowR, v.y);
                    }
                }
            }
            finally { Destroy(baked); }
            float BoneLow(Leg leg) => Mathf.Min(root.InverseTransformPoint(leg.Ankle.position).y, root.InverseTransformPoint(leg.Toe.position).y);
            _left.Above = BoneLow(_left) - (lowL < float.MaxValue ? lowL : 0f);
            _right.Above = BoneLow(_right) - (lowR < float.MaxValue ? lowR : 0f);
            if (s_solesLogged.Add(_asset ?? "?"))
                Plugin.Log.LogInfo($"[npcs] body {_asset}: in the idle pose the left foot's bones stand {_left.Above:0.###} m over its sole (sole at {lowL:0.###}), the right's {_right.Above:0.###} m (sole at {lowR:0.###})");
        }

        private static readonly HashSet<string> s_solesLogged = new HashSet<string>();

        private Leg MakeLeg(string side)
        {
            Transform Find(string name) => GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            var leg = new Leg { Hip = Find(side + "UpLeg"), Knee = Find(side + "Leg"), Ankle = Find(side + "Foot"), Toe = Find(side + "ToeBase") };
            return leg.Hip != null && leg.Knee != null && leg.Ankle != null && leg.Toe != null ? leg : null;
        }

        private float LowestFoot()
        {
            Transform root = transform.parent;
            float lowest = float.MaxValue;
            foreach (var t in _feet)
                if (t != null) lowest = Mathf.Min(lowest, root.InverseTransformPoint(t.position).y);
            return lowest == float.MaxValue ? _footAboveSoles : lowest;
        }

        private void Apply()
        {
            if (!_mixer.IsValid()) return;
            float sum = 0f;
            for (int i = 0; i < (int)Slot.Count; i++) if (_have[i]) sum += _weights[i];
            for (int i = 0; i < (int)Slot.Count; i++)
                if (_have[i]) _mixer.SetInputWeight(i, sum > 0.0001f ? _weights[i] / sum : (i == (int)Slot.Idle ? 1f : 0f));
        }

        private void OnDestroy()
        {
            try { if (_graph.IsValid()) _graph.Destroy(); }
            catch (Exception e) { Complain("destroying the animation graph", e); }
        }

        private void Complain(string what, Exception e)
        {
            if (_throws++ < 3) Plugin.Log.LogError($"[npcs] body: {what} threw: {e}");
        }
    }
}
