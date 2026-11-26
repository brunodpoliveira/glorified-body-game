#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The mesh kit of round 399: boxes, cylinders, spheres, lathes and quads into one mesh for each material, with UVs in metres, so a
    /// room shape costs one draw. The meshes are assets beside the generated meshes of the scene (Act1Details.MeshFolder).
    /// </summary>
    internal sealed class Mesh399
    {
        private readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> t = new List<int>();
        private readonly float tile;

        public Mesh399(float tileMetres = 1f) { tile = Mathf.Max(0.01f, tileMetres); }

        public int Triangles => t.Count / 3;

        private void Tri(int a, int b, int c, Vector3 wanted)
        {
            Vector3 face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            t.Add(a);
            if (Vector3.Dot(face, wanted) >= 0f) { t.Add(b); t.Add(c); } else { t.Add(c); t.Add(b); }
        }

        /// <summary>A quad a b c d round its edge, seen from the normal. The UVs in metres along a to b and a to d.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2? origin = null)
        {
            int i = v.Count;
            v.AddRange(new[] { a, b, c, d });
            for (int k = 0; k < 4; k++) n.Add(normal);
            Vector3 x = (b - a).normalized, y = Vector3.ProjectOnPlane(d - a, x).normalized;
            Vector2 o = origin ?? Vector2.zero;
            foreach (Vector3 p in new[] { a, b, c, d }) uv.Add((o + new Vector2(Vector3.Dot(p - a, x), Vector3.Dot(p - a, y))) / tile);
            Tri(i, i + 1, i + 2, normal);
            Tri(i, i + 2, i + 3, normal);
        }

        /// <summary>A quad with the whole picture once over it (a decal): a is the bottom left, seen from the normal.</summary>
        public void Picture(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int i = v.Count;
            v.AddRange(new[] { a, b, c, d });
            for (int k = 0; k < 4; k++) n.Add(normal);
            uv.AddRange(new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            Tri(i, i + 1, i + 2, normal);
            Tri(i, i + 2, i + 3, normal);
        }

        public void Box(Vector3 centre, Vector3 size, Quaternion? turn = null)
        {
            Quaternion q = turn ?? Quaternion.identity;
            Vector3 h = size * 0.5f;
            foreach (Vector3 axis in new[] { Vector3.right, Vector3.up, Vector3.forward })
                foreach (float sign in new[] { -1f, 1f })
                {
                    Vector3 nn = axis * sign;
                    Vector3 u = axis == Vector3.up ? Vector3.right : Vector3.Cross(Vector3.up, nn).normalized;
                    Vector3 w = axis == Vector3.up ? Vector3.forward : Vector3.up;
                    Vector3 c = Vector3.Scale(nn, h), du = Vector3.Scale(u, h), dw = Vector3.Scale(w, h);
                    Quad(centre + q * (c - du - dw), centre + q * (c + du - dw), centre + q * (c + du + dw), centre + q * (c - du + dw), q * nn);
                }
        }

        /// <summary>A cylinder or a cone from a to b.</summary>
        public void Rod(Vector3 a, Vector3 b, float ra, float rb, int seg = 10, bool caps = true)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 x = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized, y = Vector3.Cross(axis, x);
            float len = (b - a).magnitude;
            int s = v.Count;
            for (int k = 0; k <= seg; k++)
            {
                float f = 2f * Mathf.PI * k / seg;
                Vector3 d = x * Mathf.Cos(f) + y * Mathf.Sin(f);
                v.Add(a + d * ra); v.Add(b + d * rb);
                n.Add(d); n.Add(d);
                float uu = f * Mathf.Max(ra, rb) / tile;
                uv.Add(new Vector2(uu, 0f)); uv.Add(new Vector2(uu, len / tile));
            }
            for (int k = 0; k < seg; k++)
            {
                Vector3 m = n[s + k * 2] + n[s + k * 2 + 2];
                Tri(s + k * 2, s + k * 2 + 1, s + k * 2 + 3, m);
                Tri(s + k * 2, s + k * 2 + 3, s + k * 2 + 2, m);
            }
            if (!caps) return;
            foreach ((Vector3 c, float r, Vector3 nn) in new[] { (a, ra, -axis), (b, rb, axis) })
                if (r > 0.001f) Disc(c, r, nn, seg);
        }

        public void Disc(Vector3 c, float r, Vector3 normal, int seg = 24, float inner = 0f)
        {
            Vector3 x = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized, y = Vector3.Cross(normal, x);
            int s = v.Count;
            for (int k = 0; k <= seg; k++)
            {
                float f = 2f * Mathf.PI * k / seg;
                Vector3 d = x * Mathf.Cos(f) + y * Mathf.Sin(f);
                foreach (float q in new[] { inner, r })
                {
                    v.Add(c + d * q); n.Add(normal);
                    uv.Add(new Vector2(Mathf.Cos(f), Mathf.Sin(f)) * q / tile);
                }
            }
            for (int k = 0; k < seg; k++)
            {
                Tri(s + k * 2, s + k * 2 + 1, s + k * 2 + 3, normal);
                if (inner > 0f) Tri(s + k * 2, s + k * 2 + 3, s + k * 2 + 2, normal);
            }
        }

        public void Sphere(Vector3 c, float r, int seg = 10, int rings = 6)
        {
            int s = v.Count;
            for (int i = 0; i <= rings; i++)
                for (int k = 0; k <= seg; k++)
                {
                    float a = Mathf.PI * i / rings, f = 2f * Mathf.PI * k / seg;
                    Vector3 d = new Vector3(Mathf.Sin(a) * Mathf.Cos(f), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(f));
                    v.Add(c + d * r); n.Add(d); uv.Add(new Vector2(f * r, a * r) / tile);
                }
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < seg; k++)
                {
                    int a = s + i * (seg + 1) + k, b = a + seg + 1;
                    Vector3 m = n[a] + n[b + 1];
                    if (i > 0) Tri(a, a + 1, b + 1, m);
                    if (i < rings - 1) Tri(a, b + 1, b, m);
                }
        }

        /// <summary>A profile (radius, height) turned about the vertical through the centre, from one angle to the other (degrees, 0 = north, clockwise). Inward: the face looks to the axis.</summary>
        public void Lathe(Vector3 centre, Vector2[] profile, int seg = 32, float from = 0f, float to = 360f, bool inward = false, bool flat = false)
        {
            float run = 0f;
            for (int j = 0; j + 1 < profile.Length; j++)
            {
                Vector2 p = profile[j], q = profile[j + 1];
                float step = (q - p).magnitude;
                Vector2 e = (q - p).normalized, side = new Vector2(e.y, -e.x); // out of the profile, to a larger radius for a rising line
                if (inward) side = -side;
                int s = v.Count;
                for (int k = 0; k <= seg; k++)
                {
                    float f = Mathf.Lerp(from, to, k / (float)seg) * Mathf.Deg2Rad;
                    Vector3 d = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f));
                    Vector3 nn = (d * side.x + Vector3.up * side.y).normalized;
                    v.Add(centre + d * p.x + Vector3.up * p.y); v.Add(centre + d * q.x + Vector3.up * q.y);
                    n.Add(nn); n.Add(nn);
                    float uu = f * Mathf.Max(p.x, q.x) / tile;
                    uv.Add(new Vector2(uu, run / tile)); uv.Add(new Vector2(uu, (run + step) / tile));
                }
                for (int k = 0; k < seg; k++)
                {
                    Vector3 m = n[s + k * 2] + n[s + k * 2 + 2];
                    if (p.x > 0.0005f || true) Tri(s + k * 2, s + k * 2 + 1, s + k * 2 + 3, m);
                    Tri(s + k * 2, s + k * 2 + 3, s + k * 2 + 2, m);
                }
                run += step;
            }
        }

        /// <summary>A profile in the (u, w) plane drawn along a line (a cove, a rail). Its faces look to the side "look".</summary>
        public void Extrude(Vector2[] profile, Vector3 origin, Vector3 u, Vector3 w, Vector3 along, Vector3 look)
        {
            float run = 0f;
            for (int j = 0; j + 1 < profile.Length; j++)
            {
                Vector3 p = origin + u * profile[j].x + w * profile[j].y, q = origin + u * profile[j + 1].x + w * profile[j + 1].y;
                Vector3 nn = Vector3.Cross(along, q - p).normalized;
                if (Vector3.Dot(nn, look) < 0f) nn = -nn;
                Quad(p, p + along, q + along, q, nn, new Vector2(0f, run));
                run += (q - p).magnitude;
            }
        }

        /// <summary>The mesh as an asset and a static object under the parent (its vertices are in world metres of the build).</summary>
        public GameObject Put(GameObject parent, string name, Material m, bool shadows = true)
        {
            string path = $"{Act1Details.MeshFolder}/SM_R399_{name}.asset";
            Directory.CreateDirectory(Act1Details.MeshFolder);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = mesh == null;
            if (fresh) mesh = new Mesh { name = "SM_R399_" + name };
            else mesh.Clear();
            mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            Matrix4x4 toLocal = parent.transform.worldToLocalMatrix;
            var local = new Vector3[v.Count];
            var normals = new Vector3[v.Count];
            for (int i = 0; i < v.Count; i++) { local[i] = toLocal.MultiplyPoint3x4(v[i]); normals[i] = toLocal.MultiplyVector(n[i]).normalized; }
            mesh.vertices = local;
            mesh.normals = normals;
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            var obj = new GameObject("R399_" + name + "_Model");
            obj.transform.SetParent(parent.transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = obj.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            return obj;
        }
    }
}
#endif
