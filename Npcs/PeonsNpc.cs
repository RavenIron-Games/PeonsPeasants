using System;
using System.Collections.Generic;
using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // A TOWN NPC THAT STANDS AT ITS POST: a vendor, a guildmaster, a crier, a hireling. It is a clone of Haldor's or Hildir's body (NpcPrefabs) and
    // acts as they do: it stands up and turns its head to a player who comes near, greets with a speech bubble, says a line when talked to and says
    // farewell when the player goes. It is not a Character: nothing hits it, nothing targets it, nothing moves it but its own walker. Everything it
    // knows comes from its ZDO (written when it was seeded, NpcSeeder), so it is the same NPC on every client and after every restart.
    //
    // Everything below runs on each client by itself, as Haldor's own code does: a headless server has no local player and does nothing here. Pressing
    // E raises PeonsNpcs.Interacted; a shopkeeper opens its store (PeonsWiring), another mod may take the interaction (PeonsNpcs.InteractHandler), and
    // the stock line is said only when nothing did.
    //
    // It also moves about (NpcStroll): an NPC whose ZDO carries a roam is walked by NpcStroll, and then this component stops settling it on the ground
    // by itself (the walker does, for the machine that owns it, and the others draw it from the ZDO), keeps it on its feet whoever is near, and sets
    // "Stand" and the talks through NpcGait, which plays the trader's controller and the Player's walk in one graph.
    internal sealed class PeonsNpc : MonoBehaviour, Hoverable, Interactable
    {
        internal static readonly List<PeonsNpc> Live = new List<PeonsNpc>();

        private const float StandRange = 14f, ByeRange = 8f;
        private static int s_logged;

        private ZNetView _nview;
        private Animator _anim;
        private LookAt _look;
        private bool _hasStand;
        private string _id = "", _name = "", _title = "", _role = "", _town = "", _body = "", _family = "", _ground = "terrain";
        private bool _female, _greeted;
        private float _tick, _snapNext;
        private Collider _collider;
        private NpcStroll _stroll;
        private NpcGait _gait;
        private bool _walkChecked, _walkOk;

        internal string Id => _id;

        // the mark the person carries, a ring at their feet (NpcMarks keeps these: which mark shows now, its pooled object while one shows, where
        // the ring starts in its slow turn, and which way the ground under them faces)
        internal int MarkKind;
        internal NpcMarks.Mark Mark;
        internal float MarkPhase;
        internal Vector3 MarkUp = Vector3.up;
        /// <summary>How far the local player is (squared), and how many of the twirl's heads run for this person (NpcMarks.Twirls).</summary>
        internal float MarkSqr;
        internal int TwirlHeads;
        /// <summary>Among the marked people nearest the player (the twirl's cap): they also get the rising motes.</summary>
        internal bool MarkNear;

        /// <summary>The person's post is on open ground (the world's terrain), not on a floor.</summary>
        internal bool OnTerrain => _ground == "terrain";
        internal string DisplayName => _title.Length > 0 ? _name + " " + _title : _name;

        // 9L: the name and title as this player reads them. The ZDO holds the English title; it is put into the game's language here, when it is
        // shown, and again when the language changes (PeonsText.Version). The first name is a name and stays as it is.
        private string _shownName;
        private int _shownFor = -1;
        internal string ShownName
        {
            get
            {
                if (_shownName == null || _shownFor != PeonsText.Version)
                {
                    _shownName = PeonsText.Person(_name, _title, _female);
                    _shownFor = PeonsText.Version;
                }
                return _shownName;
            }
        }

        private void Awake()
        {
            Live.Add(this);
            _nview = GetComponent<ZNetView>();
            // the ZDO is the NPC's whole identity; it is parked in ZNetView.m_initZDO while the object wakes, whichever component's Awake runs first
            ZDO z = (_nview != null ? _nview.GetZDO() : null) ?? ZNetView.m_initZDO;
            if (z == null) return;
            _id = z.GetString(NpcKeys.Id, "");
            _name = z.GetString(NpcKeys.Name, "");
            _title = z.GetString(NpcKeys.Title, "");
            _role = z.GetString(NpcKeys.Role, "");
            _town = z.GetString(NpcKeys.Town, "");
            _body = z.GetString(NpcKeys.Body, "");
            _family = z.GetString(NpcKeys.Family, "");
            _ground = z.GetString(NpcKeys.Ground, "terrain");
            _female = z.GetBool(NpcKeys.Female, false);
            MarkPhase = MarkRules.Phase(_id);
        }

        private void Start()
        {
            _anim = GetComponentInChildren<Animator>();
            _look = GetComponentInChildren<LookAt>();
            _collider = GetComponent<Collider>();
            _stroll = GetComponent<NpcStroll>();
            if (_anim != null && _anim.runtimeAnimatorController != null)
            {
                foreach (AnimatorControllerParameter p in _anim.parameters)
                    if (p.name == "Stand") _hasStand = true;
            }
            _snapNext = Time.time + UnityEngine.Random.value;
            _tick = UnityEngine.Random.value * 0.2f;
            if (_id.Length > 0) NpcBodies.Apply(this, _body, _role);
            if (PeonsConfig.NpcDiagnostics.Value && s_logged < 3 && _id.Length > 0 && ++s_logged > 0)
                Plugin.Log.LogInfo($"[npcs] woke: {_id} \"{DisplayName}\" ({_role}, {_town}) at {transform.position}, owner {(_nview != null && _nview.GetZDO() != null ? _nview.GetZDO().GetOwner() : 0)}");
        }

        private void OnDestroy()
        {
            Live.Remove(this);
            NpcMarks.Forget(this);
        }

        // ---- behaviour, on this client -------------------------------------------------------------------------------------------------

        private void Update()
        {
            // a walked NPC is put on the ground by the machine that walks it (NpcStroll) and drawn from the ZDO by the others
            if (Time.time >= _snapNext && !(_stroll != null && _stroll.Drives)) TrySnap();
            _tick -= Time.deltaTime;
            if (_tick > 0f) return;
            _tick = 0.1f + UnityEngine.Random.value * 0.1f;

            // one that goes about the town is on its feet, whoever is by; one that stands at its post sits when nobody is near (Haldor's controller)
            bool walker = _gait != null && _gait.Active && _stroll != null && _stroll.Moves;
            Player near = Player.GetClosestPlayer(transform.position, StandRange + 1f);
            if (near == null)
            {
                SetStand(walker ? _gait.IdleStand : false);
                if (_look != null) _look.ResetTarget();
                if (_gait != null) _gait.StopLook();
                _greeted = false;
                return;
            }
            float d = Vector3.Distance(near.transform.position, transform.position);
            bool stand = d < StandRange;
            SetStand(walker ? _gait.IdleStand : stand);
            if (_look != null)
            {
                if (stand) _look.SetLoockAtTarget(near.GetHeadPoint());
                else _look.ResetTarget();
            }
            if (_gait != null)
            {
                if (stand) _gait.Look(near.GetHeadPoint());
                else _gait.StopLook();
            }
            float greet = PeonsConfig.NpcGreetRange.Value;
            if (!_greeted && d < greet)
            {
                _greeted = true;
                Say(NpcDialogue.Greeting(_id), "Greet");
            }
            else if (_greeted && d > Mathf.Max(ByeRange, greet + 2f))
            {
                _greeted = false;
                Say(NpcDialogue.Farewell(_id), "Greet");
            }
        }

        // ---- the animator: the trader's own controller, or the graph that plays it beside the Player's walk (NpcGait) ----------------------

        private void SetStand(bool on)
        {
            if (_gait != null && _gait.Active) _gait.SetStand(on);
            else if (_hasStand) _anim.SetBool("Stand", on);
        }

        private void Fire(string trigger)
        {
            if (trigger.Length == 0) return;
            if (_gait != null && _gait.Active) _gait.Fire(trigger);
            else if (_anim != null && _anim.runtimeAnimatorController != null) _anim.SetTrigger(trigger);
        }

        /// <summary>
        /// Whether this NPC's body can walk (NpcStroll asks before it moves one, or the NPC would glide): a bundle body plays its Walk clip from how far
        /// it moves; the placeholder gets the graph that plays the Player's walk (NpcGait). Settled once.
        /// </summary>
        internal bool EnsureWalk()
        {
            if (_walkChecked) return _walkOk;
            if (_stroll == null) return false;      // Start has not run: the animator is not known yet
            _walkChecked = true;
            if (transform.Find(MeshyBodies.ChildName) != null) return _walkOk = true;
            _gait = NpcGait.Attach(gameObject, _anim);
            return _walkOk = _gait != null;
        }

        /// <summary>How the NPC moves about, for the admin command ("stands" when its ZDO carries no roam).</summary>
        internal string RoamInfo => (_stroll != null ? _stroll.Describe() : "stands") + (_gait != null && _gait.Active ? $", walk graph (speed {_gait.Speed:0.0} m/s)" : transform.Find(MeshyBodies.ChildName) != null ? ", bundle body" : "");

        /// <summary>Puts the NPC on the ground or floor under it now (what TrySnap does once a second for one that stands).</summary>
        internal void Settle() => TrySnap();

        private void Say(string text, string trigger)
        {
            NpcDialogue.Say(gameObject, text);
            Fire(trigger);
        }

        // The seeded height is the file's (a floor's top, or the town's ground inside a core) or the world's own ground, and what is really under the
        // NPC is what this client has built. So once a second the NPC settles onto it, for itself alone: it has no ZSyncTransform, so nothing is sent.
        // It keeps doing so while it is here, because a town's own ground and buildings can arrive after the NPC woke, and a floor's collider can come
        // later still. On the ground (a street, a yard, bare floor inside a building) it takes the terrain's own
        // height; on a town floor it takes what a ray finds within a metre and a half of where it was put. (Our own collider is switched off for the
        // ray; SnapToGround's terrain-only ray is why that vanilla component is not used.)
        private void TrySnap()
        {
            _snapNext = Time.time + 1f;
            if (!PeonsConfig.NpcSnapToFloor.Value || ZoneSystem.instance == null) return;
            Vector3 p = transform.position;
            if (_ground == "terrain")
            {
                if (ZoneSystem.instance.GetGroundHeight(p, out float h) && Mathf.Abs(h - p.y) < 60f && Mathf.Abs(h + 0.02f - p.y) > 0.05f)
                {
                    p.y = h + 0.02f;
                    transform.position = p;
                }
                return;
            }
            bool was = _collider != null && _collider.enabled;
            if (was) _collider.enabled = false;
            try
            {
                if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 2.7f, ZoneSystem.instance.m_solidRayMask) && !hit.collider.attachedRigidbody
                    && Mathf.Abs(hit.point.y - p.y) > 0.05f)
                {
                    p.y = hit.point.y;
                    transform.position = p;
                }
            }
            finally
            {
                if (was && _collider != null) _collider.enabled = true;
            }
        }

        // ---- Hoverable and Interactable ----------------------------------------------------------------------------------------------

        internal NpcRef AsRef()
        {
            ZDO z = _nview != null ? _nview.GetZDO() : null;
            return new NpcRef(_id, _role, _town, _name, _title, _female, z != null ? z.m_uid : ZDOID.None, transform.position);
        }

        public string GetHoverText()
        {
            NpcRef me = _id.Length > 0 ? AsRef() : null;
            string extra = me != null ? PeonsNpcs.Extra(me) : null;
            string verb = (me != null ? PeonsNpcs.Verb(me) : null) ?? "$raven_interact";
            return Localization.instance.Localize(ShownName + "\n[<color=yellow><b>$KEY_Use</b></color>] " + verb + (string.IsNullOrEmpty(extra) ? "" : "\n" + extra));
        }

        public string GetHoverName() => Localization.instance.Localize(ShownName);

        public float GetHoverOffset() => 0f;

        // false: the player plays no interact animation (Haldor's Trader returns false as well)
        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || _id.Length == 0) return false;
            try
            {
                NpcRef me = AsRef();
                Fire("Talk");
                if (_stroll != null) _stroll.Talk();        // whoever walks it holds it still while it is talked to
                PeonsNpcs.RaiseInteracted(me, alt);
                if (!PeonsNpcs.Handled(me, alt)) NpcDialogue.Say(gameObject, NpcDialogue.Line(_family, _id));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[npcs] talking to {_id}: {e.Message}");
            }
            return false;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            if (_id.Length == 0 || PeonsNpcs.UseItemHandler == null) return false;
            try
            {
                return PeonsNpcs.UseItemHandler(AsRef(), user, item);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[npcs] using an item on {_id}: {e.Message}");
                return false;
            }
        }
    }
}
