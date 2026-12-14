// COPIED for Peons & Peasants 0.1.2 from TortalPortal/VFX/TortalRuneMaterial.cs (2026-12-13; ported there from Wings of the Valkyrie's
// VFX/ValkyrieRuneVFX_Helper.cs). Copied whole: only the namespace, the class name and the three log lines are changed. It is the studio's proven
// way to a glowing additive material with no shader of our own. Change the original, not this copy, and copy again.

// Runtime discovery of a glowing additive particle shader, and material construction on top of it.
//
// PORTED from Wings of the Valkyrie (VFX/ValkyrieRuneVFX_Helper.cs). This is the single most valuable piece to
// reuse: shipping a custom shader into Valheim is what turns custom materials pink, and this file encodes
// which STOCK shaders actually exist and work in Valheim's pipeline, in priority order, with a scoring
// fallback that scans loaded materials if none are present. That knowledge was earned in a shipped mod -
// re-deriving it here would have meant rediscovering the pink-material failure the hard way.

using System.Collections.Generic;
using UnityEngine;


namespace PeonsPeasants.Npcs
{
    internal static class MarkRuneMaterial
    {
        // Cache key: shader instance-ID + texture instance-ID + color hash
        private static readonly Dictionary<long, Material> _materialCache = new Dictionary<long, Material>();
        private static bool _initialized = false;

        private static void Init()
        {
            if (_initialized)
                return;

            _initialized = true;
            Plugin.Log?.LogInfo("[marks] looking for a glowing, additive, unlit particle shader for the rune marks");
        }

        // Compute a cheap 64-bit composite cache key from shader, texture and color.
        private static long MakeCacheKey(Shader shader, Texture2D tex, Color color)
        {
            int sid  = shader != null ? shader.GetInstanceID() : 0;
            int tid  = tex    != null ? tex.GetInstanceID()    : 0;
            int cid  = color.GetHashCode();
            // pack: shader (24 bits) ^ tex (20 bits) ^ color (20 bits) — good enough for our scale
            return ((long)sid << 32) ^ ((long)(uint)tid << 16) ^ (uint)cid;
        }

        /// <summary>
        /// Find the best glowing/additive/unlit particle shader available at runtime,
        /// create a material from it, configure alpha-blended rune rendering, and cache it.
        /// Returns null when no suitable shader is found.
        /// </summary>
        public static Material GetOrCreateRuneMaterial(Texture2D runeTex, Color color)
        {
            Init();

            // ── 1. Find the best particle shader ────────────────────────────
            // Prefer an explicit known-working shader; fall back to runtime scoring.
            Shader best = Shader.Find("Particles/Standard Unlit")
                       ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended")
                       ?? Shader.Find("Particles/Alpha Blended")
                       ?? Shader.Find("Particles/Additive");

            if (best == null)
            {
                // Runtime scoring: scan existing materials for a high-quality candidate
                float bestScore = float.MinValue;

                foreach (var mat in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (mat == null || mat.shader == null)
                        continue;

                    Shader s = mat.shader;
                    string name = s.name.ToLower();
                    float score = 0f;

                    if (name.Contains("particle"))  score += 3f;
                    if (name.Contains("add"))        score += 3f;
                    if (name.Contains("unlit"))      score += 2f;
                    if (name.Contains("transparent")) score += 1.5f;

                    // Require property for color
                    if (!mat.HasProperty("_Color") && !mat.HasProperty("_TintColor")) continue;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = s;
                    }
                }
            }

            if (best == null)
            {
                Plugin.Log?.LogWarning("[marks] no glowing particle shader was found in this game build: the rune marks are not drawn");
                return null;
            }

