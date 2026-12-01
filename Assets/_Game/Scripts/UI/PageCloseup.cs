using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.UI
{
    /// <summary>
    /// The picture of a paper log in the room, face on and close (Bruno, round 553: "when I press the interact button I get a closeup
    /// of the note and then it appears as written text"). A camera of its own looks at the page square on, frames the paper around
    /// its words with a small margin, and renders it once into a texture: the real page with its real words, in the light of the
    /// room, plus a soft fill light so the ink reads. The camera and the light exist only for that one render. The interaction UI
    /// shows the texture large; Release frees it. The page is a TextMeshPro (the words on a paper: the paper round them is framed) or
    /// a plain renderer with the words in its texture (a sign's "Face" quad: its own bounds are framed, from the side she stands on).
    /// </summary>
    public static class PageCloseup
    {
        public const float FieldOfView = 30f;
        public const int Height = 1024;
        /// <summary>The space round the paper, a share of its size.</summary>
        public const float Margin = 1.12f;
        /// <summary>The most of the room it frames (a monitor, a board): a page is about 0.3 m.</summary>
        public const float MostSize = 0.9f;

        /// <summary>The width over the height of the last picture.</summary>
        public static float Aspect { get; private set; } = 0.75f;
        /// <summary>Where the camera of the last picture stood, and the size of the paper it framed (the tests).</summary>
        public static Vector3 LastCameraAt { get; private set; }
        public static Vector2 LastPaperSize { get; private set; }

        private static RenderTexture texture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => texture = null;

        /// <summary>The picture of the page (a TextMeshPro or a plain renderer), seen from the side of 'from' (her eyes). Null with no graphics.</summary>
        public static RenderTexture Capture(Transform words, Vector3 from)
        {
            if (words == null) return null;
            (Vector3 forward, Vector3 up) = Facing(words, from);
            (Vector3 centre, Vector2 size) = Frame(words, forward, up);
            LastPaperSize = size;
            Aspect = Mathf.Clamp(size.x / Mathf.Max(0.01f, size.y), 0.6f, 1.6f);
            float tall = Mathf.Max(size.y, size.x / Aspect) * Margin;
            float distance = tall * 0.5f / Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 at = centre - forward * distance;
            LastCameraAt = at;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;

            int width = Mathf.RoundToInt(Height * Aspect);
            if (texture != null && (texture.width != width || texture.height != Height)) Release();
            if (texture == null)
            {
                var urp = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
                texture = new RenderTexture(width, Height, 24, RenderTextureFormat.ARGB32) { name = "GB_PageCloseup", antiAliasing = urp != null ? Mathf.Max(1, urp.msaaSampleCount) : 1 };
                texture.Create();
            }

            var camObj = new GameObject("[PageCloseupCamera]");
            Camera cam = camObj.AddComponent<Camera>();
            cam.enabled = false;
            camObj.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward, up));
            cam.fieldOfView = FieldOfView;
            cam.nearClipPlane = Mathf.Max(0.01f, distance - 0.1f); // only the page and 10 cm in front of it: no chair or lamp between
            cam.farClipPlane = distance + 2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.02f, 0.025f, 1f);
            cam.cullingMask = ~LayerMask.GetMask("UI", "Player", "Ignore Raycast");
            cam.targetTexture = texture;
            // The grade of the game camera (round 553: without its tone map a lit white wall clipped to a flat white plane round the page).
            Camera main = Camera.main;
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            if (main != null && main.TryGetComponent(out UnityEngine.Rendering.Universal.UniversalAdditionalCameraData mainData))
            {
                data.renderPostProcessing = mainData.renderPostProcessing;
                data.volumeLayerMask = mainData.volumeLayerMask;
                cam.allowHDR = main.allowHDR;
            }
            else data.renderPostProcessing = true;
            data.volumeTrigger = camObj.transform;
            // A faint fill from the reader's side, so the ink reads in a dim corner. It lights only this render.
            Light fill = camObj.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = distance * 3f;
            fill.intensity = 0.08f;
            fill.color = new Color(1f, 0.97f, 0.92f);
            fill.shadows = LightShadows.None;
            try
            {
                cam.Render();
            }
            finally
            {
                cam.targetTexture = null;
                fill.enabled = false;
                Object.DestroyImmediate(camObj);
            }
            return texture;
        }

        public static void Release()
        {
            if (texture == null) return;
            texture.Release();
            Object.Destroy(texture);
            texture = null;
        }

        private static bool IsText(Transform page) => page.GetComponent<TMPro.TextMeshPro>() != null;

        /// <summary>
        /// The way the camera looks and its up. A TextMeshPro reads from its back: along its forward, its own up. A plain surface is seen
        /// from the side she stands on (a one-sided quad shows only its front to her), with the world's up in its plane.
        /// </summary>
        public static (Vector3 forward, Vector3 up) Facing(Transform page, Vector3 from)
        {
            if (IsText(page)) return (page.forward, page.up);
            Vector3 forward = page.forward; // a quad faces its back (-z): the reader looks along +z
            if (Vector3.Dot(forward, page.position - from) < 0f) forward = -forward;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, forward);
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(page.up, forward); // a page that lies flat
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(page.forward, forward);
            return (forward, up.normalized);
        }

        /// <summary>
        /// The page in the plane the camera sees: its centre in the world and its width and height. A TextMeshPro: the paper round it,
        /// every renderer of its parent near the words. A plain renderer: its own bounds (and its children's).
        /// </summary>
        public static (Vector3 centre, Vector2 size) Frame(Transform words, Vector3 forward, Vector3 up)
        {
            Vector3 o = words.position, right = Vector3.Cross(up, forward).normalized;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            bool text = IsText(words);
            Transform paper = text && words.parent != null ? words.parent : words;
            float reach = text ? MostSize : 3f;
            foreach (Renderer r in paper.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || (r.bounds.center - o).sqrMagnitude > reach * reach) continue;
                Bounds b = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 d = r.transform.TransformPoint(corner) - o;
                    float x = Vector3.Dot(d, right), y = Vector3.Dot(d, up);
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                }
            }
            if (x0 > x1) { x0 = -0.1f; x1 = 0.1f; y0 = -0.14f; y1 = 0.14f; }
            if (text)
            {
                x0 = Mathf.Max(x0, -MostSize * 0.5f); x1 = Mathf.Min(x1, MostSize * 0.5f);
                y0 = Mathf.Max(y0, -MostSize * 0.5f); y1 = Mathf.Min(y1, MostSize * 0.5f);
            }
            Vector3 centre = o + right * (x0 + x1) * 0.5f + up * (y0 + y1) * 0.5f;
            return (centre, new Vector2(Mathf.Max(0.02f, x1 - x0), Mathf.Max(0.02f, y1 - y0)));
        }
    }
}
