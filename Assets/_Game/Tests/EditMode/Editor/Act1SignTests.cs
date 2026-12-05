using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Rooms;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The T59 sign look in Act1.unity (rounds 344, 346, 348; production/tests/T59_sign_look/BRIEF.md §2), on the saved scene: the words
    /// are lit TextMeshPro with no best fit, in the font of the group; the plate has the texture the inventory gives; only screens glow;
    /// the H5 floor sign is a flat decal; the tube warning is placed; the LED clock is DSEG7 Classic; no legacy Text or Arial on a sign.
    /// </summary>
    public class Act1SignTests
    {
        [Test]
        public void EverySign_HasTheT59Look()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            var fails = new List<string>();
            SignWords[] signs = Object.FindObjectsByType<SignWords>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            TMP_FontAsset rc = SignText.Font(SignText.Face.RobotoCondensed), arimo = SignText.Font(SignText.Face.Arimo);
            int code = 0, own = 0, glowing = 0, small = 0;
            foreach (SignWords s in signs)
            {
                Room room = s.GetComponentInParent<Room>(true);
                string id = room != null ? room.id : "";
                string where = $"{id}/{s.name}";
                Act1Signs.Row row = Act1Signs.RowFor(s.name, id);
                if (s.GetComponentsInChildren<UnityEngine.UI.Text>(true).Length > 0) fails.Add(where + ": a legacy UI.Text");
                if (string.IsNullOrEmpty(s.words) && s.name != "Sign_Riser_Note") fails.Add(where + ": no words on SignWords");
                // The plate: the texture of the inventory row (own) or of the group plate, on a URP Lit material; emission only on a screen.
                string expected = row.Plate == Act1Signs.Plate.Slide ? "" : Act1Signs.TextureName(row.Plate == Act1Signs.Plate.Own ? row.Texture : null);
                if (row.Plate == Act1Signs.Plate.Own && s.texture != expected) fails.Add($"{where}: texture {s.texture}, the inventory says {expected}");
                if (row.Plate != Act1Signs.Plate.Own && row.Plate != Act1Signs.Plate.Slide && !s.texture.StartsWith("T_Shared_sign_plate_")) fails.Add($"{where}: texture {s.texture}, not a group plate");
                if (s.plate != row.Plate.ToString().ToLowerInvariant()) fails.Add($"{where}: plate {s.plate}, the table says {row.Plate}");
                Transform face = s.transform.Find("Face");
                if (row.Plate != Act1Signs.Plate.Slide)
                {
                    Renderer fr = face != null ? face.GetComponent<Renderer>() : null;
                    Material fm = fr != null ? fr.sharedMaterial : null;
                    if (fm == null) fails.Add(where + ": no face");
                    else
                    {
                        // A note she can pick up is unlit, as every pickup (Act1HoldFixes.UnlitPickups, Bruno 2026-12-04).
                        bool pickup = s.GetComponentInParent<GlorifiedBody.Interaction.ItemPickup>(true) != null;
                        string want = pickup ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit";
                        if (fm.shader.name != want) fails.Add($"{where}: face shader {fm.shader.name}, not {want}");
                        Texture tex = fm.GetTexture("_BaseMap");
                        if (tex == null || tex.name != s.texture) fails.Add($"{where}: face texture {(tex != null ? tex.name : "none")}, SignWords says {s.texture}");
                        bool screen = row.Plate == Act1Signs.Plate.Crt || row.Plate == Act1Signs.Plate.Lcd;
                        if (fm.IsKeywordEnabled("_EMISSION") != screen) fails.Add($"{where}: emission {fm.IsKeywordEnabled("_EMISSION")} (only screens glow)");
                    }
                }
                TextMeshPro tmp = s.transform.Find("Words")?.GetComponent<TextMeshPro>();
                if (row.Plate == Act1Signs.Plate.Own)
                {
                    own++;
                    if (tmp != null) fails.Add(where + ": an own texture with code text over it");
                    continue;
                }
                code++;
                if (tmp == null) { fails.Add(where + ": no TextMeshPro"); continue; }
                if (tmp.enableAutoSizing) fails.Add(where + ": auto size (best fit) is on");
                if (tmp.font != rc && tmp.font != arimo) fails.Add($"{where}: font {tmp.font?.name}");
                if (tmp.font != (Act1Signs.FaceOf(row.Plate, s.words) == SignText.Face.Arimo ? arimo : rc)) fails.Add($"{where}: font {tmp.font?.name}, the group wants {Act1Signs.FaceOf(row.Plate, s.words)}");
                string shader = tmp.fontSharedMaterial != null ? tmp.fontSharedMaterial.shader.name : "none";
                bool glow = Act1Signs.Glows(row.Plate);
                if (shader != (glow ? SignText.UnlitShader : SignText.LitShader)) fails.Add($"{where}: text shader {shader}");
                if (glow) glowing++;
                if (tmp.text != s.words) fails.Add($"{where}: the text '{tmp.text}' is not the words '{s.words}'");
                if (s.capPixels > 0f && s.capPixels < Act1Signs.MinCapPixels - 0.05f) small++;
            }
            // The H5 floor sign: a flat decal 2 mm over the (glass) floor, 2.0 x 0.86 m, no yellow box; the tube warning beside the outer door.
            SignWords gap = signs.FirstOrDefault(x => x.name == "Sign_Gap");
            Room h5 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "H5");
            if (gap == null || h5 == null) fails.Add("H5: no floor sign");
            else
            {
                Renderer face = gap.transform.Find("Face").GetComponent<Renderer>();
                Bounds b = face.bounds;
                if (b.size.y > 0.001f) fails.Add($"H5 floor sign: not flat ({b.size.y:0.0000} m tall)");
                // 2 mm over the glass floor of the cell, when it has one (Act1HoldFixes, Bruno 2026-12-04: "the 100ft drop placard is also behind the glass").
                Transform glassFloor = h5.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Glass_Floor");
                float under = glassFloor != null ? glassFloor.GetComponent<Renderer>().bounds.max.y : h5.BaseY;
                if (Mathf.Abs(b.center.y - under - 0.002f) > 0.0015f) fails.Add($"H5 floor sign: {b.center.y - under:0.0000} m over the {(glassFloor != null ? "glass floor" : "floor")}, not 0.002");
                Vector2 ground = new Vector2(Mathf.Max(b.size.x, b.size.z), Mathf.Min(b.size.x, b.size.z));
                if (Vector2.Distance(ground, new Vector2(2.0f, 0.86f)) > 0.01f) fails.Add($"H5 floor sign: {ground.x:0.00} x {ground.y:0.00} m, not 2.0 x 0.86");
                if (gap.transform.Find("Sign_Plate_Model") != null || gap.transform.Find("Plate").GetComponent<Renderer>().enabled) fails.Add("H5 floor sign: the raised slab is still there");
                if (h5.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Gap_Warning")) fails.Add("H5: the yellow box Gap_Warning is still there");
                CollectionAssert.AreEqual(GlorifiedBody.Editor.Demo.DemoHold.GapSignWords(), gap.Lines, "the floor sign's words (round 314)");
            }
            SignWords tube = signs.FirstOrDefault(x => x.name == "Sign_Tube_Warning");
            if (tube == null) fails.Add("H5: no tube warning");
            else StringAssert.StartsWith("TUBE CONTROL IS ON THE LANDING.", tube.words);
            // The LED clock of every save machine: DSEG7 Classic.
            Font led = AssetDatabase.LoadAssetAtPath<Font>(SignText.LedFontPath);
            TextMesh[] clocks = Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Led_Clock").ToArray();
            if (clocks.Length == 0) fails.Add("no LED clock");
            foreach (TextMesh c in clocks) if (c.font != led) fails.Add($"{c.transform.parent?.name}/Led_Clock: font {c.font?.name}");
            // No legacy Arial on any text of the level.
            foreach (TextMesh t in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.font != null && t.font.name == "LegacyRuntime") fails.Add($"{t.name}: LegacyRuntime.ttf");
            Debug.Log($"[Act1SignTests] {signs.Length} signs: {code} code text ({glowing} screens glow), {own} own textures; {small} under {Act1Signs.MinCapPixels} px " +
                      $"(reported by the build); {clocks.Length} LED clocks; {fails.Count} faults" + (fails.Count > 0 ? ":\n" + string.Join("\n", fails) : ""));
            Assert.IsEmpty(fails, string.Join("\n", fails));
            Assert.Greater(signs.Length, 80, "about 88 signs in the inventory");
        }
    }
}
