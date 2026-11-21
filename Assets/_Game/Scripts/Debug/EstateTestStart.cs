using System.Collections;
using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;

namespace GlorifiedBody.DebugTools
{
    /// <summary>
    /// The start of ESTATE TEST (round 334: "add an isolated room to test it, same as sargon"): the flag mk_estate_unlocked goes up,
    /// she wears the guard outfit (150 HP) at StartHp, every MK bar at StartMk, mk_estate selected, and the figures named Body_*
    /// die where they stand (their bodies are the dead to drain). The living figure and the body in the next room stay as they are.
    /// mk_estate comes at the end of act 3, after mk_edgar (act 1) and mk_sargon (the end of act 2), so the room raises
    /// mk_edgar_unlocked and mk_sargon_unlocked too: she
    /// never shorts there (round 322), and the four deaths at the start do not fill a SHORT bar.
    /// Only in that room (EstateTestSetup puts it there); the demo never raises the flags.
    /// </summary>
    public sealed class EstateTestStart : MonoBehaviour
    {
        public const float StartHp = 30f, StartMk = 10f;
        public const string BodyPrefix = "Body_";
        /// <summary>The bodies are down and her bars are set (the tests and the bot wait for it).</summary>
        public static bool Ready { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Ready = false;

        private IEnumerator Start()
        {
            Ready = false;
            StoryFlags.Raise(PsychicPowers.EdgarFlag); // act 1's coda: she has mk_edgar by act 4
            StoryFlags.Raise(PsychicPowers.EstateFlag);
            StoryFlags.Raise(PsychicPowers.SargonFlag);
            yield return null;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy == null) yield break;
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            stats.SetOutfit(Resources.Load<OutfitProfile>("Outfits/outfit_guard"));
            yield return null;
            Health her = lucy.GetComponentInChildren<Health>();
            her.TakeDamage(Mathf.Max(0f, her.CurrentHealth - StartHp));
            foreach (PowerKind kind in new[] { PowerKind.Blast, PowerKind.Fire, PowerKind.Telekinesis, PowerKind.Domination }) stats.DebugSetMk(kind, StartMk);
            stats.ResetShort();
            powers.Select(PowerKind.Estate);

            // The figures spawn in their first frames: kill the Body_ ones when their health is there.
            float t0 = Time.realtimeSinceStartup;
            int left = -1;
            while (left != 0 && Time.realtimeSinceStartup - t0 < 5f)
            {
                left = 0;
                foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                {
                    if (!t.name.StartsWith(BodyPrefix) || t.parent == null || t.parent.name != "[Figures]") continue;
                    Health h = t.GetComponentInChildren<Health>();
                    if (h == null) { left++; continue; }
                    if (!h.IsDead) h.TakeDamage(h.MaxHealth * 4f);
                }
                yield return null;
            }
            yield return new WaitForSeconds(3f); // the ragdolls settle on the floor, their last words end
            stats.ResetShort();
            Ready = true;
        }
    }
}
