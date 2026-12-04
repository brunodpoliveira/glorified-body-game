using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Cameras;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// Clip markers for the devlog videos (tools/unity.sh record). A bot calls Room or Close at the start of a moment
    /// and End after it. Nothing happens in a normal run: every call returns at once when FrameRecorder is off.
    /// Room films through the room's fixed cameras with the HUD. Close films through a camera that follows a target
    /// each frame, with no HUD (a close-up of a person: a plea, a cower, the CPR).
    /// </summary>
    public static class DevlogClip
    {
        private static Camera close;

        public static void Room(string name)
        {
            if (!FrameRecorder.Enabled) return;
            FrameRecorder.CameraProvider = null;
            FrameRecorder.Ensure().Begin(name);
        }

        /// <param name="facing">The side the camera stands on, from the target (flattened).</param>
        public static void Close(string name, Transform target, Func<Transform, Vector3> facing, float distance = 2.8f, float height = 0.9f)
        {
            if (!FrameRecorder.Enabled || target == null) return;
            if (close == null)
            {
                var go = new GameObject("[DevlogCloseCamera]");
                UnityEngine.Object.DontDestroyOnLoad(go);
                close = go.AddComponent<Camera>();
                close.fieldOfView = 40f;
                close.nearClipPlane = 0.05f;
                close.enabled = false; // only the recorder renders it
            }
            Camera main = Camera.main;
            if (main != null)
            {
                close.clearFlags = main.clearFlags;
                close.backgroundColor = main.backgroundColor;
            }
            FrameRecorder.CameraProvider = () =>
            {
                if (target == null) return null;
                Vector3 point = target.position + Vector3.up * height;
                Vector3 side = facing(target);
                side.y = 0f;
                if (side.sqrMagnitude < 0.001f) side = Vector3.back;
                close.transform.position = point + side.normalized * distance + Vector3.up * 0.3f;
                close.transform.LookAt(point);
                return close;
            };
            FrameRecorder.Ensure().Begin(name);
        }

        /// <summary>
        /// A clip through the fixed cameras of the level, with the HUD, that keeps a group of people in view (2026-11-24, devlog 6:
        /// the bound and the search pair). Every 2 s it finds the fixed camera that sees the most of the points (in the frame, a
        /// clear line from the lens) and puts it on the screen with the director override. It cuts only to a camera that sees
        /// more. perFrame runs each frame of the clip (a bot measures there). Video only: in a normal run it returns at once.
        /// </summary>
        public static IEnumerator Watch(string name, Func<IList<Vector3>> points, float seconds, Action perFrame = null, IEnumerable<FixedCamera> extra = null)
        {
            if (!FrameRecorder.Enabled) yield break;
            FixedCameraDirector director = FixedCameraDirector.Instance;
            var all = new List<FixedCamera>(UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None));
            if (extra != null) foreach (FixedCamera c in extra) if (c != null && !all.Contains(c)) all.Add(c);
            FixedCamera held = null;
            void Pick()
            {
                if (director == null) return;
                IList<Vector3> p = points();
                int heldSeen = held != null ? Seen(held, p, out _) : -1;
                FixedCamera best = held;
                int bestSeen = heldSeen;
                float bestDistance = float.MaxValue;
                foreach (FixedCamera c in all)
                {
                    int seen = Seen(c, p, out float distance);
                    if (seen > bestSeen || (held == null && seen == bestSeen && distance < bestDistance))
                    {
                        best = c; bestSeen = seen; bestDistance = distance;
                    }
                }
                if (best != null && best != held)
                {
                    held = best;
                    director.Override(best);
                    Debug.Log($"[DevlogClip] {name}: camera {best.cameraName} sees {bestSeen} of {p.Count}");
                }
            }
            Pick();
            yield return null; // the room cull follows the cut on the next frame
            Room(name);
            float t0 = BotClock.Now, next = t0 + 2f;
            while (BotClock.Now - t0 < seconds)
            {
                if (BotClock.Now >= next) { Pick(); next = BotClock.Now + 2f; }
                perFrame?.Invoke();
                yield return null;
            }
            yield return End();
            if (director != null) director.Override(null);
        }

        /// <summary>
        /// Four extra cameras for a clip, one in each corner of a room, under its ceiling, all aimed at one point (2026-11-24: no fixed
        /// camera of G2 sees the whole fireteam at once; the best saw 2 of 5). The caller destroys them after the clip.
        /// </summary>
        public static List<FixedCamera> CornerCameras(GlorifiedBody.Rooms.Room room, Vector3 lookAt, float fieldOfView = 70f, float inset = 0.8f)
        {
            var list = new List<FixedCamera>();
            if (room == null) return list;
            Vector4 r = room.rect;
            float y = room.BaseY + room.height - 0.4f;
            Vector2[] corners = { new Vector2(r.x + inset, r.y + inset), new Vector2(r.z - inset, r.y + inset), new Vector2(r.x + inset, r.w - inset), new Vector2(r.z - inset, r.w - inset) };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 at = new Vector3(room.transform.position.x + corners[i].x, y, room.transform.position.z + corners[i].y);
                var go = new GameObject($"[DevlogCorner_{room.id}_{i}]");
                go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(lookAt - at, Vector3.up));
                FixedCamera c = go.AddComponent<FixedCamera>();
                c.cameraName = $"Devlog_{room.id}_corner_{i}";
                c.fieldOfView = fieldOfView;
                list.Add(c);
            }
            return list;
        }

        /// <summary>The fixed camera of the level that sees the most of the points (the nearest on a tie), or null.</summary>
        public static FixedCamera BestCamera(IList<Vector3> points)
        {
            FixedCamera best = null;
            int bestSeen = 0;
            float bestDistance = float.MaxValue;
            foreach (FixedCamera c in UnityEngine.Object.FindObjectsByType<FixedCamera>(FindObjectsSortMode.None))
            {
                int seen = Seen(c, points, out float distance);
                if (seen > bestSeen || (seen == bestSeen && seen > 0 && distance < bestDistance)) { best = c; bestSeen = seen; bestDistance = distance; }
            }
            return best;
        }

        /// <summary>How many points a fixed camera sees: in the frame (a 16:9 view, 5 % margin), under 25 m, and no wall
        /// between. A hit on a person (an animated body) still counts as seen.</summary>
        private static int Seen(FixedCamera c, IList<Vector3> points, out float meanDistance)
        {
            meanDistance = 0f;
            int seen = 0;
            Vector3 lens = c.transform.position;
            Quaternion inverse = Quaternion.Inverse(c.transform.rotation);
            float tanV = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.95f, tanH = tanV * 16f / 9f;
            foreach (Vector3 p in points)
            {
                Vector3 d = p - lens;
                meanDistance += d.magnitude / Mathf.Max(1, points.Count);
                if (d.magnitude > 25f) continue;
                Vector3 local = inverse * d;
                if (local.z < 0.5f || Mathf.Abs(local.x / local.z) > tanH || Mathf.Abs(local.y / local.z) > tanV) continue;
                if (Physics.Linecast(lens, p, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Animator>() == null) continue;
                seen++;
            }
            return seen;
        }

        /// <summary>
        /// Every active screen-space canvas of the frame, in the order the game draws them (sorting order): the HUD, the subtitles,
        /// a boss HUD, the death screen (2026-12-03, devlog 8). Not the dev status line (DebugStatusCanvas, top left): a player never sees it. A bot sets FrameRecorder.OverlayProvider = DevlogClip.AllOverlays.
        /// </summary>
        public static List<Canvas> AllOverlays()
        {
            var list = new List<Canvas>();
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c != null && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.enabled && c.gameObject.activeInHierarchy
                    && !c.name.StartsWith("Debug") && c.GetComponentInParent<GlorifiedBody.DebugTools.DebugStatusLine>() == null) list.Add(c);
            list.Sort((a, b) => a.sortingOrder.CompareTo(b.sortingOrder));
            return list;
        }

        /// <summary>Holds the clip for a moment on the bot clock (video only), then ends it.</summary>
        public static IEnumerator End(float holdSeconds = 0f)
        {
            if (FrameRecorder.Instance == null || !FrameRecorder.Instance.IsRecording) yield break;
            if (holdSeconds > 0f) yield return BotClock.Wait(holdSeconds);
            FrameRecorder.Instance.End();
            FrameRecorder.CameraProvider = null;
        }
    }
}
