using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE GLOW THAT RISES UP A MARKED PERSON AND LIGHTS THEM: motes of light rising off the ring at the feet past the head, and a steady
    // light in the mark's colour standing low at the ring, lighting the person from below ("standing in a glowing circle"). The owner's
    // notes, 2026-12-13: "the glow. it needs to travel up the character like they are selected"; then "the glow needs to cast against their
    // bodies"; then his PICK of way 2, "light from below", from the game's own pictures, built here exactly as shown (art/marks/PICKS.md).
    // The page told him plainly that by day it washes pale clothes and paving out white, and that neighbours catch each other's colour.
    //
    // The light stands on the side of the person this client's camera sees (marks are personal: each client draws its own), 0.55 m out and
    // 0.25 m up. THE COST (libs-Tools RENDERING-AND-VEGETATION-SHADER-FACTS.md section 1: the game renders deferred, where every point light
    // is drawn per pixel on what it reaches; LightLod's own limit, m_lightLimit, is -1, none: Decompiled_1.0.32 LightLod.cs:11, :86): measured
    // +0.165 ms a frame for 3 lights at 1080p (client run 20261213-202737). So it casts no shadow, reaches 3 m, and burns only for the marked
    // people nearest the player (the twirl's eight, MarkRules.TwirlCap); everyone else in range keeps the ring alone.
    internal sealed class MarkRise
    {
        /// <summary>TEST HOOKS ONLY, both true in the mod: the test switches the light (and the motes) off for one frame to read what they
        /// add to the screen (phase M's body check). Nothing in the mod sets them.</summary>
        internal static bool Motes { get; set; } = true;
        internal static bool BodyLight { get; set; } = true;

        internal const float UnderRange = 3.0f, UnderIntensity = 3.0f, LightOut = 0.55f, UnderHeight = 0.25f;

        private readonly Transform _holder;
        private readonly ParticleSystem _motes;
        private readonly Light _under;
        private int _kind;

        internal int Alive => _motes != null ? _motes.particleCount : 0;
        internal bool Lit => _under != null && _under.enabled;

        internal MarkRise(Transform parent)
        {
            var holder = new GameObject("Rise");
            holder.transform.SetParent(parent, false);
            _holder = holder.transform;
            _motes = BuildMotes();
            _under = BuildLight("UnderLight", UnderRange);
            _motes.gameObject.SetActive(false);
        }

        private Light BuildLight(string name, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_holder, false);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.shadows = LightShadows.None;
            l.intensity = 0f;
            l.enabled = false;
            return l;
        }

        private ParticleSystem BuildMotes()
        {
            var go = new GameObject("Motes");
            go.transform.SetParent(_holder, false);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);       // the circle lies flat; the particles' z is up
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startSpeed = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 20f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = MarkRules.RingRadius * 0.86f;
            shape.radiusThickness = 0f;                                        // born on the circle's edge
            ParticleSystem.VelocityOverLifetimeModule v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.Local;
            // all three in the same mode (two constants): Unity refuses a mix ("Particle Velocity curves must all be in the same mode",
            // client run 20261213-200558: the motes then never rose and stayed in the ground's soft-particle fade, unseen)
            v.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            v.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            v.z = new ParticleSystem.MinMaxCurve(0.85f, 1.15f);                // up
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        internal void SetKind(int kind)
        {
            if (kind == _kind) return;
            _kind = kind;
            _motes.GetComponent<ParticleSystemRenderer>().sharedMaterial = MarkLook.MoteMaterial(kind);
            Color c = MarkLook.Colour(kind) * MarkLook.Quiet(kind);
            c.a = 1f;
            _under.color = c;
            ParticleSystem.MainModule main = _motes.main;
            main.startColor = new ParticleSystem.MinMaxGradient(c, Color.Lerp(c, Color.white, 0.25f));
            _motes.Clear();
        }

        /// <summary>One frame. <paramref name="near"/>: this person is among the nearest marked (only they get the motes and the light);
        /// <paramref name="toViewer"/>: from them towards the camera of this client, flat (the light stands on that side, so the body you see is lit).</summary>
        internal void Step(bool near, Vector3 toViewer)
        {
            _holder.rotation = Quaternion.identity;          // upright, whatever the ground's lean
            if (_motes.gameObject.activeSelf != Motes) { _motes.gameObject.SetActive(Motes); if (!Motes) _motes.Clear(); }
            if (Motes) { ParticleSystem.EmissionModule em = _motes.emission; em.enabled = near; }

            bool lit = near && BodyLight;
            if (_under.enabled != lit) _under.enabled = lit;
            if (lit)
            {
                Vector3 front = new Vector3(toViewer.x, 0f, toViewer.z);
                front = front.sqrMagnitude > 1e-4f ? front.normalized : Vector3.forward;
                _under.transform.localPosition = front * LightOut + Vector3.up * UnderHeight;
                _under.intensity = UnderIntensity * MarkLook.Gain;
            }
        }

        internal void Stop()
        {
            _motes.Clear();
            _under.enabled = false;
        }
    }
}
