#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Automation;
using GlorifiedBody.Saving;
using GlorifiedBody.Story;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The cutscenes with picked art (2026-12-06): 04b (round 577, T74), 07c (round 361, T61 cut 3) and 08b (rounds 587 and 588, T75).
    /// Each one plays to its end in the SCRIPT TEST room: every still is a picked still at 16:9 (not a card), the subtitles come in the
    /// order of the writers' file, a video shot shows a picture (not black) and lasts its clip. A frame of each goes to
    /// ~/MEGA/glorified/renders/game/act1_slice/placed_art_20261206/. Batch: tools/unity.sh test playmode PickedCutsceneTests.
    /// </summary>
    public class PickedCutsceneTests
    {
        private const string Room = "ScriptTest";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel(Room);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == Room && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            Assert.AreEqual(Room, SceneManager.GetActiveScene().name);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (CutscenePlayer.IsPlaying) CutscenePlayer.Skip();
            yield return WaitUntil(() => !CutscenePlayer.IsPlaying, 5f);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Cutscene04b_TheTwelvePickedStills_AndTheLinesOfRound577() =>
            PlaysToTheEnd("cutscene_cs04b", 12, 0, new[] { "TECHNICIAN", "PROGRAM", "PROGRAM", "PROGRAM", "NURSE", "TECHNICIAN" }, "cs04b");

        [UnityTest]
        public IEnumerator Cutscene07c_TheSevenPickedStills_TheCorkClip_AndTheLinesOfTheScript() =>
            PlaysToTheEnd("cutscene_07c_the_party", 13, 1,
                new[] { "THE ROOM", "THE ROOM", "THE ROOM", "A GUARD", "ROSA", "SCIENTIST", "A NURSE", "SCIENTIST", "THE ROOM", "ROSA", "GENE", "THE ROOM" }, "cs07c");

        [UnityTest]
        public IEnumerator Cutscene08b_ThePickedCut_PlaysWhole() =>
            PlaysToTheEnd("cutscene_08b_the_showcase", 0, 1, new string[0], "cs08b");

        private static IEnumerator PlaysToTheEnd(string resource, int stills, int videos, string[] speakers, string tag)
        {
            CutsceneAsset asset = Resources.Load<CutsceneAsset>("Cutscenes/" + resource);
            Assert.IsNotNull(asset, resource);
            // The first test of a run comes in while the loading screen still holds the game: try for 10 s.
            bool started = false;
            float tStart = Time.realtimeSinceStartup;
            while (!(started = CutscenePlayer.Play(asset)) && Time.realtimeSinceStartup - tStart < 10f) yield return null;
            Assert.IsTrue(started, "it starts");
            yield return WaitUntil(() => CutscenePlayer.ShotIndex >= 0, 5f);
            int lastShot = -1, seenStills = 0, seenVideos = 0, frames = 0;
            var lines = new List<string>();
            var bad = new List<string>();
            float shotStart = 0f;
            float t0 = Time.realtimeSinceStartup;
            while (CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 180f)
            {
                int shot = CutscenePlayer.ShotIndex;
                if (shot != lastShot && shot >= 0 && shot < asset.shots.Length)
                {
                    if (lastShot >= 0 && asset.shots[lastShot].video != null)
                    {
                        float lasted = Time.realtimeSinceStartup - shotStart;
                        if (lasted < (float)asset.shots[lastShot].video.length * 0.9f) bad.Add($"shot {lastShot}: the clip lasted {lasted:0.0} s of {asset.shots[lastShot].video.length:0.0} s");
                    }
                    lastShot = shot;
                    shotStart = Time.realtimeSinceStartup;
                    yield return null;
                    CutsceneAsset.Shot s = asset.shots[shot];
                    SubtitleService.Line line = SubtitleService.Lines.FirstOrDefault(l => l.Owner == CutscenePlayer.SubtitleKey);
                    if (line != null) lines.Add(line.Speaker);
                    if (s.video != null)
                    {
                        seenVideos++;
                        yield return new WaitForSecondsRealtime(Mathf.Min(3f, (float)s.video.length * 0.4f));
                        float lum = Luminance(CutscenePlayer.Showing as RenderTexture);
                        if (lum < 0.03f) bad.Add($"shot {shot}: the video picture is black ({lum:0.000})");
                        Frame($"{tag}_shot{shot:00}_video.png");
                        frames++;
                    }
                    else
                    {
                        Texture tex = CutscenePlayer.Showing;
                        if (tex == null || !tex.name.StartsWith(tag + "_s")) bad.Add($"shot {shot}: {(tex != null ? tex.name : "no picture")}, not a picked still");
                        else
                        {
                            seenStills++;
                            if (Mathf.Abs((float)tex.width / tex.height - 16f / 9f) > 0.01f) bad.Add($"shot {shot}: {tex.name} is {tex.width} x {tex.height}, not 16:9");
                        }
                        if (frames < 3 && (shot % 4 == 1 || line != null && frames == 0)) { yield return new WaitForSecondsRealtime(0.4f); Frame($"{tag}_shot{shot:00}.png"); frames++; }
                    }
                }
                yield return null;
            }
            Debug.Log($"[PickedCutsceneTests] {asset.cutsceneId}: {seenStills} picked stills, {seenVideos} videos, lines {string.Join(", ", lines)}, {Time.realtimeSinceStartup - t0:0.0} s");
            Assert.IsFalse(CutscenePlayer.IsPlaying, "it ends");
            Assert.IsEmpty(bad, string.Join("; ", bad));
            Assert.AreEqual(stills, seenStills, "the picked stills");
            Assert.AreEqual(videos, seenVideos, "the video shots");
            CollectionAssert.AreEqual(speakers, lines, "the subtitles, in the order of the file");
            yield return WaitUntil(() => GameManager.Instance.IsPlaying, 5f);
            Assert.IsTrue(StoryFlags.Has(asset.DoneFlag), "its flag is up");
        }

        private static float Luminance(RenderTexture rt)
        {
            if (rt == null) return 0f;
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            Color32[] px = tex.GetPixels32();
            UnityEngine.Object.Destroy(tex);
            double sum = 0;
            for (int i = 0; i < px.Length; i += 37) sum += (px[i].r * 0.299 + px[i].g * 0.587 + px[i].b * 0.114) / 255.0;
            return (float)(sum / (px.Length / 37.0));
        }

        /// <summary>The screen as the player sees it (the overlay canvases drawn through the main camera), 1920 x 1080.</summary>
        private static void Frame(string name)
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MEGA", "glorified", "renders", "game", "act1_slice", "placed_art_20261206");
            Directory.CreateDirectory(folder);
            Camera cam = Camera.main;
            if (cam == null) return;
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            foreach (Canvas c in canvases)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.05f + (1000 - c.sortingOrder) * 0.0001f;
            }
            Canvas.ForceUpdateCanvases();
            try { ShotRenderer.Render(cam, Path.Combine(folder, name), 1920, 1080, useTargetTexture: true); }
            finally { foreach (Canvas c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay; }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
