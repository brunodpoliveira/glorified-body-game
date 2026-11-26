#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Rooms;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The light pass tests (round 449: "more dramatic, more chiaroscuro, so that breaking the light will make a substantial change in the mood
    /// of the room, play with colors"). Each test changes the lights of one room in memory, renders its cameras, and saves nothing.
    /// The cold room W16 (PROPOSED, round 449): the icy teal of reference/act1_raven/cold_room_blade_runner_teal.webp. Three sets: now; teal
    /// (a hard cold key light from above the machine, the ring lamps teal and lower, a local volume that gives the colour back); broken (the key
    /// light out, the ring at a third, one red emergency lamp at the door).
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1LightPass.ColdRoom (runs/stills/light/Cam_W16_*_&lt;set&gt;.png).
    /// </summary>
    public static class Act1LightPass
    {
        public static void ColdRoom()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Room room = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.id == "W16");
            string[] cams = room.GetComponentsInChildren<FixedCamera>(true).Select(c => c.name).OrderBy(n => n).ToArray();
            Light[] lamps = room.GetComponentsInChildren<Light>(true).Where(l => l.enabled && l.type != LightType.Directional).ToArray();
            foreach (Light l in lamps)
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[LightPass] W16 lamp {0}: {1} colour {2:0.00},{3:0.00},{4:0.00} intensity {5:0.0} range {6:0.0} shadows {7}",
                    l.name, l.type, l.color.r, l.color.g, l.color.b, l.intensity, l.range, l.shadows));
            var colour = lamps.ToDictionary(l => l, l => l.color);
            var power = lamps.ToDictionary(l => l, l => l.intensity);
            string dir = System.IO.Path.GetFullPath("runs/stills/light");
            System.IO.Directory.CreateDirectory(dir);
            Act1Sauce.GameStills(dir, "_now", cams);

            // The centre and the top of the room.
            Vector3 centre = room.transform.position + new Vector3((room.rect.x + room.rect.z) * 0.5f, 0f, (room.rect.y + room.rect.w) * 0.5f);
            float top = room.BaseY + room.height - 0.25f;
            var keyGo = new GameObject("Key_W16_test");
            keyGo.transform.SetParent(room.transform, true);
            keyGo.transform.position = new Vector3(centre.x, top, centre.z);
            keyGo.transform.rotation = Quaternion.LookRotation(Vector3.down);
            Light key = keyGo.AddComponent<Light>();
            key.type = LightType.Spot;
            key.spotAngle = 72f;
            key.innerSpotAngle = 30f;
            key.range = room.height + 3f;
            key.intensity = 26f;
            key.color = new Color(0.78f, 0.96f, 1f);
            key.shadows = LightShadows.Soft;
            Volume local = Box(room, "Grade_W16_test");
            VolumeProfile p = ScriptableObject.CreateInstance<VolumeProfile>();
            ColorAdjustments c = p.Add<ColorAdjustments>(true);
            c.saturation.value = 35f; // the global grade takes 45 off: the teal stays teal here
            c.colorFilter.value = new Color(0.86f, 1f, 1f);
            WhiteBalance wb = p.Add<WhiteBalance>(true);
            wb.temperature.value = -28f;
            Bloom bloom = p.Add<Bloom>(true);
            bloom.threshold.value = 0.5f;
            bloom.intensity.value = 1.5f;
            bloom.scatter.value = 0.85f;
            bloom.tint.value = new Color(0.7f, 0.95f, 1f);
            Vignette v = p.Add<Vignette>(true);
            v.intensity.value = 0.3f;
            v.smoothness.value = 0.5f;
            local.sharedProfile = p;

            Color teal = new Color(0.32f, 0.78f, 0.88f);
            foreach (Light l in lamps) { l.color = teal; l.intensity = power[l] * 0.55f; }
            Act1Sauce.GameStills(dir, "_teal", cams);

            // Broken: the key light out, the ring at a third, one red emergency lamp at the door.
            key.intensity = 0f; // GameStills turns the lamps of a room on: out by its power
            foreach (Light l in lamps) l.intensity = power[l] * 0.18f;
            Light door = lamps.OrderBy(l => l.name.Contains("entry") ? 0 : 1).First();
            var redGo = new GameObject("Emergency_W16_test");
            redGo.transform.SetParent(room.transform, true);
            redGo.transform.position = door.transform.position + Vector3.down * 0.3f;
            Light red = redGo.AddComponent<Light>();
            red.type = LightType.Point;
            red.range = 7f;
            red.intensity = 4f;
            red.color = new Color(1f, 0.12f, 0.08f);
            red.shadows = LightShadows.None;
            Act1Sauce.GameStills(dir, "_broken", cams);

            // The second try (the first one was flat: 16 strong ring spots and the flat ambient of 0.2 lit everything the same). A dark teal
            // ambient for this room only, the ring at a quarter, the pods as the light of the room, one narrow cold key on the machine.
            // Bruno, the same day: "don't be afraid to go over board. i want those rooms to be bathed in that color ... it's best to go over the
            // top and dial down". The room bathed in teal: saturated lamps, a teal ambient, the colour pushed in the room's volume, a heavy haze.
            red.intensity = 0f;
            Color deep = new Color(0.05f, 0.78f, 0.9f);
            Act1Sauce.AmbientOverride = new Color(0.02f, 0.13f, 0.155f);
            Light[] pods = lamps.Where(l => l.name.StartsWith("Niche_Light")).ToArray();
            foreach (Light l in lamps) { l.color = deep; l.intensity = power[l] * 0.4f; }
            foreach (Light l in pods) { l.color = new Color(0.55f, 0.95f, 1f); l.intensity = power[l] * 2.8f; l.range = 4.5f; }
            key.spotAngle = 40f; key.innerSpotAngle = 12f; key.intensity = 45f; key.color = new Color(0.7f, 0.98f, 1f);
            c.saturation.value = 70f;
            c.colorFilter.value = new Color(0.55f, 1f, 1.08f);
            wb.temperature.value = -55f;
            bloom.threshold.value = 0.35f; bloom.intensity.value = 2.6f; bloom.scatter.value = 0.9f;
            Act1Sauce.GameStills(dir, "_teal2", cams);
            // Further still: more teal in the air (ambient and haze), the shadows teal, not black.
            Act1Sauce.AmbientOverride = new Color(0.03f, 0.2f, 0.24f);
            c.colorFilter.value = new Color(0.45f, 1f, 1.1f);
            bloom.intensity.value = 3.6f; bloom.threshold.value = 0.25f;
            ShadowsMidtonesHighlights smh = p.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.value = new Vector4(0.6f, 1.1f, 1.2f, 0.05f);
            Act1Sauce.GameStills(dir, "_teal3", cams);
            Object.DestroyImmediate(smh);
            p.components.Remove(smh);
            c.colorFilter.value = new Color(0.55f, 1f, 1.08f);
            bloom.intensity.value = 2.6f; bloom.threshold.value = 0.35f;
            // Broken, second try: the ring and the key out, the pods at half, a dark ambient, a small red lamp at the door.
            foreach (Light l in lamps) l.intensity = 0f;
            foreach (Light l in pods) l.intensity = power[l] * 1.2f;
            key.intensity = 0f;
            red.intensity = 3f; red.range = 4.5f;
            Act1Sauce.AmbientOverride = new Color(0.018f, 0.03f, 0.036f);
            Act1Sauce.GameStills(dir, "_broken2", cams);

            // Round 452 (Bruno): "teal color; the broken one feels too glowy ... the machines have that cliche sci-fi glowing lights, which is
            // not the effect i want at all". teal_b: the set "teal" again, the glowing parts (ports, pod liners, niche lines) at 30 % and a
            // bloom that only takes the lamps.
            Act1Sauce.AmbientOverride = null;
            red.intensity = 0f;
            foreach (Light l in lamps) { l.color = teal; l.intensity = power[l] * 0.55f; l.range = l.range; }
            foreach (Light l in pods) { l.color = teal; l.intensity = power[l] * 0.55f; l.range = 3.6f; }
            key.spotAngle = 72f; key.innerSpotAngle = 30f; key.intensity = 26f; key.color = new Color(0.78f, 0.96f, 1f);
            c.saturation.value = 35f;
            c.colorFilter.value = new Color(0.86f, 1f, 1f);
            wb.temperature.value = -28f;
            bloom.threshold.value = 1.1f; bloom.intensity.value = 0.7f; bloom.scatter.value = 0.7f;
            List<(Renderer r, int slot, Color glow)> glows = Glowing(room);
            Dim(glows, 0.3f);
            Act1Sauce.GameStills(dir, "_teal_b", cams);
            // broken3: every lamp and every glowing part out. The light comes from real sources only: a red emergency lamp by the door and the
            // cold light of the corridor through the door. A dark teal ambient.
            foreach (Light l in lamps) l.intensity = 0f;
            key.intensity = 0f;
            Dim(glows, 0.03f);
            Light entry = lamps.FirstOrDefault(l => l.transform.parent != null && l.transform.parent.name.Contains("entry")) ?? lamps[0];
            Vector3 inward = centre - entry.transform.position;
            inward.y = 0f;
            inward = inward.normalized;
            red.transform.position = entry.transform.position + inward * 0.4f + Vector3.down * 0.4f;
            red.type = LightType.Spot; red.spotAngle = 110f; red.range = 8f; red.intensity = 7f; red.shadows = LightShadows.Soft;
            red.transform.rotation = Quaternion.LookRotation((inward + Vector3.down * 0.6f).normalized);
            var spillGo = new GameObject("Corridor_W16_test");
            spillGo.transform.SetParent(room.transform, true);
            spillGo.transform.position = entry.transform.position - inward * 0.6f + Vector3.down * 0.9f;
            spillGo.transform.rotation = Quaternion.LookRotation((inward + Vector3.down * 0.25f).normalized);
            Light spill = spillGo.AddComponent<Light>();
            spill.type = LightType.Spot; spill.spotAngle = 55f; spill.innerSpotAngle = 25f; spill.range = 12f; spill.intensity = 9f;
            spill.color = new Color(0.82f, 0.92f, 1f); spill.shadows = LightShadows.Soft;
            Act1Sauce.AmbientOverride = new Color(0.012f, 0.035f, 0.042f);
            Act1Sauce.GameStills(dir, "_broken3", cams);

            // broken4 (round 454, Bruno: "Stronger red and door"): the red lamp as a real fixture by the door with a hard red pool, and a hard
            // white wedge of the corridor's light on the floor. The light of the door starts in the doorway (in broken3 it stood behind the
            // door, whose shadow took most of it).
            red.transform.position = entry.transform.position + inward * 0.5f + Vector3.down * 0.2f;
            red.transform.rotation = Quaternion.LookRotation((inward + Vector3.down * 1.1f).normalized);
            red.spotAngle = 125f; red.innerSpotAngle = 60f; red.range = 11f; red.intensity = 32f; red.color = new Color(1f, 0.1f, 0.06f);
            GameObject housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            housing.name = "Emergency_W16_housing_test";
            Object.DestroyImmediate(housing.GetComponent<Collider>());
            housing.transform.SetParent(room.transform, true);
            housing.transform.position = red.transform.position + Vector3.up * 0.12f;
            housing.transform.localScale = new Vector3(0.28f, 0.12f, 0.16f);
            housing.transform.rotation = Quaternion.LookRotation(inward);
            var lens = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            lens.SetColor("_BaseColor", new Color(0.5f, 0.02f, 0.02f));
            lens.EnableKeyword("_EMISSION");
            lens.SetColor("_EmissionColor", new Color(1.2f, 0.06f, 0.03f));
            housing.GetComponent<Renderer>().sharedMaterial = lens;
            spill.transform.position = entry.transform.position + inward * 0.15f + Vector3.down * 0.35f;
            spill.transform.rotation = Quaternion.LookRotation((inward + Vector3.down * 0.45f).normalized);
            spill.spotAngle = 48f; spill.innerSpotAngle = 30f; spill.range = 16f; spill.intensity = 45f; spill.shadows = LightShadows.Hard;
            Act1Sauce.GameStills(dir, "_broken4", cams);
            Act1Sauce.AmbientOverride = null;
            Debug.Log($"[LightPass] W16: {cams.Length} cameras, {lamps.Length} lamps, nine sets in {dir} (nothing saved)");
        }

        /// <summary>The glowing materials of the room's renderers (emission on), not the lamp panels of the ceiling.</summary>
        private static List<(Renderer r, int slot, Color glow)> Glowing(Room room)
        {
            var list = new List<(Renderer, int, Color)>();
            foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    Material m = ms[i];
                    if (m == null || !m.IsKeywordEnabled("_EMISSION") || !m.HasProperty("_EmissionColor") || m.name.Contains("light_panel")) continue;
                    list.Add((r, i, m.GetColor("_EmissionColor")));
                }
            }
            Debug.Log($"[LightPass] W16: {list.Count} glowing material slots ({string.Join(", ", list.Select(g => g.Item1.sharedMaterials[g.Item2].name).Distinct())})");
            return list;
        }

        /// <summary>The glow at a share of its own, in memory (a property block, the materials stay as they are).</summary>
        private static void Dim(List<(Renderer r, int slot, Color glow)> glows, float share)
        {
            var block = new MaterialPropertyBlock();
            foreach ((Renderer r, int slot, Color glow) in glows)
            {
                r.GetPropertyBlock(block, slot);
                block.SetColor("_EmissionColor", glow * share);
                r.SetPropertyBlock(block, slot);
            }
        }

        private static Volume Box(Room room, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(room.transform, false);
            go.transform.position = room.transform.position + new Vector3((room.rect.x + room.rect.z) * 0.5f, room.height * 0.5f, (room.rect.y + room.rect.w) * 0.5f);
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(room.rect.z - room.rect.x, room.height + 1f, room.rect.w - room.rect.y);
            go.layer = 0; // the cameras read volumes on the Default layer only (UniversalAdditionalCameraData.volumeLayerMask = 1): on Ignore Raycast it did nothing
            Volume v = go.AddComponent<Volume>();
            v.isGlobal = false;
            v.priority = 2f;
            v.blendDistance = 0.5f;
            return v;
        }
    }
}
#endif
