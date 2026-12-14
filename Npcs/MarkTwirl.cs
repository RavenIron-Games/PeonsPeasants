using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE TWIRL ROUND A MARKED PERSON (round 4, take B, picked by the owner on 2026-12-13: "two ribbons, taller and faster"): two heads chase each
    // other round the person, ankle to head, and each DROPS its trail where it passes: a ribbon of soft glow with runes strung along it, the
    // mark's own symbol now and then among them. Nothing is launched; everything fades in and out where it was dropped.
    //
    // BUILT THE WAY TORTALPORTAL BUILDS ITS TWIRL (TortalPortal/VFX/TortalPortalRuneVFX.cs, layer 5: BuildTrailSystem, FadeInOut, Atlas, EmitAt,
    // copied here and renamed; that mod took the trail from Wings of the Valkyrie's wingtips): stock ParticleSystems with their own emission OFF,
    // fed by hand (Emit(1) each time a head has moved far enough), so the ribbon cannot gap at a low frame rate or clump when a head slows.
    // The numbers are the picked take's (art/blender/mark_takes5.py, take 23): heads 0.47 m out, 2.8 radians a second, weaving between 0.20 and
    // 1.65 m on the portal's own slow sine, a glow blob every 0.10 m and a rune every 0.20 m. Ready runs about half again as fast; in progress
    // runs slower and dimmer.
    //
    // WHAT IT COSTS: three small particle systems for a marked person (glow, runes, the symbol), about 26 glow and 26 rune particles alive at
    // once with two heads; no light, no shader of our own, nothing sent or saved. NpcMarks gives the twirl only to the marked people nearest
    // the player and takes one head away beyond 15 m; everyone else in range keeps the ring alone.
    internal sealed class MarkTwirl
    {
        internal const float Radius = 0.47f, Low = 0.20f, High = 1.65f, Omega = 2.8f;
        internal const float GlowStep = 0.10f, RuneStep = 0.20f;
        internal const int Heads = 2;
        private const int SymbolEvery = 6;        // one drop in six is the mark's own symbol
        private const float Wrap = Mathf.PI * 10f;

        private readonly Transform _holder;
        private readonly ParticleSystem _glow, _runes, _symbols;
        private readonly Vector3[] _lastGlow = new Vector3[Heads], _lastRune = new Vector3[Heads];
        private readonly bool[] _primed = new bool[Heads];
        private float _angle;
        private int _drops, _kind;

        internal int Alive => _glow.particleCount + _runes.particleCount + _symbols.particleCount;

        internal MarkTwirl(Transform parent, float startAngle)
        {
            var holder = new GameObject("Twirl");
            holder.transform.SetParent(parent, false);
            _holder = holder.transform;
            _angle = startAngle;
            _glow = BuildTrailSystem("Glow", 0.10f, 0.16f, 0.7f, 1.1f, 48, false);
            _runes = BuildTrailSystem("Runes", 0.12f, 0.19f, 1.5f, 2.3f, 48, true);
            _symbols = BuildTrailSystem("Symbols", 0.15f, 0.19f, 1.5f, 2.3f, 12, false);
        }

        /// <summary>The mark it shows: its colour (in a few shades, as the portal's veil is many-toned), its symbol, and how bright.</summary>
        internal void SetKind(int kind)
        {
            if (kind == _kind) return;
            _kind = kind;
            Color c = MarkLook.Colour(kind);
            float quiet = MarkLook.Quiet(kind);
            Paint(_glow, MarkLook.GlowMaterial(kind), c * (0.80f * quiet), c * quiet);
            Paint(_runes, MarkLook.RuneMaterial(kind), c * (0.86f * quiet), Color.Lerp(c, Color.white, 0.12f) * quiet);
            Paint(_symbols, MarkLook.SymbolMaterial(kind), c * quiet, Color.Lerp(c, Color.white, 0.12f) * quiet);
            _glow.Clear(); _runes.Clear(); _symbols.Clear();
            for (int k = 0; k < Heads; k++) _primed[k] = false;
        }

        private static void Paint(ParticleSystem ps, Material m, Color a, Color b)
        {
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
            ParticleSystem.MainModule main = ps.main;
            a.a = 1f; b.a = 1f;
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        }

        /// <summary>
        /// One frame: the heads run on and drop what they have earned. <paramref name="heads"/> is how many run now (2 near the player, 1 beyond
        /// 15 m, 0 when this person is past the cap: then nothing new is dropped and what hangs there fades by itself).
        /// </summary>
        internal void Step(float dt, int heads)
        {
            _holder.rotation = Quaternion.identity;          // the ring leans with the ground; the twirl stands upright, as its person does
            _angle += dt * Omega * MarkLook.Pace(_kind);
            if (_angle > Wrap) _angle -= Wrap;        // ten turns of pi: where both the circle and the slow wave come round again
            for (int k = 0; k < Heads; k++)
            {
                if (k >= heads) { _primed[k] = false; continue; }
                float a = _angle + k * Mathf.PI;
                var head = new Vector3(Mathf.Cos(a) * Radius, Height(a, k), Mathf.Sin(a) * Radius);
                if (!_primed[k])
                {
                    // wake fresh: a head must not draw a chord across the gap it slept through (the portal's own rule)
                    _primed[k] = true;
                    _lastGlow[k] = head;
                    _lastRune[k] = head;
                    continue;
                }
                if ((head - _lastGlow[k]).sqrMagnitude > GlowStep * GlowStep)
                {
                    EmitAt(_glow, head, 0f, false);
                    _lastGlow[k] = head;
                }
                if ((head - _lastRune[k]).sqrMagnitude > RuneStep * RuneStep)
                {
                    if (++_drops % SymbolEvery == 0) EmitAt(_symbols, head, Random.Range(-0.3f, 0.3f), true);
                    else EmitAt(_runes, head, 0f, false);
                    _lastRune[k] = head;
                }
            }
        }

        // the head's slow vertical wander (the portal's sin(angle x 0.6)), each head on its own part of the wave
        private static float Height(float angle, int k)
        {
            float mid = (Low + High) * 0.5f, amp = (High - Low) * 0.5f;
            return mid + amp * Mathf.Sin(angle * 0.6f + k * 2.1f);
        }

        internal void Stop()
        {
            _glow.Clear(); _runes.Clear(); _symbols.Clear();
            for (int k = 0; k < Heads; k++) _primed[k] = false;
        }

        // ---- TortalPortal's trail builder, as it is there ------------------------------------------------------------------------------------

        private ParticleSystem BuildTrailSystem(string name, float sizeMin, float sizeMax, float lifeMin, float lifeMax, int maxParticles, bool runes)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_holder, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startSpeed = 0f; // dropped, not launched - the trail is the head's path
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.maxParticles = maxParticles;
            // Local, so the ribbon belongs to its person and goes where they go.
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;      // Mark Size scales the whole mark
            if (runes) main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = false; // manual Emit only
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;

            FadeInOut(ps);
            if (runes) Atlas(ps);

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static void EmitAt(ParticleSystem ps, Vector3 localPos, float turn, bool turned)
        {
            var ep = new ParticleSystem.EmitParams
            {
                position = localPos,          // interpreted in the system's own (Local) simulation space
                applyShapeToPosition = false
            };
            if (turned) ep.rotation = turn * Mathf.Rad2Deg;     // the symbol stands nearly upright; the runes keep their own random turn
            ps.Emit(ep, 1);
        }

        private static void FadeInOut(ParticleSystem ps)
        {
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f),
                        new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        // Point the system at the 4x4 rune atlas and freeze each particle on a RANDOM tile: sixteen different glyphs at once, not an animation.
        private static void Atlas(ParticleSystem ps)
        {
            ParticleSystem.TextureSheetAnimationModule t = ps.textureSheetAnimation;
            t.enabled = true;
            t.numTilesX = 4;
            t.numTilesY = 4;
            t.animation = ParticleSystemAnimationType.WholeSheet;
            t.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            t.startFrame = new ParticleSystem.MinMaxCurve(0f, 16f);
            t.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        }
    }
}
