#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The T62 statues in the real level (CANON round 372; DEMO_PLAN §10.5b and §10.5c): each copy of the art puzzle shows its
    /// statue mesh (Editor/Props/Statues) on its wheeled plinth and keeps one simple solid part (the box of its root, its foot 0.9 m
    /// under the root); the giant Modesty of the foyer is the same mesh, larger, with a capsule. The carry (mk_orzabal and the
    /// defend key) moves a copy, and the copies on their bases in the right order solve the puzzle (PlinthPuzzle), a wrong order
    /// does not. The scene: Act1World.BuildAll. Batch: tools/unity.sh test playmode Act1StatueTests.
    /// </summary>
    public class Act1StatueTests
    {
        private const string World = "Act1";
        private static readonly (string copy, string room)[] Copies = { ("Copy_Puritas", "G12"), ("Copy_Tuccia", "G4"), ("Copy_Modesty", "W16"), ("Copy_Veiled_Christ", "G3") };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_act1_statue_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(World);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == World && GameManager.Instance.IsPlaying, 240f); // the loading screen takes 26 to 64 s on a busy PC (2026-12-18, 402 cameras in its tour): 30 s cut it short, and the wake came after the test freed her
            yield return null;
            Assert.AreEqual(World, SceneManager.GetActiveScene().name, "the slice is in the build (Act1World.BuildAll)");
            GameObject.FindGameObjectWithTag("Player").GetComponentInChildren<Health>().SetInvulnerable(true);
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.Current != null, 3f);
            // Past the wake (as Act1Tests).
            float t0 = Time.realtimeSinceStartup;
            while (!CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { CutscenePlayer.Skip(); yield return null; }
            yield return new WaitForSeconds(0.5f);
            UprightRestraint.FreeAll();
            yield return new WaitForSeconds(0.3f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            SaveSystem.Folder = null;
            yield return null;
        }

        private static int Triangles(MeshFilter mf) =>
            mf == null || mf.sharedMesh == null ? 0 : (int)(Enumerable.Range(0, mf.sharedMesh.subMeshCount).Sum(i => (long)mf.sharedMesh.GetIndexCount(i)) / 3);

        private static Bounds Shown(Transform t)
        {
            Renderer[] rs = t.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        [UnityTest]
        public IEnumerator TheCopies_AreTheT62Statues_WithOneSimpleSolid_AndTheGiantModestyStandsInTheFoyer()
        {
            yield return null;
            foreach ((string copy, string room) in Copies)
            {
                GameObject c = GameObject.Find(copy);
                Assert.IsNotNull(c, copy);
                Assert.AreEqual(room, c.GetComponentInParent<GlorifiedBody.Rooms.Room>().id, copy + " waits in its room");
                Transform statue = c.transform.Find("Statue");
                Assert.IsNotNull(statue, copy + " shows its statue");
                MeshFilter mf = statue.GetComponentInChildren<MeshFilter>();
                int tris = Triangles(mf);
                Bounds b = Shown(statue);
                Collider[] solids = c.GetComponentsInChildren<Collider>().Where(x => !x.isTrigger).ToArray();
                BoxCollider box = c.GetComponent<BoxCollider>();
                float foot = box.center.y - box.size.y * 0.5f;
                Debug.Log($"[Act1StatueTests] {copy} in {room}: mesh {mf.sharedMesh.name}, {tris} triangles, shown {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m, top {b.max.y - (c.transform.position.y - 0.9f):0.00} m over the floor, box {box.size.x:0.00} x {box.size.y:0.00} x {box.size.z:0.00} foot {foot:0.00}, solids {solids.Length}, turn {c.transform.eulerAngles.y:0}");
                Assert.Greater(tris, 50000, copy + ": the T62 mesh (about 60,000 triangles)");
                StringAssert.StartsWith("statue_", mf.sharedMesh.name, copy + ": the statue mesh");
                Assert.AreEqual(1, solids.Length, copy + ": one simple solid (the box of its root), never the mesh");
                Assert.AreSame(box, solids[0], copy + ": the solid is the root's box (the carry reads it)");
                Assert.AreEqual(-0.9f, foot, 0.01f, copy + ": the box's foot is 0.9 m under the root (PlinthPuzzle.restHeight)");
                Assert.IsNotNull(c.GetComponent<MovableProp>(), copy + ": the save keeps its place");
            }
            GameObject giant = GameObject.Find("Modesty_Statue");
            Assert.IsNotNull(giant, "the giant Modesty");
            Assert.AreEqual("G5", giant.GetComponentInParent<GlorifiedBody.Rooms.Room>().id);
            Bounds g = Shown(giant.transform);
            float baseY = GlorifiedBody.Rooms.Room.Of("G5").BaseY;
            Debug.Log($"[Act1StatueTests] the giant Modesty: {g.size.x:0.00} x {g.size.y:0.00} x {g.size.z:0.00} m, top {g.max.y - baseY:0.00} m over the floor, turn {giant.transform.eulerAngles.y:0}");
            Assert.Greater(g.size.y, 2.2f, "larger than the real statue (1.6 m)");
            Assert.IsNotNull(giant.GetComponent<CapsuleCollider>(), "a capsule, not the mesh");
            Assert.AreEqual(0, giant.GetComponentsInChildren<MeshCollider>().Length, "no mesh collider");
        }

        [UnityTest]
        public IEnumerator TheCarry_MovesACopy_AndTheCopiesOnTheirBasesInOrder_SolveThePuzzle()
        {
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            TankController tank = lucy.GetComponent<TankController>();
            PsychicPowers powers = lucy.GetComponent<PsychicPowers>();
            lucy.GetComponent<PsychicStats>().RefillAll();
            PlinthPuzzle puzzle = UnityEngine.Object.FindFirstObjectByType<PlinthPuzzle>();
            Assert.IsNotNull(puzzle, "the art puzzle");
            Assert.IsFalse(puzzle.Solved);
            // The carry: Tuccia in the chapel G4.
            GameObject tuccia = GameObject.Find("Copy_Tuccia");
            Vector3 start = tuccia.transform.position;
            Vector3 centre = GlorifiedBody.Rooms.Room.Of("G4").Centre;
            foreach (Health h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                if (h.gameObject != lucy && !h.transform.IsChildOf(lucy.transform) && Vector3.Distance(h.transform.position, start) < 25f) h.Kill();
            Vector3 flat = new Vector3(centre.x - start.x, 0f, centre.z - start.z).normalized;
            Vector3 stand = new Vector3(start.x, start.y - 0.9f, start.z) + flat * 2.2f;
            tank.Teleport(stand, Quaternion.LookRotation(-flat).eulerAngles.y);
            yield return new WaitForSeconds(1.5f);
            var pad = new VirtualPad();
            GameInput.SetBotSource(pad);
            var driver = new GameObject("[Pad]").AddComponent<PadDriver>();
            driver.pad = pad;
            try
            {
                powers.Select(PowerKind.Telekinesis);
                lucy.GetComponent<PsychicStats>().ResetShort();
                pad.Tap(InputManager.GameAction.Carry);
                yield return WaitUntil(() => powers.Carrying, 2f);
                Debug.Log($"[Act1StatueTests] the carry: result '{powers.LastResult}', Tuccia {Vector3.Distance(lucy.transform.position, tuccia.transform.position):0.0} m away, she at {lucy.transform.position}");
                Assert.IsTrue(powers.Carrying, "the carry key lifts the copy");
                Assert.AreEqual(tuccia, powers.HeldLift.gameObject, "the copy in front of her");
                yield return new WaitForSeconds(PsychicPowers.CarryRise + 0.1f);
                pad.Look = new Vector2(1f, 0f);
                yield return new WaitForSeconds(0.8f);
                pad.Look = Vector2.zero;
                pad.Tap(InputManager.GameAction.Carry);
                yield return WaitUntil(() => !powers.Carrying, 2f);
                yield return new WaitForSeconds(1.5f);
                Vector3 moved = tuccia.transform.position - start;
                moved.y = 0f;
                float rest = tuccia.transform.position.y - start.y;
                Debug.Log($"[Act1StatueTests] the carry moved Tuccia {moved.magnitude:0.00} m, it rests {rest:0.00} m over its start height, upright {Vector3.Angle(tuccia.transform.up, Vector3.up):0.0} degrees");
                Assert.Greater(moved.magnitude, 0.6f, "the carry moved the copy");
                Assert.AreEqual(0f, rest, 0.1f, "it rests on the floor again, as before the carry");
                Assert.Less(Vector3.Angle(tuccia.transform.up, Vector3.up), 2f, "it stays upright");
            }
            finally
            {
                pad.ReleaseAll();
                GameInput.ClearBotSource(pad);
                UnityEngine.Object.Destroy(driver.gameObject);
            }
            // The plinth check: a wrong order opens nothing, the oldest first solves it.
            Vector3 c = GlorifiedBody.Rooms.Room.Of("G5").Centre;
            Vector3 Rest(Transform b) => b.position + Vector3.up * (puzzle.restHeight - 0.015f);
            IEnumerator PlaceAll(int[] order)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 b = puzzle.bases[i].position, outward = new Vector3(b.x - c.x, 0f, b.z - c.z).normalized;
                    puzzle.copies[order[i]].GetComponent<MovableProp>().Place(b + outward * 1.6f + Vector3.up * 0.9f, Quaternion.identity);
                }
                yield return new WaitForSeconds(0.3f);
                for (int i = 0; i < 4; i++) puzzle.copies[order[i]].GetComponent<MovableProp>().Place(Rest(puzzle.bases[i]), Quaternion.LookRotation(new Vector3(puzzle.bases[i].position.x - c.x, 0f, puzzle.bases[i].position.z - c.z)));
                yield return new WaitForSeconds(1.2f);
            }
            yield return PlaceAll(new[] { 1, 0, 2, 3 });
            Assert.IsFalse(puzzle.Solved, "Tuccia before Puritas: no");
            yield return PlaceAll(new[] { 0, 1, 2, 3 });
            for (int i = 0; i < 4; i++)
                Debug.Log($"[Act1StatueTests] base {i + 1}: {puzzle.copies[i].name} on it {puzzle.OnBase(i)}, {Vector3.Distance(puzzle.copies[i].position, Rest(puzzle.bases[i])):0.00} m from the rest point");
            Assert.IsTrue(puzzle.Solved, "the oldest first: Puritas, Tuccia, Modesty, the Veiled Christ");
            StoryFlags.Drop(puzzle.flag);
        }

        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
