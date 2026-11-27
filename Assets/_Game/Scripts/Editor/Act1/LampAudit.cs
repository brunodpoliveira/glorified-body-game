#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Rooms;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The lamps of Act1 against their rooms (round 477, the lamps cost 4 to 8 ms of a frame; in Forward+ each pixel inside a light's
    /// range pays for the light, also behind a wall). For each point and spot light: its room, type, intensity, range, shadows, and how far
    /// its range reaches past its room's box (the farthest corner of the room from the lamp). Writes runs/lamp_audit.tsv and a summary.
    /// Batch: tools/unity.sh exec GlorifiedBody.Editor.Act1.LampAudit.Run
    /// </summary>
    public static class LampAudit
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            var rows = new StringBuilder("room\tlamp\ttype\tintensity\trange\tshadows\tspot_angle\troom_reach\tover\tvolume_ratio\n");
            int n = 0, over = 0;
            double volume = 0, volumeInRoom = 0;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                Room room = l.GetComponentInParent<Room>(true);
                float reach = room != null ? Reach(room, l.transform.position) : float.PositiveInfinity;
                float r = l.range;
                bool past = r > reach * 1.05f;
                if (past) over++;
                n++;
                double v = r * r * r, vIn = System.Math.Pow(System.Math.Min(r, reach), 3);
                volume += v;
                volumeInRoom += vIn;
                rows.Append(room != null ? room.id : "-").Append('\t').Append(l.name).Append('\t').Append(l.type).Append('\t')
                    .Append(l.intensity.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                    .Append(r.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('\t').Append(l.shadows).Append('\t')
                    .Append(l.type == LightType.Spot ? l.spotAngle.ToString("0") : "-").Append('\t')
                    .Append(float.IsInfinity(reach) ? "-" : reach.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                    .Append(past ? "yes" : "no").Append('\t').Append((v > 0 ? vIn / v : 1).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            }
            Directory.CreateDirectory("runs");
            File.WriteAllText("runs/lamp_audit.tsv", rows.ToString());
            Debug.Log($"[LampAudit] {n} point and spot lights, {over} reach past their room's box; the range spheres hold {volumeInRoom / volume:P0} of their volume inside the room reach");
        }

        /// <summary>The distance from the lamp to the farthest corner of its room's box (the floor to the ceiling).</summary>
        private static float Reach(Room room, Vector3 p)
        {
            Vector3 o = room.transform.position;
            float x0 = o.x + room.rect.x, z0 = o.z + room.rect.y, x1 = o.x + room.rect.z, z1 = o.z + room.rect.w;
            float y0 = room.BaseY, y1 = room.BaseY + room.height;
            float best = 0f;
            foreach (float x in new[] { x0, x1 })
                foreach (float y in new[] { y0, y1 })
                    foreach (float z in new[] { z0, z1 })
                        best = Mathf.Max(best, (new Vector3(x, y, z) - p).magnitude);
            return best;
        }
    }
}
#endif
