using System.Collections;
using GlorifiedBody.Core;
using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The talk of a post (round 733: the two guards of the W2 lift landing, game/barks.csv "W2 post: ..."). EnemySpawn adds it with
    /// barkPrefix, and BarkVoice.SituationPrefix makes the usual calls (spots Lucy, fires, hit, partner down) play the post's own rows. This
    /// adds the two situations that only a post has:
    /// - "holds the post": he lets an alert pass to hold his post (SoldierBrain.PostHeld goes up), at most once in HoldGap.
    /// - "idle": the two of the post talk low while neither is alerted and she is near enough to hear (the same room or next door, within
    ///   HearRange). A row is two voices, "A — B": the first guard of the group says A, his partner says B. Only one guard of a pair starts
    ///   it (the first one alive in the group), at most once in IdleGap.
    /// </summary>
    public sealed class PostBarks : MonoBehaviour
    {
        public const float HoldGap = 10f, IdleGap = 28f, FirstIdleAfter = 4f, HearRange = 16f, CheckGap = 0.5f;
        public const string TwoVoices = " — ";

        public int HoldsSaid { get; private set; }
        public int IdleSaid { get; private set; }
        /// <summary>The last idle line, both halves (the tests).</summary>
        public string LastIdle { get; private set; } = "";

        private SoldierBrain brain;
        private BarkVoice voice;
        private int heldSeen;
        private float nextHold, nextIdle, nextCheck;
        private bool talking;

        private void Start()
        {
            brain = GetComponent<SoldierBrain>();
            voice = BarkVoice.Of(gameObject);
            nextIdle = Time.time + FirstIdleAfter;
        }

        private void Update()
        {
            if (brain == null || voice == null || Time.time < nextCheck) return;
            nextCheck = Time.time + CheckGap;
            if (Dead(brain)) return;
            if (brain.PostHeld > heldSeen)
            {
                heldSeen = brain.PostHeld;
                if (Time.time >= nextHold && BarkBook.Say(gameObject, BarkSituation.HoldsThePost, 2.4f))
                {
                    nextHold = Time.time + HoldGap;
                    HoldsSaid++;
                }
            }
            if (!talking && Time.time >= nextIdle && !brain.Alerted && Leads()) TryIdle();
        }

        private static bool Dead(SoldierBrain b) => b == null || b.Current == SoldierBrain.Phase.Dead || (b.TryGetComponent(out Health h) && h.IsDead);

        /// <summary>The first living post guard of the group starts the talk.</summary>
        private bool Leads()
        {
            Transform group = transform.parent;
            if (group == null) return true;
            foreach (Transform t in group)
                if (t.TryGetComponent(out PostBarks p) && !Dead(p.GetComponent<SoldierBrain>())) return p == this;
            return true;
        }

        private PostBarks Partner()
        {
            Transform group = transform.parent;
            if (group == null) return null;
            foreach (Transform t in group)
                if (t != transform && t.TryGetComponent(out PostBarks p) && !Dead(p.GetComponent<SoldierBrain>()) && !p.GetComponent<SoldierBrain>().Alerted) return p;
            return null;
        }

        private void TryIdle()
        {
            GameObject her = GameObject.FindWithTag("Player");
            if (her == null) return;
            Vector3 at = her.transform.position;
            if ((at - transform.position).sqrMagnitude > HearRange * HearRange || !GlorifiedBody.Rooms.Room.Hear(transform.position, at)) return;
            PostBarks partner = Partner();
            if (partner == null) return;
            nextIdle = Time.time + IdleGap;
            string line = voice.Next(BarkSituation.Idle);
            if (string.IsNullOrEmpty(line)) return;
            StartCoroutine(Idle(line, partner));
        }

        private IEnumerator Idle(string line, PostBarks partner)
        {
            talking = true;
            LastIdle = line;
            IdleSaid++;
            int cut = line.IndexOf(TwoVoices, System.StringComparison.Ordinal);
            string first = cut > 0 ? line.Substring(0, cut).Trim() : line;
            string second = cut > 0 ? line.Substring(cut + TwoVoices.Length).Trim() : "";
            float a = Subtitles.SubtitleService.ReadSeconds(first);
            Bark.Say(gameObject, first, a);
            yield return new WaitForSeconds(a + 0.3f);
            if (second.Length > 0 && partner != null && !Dead(partner.brain) && !partner.brain.Alerted)
                Bark.Say(partner.gameObject, second, Subtitles.SubtitleService.ReadSeconds(second));
            talking = false;
        }
    }
}
