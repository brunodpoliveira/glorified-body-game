#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Destruction;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// A broken prop opens the Act 1 NavMesh (2026-11-26, Act1NavProps): the prop carves its hole while it stands, and the floor opens when it breaks.
    /// Before the fix, 8 of 8 props kept the hole, and a path across a broken table was 6.9 m for 2.5 m. Batch: tools/unity.sh test playmode NavPropTests.
    /// </summary>
    public class NavPropTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            GameManager.Instance.LoadLevel("Act1");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Act1" && GameManager.Instance.IsPlaying, 30f);
            yield return null;
            GameObject.FindGameObjectWithTag("Player").GetComponentInChildren<Health>().SetInvulnerable(true);
            float t0 = Time.realtimeSinceStartup;
            while (!GlorifiedBody.Story.CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 4f) yield return null;
            while (GlorifiedBody.Story.CutscenePlayer.IsPlaying && Time.realtimeSinceStartup - t0 < 15f) { GlorifiedBody.Story.CutscenePlayer.Skip(); yield return null; }
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.5f);
        }

        [UnityTest]
        public IEnumerator ABrokenProp_OpensTheNavMesh_AndAStandingOneBlocksIt()
        {
            Breakable[] props = GlorifiedBody.Spectacle.PropBreakables.Made
                .Where(b => b != null && !b.IsBroken && !(b is GlorifiedBody.Spectacle.PropShatter))
                .Where(b => b.Bounds.size.x * b.Bounds.size.z > 0.4f)
                .OrderByDescending(b => b.Bounds.size.x * b.Bounds.size.z)
                .Take(8).ToArray();
            Assert.Greater(props.Length, 0, "static imported props made breakable");
            int holesBefore = 0, holesAfter = 0, crossings = 0, shortCrossings = 0, tested = 0, skipped = 0;
            foreach (Breakable b in props)
            {
                Vector3 c = b.Bounds.center;
                Vector3 floor = new Vector3(c.x, b.Bounds.min.y + 0.05f, c.z);
                // A grid of points on the footprint, 0.3 m in from its edge. A point where another solid thing stands
                // after the break (a wall, a crate, a body) does not count: it carves its own hole.
                var grid = new System.Collections.Generic.List<Vector3>();
                float ix = Mathf.Max(0f, b.Bounds.extents.x - 0.3f), iz = Mathf.Max(0f, b.Bounds.extents.z - 0.3f);
                for (int gx = 0; gx < 5; gx++)
                    for (int gz = 0; gz < 5; gz++)
                        grid.Add(floor + new Vector3(Mathf.Lerp(-ix, ix, gx / 4f), 0f, Mathf.Lerp(-iz, iz, gz / 4f)));
                bool[] onBefore = grid.Select(p => NavMesh.SamplePosition(p, out _, 0.2f, NavMesh.AllAreas)).ToArray();
                b.Damage(99999f, DamageType.Explosion, c, Vector3.down);
                yield return new WaitForSeconds(1f);
                int solid = LayerMask.GetMask("Default", "Enemy");
                int free = 0, freeBefore = 0, freeAfter = 0;
                for (int i = 0; i < grid.Count; i++)
                {
                    // A box from 0.25 m to 1.25 m over the floor, 0.45 m round the point (the agent's radius and a margin): no floor in it.
                    if (Physics.CheckBox(grid[i] + Vector3.up * 0.75f, new Vector3(0.45f, 0.5f, 0.45f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) continue;
                    free++;
                    if (onBefore[i]) freeBefore++;
                    if (NavMesh.SamplePosition(grid[i], out _, 0.2f, NavMesh.AllAreas)) freeAfter++;
                }
                Debug.Log($"[NavPropTests] {b.Id}: {free} free points of {grid.Count}, on the NavMesh before {freeBefore}, after {freeAfter}");
                if (free < 4) { skipped++; continue; } // against a wall: no free floor to measure (the hot counter of G10)
                tested++;
                bool before = freeBefore > free * 3 / 10;            // true: it did NOT block while it stood (the edges of a model may overhang its box)
                bool after = freeAfter >= free * 4 / 5;              // true: open once it broke
                // Across the footprint: from one side to the other, path length vs the straight line.
                Vector3 side = Mathf.Abs(b.Bounds.size.x) > Mathf.Abs(b.Bounds.size.z) ? Vector3.forward : Vector3.right;
                float half = (side == Vector3.forward ? b.Bounds.extents.z : b.Bounds.extents.x) + 0.6f;
                Vector3 a = floor - side * half, z = floor + side * half;
                bool aOn = NavMesh.SamplePosition(a, out NavMeshHit ha, 0.3f, NavMesh.AllAreas);
                bool zOn = NavMesh.SamplePosition(z, out NavMeshHit hz, 0.3f, NavMesh.AllAreas);
                string across = "n/a";
                if (aOn && zOn)
                {
                    var path = new NavMeshPath();
                    NavMesh.CalculatePath(ha.position, hz.position, NavMesh.AllAreas, path);
                    float len = 0f;
                    for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                    float straight = Vector3.Distance(ha.position, hz.position);
                    across = $"{path.status}, path {len:F2} m vs straight {straight:F2} m";
                    crossings++;
                    if (path.status == NavMeshPathStatus.PathComplete && len < straight * 1.3f) shortCrossings++;
                }
                if (!before) holesBefore++; // a hole while it stood: right
                if (!after)
                {
                    holesAfter++;
                    // What still stands on the footprint (the cause of a hole that stays).
                    Collider[] on = Physics.OverlapBox(new Vector3(c.x, b.Bounds.min.y + 0.3f, c.z), new Vector3(b.Bounds.extents.x, 0.25f, b.Bounds.extents.z), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    Debug.Log($"[NavPropTests] {b.Id} still on its footprint: " + string.Join(", ", on.Where(x => x.gameObject.layer != LayerMask.NameToLayer("Debris")).Select(x => PathOf(x.transform) + " (layer " + LayerMask.LayerToName(x.gameObject.layer) + ")").Take(8)));
                }
                Debug.Log($"[NavPropTests] {b.Id} size {b.Bounds.size} broken {b.IsBroken}: navmesh at footprint before {before}, after {after}; across: {across}");
            }
            Debug.Log($"[NavPropTests] {tested} props tested, {skipped} against a wall: hole before {holesBefore}, hole after {holesAfter}, straight crossings {shortCrossings} of {crossings}");
            Assert.GreaterOrEqual(tested, 5, "enough props with free floor under them");
            Assert.AreEqual(tested, holesBefore, "a standing prop blocks the NavMesh (it carves its hole)");
            Assert.AreEqual(0, holesAfter, "a broken prop leaves no hole");
            Assert.AreEqual(crossings, shortCrossings, "across a broken prop the path goes straight");
        }

        private static string PathOf(Transform t)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (Transform p = t; p != null; p = p.parent) parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < timeoutSeconds) yield return null;
        }
    }
}
#endif