            // ── 2. Check cache ────────────────────────────────────────────────
            long key = MakeCacheKey(best, runeTex, color);
            if (_materialCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            // ── 3. Build material ─────────────────────────────────────────────
            Material m = new Material(best);

            // Texture
            if (runeTex != null)
            {
                if (m.HasProperty("_MainTex"))  m.SetTexture("_MainTex", runeTex);
                if (m.HasProperty("_BaseMap"))  m.SetTexture("_BaseMap", runeTex);
                try { m.mainTexture = runeTex; } catch { }
            }

            // Color / emission tint
            SetTint(m, color);

            // ── 4. Additive blending ──────────────────────────────────────────
            // Additive (One, One) gives the classic glowing "ink-on-water" look and
            // avoids opaque squares around each rune on dark backgrounds.
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_ZWrite",   0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;

            // ── 5. Cache and return ───────────────────────────────────────────
            _materialCache[key] = m;

            if (PeonsConfig.NpcDiagnostics.Value) Plugin.Log?.LogInfo($"[marks] a glowing additive material was made from the shader '{best.name}'");
            return m;
        }

        /// <summary>Writes a glowing material's tint, through whichever of the three properties its shader has.</summary>
        internal static void SetTint(Material m, Color color)
        {
            if (m.HasProperty("_Color"))
                m.SetColor("_Color", color);
            if (m.HasProperty("_TintColor"))
                m.SetColor("_TintColor", color);
            if (m.HasProperty("_EmissionColor"))
                m.SetColor("_EmissionColor", color * 3f);
        }

        private static Shader _blended;
        private static bool _blendedLooked;

        /// <summary>
        /// A plain see-through material (unlit, alpha blended, depth tested) that shows a picture as it is: for the dark band under the ring. Null when the game holds no such shader.
        /// NOT Unity's "Sprites/Default": on a plain mesh it drew nothing in the game (the first real frames, 2026-12-13, client run
        /// 20261213-150910: the band was in the scene under every ring and in no picture). In Unity 6 that shader takes its colour and its
        /// flip from values only a SpriteRenderer hands over. So the band uses the sibling of the shader the runes already glow with,
        /// "Legacy Shaders/Particles/Alpha Blended": found among the game's loaded materials, as the additive one is (Shader.Find does not
        /// see shaders that ship in a bundle: libs-Tools RENDERING-AND-VEGETATION-SHADER-FACTS section 3).
        /// IT MUST NOT FADE AS A SOFT PARTICLE (client run 20261213-171136, lines F11 and F12: with this shader at its defaults the band
        /// darkened 0 of 72 points on the screen and the placeholder changed 9 of 72). The game runs with soft particles on, compiled into
        /// every particle shader (the same sheet, sections 1 and 13), and this shader multiplies its alpha by _InvFade x the distance, along
        /// the line of sight, to whatever lies behind the pixel. A picture lying MarkRules.Lift (0.04 m) over the ground has 0.04 m behind
        /// it seen from above: at the default _InvFade of 1 that leaves a twenty-fifth of its alpha. FlatInvFade makes the fade complete
        /// within a centimetre, so a flat picture is drawn whole and only softens where a boot or a blade of grass cuts through it.
        /// </summary>
        internal const float FlatInvFade = 100f;

        internal static Material CreateBlendedMaterial(Texture2D picture, string name)
        {
            if (!_blendedLooked)
            {
                _blendedLooked = true;
                const string wanted = "Legacy Shaders/Particles/Alpha Blended";
                _blended = Shader.Find(wanted);
                if (_blended == null)
                {
                    foreach (var mat in Resources.FindObjectsOfTypeAll<Material>())
                    {
                        if (mat == null || mat.shader == null || mat.shader.name != wanted) continue;
                        _blended = mat.shader;
                        break;
                    }
                }
                if (_blended == null) Plugin.Log?.LogInfo("[marks] no plain see-through shader ('" + wanted + "') in this game build: the ring's dark band is left out");
            }
            if (_blended == null) return null;
            var m = new Material(_blended) { name = name, mainTexture = picture, renderQueue = 2999 };   // just before the glowing layers
            // this shader doubles its tint (2 x tint x picture): a tint of one half leaves the picture as it is
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            if (m.HasProperty("_InvFade")) m.SetFloat("_InvFade", FlatInvFade);
            return m;
        }

        /// <summary>Clear the material cache (e.g. on config reload or preset change).</summary>
        public static void ClearCache()
        {
            _materialCache.Clear();
            _initialized = false;
            _blendedLooked = false;
            _blended = null;
        }
    }
}
