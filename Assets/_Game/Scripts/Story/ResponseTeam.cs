using GlorifiedBody.Saving;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The response team of act 1 (DEMO_PLAN §3.4; round 732, CANON). Beat 14 in W9 is the turn: the vans in the yard and the PA call 1B
    /// ("Return to your assigned posts"). Its flag goes up at the end of the call. Before it, the guards mean to knock her out, and their
    /// death screen is "back to bed". After it, CONTROL recommends lethal force, and the guards shoot to kill: their killer id is
    /// guard_lethal_&lt;weapon&gt; (guard_lethal_pistol, guard_lethal_baton), so the death screen shows the row "guard_lethal" of the writer's
    /// death_screens.csv. Until that row exists, DeathScreenContent has a placeholder in code for it, never the "back to bed" row.
    /// </summary>
    public static class ResponseTeam
    {
        /// <summary>The PA call 1B is done (beat 14): the guards go to their posts, and they shoot to kill.</summary>
        public const string Call1BFlag = "demo_pa_1b";
        /// <summary>The class of a guard who shoots to kill, for the death screen (the row of death_screens.csv and death_lines.csv).</summary>
        public const string LethalGuardId = "guard_lethal";
        private const string GuardPrefix = "guard_";

        /// <summary>The guards shoot to kill now (after beat 14).</summary>
        public static bool Lethal => StoryFlags.Has(Call1BFlag);

        /// <summary>The killer id of a hit on her: after beat 14 a guard's id becomes guard_lethal_&lt;weapon&gt;. Other ids do not change.</summary>
        public static string KillerId(string killerId)
        {
            if (string.IsNullOrEmpty(killerId) || !Lethal) return killerId;
            if (killerId == "guard") return LethalGuardId;
            if (!killerId.StartsWith(GuardPrefix) || killerId.StartsWith(LethalGuardId)) return killerId;
            return LethalGuardId + "_" + killerId.Substring(GuardPrefix.Length);
        }
    }
}
