using System.Collections;
using UnityEngine;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;

namespace GlorifiedBody.DebugTools
{
    /// <summary>
    /// The start of SARGON TEST (round 324: "test it in an isolated room"): the flags mk_edgar_unlocked (act 1) and
    /// mk_sargon_unlocked go up, every MK bar (mk_edgar's too) goes to 0 and mk_sargon is selected, so the room shows the attack she has left when every bar is empty. Only in that
    /// room (SargonTestSetup puts it there); the demo never raises the flag.
    /// </summary>
    public sealed class SargonTestStart : MonoBehaviour
    {
        private IEnumerator Start()
        {
            StoryFlags.Raise(PsychicPowers.EdgarFlag); // mk_edgar comes in the coda of act 1: by the end of act 2 she has it
            StoryFlags.Raise(PsychicPowers.SargonFlag);
            yield return null; // her components woke
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy == null) yield break;
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            if (stats != null)
            {
                stats.EmptyMk();
                stats.ResetShort();
            }
            if (powers != null) powers.Select(PowerKind.Sargon);
        }
    }
}
