using System;
using UnityEngine;
using GlorifiedBody.Combat;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// Auto-lock on the nearest enemy, with a button to switch targets (design §5.3). The lock needs no
    /// input: the nearest live LockOnTargetable inside lockRange is the target, and SwitchTarget cycles to the
    /// next one by yaw. The lock drops when the target dies or leaves dropRange. While Charge is held, Lucy
    /// stands still (the circle charge of step 3) and turns to face the target. A small marker floats over
    /// the target so the lock reads in the greybox. Props (crates): the auto-lock never picks one; the switch
    /// cycles through them too while IncludeProps is on (telekinesis selected, set by PsychicPowers), and a prop
    /// lock drops when it goes off.
    /// Bruno, 2026-11-16: "it needs an option to lock onto the nearest target"; "the indicator is hidden behind walls and other
    /// obstacles. it needs to be seen no matter what and if the enemy is not visible by the camera the enemy silhouette must
    /// be highlighted". LockNearest (the wheel click) jumps to the nearest enemy. The marker draws over everything (GB/OnTop),
    /// and the target's body draws a flat silhouette where something hides it from the camera (GB/Silhouette, LockSilhouette).
    /// </summary>
    [RequireComponent(typeof(TankController))]
    public sealed class LockOnController : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float lockRange = 14f;
        [SerializeField, Min(1f)] private float dropRange = 18f;
        /// <summary>Seconds a held target may stay out of her sight in the world (PROPOSED).</summary>
        public const float LostSightSeconds = 1f;
        private float unseenSince = -1f;
        [SerializeField, Min(0f)] private float faceTurnSpeed = 360f;
        [SerializeField] private LayerMask obstructionMask = 0;
        [SerializeField] private bool requireLineOfSight = false;

        private TankController tank;
        private Transform marker;
        [SerializeField] private bool showMarker = true;

        public LockOnTargetable CurrentTarget { get; private set; }
        public bool HasTarget => CurrentTarget != null;
        public bool IsCharging { get; private set; }
        public string TargetName => CurrentTarget != null ? CurrentTarget.name : "none";
        /// <summary>The switch includes props (telekinesis selected). PsychicPowers sets it.</summary>
        public bool IncludeProps { get; set; }

        public event Action<LockOnTargetable> OnTargetChanged;

        private bool waitForRelease;

        /// <summary>The charge ended (the circle filled and fired, or a cancel): her feet go free now, and the key must rise before a new charge.</summary>
        public void EndCharge()
        {
            waitForRelease = true;
            if (!IsCharging) return;
            IsCharging = false;
            tank.LockMovement(false);
            RunTelemetry.Event("charge_end", TargetName);
        }

        private void Awake()
        {
            tank = GetComponent<TankController>();
            BuildMarker();
        }

        private void OnDisable()
        {
            silhouette.Follow(null);
            if (IsCharging)
            {
                IsCharging = false;
                tank.LockMovement(false);
            }
        }

        /// <summary>Forces a target (tests). Null clears the lock.</summary>
        public void SetTarget(LockOnTargetable target)
        {
            if (target == CurrentTarget) return;
            CurrentTarget = target;
            unseenSince = -1f;
            RunTelemetry.Event(target != null ? "lock_on" : "lock_off", target != null ? target.name : "");
            OnTargetChanged?.Invoke(target);
        }

        /// <summary>What she holds in the air (PsychicPowers sets it). A charge does not turn her to it: it turns with her, so she would spin after it.</summary>
        public Transform HeldThing { get; set; }
        /// <summary>With mk_orzabal and a thing in the air the wheel raises that thing (PsychicPowers sets it). Else it switches the lock.</summary>
        public bool WheelRaises { get; set; }

        /// <summary>Switches to the next target to the right (yaw order), or to the left. Returns false when no other target exists.</summary>
        /// <summary>The lock jumps to the nearest live enemy in range and in her sight (the LockNearest key). False: none, or it is the target now.</summary>
        public bool LockNearest()
        {
            LockOnTargetable nearest = Nearest(preferBoss: false);
            if (nearest == null || nearest == CurrentTarget) return false;
            SetTarget(nearest);
            RunTelemetry.Event("lock_nearest", nearest.name);
            return true;
        }

        public bool SwitchTarget(int direction = +1)
        {
            // The line of the switch starts at her chest, as the line of the hold (InSight) and of the auto-lock (2026-12-06, Bruno: "I
            // can't switch targets to the bed to set it on fire"). From her feet the line met the side of the surgery table before the
            // drapes on it, so the switch never offered them, and the same for any target over a low thing (a desk, a crate, a bed).
            Vector3 eye = transform.position + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
            LockOnTargetable next = TargetRegistry.Cycle(CurrentTarget, direction, null, eye, transform,
                lockRange, 360f, SightMask, NeedsSight, IncludeProps);
            if (next != null && IsHeld(next)) // the thing in her hold is no aim: one step further
                next = TargetRegistry.Cycle(next, direction, null, eye, transform, lockRange, 360f, SightMask, NeedsSight, IncludeProps);
            if (next == null || next == CurrentTarget || IsHeld(next)) return false;
            SetTarget(next);
            return true;
        }

        /// <summary>The lock is on the thing she holds in the air (PsychicPowers moves it to an enemy: the lock is the aim of the throw).</summary>
        public bool LockedOnHeld => CurrentTarget != null && IsHeld(CurrentTarget);

        private bool IsHeld(LockOnTargetable t) => HeldThing != null && t != null && (t.transform == HeldThing || t.transform.IsChildOf(HeldThing));

        /// <summary>The lock leaves the held thing for the nearest enemy, or for none (2026-11-16).</summary>
        public void AimAwayFromHeld() => SetTarget(Nearest(preferBoss: true));

        private void Update()
        {
            // At time scale 0 (the pause, the photo mode) the lock holds, but the marker still takes ShowMarker: the photo mode
            // hides it for a clean frame (2026-12-06: the red sphere floated in the store frames).
            if (Time.deltaTime <= 0f) { UpdateMarker(); return; }

            // Drop a dead, gone, or far target.
            if (CurrentTarget != null)
            {
                bool gone = !CurrentTarget.Selectable || !CurrentTarget.IsAlive || (CurrentTarget.IsProp && !IncludeProps);
                bool far = (CurrentTarget.GetLockPoint() - transform.position).sqrMagnitude > dropRange * dropRange;
                if (gone || far) SetTarget(null);
            }

            // In the world a held target out of her sight goes after a moment (2026-11-03: a door shut between them, and
            // the lock held through the leaf). The moment keeps the lock past a pillar.
            if (CurrentTarget != null && NeedsSight)
            {
                if (InSight(CurrentTarget)) unseenSince = -1f;
                else if (unseenSince < 0f) unseenSince = Time.time;
                else if (Time.time - unseenSince > LostSightSeconds) SetTarget(null);
            }

            // Auto-lock: a default target (a boss), else the nearest live target in range, never a civilian. Distance only,
            // no angle (she turns to it).
            if (CurrentTarget == null)
            {
                LockOnTargetable nearest = Nearest();
                if (nearest != null) SetTarget(nearest);
            }

            if (GameInput.GetActionDown(InputManager.GameAction.SwitchTarget, KeyCode.Tab))
            {
                SwitchTarget();
            }
            if (GameInput.GetActionDown(InputManager.GameAction.LockNearest, KeyCode.Mouse2)) LockNearest();

            // The wheel is a quicker switch (Bruno, 2026-11-07), both ways.
            float wheel = WheelRaises ? 0f : GameInput.GetAxis(GameInput.AxisScroll);
            if (!Mathf.Approximately(wheel, 0f)) SwitchTarget(wheel > 0f ? +1 : -1);

            bool held = GameInput.GetAction(InputManager.GameAction.Charge, KeyCode.Mouse0);
            if (!held) waitForRelease = false;
            bool charge = held && !waitForRelease && !tank.IsDodging;
            if (charge != IsCharging)
            {
                IsCharging = charge;
                tank.LockMovement(charge);
                RunTelemetry.Event(charge ? "charge_start" : "charge_end", TargetName);
            }

            if (IsCharging && CurrentTarget != null && !(HeldThing != null && CurrentTarget.transform.IsChildOf(HeldThing)))
            {
                tank.FaceTowards(CurrentTarget.GetLockPoint(), faceTurnSpeed);
            }

            UpdateMarker();
        }

        // In the world scene every room is loaded (2026-11-02): a target needs a clear line, or she locks on through a wall.
        private bool NeedsSight => requireLineOfSight || GlorifiedBody.Rooms.Room.Any;
        private LayerMask SightMask => obstructionMask.value != 0 ? obstructionMask : (LayerMask)1; // the Default layer (0); round 483: GetMask made a string array a call

        private bool InSight(LockOnTargetable t)
        {
            if (!NeedsSight) return true;
            Vector3 eye = transform.position + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
            if (!Physics.Linecast(eye, t.GetLockPoint(), out RaycastHit hit, SightMask, QueryTriggerInteraction.Ignore)) return true;
            // The line ends on the target itself: in sight, as for the switch (TargetRegistry). A lock point inside its own collider
            // (the booth door, the box wall, a crate) dropped the lock after LostSightSeconds (Bruno, 2026-11-16).
            return hit.transform == t.transform || hit.transform.IsChildOf(t.transform);
        }

        private LockOnTargetable Nearest(bool preferBoss = true)
        {
            LockOnTargetable best = null;
            float bestDistance = lockRange * lockRange;
            var all = TargetRegistry.All;
            // A default target (a boss) first, out to the drop range: she aims at the brain unless she switches.
            for (int i = 0; i < all.Count && preferBoss; i++)
            {
                LockOnTargetable t = all[i];
                if (t == null || !t.IsPreferred || !t.Selectable || !t.IsAlive || IsHeld(t)) continue;
                if ((t.GetLockPoint() - transform.position).sqrMagnitude <= dropRange * dropRange && InSight(t)) return t;
            }
            for (int i = 0; i < all.Count; i++)
            {
                LockOnTargetable t = all[i];
                if (t == null || !t.Selectable || t.IsProp || t.IsCivilian || t.IsAlly || !t.IsAlive || t.transform == transform || t.transform.IsChildOf(transform) || IsHeld(t)) continue;
                float d = (t.GetLockPoint() - transform.position).sqrMagnitude;
                if (d < bestDistance && InSight(t))
                {
                    bestDistance = d;
                    best = t;
                }
            }
            return best;
        }

        private void BuildMarker()
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = "LockMarker";
            var collider = obj.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            obj.transform.localScale = Vector3.one * 0.25f;
            var renderer = obj.GetComponent<Renderer>();
            if (renderer != null)
            {
                // Over everything (2026-11-16): a wall or a prop no longer hides it. The shader sits in Resources, so a build keeps it.
                var shader = Resources.Load<Shader>("Shaders/GB_OnTop") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                if (shader != null)
                {
                    var material = new Material(shader) { color = new Color(1f, 0.15f, 0.15f) };
                    if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(1f, 0.15f, 0.15f));
                    renderer.material = material;
                }
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            marker = obj.transform;
            marker.gameObject.SetActive(false);
        }

        /// <summary>The red sphere over the target. Off in the look test, where the picture is the point.</summary>
        public bool ShowMarker
        {
            get => showMarker;
            set => showMarker = value;
        }

        /// <summary>The marker floats this far over the top of the target's meshes (PROPOSED).</summary>
        public const float MarkerClearance = 0.3f;
        public Vector3 MarkerPosition => marker != null ? marker.position : Vector3.zero;
        public bool MarkerVisible => marker != null && marker.gameObject.activeSelf;

        private LockOnTargetable markerOwner;
        private Renderer[] markerRenderers = Array.Empty<Renderer>();

        private readonly LockSilhouette silhouette = new LockSilhouette();

        /// <summary>The target that wears the silhouette now (tests).</summary>
        public LockOnTargetable SilhouetteOn => silhouette.Target;

        private void UpdateMarker()
        {
            if (marker == null) return;
            bool show = showMarker && CurrentTarget != null;
            if (marker.gameObject.activeSelf != show) marker.gameObject.SetActive(show);
            if (show) marker.position = MarkerPoint(CurrentTarget);
            silhouette.Follow(show ? CurrentTarget : null);
        }

        /// <summary>
        /// Over the head of the target, from its own meshes: a fixed height hid the marker inside the 2.6 m power
        /// armour (Bruno, 2026-10-24). Without a mesh, 0.9 m over the display point.
        /// </summary>
        private Vector3 MarkerPoint(LockOnTargetable target)
        {
            if (markerOwner != target)
            {
                markerOwner = target;
                var found = new System.Collections.Generic.List<Renderer>();
                foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
                {
                    if (r is SkinnedMeshRenderer || r is MeshRenderer) found.Add(r);
                }
                markerRenderers = found.ToArray();
            }
            float top = float.MinValue;
            foreach (Renderer r in markerRenderers)
            {
                if (r != null && r.enabled && r.gameObject.activeInHierarchy) top = Mathf.Max(top, r.bounds.max.y);
            }
            Vector3 display = target.GetDisplayPoint();
            if (top == float.MinValue) return display + Vector3.up * 0.9f;
            return new Vector3(target.transform.position.x, top + MarkerClearance, target.transform.position.z);
        }

        private void OnDestroy()
        {
            if (marker != null) Destroy(marker.gameObject);
            silhouette.Follow(null);
        }
    }
}
