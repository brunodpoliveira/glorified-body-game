using System.IO;
using GlorifiedBody.Automation;
using GlorifiedBody.Editor.Automation;
using GlorifiedBody.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace GlorifiedBody.Editor.UI
{
    /// <summary>
    /// Shots of the credits pages (2026-11-17), one a page, rendered through a camera in an empty scene. The menu bot
    /// cannot take them: OverlayShot on the credits canvas crashed the batch editor every run, though the screen draws
    /// fine in play. Batch: tools/unity.sh exec GlorifiedBody.Editor.UI.CreditsShots.Run
    /// </summary>
    public static class CreditsShots
    {
        public static void Run()
        {
            string outDir = AutomationArgs.Get("-gbShots", Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/tests/T46_main_menu/credits"));
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.08f);
            string[] names = { "staff", "models", "references", "ai", "tools" };
            for (int i = 0; i < names.Length; i++)
            {
                var go = new GameObject("Credits");
                var credits = go.AddComponent<CreditsUI>();
                credits.ShowPage(i);
                Canvas canvas = credits.Canvas;
                canvas.gameObject.SetActive(true);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                foreach (var r in canvas.GetComponentsInChildren<RectTransform>()) LayoutRebuilder.MarkLayoutForRebuild(r);
                Canvas.ForceUpdateCanvases();
                ShotRenderer.Render(cam, Path.Combine(outDir, $"credits_{i + 1}_{names[i]}.png"), 1920, 1080, useTargetTexture: true);
                Object.DestroyImmediate(go);
                Debug.Log($"[CreditsShots] {names[i]}");
            }
        }
    }
}
