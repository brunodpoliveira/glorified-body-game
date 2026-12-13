using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Interaction;
using GlorifiedBody.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The code painted large on the wall of W14 (Bruno, 2026-12-13: the obligatory clue "has to be harder to miss") on the saved Act1
    /// scene: the paint is in W14 on the north wall at its size, Lucy's comment and the scan C12 are on it, and the W14 cameras show it
    /// (in frame and not hidden by the ribs, the pads or the props: a sample grid of 8 x 8 points on the paint). The camera of the floor
    /// in front of the doorway from W2 (the camera as she comes in) must see all of it. The scan C13 on the code terminal of W13 points
    /// back at the wall (round 727). Round 728: the paint is the only copy of the code in W14 (no drawing 2, no crayon code), in both
    /// saved scenes. Nothing is saved.
    /// Batch: tools/unity.sh test editmode "W14WallCodeSceneTests"
    /// </summary>
    public class W14WallCodeSceneTests
    {
        private const int Grid = 8;

        [Test]
        public void ThePaintedCode_IsOnTheW14Wall_ExaminedAndScanned_AndTheCamerasShowIt()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room w14 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == "W14");
            Transform paint = w14.transform.Find("[Props]/" + Act1W14WallCode.Name);
            Assert.IsNotNull(paint, "the painted code in W14 (Act1W14WallCode.Patch)");
            Renderer rend = paint.GetComponent<Renderer>();
            Assert.IsTrue(rend != null && rend.enabled && paint.gameObject.activeInHierarchy, "shown");
            Assert.IsNotNull(rend.sharedMaterial.GetTexture("_BaseMap"), "the paint texture");
            Assert.IsTrue(w14.Contains(paint.position, 0.3f), "in W14");
            Vector3 local = w14.transform.InverseTransformPoint(paint.position);
            Assert.AreEqual(w14.rect.w - 0.15f, local.z, 0.02f, "on the face of the north wall");
            Assert.GreaterOrEqual(paint.lossyScale.x, 1.0f, "large: 1 m wide or more");
            Assert.GreaterOrEqual(paint.lossyScale.y, 1.1f, "large: 1.1 m high or more (two rows of digits about 0.45 m high)");
            Assert.Greater(rend.bounds.min.y - w14.transform.position.y, 0.5f, "off the floor");
            Assert.Greater(Vector3.Dot(paint.up, Vector3.down), 0.99f, "the half turn of the cube's -z face: the digits upright");

            Examinable look = paint.GetComponent<Examinable>();
            Assert.IsNotNull(look, "the Interact key: Lucy's comment");
            Assert.AreEqual(Act1W14WallCode.Comment(), look.comment, "the row W14_Wall_Code of game/examine.csv");
            StringAssert.DoesNotContain("PLACEHOLDER", look.comment, "Lucy's line of round 727 (CANON)");
            Assert.IsFalse(look.IsContainer);
            Scannable scan = paint.GetComponent<Scannable>();
            Assert.IsNotNull(scan, "the Scan key");
            Assert.AreEqual(Act1W14WallCode.ScanId, scan.scanId);
            Assert.IsNotNull(scan.image, "a picture, or the scanner skips it (the placeholder card)");
            StringAssert.Contains(Act1W14WallCode.ScanNumber, scan.caption, "the scan C12");
            Assert.GreaterOrEqual(look.range, 1.5f);
            Assert.GreaterOrEqual(scan.range, 1.5f);

            // Where she stands to read it: 1 m in front of the paint, on the floor, is in the reach of both keys.
            Vector3 stand = new Vector3(paint.position.x, w14.transform.position.y, paint.position.z) - w14.transform.forward * 1.0f;
            Assert.LessOrEqual(Vector3.ProjectOnPlane(look.Point - stand, Vector3.up).magnitude, look.range);
            Assert.LessOrEqual(Vector3.ProjectOnPlane(scan.FocusPoint - stand, Vector3.up).magnitude, scan.range);

            // The camera lines: the room's solids, and the ribs, the pads and the props as they are drawn (temporary mesh colliders).
            foreach (MeshFilter mf in w14.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.transform == paint || mf.GetComponent<Collider>() != null) continue;
                Renderer r = mf.GetComponent<Renderer>();
                if (r == null || !r.enabled || !mf.gameObject.activeInHierarchy) continue;
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
            Physics.SyncTransforms();
            int solid = ~LayerMask.GetMask("Player", "Enemy", "BodyPart", "Debris", "Ignore Raycast", "UI");
            var points = new List<Vector3>();
            for (int i = 0; i < Grid; i++)
                for (int j = 0; j < Grid; j++)
                    points.Add(paint.TransformPoint(new Vector3((i + 0.5f) / Grid - 0.5f, (j + 0.5f) / Grid - 0.5f, -0.5f)));

            var tmp = new GameObject("[TestCam]").AddComponent<Camera>();
            tmp.aspect = 16f / 9f;
            var seen = new Dictionary<FixedCamera, (float part, float px)>();
            foreach (FixedCamera fc in w14.GetComponentsInChildren<FixedCamera>(true))
            {
                tmp.transform.SetPositionAndRotation(fc.transform.position, fc.transform.rotation);
                tmp.fieldOfView = fc.fieldOfView;
                int ok = 0;
                foreach (Vector3 p in points)
                {
                    Vector3 vp = tmp.WorldToViewportPoint(p);
                    if (vp.z <= 0f || vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.02f || vp.y > 0.98f) continue;
                    Vector3 to = p - fc.transform.position;
                    if (Physics.Raycast(fc.transform.position, to.normalized, to.magnitude - 0.02f, solid, QueryTriggerInteraction.Ignore)) continue;
                    ok++;
                }
                float top = tmp.WorldToViewportPoint(paint.TransformPoint(new Vector3(0f, 0.5f, -0.5f))).y, bottom = tmp.WorldToViewportPoint(paint.TransformPoint(new Vector3(0f, -0.5f, -0.5f))).y;
                seen[fc] = (ok / (float)points.Count, Mathf.Abs(top - bottom) * 720f);
            }
            Object.DestroyImmediate(tmp.gameObject);
            Debug.Log("[W14WallCode] " + string.Join("; ", seen.OrderBy(k => k.Key.name).Select(k => $"{k.Key.name} sees {k.Value.part * 100f:0}% of the paint, {k.Value.px:0} px high at 720p")));

            // The camera as she comes in: the zone over the floor 0.7 m in from the doorway of W2.
            Room.Exit door = w14.exits.First(e => e.to == "W2");
            Vector3 inside = w14.transform.TransformPoint(door.mouth) - w14.transform.TransformDirection(door.outward).normalized * 0.7f;
            CameraZone zone = w14.GetComponentsInChildren<CameraZone>(true).Where(z => z.fixedCamera != null && z.Contains(inside + Vector3.up)).OrderByDescending(z => z.priority).FirstOrDefault();
            Assert.IsNotNull(zone, "a W14 camera holds the doorway from W2");
            FixedCamera entry = zone.fixedCamera;
            Debug.Log($"[W14WallCode] the camera at the doorway from W2: {entry.name}");
            Assert.IsTrue(seen.ContainsKey(entry), "the doorway camera is a W14 camera");
            Assert.GreaterOrEqual(seen[entry].part, 0.99f, $"{entry.name} (she comes in) shows all the paint");
            // Large in the frame: 75 px at 720p or more (each row of digits over 30 px; the small crayon numbers of round 292 were about 17 px).
            Assert.GreaterOrEqual(seen[entry].px, 75f, $"{entry.name}: the paint is large in the frame (two rows of digits)");
            Assert.GreaterOrEqual(seen.Count(k => k.Value.part >= 0.8f), 3, "three W14 cameras or more show most of the paint");
        }

        /// <summary>
        /// Round 728 (Bruno, 2026-12-13: "remove the paper illustration with the 8675309 clue; keep only the large painted one ( i also see a
        /// smal faintedo ne, delete it aw well)"): in W14 only the paint shows the code. No drawing 2 (the door with the red dot and the
        /// code), no crayon code Sign_Code, no other text, texture, material, comment or caption with the digits; the five other drawings
        /// stay. Both saved scenes (Act1 and the ward slice).
        /// </summary>
        [TestCase(Act1World.ScenePath)]
        [TestCase(Act1World.WardScenePath)]
        public void W14_ShowsTheCode_OnlyInThePaint(string path)
        {
            if (!System.IO.File.Exists(path)) Assert.Ignore("no scene " + path);
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Room w14 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == "W14");
            Transform paint = w14.transform.Find("[Props]/" + Act1W14WallCode.Name);
            Assert.IsNotNull(paint, "the large paint stays");
            var found = new List<string>();
            var names = new[] { "8675309", "w14_code_crayon", "red_dot", "drawing_2" };
            bool Code(string s)
            {
                if (string.IsNullOrEmpty(s)) return false;
                string flat = s.Replace(" ", "").Replace("-", "").ToLowerInvariant();
                return names.Any(flat.Contains);
            }
            foreach (Transform t in w14.GetComponentsInChildren<Transform>(true))
            {
                if (t == paint || t.IsChildOf(paint)) continue;
                if (t.name == Act1W14Drawings.CrayonCode || t.name.StartsWith($"{Act1W14Drawings.Prefix}{Act1W14Drawings.Removed}_") || Code(t.name))
                    found.Add("object " + t.name);
                foreach (Renderer r in t.GetComponents<Renderer>())
                    foreach (Material m in r.sharedMaterials.Where(m => m != null))
                    {
                        if (Code(m.name)) found.Add($"{t.name}: material {m.name}");
                        Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
                        if (tex != null && Code(tex.name)) found.Add($"{t.name}: texture {tex.name}");
                    }
                foreach (Component c in t.GetComponents<Component>().Where(c => c != null))
                {
                    var text = c.GetType().GetProperty("text", typeof(string));
                    if (text != null && text.CanRead && Code(text.GetValue(c) as string)) found.Add($"{t.name}: {c.GetType().Name} text");
                }
                Examinable look = t.GetComponent<Examinable>();
                if (look != null && Code(look.comment)) found.Add($"{t.name}: the examine line");
                Scannable scan = t.GetComponent<Scannable>();
                if (scan != null && Code(scan.caption)) found.Add($"{t.name}: the scan caption");
            }
            Assert.IsEmpty(found, "W14 shows the code only in the large paint: " + string.Join("; ", found));
            Transform props = w14.transform.Find("[Props]");
            foreach (int n in new[] { 1, 3, 4, 5, 6 })
                Assert.IsNotNull(props.Find($"{Act1W14Drawings.Prefix}{n}_{Act1W14Drawings.Name(n)}"), $"drawing {n} stays");
            Debug.Log($"[W14WallCode] {System.IO.Path.GetFileNameWithoutExtension(path)}: the code only in {paint.name}");
        }

        [Test]
        public void TheCodeTerminalOfW13_HasTheScanC13()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room w13 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == "W13");
            CodeTerminal terminal = Act1W14WallCode.Terminal(w13);
            Assert.IsNotNull(terminal, "the code terminal of the security post");
            Assert.AreEqual("8675309", terminal.code, "the code of the wall");
            Transform child = terminal.transform.Find(Act1W14WallCode.TerminalScanName);
            Assert.IsNotNull(child, "the scan C13 on the terminal (Act1W14WallCode.Patch)");
            Assert.IsTrue(child.gameObject.activeInHierarchy, "active");
            Scannable scan = child.GetComponent<Scannable>();
            Assert.IsNotNull(scan, "the Scan key");
            Assert.AreEqual(Act1W14WallCode.TerminalScanId, scan.scanId);
            Assert.IsNotNull(scan.image, "a picture, or the scanner skips it (the placeholder card)");
            StringAssert.Contains(Act1W14WallCode.TerminalScanNumber, scan.caption, "the scan C13");
            Assert.AreEqual(1, terminal.GetComponentsInChildren<Scannable>(true).Count(s => s.scanId == Act1W14WallCode.TerminalScanId), "one C13");
            // Where she stands to use the terminal (its Interact point) is in the reach of the scan.
            Vector3 stand = terminal.Point;
            Assert.LessOrEqual(Vector3.ProjectOnPlane(scan.FocusPoint - stand, Vector3.up).magnitude, scan.range, "she scans it from the place where she types the code");
            Assert.IsTrue(w13.Contains(scan.FocusPoint, 0.3f), "in W13");
            Debug.Log($"[W14WallCode] C13 on {terminal.name} at {scan.FocusPoint:F2}, she stands {Vector3.ProjectOnPlane(scan.FocusPoint - stand, Vector3.up).magnitude:0.00} m from it, range {scan.range}");
        }
    }
}
