using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// mk_estate, the drain of the dead (CANON, rounds 325 to 334: "will extract all mk+ hp from all bodies in room. can be only
    /// be done once per body ... replaces feeding"). One use takes, from every dead body in her room that it has not taken
    /// before:
    ///   the HP the feed gives for that body (FeedableBody.Left: the feed table by rank, civilians most, the difficulty's
    ///     MENDING; a body she fed on before gives what is left), into her HP up to her maximum;
    ///   a fixed MK for each body, the same for every body (MkPerBody, PROPOSED 40), shared out to the four MK bars
    ///     (PsychicStats.ShareMk: equal parts, a full bar passes its part on). mk_sargon and mk_estate have no bar.
    /// The room: the Room volume she stands in (Room.At, the volumes the fixed cameras and RoomTracker use). A body counts
    /// when its hips are in that volume. A scene with no Room volumes (or her outside every one): the bodies within
    /// NoRoomRadius. The living give nothing (round 326: the dead only). A drained body greys and gives nothing again.
    /// Each drained body sends a red streak into her chest (EstateStreak), a placeholder look. The power is free: no MK and no HP
    /// (CANON, round 337).
    /// </summary>
    public static class Estate
    {
        /// <summary>The MK of one body, shared to the four bars (round 328: "fixed MK"). PROPOSED.</summary>
        public const float MkPerBody = 40f;
        /// <summary>The reach with no room volume, metres. PROPOSED.</summary>
        public const float NoRoomRadius = 10f;

        /// <summary>What one use took.</summary>
        public struct Haul
        {
            public int bodies;
            public float hp;   // the HP the bodies gave (before her maximum cut it)
            public float healed; // the HP she gained
            public float mk;   // the MK the bars took
        }

        /// <summary>The dead bodies the power would take now, from where she stands.</summary>
        public static List<FeedableBody> BodiesFor(Vector3 her)
        {
            var list = new List<FeedableBody>();
            Room room = Room.Any ? Room.At(her) : null;
            foreach (FeedableBody body in Object.FindObjectsByType<FeedableBody>(FindObjectsSortMode.None))
            {
                if (body == null || !body.IsDead || body.Drained) continue;
                Vector3 at = body.Point;
                if (room != null) { if (!room.Contains(at, 0.05f)) continue; }
                else if ((at - her).sqrMagnitude > NoRoomRadius * NoRoomRadius) continue;
                list.Add(body);
            }
            return list;
        }

        /// <summary>Takes the HP and the MK of the dead in her room. Each body once.</summary>
        public static Haul Drain(GameObject her)
        {
            var haul = new Haul();
            if (her == null) return haul;
            Health health = her.GetComponentInChildren<Health>();
            PsychicStats stats = her.GetComponent<PsychicStats>();
            Vector3 chest = her.transform.position + Vector3.up * GlorifiedBody.Characters.Body.ChestHeight;
            foreach (FeedableBody body in BodiesFor(her.transform.position))
            {
                haul.hp += body.Drain();
                haul.bodies++;
                EstateStreak.Show(body.Point + Vector3.up * 0.2f, chest);
            }
            if (haul.bodies == 0) return haul;
            if (health != null && !health.IsDead)
            {
                float before = health.CurrentHealth;
                health.Heal(haul.hp);
                haul.healed = health.CurrentHealth - before;
            }
            if (stats != null) haul.mk = stats.ShareMk(MkPerBody * haul.bodies);
            GlorifiedBody.Audio.Sfx.Play(GlorifiedBody.Audio.Sfx.FeedBite, chest, 0.8f);
            return haul;
        }
    }

    /// <summary>The look of mk_estate (a placeholder): a red streak from a body into her chest that fades in Seconds.</summary>
    public sealed class EstateStreak : MonoBehaviour
    {
        public const float Seconds = 1.4f;
        public static readonly Color Red = new Color(1f, 0.353f, 0.353f); // the mk_estate colour, #FF5A5A (round 331)
        private LineRenderer line;
        private float age;
        private Vector3 from, to;

        /// <summary>The streaks shown so far (the tests).</summary>
        public static int Shown { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Shown = 0;

        public static EstateStreak Show(Vector3 from, Vector3 to)
        {
            var go = new GameObject("EstateStreak");
            EstateStreak streak = go.AddComponent<EstateStreak>();
            streak.from = from;
            streak.to = to;
            streak.line = go.AddComponent<LineRenderer>();
            streak.line.positionCount = 12;
            streak.line.useWorldSpace = true;
            streak.line.widthMultiplier = 0.06f;
            streak.line.numCapVertices = 2;
            streak.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader != null) streak.line.material = new Material(shader) { color = Red };
            streak.line.startColor = streak.line.endColor = Red;
            streak.Place(0f);
            Shown++;
            return streak;
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= Seconds) { Destroy(gameObject); return; }
            Place(age / Seconds);
        }

        // A low arc up from the body into her; it thins as it fades.
        private void Place(float t)
        {
            for (int i = 0; i < line.positionCount; i++)
            {
                float k = i / (float)(line.positionCount - 1);
                Vector3 p = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.6f;
                p += Random.insideUnitSphere * 0.03f;
                line.SetPosition(i, p);
            }
            line.widthMultiplier = Mathf.Lerp(0.08f, 0.01f, t);
        }
    }
}
