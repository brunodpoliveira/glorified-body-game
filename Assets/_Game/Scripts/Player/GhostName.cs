using System.Text.RegularExpressions;
using UnityEngine;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// The name Ghost (round 123, CANON: some scientists and nurses call her Ghost, and it confuses Lucy badly; PROPOSED in DEMO_PLAN
    /// §12: the first time she hears "Ghost", she stops for a beat and turns her head to the speaker; she cannot answer). The lines
    /// are the barks of barks.csv that name Ghost (the "talks to Ghost" rows of round 123, and the bargaining lab workers). The first
    /// one she hears, within HearRange, stops her for StopSeconds and turns her head to the speaker (at most MaxTurn degrees from her
    /// facing). Once a game: the flag heard_ghost is in the save. Numbers PROPOSED. The component comes on Lucy at the first line.
    /// </summary>
    public sealed class GhostName : MonoBehaviour
    {
        public const string HeardFlag = "heard_ghost";
        public const float StopSeconds = 1.2f, TurnSeconds = 0.3f, MaxTurn = 70f, HearRange = 14f;

        /// <summary>How many times she stopped for the name (the tests).</summary>
        public static int Reactions { get; private set; }

        public Transform Speaker { get; private set; }
        public bool Stopped => locked;
        /// <summary>The turn of her head now, degrees (+ to her right).</summary>
        public float HeadYaw { get; private set; }

        private float until, weight;
        private bool locked;
        private Transform head;
        private TankController tank;

        // BeforeSceneLoad: after the resets of SubsystemRegistration.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            Reactions = 0;
            Bark.Spoken -= OnSpoken;
            Bark.Spoken += OnSpoken;
        }

        /// <summary>The line names her Ghost (the word, any case of its first letter).</summary>
        public static bool NamesGhost(string line) => !string.IsNullOrEmpty(line) && Regex.IsMatch(line, @"\b[Gg]host\b");

        private static void OnSpoken(GameObject who, string line)
        {
            if (who == null || !NamesGhost(line) || StoryFlags.Has(HeardFlag)) return;
            GameObject her = GameObject.FindWithTag("Player");
            if (her == null || who == her || Vector3.Distance(her.transform.position, who.transform.position) > HearRange) return;
            GhostName g = her.GetComponent<GhostName>() ?? her.AddComponent<GhostName>();
            g.React(who.transform);
        }

        public void React(Transform speaker)
        {
            StoryFlags.Raise(HeardFlag);
            Speaker = speaker;
            until = Time.time + StopSeconds;
            Reactions++;
            if (tank == null) tank = GetComponent<TankController>();
            if (tank != null && !locked) { tank.LockMovement(true); locked = true; }
            RunTelemetry.Event("ghost_heard", speaker != null ? speaker.name : "-");
        }

        private void Awake()
        {
            tank = GetComponent<TankController>();
            Animator a = GetComponentInChildren<Animator>();
            if (a != null && a.isHuman) head = a.GetBoneTransform(HumanBodyBones.Head);
        }

        private void Update()
        {
            if (locked && Time.time >= until)
            {
                locked = false;
                if (tank != null) tank.LockMovement(false);
            }
            // The head turns to the speaker for the stop and a moment after, then back.
            bool turned = Speaker != null && Time.time < until + 0.6f;
            weight = Mathf.MoveTowards(weight, turned ? 1f : 0f, Time.deltaTime / TurnSeconds);
        }

        private void OnDisable()
        {
            if (locked && tank != null) tank.LockMovement(false);
            locked = false;
        }

        private void LateUpdate()
        {
            if (Speaker == null || weight <= 0f) { HeadYaw = 0f; return; }
            Vector3 to = Speaker.position - transform.position;
            to.y = 0f;
            float yaw = to.sqrMagnitude > 0.01f ? Mathf.Clamp(Vector3.SignedAngle(transform.forward, to, Vector3.up), -MaxTurn, MaxTurn) : 0f;
            HeadYaw = yaw * weight;
            if (head != null) head.rotation = Quaternion.AngleAxis(HeadYaw, Vector3.up) * head.rotation; // after the animator: the pose plus the turn
        }
    }
}
