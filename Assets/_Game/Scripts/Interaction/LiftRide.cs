using System.Collections;
using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The lift of the foyer (rounds 147 and 148: the locked place of the art puzzle, and the shortcut): the Interact key in
    /// the car or at the landing, with no question, rides to the other end: black, she stands at the object named
    /// destination, the picture comes back. It works only while the flag is up (the sorted plinths release the lift from the
    /// lockdown). Before that the key shows the lockdown message. Like a Dark Souls lift, it takes her back up to the ward.
    /// Round 778, the tower lifts: the things in the car ride with her (cargo): a statue copy or a crate she set down in the car,
    /// or holds there with mk_orzabal (the hold ends). Each keeps its place in the car: the arrival point of this end (car) is the
    /// reference, the arrival point of the other end is where it lands.
    /// </summary>
    public sealed class LiftRide : Interactable
    {
        [Tooltip("The object she stands at after the ride (by name: the two ends are on two floors of the world).")]
        public string destination = "";
        public string requiredFlag = "";
        [Tooltip("The words of the hint: \"take the lift up\".")]
        public string thing = "the lift";
        [TextArea] public string lockedText = "The lift does not answer. A screen over the button: LOCKDOWN.";
        [Tooltip("The things she can move that stand in this box ride with her. Null: she rides alone.")]
        public BoxCollider cargo;
        [Tooltip("The arrival point of this end: the reference of the cargo's place. Null: this object.")]
        public Transform car;

        /// <summary>The rides (the tests).</summary>
        public int Rides { get; private set; }
        /// <summary>The things that rode with her in all the rides (the tests).</summary>
        public int Carried { get; private set; }

        private static readonly Collider[] inCar = new Collider[64];

        private bool Open => string.IsNullOrEmpty(requiredFlag) || StoryFlags.Has(requiredFlag);

        public override string Hint => "take " + thing;
        public override InteractKind KindFor(Interactor who) => Open ? InteractKind.Act : InteractKind.Message;
        public override string TextFor(Interactor who) => Open ? "" : lockedText;

        public override string Confirm(Interactor who)
        {
            if (!Open) return "lift_locked:" + name;
            GameObject place = GameObject.Find(destination);
            TankController tank = who != null ? who.GetComponent<TankController>() : null;
            if (place == null || tank == null) return "lift_none:" + name;
            StartCoroutine(Ride(tank, place.transform));
            return "lift:" + name;
        }

        private IEnumerator Ride(TankController tank, Transform place)
        {
            Rides++;
            Sfx.Play(Sfx.DoorClose, transform.position, 0.8f);
            GlorifiedBody.UI.ScreenFade.Cover();
            if (cargo != null) Carry(tank.transform, place);
            tank.Teleport(place.position, place.eulerAngles.y);
            RunTelemetry.Event("lift_ride", $"{name}>{destination}");
            yield return new WaitForSeconds(0.6f);
            Sfx.Play(Sfx.DoorOpen, place.position, 0.8f);
            GlorifiedBody.UI.ScreenFade.In(0.6f);
        }

        /// <summary>The things in the cargo box go to the same place in the other car.</summary>
        private void Carry(Transform her, Transform place)
        {
            Transform from = car != null ? car : transform;
            Vector3 half = Vector3.Scale(cargo.size, cargo.transform.lossyScale) * 0.5f;
            int n = Physics.OverlapBoxNonAlloc(cargo.transform.TransformPoint(cargo.center), half, inCar, cargo.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            var moved = new System.Collections.Generic.HashSet<Transform>();
            for (int i = 0; i < n; i++)
            {
                Transform t = Mover(inCar[i]);
                if (t == null || t.IsChildOf(her) || her.IsChildOf(t) || !moved.Add(t)) continue;
                if (t.TryGetComponent(out GlorifiedBody.Combat.TelekinesisLift lift) && lift.IsLifted) lift.Release(her.gameObject);
                Vector3 p = place.TransformPoint(from.InverseTransformPoint(t.position));
                Quaternion q = place.rotation * Quaternion.Inverse(from.rotation) * t.rotation;
                if (t.TryGetComponent(out MovableProp prop)) prop.Place(p, q);
                else
                {
                    t.SetPositionAndRotation(p, q);
                    if (t.TryGetComponent(out Rigidbody body))
                    {
                        body.position = p;
                        body.rotation = q;
                        if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                    }
                }
                Carried++;
                RunTelemetry.Event("lift_cargo", $"{name}:{t.name}");
            }
        }

        /// <summary>A thing she can move: a prop the save keeps (MovableProp) or a prop of mk_orzabal with a body.</summary>
        private static Transform Mover(Collider c)
        {
            if (c == null) return null;
            MovableProp prop = c.GetComponentInParent<MovableProp>();
            if (prop != null) return prop.transform;
            GlorifiedBody.Combat.LockOnTargetable target = c.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>();
            return target != null && target.IsProp && c.attachedRigidbody != null ? c.attachedRigidbody.transform : null;
        }
    }
}
