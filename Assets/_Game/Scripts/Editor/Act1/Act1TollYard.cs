#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The toll yard R3 under the open sky (Bruno, 2026-12-06: "the barrier should be on the open skies, not in a closed-off room").
    /// The room was a closed box with a black roof (the STAND-IN for the night, T52). Now:
    /// - The roof goes. The four lamps stay where they are (their lights, their breakable panels) on poles: a pole in the parapet with
    ///   an arm out to the lamp, or a pole on the roof of the booth.
    /// - The north and south walls are a parapet 1.1 m tall. The east side is open past the barrier: the road goes on to the bridge.
    ///   The west side is the wall of the service bay R2. The old walls keep their colliders (the way stays as it was), out of sight.
    /// - Out there: snow on the ground, the road with the low walls of the bridge and its sodium lamps in a line, and snow that falls
    ///   (DEMO_PLAN §4 beat 30: "the tail lights cross the bridge in the snow").
    /// No collider is new: the frame rule and the NavMesh stay as they were. Everything new is under [Yard], made again on each run.
    /// Batch: Act1PlacedArt.Patch runs it on the saved scenes; Act1World.Build runs World.
    /// </summary>
    public static class Act1TollYard
    {
        public const string Group = "[Yard]";
        private const float Parapet = 1.1f, Road = 45f;

        /// <summary>The build (Act1World.Build, after Act1PlacedArt.World).</summary>
        public static void World(GameObject world)
        {
            Room r3 = world.GetComponentsInChildren<Room>(true).FirstOrDefault(r => r.id == "R3");
            Debug.Log("[Act1TollYard] " + (r3 != null ? Apply(r3) : "no R3"));
        }

        public static string Apply(Room r)
        {
            Transform shell = r.transform.Find("[Room]");
            if (shell == null) return "no shell";
            Transform old = r.transform.Find(Group);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform yard = new GameObject(Group).transform;
            yard.SetParent(r.transform, false);
            Vector3 o = r.transform.position;
            float floor = o.y, x0 = o.x + r.rect.x, z0 = o.z + r.rect.y, x1 = o.x + r.rect.z, z1 = o.z + r.rect.w;
            var notes = new List<string>();

            // The roof and the walls N, S, E: out of sight (the colliders stay).
            Renderer wallN = shell.Find("Wall_N_0")?.GetComponent<Renderer>();
            Material wallMat = wallN != null ? wallN.sharedMaterial : Act1Art.LitColour("yard_parapet", new Color(0.55f, 0.55f, 0.56f));
            int off = 0;
            foreach (Renderer x in shell.GetComponentsInChildren<Renderer>(true))
            {
                string n = x.name;
                bool roof = n == "Ceiling" || n == "Face_Ceiling";
                bool side = n.StartsWith("Wall_") || n.StartsWith("Lintel_") || n.StartsWith("Face_Wall_") || n.StartsWith("Skirting_") || n.StartsWith("Face_Over_") || n.StartsWith("Casing_");
                bool west = n.Contains("_W_") || n.StartsWith("Wall_W") || n.StartsWith("Lintel_W");
                if (roof || side && !west) { x.enabled = false; off++; }
            }
            notes.Add($"{off} parts of the roof and of the walls N, S and E out of sight");

            // The parapets on the lines of the north and south walls.
            const float t = 0.3f;
            Box(yard, "Parapet_N", new Vector3((x0 + x1) * 0.5f, floor + Parapet * 0.5f, z1), new Vector3(x1 - x0 + t, Parapet, t), wallMat, true);
            Box(yard, "Parapet_S", new Vector3((x0 + x1) * 0.5f, floor + Parapet * 0.5f, z0), new Vector3(x1 - x0 + t, Parapet, t), wallMat, true);
            // The east side north of the rail (the booth's side): a parapet. South of the rail the road goes on, under the barrier.
            Transform rail = shell.Find("Rail");
            float railZ = rail != null ? rail.GetComponent<Renderer>().bounds.center.z : (z0 + z1) * 0.5f;
            Box(yard, "Parapet_E", new Vector3(x1, floor + Parapet * 0.5f, (railZ + z1) * 0.5f), new Vector3(t, Parapet, z1 - railZ), wallMat, true);
            notes.Add("parapets N, S and E (north of the rail), 1.1 m");

            // The lamps on poles.
            Material steel = Act1Art.LitColour("yard_pole", new Color(0.22f, 0.23f, 0.25f), 0.4f, 0.6f);
            Transform booth = r.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Booth_Model");
            Bounds? boothB = booth != null ? Act1Audit.Bounds(booth.gameObject) : (Bounds?)null;
            int poles = 0;
            foreach (GlorifiedBody.Destruction.BreakableLight lamp in r.GetComponentsInChildren<GlorifiedBody.Destruction.BreakableLight>(true))
            {
                Bounds lb = Act1Audit.Bounds(lamp.gameObject);
                Vector3 l = lb.center;
                float top = lb.max.y + 0.25f;
                if (boothB.HasValue && boothB.Value.min.x < l.x && l.x < boothB.Value.max.x && boothB.Value.min.z < l.z && l.z < boothB.Value.max.z)
                {
                    float b = boothB.Value.max.y;
                    Box(yard, $"Pole_{lamp.name}", new Vector3(l.x, (b + top) * 0.5f, l.z), new Vector3(0.12f, top - b, 0.12f), steel, false);
                }
                else
                {
                    float wz = Mathf.Abs(l.z - z0) < Mathf.Abs(l.z - z1) ? z0 : z1;
                    Box(yard, $"Pole_{lamp.name}", new Vector3(l.x, (floor + top) * 0.5f, wz), new Vector3(0.14f, top - floor, 0.14f), steel, false);
                    Box(yard, $"Arm_{lamp.name}", new Vector3(l.x, top - 0.05f, (wz + l.z) * 0.5f), new Vector3(0.1f, 0.1f, Mathf.Abs(l.z - wz) + 0.1f), steel, false);
                }
                Box(yard, $"Drop_{lamp.name}", new Vector3(l.x, (lb.max.y + top) * 0.5f, l.z), new Vector3(0.08f, top - lb.max.y, 0.08f), steel, false);
                poles++;
            }
            notes.Add($"{poles} lamps on poles");

            // Out there: the snow on the ground (under the floors of the rooms), the road, the bridge.
            Material snow = Act1Art.LitColour("yard_snow", new Color(0.74f, 0.76f, 0.8f), 0.12f);
            Material asphalt = Act1Art.LitColour("yard_road", new Color(0.09f, 0.09f, 0.1f), 0.3f);
            Material kerb = Act1Art.LitColour("yard_bridge_wall", new Color(0.42f, 0.42f, 0.44f), 0.2f);
            Material sodium = Act1Art.Emissive("yard_sodium", new Color(1f, 0.74f, 0.42f), 3f);
            // The night: a tall dark backdrop on three sides (south, north, east past the road), so the other rooms of the level do not
            // show past the parapets (the first try, 2026-12-06: the car park X1 and the growth room showed). Each side stands 6 m out, or
            // nearer if another room is in the way.
            Material night = ItemAssets.UnlitMaterial("yard_night", new Color(0.012f, 0.016f, 0.028f));
            // The forecourt R1b is open ground under the same night: it does not push the backdrop in (Act1Forecourt, 2026-12-07).
            Room[] others = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(x => x != r && x.id != Act1Forecourt.Id).ToArray();
            if (others.Length == 0) others = r.transform.root.GetComponentsInChildren<Room>(true).Where(x => x != r && x.id != Act1Forecourt.Id).ToArray();
            Room court = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.id == Act1Forecourt.Id);
            float bx0 = x0 - 12f, bx1 = x1 + Road;
            float Free(float from, float sign, bool alongX)
            {
                foreach (float d in new[] { 6f, 4f, 2.5f, 1.2f })
                {
                    float at = from + sign * d;
                    bool hit = others.Any(o2 =>
                    {
                        Vector3 p = o2.transform.position;
                        float rx0 = p.x + o2.rect.x - 0.5f, rx1 = p.x + o2.rect.z + 0.5f, rz0 = p.z + o2.rect.y - 0.5f, rz1 = p.z + o2.rect.w + 0.5f;
                        if (Mathf.Abs(p.y - floor) > 6f) return false;
                        return alongX ? rz0 < at && at < rz1 && rx1 > bx0 && rx0 < bx1 : rx0 < at && at < rx1 && rz1 > z0 - 6f && rz0 < z1 + 6f;
                    });
                    if (!hit) return at;
                }
                return from + sign * 1.2f;
            }
            float sz = Free(z0, -1f, true), nz = Free(z1, 1f, true), ex = x1 + Road;
            const float sky = 16f;
            // The south backdrop starts east of the forecourt, so it does not cross it (the forecourt has its own night).
            float sx0 = court != null ? Mathf.Max(bx0, court.transform.position.x + court.rect.z + 0.3f) : bx0;
            Box(yard, "Night_S", new Vector3((sx0 + bx1) * 0.5f, floor + sky * 0.5f - 0.5f, sz), new Vector3(bx1 - sx0, sky, 0.1f), night, false);
            Box(yard, "Night_N", new Vector3((bx0 + bx1) * 0.5f, floor + sky * 0.5f - 0.5f, nz), new Vector3(bx1 - bx0, sky, 0.1f), night, false);
            Box(yard, "Night_E", new Vector3(ex, floor + sky * 0.5f - 0.5f, (sz + nz) * 0.5f), new Vector3(0.1f, sky, nz - sz), night, false);
            notes.Add($"the night backdrop at z {sz:0.0} and {nz:0.0}, x {ex:0.0}");
            float gx0 = x0 - t * 0.5f, gx1 = x1 + Road, gz0 = sz, gz1 = nz;
            Box(yard, "Snow_Ground", new Vector3((gx0 + gx1) * 0.5f, floor - 0.03f, (gz0 + gz1) * 0.5f), new Vector3(gx1 - gx0, 0.02f, gz1 - gz0), snow, false);
            float lane0 = z0 + 0.3f, lane1 = railZ - 0.3f;
            Box(yard, "Road", new Vector3(x1 + Road * 0.5f, floor - 0.015f, (lane0 + lane1) * 0.5f), new Vector3(Road, 0.02f, lane1 - lane0), asphalt, false);
            float start = x1 + 6f;
            foreach (float side in new[] { lane0 - 0.2f, lane1 + 0.2f })
                Box(yard, $"Bridge_Wall_{(side < railZ ? "S" : "N")}", new Vector3((start + x1 + Road) * 0.5f, floor + 0.45f, side), new Vector3(x1 + Road - start, 0.9f, 0.3f), kerb, false);
            int lamps = 0;
            for (float x = start + 2f; x < x1 + Road - 1f; x += 8f, lamps++)
            {
                float side = lamps % 2 == 0 ? lane0 - 0.2f : lane1 + 0.2f, inward = lamps % 2 == 0 ? 1f : -1f;
                Box(yard, $"Bridge_Pole_{lamps}", new Vector3(x, floor + 0.9f + 2.6f, side), new Vector3(0.12f, 5.2f, 0.12f), steel, false);
                Box(yard, $"Bridge_Lamp_{lamps}", new Vector3(x, floor + 0.9f + 5.15f, side + inward * 0.6f), new Vector3(0.35f, 0.12f, 0.9f), sodium, false);
            }
            notes.Add($"the snow ground, the road {Road:0} m, the bridge with {lamps} lamps");

            // The snow that falls over the yard.
            GameObject fall = new GameObject("Snow_Fall");
            fall.transform.SetParent(yard, false);
            fall.transform.position = new Vector3((x0 + x1) * 0.5f + 2f, floor + 7f, (z0 + z1) * 0.5f);
            fall.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ParticleSystem p = fall.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule m = p.main;
            m.loop = true; m.playOnAwake = true; m.prewarm = true; m.maxParticles = 2500;
            m.startLifetime = 9f; m.startSpeed = 0.9f; m.gravityModifier = 0.02f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            m.startColor = new Color(0.95f, 0.96f, 1f, 0.85f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule e = p.emission;
            e.rateOverTime = 240f;
            ParticleSystem.ShapeModule s = p.shape;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = new Vector3(x1 - x0 + 10f, z1 - z0 + 8f, 0.1f);
            ParticleSystem.VelocityOverLifetimeModule v = p.velocityOverLifetime;
            v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.35f, -0.1f); v.y = new ParticleSystem.MinMaxCurve(0f, 0f); v.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            ParticleSystemRenderer pr = fall.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(FxAssets.Folder + "/M_Fx_dot.mat");
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            notes.Add("the snow falls" + (pr.sharedMaterial == null ? " (NO M_Fx_dot)" : ""));
            return string.Join("; ", notes);
        }

        /// <summary>A box with no collider, not static (no light bake: the lamps and the probes light it).</summary>
        private static GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Material m, bool shadows)
        {
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name;
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(parent, false);
            b.transform.position = centre;
            b.transform.localScale = size;
            Renderer x = b.GetComponent<Renderer>();
            x.sharedMaterial = m;
            x.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            b.isStatic = false;
            return b;
        }
    }
}
#endif
