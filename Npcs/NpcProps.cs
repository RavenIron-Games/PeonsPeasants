using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE TOOL IN A WORKING NPC'S HAND. A bundle body that plays its work loop at its post holds the tool of its trade in its right hand while it does (PropChoice says
    // which: the smith's hammer, the angler's rod, the farmer's hoe, the hireling's sword, the sweeper's broom, the carpenter's saw, the crier's bell) and puts it away
    // when it walks or stands idle (a tool in a hanging hand sticks out sideways and looks wrong). It is the GAME'S OWN item model wherever the game has one: the item's
    // "attach" child as VisEquipment puts it on a player's hand, with the item's "equipoffset". Where the game has none (no saw, broom, book or quill, no hand bell),
    // our own small model from the body bundle (props/prop_<name>), dressed in the body's own material with a colour palette (MeshyBodies.PropMaterial).
    //
    // HOW IT SITS IN THE HAND is measured, never assumed: from the mesh's BIND pose each hand runs from its forearm (its fingers' way), its thumb is on the side the
    // body faces and its palm is below (the bodies are rigged in an A-pose, palms to the thighs); the model's own shaft (the longest line through its biggest mesh)
    // goes through the fist at the point where the player's grip would be, its business end (the head, the blade, the bristles) the way PropSpec.Tilt turns it from
    // the thumb's way toward the fingers' way, rolled PropSpec.Roll about itself. A bundle hand has no fingers and the loops were made without tools, so the grip is
    // tuned per tool by eye against the loop.
    internal sealed class NpcProp
    {
        internal const string ChildName = "PeonsProp";
        private const float GripAlong = 0.10f, GripIn = 0.03f;     // where a fist closes: from the wrist along the hand, and in toward the palm
        private const float PopSeconds = 0.18f;                     // a tool grows into the hand and shrinks out of it (a pop looks like a glitch)

        // TUNING ONLY: the grip tried on one NPC instead of the table's, to compare many grips on one pose; empty in the game
        private static readonly Dictionary<string, float[]> s_lab = new Dictionary<string, float[]>(StringComparer.Ordinal);
        internal static void LabTweak(string npcId, float tilt, float roll, float along, int hands) => s_lab[npcId ?? ""] = new[] { tilt, roll, along, hands };

        private readonly Transform _holder;
        private readonly Vector3 _fullScale;
        private readonly string _label;
        private float _shown;           // 0: put away .. 1: in the hand
        private bool _want;
        // two hands on the tool (PropSpec.Hands 2): the left grip, the shaft's measure and where the player's grip is on it
        private readonly Grip _right, _left;
        private readonly Shape _shape;
        private readonly float _along;
        private bool _headToLeft = true;
        private float _trust;
        // a hanging tool (the hand bell): its centre of mass swings on a rod of the bob's length from the fist, a spring-damper toward the point straight below the fist
        private readonly bool _hangs;
        private Vector3 _bob, _bobVel;
        private bool _bobSet;
        private const float BobSpring = 160f, BobDamping = 7f;

        /// <summary>What it is: "hammer (the game's Hammer) hidden" ... for the logs.</summary>
        internal string State => $"{_label} {(_shown > 0.98f ? "shown" : _shown > 0.02f ? "appearing" : "hidden")}";

        /// <summary>The tool's renderers that are drawing now (for the logs).</summary>
        internal int Drawn => _holder != null && _holder.gameObject.activeInHierarchy ? _holder.GetComponentsInChildren<Renderer>(false).Count(r => r != null && r.enabled) : 0;

        private NpcProp(Transform holder, Vector3 fullScale, string label, Grip right, Grip left, Shape shape, float along, bool hangs)
        {
            _hangs = hangs;
            _holder = holder;
            _fullScale = fullScale;
            _label = label;
            _right = right;
            _left = left;
            _shape = shape;
            _along = along;
            holder.gameObject.SetActive(false);
        }

        // ---- grip: one hand, measured in the bind pose ---------------------------------------------------------------------------------------------------------------------------

        private sealed class Grip
        {
            public Transform Hand;
            public Vector3 Thumb, Fingers, Centre;   // in the hand bone's space; Centre is where the fist closes
        }

        private static Grip MeasureGrip(Transform root, SkinnedMeshRenderer smr, Transform[] all, string side)
        {
            Transform Bone(string name) => all.FirstOrDefault(t => t.name == name);
            Transform lower = Bone(side + "ForeArm"), hand = Bone(side + "Hand");
            int iHand = Array.IndexOf(smr.bones, hand), iFore = Array.IndexOf(smr.bones, lower);
            if (lower == null || hand == null || iHand < 0 || iFore < 0) return null;
            Matrix4x4 meshToRoot = root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            Matrix4x4 handBind = meshToRoot * smr.sharedMesh.bindposes[iHand].inverse, foreBind = meshToRoot * smr.sharedMesh.bindposes[iFore].inverse;
            Vector3 wrist = handBind.MultiplyPoint3x4(Vector3.zero), elbow = foreBind.MultiplyPoint3x4(Vector3.zero);
            Vector3 along = (wrist - elbow).normalized;
            Vector3 thumb = Vector3.ProjectOnPlane(Vector3.forward, along).normalized;
            Vector3 palm = Vector3.Cross(along, thumb).normalized;
            if (palm.y > 0f) palm = -palm;
            Matrix4x4 toHand = handBind.inverse;
            return new Grip
            {
                Hand = hand,
                Thumb = toHand.MultiplyVector(thumb).normalized,
                Fingers = toHand.MultiplyVector(along).normalized,
                Centre = toHand.MultiplyPoint3x4(wrist + along * GripAlong + palm * GripIn),
            };
        }

        // ---- the model: the game's item, or ours ---------------------------------------------------------------------------------------------------------------------------------

        // what the shape of a model says, in the holder's space; one per source (the same for every NPC)
        private sealed class Shape
        {
            public Vector3 Head, Blade, Near;
            public float ButtAt, HeadAt, Size;
            public string How;
            public int Axis;
            public float Off;
        }
        private static readonly Dictionary<string, Shape> s_shapes = new Dictionary<string, Shape>(StringComparer.Ordinal);
        private static readonly HashSet<string> s_logged = new HashSet<string>(StringComparer.Ordinal);

        private static void Once(string key, string line)
        {
            if (s_logged.Add(key)) Plugin.Log.LogInfo(line);
        }

        /// <summary>
        /// Puts the spec's tool on the body's right hand, hidden (MeshyBody, after its feet are measured). Null when the body has no right arm, or the tool has no model
        /// (logged once): the NPC then works with empty hands, as before.
        /// </summary>
        internal static NpcProp Attach(Transform root, GameObject body, string asset, string npcId, PropSpec spec)
        {
            if (s_lab.TryGetValue(npcId ?? "", out float[] t)) spec = spec.With(t[0], t[1], t[2], (int)t[3]);
            Transform[] all = body.GetComponentsInChildren<Transform>(true);
            SkinnedMeshRenderer smr = body.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r != null && r.sharedMesh != null && r.bones != null && r.bones.Length > 0 && r.sharedMesh.bindposes.Length == r.bones.Length)
                .OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault();
            Grip grip = smr != null ? MeasureGrip(root, smr, all, "Right") : null;
            Grip leftGrip = smr != null && spec.Hands >= 2 ? MeasureGrip(root, smr, all, "Left") : null;
            if (grip == null)
            {
                Once(asset + "|nohand", $"[npcs] Meshy body {asset}: no right arm bones with a bind pose, so it holds no {spec.Name}");
                return null;
            }
            var holder = new GameObject(ChildName).transform;
            string source;
            GameObject model = Model(spec, root, smr, holder, out source);
            if (model == null)
            {
                UnityEngine.Object.Destroy(holder.gameObject);
                return null;
            }
            foreach (Transform tr in holder.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = root.gameObject.layer;
            string key = source;
            if (!s_shapes.TryGetValue(key, out Shape shape))
            {
                shape = Measure(holder, model);
                if (shape == null)
                {
                    UnityEngine.Object.Destroy(holder.gameObject);
                    Once(asset + "|noshape", $"[npcs] Meshy body {asset}: the {spec.Name}'s model ({source}) has no mesh, so it holds none");
                    return null;
                }
                s_shapes[key] = shape;
            }
            // a game item that is no size for a hand (the Bell may be a church bell) gives way to our own model, if the spec has one
            if (spec.Item != null && source == spec.Item && shape.Size > spec.MaxSize && spec.Own != null)
            {
                Once(asset + "|big", $"[npcs] the game's {spec.Item} is {shape.Size:0.00} m long (over {spec.MaxSize:0.00}): {spec.Name} uses our own model instead");
                UnityEngine.Object.Destroy(holder.gameObject);
                return Attach(root, body, asset, npcId, new PropSpec(spec.Name, null, spec.Own, spec.Tilt, spec.Roll, spec.Along, spec.MaxSize, spec.Hands, spec.Hangs));
            }

            // holder space -> hand space: the shaft's head the way the tilt says, the blade's side the way the roll says
            float tr0 = spec.Tilt * Mathf.Deg2Rad;
            Vector3 dir = (Mathf.Cos(tr0) * grip.Thumb + Mathf.Sin(tr0) * grip.Fingers).normalized;
            Vector3 perp = (-Mathf.Sin(tr0) * grip.Thumb + Mathf.Cos(tr0) * grip.Fingers).normalized;
            Vector3 side = Quaternion.AngleAxis(spec.Roll, dir) * perp;
            Quaternion turn = Quaternion.LookRotation(dir, side) * Quaternion.Inverse(Quaternion.LookRotation(shape.Head, shape.Blade));
            float handScale = grip.Hand.lossyScale.x;
            holder.SetParent(grip.Hand, false);
            Vector3 full = Vector3.one / handScale;
            holder.localScale = full;
            holder.localRotation = turn;
            holder.localPosition = grip.Centre - turn * (shape.Near + shape.Head * spec.Along) / handScale;
            var prop = new NpcProp(holder, full, spec.Name + " (" + source + ")" + (leftGrip != null ? ", two hands" : "") + (spec.Hangs ? ", hanging" : ""), grip, leftGrip, shape, spec.Along, spec.Hangs);
            Once(asset, $"[npcs] Meshy body {asset} holds a {spec} ({source}): {shape.HeadAt - shape.ButtAt:0.00} m long, its shaft's line from {shape.How} {shape.Off:0} deg off its box's {"xyz"[shape.Axis]}, " +
                        $"the player's grip {-shape.ButtAt:0.00} m from its butt; hand scale {grip.Hand.lossyScale:F3}");
            return prop;
        }

        // the model under the holder: the game's item (its "attach" child with the "equipoffset" as VisEquipment puts it on a hand) or our own prefab
        private static GameObject Model(PropSpec spec, Transform root, SkinnedMeshRenderer bodySkin, Transform holder, out string source)
        {
            source = null;
            if (spec.Item != null)
            {
                GameObject item = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(spec.Item) : null;
                Transform attach = null, offset = null;
                if (item != null)
                    foreach (Transform c in item.transform)
                    {
                        if (c.name == "attach") attach = c;
                        else if (c.name == "equipoffset") offset = c;
                    }
                if (attach != null)
                {
                    GameObject model = UnityEngine.Object.Instantiate(attach.gameObject, holder, false);
                    model.name = attach.name;
                    model.SetActive(true);
                    model.transform.localPosition = offset != null ? offset.position : Vector3.zero;
                    model.transform.localRotation = offset != null ? offset.rotation : Quaternion.identity;
                    foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    Transform equipped = model.transform.Find("equiped");
                    if (equipped != null) equipped.gameObject.SetActive(true);
                    // no glow, flame or smoke on a tool (SwordIron carries a Draugr-fang particle system): the model alone
                    foreach (ParticleSystem ps in model.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        ps.gameObject.SetActive(false);
                    }
                    source = spec.Item;
                    return model;
                }
                Once("noitem|" + spec.Item, $"[npcs] the game has no item '{spec.Item}' with an attach model" + (spec.Own != null ? $": {spec.Name} uses our own model" : $": no {spec.Name} is held"));
            }
            if (spec.Own != null)
            {
                GameObject prefab = MeshyBodies.PropPrefab(spec.Own);
                if (prefab == null)
                {
                    Once("noprop|" + spec.Own, $"[npcs] the body bundle has no prop '{spec.Own}': no {spec.Name} is held");
                    return null;
                }
                GameObject model = UnityEngine.Object.Instantiate(prefab, holder, false);
                model.name = "prop_" + spec.Own;
                model.SetActive(true);
                Material mat = MeshyBodies.PropMaterial(spec.Own, bodySkin != null ? bodySkin.sharedMaterial : null);
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    r.enabled = true;
                    if (mat != null)
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                        r.sharedMaterials = mats;
                    }
                }
                source = "prop_" + spec.Own;
                return model;
            }
            return null;
        }

        // The model's shape in the holder's space: the box of all its meshes gives a first axis (its longest) and the blade's side (the wider of the other two); the shaft's own
        // line then comes from the biggest mesh (ShaftLine): a model may lie at an angle in its own frame.
        private static Shape Measure(Transform holder, GameObject model)
        {
            Bounds box = default;
            bool any = false;
            var meshes = new List<(Renderer r, Mesh m, Bounds b)>();
            foreach (Renderer r in holder.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                Mesh m = r is SkinnedMeshRenderer sk ? sk.sharedMesh : (r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null);
                if (m == null) continue;
                Matrix4x4 mm = holder.worldToLocalMatrix * r.transform.localToWorldMatrix;
                Vector3 c = m.bounds.center, e = m.bounds.extents;
                Bounds mine = default;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = mm.MultiplyPoint3x4(c + Vector3.Scale(e, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (k == 0) mine = new Bounds(p, Vector3.zero); else mine.Encapsulate(p);
                    if (!any) { box = new Bounds(p, Vector3.zero); any = true; }
                    else box.Encapsulate(p);
                }
                meshes.Add((r, m, mine));
            }
            if (!any) return null;
            int a = box.size.x >= box.size.y && box.size.x >= box.size.z ? 0 : box.size.y >= box.size.z ? 1 : 2;
            int b = (a + 1) % 3, b2 = (a + 2) % 3;
            if (box.size[b2] > box.size[b]) b = b2;
            Vector3 blade = Axis(b) * (box.max[b] >= -box.min[b] ? 1f : -1f);
            // the shaft's line comes from the mesh that is longest along the long axis (a hoe is a long thin handle and a small stone blade: the blade has more vertices and
            // lies at an angle to the handle), ties to the one with more vertices
            Renderer main = null;
            Mesh mainMesh = null;
            float longest = -1f;
            foreach (var (r, m, mb) in meshes)
            {
                float len = mb.size[a];
                if (len > longest + 0.01f || (Mathf.Abs(len - longest) <= 0.01f && mainMesh != null && m.vertexCount > mainMesh.vertexCount)) { longest = len; main = r; mainMesh = m; }
            }
            ShaftLine(holder, main, mainMesh, Axis(a), out Vector3 head, out Vector3 near, out float buttAt, out float headAt, out string how);
            return new Shape
            {
                Head = head, Blade = blade, Near = near, ButtAt = buttAt, HeadAt = headAt, How = how, Axis = a,
                Off = Vector3.Angle(head, Axis(a) * Mathf.Sign(Vector3.Dot(head, Axis(a)))),
                Size = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z)),
            };
        }

        // The shaft's line in the holder's space: its direction toward the head (the end farther from the player's grip, the holder's origin), the point of the line nearest that
        // grip, and the butt's and the head's ends as distances along the line from that point.
        private static void ShaftLine(Transform holder, Renderer main, Mesh mesh, Vector3 first, out Vector3 head, out Vector3 near, out float buttAt, out float headAt, out string how)
        {
            Matrix4x4 toHolder = holder.worldToLocalMatrix * main.transform.localToWorldMatrix;
            Vector3 axis = first, a0, a1;
            float lo = 0f, hi = 0f;
            Vector3[] vs = null;
            if (mesh.isReadable)
            {
                try { vs = mesh.vertices; }
                catch (Exception) { vs = null; }
            }
            if (vs != null && vs.Length >= 8)
            {
                for (int i = 0; i < vs.Length; i++) vs[i] = toHolder.MultiplyPoint3x4(vs[i]);
                a0 = a1 = Vector3.zero;
                // three passes: the mean of each end's vertices (the outer 8% of the length) gives the line, which gives the ends again
                for (int pass = 0; pass < 3; pass++)
                {
                    lo = float.MaxValue;
                    hi = float.MinValue;
                    foreach (Vector3 v in vs)
                    {
                        float d = Vector3.Dot(v, axis);
                        lo = Mathf.Min(lo, d);
                        hi = Mathf.Max(hi, d);
                    }
                    float cut = (hi - lo) * 0.08f;
                    Vector3 sumLo = Vector3.zero, sumHi = Vector3.zero;
                    int nLo = 0, nHi = 0;
                    foreach (Vector3 v in vs)
                    {
                        float d = Vector3.Dot(v, axis);
                        if (d <= lo + cut) { sumLo += v; nLo++; }
                        else if (d >= hi - cut) { sumHi += v; nHi++; }
                    }
                    if (nLo == 0 || nHi == 0) break;
                    a0 = sumLo / nLo;
                    a1 = sumHi / nHi;
                    if ((a1 - a0).sqrMagnitude < 1e-6f) break;
                    axis = (a1 - a0).normalized;
                }
                near = a0 - axis * Vector3.Dot(a0, axis);
                lo = float.MaxValue;
                hi = float.MinValue;
                foreach (Vector3 v in vs)
                {
                    float d = Vector3.Dot(v - near, axis);
                    lo = Mathf.Min(lo, d);
                    hi = Mathf.Max(hi, d);
                }
                how = $"its {vs.Length} vertices";
            }
            else
            {
                Bounds mb = mesh.bounds;
                int k = mb.size.x >= mb.size.y && mb.size.x >= mb.size.z ? 0 : mb.size.y >= mb.size.z ? 1 : 2;
                Vector3 end0 = toHolder.MultiplyPoint3x4(mb.center - Axis(k) * mb.extents[k]), end1 = toHolder.MultiplyPoint3x4(mb.center + Axis(k) * mb.extents[k]);
                axis = (end1 - end0).normalized;
                near = end0 - axis * Vector3.Dot(end0, axis);
                lo = Vector3.Dot(end0 - near, axis);
                hi = Vector3.Dot(end1 - near, axis);
                how = "its mesh's own box (the mesh is not readable)";
            }
            // the head is the end farther from the grip, which lies at 0 on the line
            if (hi >= -lo)
            {
                head = axis;
                buttAt = lo;
                headAt = hi;
            }
            else
            {
                head = -axis;
                buttAt = -hi;
                headAt = -lo;
            }
        }

        private static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        // ---- each frame ------------------------------------------------------------------------------------------------------------------------------------------------------------------

        private const float TwoHandMin = 0.15f, TwoHandBlend = 0.12f;

        // A hand bell hangs from its handle: whatever way the hand turns, the mouth points down, and as the fist moves the bell swings after it (the fist's way is the spring's pull, the
        // bob's length the bell's reach from the fist)
        private void Hang()
        {
            if (_holder == null || _shown < 0.02f || !_holder.gameObject.activeSelf) return;
            Vector3 fist = _right.Hand.TransformPoint(_right.Centre);
            float reach = Mathf.Max(0.08f, _shape.HeadAt * 0.55f);
            Vector3 rest = fist + Vector3.down * reach;
            if (!_bobSet || (_bob - fist).sqrMagnitude > 4f) { _bob = rest; _bobVel = Vector3.zero; _bobSet = true; }
            float dt = Mathf.Min(Time.deltaTime, 0.04f);
            _bobVel += ((rest - _bob) * BobSpring - _bobVel * BobDamping) * dt;
            _bob += _bobVel * dt;
            Vector3 dir = _bob - fist;
            dir = dir.sqrMagnitude < 1e-8f ? Vector3.down : dir.normalized;
            _bob = fist + dir * reach;
            Vector3 h1 = _holder.TransformDirection(_shape.Head).normalized;
            _holder.rotation = Quaternion.FromToRotation(h1, dir) * _holder.rotation;
            _holder.position += fist - _holder.TransformPoint(_shape.Near + _shape.Head * _along);
        }

        /// <summary>
        /// After the clips each frame, a two-handed tool (the broom): where the two fists are apart the tool lies along the line through them, its head toward the LOWER hand (bristles and
        /// blades go down), the upper fist at the player's grip point; where they are together it is held as the right hand holds it. The two are blended over 0.15-0.27 m of the fists' distance,
        /// the head's end changing only when the hands are clearly the other way up (a flicker of the bristles from one side to the other would look worse than any grip).
        /// </summary>
        internal void Follow()
        {
            if (_hangs) { Hang(); return; }
            if (_left == null || _holder == null || _shown < 0.02f || !_holder.gameObject.activeSelf) return;
            Vector3 r = _right.Hand.TransformPoint(_right.Centre), l = _left.Hand.TransformPoint(_left.Centre);
            Vector3 d = l - r;
            _trust = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TwoHandMin, TwoHandMin + TwoHandBlend, d.magnitude));
            if (_trust <= 0.001f) return;
            Vector3 h1 = _holder.TransformDirection(_shape.Head).normalized;
            if (Mathf.Abs(d.y) > 0.12f) _headToLeft = d.y < 0f;       // the left hand is the lower: the head lies toward it
            Vector3 h2 = (_headToLeft ? d : -d).normalized;
            Vector3 h = Vector3.Slerp(h1, h2, _trust).normalized;
            _holder.rotation = Quaternion.FromToRotation(h1, h) * _holder.rotation;
            Vector3 upper = _headToLeft ? r : l;
            Vector3 gripAt = Vector3.Lerp(r, upper, _trust);
            Vector3 gripNow = _holder.TransformPoint(_shape.Near + _shape.Head * _along);
            _holder.position += gripAt - gripNow;
        }

        /// <summary>The NPC is at its work (its loop is playing) or not: the tool grows into the hand, or shrinks out of it.</summary>
        internal void Tick(float dt, bool working)
        {
            if (_holder == null) return;
            _want = working;
            float to = _want ? 1f : 0f;
            if (Mathf.Approximately(_shown, to)) return;
            _shown = Mathf.MoveTowards(_shown, to, dt / PopSeconds);
            if (_shown <= 0.001f)
            {
                _shown = 0f;
                _holder.gameObject.SetActive(false);
                return;
            }
            if (!_holder.gameObject.activeSelf) _holder.gameObject.SetActive(true);
            _holder.localScale = _fullScale * Mathf.SmoothStep(0f, 1f, _shown);
        }
    }
}
