using UnityEngine;
using GlorifiedBody.Core;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// A dummy's place on the practice beach (round 533, Bruno's pick: "stand, take hits, come back"). The dummy stands and takes
    /// every power, with the gore and the throws. Some seconds after its death (or when the death took its object), the body goes and
    /// a new dummy stands here. The copy comes from the dummy before any script of the scene wakes (the early order), and waits under
    /// an inactive holder. The place is its own object, so the death of a dummy never takes the watch with it.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class PracticeDummy : MonoBehaviour
    {
        public const float BackAfter = 4f;

        [Tooltip("The dummy of this place (the scene builder sets it).")]
        public GameObject dummy;

        private GameObject template;
        private Transform hold;
        private Health health;
        private float deadFor;

        /// <summary>Dummies that came back (the tests).</summary>
        public static int Returns { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Returns = 0;

        private void Awake()
        {
            if (dummy == null) return;
            var holder = new GameObject("Copy");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false); // the copy under it does not wake
            hold = holder.transform;
            template = Instantiate(dummy, dummy.transform.position, dummy.transform.rotation, hold);
            template.name = dummy.name;
        }

        private void Update()
        {
            if (template == null) return;
            if (dummy != null && health == null) health = dummy.GetComponent<Health>();
            bool gone = dummy == null || (health != null && health.IsDead);
            if (!gone) { deadFor = 0f; return; }
            deadFor += Time.deltaTime;
            if (deadFor < BackAfter) return;
            if (dummy != null) Destroy(dummy); // the body goes (the cut pieces on the sand stay)
            GameObject fresh = Instantiate(template, template.transform.position, template.transform.rotation); // wakes at the root, as new
            fresh.name = template.name;
            dummy = fresh;
            health = null;
            deadFor = 0f;
            Returns++;
        }
    }
}
