#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using GlorifiedBody.Cameras;
using GlorifiedBody.Combat;
using GlorifiedBody.Destruction;
using GlorifiedBody.Interaction;

namespace GlorifiedBody.Editor.Destruction
{
    /// <summary>
    /// The one way to build glass (Bruno, round 491: "a helper class for windows: destructible and invincible windows"; round 492:
    /// "the glass is built on those", "that'll ensure it'll have the logic booted up, always"). A level builder makes every pane of
    /// glass with Make (a new box of glass) or Fit (a glass mesh it made itself), so every pane has the GlassPane logic, a
    /// collider, the crack decal of T73 A (round 490) and, for a window that never breaks, her comment from game/examine.csv.
    ///
    /// Destructible: the inner glass (it breaks, CANON round 484). Invincible: the outer windows (they crack, never break).
    /// An invincible window is a lock target, so her blast reaches it (CANON round 484, 4A: "a blast of mk_warspite cracks the
    /// outer ply"). The scenes built before this class: PatchScenes. Numbers PROPOSED.
    /// </summary>
    public static class GlassPanes
    {
        public const string SourceTexture = "~/MEGA/glorified/renders/T73_glass_crack/decals/T_Shared_glass_crack_A2.png"; // round 501: A, bold
        public const string CrackTexturePath = "Assets/_Game/Art/Shared/Decals/T_Shared_glass_crack.png";
        public const string CrackMaterialPath = "Assets/_Game/Resources/" + GlassPane.CrackMaterialResource + ".mat";
        public const string OuterWindowRow = "Outer_Window", OuterWindowCrackedRow = "Outer_Window_Cracked";
        public const float DefaultHealth = 60f;
        public const float BoothDoorHealth = 400f; // the booth door breaks on the second blast (GlassDoor.BlastsToBreak), not on a few shots
        public const float MinColliderDepth = 0.04f; // m: a flat glass face gets a thin box to take the hits

        /// <summary>
        /// THE CALL for a new pane: a box of glass at a centre, turned, of a size in metres (its thin axis is the glass), with the
        /// window glass (WindowGlass: unlit, a 7 % cold tint) unless a look is given. An old child of that name goes first.
        /// </summary>
        public static GlassPane Make(GameObject parent, string name, Vector3 centre, Quaternion rotation, Vector3 size, GlassPane.Kind kind,
            Material look = null, float health = DefaultHealth, int blastsToBreak = 0, bool? lockable = null, Vector3? inward = null)
        {
            Transform old = parent != null ? parent.transform.Find(name) : null;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject pane = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pane.name = name;
            if (parent != null) pane.transform.SetParent(parent.transform, false);
            pane.transform.SetPositionAndRotation(centre, rotation);
            pane.transform.localScale = size;
            Renderer r = pane.GetComponent<Renderer>();
            r.sharedMaterial = look != null ? look : WindowGlass();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return Fit(pane, kind, health, blastsToBreak, lockable, inward);
        }

