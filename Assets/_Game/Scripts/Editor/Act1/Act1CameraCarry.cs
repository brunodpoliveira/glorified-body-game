using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The camera rigs of the saved scene, carried through a rebuild (2026-12-14, Bruno: "Build the carry"). The camera passes of the build
    /// (Reframe, FixFlips, AddForCoverage, ExitsAndFrames) are searches: their result depends on the scene they start on. The saved cameras
    /// are the result of many passes and patches on saved scenes (T84 steps 2, F, G and V, CamFix), so a fresh build finds other cameras
    /// (the BuildAll of 2026-12-14 lost Cam_G4_08, Cam_G17_add2, Cam_G20_exit0, Cam_W8_exit0 and moved 31 cameras).
    /// Read takes, from the saved scene, the rig of each room: its [Cameras] group (the cameras, their zones and gates) and the
    /// ShotPoint_ markers at the room root. Apply puts each rig back in the built room, if the room's shell (rect, height, below, place
    /// and exits) did not change, and points every reference of the scene at the carried objects. A room with a new shell keeps the
    /// build's cameras, and the report names it. The CameraSight lists stay empty here: Act1SightCarry fills them after Resight.
    /// GB_CAMERA_CARRY=0 turns it off.
    /// </summary>
    public static class Act1CameraCarry
    {
        public static bool On => Environment.GetEnvironmentVariable("GB_CAMERA_CARRY") != "0";

        public sealed class Ref { public string prop, path, type; public int index; }
        public sealed class Comp { public string type, json; public List<Ref> refs = new List<Ref>(); }
        public sealed class Obj
        {
            public string rel, parentRel, name, tag;
            public bool active;
            public int layer;
            public StaticEditorFlags flags;
            public Vector3 pos, scale;
            public Quaternion rot;
            public List<Comp> comps = new List<Comp>();
        }
        public sealed class Rig { public string room, shell; public int cameras; public List<Obj> objs = new List<Obj>(); }
        /// <summary>What Read takes from the saved scene: the camera rig of each room and the hand-fix poses (PoseRows).</summary>
        public sealed class Saved
        {
            public List<Rig> rigs = new List<Rig>();
            public List<Pose> poses = new List<Pose>();
            // The name of the saved scene (Act1, Act1_Ward). In a build the new scene has no name before its first save.
            public string scene = "";
        }

        private static readonly HashSet<string> SkipProps = new HashSet<string> { "m_GameObject", "m_PrefabInstance", "m_CorrespondingSourceObject", "m_PrefabAsset", "m_Script" };

        /// <summary>The rooms of the open scene (the Room components under [World]).</summary>
        private static List<Room> Rooms()
        {
            GameObject world = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "[World]");
            return world == null ? new List<Room>() : world.GetComponentsInChildren<Room>(true).ToList();
        }

        /// <summary>The roots of a room's rig: its [Cameras] group and the ShotPoint_ markers at the room root.</summary>
        private static List<Transform> RigRoots(Room room)
        {
            var list = new List<Transform>();
            foreach (Transform t in room.transform)
                if (t.name == "[Cameras]" || t.name.StartsWith("ShotPoint_")) list.Add(t);
            return list;
        }

        /// <summary>What a rebuild must keep for the cameras to stay right: the rect, the height, the floor below, the place and the exits.</summary>
        public static string Shell(Room r)
        {
            var sb = new StringBuilder();
            sb.Append($"{r.rect.x:F2},{r.rect.y:F2},{r.rect.z:F2},{r.rect.w:F2}|{r.height:F2}|{r.below:F2}|{r.transform.position.x:F2},{r.transform.position.y:F2},{r.transform.position.z:F2}");
            foreach (Room.Exit e in (r.exits ?? new Room.Exit[0]).OrderBy(e => e.to, StringComparer.Ordinal).ThenBy(e => e.mouth.x).ThenBy(e => e.mouth.z))
                sb.Append($"|{e.to}:{e.mouth.x:F1},{e.mouth.y:F1},{e.mouth.z:F1}:{e.width:F1}");
            return sb.ToString();
        }

        /// <summary>The path of t under root, with "#k" for the k-th sibling of the same name (as Act1SightCarry.PathOf).</summary>
        private static string RelOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (Transform x = t; x != null && x != root; x = x.parent)
            {
                int k = 0;
                for (int i = 0; i < x.parent.childCount; i++)
                {
                    Transform s = x.parent.GetChild(i);
                    if (s == x) break;
                    if (s.name == x.name) k++;
                }
                parts.Add(k > 0 ? $"{x.name}#{k}" : x.name);
            }
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static bool InScene(Object o) => o is GameObject g ? g.scene.IsValid() : o is Component c && c != null && c.gameObject.scene.IsValid();

        private static Obj ObjOf(Transform x, Transform root)
        {
            var o = new Obj
            {
                rel = RelOf(x, root), parentRel = x.parent == root ? "" : RelOf(x.parent, root), name = x.name, tag = x.tag,
                active = x.gameObject.activeSelf, layer = x.gameObject.layer, flags = GameObjectUtility.GetStaticEditorFlags(x.gameObject),
                pos = x.localPosition, rot = x.localRotation, scale = x.localScale,
            };
            foreach (Component c in x.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                var rec = new Comp { type = c.GetType().AssemblyQualifiedName };
                o.comps.Add(rec);
                if (c is CameraSight) continue; // the lists come back from Act1SightCarry, after Resight
                rec.json = EditorJsonUtility.ToJson(c);
                var so = new SerializedObject(c);
                SerializedProperty p = so.GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference || SkipProps.Contains(p.name)) continue;
                    Object v = p.objectReferenceValue;
                    if (v == null || !InScene(v)) continue;
                    Transform vt = v is GameObject vg ? vg.transform : ((Component)v).transform;
                    var r = new Ref { prop = p.propertyPath, path = Act1SightCarry.PathOf(vt), type = v is GameObject ? "" : v.GetType().AssemblyQualifiedName };
                    if (v is Component vc) r.index = Array.IndexOf(vt.GetComponents(vc.GetType()), vc);
                    rec.refs.Add(r);
                }
            }
            return o;
        }

        /// <summary>The rig of every room of the saved scene. It opens the scene, then an empty one.</summary>
        public static Saved Read(string scenePath)
        {
            var saved = new Saved { scene = Path.GetFileNameWithoutExtension(scenePath) };
            List<Rig> rigs = saved.rigs;
            if (!On || !File.Exists(scenePath)) return saved;
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (Room room in Rooms())
            {
                var rig = new Rig { room = room.id, shell = Shell(room) };
                foreach (Transform t in RigRoots(room))
                    foreach (Transform x in t.GetComponentsInChildren<Transform>(true))
                        rig.objs.Add(ObjOf(x, room.transform));
                rig.cameras = rig.objs.Count(o => o.comps.Any(c => c.type == typeof(FixedCamera).AssemblyQualifiedName));
                if (rig.objs.Count > 0) rigs.Add(rig);
            }
            saved.poses = ReadPoses();
            Debug.Log($"[Act1CameraCarry] {scenePath}: {rigs.Count} room rigs read, {rigs.Sum(r => r.cameras)} cameras, {rigs.Sum(r => r.objs.Count)} objects, {saved.poses.Count} hand-fix poses");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorUtility.UnloadUnusedAssetsImmediate();
            return saved;
        }

        /// <summary>The object at a full path of the open scene ("#k" for the k-th of the same name), or null.</summary>
        private static Transform Find(string path)
        {
            string[] parts = path.Split('/');
            Transform cur = null;
            foreach (string part in parts)
            {
                string name = part;
                int k = 0, hash = part.LastIndexOf('#');
                if (hash > 0 && int.TryParse(part.Substring(hash + 1), out int n)) { name = part.Substring(0, hash); k = n; }
                IEnumerable<Transform> kids = cur == null ? SceneManager.GetActiveScene().GetRootGameObjects().Select(g => g.transform) : cur.Cast<Transform>();
                cur = kids.Where(t => t.name == name).Skip(k).FirstOrDefault();
                if (cur == null) return null;
            }
            return cur;
        }

        /// <summary>The scene's own name, or the saved scene's name when the scene is new (a build, before its first save).</summary>
        private static string SceneName(GameObject world, Saved saved) =>
            !string.IsNullOrEmpty(world.scene.name) ? world.scene.name : !string.IsNullOrEmpty(saved.scene) ? saved.scene : "unnamed";

        /// <summary>
        /// The saved rigs back in the built world (the open scene, not saved here). demoRooms (may be null): their Cameras lists take the
        /// carried cameras. Returns the report; it also goes to runs/camera_carry_&lt;scene&gt;.txt.
        /// </summary>
        public static string Apply(GameObject world, Saved saved, Dictionary<string, DemoRoom> demoRooms)
        {
            List<Rig> rigs = saved?.rigs;
            if (!On || rigs == null || rigs.Count == 0 || world == null) return "no rigs to carry";
            var lines = new List<string>();
            var byId = world.GetComponentsInChildren<Room>(true).GroupBy(r => r.id).ToDictionary(g => g.Key, g => g.First());
            var map = new Dictionary<Object, Object>();
            var olds = new List<GameObject>();
            var made = new List<(Component c, Comp rec)>();
            var fresh = new HashSet<GameObject>();
            int carried = 0, cams = 0, kept = 0;
            foreach (Rig rig in rigs)
            {
                if (!byId.TryGetValue(rig.room, out Room room)) { lines.Add($"{rig.room}: not in the build (its {rig.cameras} cameras not carried)"); continue; }
                string shell = Shell(room);
                if (shell != rig.shell) { kept++; lines.Add($"{rig.room}: the shell changed, the build's cameras stay (saved {rig.shell} / built {shell})"); continue; }
                List<Transform> oldRoots = RigRoots(room);
                var oldByRel = new Dictionary<string, Transform>();
                foreach (Transform r in oldRoots)
                    foreach (Transform x in r.GetComponentsInChildren<Transform>(true))
                        oldByRel[RelOf(x, room.transform)] = x;
                var oldCams = oldRoots.SelectMany(r => r.GetComponentsInChildren<FixedCamera>(true)).Select(c => c.name).ToList();
                int camIndex = oldRoots.FirstOrDefault(r => r.name == "[Cameras]") is Transform oc ? oc.GetSiblingIndex() : -1;
                foreach (Transform r in oldRoots) r.name = "~old~" + r.name;
                var created = new Dictionary<string, Transform>();
                foreach (Obj o in rig.objs)
                {
                    Transform parent = o.parentRel == "" ? room.transform : (created.TryGetValue(o.parentRel, out Transform pt) ? pt : null);
                    if (parent == null) { lines.Add($"{rig.room}: no parent {o.parentRel} for {o.rel}"); continue; }
                    var go = new GameObject(o.name);
                    fresh.Add(go);
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = o.pos;
                    go.transform.localRotation = o.rot;
                    go.transform.localScale = o.scale;
                    go.layer = o.layer;
                    try { go.tag = o.tag; } catch (UnityException) { }
                    GameObjectUtility.SetStaticEditorFlags(go, o.flags);
                    created[o.rel] = go.transform;
                    foreach (Comp c in o.comps)
                    {
                        Type ty = Type.GetType(c.type);
                        if (ty == null) { lines.Add($"{rig.room}: {o.rel}: no type {c.type}"); continue; }
                        Component k = go.AddComponent(ty);
                        if (k == null) k = go.GetComponents(ty).FirstOrDefault(x => !made.Any(m => m.c == x));
                        if (k == null) { lines.Add($"{rig.room}: {o.rel}: could not add {ty.Name}"); continue; }
                        if (c.json != null) EditorJsonUtility.FromJsonOverwrite(c.json, k);
                        made.Add((k, c));
                    }
                    if (oldByRel.TryGetValue(o.rel, out Transform old))
                    {
                        map[old.gameObject] = go;
                        map[old] = go.transform;
                        foreach (Type ty in old.GetComponents<Component>().Where(x => x != null && !(x is Transform)).Select(x => x.GetType()).Distinct())
                        {
                            Component[] a = old.GetComponents(ty), b = go.GetComponents(ty);
                            for (int i = 0; i < Mathf.Min(a.Length, b.Length); i++) map[a[i]] = b[i];
                        }
                    }
                }
                // The active flags last: an inactive parent made first would not change its children's own flags, but keep the order plain.
                foreach (Obj o in rig.objs) if (created.TryGetValue(o.rel, out Transform t)) t.gameObject.SetActive(o.active);
                if (camIndex >= 0 && created.TryGetValue("[Cameras]", out Transform nc)) nc.SetSiblingIndex(camIndex);
                olds.AddRange(oldRoots.Select(r => r.gameObject));
                var newCams = rig.objs.Where(o => created.ContainsKey(o.rel) && created[o.rel].GetComponent<FixedCamera>() != null).Select(o => o.name).ToList();
                var lost = oldCams.Except(newCams).ToList();
                var gained = newCams.Except(oldCams).ToList();
                carried++;
                cams += newCams.Count;
                if (lost.Count > 0 || gained.Count > 0)
                    lines.Add($"{rig.room}: carried {newCams.Count} cameras; the build's own {string.Join(", ", lost.DefaultIfEmpty("none"))} gone, the saved {string.Join(", ", gained.DefaultIfEmpty("none"))} back");
                if (demoRooms != null && demoRooms.TryGetValue(rig.room, out DemoRoom dr))
                {
                    dr.Cameras.Clear();
                    if (created.TryGetValue("[Cameras]", out Transform group)) dr.Cameras.AddRange(group.GetComponentsInChildren<FixedCamera>(true));
                }
            }
            // The references inside the rigs, by path (the old rigs are renamed, so the paths find the carried objects).
            int unresolved = 0;
            foreach ((Component c, Comp rec) in made)
            {
                if (rec.refs.Count == 0) continue;
                var so = new SerializedObject(c);
                foreach (Ref r in rec.refs)
                {
                    SerializedProperty p = so.FindProperty(r.prop);
                    if (p == null) continue;
                    Transform t = Find(r.path);
                    Object v = null;
                    if (t != null) v = r.type == "" ? (Object)t.gameObject : (Type.GetType(r.type) is Type ty && t.GetComponents(ty).Length > r.index ? t.GetComponents(ty)[r.index] : null);
                    if (v == null) { unresolved++; lines.Add($"unresolved: {Act1SightCarry.PathOf(c.transform)} {r.prop} -> {r.path}"); }
                    p.objectReferenceValue = v;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            // Every other reference of the scene to an old rig object goes to the carried one (FixedCameraDirector, WakeTableau ...).
            var oldSet = new HashSet<Object>();
            foreach (GameObject g in olds) foreach (Component c in g.GetComponentsInChildren<Component>(true)) if (c != null) { oldSet.Add(c); oldSet.Add(c.gameObject); }
            int remapped = 0, dangling = 0;
            var skip = new HashSet<GameObject>(olds.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject));
            foreach (GameObject root in world.scene.GetRootGameObjects())
                foreach (Component c in root.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || skip.Contains(c.gameObject) || fresh.Contains(c.gameObject) || c is CameraSight) continue;
                    var so = new SerializedObject(c);
                    SerializedProperty p = so.GetIterator();
                    bool dirty = false;
                    while (p.Next(true))
                    {
                        if (p.propertyType != SerializedPropertyType.ObjectReference || SkipProps.Contains(p.name)) continue;
                        Object v = p.objectReferenceValue;
                        if (v == null || !oldSet.Contains(v)) continue;
                        if (map.TryGetValue(v, out Object nv)) { p.objectReferenceValue = nv; remapped++; dirty = true; }
                        else { dangling++; lines.Add($"dangling: {Act1SightCarry.PathOf(c.transform)} {c.GetType().Name}.{p.propertyPath} -> the build's {v.name} (no saved twin)"); }
                    }
                    if (dirty) so.ApplyModifiedPropertiesWithoutUndo();
                }
            foreach (GameObject g in olds) Object.DestroyImmediate(g);
            string head = $"{SceneName(world, saved)}: {carried} room rigs carried ({cams} cameras), {kept} rooms keep the build's cameras (a new shell), {remapped} references moved to the carried objects, {dangling} left with no twin, {unresolved} unresolved";
            lines.Insert(0, head);
            string dir = GlorifiedBody.Editor.Automation.AutomationArgs.Get("-gbRunDir", Path.GetFullPath("runs"));
            try { Directory.CreateDirectory(dir); File.WriteAllLines(Path.Combine(dir, $"camera_carry_{SceneName(world, saved)}.txt"), lines); } catch (IOException) { }
            foreach (string l in lines.Take(60)) Debug.Log("[Act1CameraCarry] " + l);
            return head;
        }

        /// <summary>
        /// The hand fixes of the saved scene that no builder makes (the BuildAll of 2026-12-14 moved these 40 nodes; Bruno: "cover the 40
        /// hand fixes with the same carry"). Each row: a pattern on "room/path under the room". A matched node takes back its saved local
        /// pose, and a ReflectionProbe its box. A node off this list keeps what the builders give it, so add a row only for a hand fix.
        /// </summary>
        public static readonly (string pattern, string why)[] PoseRows =
        {
            (@"^G4/\[Props\]/Chapel_Candles_[^/]+$", "the chapel candle stand (T84 step 4 and Act1ChapelCandles on the saved scene)"),
            (@"^G4/\[Lights\]/Fill_Chapel_Candles$", "the fill light of the candle stand"),
            (@"^G4/\[Props\]/L8_Prayer_Card$", "the prayer card at the candles"),
            (@"^[^/]+/\[Reflection\]$", "the reflection probe boxes (G5, G6, G13, G14, H2, H2b, W9)"),
            (@"^R3/\[Yard\]/(Snow_Ground|Night_E|Night_S)$", "the toll yard snow and night lights"),
            (@"^W4/\[Mirror\]/Glass_[^/]+$", "the mirror copies of the W4 shower"),
            (@"^W8/\[Props\]/Sign_Induction/Face$", "the face of the induction sign"),
            (@"^G9/\[Props\]/(Sign_Azoth_Nominal|Sign_Comms|Binder_Shelf|L43_Ons_Schedule)$", "the G9 signs, shelf and L43"),
            (@"^G8/\[Props\]/L42_Ons_Email(/Look)?$", "L42 on the second monitor"),
            (@"^G16/\[Props\]/Riser_Crate_[AB]/Slat$", "the riser crate slats"),
            (@"^W16/\[Props\]/Statue_Copy/Statue_Cart_Leg$", "the statue cart leg"),
            (@"^H4/\[Props\]/Sign_Theater_Release$", "the theater release sign"),
            (@"^H5/\[Props\]/Door_HT/Leaf/Leaf_Signs/Gate_Door_Shut/Sign_Card_Door/Warning_Triangle$", "the warning triangle of the H5 door card"),
        };

        public sealed class Pose { public string room, rel; public Vector3 pos, scale, boxSize, boxCentre; public Quaternion rot; public bool probe; }

        /// <summary>The saved poses of the PoseRows nodes of the open scene.</summary>
        private static List<Pose> ReadPoses()
        {
            var rows = PoseRows.Select(r => new System.Text.RegularExpressions.Regex(r.pattern)).ToList();
            var list = new List<Pose>();
            foreach (Room room in Rooms())
                foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                {
                    if (t == room.transform) continue;
                    string key = room.id + "/" + RelOf(t, room.transform);
                    if (!rows.Any(r => r.IsMatch(key))) continue;
                    var p = new Pose { room = room.id, rel = RelOf(t, room.transform), pos = t.localPosition, rot = t.localRotation, scale = t.localScale };
                    if (t.TryGetComponent(out ReflectionProbe rp)) { p.probe = true; p.boxSize = rp.size; p.boxCentre = rp.center; } // TryGetComponent: GetComponent gives a fake null in the editor
                    list.Add(p);
                }
            return list;
        }

        /// <summary>The saved poses back on the built nodes (call it last, before the save). Returns the report line.</summary>
        public static string ApplyPoses(GameObject world, Saved saved)
        {
            if (!On || saved == null || world == null) return "no poses to carry";
            List<Pose> poses = saved.poses;
            if (poses == null || poses.Count == 0) return "no poses to carry";
            var byId = world.GetComponentsInChildren<Room>(true).GroupBy(r => r.id).ToDictionary(g => g.Key, g => g.First());
            int moved = 0, same = 0, missing = 0;
            var lines = new List<string>();
            foreach (Pose p in poses)
            {
                Transform t = byId.TryGetValue(p.room, out Room room) ? FindUnder(room.transform, p.rel) : null;
                if (t == null) { missing++; lines.Add($"pose: {p.room}/{p.rel} not in the build"); continue; }
                bool differs = Vector3.Distance(t.localPosition, p.pos) > 0.001f || Quaternion.Angle(t.localRotation, p.rot) > 0.01f || Vector3.Distance(t.localScale, p.scale) > 0.001f;
                ReflectionProbe rp = p.probe ? t.GetComponent<ReflectionProbe>() : null;
                if (rp != null && (Vector3.Distance(rp.size, p.boxSize) > 0.001f || Vector3.Distance(rp.center, p.boxCentre) > 0.001f)) differs = true;
                if (!differs) { same++; continue; }
                lines.Add($"pose: {p.room}/{p.rel} {t.localPosition:F2} -> {p.pos:F2}");
                t.localPosition = p.pos;
                t.localRotation = p.rot;
                t.localScale = p.scale;
                if (rp != null) { rp.size = p.boxSize; rp.center = p.boxCentre; EditorUtility.SetDirty(rp); }
                EditorUtility.SetDirty(t);
                moved++;
            }
            foreach (string l in lines.Take(60)) Debug.Log("[Act1CameraCarry] " + l);
            return $"{SceneName(world, saved)}: {moved} hand-fix poses put back, {same} already the same, {missing} not in the build";
        }

        private static Transform FindUnder(Transform root, string rel)
        {
            Transform cur = root;
            foreach (string part in rel.Split('/'))
            {
                string name = part;
                int k = 0, hash = part.LastIndexOf('#');
                if (hash > 0 && int.TryParse(part.Substring(hash + 1), out int n)) { name = part.Substring(0, hash); k = n; }
                cur = cur.Cast<Transform>().Where(t => t.name == name).Skip(k).FirstOrDefault();
                if (cur == null) return null;
            }
            return cur;
        }

        /// <summary>
        /// The test on a copy of a built scene: the rigs of each saved scene carried into CarryTest_&lt;scene&gt;.unity (made by hand from a
        /// build), saved there, then Act1SightCarry on it. Compare the copy with the saved scene after. Batch:
        /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1CameraCarry.CarryTest
        /// </summary>
        public static void CarryTest()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                string test = Path.Combine(Path.GetDirectoryName(path), "CarryTest_" + Path.GetFileName(path)).Replace('\\', '/');
                if (!File.Exists(test)) { Debug.Log("[Act1CameraCarry] no " + test); continue; }
                Saved rigs = Read(path);
                List<Act1SightCarry.Cam> bakes = Act1SightCarry.Read(path);
                Scene scene = EditorSceneManager.OpenScene(test, OpenSceneMode.Single);
                GameObject world = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "[World]");
                Debug.Log("[Act1CameraCarry] test " + Apply(world, rigs, null));
                Debug.Log("[Act1CameraCarry] test " + ApplyPoses(world, rigs));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Act1SightCarry.Apply(test, bakes);
            }
        }
    }
}
