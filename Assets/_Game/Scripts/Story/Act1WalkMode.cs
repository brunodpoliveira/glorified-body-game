using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The walk mode of the real level (Bruno, round 280: "do a walkthrough with the rooms not crowded in (i.e no enemies and all
    /// doors unlocked, no scripts). maybe setup a walkmode for me to review"). When Act1 loads with Requested on: no figure of any
    /// kind, every door open, no beat, no trigger, no cutscene, no alarm, the tube of the Hold out (EXTEND) so she walks from the
    /// airlock to the landing, Lucy in H1, free, and nothing hurts her. The fixed cameras and their zones work as in play.
    /// Start: the main menu, TEST ROOMS, ACT 1: WALK (the dev build); a bot: tools/unity.sh play Act1 Main_Menu act1walk 1500.
    /// </summary>
    public static class Act1WalkMode
    {
        public const string Scene = "Act1";
        /// <summary>The next load of Act1 is the walk (the menu button and the bot set it; the load clears it).</summary>
        public static bool Requested;
        /// <summary>The walk mode is on in the scene now.</summary>
        public static bool Active { get; private set; }
        public static int Figures, Doors, Scripts;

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
            Active = Requested && scene.name == Scene;
            if (!Active) return;
            Requested = false;
            Apply(scene);
        }

        /// <summary>After the Awake of the scene, before its Start: the beats never start, the figures (spawned in Awake) go.</summary>
        private static void Apply(Scene scene)
        {
            Figures = Doors = Scripts = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (GlorifiedBody.Rooms.Room room in root.GetComponentsInChildren<GlorifiedBody.Rooms.Room>(true))
                {
                    Transform figures = room.transform.Find("[Figures]");
                    if (figures != null && figures.gameObject.activeSelf) { Figures += figures.childCount; figures.gameObject.SetActive(false); }
                }
                foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (b is ScriptedSequence || b is ScriptTrigger || b is GlorifiedBody.Interaction.FireAlarm || b is GlorifiedBody.Interaction.LostProp
                        || b is CodeRotation || b is FirstFeed)
                    {
                        if (b.enabled) Scripts++;
                        b.enabled = false;
                    }
                }
                foreach (UnityEngine.AI.NavMeshAgent agent in root.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))
                    if (!agent.CompareTag("Player") && agent.GetComponentInParent<GlorifiedBody.Player.TankController>() == null) { agent.gameObject.SetActive(false); Figures++; }
            }
            GlorifiedBody.Saving.StoryFlags.Raise("hold_tube_out"); // the tube out: she walks over the gap (DemoHold.TubeOut)
            foreach (GlorifiedBody.Interaction.FireDoor d in Object.FindObjectsByType<GlorifiedBody.Interaction.FireDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { d.Open("walk", true); Doors++; }
            foreach (GlorifiedBody.Interaction.LockedDoor d in Object.FindObjectsByType<GlorifiedBody.Interaction.LockedDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { d.Open(true); Doors++; }
            foreach (GlorifiedBody.Interaction.GlassDoor d in Object.FindObjectsByType<GlorifiedBody.Interaction.GlassDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { d.Open(true); Doors++; }
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy != null) lucy.GetComponentInChildren<GlorifiedBody.Core.Health>()?.SetInvulnerable(true);
            var review = new GameObject("[Act1WalkReview]");
            SceneManager.MoveGameObjectToScene(review, scene);
            review.AddComponent<Act1WalkReview>(); // the room and camera label, the Insert key (round 281)
            Debug.Log($"[Act1Walk] the walk mode: {Figures} figures off, {Scripts} scripts off, {Doors} doors open, the tube out");
        }
    }
}
