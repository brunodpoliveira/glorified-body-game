using UnityEngine;

namespace GlorifiedBody.Saving
{
    /// <summary>
    /// The time on the LED face of a save machine (round 228: "the game draws the time on it later"; sweep item 17): the play time of
    /// the run, HH:MM, red digits, the colon blinks once a second. The play time: the time of the save it came from
    /// (SaveSystem.PlaySeconds) plus the time since this level loaded. What the face shows is PROPOSED (the play time, as the save
    /// rooms of the old survival horror games).
    /// </summary>
    [RequireComponent(typeof(TextMesh))]
    public sealed class SaveMachineClock : MonoBehaviour
    {
        private TextMesh text;
        private float loadedAt;
        private int shownMinute = -1;
        private bool shownColon;

        private void Awake()
        {
            text = GetComponent<TextMesh>();
            loadedAt = Time.time;
        }

        public static string Format(float seconds, bool colon)
        {
            int minutes = Mathf.Max(0, Mathf.FloorToInt(seconds / 60f));
            return $"{minutes / 60 % 100:00}{(colon ? ":" : " ")}{minutes % 60:00}";
        }

        private void Update()
        {
            float seconds = SaveSystem.PlaySeconds + (Time.time - loadedAt);
            int minute = Mathf.FloorToInt(seconds / 60f);
            bool colon = Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0;
            if (minute == shownMinute && colon == shownColon) return;
            shownMinute = minute;
            shownColon = colon;
            text.text = Format(seconds, colon);
        }
    }
}
