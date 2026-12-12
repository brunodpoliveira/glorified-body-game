using System.IO;
using GlorifiedBody.Automation;
using GlorifiedBody.Editor.Automation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Editor.Props
{
    /// <summary>
    /// A check of the T54 server rack's LED shader (GB_RackLed): the face of the rack at three times (the material's
    /// _TimeOffset at 0, 0.7 and 1.4 s), so the scroll and the flicker show in still shots. Batch:
    /// tools/unity.sh exec GlorifiedBody.Editor.Props.RackLedCheck.Shots
    /// </summary>
    public static class RackLedCheck
    {
        public static void Shots()
        {
            string outDir = AutomationArgs.Get("-gbPropShots", Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "MEGA/glorified/renders/tests/T51_stock_props/unity_import/shots"));
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientLight = new Color(0.3f, 0.3f, 0.32f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StockProps.Folder + "/server_rack/PF_Shared_server_rack.prefab");
            if (prefab == null) { Debug.LogError("[RackLedCheck] no rack prefab"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var led = AssetDatabase.LoadAssetAtPath<Material>(StockProps.Folder + "/server_rack/M_Shared_server_rack_rack_led.mat");
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.06f);
            cam.fieldOfView = 40f;
            cam.transform.position = new Vector3(1.2f, 1.2f, 2.6f);
            cam.transform.LookAt(new Vector3(0f, 0.9f, 0f));
            foreach (float t in new[] { 0f, 0.7f, 1.4f })
            {
                led.SetFloat("_TimeOffset", t);
                ShotRenderer.Render(cam, Path.Combine(outDir, "server_rack_led_t" + t.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ".png"), 512, 512, useTargetTexture: true);
            }
            led.SetFloat("_TimeOffset", 0f);
            Object.DestroyImmediate(go);
            Debug.Log("[RackLedCheck] three shots in " + outDir);
        }
    }
}
