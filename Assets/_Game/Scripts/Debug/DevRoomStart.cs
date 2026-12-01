using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.DebugTools
{
    /// <summary>
    /// A manual test from one room of the act 1 level (Bruno, 2026-11-15: "get the player dragged to the dining hall so i won't
    /// have to test the whole level"; the Act1 scene since 2026-11-21, when the Demo scene was retired). It loads Act1, skips the opening (the wake, the frame), refills her as F7 does, and puts
    /// her at the point in that room. Every figure outside that room is parked (inactive): with the rooms before it still full,
    /// the gunfire of the hall called G2's four, and G2's gunfire called G5's four (Bruno, 2026-11-16: "at least 12 enemies").
    /// Dev only: the TEST ROOMS column of the main menu.
    /// </summary>
    public sealed class DevRoomStart : MonoBehaviour
    {
        public const string World = GlorifiedBody.UI.MainMenuUI.Act1Scene; // the act 1 level (2026-11-21: the Demo scene is retired)
        public const string WakeFlag = "demo_h1_wake";
        /// <summary>The longest wait for the level (a cold editor load of Act1 is 45 to 80 s), then for the opening to end.</summary>
        public const float LoadCap = 300f, OpeningCap = 60f;

        private string roomId;
        private Vector3 local;
        private float yaw;

        /// <summary>Loads Act1 (the practice beach first) and puts her in the room, at the point in metres from the room's origin (the same as DiningHallTests).</summary>
        public static void Begin(string roomId, Vector3 planPoint, float yaw)
        {
            var go = new GameObject("[DevRoomStart]");
            DontDestroyOnLoad(go);
            DevRoomStart start = go.AddComponent<DevRoomStart>();
            start.roomId = roomId;
            start.local = planPoint;
            start.yaw = yaw;
            GameManager.Instance?.LoadLevelWithPractice(World); // round 553: the practice beach first, as CONTINUE and LOAD
            start.StartCoroutine(start.Run());
        }

        private IEnumerator Run()
        {
            float t0 = Time.realtimeSinceStartup;
            while (!(SceneManager.GetActiveScene().name == World && GameManager.Instance != null && GameManager.Instance.IsPlaying))
            {
                // 2026-11-30: a cold load of Act1 took 77 s in the editor (level_ms 60212), and the 60 s cap sent her to H1.
                // The load under the practice beach can be long on a cold editor: the cap counts from the switch to the level (round 558).
                if (GlorifiedBody.UI.LoadingScreen.Practicing) t0 = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - t0 > LoadCap) { Fail($"the act 1 level did not load in {LoadCap:0} s"); yield break; }
                yield return null;
            }
            yield return null;
            // The opening: skip the wake, let the frame go.
            t0 = Time.realtimeSinceStartup;
            while (!(StoryFlags.Has(WakeFlag) && !CutscenePlayer.IsPlaying && Time.timeScale > 0f))
            {
                if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
                GlorifiedBody.Interaction.UprightRestraint.FreeAll();
                if (Time.realtimeSinceStartup - t0 > OpeningCap) { Fail($"the opening did not end in {OpeningCap:0} s"); yield break; }
                yield return null;
            }
            yield return null;
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            GlorifiedBody.Rooms.Room room = GlorifiedBody.Rooms.Room.Of(roomId);
            if (lucy == null || room == null) { Fail(lucy == null ? "no Lucy" : "no room " + roomId); yield break; }
            int parked = Park(room);
            // The frame leaves her with MK 0 and SHORT 90: the F7 refill (HP, MK, SHORT 0, two drugs of each).
            DebugCheatKeys cheats = FindFirstObjectByType<DebugCheatKeys>();
            if (cheats == null || !cheats.Refill()) lucy.GetComponent<PsychicStats>()?.RefillAll();
            Vector3 at = room.transform.position + local;
            lucy.GetComponent<TankController>().Teleport(at, yaw);
            yield return null;
            // A checkpoint here (2026-11-16: Restart loads only checkpoints, and with none the level starts over at H1). A load
            // brings the parked figures back, so this object stays for the session and parks them again after each load.
            SaveSystem.SaveCheckpoint(SaveSystem.PoseSpot(at, yaw));
            SceneManager.sceneLoaded += OnLoaded;
            Debug.Log($"[DevRoomStart] she starts in {roomId} at {local}, {parked} figures of other rooms parked, a checkpoint saved.");
        }

        /// <summary>Every figure outside the room goes inactive. The count.</summary>
        private static int Park(GlorifiedBody.Rooms.Room room)
        {
            int parked = 0;
            foreach (GlorifiedBody.Interaction.FeedableBody figure in FindObjectsByType<GlorifiedBody.Interaction.FeedableBody>(FindObjectsSortMode.None))
            {
                if (GlorifiedBody.Rooms.Room.At(figure.transform.position) == room) continue;
                figure.gameObject.SetActive(false);
                parked++;
            }
            return parked;
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnLoaded;

        private void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != World) { Destroy(gameObject); return; } // the menu: the session of the dev start ends
            StartCoroutine(ParkAgain());
        }

        /// <summary>After a load of the checkpoint: the figures spawn at the room's load, then they go inactive again.</summary>
        private IEnumerator ParkAgain()
        {
            float t0 = Time.realtimeSinceStartup;
            while (!(GameManager.Instance != null && GameManager.Instance.IsPlaying) && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            yield return new WaitForSecondsRealtime(0.5f); // the markers spawn their figures, and the load applies the rooms
            GlorifiedBody.Rooms.Room room = GlorifiedBody.Rooms.Room.Of(roomId);
            if (room != null) Debug.Log($"[DevRoomStart] after the load: {Park(room)} figures of other rooms parked again.");
        }

        private void Fail(string why)
        {
            Debug.LogWarning("[DevRoomStart] " + why + ": she stays where she is.");
            Destroy(gameObject);
        }
    }
}
