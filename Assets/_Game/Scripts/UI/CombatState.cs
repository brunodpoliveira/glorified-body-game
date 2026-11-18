using GlorifiedBody.Audio;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// "Combat" for the HUD and for the map (Bruno, round 254: "Combat or hunted", and the map "Same as the HUD"). The
    /// music state decides it: Combat (an enemy aims at her, or MusicDirector.CombatHoldSeconds after a hit from her or on
    /// her), Tension (an armed alerted enemy in her room or the next room hunts her), or a fight score (a set piece, the
    /// brain). With no music director (a bare test scene), an enemy that aims at her counts.
    /// </summary>
    public static class CombatState
    {
        /// <summary>Tests only: forces the answer. Null lets the game decide.</summary>
        public static bool? Override;

        public static bool Now
        {
            get
            {
                if (Override.HasValue) return Override.Value;
                MusicDirector music = MusicDirector.Instance;
                if (music != null) return music.State == MusicState.Combat || music.State == MusicState.Tension || music.InFight;
                return ShooterScheduler.ActiveCount > 0;
            }
        }
    }
}
