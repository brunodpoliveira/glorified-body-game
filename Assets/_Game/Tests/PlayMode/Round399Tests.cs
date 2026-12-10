#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The walk of 2026-11-25 (rounds 399 and 400) in the real level, in the puzzle mode (no enemies, the doors locked). The scene: Act1World.BuildAll.
    /// Batch: tools/unity.sh test playmode Round399Tests.
    /// </summary>
    public class Round399Tests
    {
        private GameObject lucy;
        private TankController tank;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_r399_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            Act1PuzzleMode.Requested = true;
            GameManager.Instance.LoadLevel("Act1");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 40f);
            yield return WaitUntil(() => RoomTracker.Current != null, 3f);
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSeconds(0.3f);
            lucy = GameObject.FindGameObjectWithTag("Player");
            tank = lucy.GetComponent<TankController>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GlorifiedBody.UI.CombatState.Override = null;
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
        }

        private IEnumerator GoTo(Vector3 floor, float yaw)
        {
            tank.Teleport(floor + Vector3.up * 0.05f, yaw);
            yield return new WaitForSeconds(0.4f);
        }

        [UnityTest]
        public IEnumerator ThePuzzleMode_HasNoArmedFigure_AndItsDoorsAreLocked()
        {
            Assert.IsTrue(Act1PuzzleMode.Active);
            Assert.Greater(Act1PuzzleMode.Removed, 5, "armed figures went");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Count(s => s.GetComponent<CivilianBrain>() == null), "no soldier, no guard");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<EnemySpawn>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(s => Act1PuzzleMode.IsArmed(s.kind)), "none waits for a flag");
            LockedDoor[] doors = UnityEngine.Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None);
            Assert.Greater(doors.Length, 2);
            Assert.IsTrue(doors.Any(d => !d.IsOpen), "the doors are locked");
            foreach (ItemCarrier c in UnityEngine.Object.FindObjectsByType<ItemCarrier>(FindObjectsSortMode.None)) Assert.IsTrue(c.GetComponent<CivilianBrain>() != null, c.name + ": only an unarmed person carries an item");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheHandTruck_CarriesACopy_WithNoMk_ToTheFoyer()
        {
            HandTruck truck = UnityEngine.Object.FindFirstObjectByType<HandTruck>();
            Assert.IsNotNull(truck, "the hand truck of U1");
            Assert.AreEqual("U0", truck.GetComponentInParent<Room>().id, "the hand truck stands in U0 since round 598 (Act1Finish.Truck)");
            Interactor who = lucy.GetComponent<Interactor>();
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            stats.RefillAll();
            float mk = stats.Mk(PowerKind.Telekinesis);
            Vector3 at = truck.transform.position;
            yield return GoTo(at - truck.transform.forward * 0.9f, truck.transform.eulerAngles.y);
            Assert.AreEqual("truck:taken", truck.Confirm(who));
            Assert.IsTrue(tank.SlowWalk, "she pushes it at the slow walk");
            // The truck goes with her to the chapel copy; the load in front of it.
            GameObject copy = GameObject.Find("Copy_Tuccia");
            Vector3 centre = Room.Of("G4").Centre;
            Vector3 way = copy.transform.position - centre; way.y = 0f; way.Normalize();
            Vector3 stand = new Vector3(copy.transform.position.x, copy.transform.position.y - 0.9f, copy.transform.position.z) - way * 1.75f;
            Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(stand, out UnityEngine.AI.NavMeshHit hit, 0.6f, UnityEngine.AI.NavMesh.AllAreas), "she can stand before the copy of the chapel");
            yield return GoTo(hit.position, Quaternion.LookRotation(way).eulerAngles.y);
            Assert.Less(Vector3.Distance(truck.transform.position, lucy.transform.position), 1.2f, "the truck is in front of her");
            StringAssert.StartsWith("truck:loaded", truck.Confirm(who));
            yield return new WaitForSeconds(0.3f);
            Assert.Less(Vector3.Distance(copy.transform.position, truck.transform.position), 1.6f, "the copy rides");
            // To base I of the foyer, and down.
            PlinthPuzzle puzzle = UnityEngine.Object.FindFirstObjectByType<PlinthPuzzle>();
            Vector3 b = puzzle.bases[1].position, c = Room.Of("G5").Centre;
            Vector3 outward = new Vector3(b.x - c.x, 0f, b.z - c.z).normalized;
            float reach = HandTruck.Ahead + HandTruck.SetDownAhead;
            yield return GoTo(new Vector3(b.x, Room.Of("G5").BaseY, b.z) + outward * reach, Quaternion.LookRotation(-outward).eulerAngles.y);
            StringAssert.StartsWith("truck:unloaded", truck.Confirm(who));
            yield return new WaitForSeconds(1.2f);
            Debug.Log($"[Round399Tests] the copy is {Vector2.Distance(new Vector2(copy.transform.position.x, copy.transform.position.z), new Vector2(b.x, b.z)):0.00} m from its base, MK {mk} -> {stats.Mk(PowerKind.Telekinesis)}");
            Assert.IsTrue(puzzle.OnBase(1), "Tuccia, the second oldest, stands on base II");
            Assert.AreEqual(mk, stats.Mk(PowerKind.Telekinesis), 0.01f, "no MK");
            tank.Teleport(lucy.transform.position, lucy.transform.eulerAngles.y + 180f); // the copy in front of the truck would load again
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual("truck:left", truck.Confirm(who));
            Assert.IsFalse(tank.SlowWalk);
        }

        [UnityTest]
        public IEnumerator TheRing_StartsAtTheTopRight_AndGoesClockwise()
        {
            PlinthPuzzle p = UnityEngine.Object.FindFirstObjectByType<PlinthPuzzle>();
            Vector3 c = Room.Of("G5").Centre;
            Vector3 O(int i) => p.bases[i].position - c;
            Assert.IsTrue(O(0).x > 0f && O(0).z > 0f, "I: north-east");
            Assert.IsTrue(O(1).x > 0f && O(1).z < 0f, "II: south-east");
            Assert.IsTrue(O(2).x < 0f && O(2).z < 0f, "III: south-west");
            Assert.IsTrue(O(3).x < 0f && O(3).z > 0f, "IV: north-west");
            CollectionAssert.AreEqual(new[] { "Copy_Puritas", "Copy_Tuccia", "Copy_Modesty", "Copy_Veiled_Christ" }, p.copies.Select(t => t.name).ToArray(), "the oldest first");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Fire_StartsTheSprinklers_OfItsRoom_AndTheyStop()
        {
            Room w9 = Room.Of("W9");
            yield return GoTo(w9.Centre, 0f);
            Sprinklers s = Sprinklers.Of("W9");
            Assert.IsNotNull(s, "W9 has sprinklers");
            var victim = new GameObject("Victim");
            victim.transform.position = w9.Centre + new Vector3(1f, 0.1f, 1f);
            Health h = victim.AddComponent<Health>();
            BurningStatus burn = BurningStatus.Ignite(victim, lucy, 1f, 3f);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(s.Running, "a victim on fire starts them");
            Assert.Greater(FireFx.Burning, 0, "the flames");
            Assert.Greater(s.GetComponentsInChildren<ParticleSystem>().Sum(p => p.particleCount), 20, "water falls");
            Assert.IsNull(Sprinklers.Of("G17"), "the halon room has none");
            s.Stop();
            yield return null;
            Assert.IsFalse(s.Running);
            UnityEngine.Object.Destroy(victim);
        }

        [UnityTest]
        public IEnumerator TheSheets_BlockNobody_AndMove()
        {
            HangingSheet[] sheets = UnityEngine.Object.FindObjectsByType<HangingSheet>(FindObjectsSortMode.None);
            Assert.GreaterOrEqual(sheets.Length, 6, "U1, G14 and the curtain of W4");
            foreach (HangingSheet x in sheets) Assert.AreEqual(0, x.GetComponents<Collider>().Length, x.name + " is not solid");
            HangingSheet s = sheets.First(x => x.GetComponentInParent<Room>().id == "U1");
            Vector3 foot = s.transform.position - Vector3.up * s.height;
            yield return GoTo(new Vector3(foot.x, Room.Of("U1").BaseY, foot.z), 0f);
            yield return new WaitForSeconds(0.6f);
            Debug.Log($"[Round399Tests] {s.name}: pushed {s.Pushed}, awake {s.Awake_}, visible {s.GetComponent<Renderer>().isVisible}");
            Assert.Less(Vector2.Distance(new Vector2(lucy.transform.position.x, lucy.transform.position.z), new Vector2(foot.x, foot.z)), 0.4f, "she stands in the sheet");
        }

        [UnityTest]
        public IEnumerator TheLowCamerasOfTheFoyer_AreOffInCombat_AndNoZoneKeepsTheCamera()
        {
            FixedCameraDirector d = FixedCameraDirector.Instance;
            FixedCamera low = UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None).First(c => c.cameraName.EndsWith("G5_low_south") || c.name.EndsWith("G5_low_south"));
            Assert.IsTrue(low.notInCombat);
            CameraZone zone = UnityEngine.Object.FindObjectsByType<CameraZone>(FindObjectsSortMode.None).First(z => z.fixedCamera == low);
            Vector3 c = zone.GetComponent<BoxCollider>().bounds.center;
            GlorifiedBody.UI.CombatState.Override = false;
            yield return GoTo(new Vector3(c.x, Room.Of("G5").BaseY, c.z), 180f);
            Assert.AreSame(low, d.Current, "the low camera in peace");
            GlorifiedBody.UI.CombatState.Override = true;
            yield return new WaitForSeconds(0.2f);
            Assert.AreNotSame(low, d.Current, "off in combat");
            GlorifiedBody.UI.CombatState.Override = false;
            yield return new WaitForSeconds(0.2f);
            Assert.AreSame(low, d.Current, "back in peace");
            // The pit of G16: the camera of the room stays (it cut to the first camera of H1).
            Room g16 = Room.Of("G16");
            yield return GoTo(g16.Centre + new Vector3(-2.5f, 0f, 0f), 90f);
            StringAssert.Contains("G16", d.CurrentName);
            tank.Teleport(new Vector3(g16.transform.position.x + 20f, g16.BaseY - 2.9f, g16.Centre.z), 90f); // the pit of the gap, under every zone
            yield return null;
            yield return null;
            StringAssert.DoesNotContain("H1", d.CurrentName, "no zone under her: the camera stays");
        }

        [UnityTest]
        public IEnumerator TheChairsMove_TheWaterFallsInTheSinks_AndNoSoundStaysOn()
        {
            foreach (string room in new[] { "G18", "W15" })
                Assert.Greater(Room.Of(room).GetComponentsInChildren<MovableProp>().Count(p => p.GetComponent<LockOnTargetable>() != null && p.GetComponent<LockOnTargetable>().IsProp && (p.name.Contains("Chair") || p.name.Contains("Table"))), 1, room + ": chairs or tables she can move");
            foreach (string room in new[] { "W4", "W6", "W15", "G11" })
            {
                Fixture tap = Room.Of(room).GetComponentsInChildren<Fixture>().First(f => f.kind == Fixture.Kind.Faucet && f.thing == "the faucet");
                Transform sink = Room.Of(room).GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("Sink") && t.name.EndsWith("Model") || t.name == "Sink_Unit");
                Assert.IsNotNull(sink, room + ": the sink model");
                Bounds b = sink.GetComponentInChildren<Renderer>().bounds;
                foreach (Renderer r in sink.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Vector3 s = tap.shown.transform.position;
                Debug.Log($"[Round399Tests] {room}: the stream at {s:F2}, the sink {b.min:F2} to {b.max:F2}");
                Assert.IsTrue(s.x > b.min.x && s.x < b.max.x && s.z > b.min.z && s.z < b.max.z && s.y < b.max.y && s.y > b.min.y + 0.4f, room + ": the water is over the sink");
            }
            Fixture shower = GameObject.Find("Shower_Tap").GetComponent<Fixture>();
            Assert.IsFalse(shower.Running, "the shower is off until she turns it on");
            Interactor who = lucy.GetComponent<Interactor>();
            yield return GoTo(Room.Of("W4").Centre, 0f);
            shower.Confirm(who);
            yield return null;
            Assert.AreEqual(1, shower.GetComponents<AudioSource>().Count(a => a.isPlaying));
            shower.Confirm(who);
            yield return null;
            yield return null;
            Assert.AreEqual(0, shower.GetComponents<AudioSource>().Count(a => a.isPlaying), "the second press stops the water and its sound");
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
