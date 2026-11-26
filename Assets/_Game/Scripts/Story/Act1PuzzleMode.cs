using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The puzzle mode of act 1 (CANON, round 400, Bruno: "a version of act 1 with no enemies but doors locked to test the puzzles").
    /// When Act1 loads with Requested on: every armed figure and every sleeper goes, and what a figure carried lies on the floor where it
    /// stood. The doors, the locks, the flags, the beats and the puzzles work as in the game. The unarmed people stay: a puzzle needs
    /// them (the nurse of H4, the person mk_edgar sends). Nothing hurts her. The label and the INSERT key of the walk mode are on.
    /// Start: the main menu, TEST ROOMS, ACT 1: PUZZLES.
    /// </summary>
    public static class Act1PuzzleMode
    {
        /// <summary>The next load of Act1 is the puzzle mode (the menu button and the bot set it; the load clears it).</summary>
        public static bool Requested;
        /// <summary>The mode is on in the scene now.</summary>
        public static bool Active { get; private set; }
        public static int Removed, Dropped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Requested = false;
            Active = false;
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            Active = Requested && scene.name.StartsWith(Act1WalkMode.Scene);
            if (!Active) return;
            Requested = false;
            Apply(scene);
        }

        private static void Apply(Scene scene)
        {
            Removed = Dropped = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                // The figures stand already (EnemySpawn.Awake); the ones a flag shows later are still markers.
                foreach (EnemySpawn marker in root.GetComponentsInChildren<EnemySpawn>(true))
                {
                    if (!IsArmed(marker.kind)) continue;
                    if (marker.drop != null) { marker.drop.gameObject.SetActive(true); Dropped++; }
                    Object.Destroy(marker.gameObject);
                    Removed++;
                }
                foreach (SoldierBrain s in root.GetComponentsInChildren<SoldierBrain>(true))
                {
                    if (s.GetComponent<CivilianBrain>() != null) continue;
                    Drop(s.gameObject);
                    s.gameObject.SetActive(false);
                    Object.Destroy(s.gameObject);
                    Removed++;
                }
                foreach (Sleeper s in root.GetComponentsInChildren<Sleeper>(true)) { Object.Destroy(s.gameObject); Removed++; }
                foreach (TeamReinforcement t in root.GetComponentsInChildren<TeamReinforcement>(true)) t.enabled = false;
            }
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy != null) lucy.GetComponentInChildren<GlorifiedBody.Core.Health>()?.SetInvulnerable(true);
            var review = new GameObject("[Act1WalkReview]");
            SceneManager.MoveGameObjectToScene(review, scene);
            review.AddComponent<Act1WalkReview>();
            Debug.Log($"[Act1Puzzles] the puzzle mode: {Removed} armed figures out, {Dropped} of their items on the floor, every door and puzzle as in the game");
        }

        /// <summary>The kinds that fight (Resources/Enemies): all but the unarmed people.</summary>
        public static bool IsArmed(string kind) =>
            !(kind.StartsWith("labworker") && kind != "labworker_pistol" && kind != "labworker_knife" || kind.StartsWith("nurse") || kind.StartsWith("patient") || kind.StartsWith("surgeon") || kind.StartsWith("civilian") || kind.StartsWith("doctor"));

        private static void Drop(GameObject figure)
        {
            foreach (GlorifiedBody.Interaction.ItemCarrier c in figure.GetComponents<GlorifiedBody.Interaction.ItemCarrier>())
                if (c.Drop != null && !c.Dropped) { c.DropNow(); Dropped++; }
        }
    }
}
