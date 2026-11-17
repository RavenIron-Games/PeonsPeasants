using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PeonsPeasants.Npcs
{
    // THE PLACEHOLDER BODIES' WALK. A stander wears Haldor's body or Hildir's until a bundle body replaces it (NpcBodies; without the body bundle, or
    // with "Meshy Bodies" off, the placeholder stays). Neither trader's animator has a walk: Haldor's controller is SitIdle (the default, Stand
    // false), StandUp, StandIdle, Greet, SmallTalk, Buy, Sell, BargainDeal, Laugh and Hildir's is Idle, Map Idle and the same talks. So a stander
    // that is made to move would glide. Both rigs are Humanoid, and so is the Player's, and a Humanoid clip plays on any Humanoid rig; the
    // Player's own controller (Player_animator, read from the game's bundle) blends idle, walk, jog and run on forward_speed, with its walk ("Walk New")
    // authored for about 2 m/s and played at half speed for 1 m/s. So the body keeps its own controller for what it does at rest (stand, greet, talk)
    // and a second controller, the Player's, is mixed in while it moves, with forward_speed set to the ground speed the body is really moving at, taken
    // from its displacement as MeshyBody does it (the same on every screen, for the owner and for the ones who only see it move).
    //
    // A PlayableGraph on the body's own Animator replaces what the Animator does by itself with its controller, so the two controllers are both
    // played by the graph, and PeonsNpc sets "Stand" and fires "Greet" and "Talk" through here instead of on the Animator. Animation events are
    // switched off (the Player's clips call the player's footstep and hit functions, which a trader does not have).
    //
    // The trader's head turn to a player is LookAt.OnAnimatorIK, which Unity calls only for the Animator's own controller; a graph whose source is a
    // mixer may not get it. So once a body has looked at a player for a moment and LookAt's weight has not risen, the head is turned here, after the
    // animation (LateUpdate), by the rotation that takes the body's forward to the player, limited to 60 degrees of yaw and 30 of pitch; if the
    // game's own turn does work, this one stays off.
    //
    // Read off a throw-away Unity project (the editor in batch mode, 2026-10-11): a graph on an Animator that has a controller plays the graph and
    // not the controller; SetBool and SetFloat on the playables drive their controllers; the mixer blends (a 15 and a 2 at half weight gave 8.5); a
    // controller at weight 0 is still updated (its time ran on), so the Player's controller, with its 755 clips and 300 blend nodes, is connected to
    // the mixer only while the body moves and disconnected (it then stands still and costs nothing) when it has come to rest.
    internal sealed class NpcGait : MonoBehaviour
    {
        private static RuntimeAnimatorController s_walk;
        private static bool s_logged;
        private static readonly int ForwardSpeed = Animator.StringToHash("forward_speed");
        private static readonly int SidewaySpeed = Animator.StringToHash("sideway_speed");
        private static readonly int OnGround = Animator.StringToHash("onGround");
        private static readonly int Stand = Animator.StringToHash("Stand");
        private static readonly int HaldorStandIdle = Animator.StringToHash("HaldorStandIdle");
        // the Player's walk blends a clip per kind of item held on these two (ItemDrop.ItemData.AnimationState: 0 is Unarmed, the plain arms-down walk)
        private static readonly int StateF = Animator.StringToHash("statef");
        private static readonly int StateI = Animator.StringToHash("statei");

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimatorControllerPlayable _own, _walk;
        private Vector3 _last;
        private bool _hasLast, _built, _walkLinked;
        private float _speed, _weight;
        private int _throws;
        // the head turn (see above)
        private Transform _head, _neck;
        private Animator _animator;
        private LookAt _lookAt;
        private bool _looking;
        private Vector3 _lookPoint, _lookDir;
        private float _lookSince, _lookW;
        private static int s_ik;   // 0 not known yet, 1 LookAt's own turn works in the graph, -1 it does not: this class turns the head (the same for every body)
        private static readonly FieldInfo LookWeight = typeof(LookAt).GetField("m_weight", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>The graph plays and PeonsNpc must talk to it instead of the Animator.</summary>
        internal bool Active => _built && _graph.IsValid();
        /// <summary>The value of the "Stand" parameter that gives a standing idle: Haldor's controller sits when it is false; Hildir's stands either way (true is her map pose).</summary>
        internal bool IdleStand { get; private set; }
        internal float Speed => _speed;

        // The Player's controller, from the Player prefab (found once; the prefab's animator is on a child called Visual).
        private static RuntimeAnimatorController WalkController()
        {
            if (s_walk != null) return s_walk;
            GameObject player = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("Player") : null;
            Animator a = player != null ? player.GetComponentInChildren<Animator>(true) : null;
            s_walk = a != null ? a.runtimeAnimatorController : null;
            if (s_walk == null && !s_logged)
            {
                s_logged = true;
                Plugin.Log.LogWarning("[npcs] the Player prefab's animator controller was not found: the placeholder bodies cannot walk, so the NPCs that wear them stand");
            }
            return s_walk;
        }

        /// <summary>Puts the walk on a placeholder body; null when it cannot (no controller on the body, or none on the Player).</summary>
        internal static NpcGait Attach(GameObject npc, Animator animator)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return null;
            RuntimeAnimatorController own = animator.runtimeAnimatorController;
            RuntimeAnimatorController walk = WalkController();
            if (walk == null) return null;
            var gait = npc.AddComponent<NpcGait>();
            try
            {
                gait.Build(animator, own, walk);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[npcs] the walk graph of {npc.name} could not be built, so it stands: {e.Message}");
                Destroy(gait);
                return null;
            }
            return gait;
        }

        private void Build(Animator animator, RuntimeAnimatorController own, RuntimeAnimatorController walk)
        {
            _animator = animator;
            _lookAt = animator.GetComponent<LookAt>();
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            _neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            IdleStand = own.name.IndexOf("Haldor", StringComparison.OrdinalIgnoreCase) >= 0;
            animator.applyRootMotion = false;
            animator.fireEvents = false;
            _graph = PlayableGraph.Create("PeonsPeasants.Stander");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _own = AnimatorControllerPlayable.Create(_graph, own);
            _walk = AnimatorControllerPlayable.Create(_graph, walk);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            _graph.Connect(_own, 0, _mixer, 0);
            _mixer.SetInputWeight(0, 1f);       // the walk (input 1) is connected when the body first moves
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "stander", animator);
            output.SetSourcePlayable(_mixer);
            // on its feet from the first frame: Haldor's controller starts seated and would stand up in front of whoever walks in
            _own.SetBool(Stand, IdleStand);
            if (IdleStand) _own.Play(HaldorStandIdle, 0, UnityEngine.Random.value);
            _walk.SetBool(OnGround, true);
            _walk.SetFloat(ForwardSpeed, 0f);
            _walk.SetFloat(SidewaySpeed, 0f);
            // Nothing held. A Player's own code sets these when it equips (Humanoid.SetAnimationState); the walk blends a clip per kind of item on them, and the controller's
            // defaults are not known to be 0
            _walk.SetFloat(StateF, 0f);
            _walk.SetInteger(StateI, 0);
            _graph.Play();
            _built = true;
            if (!s_loggedBuilt)
            {
                s_loggedBuilt = true;
                Plugin.Log.LogInfo($"[npcs] the placeholder bodies walk: {own.name} mixed with {walk.name} in a graph (forward_speed from the body's displacement; idle stands as Stand = {IdleStand})");
            }
        }

        private static bool s_loggedBuilt;

        internal void SetStand(bool on)
        {
            if (Active) _own.SetBool(Stand, on);
        }

        internal void Fire(string trigger)
        {
            if (Active) _own.SetTrigger(trigger);
        }

        /// <summary>The player to look at (their head point); PeonsNpc sets it with LookAt's own, every tick.</summary>
        internal void Look(Vector3 point)
        {
            _lookPoint = point;
            if (!_looking) { _looking = true; _lookSince = Time.time; }
        }

        internal void StopLook() => _looking = false;

        private void LateUpdate()
        {
            if (!Active || _head == null) return;
            try
            {
                float dt = Mathf.Min(Time.deltaTime, 0.25f);
                if (s_ik == 0 && _looking && Time.time - _lookSince > 1.5f)
                {
                    // LookAt's weight rises toward 1 over a second while it is looked at, but only inside OnAnimatorIK
                    float w = _lookAt != null && LookWeight != null ? (float)LookWeight.GetValue(_lookAt) : 0f;
                    s_ik = w > 0.2f ? 1 : -1;
                    Plugin.Log.LogInfo($"[npcs] a placeholder body's head turn: {(s_ik > 0 ? "the game's own works in the graph" : "the game's own does not run in the graph, so NpcGait turns the head")}");
                }
                float target = s_ik < 0 && _looking ? 1f : 0f;
                _lookW = Mathf.MoveTowards(_lookW, target, dt * 1.2f);
                if (_lookW <= 0.001f) return;
                // the direction to the player, in the body's frame, limited, and smoothed
                Vector3 local = transform.InverseTransformDirection(_lookPoint - _head.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -60f, 60f);
                float pitch = Mathf.Clamp(Mathf.Atan2(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z)) * Mathf.Rad2Deg, -30f, 30f);
                Vector3 want = transform.rotation * (Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward);
                _lookDir = _lookDir == Vector3.zero ? want : Vector3.Slerp(_lookDir, want, 1f - Mathf.Exp(-6f * dt));
                Quaternion delta = Quaternion.FromToRotation(transform.forward, _lookDir);
                if (_neck != null) _neck.rotation = Quaternion.Slerp(Quaternion.identity, delta, 0.35f * _lookW) * _neck.rotation;
                _head.rotation = Quaternion.Slerp(Quaternion.identity, delta, 0.65f * _lookW) * _head.rotation;
            }
            catch (Exception e)
            {
                if (_throws++ < 3) Plugin.Log.LogError($"[npcs] the head turn of {name} threw: {e}");
            }
        }

        private void Update()
        {
            if (!Active) return;
            try
            {
                float dt = Mathf.Min(Time.deltaTime, 0.25f);
                Vector3 now = transform.position;
                if (_hasLast && dt > 0.0001f)
                {
                    Vector3 moved = now - _last;
                    moved.y = 0f;
                    float v = Mathf.Min(moved.magnitude / dt, 4f);   // a snap to a new place is not a run
                    _speed = Mathf.Lerp(_speed, v, 1f - Mathf.Exp(-dt / 0.12f));
                }
                _last = now;
                _hasLast = true;
                // idle below 0.15 m/s, the walk from 0.3 (a hysteresis, so a creeping NPC does not flicker between them)
                float target = _speed > (_weight > 0.5f ? 0.15f : 0.3f) ? 1f : 0f;
                if (target > 0f && !_walkLinked)
                {
                    _graph.Connect(_walk, 0, _mixer, 1);
                    _walkLinked = true;
                }
                _weight = Mathf.Lerp(_weight, target, 1f - Mathf.Exp(-dt / 0.1f));
                if (_walkLinked)
                {
                    if (target <= 0f && _weight < 0.01f)
                    {
                        _weight = 0f;
                        _mixer.SetInputWeight(0, 1f);
                        _graph.Disconnect(_mixer, 1);
                        _walkLinked = false;
                    }
                    else
                    {
                        _walk.SetFloat(ForwardSpeed, _speed);
                        _mixer.SetInputWeight(0, 1f - _weight);
                        _mixer.SetInputWeight(1, _weight);
                    }
                }
            }
            catch (Exception e)
            {
                if (_throws++ < 3) Plugin.Log.LogError($"[npcs] the walk graph of {name} threw: {e}");
            }
        }

        private void OnDestroy()
        {
            try { if (_graph.IsValid()) _graph.Destroy(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[npcs] destroying a walk graph: {e.Message}"); }
        }
    }
}
