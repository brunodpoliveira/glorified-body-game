#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The distance rings (Bruno, rounds 383 and 384: "Debug rings"): F11 turns them on and off, their radii are the ranges
    /// of SoldierBrain, a release build shows none, and the still of G2 with the fireteam in cover goes to
    /// ~/MEGA/glorified/renders/game/debug_rings/. Batch: tools/unity.sh test playmode DebugDistanceRingsTests.
    /// </summary>
    public class DebugDistanceRingsTests
    {
        private const float Tolerance = 0.01f; // m

        [TearDown]
        public void TearDown()
        {
            GameBuild.Force = null;
            SaveSystem.Folder = null;
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            if (DebugDistanceRings.Instance != null) DebugDistanceRings.Instance.SetVisible(false);
        }

        [UnityTest]
        public IEnumerator TheToggle_TurnsTheRingsOnAndOff_AndTheRadiiAreTheSoldierRanges()
        {
            GameBuild.Force = true;
            if (DebugDistanceRings.Instance != null) UnityEngine.Object.Destroy(DebugDistanceRings.Instance.gameObject);
            yield return null;
            var lucy = new GameObject("TestLucy") { tag = "Player" };
            lucy.transform.position = new Vector3(3f, 0f, -2f);
            var camObj = new GameObject("TestCamera") { tag = "MainCamera" };
            Camera cam = camObj.AddComponent<Camera>();
            camObj.transform.position = lucy.transform.position + new Vector3(0f, 9f, -8f);
            camObj.transform.LookAt(lucy.transform.position);
            var rings = new GameObject("TestRings").AddComponent<DebugDistanceRings>();
            yield return null;

            Assert.AreSame(rings, DebugDistanceRings.Instance);
            Assert.IsFalse(rings.Visible, "off by default");
            Assert.AreEqual(0, ActiveLines(rings), "no line drawn while off");

            Assert.IsTrue(rings.Toggle(), "the toggle turns them on");
            yield return null;
            float cover = rings.DrawnRadius(0), team = rings.DrawnRadius(1);
            Debug.Log($"[DebugDistanceRingsTests] on: cover ring {cover:0.000} m (SoldierBrain {SoldierBrain.MinCoverRange}), team ring {team:0.000} m (SoldierBrain {SoldierBrain.MinTeamRange}), " +
                $"labels '{rings.RingLabel(0)}' '{rings.RingLabel(1)}', {ActiveLines(rings)} lines");
            Assert.AreEqual(SoldierBrain.MinCoverRange, cover, Tolerance, "the cover ring is the cover range");
            Assert.AreEqual(SoldierBrain.MinTeamRange, team, Tolerance, "the team ring is the team range");
            if (DebugDistanceRings.OneRing)
            {
                // Round 385: one 3 m line for a lone soldier and a team: one ring, "3 m: cover / melee".
                Assert.AreEqual(SoldierBrain.MinCoverRange.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " m: cover / melee", rings.RingLabel(0));
                Assert.AreEqual("", rings.RingLabel(1), "the team ring is the same line: no second label");
            }
            else
            {
                Assert.AreEqual(SoldierBrain.MinCoverRange.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " m: cover", rings.RingLabel(0));
                Assert.AreEqual(SoldierBrain.MinTeamRange.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " m: team", rings.RingLabel(1));
            }
            Assert.AreEqual((DebugDistanceRings.OneRing ? 1 : 2) + 2 * rings.MarkerCount, ActiveLines(rings), "the rings (one since round 385: 3 m cover / melee), and a spot and a line for each soldier in cover");

            // Around her: she moves, the rings follow.
            lucy.transform.position += new Vector3(4f, 0f, 1f);
            yield return null;
            Assert.AreEqual(SoldierBrain.MinTeamRange, rings.DrawnRadius(1), Tolerance, "the ring follows her");

            // A dev tool, and nothing else: no collider, no shadow, unlit.
            Assert.AreEqual(0, rings.GetComponentsInChildren<Collider>(true).Length, "no collider");
            foreach (Renderer r in rings.GetComponentsInChildren<Renderer>(true))
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, r.name + " casts no shadow");

            Assert.IsFalse(rings.Toggle(), "the toggle turns them off");
            yield return null;
            Assert.AreEqual(0, ActiveLines(rings), "no line drawn after the second press");

            GameBuild.Force = false;
            rings.SetVisible(true);
            yield return null;
            Assert.IsFalse(rings.Visible, "a release build shows no ring");
            Assert.AreEqual(0, ActiveLines(rings));

            UnityEngine.Object.Destroy(rings.gameObject);
            UnityEngine.Object.Destroy(camObj);
            UnityEngine.Object.Destroy(lucy);
            _ = cam;
        }

        /// <summary>The still for Bruno: G2, the fireteam in cover, the rings on, from the fixed camera of the room.</summary>
        [UnityTest]
        public IEnumerator Still_TheRingsInG2_WithTheFireteamInCover()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_debug_rings_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel("Act1");
            // 90 s, as Act1Tests and DiningHallTests (round 553): Act1 loads in 35 to 80 s on a busy PC (round 736: 30 s failed here).
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 90f);
            Assert.AreEqual("Act1", SceneManager.GetActiveScene().name);
            yield return WaitUntil(() => CutscenePlayer.IsPlaying && CutscenePlayer.ShotIndex >= 0, 10f);
            CutscenePlayer.Skip();
            yield return WaitUntil(() => { GlorifiedBody.Interaction.UprightRestraint.FreeAll(); return StoryFlags.Has("demo_h1_wake"); }, 10f);

            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            PsychicStats stats = lucy.GetComponent<PsychicStats>();
            TankController tank = lucy.GetComponent<TankController>();
            Vector3 g2 = GlorifiedBody.Rooms.Room.Of("G2").transform.position;
            tank.Teleport(g2 + new Vector3(19f, 0f, 1f), 90f); // where the cover test stands her (DemoTests)
            yield return WaitUntil(() => GlorifiedBody.Rooms.RoomTracker.CurrentId == "G2", 3f);

            DebugDistanceRings rings = DebugDistanceRings.Instance;
            if (rings == null)
            {
                var obj = new GameObject("[DebugDistanceRings]");
                UnityEngine.Object.DontDestroyOnLoad(obj);
                rings = obj.AddComponent<DebugDistanceRings>();
            }
            Assert.IsFalse(rings.Visible, "off when the level starts");
            rings.Toggle();

            SoldierBrain[] pairs = UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Soldier_Pair")).ToArray();
            float t0 = Time.time;
            // The best frame: as many soldiers in cover as the fight gives in 30 s, at least one ducked.
            int best = 0;
            while (Time.time - t0 < 30f)
            {
                stats.AddShort(-PsychicStats.MaxShort);
                int held = pairs.Count(b => b != null && b.HeldCover != null && !b.IsDeadFigure);
                bool ducked = pairs.Any(b => b != null && b.Current == SoldierBrain.Phase.Duck);
                best = Mathf.Max(best, held);
                if (held >= Mathf.Min(3, pairs.Length) && ducked) break;
                yield return null;
            }
            yield return null;
            yield return null;
            Debug.Log($"[DebugDistanceRingsTests] after {Time.time - t0:0.0} s: {rings.MarkerCount} cover markers; " + string.Join("; ", pairs.Select(b =>
                $"{b.name} {b.Current} cover={(b.HeldCover == null ? "none" : $"{(b.HeldCover.Low ? "low" : "corner")} {Flat(b.HeldCover.Position - lucy.transform.position):0.00} m from her")} at {Flat(b.transform.position - lucy.transform.position):0.00} m")));
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/debug_rings");
            Directory.CreateDirectory(folder);
            Camera cam = Camera.main;
            Assert.IsNotNull(cam, "the game camera");
            Debug.Log("[DebugDistanceRingsTests] every soldier with a cover spot: " + string.Join("; ", UnityEngine.Object.FindObjectsByType<SoldierBrain>(FindObjectsSortMode.None)
                .Where(b => b.HeldCover != null).Select(b => $"{b.name} {b.Current} room={GlorifiedBody.Rooms.Room.At(b.transform.position + Vector3.up * 0.1f)?.id} spot {Flat(b.HeldCover.Position - lucy.transform.position):0.00} m from her")));
            Debug.Log($"[DebugDistanceRingsTests] the fixed camera {GlorifiedBody.Cameras.FixedCameraDirector.Instance?.CurrentName} at {cam.transform.position}");
            Render(cam, Path.Combine(folder, "rings_g2.png"));

            // A second view from above, to read the whole 5 m ring.
            var topObj = new GameObject("[TopCamera]");
            Camera top = topObj.AddComponent<Camera>();
            top.CopyFrom(cam);
            top.fieldOfView = 60f;
            topObj.transform.position = lucy.transform.position + new Vector3(0f, 12f, -4f);
            topObj.transform.LookAt(lucy.transform.position);
            top.nearClipPlane = Vector3.Distance(topObj.transform.position, lucy.transform.position) - 2.4f; // the ceiling and the lamps out of the view
            Render(top, Path.Combine(folder, "rings_g2_above.png"));
            UnityEngine.Object.Destroy(topObj);

            Assert.IsTrue(File.Exists(Path.Combine(folder, "rings_g2.png")));
            Assert.Greater(rings.MarkerCount, 0, "a soldier holds a cover spot, and it has its marker");
            Assert.AreEqual(SoldierBrain.MinCoverRange, rings.DrawnRadius(0), Tolerance);
            Assert.AreEqual(SoldierBrain.MinTeamRange, rings.DrawnRadius(1), Tolerance);
            Debug.Log($"[DebugDistanceRingsTests] stills in {folder}");
            rings.SetVisible(false);
            SaveSystem.Folder = null;
        }

        private static void Render(Camera cam, string path)
        {
            var rt = new RenderTexture(1920, 1080, 24);
            RenderTexture before = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = before;
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            rt.Release();
        }

        private static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
        }

        private static int ActiveLines(DebugDistanceRings rings) =>
            rings.GetComponentsInChildren<LineRenderer>(false).Count(l => l.enabled && l.gameObject.activeInHierarchy);

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
