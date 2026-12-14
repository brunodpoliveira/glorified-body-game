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

        /// <summary>
        /// The ambient light of the walk (round 286, Bruno: "multiple objects that are hard to see due to them being fully black"):
        /// the game's near-black violet (0.03, 0.028, 0.045) is for the baked bounce that is not there yet (round 280), so in the
        /// walk it is 4.3 times stronger, the same violet tint: a prop outside a lamp's cone shows its colour and shape. The game
        /// mode keeps 0.03.
        /// </summary>
        public static readonly Color Ambient = new Color(0.2f, 0.2f, 0.215f); // round 290: the base light of the level (Act1Art.Act1Ambient), no violet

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
            Active = Requested && scene.name.StartsWith(Scene); // round 295: the whole level (Act1) and the ward slice (Act1_Ward)
            BuildingHand.Enabled = !Active; // round 399: no script in the walk, so no lamp turns cold on her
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
                foreach (UnityEngine.AI.NavMeshAgent agent in root.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))
                    if (!agent.CompareTag("Player") && agent.GetComponentInParent<GlorifiedBody.Player.TankController>() == null) { agent.gameObject.SetActive(false); Figures++; }
            }
            Scripts = StopScripts(scene);
            HideAlarms(scene);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
            var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
            sh.AddAmbientLight(Ambient);
            RenderSettings.ambientProbe = sh; // no lighting data: the renderers read the ambient probe, not the colour
            Doors = OpenDoors();
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            if (lucy != null) lucy.GetComponentInChildren<GlorifiedBody.Core.Health>()?.SetInvulnerable(true);
            var review = new GameObject("[Act1WalkReview]");
            SceneManager.MoveGameObjectToScene(review, scene);
            review.AddComponent<Act1WalkReview>(); // the room and camera label, the Insert key (round 281)
            Debug.Log($"[Act1Walk] the walk mode: {Figures} figures off, {Scripts} scripts off, {Doors} doors open, the tube out, the ambient {Ambient}");
        }

        /// <summary>
        /// The scripts of the story stop (the walk mode, and the challenge mode of round 378): every sequence, trigger, alarm, lost prop,
        /// code rotation, first feed, cold trap and fuse lock is disabled before its Start. Returns how many were on.
        /// </summary>
        public static int StopScripts(Scene scene)
        {
            int stopped = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (b is ScriptedSequence || b is ScriptTrigger || b is GlorifiedBody.Interaction.FireAlarm || b is GlorifiedBody.Interaction.LostProp
                        || b is CodeRotation || b is FirstFeed || b is ColdTrap || b is GlorifiedBody.Interaction.FuseLock // round 295: the trap and the fuse room wait
                        || b is RoomFlight || b is HallLock) // 2026-12-05: the H7 flight jams its fire door again, the G18 lock drops the shutters
                    {
                        if (b.enabled) stopped++;
                        b.enabled = false;
                    }
                }
            return stopped;
        }

        /// <summary>
        /// The flames and the alarm lamps that a fire alarm hides at its Start: the alarm is off here, so they go now (round 399: the walk
        /// showed the flames of the H4 drapes and the red lamps).
        /// </summary>
        public static void HideAlarms(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (GlorifiedBody.Interaction.FireAlarm alarm in root.GetComponentsInChildren<GlorifiedBody.Interaction.FireAlarm>(true))
                {
                    if (alarm.lamps != null) alarm.lamps.SetActive(false);
                    if (alarm.flames != null) alarm.flames.SetActive(false);
                }
        }

        /// <summary>
        /// The flags that open the gates of the level: the tube of the Hold out (DemoHold.TubeOut); the W8 chair has its disc and the
        /// steel door W8 to W9 (Gate_W9_Door) is gone (round 569); the G18 breaker is on, so its shutters stay up (round 570); the H7
        /// flight is over (round 570: RoomFlight jams FireDoor_H7_H8 on hold_h7_flight_shut); the U0 to U1 steel door of the art
        /// puzzle is open (Act1ArtPuzzleLock, rounds 583 to 586: it waits for demo_g5_plinths, DemoPublic.PlinthsFlag).
        /// </summary>
        public static readonly string[] GateFlags =
        {
            "hold_tube_out", "w8_disc_in", "w8_w9_released", "g18_breaker_on", "hold_h7_flight_shut", "hold_h7_fled", "demo_g5_plinths",
        };

        /// <summary>
        /// Every door of the level open (the walk mode, and the challenge mode of round 378): the tube of the Hold out, every fire door,
        /// locked door and glass door open, and the gates of the puzzles below the stair gone. Returns how many.
        /// The flags of the gates go up first, then the doors open: a flag that jams a fire door (hold_h7_flight_shut) shuts it before
        /// the loop opens it again.
        /// </summary>
        public static int OpenDoors()
        {
            int doors = 0;
            foreach (string flag in GateFlags) GlorifiedBody.Saving.StoryFlags.Raise(flag);
            foreach (GlorifiedBody.Interaction.FireDoor d in Object.FindObjectsByType<GlorifiedBody.Interaction.FireDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { d.Open("walk", true); doors++; }
            foreach (GlorifiedBody.Interaction.LockedDoor d in Object.FindObjectsByType<GlorifiedBody.Interaction.LockedDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { d.Open(true); doors++; }
            foreach (GlorifiedBody.Interaction.GlassDoor d in Object.FindObjectsByType<GlorifiedBody.Interaction.GlassDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { d.Open(true); doors++; }
            // Round 295: the gates of the puzzles below the stair stand open in the walk (the sheet of sector C, the shutter of the service
            // bay, the wall of the brain sector that tears open at its death).
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if ((t.name == "Gate_Sheeting" || t.name == "Gate_Shutter" || t.name == "Exit_Leaf") && t.GetComponentInParent<GlorifiedBody.Rooms.Room>() != null) { t.gameObject.SetActive(false); doors++; }
            return doors;
        }
    }
}
