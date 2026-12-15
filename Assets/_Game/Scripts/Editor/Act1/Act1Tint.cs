#if UNITY_EDITOR
using System.Linq;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The purple and electric blue tint of the hospital (CANON rounds 84, 88, 89; round 470: a coloured ambient for each room, as
    /// the level has no light maps). Apply puts a RoomTint on every room of the hospital in both scenes: the ward (W) and the
    /// floor below the stair (G, S1). Not on W16 (its own teal, round 452), the Hold (white, round 278 OPEN), the brain sector,
    /// the unfinished wing, the shop, the toll yard and the car park. The stills come from the play run (PerfPlaythrough,
    /// GB_PERF_TINT): a batch editor never ends a frame, so it keeps the first ambient probe it uploads.
    /// Reflections (round 471) copies the baked cubemap of each tinted room to RP_&lt;room&gt;_tint.exr with the tint added, and gives
    /// it to the RoomTint. Run it again after Act1World.BakeProbes, or the rooms keep the tint of the old cubemaps.
    /// </summary>
    public static class Act1Tint
    {
        /// <summary>The share of the ambient in purple and blue (PROPOSED, round 470).</summary>
        public const float Strength = 0.6f;

        public static bool Hospital(string id) =>
            id == "S1" || (id.StartsWith("G") && id.Length > 1 && char.IsDigit(id[1])) || (id.StartsWith("W") && id != "W16" && id.Length > 1 && char.IsDigit(id[1]));

        public static void Apply()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                string done = World(scene.GetRootGameObjects().First(g => g.GetComponentInChildren<Room>(true) != null));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Act1Tint] {scene.name}: {done}, saved");
            }
        }

        /// <summary>
        /// The tint on the rooms of the open scene (the build of the ward slice, Act1World: 2026-12-14, the slice had its tint only from Apply,
        /// so a rebuild lost it). The whole level takes its tint from the zone light (Act1ZoneLight, round 655) instead.
        /// </summary>
        public static string World(GameObject world)
        {
            int n = 0, off = 0;
            foreach (Room room in world.GetComponentsInChildren<Room>(true))
            {
                bool want = Hospital(room.id);
                bool has = room.TryGetComponent(out RoomTint tint);
                if (!want)
                {
                    if (has) { Object.DestroyImmediate(tint); off++; }
                    continue;
                }
                if (!has) tint = room.gameObject.AddComponent<RoomTint>();
                tint.strength = Strength;
                n++;
            }
            return $"the tint on {n} rooms, {off} taken off";
        }

        public static void Reflections()
        {
            foreach ((string path, string folder) in new[] { (Act1World.ScenePath, Act1World.ProbeFolder), (Act1World.WardScenePath, Act1World.WardProbeFolder) })
                Reflections(path, folder);
        }

        /// <summary>The tinted reflections of one scene (Act1World.BakeProbes and ReuseProbes run it on the ward slice after its probes).</summary>
        public static void Reflections(string path, string folder)
        {
            // Cubemap.GetPixels gives the rows of a face in the other order from the strip of the EXR file (the check below: 0.002 to 0.016
            // off with the flip, 0.07 to 1.1 without). GB_TINT_FLIP=0 turns it off.
            bool flip = System.Environment.GetEnvironmentVariable("GB_TINT_FLIP") != "0";
            Color baseAmbient = GlorifiedBody.Story.Act1WalkMode.Ambient;
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int n = 0;
            var missing = new System.Collections.Generic.List<string>();
            foreach (Room room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(r => r.id))
            {
                if (!room.TryGetComponent(out RoomTint tint)) continue;
                ReflectionProbe probe = room.GetComponentInChildren<ReflectionProbe>(true);
                Texture plain = tint.plainReflection != null ? tint.plainReflection : probe != null ? probe.customBakedTexture : null;
                string src = plain != null ? AssetDatabase.GetAssetPath(plain) : "";
                var cube = plain as Cubemap;
                if (probe == null || cube == null || !src.EndsWith(".exr")) { missing.Add(room.id); continue; }
                string dst = $"{folder}/RP_{room.id}_tint.exr";
                if (AssetDatabase.LoadAssetAtPath<Texture>(dst) == null && !AssetDatabase.CopyAsset(src, dst)) { missing.Add(room.id + " (copy)"); continue; }
                int size = cube.width;
                var strip = new Texture2D(size * 6, size, TextureFormat.RGBAFloat, false, true);
                var want = new Color[6][];
                for (int f = 0; f < 6; f++)
                {
                    Color[] px = cube.GetPixels((CubemapFace)f, 0);
                    for (int j = 0; j < size; j++)
                        for (int i = 0; i < size; i++)
                        {
                            float sc = (i + 0.5f) / size * 2f - 1f, tc = (j + 0.5f) / size * 2f - 1f;
                            px[j * size + i] += tint.ReflectionAdd(Direction(f, sc, tc), baseAmbient);
                        }
                    want[f] = (Color[])px.Clone();
                    if (flip)
                        for (int j = 0; j < size / 2; j++)
                            for (int i = 0; i < size; i++)
                                (px[j * size + i], px[(size - 1 - j) * size + i]) = (px[(size - 1 - j) * size + i], px[j * size + i]);
                    strip.SetPixels(f * size, 0, size, size, px);
                }
                System.IO.File.WriteAllBytes(dst, strip.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
                Object.DestroyImmediate(strip);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
                var made = AssetDatabase.LoadAssetAtPath<Cubemap>(dst);
                if (made == null) { missing.Add(room.id + " (import)"); continue; }
                // The check of the face order: the new faces against the wanted ones, and against the wanted ones upside down.
                float same = 0f, upside = 0f;
                for (int f = 0; f < 6; f++)
                {
                    Color[] got = made.GetPixels((CubemapFace)f, 0);
                    for (int j = 0; j < size; j++)
                        for (int i = 0; i < size; i++)
                        {
                            Color g = got[j * size + i];
                            same += Diff(g, want[f][j * size + i]);
                            upside += Diff(g, want[f][(size - 1 - j) * size + i]);
                        }
                }
                tint.probe = probe;
                tint.plainReflection = plain;
                tint.tintReflection = made;
                probe.customBakedTexture = made;
                EditorUtility.SetDirty(tint);
                EditorUtility.SetDirty(probe);
                n++;
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[Act1Tint] {0}: {1}, the faces off by {2:0.000} (upside down {3:0.000})",
                    room.id, dst, same / (6f * size * size), upside / (6f * size * size)));
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Act1Tint] {scene.name}: {n} tinted reflections" + (missing.Count > 0 ? "; none for " + string.Join(", ", missing) : ""));
        }

        private static float Diff(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        /// <summary>The direction of a cubemap texel (the D3D face layout Unity uses): sc right, tc down, both -1 to 1.</summary>
        private static Vector3 Direction(int face, float sc, float tc)
        {
            switch (face)
            {
                case 0: return new Vector3(1f, -tc, -sc);
                case 1: return new Vector3(-1f, -tc, sc);
                case 2: return new Vector3(sc, 1f, tc);
                case 3: return new Vector3(sc, -1f, -tc);
                case 4: return new Vector3(sc, -tc, 1f);
                default: return new Vector3(-sc, -tc, -1f);
            }
        }
    }
}
#endif
