using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The turn of the soldiers, frame by frame (Bruno, 2026-12-01, round 557: "the animations after they fire make the soldiers twist
    /// and turn around themselves in a very unnatural way"). For each watched soldier: the root yaw and its rate, where in the frame
    /// the root turned (physics, Update, the animator, LateUpdate), the hips and the shoulders against the root (from the leg and arm
    /// bones, so any rig reads the same), the brain and gun states, the agent, the clips, the shots. Flags: a rate over RateLimit, a
    /// turn over TurnLimit within TurnWindow, a chest twist over TwistLimit, FlipLimit reversals of a fast turn within one second (each within FlipGap of the fast turn the other way).
    /// The spin bot (SpinPlaythrough) and the guard test (SoldierSpinTests) read it.
    /// </summary>
    public sealed class SpinMeter
    {
        public const float RateLimit = 360f;   // deg/s, one frame
        public const float TurnLimit = 90f;    // deg of root turn ...
        public const float TurnWindow = 0.5f;  // ... within this many seconds
        public const float TwistLimit = 60f;   // deg, the shoulders off the root
        public const float FlipRate = 180f;    // deg/s: a turn this fast counts for a reversal (a path curve turns under it)
        public const float FlipGap = 0.2f;     // s: ... when the fast turn the other way was this recent (a jitter, not a slalom on the path)
        public const int FlipLimit = 3;        // reversals within a second

        public sealed class Watch
        {
            public SoldierBrain brain;
            public string name;
            public Animator animator;
            public NavMeshAgent agent;
            public Rigidbody body;
            public Transform hipsL, hipsR, armL, armR;
            public float yawEarly, yawPrevLate, yawAfterUpdate, yawAfterAnim, unwrapped;
            public bool havePrev;
            public int shots, rounds;
            public float lastShotTime = -99f;
            public readonly List<(float t, float yaw)> history = new List<(float, float)>();
            public readonly List<(float t, int sign)> reversals = new List<(float, int)>();
            public int lastSign;
            public float lastFastTime = -99f;
            // The worst of the run
            public float maxRate, maxTurn, maxTwist, maxHips;
            public int maxFlips;
            public string lastRow;
            public string flags = "";
        }

        public readonly List<Watch> watches = new List<Watch>();
        public readonly StringBuilder rows = new StringBuilder(Header);
        public int Frame { get; private set; }
        public string RoomId = "";
        /// <summary>Flags of the frame just measured: (watch, reason).</summary>
        public readonly List<(Watch w, string reason)> NewFlags = new List<(Watch, string)>();
        /// <summary>Only count flags this long after a shot of that soldier (negative: always).</summary>
        public float AfterShotWindow = -1f;
        public int FlagFrames { get; private set; }

        public const string Header = "frame\tt\troom\tsoldier\tweapon\tbrain\tgun\traised\thold_fire\tshot\tsince_shot\tyaw\trate\tturn05\td_phys\td_update\td_anim\td_late\thips_twist\tchest_twist\tspeed\tdesired\tupd_rot\troot_motion\tkinematic\tanim_on\tclip0\tclips\tflips\tflags\n";

        public void Add(SoldierBrain brain)
        {
            if (brain == null || watches.Exists(w => w.brain == brain)) return;
            var w = new Watch { brain = brain, name = brain.name };
            w.animator = brain.GetComponentInChildren<Animator>();
            brain.TryGetComponent(out w.agent);
            brain.TryGetComponent(out w.body);
            if (w.animator != null && w.animator.isHuman)
            {
                w.hipsL = w.animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                w.hipsR = w.animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                w.armL = w.animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                w.armR = w.animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }
            w.shots = brain.Gun != null ? brain.Gun.ShotsFired : 0;
            w.rounds = brain.Gun != null ? brain.Gun.RoundsFired : 0;
            watches.Add(w);
        }

        public void Clear() => watches.Clear();

        private static float Yaw(Transform t) => t.eulerAngles.y;

        /// <summary>The first script of the frame (after physics).</summary>
        public void Early()
        {
            foreach (Watch w in watches) if (w.brain != null) w.yawEarly = Yaw(w.brain.transform);
        }

        /// <summary>The last Update of the frame (after the brain and the gun's FaceYaw).</summary>
        public void AfterUpdate()
        {
            foreach (Watch w in watches) if (w.brain != null) w.yawAfterUpdate = Yaw(w.brain.transform);
        }

        /// <summary>The first LateUpdate (after the animator and its root motion).</summary>
        public void AfterAnimation()
        {
            foreach (Watch w in watches) if (w.brain != null) w.yawAfterAnim = Yaw(w.brain.transform);
        }

        /// <summary>The last LateUpdate (after the gun's pose turned the chest): measure, flag, write the row.</summary>
        public void Late(bool writeRows)
        {
            Frame++;
            NewFlags.Clear();
            float t = Time.time, dt = Time.deltaTime;
            if (dt <= 0f) return;
            foreach (Watch w in watches)
            {
                if (w.brain == null) continue;
                Transform root = w.brain.transform;
                DummyShooter gun = w.brain.Gun;
                bool dead = w.brain.Current == SoldierBrain.Phase.Dead || (w.brain.Body != null && w.brain.Body.IsDead);
                float yaw = Yaw(root);
                float dPhys = w.havePrev ? Mathf.DeltaAngle(w.yawPrevLate, w.yawEarly) : 0f;
                float dUpdate = Mathf.DeltaAngle(w.yawEarly, w.yawAfterUpdate);
                float dAnim = Mathf.DeltaAngle(w.yawAfterUpdate, w.yawAfterAnim);
                float dLate = Mathf.DeltaAngle(w.yawAfterAnim, yaw);
                float step = w.havePrev ? Mathf.DeltaAngle(w.yawPrevLate, yaw) : 0f;
                w.unwrapped = w.havePrev ? w.unwrapped + step : yaw;
                w.yawPrevLate = yaw;
                w.havePrev = true;
                float rate = step / dt;

                bool shot = false;
                if (gun != null)
                {
                    if (gun.ShotsFired != w.shots || gun.RoundsFired != w.rounds) { shot = true; w.lastShotTime = t; }
                    w.shots = gun.ShotsFired;
                    w.rounds = gun.RoundsFired;
                }
                float since = t - w.lastShotTime;

                w.history.Add((t, w.unwrapped));
                while (w.history.Count > 0 && t - w.history[0].t > TurnWindow) w.history.RemoveAt(0);
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var h in w.history) { lo = Mathf.Min(lo, h.yaw); hi = Mathf.Max(hi, h.yaw); }
                float turn = hi - lo;

                int sign = Mathf.Abs(rate) >= FlipRate ? (rate > 0f ? 1 : -1) : 0;
                if (sign != 0)
                {
                    if (w.lastSign != 0 && sign != w.lastSign && t - w.lastFastTime <= FlipGap) w.reversals.Add((t, sign));
                    w.lastSign = sign;
                    w.lastFastTime = t;
                }
                while (w.reversals.Count > 0 && t - w.reversals[0].t > 1f) w.reversals.RemoveAt(0);
                int flips = w.reversals.Count;

                Vector3 fwd = Vector3.ProjectOnPlane(root.forward, Vector3.up);
                float hips = Facing(w.hipsL, w.hipsR, fwd), chest = Facing(w.armL, w.armR, fwd);

                string flags = "";
                bool counts = !dead && (AfterShotWindow < 0f || since <= AfterShotWindow);
                if (counts)
                {
                    if (Mathf.Abs(rate) > RateLimit) flags += "rate,";
                    if (turn > TurnLimit) flags += "turn,";
                    if (Mathf.Abs(chest) > TwistLimit) flags += "twist,";
                    if (flips >= FlipLimit) flags += "flip,";
                    if (flags.Length > 0)
                    {
                        FlagFrames++;
                        // A new flag: none of its kinds in the last frame.
                        foreach (string k in flags.TrimEnd(',').Split(','))
                            if (!w.flags.Contains(k)) NewFlags.Add((w, k));
                    }
                    w.maxRate = Mathf.Max(w.maxRate, Mathf.Abs(rate));
                    w.maxTurn = Mathf.Max(w.maxTurn, turn);
                    w.maxTwist = Mathf.Max(w.maxTwist, Mathf.Abs(chest));
                    w.maxHips = Mathf.Max(w.maxHips, Mathf.Abs(hips));
                    w.maxFlips = Mathf.Max(w.maxFlips, flips);
                }
                w.flags = flags;
                if (!writeRows) continue;

                Vector3 v = w.agent != null && w.agent.enabled ? w.agent.velocity : Vector3.zero;
                Vector3 dv = w.agent != null && w.agent.enabled && w.agent.isOnNavMesh ? w.agent.desiredVelocity : Vector3.zero;
                string clip0 = "-", clips = "";
                if (w.animator != null && w.animator.isActiveAndEnabled)
                {
                    clip0 = TopClip(w.animator, 0);
                    for (int l = 1; l < w.animator.layerCount; l++)
                        if (w.animator.GetLayerWeight(l) > 0.01f)
                        {
                            string c = TopClip(w.animator, l);
                            if (c != "-") clips += w.animator.GetLayerName(l) + ":" + c + "|";
                        }
                }
                var ci = CultureInfo.InvariantCulture;
                w.lastRow = string.Join("\t",
                    Frame.ToString(ci), t.ToString("0.000", ci), RoomId, w.name,
                    gun != null ? gun.WeaponKind.ToString() : "-", w.brain.Current.ToString(),
                    gun != null ? gun.Current.ToString() : "-", gun != null && gun.GunRaised ? "1" : "0", gun != null && gun.HoldFire ? "1" : "0",
                    shot ? "1" : "0", Mathf.Min(since, 99f).ToString("0.00", ci),
                    yaw.ToString("0.0", ci), rate.ToString("0", ci), turn.ToString("0", ci),
                    dPhys.ToString("0.0", ci), dUpdate.ToString("0.0", ci), dAnim.ToString("0.0", ci), dLate.ToString("0.0", ci),
                    hips.ToString("0", ci), chest.ToString("0", ci),
                    new Vector3(v.x, 0f, v.z).magnitude.ToString("0.00", ci), new Vector3(dv.x, 0f, dv.z).magnitude.ToString("0.00", ci),
                    w.agent != null && w.agent.enabled && w.agent.updateRotation ? "1" : "0",
                    w.animator != null && w.animator.applyRootMotion ? "1" : "0",
                    w.body != null && w.body.isKinematic ? "1" : "0",
                    w.animator != null && w.animator.isActiveAndEnabled ? "1" : "0",
                    clip0, clips.Length > 0 ? clips.TrimEnd('|') : "-", flips.ToString(ci), flags.Length > 0 ? flags.TrimEnd(',') : "-");
                rows.Append(w.lastRow).Append('\n');
            }
        }

        /// <summary>The signed yaw of a body part (the line from the left bone to the right bone, turned to its front) off the root.</summary>
        public static float Facing(Transform left, Transform right, Vector3 rootForward)
        {
            if (left == null || right == null || rootForward.sqrMagnitude < 1e-6f) return 0f;
            Vector3 side = Vector3.ProjectOnPlane(right.position - left.position, Vector3.up);
            if (side.sqrMagnitude < 1e-6f) return 0f;
            Vector3 front = Vector3.Cross(side.normalized, Vector3.up);
            return Vector3.SignedAngle(rootForward.normalized, front, Vector3.up);
        }

        private static readonly List<AnimatorClipInfo> clipBuffer = new List<AnimatorClipInfo>();

        private static string TopClip(Animator a, int layer)
        {
            clipBuffer.Clear();
            a.GetCurrentAnimatorClipInfo(layer, clipBuffer);
            float best = 0f;
            string name = "-";
            foreach (AnimatorClipInfo c in clipBuffer)
                if (c.clip != null && c.weight > best) { best = c.weight; name = c.clip.name; }
            if (a.IsInTransition(layer)) name += ">";
            return name;
        }

        public string Summary()
        {
            var sb = new StringBuilder();
            foreach (Watch w in watches)
                sb.Append($"{w.name}: rate {w.maxRate:0} deg/s, turn {w.maxTurn:0} deg in {TurnWindow} s, chest {w.maxTwist:0} deg, hips {w.maxHips:0} deg, flips {w.maxFlips}; ");
            return sb.ToString();
        }

        /// <summary>The probe components: the first Update and LateUpdate of the frame, and the last.</summary>
        [DefaultExecutionOrder(-32000)]
        public sealed class EarlyProbe : MonoBehaviour
        {
            public SpinMeter meter;
            private void Update() => meter?.Early();
            private void LateUpdate() => meter?.AfterAnimation();
        }

        [DefaultExecutionOrder(32000)]
        public sealed class LateProbe : MonoBehaviour
        {
            public SpinMeter meter;
            public bool writeRows = true;
            public System.Action afterMeasure;
            private void Update() => meter?.AfterUpdate();
            private void LateUpdate()
            {
                meter?.Late(writeRows);
                afterMeasure?.Invoke();
            }
        }

        /// <summary>One object with both probes on it.</summary>
        public static SpinMeter Attach(GameObject host, bool writeRows, System.Action afterMeasure = null)
        {
            var meter = new SpinMeter();
            host.AddComponent<EarlyProbe>().meter = meter;
            LateProbe late = host.AddComponent<LateProbe>();
            late.meter = meter;
            late.writeRows = writeRows;
            late.afterMeasure = afterMeasure;
            return meter;
        }
    }
}
