#if UNITY_INCLUDE_TESTS && UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Core;
using GlorifiedBody.Interaction;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The Machina Ex Deus cabinet (PF_Machina_cabinet, ArcadeCabinetSetup.Build; T56 take B, RULINGS round 273): the attract
    /// loop plays on its screen, Interact shows it full screen with the world stopped, Interact closes it and does not open
    /// it again on the same press. Her words after each view and the free-play exchange (round 275). The prefab goes into the SCREEN TEST room at run time.
    /// Batch: tools/unity.sh test playmode ArcadeCabinetTests.
    /// </summary>
    public class ArcadeCabinetTests
    {
        private const string Room = "ScreenTest";
        private const string PrefabPath = "Assets/_Game/Prefabs/Props/PF_Machina_cabinet.prefab";

        [DefaultExecutionOrder(-1000)]
        private sealed class PadDriver : MonoBehaviour
        {
            public VirtualPad pad;
            private void Update() => pad?.Commit();
        }

        private VirtualPad pad;
        private PadDriver driver;
        private GameObject lucy;
        private ArcadeCabinet cabinet;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_arcade_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(Room);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            pad = new VirtualPad();
            driver = new GameObject("[PadDriver]").AddComponent<PadDriver>();
            UnityEngine.Object.DontDestroyOnLoad(driver.gameObject);
            driver.pad = pad;
            GameInput.SetBotSource(pad);

            // The cabinet 2 m in front of her start, its screen turned to her (the outward normal to -z).
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "the prefab (ArcadeCabinetSetup.Build)");
            GameObject obj = UnityEngine.Object.Instantiate(prefab);
            Transform face = obj.transform.Find("ScreenFace");
            Vector3 outward = Vector3.ProjectOnPlane(-face.forward, Vector3.up).normalized;
            obj.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(outward, Vector3.back, Vector3.up), 0f); // a turn about up only
            Vector3 start = lucy.transform.position;
            obj.transform.position = new Vector3(start.x, 0f, start.z + 2f);
            cabinet = obj.GetComponent<ArcadeCabinet>();
            yield return null;
            lucy.GetComponent<TankController>().Teleport(new Vector3(cabinet.Point.x, 0f, cabinet.Point.z - 0.55f), 0f);
            yield return new WaitForSeconds(0.2f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            pad.ReleaseAll();
            GameInput.ClearBotSource(pad);
            if (driver != null) UnityEngine.Object.Destroy(driver.gameObject);
            if (GameManager.Instance != null && GameManager.Instance.IsReading) GameManager.Instance.EndReading();
            SaveSystem.Folder = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheLoop_PlaysOnTheScreen_FromTheStart()
        {
            Assert.IsNotNull(cabinet.clip, "the attract clip (Screens/machina_attract.webm)");
            Assert.AreEqual(30.0, cabinet.clip.length, 0.2, "the 30 s loop of round 273");
            Assert.IsTrue(cabinet.ShowsClip, "the face shows the loop");
            yield return WaitUntil(() => cabinet.Frame > 5, 8f);
            long a = cabinet.Frame;
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(cabinet.Frame, a, "the loop moves");
            Assert.IsTrue(cabinet.Sound.spatialBlend > 0.5f, "its sound comes from the cabinet");
            Assert.Greater(Vector3.Dot(cabinet.face.transform.up, Vector3.up), 0.5f, "the picture stands the right way up");
            Assert.Greater(cabinet.face.transform.position.y, 1f, "the screen is at eye height on the cabinet");
        }

        [UnityTest]
        public IEnumerator Interact_ShowsTheAttractMode_FullScreen_AndClosesWithInteract()
        {
            Interactor hands = lucy.GetComponent<Interactor>();
            yield return WaitUntil(() => cabinet.Frame > 5, 8f);
            Assert.AreSame(cabinet, hands.FindFocus(), "the cabinet is in reach");
            StringAssert.Contains("look at the arcade cabinet", cabinet.Hint);

            yield return Press(InputManager.GameAction.Interact);
            Assert.IsTrue(cabinet.IsViewing, "Interact opens the view, with no question");
            Assert.IsTrue(GameManager.Instance.IsReading, "the world stops");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsNotNull(cabinet.ViewTexture, "the view shows the cabinet's screen");
            Assert.IsTrue(cabinet.Sound.ignoreListenerPause && cabinet.Sound.spatialBlend < 0.5f, "the view's sound is flat and passes the pause");
            long a = cabinet.Frame;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.Greater(cabinet.Frame, a, "the loop moves in the view while the world stops");

            yield return Press(InputManager.GameAction.Interact);
            Assert.IsFalse(cabinet.IsViewing, "Interact closes it");
            Assert.IsTrue(GameManager.Instance.IsPlaying, "the world goes on");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, cabinet.Views, "the closing press does not open it again");
            Assert.IsTrue(cabinet.ShowsClip, "the loop stays on the cabinet");
            Assert.AreEqual(Interactor.State.Message, hands.Current, "her comment on the game shows (round 275, beat 1)");
            Assert.AreEqual(cabinet.afterViews[0], hands.Text);
            StringAssert.Contains("RetroArch", hands.Text);
        }

        /// <summary>Round 275: view 1, her comment on the game. View 2, the quarters. View 3, nothing: she does not repeat
        /// herself. With no counter in the room (this test room), she asks nobody for free play.</summary>
        [UnityTest]
        public IEnumerator Views_TheComment_ThenTheQuarters_ThenNothing()
        {
            Interactor hands = lucy.GetComponent<Interactor>();
            Assert.AreEqual(2, cabinet.afterViews.Length, "two lines (round 275)");
            Assert.AreEqual(4, cabinet.askCounter.Length, "the exchange of beat 3 (round 275)");
            Assert.IsNull(cabinet.counter, "the prefab has no counter: the room gives it (R1: the attendant)");
            yield return WaitUntil(() => cabinet.Frame > 5, 8f);

            yield return ViewOnce();
            Assert.AreEqual(Interactor.State.Message, hands.Current);
            Assert.AreEqual(cabinet.afterViews[0], hands.Text, "view 1: her comment on the game");
            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(Interactor.State.Free, hands.Current, "Interact closes her comment");

            yield return ViewOnce();
            Assert.AreEqual(Interactor.State.Message, hands.Current);
            StringAssert.Contains("quarters", hands.Text, "view 2: the quarters");
            yield return Press(InputManager.GameAction.Interact);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(cabinet.Asking, "no counter in the room: no exchange");
            Assert.AreEqual(0, cabinet.Asked);

            yield return ViewOnce();
            Assert.AreEqual(3, cabinet.Views, "view 3 opens the attract mode again");
            Assert.AreEqual(Interactor.State.Free, hands.Current, "view 3: she says nothing");
        }

        /// <summary>Round 275, beat 3: after the quarters she asks the counter (R1: the attendant) for free play, as
        /// subtitles across the shop. Not after cutscene 11 (mk_edgar_unlocked).</summary>
        [UnityTest]
        public IEnumerator AfterTheQuarters_SheAsksTheCounter_ForFreePlay()
        {
            Interactor hands = lucy.GetComponent<Interactor>();
            var attendant = new GameObject("Attendant");
            attendant.transform.position = cabinet.transform.position + new Vector3(6f, 0f, 0f);
            cabinet.counter = attendant;
            StoryFlags.Drop(PsychicPowers.EdgarFlag);
            yield return WaitUntil(() => cabinet.Frame > 5, 8f);

            yield return ViewOnce();
            Assert.IsFalse(cabinet.Asking, "not after view 1");
            yield return Press(InputManager.GameAction.Interact);
            yield return ViewOnce();
            StringAssert.Contains("quarters", hands.Text);
            Assert.IsTrue(cabinet.Asking, "the exchange waits for the quarters line");
            Assert.AreEqual(0, cabinet.Asked, "not while her line shows");
            yield return Press(InputManager.GameAction.Interact);
            yield return WaitUntil(() => cabinet.Asked >= 1, 2f);
            Assert.IsTrue(SubtitleHas("LUCY", "free play"), "she asks for free play");
            yield return WaitUntil(() => cabinet.Asked >= 2, 10f);
            Assert.IsTrue(SubtitleHas("ATTENDANT", "cousin"), "his cousin set it up");
            yield return WaitUntil(() => !cabinet.Asking, 15f);
            Assert.AreEqual(4, cabinet.Asked, "all four lines");
            Assert.AreEqual(Interactor.State.Free, hands.Current);

            // After cutscene 11 she does not ask (the flag, both branches).
            StoryFlags.Raise(PsychicPowers.EdgarFlag);
            Assert.IsFalse(cabinet.CanAskCounter, "not after cutscene 11");
            StoryFlags.Drop(PsychicPowers.EdgarFlag);
            UnityEngine.Object.Destroy(attendant);
        }

        private IEnumerator ViewOnce()
        {
            int views = cabinet.Views;
            yield return Press(InputManager.GameAction.Interact);
            Assert.AreEqual(views + 1, cabinet.Views, "Interact opens the view");
            Assert.IsTrue(cabinet.IsViewing);
            yield return Press(InputManager.GameAction.Interact);
            Assert.IsFalse(cabinet.IsViewing, "Interact closes it");
        }

        private static bool SubtitleHas(string speaker, string words)
        {
            foreach (var line in GlorifiedBody.Subtitles.SubtitleService.Lines)
                if (line.Speaker == speaker && line.Text.Contains(words)) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator Back_ClosesTheView()
        {
            yield return WaitUntil(() => cabinet.Frame > 5, 8f);
            yield return Press(InputManager.GameAction.Interact);
            Assert.IsTrue(cabinet.IsViewing);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Press(InputManager.GameAction.Back);
            Assert.IsFalse(cabinet.IsViewing, "Back closes it");
            Assert.IsTrue(GameManager.Instance.IsPlaying);
        }

        /// <summary>The proof shots for the review: the cabinet from the front and from the side, and the frame the view
        /// shows. Into ~/MEGA/glorified/renders/game/machina_cabinet/ (outside the repo).</summary>
        [UnityTest]
        public IEnumerator Shots_TheCabinetAndTheView()
        {
            yield return WaitUntil(() => cabinet.Frame > 60, 10f);
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/game/machina_cabinet");
            Directory.CreateDirectory(folder);
            Transform face = cabinet.face.transform;
            var camObj = new GameObject("[ShotCamera]");
            var cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.05f;
            var rt = new RenderTexture(960, 720, 24);
            cam.targetTexture = rt;
            var shots = new (string file, Vector3 from)[]
            {
                ("cabinet_front.png", face.position - face.forward * 1.3f + Vector3.up * 0.1f),
                ("cabinet_side.png", cabinet.transform.position + cabinet.transform.right * 1.6f - face.forward * 1.4f + Vector3.up * 1.5f),
                ("cabinet_close.png", face.position - face.forward * 0.55f),
            };
            foreach (var shot in shots)
            {
                camObj.transform.position = shot.from;
                camObj.transform.LookAt(shot.file == "cabinet_side.png" ? cabinet.transform.position + Vector3.up * 1f : face.position);
                yield return null;
                cam.Render();
                Save(rt, Path.Combine(folder, shot.file));
            }
            Save((RenderTexture)cabinet.face.sharedMaterial.GetTexture("_BaseMap"), Path.Combine(folder, "view_frame.png"));
            cam.targetTexture = null;
            UnityEngine.Object.Destroy(camObj);
            rt.Release();
            Debug.Log($"[ArcadeCabinetTests] shots in {folder}");
            Assert.IsTrue(File.Exists(Path.Combine(folder, "cabinet_front.png")));
        }

        private static void Save(RenderTexture rt, string path)
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = before;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }

        private IEnumerator Press(InputManager.GameAction action)
        {
            if (action == InputManager.GameAction.Interact && cabinet.IsViewing) yield return new WaitForSecondsRealtime(ArcadeCabinet.MinViewSeconds + 0.05f);
            pad.Tap(action);
            yield return null;
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