        /// <summary>
        /// THE CALL for glass a builder made itself (a mesh, a face, a door leaf): it becomes a pane of this kind. It keeps its look
        /// and its collider; a pane with no collider gets a box (at least MinColliderDepth thick). Invincible: a lock target and her
        /// comment. Lockable null: an invincible pane is one, a destructible pane is not (a door adds its own target). Inward: the
        /// side of the room; the lock point stands 0.25 m that way from the middle of the glass, clear of a wall behind the face.
        /// </summary>
        public static GlassPane Fit(GameObject pane, GlassPane.Kind kind, float health = DefaultHealth, int blastsToBreak = 0, bool? lockable = null, Vector3? inward = null)
        {
            pane.isStatic = false;
            if (pane.GetComponent<Collider>() == null)
            {
                BoxCollider box = pane.AddComponent<BoxCollider>();
                MeshFilter mf = pane.GetComponent<MeshFilter>();
                Bounds b = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
                Vector3 size = b.size, scale = DemoAbs(pane.transform.lossyScale);
                for (int i = 0; i < 3; i++)
                    if (size[i] * scale[i] < MinColliderDepth) size[i] = scale[i] > 1e-5f ? MinColliderDepth / scale[i] : MinColliderDepth;
                box.center = b.center;
                box.size = size;
            }
            GlassPane gp = MenuLoopSetup.EnsureComponent<GlassPane>(pane);
            gp.Configure(kind, health, blastsToBreak, GlassPane.DefaultMaxCracks, GlassPane.DefaultCrackSize, CrackMaterial());
            EditorUtility.SetDirty(gp);
            Renderer look = pane.GetComponent<Renderer>();
            Bounds glassBox = look != null ? look.bounds : pane.GetComponent<Collider>().bounds;
            if (lockable ?? kind == GlassPane.Kind.Invincible)
            {
                LockOnTargetable target = MenuLoopSetup.EnsureComponent<LockOnTargetable>(pane);
                var so = new SerializedObject(target);
                so.FindProperty("lockPoint").objectReferenceValue = Point(pane, "[Lock_Point]", glassBox.center + (inward ?? Vector3.zero).normalized * 0.25f);
                so.FindProperty("fallbackHeight").floatValue = 0f;
                so.FindProperty("isProp").boolValue = false;
                so.FindProperty("heavy").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (kind == GlassPane.Kind.Invincible)
            {
                GlassPaneComment c = MenuLoopSetup.EnsureComponent<GlassPaneComment>(pane);
                c.comment = GlorifiedBody.Editor.Demo.DemoRoom.ExamineLine(OuterWindowRow);
                string cracked = GlorifiedBody.Editor.Demo.DemoRoom.ExamineLine(OuterWindowCrackedRow);
                c.crackedComment = cracked == Examinable.DefaultComment ? "" : cracked;
                c.range = 2f;
                c.point = Point(pane, "[Comment_Point]", glassBox.center + (inward ?? Vector3.zero).normalized * 0.3f);
                EditorUtility.SetDirty(c);
            }
            else MenuLoopSetup.RemoveComponent<GlassPaneComment>(pane);
            return gp;
        }

        /// <summary>
        /// The glass of a window: unlit, a 7 % cold tint, no depth write. The lit, glossy glass of the Hold (Act1Art.GlassMaterial)
        /// showed the room's reflection probe over the W9 window and hid the yard (T73 stills); the Dining Hall pane is unlit for the
        /// same reason (T72).
        /// </summary>
        public static Material WindowGlass() => GlorifiedBody.Editor.Demo.DemoRoom.Glass("window_glass", new Color(0.72f, 0.82f, 0.88f), 0.07f);

        /// <summary>An empty child at a world point (the lock point, the comment point), under a holder that cancels the pane's scale.</summary>
        private static Transform Point(GameObject pane, string name, Vector3 at)
        {
            Transform old = pane.transform.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(pane.transform, false);
            go.transform.position = at;
            return go.transform;
        }

        private static Vector3 DemoAbs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>The crack decal: the T73 A texture (1024, clamped, alpha) on a lit, see-through, two-sided material under Resources.</summary>
        public static Material CrackMaterial()
        {
            Debug.Log("[GlassPanes] the crack texture: load");
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CrackTexturePath);
            if (tex == null)
            {
                string src = SourceTexture.Replace("~", System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile));
                if (!File.Exists(src)) { Debug.LogError($"[GlassPanes] no crack texture at {CrackTexturePath} or {src}"); return null; }
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(CrackTexturePath)));
                File.Copy(src, Path.GetFullPath(CrackTexturePath), true);
                AssetDatabase.ImportAsset(CrackTexturePath, ImportAssetOptions.ForceSynchronousImport);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(CrackTexturePath);
            if (importer != null && (importer.maxTextureSize != 1024 || !importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp || !importer.mipmapEnabled || !importer.mipMapsPreserveCoverage || importer.mipmapFilter != TextureImporterMipFilter.KaiserFilter || importer.mipMapBias > -0.49f))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                // The lines are thin: a plain mip chain averages them away at the distance of a fixed camera (the W9 stills, 8 to 10 m).
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = 0.25f;
                importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter; // a sharper chain (round 501)
                importer.mipMapBias = -0.5f;                                   // half a level sharper at a distance
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 1024; // the fixed cameras (round 305): 1024 at most
                importer.anisoLevel = 4;
                Debug.Log("[GlassPanes] the crack texture: import settings (1024, clamp, alpha)");
                importer.SaveAndReimport();
                Debug.Log("[GlassPanes] the crack texture: imported");
            }
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CrackTexturePath);

            var m = AssetDatabase.LoadAssetAtPath<Material>(CrackMaterialPath);
            if (m == null)
            {
                string folder = Path.GetDirectoryName(CrackMaterialPath).Replace('\\', '/');
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
                Debug.Log($"[GlassPanes] the crack material: create in {folder}");
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, CrackMaterialPath);
            }
            // URP Lit, see-through, two-sided, no glow: the look Bruno approved (round 502, the stills of 23:58). A glow was tried
            // (rounds 501 and 502): URP's material check drops the _EMISSION keyword, so it never showed, and the bold A2 texture
            // alone made the crack read.
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.75f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetFloat("_ReceiveShadows", 0f);
            m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent + 10; // after the glass it sits on
            m.SetColor("_EmissionColor", Color.black);
            m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
            Debug.Log("[GlassPanes] the crack material: ready");
            return m;
        }

        // ── the scenes built before the helper ──────────────────────────

        /// <summary>
        /// Puts the helper on the glass of the saved act 1 scenes (Act1 and Act1_Ward), with no rebuild: the W9 yard window
        /// (Invincible) and the H4 booth door (Destructible, its crack bar goes). The builders (DemoNight.Yard, DemoHold) make the
        /// same on the next BuildAll. Batch: tools/unity.sh exec GlorifiedBody.Editor.Destruction.GlassPanes.PatchScenes
        /// </summary>
        public static void PatchScenes()
        {
            CrackMaterial();
            foreach (string path in new[] { GlorifiedBody.Editor.Act1.Act1World.ScenePath, GlorifiedBody.Editor.Act1.Act1World.WardScenePath })
            {
                Debug.Log($"[GlassPanes] {path}: open");
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Debug.Log($"[GlassPanes] {path}: opened, patch");
                int n = PatchOpenScene();
                Debug.Log($"[GlassPanes] {path}: {n} panes on the helper, save");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[GlassPanes] {path}: saved");
            }
        }

        /// <summary>The patch in the open scene. Returns the panes it set.</summary>
        public static int PatchOpenScene()
        {
            int n = 0;
            foreach (GlassDoor door in Object.FindObjectsByType<GlassDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                BoothDoor(door);
                n++;
            }
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Yard_Window").ToArray())
            {
                Transform old = t.Find("Pane");
                if (old == null) continue;
                BoxCollider c = old.GetComponent<BoxCollider>();
                Vector3 size = c != null ? Vector3.Scale(c.size, DemoAbs(old.lossyScale)) : new Vector3(0.1f, 1.4f, 1.4f);
                Vector3 centre = c != null ? old.TransformPoint(c.center) : old.position;
                Transform ground = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(g => g.name == "Yard_Ground");
                Vector3 normal = old.rotation * (size.x <= size.z ? Vector3.right : Vector3.forward);
                Vector3 inward = ground != null && Vector3.Dot(ground.position - centre, normal) > 0f ? -normal : normal;
                Make(t.gameObject, "Pane", centre, old.rotation, size, GlassPane.Kind.Invincible, inward: inward);
                n++;
            }
            // The Dining Hall window (T72, Act1DiningWindow.Build): an outer window, the room to the north of its glass.
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "R399_G18_honeycomb_glass_Model").ToArray())
            {
                Fit(t.gameObject, GlassPane.Kind.Invincible, inward: Vector3.forward);
                n++;
            }
            return n;
        }

        /// <summary>The H4 booth door (GlassDoor): a destructible pane, the first blast cracks it, the second breaks it; the old crack bar goes.</summary>
        public static GlassPane BoothDoor(GlassDoor door)
        {
            GameObject leaf = door.leaf != null ? door.leaf.gameObject : door.gameObject;
            GlassPane pane = Fit(leaf, GlassPane.Kind.Destructible, BoothDoorHealth, GlassDoor.BlastsToBreak, lockable: false);
            Transform parent = door.transform.parent;
            Transform bar = parent != null ? parent.Find(door.name + "_Crack") : null;
            if (bar != null) Object.DestroyImmediate(bar.gameObject);
            EditorUtility.SetDirty(door);
            return pane;
        }

        // ── the stills (T73, phase 2) ───────────────────────────────────

        /// <summary>
        /// The crack at the real distance of the fixed cameras: the W9 yard window with three hits, the H4 booth door with one (the
        /// first blast), each camera of W9 and H4 that sees its pane, with the scene's grade. Not saved. Writes runs/stills/glass_crack/.
        /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Destruction.GlassPanes.Stills
        /// </summary>
        public static void Stills()
        {
            CrackMaterial();
            EditorSceneManager.OpenScene(GlorifiedBody.Editor.Act1.Act1World.ScenePath, OpenSceneMode.Single);
            string dir = Path.GetFullPath("runs/stills/glass_crack");
            Directory.CreateDirectory(dir);
            Random.InitState(490);
            var shots = new List<string>();
            var lines = new List<string>();
            foreach ((string room, string paneName, Vector2[] hits) in new[]
            {
                ("W9", "Yard_Window/Pane", new[] { new Vector2(-0.25f, 0.2f), new Vector2(0.3f, -0.25f), new Vector2(0.05f, 0.4f) }),
                ("H4", "Booth_Door", new[] { new Vector2(0.05f, 0.1f) }),
                ("G18", "R399_G18_honeycomb_glass_Model", new[] { new Vector2(-0.3f, -0.3f), new Vector2(0.05f, -0.45f), new Vector2(0.4f, -0.2f) }),
            })
            {
                GlassPane pane = Object.FindObjectsByType<GlassPane>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .FirstOrDefault(p => (p.transform.parent != null ? p.transform.parent.name + "/" : "") + p.name == paneName || p.name == paneName);
                if (pane == null) { Debug.LogError($"[GlassPanes] no pane {paneName} (run PatchScenes first)"); continue; }
                Bounds b = pane.GetComponent<Renderer>() != null ? pane.GetComponent<Renderer>().bounds : pane.GetComponent<Collider>().bounds;
                var cams = Object.FindObjectsByType<FixedCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(fc => { var own = fc.GetComponentInParent<GlorifiedBody.Rooms.Room>(true); return own != null && own.id == room && !fc.followPlayerYaw; })
                    .Where(fc => Sees(fc, b)).OrderBy(fc => fc.name).ToList();
                // A free view as well: 2.5 m in front of the glass, on the room's side, at her eye (the detail of the decal).
                GlorifiedBody.Rooms.Room home = pane.GetComponentInParent<GlorifiedBody.Rooms.Room>(true);
                Transform lockPoint = pane.transform.Find("[Lock_Point]");
                Vector3 thin = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
                Vector3 inward = lockPoint != null && Vector3.Dot(lockPoint.position - b.center, thin) < 0f ? -thin : thin;
                if (lockPoint == null && cams.Count > 0 && Vector3.Dot(cams[0].transform.position - b.center, thin) < 0f) inward = -thin;
                Vector3 eye = new Vector3(b.center.x, Mathf.Max(b.min.y + 0.6f, Mathf.Min(1.5f + (home != null ? home.transform.position.y : 0f), b.center.y)), b.center.z) + inward * 2.5f;
                var free = new GameObject("Free_" + room + "_close");
                free.transform.SetParent(home != null ? home.transform : null, true);
                free.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(new Vector3(b.center.x, eye.y, b.center.z) - eye));
                FixedCamera freeCam = free.AddComponent<FixedCamera>();
                freeCam.fieldOfView = 50f;
                cams.Add(freeCam);
                foreach (Vector2 h in hits)
                {
                    // A point on the pane: across its wide axis and up, from the side of the first camera.
                    Vector3 across = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
                    Vector3 at = b.center + across * h.x * (Vector3.Dot(b.size, across) * 0.5f) + Vector3.up * h.y * (b.size.y * 0.5f);
                    Vector3 from = cams.Count > 0 ? cams[0].transform.position : at - Vector3.forward;
                    pane.CrackAt(at, (at - from).normalized);
                }
                foreach (FixedCamera fc in cams)
                {
                    float d = Vector3.Distance(fc.transform.position, b.center);
                    Bounds crackBox = b;
                    bool anyHit = false;
                    foreach (Transform crack in pane.transform.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Crack_")))
                    {
                        Renderer cr = crack.GetComponent<Renderer>();
                        if (cr == null) continue;
                        if (!anyHit) { crackBox = cr.bounds; anyHit = true; } else crackBox.Encapsulate(cr.bounds);
                    }
                    lines.Add($"{room}\t{fc.name}\t{d:0.0}\t{pane.Cracks}\t{ScreenBox(fc, crackBox)}");
                    shots.Add(fc.name);
                }
            }
            GlorifiedBody.Editor.Act1.Act1Sauce.GameStills(dir, "", shots.ToArray());
            File.WriteAllLines(Path.Combine(dir, "cameras.tsv"), lines);
            Debug.Log($"[GlassPanes] {shots.Count} stills in {dir}:\n" + string.Join("\n", lines));
        }

        /// <summary>The pane's box on a 1920 x 1080 frame of the camera: x0 y0 x1 y1 in pixels, y down.</summary>
        private static string ScreenBox(FixedCamera fc, Bounds b)
        {
            var go = new GameObject("[Box]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(fc.transform.position, fc.transform.rotation);
            cam.fieldOfView = fc.fieldOfView;
            cam.aspect = 16f / 9f;
            cam.nearClipPlane = FixedCamera.NearClip;
            float x0 = 1f, y0 = 1f, x1 = 0f, y1 = 0f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 v = cam.WorldToViewportPoint(corner);
                x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); y0 = Mathf.Min(y0, v.y); y1 = Mathf.Max(y1, v.y);
            }
            Object.DestroyImmediate(go);
            int X(float v) => Mathf.RoundToInt(Mathf.Clamp01(v) * 1920f);
            int Y(float v) => Mathf.RoundToInt((1f - Mathf.Clamp01(v)) * 1080f);
            return $"{X(x0)} {Y(y1)} {X(x1)} {Y(y0)}";
        }

        /// <summary>The camera sees the pane: its centre in the frame, 2 m away or more, no solid of the Default layer on the line.</summary>
        private static bool Sees(FixedCamera fc, Bounds b)
        {
            Vector3 eye = fc.transform.position, to = b.center - eye;
            if (to.magnitude < 2f) return false;
            var go = new GameObject("[Sees]");
            Camera cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(eye, fc.transform.rotation);
            cam.fieldOfView = fc.fieldOfView;
            cam.aspect = 16f / 9f;
            Vector3 v = cam.WorldToViewportPoint(b.center);
            Object.DestroyImmediate(go);
            if (v.z <= 0f || v.x < 0.03f || v.x > 0.97f || v.y < 0.03f || v.y > 0.97f) return false;
            foreach (RaycastHit hit in Physics.RaycastAll(eye, to.normalized, to.magnitude - 0.1f, 1, QueryTriggerInteraction.Ignore))
                if (!hit.collider.GetComponentInParent<GlassPane>() && hit.collider.GetComponent<Renderer>() != null && hit.collider.GetComponent<Renderer>().enabled) return false;
            return true;
        }
    }
}
#endif
