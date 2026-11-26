using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Player;
using GlorifiedBody.Rooms;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The hand truck of the construction site (CANON, round 400: "find an equipment on the construction site to carry the statues for
    /// zero mk cost"; the two-wheel trolley is PROPOSED). Interact takes it: she pushes it in front of her at the slow walk, with no MK.
    /// Interact in front of a statue copy (HandTruckLoad) loads it, Interact again sets it down where the truck stands. With nothing to
    /// load, Interact leaves the truck. An attack, a defend or a dodge press leaves it too (and the load with it).
    /// </summary>
    public sealed class HandTruck : Interactable
    {
        public const float Ahead = 0.72f, LoadReach = 1.5f, SetDownAhead = 0.95f;

        [Tooltip("The place of a load on the toe plate, local.")]
        public Vector3 plate = new Vector3(0f, 0.06f, 0.42f);

        public bool Held { get; private set; }
        public HandTruckLoad Load { get; private set; }
        public int Loads { get; private set; }
        public string LastResult { get; private set; } = "";

        private GameObject her;
        private TankController tank;
        private CharacterController body;
        private Collider[] solids;
        private AudioSource roll;
        private int grabbedFrame;

        private void Awake() => solids = GetComponentsInChildren<Collider>();

        public override int Priority => Held ? 3 : 1;
        public override string Hint => !Held ? "take the hand truck" : Load != null ? "set the statue down" : Near() != null ? "load the statue" : "leave the hand truck";
        public override InteractKind KindFor(Interactor who) => InteractKind.Act;
        public override string TextFor(Interactor who) => "";

        public override string Confirm(Interactor who)
        {
            if (!Held) return LastResult = Take(who.gameObject);
            if (Load != null) return LastResult = SetDown();
            HandTruckLoad near = Near();
            return LastResult = near != null ? Lift(near) : Leave();
        }

        private string Take(GameObject who)
        {
            her = who;
            tank = who.GetComponent<TankController>();
            body = who.GetComponent<CharacterController>();
            if (tank == null) return "truck:none";
            Held = true;
            grabbedFrame = Time.frameCount;
            tank.SetSlowWalk(true);
            foreach (Collider c in solids) if (c != null) c.enabled = false;
            Follow();
            RunTelemetry.Event("hand_truck", "take");
            return "truck:taken";
        }

        private string Leave()
        {
            Held = false;
            if (tank != null) tank.SetSlowWalk(false);
            foreach (Collider c in solids) if (c != null) c.enabled = true;
            Ground(transform);
            if (roll != null) Destroy(roll);
            RunTelemetry.Event("hand_truck", "leave");
            return "truck:left";
        }

        /// <summary>The nearest statue copy in front of the truck that is not on it.</summary>
        private HandTruckLoad Near()
        {
            HandTruckLoad best = null;
            float bestD = LoadReach;
            foreach (HandTruckLoad l in HandTruckLoad.All)
            {
                if (l == null || l == Load) continue;
                Vector3 d = l.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude >= bestD || Vector3.Dot(d.normalized, transform.forward) < 0.2f) continue;
                best = l;
                bestD = d.magnitude;
            }
            return best;
        }

        private string Lift(HandTruckLoad load)
        {
            Load = load;
            Loads++;
            load.Take(this);
            Sfx.Play(Sfx.PlinthSet, transform.position, 0.5f);
            RunTelemetry.Event("hand_truck", "load " + load.name);
            return "truck:loaded:" + load.name;
        }

        private string SetDown()
        {
            HandTruckLoad load = Load;
            Vector3 at = transform.position + transform.forward * SetDownAhead;
            // A wall in front: closer to the truck.
            if (Physics.Raycast(transform.position + Vector3.up * 0.8f, transform.forward, out RaycastHit hit, SetDownAhead + 0.4f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                at = transform.position + transform.forward * Mathf.Max(0.5f, hit.distance - 0.45f);
            Load = null;
            load.Release(at, transform.eulerAngles.y + 180f); // it faces her, as it stood
            RunTelemetry.Event("hand_truck", "set down " + load.name);
            return "truck:unloaded:" + load.name;
        }

        private void Update()
        {
            if (!Held) return;
            if (her == null || !her.activeInHierarchy) { Drop(); return; }
            bool busy = Time.frameCount > grabbedFrame + 2 && GameManager.Instance != null && GameManager.Instance.IsPlaying &&
                (GameInput.GetActionDown(InputManager.GameAction.Charge, KeyCode.Mouse0) || GameInput.GetActionDown(InputManager.GameAction.Defend, KeyCode.Mouse1) || GameInput.GetActionDown(InputManager.GameAction.Dodge, KeyCode.Space));
            if (busy) { Drop(); return; }
            tank.SetSlowWalk(true); // a short that ends puts the run back: the truck stays slow
        }

        private void Drop()
        {
            if (Load != null) SetDown();
            Leave();
        }

        private void LateUpdate()
        {
            if (!Held || her == null) return;
            Block();
            Follow();
        }

        /// <summary>The truck and its load stop at a wall: she does not push them through it.</summary>
        private void Block()
        {
            if (body == null) return;
            float reach = Ahead + (Load != null ? plate.z + Load.Radius : 0.35f);
            Vector3 from = her.transform.position + Vector3.up * 0.7f, way = her.transform.forward;
            foreach (RaycastHit h in Physics.SphereCastAll(from, 0.24f, way, reach, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
            {
                if (h.distance <= 0f || h.collider.transform.IsChildOf(transform) || h.collider.transform.IsChildOf(her.transform)) continue;
                if (Load != null && h.collider.transform.IsChildOf(Load.transform)) continue;
                if (h.collider.GetComponentInParent<HandTruckLoad>() != null && Load == null) continue; // she comes near a statue to load it
                body.Move(-way * Mathf.Min(0.12f, reach - h.distance));
                break;
            }
        }

        private void Follow()
        {
            Vector3 p = her.transform.position + her.transform.forward * Ahead;
            float yaw = her.transform.eulerAngles.y;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            Ground(transform);
            // Tilted back on its wheels while she moves.
            bool moving = tank.PlanarVelocity.sqrMagnitude > 0.05f;
            transform.rotation = Quaternion.Euler(moving ? -16f : 0f, yaw, 0f);
            if (moving && roll == null) roll = Sfx.Loop("gurney_roll", gameObject, 0.35f);
            else if (!moving && roll != null) { Destroy(roll); roll = null; }
            if (Load != null) Load.Ride(transform.TransformPoint(plate), transform.rotation);
        }

        private static void Ground(Transform t)
        {
            if (Physics.Raycast(t.position + Vector3.up * 1f, Vector3.down, out RaycastHit hit, 3f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<HandTruckLoad>() == null)
                t.position = new Vector3(t.position.x, hit.point.y, t.position.z);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (Held) Drop();
        }
    }
}
