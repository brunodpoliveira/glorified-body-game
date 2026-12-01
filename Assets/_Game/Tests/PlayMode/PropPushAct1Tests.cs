#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Player;
using GlorifiedBody.Story;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// Round 563 in the real level: in the Dining Hall G18 she walks into a hall chair and a dining table from the middle of the
    /// floor beside it, through the real dev start (the beach, then G18). Each moves along her walk. The figures are parked.
    /// Batch: tools/unity.sh test playmode PropPushAct1Tests (an Act1 load).
    /// </summary>
    public class PropPushAct1Tests
    {
        private const string World = "Act1";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            HoldSoftlockTests.Pad.Stop();
            GameObject start = GameObject.Find("[DevRoomStart]");
            if (start != null) UnityEngine.Object.Destroy(start);
            yield return null;
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator InTheDiningHall_AChairAndATableMove_WhenSheWalksIntoThem()
        {
            // The real dev start of the TEST ROOMS (ACT 1: DINING HALL): the beach, the switch, then she stands free in G18.
            GlorifiedBody.DebugTools.DevRoomStart.Begin("G18", new Vector3(36.3f, 0f, 3f), 90f);
            GlorifiedBody.Rooms.Room hall = null;
            yield return WaitUntil(() =>
            {
                if (SceneManager.GetActiveScene().name != World || !GameManager.Instance.IsPlaying || GlorifiedBody.UI.LoadingScreen.Busy) return false;
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                hall = GlorifiedBody.Rooms.Room.Of("G18");
                return p != null && hall != null && GlorifiedBody.Rooms.Room.At(p.transform.position) == hall && !p.GetComponent<TankController>().MovementLocked;
            }, 300f);
            Assert.AreEqual(World, SceneManager.GetActiveScene().name, "Act1 plays");
            yield return new WaitForSeconds(0.5f);

            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            Assert.IsNotNull(lucy, "Lucy");
            lucy.GetComponentInChildren<GlorifiedBody.Core.Health>()?.SetInvulnerable(true);
            foreach (GlorifiedBody.Interaction.FeedableBody figure in UnityEngine.Object.FindObjectsByType<GlorifiedBody.Interaction.FeedableBody>(FindObjectsSortMode.None))
                figure.gameObject.SetActive(false);
            TankController tank = lucy.GetComponent<TankController>();
            GlorifiedBody.Rooms.Room g18 = GlorifiedBody.Rooms.Room.Of("G18");
            Assert.IsNotNull(g18, "G18");
            Bounds room = new Bounds(g18.transform.position, Vector3.zero);
            foreach (Renderer r in g18.GetComponentsInChildren<Renderer>()) room.Encapsulate(r.bounds);

            var failures = new System.Collections.Generic.List<string>();
            foreach (string prefix in new[] { "Hall_Chair", "Dining_Table" })
            {
                // A prop of this kind with clear floor for her: her start and the 1 m walk to it free of other colliders.
                Collider col = null;
                Vector3 dir = Vector3.forward, start = Vector3.zero, centre = Vector3.zero;
                foreach (Collider c in g18.GetComponentsInChildren<Collider>(true)
                             .Where(c => c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy && c.transform.name.StartsWith(prefix))
                             .OrderBy(c => (c.bounds.center - lucy.transform.position).sqrMagnitude))
                {
                    Vector3 ctr = c.bounds.center;
                    foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                    {
                        float reachD = Mathf.Abs(Vector3.Dot(c.bounds.extents, new Vector3(Mathf.Abs(d.x), 0f, Mathf.Abs(d.z))));
                        Vector3 s0 = new Vector3(ctr.x, c.bounds.min.y + 0.05f, ctr.z) - d * (reachD + 1.0f);
                        Vector3 a0 = s0 + Vector3.up * 0.4f, a1 = s0 + Vector3.up * 1.5f;
                        // Clear: nothing in her way but the prop itself and other props she can push (the chairs round a table).
                        bool clear = !Physics.CapsuleCastAll(a0, a1, 0.3f, d, 0.75f, ~0, QueryTriggerInteraction.Ignore)
                                         .Any(h => h.collider != c && Blocks(h.collider))
                                     && !Physics.OverlapCapsule(a0, a1, 0.3f, ~0, QueryTriggerInteraction.Ignore).Any(Blocks);
                        if (!clear) continue;
                        col = c; dir = d; start = s0; centre = ctr;
                        break;
                    }
                    if (col != null) break;
                }
                if (col == null) { failures.Add($"no {prefix} in G18 with clear floor in front of it"); continue; }
                Transform thing = col.attachedRigidbody != null ? col.attachedRigidbody.transform : col.transform;
                tank.Teleport(start, Quaternion.LookRotation(dir).eulerAngles.y);
                yield return new WaitForSeconds(0.3f);
                Assert.AreEqual(g18, GlorifiedBody.Rooms.Room.At(lucy.transform.position), $"she starts in G18 (at {lucy.transform.position})");
                Vector3 before = thing.position;
                // Stills for Bruno: a camera to the side of her walk, the prop and her in view.
                Vector3 mid = (start + centre) * 0.5f;
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                Vector3 camAt = ClearView(mid + Vector3.up * 0.5f, centre, start, dir, side);
                Still(camAt, mid + Vector3.up * 0.5f, $"{thing.name}_1_before");
                int pushes = PropPush.Pushes;
                PropPush.Trace = new System.Collections.Generic.List<string>();
                HoldSoftlockTests.Pad.Start();
                HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, true);
                float w0 = Time.realtimeSinceStartup;
                bool logged = false;
                while (Time.realtimeSinceStartup - w0 < 2.5f)
                {
                    if (!logged && Time.realtimeSinceStartup - w0 > 1f)
                        Debug.Log($"[PropPushAct1Tests]   at 1 s: she is at {lucy.transform.position}, planar {tank.PlanarVelocity}, locked {tank.MovementLocked}, " +
                                  $"PropPush {lucy.GetComponent<PropPush>() != null}, state {GameManager.Instance.CurrentState}, timeScale {Time.timeScale}");
                    if (!logged && Time.realtimeSinceStartup - w0 > 1f)
                    {
                        logged = true;
                        Still(camAt, mid + Vector3.up * 0.5f, $"{thing.name}_2_pushing");
                    }
                    yield return null;
                }
                HoldSoftlockTests.Pad.pad.SetHeld(InputManager.GameAction.Forward, false);
                HoldSoftlockTests.Pad.Stop();
                yield return new WaitForSeconds(0.6f);
                Still(camAt, mid + Vector3.up * 0.5f, $"{thing.name}_3_after");
                Vector3 after = col.attachedRigidbody != null ? col.attachedRigidbody.transform.position : thing.position;
                float moved = Vector3.Dot(after - before, dir);
                var lock_ = col.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>();
                Debug.Log($"[PropPushAct1Tests] {thing.name}: moved {moved:0.00} m along her walk, pushes {PropPush.Pushes - pushes}, " +
                          $"body {(col.attachedRigidbody != null ? col.attachedRigidbody.mass.ToString("0") + " kg" : "none")}, heavy {(lock_ != null && lock_.IsHeavy)}, she ended {Vector3.Distance(start, lucy.transform.position):0.00} m from her start");
                foreach (string line in PropPush.Trace.Where(l => !l.StartsWith("chain")).Distinct().Take(12)) Debug.Log("[PropPushAct1Tests]   contact: " + line);
                foreach (string line in PropPush.Trace.Where(l => l.StartsWith("chain")).Distinct().Take(16)) Debug.Log("[PropPushAct1Tests]   " + line);
                Debug.Log($"[PropPushAct1Tests]   chain passes so far: {PropPushChain.Passed}");
                PropPush.Trace = null;
                Debug.Log($"[PropPushAct1Tests]   {thing.name}: collider {col.GetType().Name} on layer {LayerMask.LayerToName(col.gameObject.layer)}, " +
                          $"enabled {col.enabled}, Player collides {!Physics.GetIgnoreLayerCollision(lucy.layer, col.gameObject.layer)}, centre {col.bounds.center}, size {col.bounds.size}");
                if (col.attachedRigidbody != null)
                {
                    Rigidbody rb = col.attachedRigidbody;
                    Debug.Log($"[PropPushAct1Tests]   {thing.name} body: constraints {rb.constraints}, damping {rb.linearDamping:0.00}, angular {rb.angularDamping:0.00}, " +
                              $"sleeping {rb.IsSleeping()}, interpolation {rb.interpolation}, colliders {rb.GetComponentsInChildren<Collider>().Length}, joint {rb.GetComponent<Joint>() != null}");
                    foreach (Collider o in Physics.OverlapBox(col.bounds.center, col.bounds.extents + new Vector3(0.12f, -0.05f, 0.12f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (o.attachedRigidbody == rb || o.CompareTag("Player")) continue;
                        Debug.Log($"[PropPushAct1Tests]   touching {thing.name}: {o.name} (parent {(o.transform.parent != null ? o.transform.parent.name : "-")}), " +
                                  $"body {(o.attachedRigidbody != null ? $"{o.attachedRigidbody.mass:0} kg kinematic {o.attachedRigidbody.isKinematic}" : "none")}, centre {o.bounds.center}, size {o.bounds.size}");
                    }
                }
                if (moved < 0.15f) failures.Add($"{thing.name} moved {moved:0.00} m");
            }
            Assert.IsEmpty(failures, string.Join("; ", failures));
        }

        /// <summary>
        /// A camera place with a clear line of sight to the prop and her start (no wall or column between): behind her and up, then the
        /// two sides, nearer each time. The first clear one wins; the last try if none is clear.
        /// </summary>
        private static Vector3 ClearView(Vector3 look, Vector3 prop, Vector3 start, Vector3 dir, Vector3 side)
        {
            Vector3 last = look;
            foreach (float dist in new[] { 3.6f, 2.8f, 2.0f })
                foreach (Vector3 from in new[] { -dir + side * 0.45f, -dir - side * 0.45f, side - dir * 0.3f, -side - dir * 0.3f })
                {
                    Vector3 at = look + from.normalized * dist + Vector3.up * (1.2f + dist * 0.35f);
                    last = at;
                    bool clear = true;
                    foreach (Vector3 target in new[] { prop + Vector3.up * 0.2f, start + Vector3.up * 1.2f })
                        foreach (RaycastHit h in Physics.RaycastAll(at, target - at, Vector3.Distance(at, target) - 0.3f, ~0, QueryTriggerInteraction.Ignore))
                            if (Blocks(h.collider) && h.collider.attachedRigidbody == null) clear = false;
                    if (clear) return at;
                }
            return last;
        }

        /// <summary>The folder of the stills (renders, not the repo).</summary>
        private static string StillFolder => System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
            "MEGA/glorified/renders/game/act1_slice/prop_push_2026-12-01");

        /// <summary>One 960 x 540 still from a camera at this point, looking at the target, with the game camera's settings.</summary>
        private static void Still(Vector3 at, Vector3 target, string name)
        {
            var obj = new GameObject("[PushStill]");
            Camera cam = obj.AddComponent<Camera>();
            if (Camera.main != null) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.fieldOfView = 55f;
            obj.transform.SetPositionAndRotation(at, Quaternion.LookRotation(target - at));
            var rt = new RenderTexture(960, 540, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            System.IO.Directory.CreateDirectory(StillFolder);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(StillFolder, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            UnityEngine.Object.Destroy(tex);
            rt.Release();
            UnityEngine.Object.Destroy(obj);
        }

        /// <summary>A collider that stops her walk for good: not her, not a prop she can push.</summary>
        private static bool Blocks(Collider o)
        {
            if (o.CompareTag("Player") || o.GetComponentInParent<TankController>() != null) return false;
            var prop = o.GetComponentInParent<GlorifiedBody.Combat.LockOnTargetable>();
            if (prop != null && prop.IsProp && !prop.IsHeavy) return false;
            return !(o.attachedRigidbody != null && !o.attachedRigidbody.isKinematic);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
