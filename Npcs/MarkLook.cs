using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE RUNE MARK'S LOOK (the owner's approved final look, 2026-12-13, from the game's own pictures; art/marks/PICKS.md): what a marked person
    // carries. The design is the owner's pick of art round 4, take B (2026-12-13):
    //   - at the feet, a ring of runes of light (twelve glyphs, the mark's symbol at the four quarters, a thin circle round them) on a faint dark
    //     band, over a soft pool of light, turning slowly against the twirl;
    //   - round the body, the twirl (MarkTwirl): two heads dropping ribbons of glow with runes strung along them.
    //   - rising motes and a light from the ring below that lights the person (MarkRise; the owner's pick of the redo, 2026-12-13).
    // The colour says which mark it is (gold an offer, green ready to hand in, pale grey in progress) and so does the symbol, so the meaning
    // never rests on colour alone. Everything is made in code at first use from the studio's own runes (MarkRuneTexture, MarkRuneMaterial):
    // no bundle, no shader of our own (the one light is MarkRise's). Materials are shared per kind; a change of kind swaps them and allocates nothing.
    internal static class MarkLook
    {
        // How bright the added light is BY NIGHT; by day every one is multiplied by MarkRules.LightGain (1.4 at noon). TortalPortal learnt
        // that additive light climbs fast (its own default is 0.35, and 1.0 "blows out against snow and daylight").
        // TUNED 2026-12-13 FROM THE GAME'S OWN FRAMES (client runs 20261213-144003 and -150910, phase B: the three states at several gains,
        // by day and by night, on a paved patch and in grass), not from the Blender plates the first guesses came from:
        //   runes 0.80  kept. Crisp by night; at 1.25 x they begin to bleed and at 1.5 x the gold burns where a ribbon crosses itself.
        //               By day they were thin, which the day gain answers.
        //   glow  0.42  kept: the small beads between the runes.
        //   ring  1.55  was 0.85. At the first value the ring was a hair line with runes one had to look for; at twice that it is bold and
        //               its runes read from eye height and from above; at three times it smears by night.
        //   pool  0.65  was 0.32, where switching it off changed no picture. At twice that it is a soft glow inside the ring; at three
        //               times it is a filled disc by night.
        internal const float RingBright = 1.55f, RuneBright = 0.80f, GlowBright = 0.42f, PoolBright = 0.65f;
        /// <summary>How dark the band under the ring is (0 to 1): 0.60, APPROVED by the owner on the final-look page (2026-12-13, card "band",
        /// from the game's own pictures at 0.42, 0.60 and 0.80 on stone and snow). The ring and the pool are NOT taken out of the game's soft-particle
        /// fade (MarkRuneMaterial.FlatInvFade): their brightness was tuned with it, so they are brighter seen from far and low than from near and above.</summary>
        internal const float BandDark = 0.60f;

        /// <summary>How bright the rising motes are by night (MarkRise). A first value, for the owner's redo page.</summary>
        internal const float MoteBright = 0.70f;

        /// <summary>What every tint is multiplied by now: 1 by night, MarkRules.DayBoost at noon.</summary>
        internal static float Gain { get; private set; } = 1f;
        private static readonly System.Collections.Generic.List<Material> s_tinted = new System.Collections.Generic.List<Material>();
        private static readonly System.Collections.Generic.List<Color> s_tints = new System.Collections.Generic.List<Color>();

        private static Mesh s_ringQuad, s_poolQuad;
        private static Texture2D s_atlas, s_soft, s_band;
        private static readonly Texture2D[] s_ringTex = new Texture2D[MarkRules.Kinds + 1], s_symbolTex = new Texture2D[MarkRules.Kinds + 1];
        private static readonly Material[] s_ringMat = new Material[MarkRules.Kinds + 1], s_poolMat = new Material[MarkRules.Kinds + 1], s_glowMat = new Material[MarkRules.Kinds + 1],
                                           s_runeMat = new Material[MarkRules.Kinds + 1], s_symbolMat = new Material[MarkRules.Kinds + 1];
        private static Material s_bandMat;
        private static readonly Material[] s_moteMat = new Material[MarkRules.Kinds + 1];
        internal static Material MoteMaterial(int kind) => s_moteMat[kind];
        private static bool s_ready, s_failed;

        /// <summary>Gold an offer, green ready to hand in, pale grey in progress (the owner: "gold for an offer, green for a hand-in, grey for in progress").</summary>
        internal static Color Colour(int kind) =>
            kind == MarkRules.Offer ? new Color(0.98f, 0.74f, 0.18f) : kind == MarkRules.Ready ? new Color(0.30f, 0.90f, 0.52f) : new Color(0.78f, 0.82f, 0.88f);

        /// <summary>In progress is the quiet one: dimmer.</summary>
        internal static float Quiet(int kind) => kind == MarkRules.InProgress ? 0.6f : 1f;

        /// <summary>Ready runs about half again as fast; in progress lazes.</summary>
        internal static float Pace(int kind) => kind == MarkRules.Ready ? 1.45f : kind == MarkRules.InProgress ? 0.70f : 1f;

        internal static Material GlowMaterial(int kind) => s_glowMat[kind];
        internal static Material RuneMaterial(int kind) => s_runeMat[kind];
        internal static Material SymbolMaterial(int kind) => s_symbolMat[kind];

        internal static bool Ready()
        {
            if (s_ready) return true;
            if (s_failed) return false;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) { s_failed = true; return false; }
            s_atlas = MarkRuneTexture.GenerateRuneAtlas(Color.white);
            s_soft = MarkRuneTexture.GenerateSoftTrail(Color.white);
            s_band = MarkRuneTexture.GenerateBand();
            for (int kind = 1; kind <= MarkRules.Kinds; kind++)
            {
                Color c = Colour(kind);
                float q = Quiet(kind);
                s_ringTex[kind] = MarkRuneTexture.GenerateRing(kind);
                s_symbolTex[kind] = MarkRuneTexture.GenerateSymbol(Color.white, kind);
                s_ringMat[kind] = MarkRuneMaterial.GetOrCreateRuneMaterial(s_ringTex[kind], Tint(c, RingBright * q));
                s_poolMat[kind] = MarkRuneMaterial.GetOrCreateRuneMaterial(s_soft, Tint(c, PoolBright * q));
                s_glowMat[kind] = MarkRuneMaterial.GetOrCreateRuneMaterial(s_soft, Tint(c, GlowBright));
                s_runeMat[kind] = MarkRuneMaterial.GetOrCreateRuneMaterial(s_atlas, Tint(c, RuneBright));
                s_symbolMat[kind] = MarkRuneMaterial.GetOrCreateRuneMaterial(s_symbolTex[kind], Tint(c, RuneBright));
                // the motes' own material (not the twirl's glow: its soft-particle fade is changed below, and a twin tint would share the cache)
                s_moteMat[kind] = MarkRuneMaterial.GetOrCreateRuneMaterial(s_soft, Tint(c, MoteBright * q));
                if (s_ringMat[kind] == null || s_poolMat[kind] == null || s_glowMat[kind] == null || s_runeMat[kind] == null || s_symbolMat[kind] == null
                    || s_moteMat[kind] == null) { s_failed = true; return false; }
                // the motes rise from the ground past the body: their soft-particle fade is kept short, or a mote in front of the body would
                // fade by how near the body is behind it (MarkRuneMaterial.FlatInvFade says why the fade exists)
                if (s_moteMat[kind].HasProperty("_InvFade")) s_moteMat[kind].SetFloat("_InvFade", 3f);
                foreach (Material m in new[] { s_ringMat[kind], s_poolMat[kind], s_glowMat[kind], s_runeMat[kind], s_symbolMat[kind], s_moteMat[kind] })
                {
                    if (s_tinted.Contains(m)) continue;
                    s_tinted.Add(m);
                    s_tints.Add(m.HasProperty("_TintColor") ? m.GetColor("_TintColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
                }
            }
            s_bandMat = MarkRuneMaterial.CreateBlendedMaterial(s_band, "PeonsPeasants_MarkBand");     // null where the game has no such shader: no band
            Gain = 1f;
            s_ringQuad = Flat(MarkRuneTexture.RingHalfMetres, "PeonsPeasants_MarkRingQuad");
            s_poolQuad = Flat(1.05f, "PeonsPeasants_MarkPoolQuad");
            s_ready = true;
            return true;
        }

        private static Color Tint(Color c, float bright) => new Color(c.r * bright, c.g * bright, c.b * bright, 1f);

        /// <summary>The day's light changed: every glowing material's tint is its own night value times the gain. Called with each asking
        /// (twice a second); it writes only when the gain has moved by a fiftieth, so it costs a comparison at all other times.</summary>
        internal static void Light(float gain)
        {
            if (!s_ready || Mathf.Abs(gain - Gain) < 0.02f) return;
            Gain = gain;
            for (int i = 0; i < s_tinted.Count; i++)
            {
                Color c = s_tints[i];
                MarkRuneMaterial.SetTint(s_tinted[i], new Color(c.r * gain, c.g * gain, c.b * gain, c.a));
            }
        }

        // a square lying flat (x-z, facing up), `half` metres from its middle to its edge
        private static Mesh Flat(float half, string name)
        {
            var m = new Mesh { name = name };
            m.vertices = new[] { new Vector3(-half, 0f, -half), new Vector3(-half, 0f, half), new Vector3(half, 0f, half), new Vector3(half, 0f, -half) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };     // a particle shader multiplies by the vertex colour (the Valkyrie's lesson)
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>One rune mark: the band, the pool and the ring (which turns) under one root, and the twirl beside them.</summary>
        internal static void Build(NpcMarks.Mark mark, float startAngle)
        {
            Transform root = mark.Transform;
            mark.Band = Layer(root, "Band", s_ringQuad, -0.004f);
            mark.Band.sharedMaterial = s_bandMat;
            mark.Band.enabled = s_bandMat != null;
            mark.Pool = Layer(root, "Pool", s_poolQuad, 0f);
            mark.Renderer = Layer(root, "Ring", s_ringQuad, 0.004f);
            mark.Ring = mark.Renderer.transform;
            mark.Twirl = new MarkTwirl(root, startAngle);
            mark.Rise = new MarkRise(root);
        }

        private static MeshRenderer Layer(Transform root, string name, Mesh mesh, float lift)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, lift, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            return MarkVisuals.Plain(go.AddComponent<MeshRenderer>());
        }

        internal static void Apply(NpcMarks.Mark mark, int kind)
        {
            mark.Renderer.sharedMaterial = s_ringMat[kind];
            mark.Pool.sharedMaterial = s_poolMat[kind];
            mark.Twirl.SetKind(kind);
            mark.Rise.SetKind(kind);
        }
    }
}
