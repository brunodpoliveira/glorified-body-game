#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlorifiedBody.Cameras;
using GlorifiedBody.Enemy;
using GlorifiedBody.Rooms;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The NavMesh proof of round 778 (Bruno, 2026-12-18: "Dont forget the navibvagtion mesh on the new roons"). It reads the SAVED
    /// Act1 scene and its saved NavMesh, and changes nothing:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Wing.NavProof
    /// 1. The floor: a grid of 0.5 m over each new or changed room. A point with no solid within 0.7 m is free floor (the agent is
    ///    0.5 m). A free point must have the NavMesh within 0.3 m, and a path from the room's first doorway must reach it.
    /// 2. The doors: a path from 1.2 m inside to 1.2 m outside each doorway of those rooms.
    /// 3. The lifts and the fire stair: their arrival points are on the mesh of their room (a ride is a fade, there is no link).
    /// 4. The figures: a path from each spawn marker of the new rooms to the middle of every room of its part of the level.
    /// A doorway or a lift car behind a door that is shut in the saved scene reads "shut": its leaf carves. Pass 2 turns those
    /// leaves off and adds the saved NavMesh data again (no carve): a way through then proves that the leaf is not in the bake.
    /// A patch of mesh that no path reaches is a fault, in the open or inside a solid.
    /// It writes nav_proof.tsv and nav_proof.json (the triangles, for tools/act1_wing_nav_plan.py) to runs/stills/wing/.
    /// </summary>
    public static partial class Act1Wing
    {
        private static readonly string[] NavRooms =
        {
            "P0", "P1", "P2", "P3", "P4", "P5", "W16", "W17", "G25", "G24", "G13b", "E1", "E5", "G12", "E2", "E3", "E4", "T2b", "U0",
        };

        /// <summary>The parts of the level with no NavMesh way between them (the lifts and the fire stair are fades).</summary>
        private static readonly string[][] NavParts =
        {
            new[] { "P0", "P1", "P2", "P3", "P4", "P5", "W16", "G24", "G13b", "G5" },
            new[] { "E1", "E5", "G12", "E2", "E3", "E4" },
            new[] { "T2b" },
        };

        private const float NavGrid = 0.5f, NavClear = 0.7f, NavNear = 0.3f;

        [System.Serializable]
        private sealed class NavDump
        {
            public float[] vertices;
            public int[] triangles;
            public List<NavRoom> rooms = new List<NavRoom>();
            public List<NavMark> marks = new List<NavMark>();
        }

        [System.Serializable]
        private sealed class NavRoom { public string id; public float x0, z0, x1, z1, y; }

        [System.Serializable]
        private sealed class NavMark { public string kind, name; public float x, y, z, sx, sz; }

        public static void NavProof()
        {
            Scene scene = EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            GameObject world = GameObject.Find("[World]");
            if (world == null) { Debug.LogError("[Act1Wing] NavProof: no [World]"); return; }
            Physics.SyncTransforms();
            var rows = new List<string> { "check\troom\tname\tresult\tnumbers\tnote" };
            var dump = new NavDump();
            int faults = 0;
            // What a shut door cuts in the saved state: pass 2 tests it again with the leaves off.
            var later = new List<(string check, string room, string name, Vector3 a, Vector3 b)>();
            Dictionary<string, Room> rooms = world.GetComponentsInChildren<Room>(true).GroupBy(r => r.id).ToDictionary(g => g.Key, g => g.First());

            // 1. The floor of each room.
            foreach (string id in NavRooms)
            {
                if (!rooms.TryGetValue(id, out Room room)) { rows.Add($"floor\t{id}\t-\tFAULT\t-\tno such room"); faults++; continue; }
                Vector3 o = room.transform.position;
                dump.rooms.Add(new NavRoom { id = id, x0 = o.x + room.rect.x, z0 = o.z + room.rect.y, x1 = o.x + room.rect.z, z1 = o.z + room.rect.w, y = o.y });
                bool anchored = Anchor(room, out Vector3 anchor);
                int free = 0, meshed = 0, joined = 0;
                var holes = new List<Vector3>();
                var islands = new List<Vector3>();
                var shut = new List<Vector3>();
                var slivers = new List<string>();
                // A room under 2.4 m wide (the wing door room) has no point 0.7 m from every wall: the agent radius is the clearance there.
                float clear = Mathf.Min(room.rect.z - room.rect.x, room.rect.w - room.rect.y) < 2.4f ? 0.5f : NavClear;
                for (float x = o.x + room.rect.x + NavGrid * 0.5f; x < o.x + room.rect.z; x += NavGrid)
                    for (float z = o.z + room.rect.y + NavGrid * 0.5f; z < o.z + room.rect.w; z += NavGrid)
                    {
                        var p = new Vector3(x, o.y, z);
                        // The rectangle of a room with an L shape (W17) holds ground with no floor: only a point over a floor counts.
                        if (!Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        bool isFree = FreeFloor(p, clear);
                        bool on = NavMesh.SamplePosition(p, out NavMeshHit hit, isFree ? NavNear : 0.12f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - p.y) < 0.6f;
                        if (isFree) free++;
                        if (!on) { if (isFree) holes.Add(p); continue; }
                        if (isFree) meshed++;
                        if (anchored && Complete(anchor, hit.position, out _)) { if (isFree) joined++; }
                        else if (BehindAShutLeaf(p, 2.2f)) { shut.Add(p); if (isFree) joined++; }
                        else if (!isFree && ByACarve(p, 2.0f, out string carver)) slivers.Add(carver); // a sliver between a carve and a wall
                        else islands.Add(p); // a patch that no path reaches: in the open, or inside a solid (a point that is not free)
                    }
                bool ok = free > 0 && holes.Count == 0 && islands.Count == 0;
                if (!ok) faults++;
                string note = (holes.Count > 0 ? "no mesh at " + Points(holes) : "") + (islands.Count > 0 ? " a patch that no path reaches at " + Points(islands) : "")
                              + (slivers.Count > 0 ? $" {slivers.Count} points beside a wall are cut off by the carve of {string.Join(", ", slivers.Distinct())} (they join when it goes)" : "")
                              + (shut.Count > 0 ? $" {shut.Count} points behind a shut door that carves (pass 2 opens it)" : "") + (anchored ? "" : " NO ANCHOR");
                rows.Add($"floor\t{id}\t{room.title}\t{(ok ? "ok" : "FAULT")}\tfree {free}, with mesh {meshed}, joined {joined}\t{note.Trim()}");
                foreach (Vector3 h in holes) dump.marks.Add(new NavMark { kind = "hole", name = id, x = h.x, y = h.y, z = h.z });
                foreach (Vector3 h in islands) dump.marks.Add(new NavMark { kind = "island", name = id, x = h.x, y = h.y, z = h.z });
                foreach (Vector3 h in shut) later.Add(("floor behind a door", id, $"({h.x:0.0}, {h.z:0.0})", h, anchor));

                // 2. Its doorways.
                foreach (Room.Exit e in room.exits)
                {
                    Vector3 mouth = o + e.mouth, inside = mouth - e.outward * 1.2f, outside = mouth + e.outward * 1.2f;
                    bool a = NavMesh.SamplePosition(inside, out NavMeshHit ha, 1.0f, NavMesh.AllAreas), b = NavMesh.SamplePosition(outside, out NavMeshHit hb, 1.0f, NavMesh.AllAreas);
                    float length = 0f;
                    bool through = a && b && Complete(ha.position, hb.position, out length);
                    // A way round is no way through: the path across a doorway is about 2.4 m.
                    bool direct = through && length < 6f;
                    bool leaf = !direct && a && b && BehindAShutLeaf(mouth, 1.6f);
                    if (!direct && !leaf) faults++;
                    if (leaf) later.Add(("door", id, "to " + e.to, ha.position, hb.position));
                    rows.Add($"door\t{id}\tto {e.to}\t{(direct ? "ok" : leaf ? "shut" : "FAULT")}\t{(through ? length.ToString("0.0") + " m" : "no path")}\t{(a ? "" : "no mesh inside ")}{(b ? "" : "no mesh outside")}{(leaf ? "its leaf is shut in the saved scene and carves (pass 2 opens it)" : "")}");
                    dump.marks.Add(new NavMark { kind = direct ? "door" : leaf ? "door_shut" : "door_fault", name = id + ">" + e.to, x = mouth.x, y = mouth.y, z = mouth.z });
                }
            }

            // 3. The arrival points of the lifts and the fire stair.
            foreach (string name in new[] { T1CarPoint, T1TopPoint, T2CarPoint, T2TopPoint, StairTopPoint, StairRecordsPoint })
            {
                Transform t = world.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
                if (t == null) { rows.Add($"ride\t-\t{name}\tFAULT\t-\tno such point"); faults++; continue; }
                Room room = t.GetComponentInParent<Room>(true);
                bool on = NavMesh.SamplePosition(t.position, out NavMeshHit hit, 0.6f, NavMesh.AllAreas);
                float length = 0f;
                Vector3 anchor = Vector3.zero;
                bool joined = on && room != null && Anchor(room, out anchor) && Complete(hit.position, anchor, out length);
                bool leaf = !joined && on && BehindAShutLeaf(t.position, 2.2f);
                if (!joined && !leaf) faults++;
                if (leaf) later.Add(("ride", room != null ? room.id : "-", name, hit.position, anchor));
                rows.Add($"ride\t{(room != null ? room.id : "-")}\t{name}\t{(joined ? "ok" : leaf ? "shut" : "FAULT")}\t{(joined ? length.ToString("0.0") + " m to the doorway" : on ? "on the mesh, no path" : "not on the mesh")}\ta fade (LiftRide), no NavMesh link{(leaf ? "; the car door is shut in the saved scene and carves (pass 2 opens it)" : "")}");
                dump.marks.Add(new NavMark { kind = "ride", name = name, x = t.position.x, y = t.position.y, z = t.position.z });
            }

            // 4. The figures of the new rooms and of the new groups.
            foreach (EnemySpawn spawn in world.GetComponentsInChildren<EnemySpawn>(true))
            {
                Room room = spawn.GetComponentInParent<Room>(true);
                if (room == null) continue;
                string path = PathOf(spawn.transform);
                bool mine = NavRooms.Contains(room.id) && room.id != "G24" && room.id != "G13b" && room.id != "W17" && room.id != "G25" && room.id != "U0"
                            || path.Contains("G13b_Key_Team") || path.Contains("E2_Key_Guards") || path.Contains("Wing_Team") || path.Contains(DoorMenName);
                if (!mine) continue;
                string[] part = NavParts.FirstOrDefault(p => p.Contains(room.id));
                Vector3 at = spawn.transform.position;
                dump.marks.Add(new NavMark { kind = "spawn", name = spawn.name + " (" + spawn.kind + ")", x = at.x, y = at.y, z = at.z });
                if (part == null) { rows.Add($"figure\t{room.id}\t{spawn.name}\t-\t{spawn.kind}\tno part"); continue; }
                if (!NavMesh.SamplePosition(at, out NavMeshHit from, 2.0f, NavMesh.AllAreas))
                {
                    faults++;
                    rows.Add($"figure\t{room.id}\t{spawn.name}\tFAULT\t{spawn.kind}\tno mesh within 2 m of the marker");
                    continue;
                }
                var reached = new List<string>();
                var missed = new List<string>();
                foreach (string other in part)
                {
                    if (!rooms.TryGetValue(other, out Room goal) || !Anchor(goal, out Vector3 to)) { missed.Add(other + " (no anchor)"); continue; }
                    if (Complete(from.position, to, out float len)) reached.Add($"{other} {len:0} m"); else missed.Add(other);
                }
                if (missed.Count > 0) faults++;
                rows.Add($"figure\t{room.id}\t{spawn.name}\t{(missed.Count == 0 ? "ok" : "FAULT")}\t{spawn.kind}, the marker {Vector3.Distance(at, from.position):0.00} m from the mesh\treaches {string.Join(", ", reached)}{(missed.Count > 0 ? "; NOT " + string.Join(", ", missed) : "")}");
            }

            // 4b. The first fireteam at the sector C door (a PostReturn: no new marker, the living men of G2 move to these spots),
            // and the two mouths of the tunnel (fixed things: they do not walk, so they have no path to prove).
            foreach (GlorifiedBody.Story.DoorPost post in world.GetComponentsInChildren<GlorifiedBody.Story.DoorPost>(true))
            {
                if (post.name != DoorHoldName || post.post == null) continue;
                // The cameras outside the post that draw it: none has a line to a man at a spot, so the men come at the release
                // when she stands in the security office (DoorPost.Unseen).
                FixedCamera[] outside = world.GetComponentsInChildren<FixedCamera>(true).Where(c =>
                {
                    Room of = c.GetComponentInParent<Room>(true);
                    return of != null && of != post.post && (c.sees != null && c.sees.Length > 0 ? c.sees.Contains(post.post.id) : of.neighbours.Contains(post.post.id));
                }).ToArray();
                System.Func<Vector3, List<string>> seenBy = feet => outside.Where(c => GlorifiedBody.Story.DoorPost.InView(c.transform.position, c.transform.rotation, c.fieldOfView, 16f / 9f, feet)).Select(c => c.name).ToList();
                var free = new StringBuilder("x\tz\tto the door (m)\n");
                Room.Exit south = post.post.exits.FirstOrDefault(e => e.to == "U0");
                Vector3 door = south.to == "U0" ? post.post.transform.position + south.mouth : post.post.Centre;
                Vector3 o5 = post.post.transform.position;
                for (float x = o5.x + post.post.rect.x + 0.25f; x < o5.x + post.post.rect.z; x += 0.5f)
                    for (float z = o5.z + post.post.rect.y + 0.25f; z < o5.z + post.post.rect.w; z += 0.5f)
                    {
                        var p = new Vector3(x, o5.y, z);
                        if (Flat(p, door) > 8f || !FreeFloor(p, 0.6f) || !NavMesh.SamplePosition(p, out NavMeshHit on, 0.15f, NavMesh.AllAreas) || Mathf.Abs(on.position.y - p.y) > 0.3f) continue;
                        if (seenBy(p).Count == 0) free.Append($"{x:0.00}\t{z:0.00}\t{Flat(p, door):0.0}\n");
                    }
                string spotFolder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "runs", "stills", "wing");
                Directory.CreateDirectory(spotFolder);
                File.WriteAllText(Path.Combine(spotFolder, "door_spots.tsv"), free.ToString());
                for (int i = 0; i < post.spots.Length; i++)
                {
                    List<string> by = seenBy(post.spots[i]);
                    if (by.Count > 0) faults++;
                    rows.Add($"sight\t{post.post.id}\t{post.name}: spot {i} ({post.spots[i].x:0.0}, {post.spots[i].z:0.0})\t{(by.Count == 0 ? "ok" : "FAULT")}\t{outside.Length} cameras outside {post.post.id} draw it, {by.Count} have a line to a man at the spot\t{string.Join(", ", by)}");
                }
                string[] goals = { post.post.id, "G2", "G9", "G13b" };
                for (int i = 0; i < post.spots.Length; i++)
                {
                    Vector3 at = post.spots[i];
                    string who = i < post.names.Length ? post.names[i] : "spot " + i;
                    bool there = post.figures != null && i < post.names.Length && post.figures.Find(post.names[i]) != null;
                    dump.marks.Add(new NavMark { kind = "spawn", name = who + " (the post spot)", x = at.x, y = at.y, z = at.z });
                    bool clear = FreeFloor(at, 0.5f);
                    if (!NavMesh.SamplePosition(at, out NavMeshHit from, 0.5f, NavMesh.AllAreas))
                    {
                        faults++;
                        rows.Add($"figure\t{post.post.id}\t{post.name}: {who}\tFAULT\tthe post spot ({at.x:0.0}, {at.z:0.0})\tno mesh within 0.5 m of the spot");
                        continue;
                    }
                    var reached = new List<string>();
                    var missed = new List<string>();
                    foreach (string other in goals)
                    {
                        if (!rooms.TryGetValue(other, out Room goal)) goal = world.GetComponentsInChildren<Room>(true).FirstOrDefault(r => r.id == other);
                        if (goal == null || !Anchor(goal, out Vector3 to)) { missed.Add(other + " (no anchor)"); continue; }
                        if (Complete(from.position, to, out float len)) reached.Add($"{other} {len:0} m"); else missed.Add(other);
                    }
                    bool ok = missed.Count == 0 && clear && there;
                    if (!ok) faults++;
                    rows.Add($"figure\t{post.post.id}\t{post.name}: {who}\t{(ok ? "ok" : "FAULT")}\tthe post spot ({at.x:0.0}, {at.z:0.0}), {Vector3.Distance(at, from.position):0.00} m from the mesh{(clear ? "" : ", NOT CLEAR of a solid")}{(there ? "" : ", NO FIGURE of this name in G2")}\treaches {string.Join(", ", reached)}{(missed.Count > 0 ? "; NOT " + string.Join(", ", missed) : "")}");
                }
            }
            foreach (GlorifiedBody.Boss.TunnelGrabbers grabbers in world.GetComponentsInChildren<GlorifiedBody.Boss.TunnelGrabbers>(true))
                foreach (Transform mouth in grabbers.mouths)
                {
                    if (mouth == null) { faults++; rows.Add($"grabber\t{grabbers.roomId}\t-\tFAULT\ta mouth is missing\t"); continue; }
                    // The floor she walks, at the height of the room: how far the mouth is from it.
                    Vector3 feet = new Vector3(mouth.position.x, rooms.TryGetValue(grabbers.roomId, out Room u0) ? u0.transform.position.y : mouth.position.y, mouth.position.z);
                    bool near = NavMesh.SamplePosition(feet, out NavMeshHit floor, grabbers.range, NavMesh.AllAreas);
                    float gap = near ? Flat(floor.position, mouth.position) : -1f;
                    if (!near) faults++;
                    rows.Add($"grabber\t{grabbers.roomId}\t{mouth.name}\t{(near ? "ok" : "FAULT")}\ta fixed mouth in a wall, {(near ? gap.ToString("0.0") + " m" : "no")} walk floor in its range of {grabbers.range:0.#} m\tit does not walk: no NavMesh agent, no path to prove");
                    dump.marks.Add(new NavMark { kind = "spawn", name = mouth.name + " (a fixed mouth)", x = mouth.position.x, y = mouth.position.y, z = mouth.position.z });
                }

            // The things that carve in those rooms (for the picture), and the mover rule on the whole level.
            foreach (NavMeshObstacle obstacle in world.GetComponentsInChildren<NavMeshObstacle>(true))
            {
                Room room = obstacle.GetComponentInParent<Room>(true);
                if (room == null || !NavRooms.Contains(room.id) || !obstacle.carving) continue;
                if (!NavMovers.SolidBounds(obstacle.gameObject, out Bounds b)) continue;
                dump.marks.Add(new NavMark { kind = NavMovers.Moves(obstacle.gameObject) ? "mover_carves" : "carves", name = obstacle.name, x = b.center.x, y = b.min.y, z = b.center.z, sx = b.size.x, sz = b.size.z });
            }
            GameObject navRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<Unity.AI.Navigation.NavMeshSurface>() != null);
            if (navRoot != null)
            {
                List<string> moverFaults = NavMovers.Faults(navRoot);
                foreach (string f in moverFaults) rows.Add($"mover\t-\t-\tFAULT\t-\t{f}");
                faults += moverFaults.Count;
                List<GameObject> movers = NavMovers.Movers(navRoot);
                foreach (string id in NavRooms)
                {
                    if (!rooms.TryGetValue(id, out Room room)) continue;
                    List<GameObject> here = movers.Where(m => m.transform.IsChildOf(room.transform)).ToList();
                    if (here.Count == 0) continue;
                    int small = here.Count(NavMovers.Small);
                    string big = string.Join(", ", here.Where(m => !NavMovers.Small(m)).Select(m => m.name));
                    rows.Add($"mover\t{id}\t-\tok\t{here.Count} movers: {small} small (steer, no carve), {here.Count - small} big (carve)\t{big}");
                    foreach (GameObject m in here.Where(NavMovers.Small))
                        if (NavMovers.SolidBounds(m, out Bounds b)) dump.marks.Add(new NavMark { kind = "mover_small", name = m.name, x = b.center.x, y = b.min.y, z = b.center.z, sx = b.size.x, sz = b.size.z });
                }
                rows.Add($"mover\t-\tthe whole level\t{(moverFaults.Count == 0 ? "ok" : "FAULT")}\t{movers.Count} movers, {moverFaults.Count} faults (NavMovers.Faults)\t");
            }

            NavMeshTriangulation tri = NavMesh.CalculateTriangulation();

            // Pass 2: the doors open. Every carving obstacle near a tested door goes off and the saved NavMesh data goes in again,
            // so the mesh is the bake with no carve. A way through now proves that the leaf is not in the bake.
            if (later.Count > 0 && navRoot != null)
            {
                foreach (NavMeshObstacle obstacle in world.GetComponentsInChildren<NavMeshObstacle>(true))
                    if (obstacle.carving && later.Any(l => Flat(obstacle.transform.position, l.a) < 3.5f || Flat(obstacle.transform.position, l.b) < 3.5f)) obstacle.gameObject.SetActive(false);
                var surface = navRoot.GetComponent<Unity.AI.Navigation.NavMeshSurface>();
                surface.RemoveData();
                surface.AddData();
                foreach ((string check, string room, string name, Vector3 a, Vector3 b) in later.GroupBy(l => (l.check, l.room, l.check == "floor behind a door" ? "" : l.name)).Select(g => g.First()))
                {
                    bool okA = NavMesh.SamplePosition(a, out NavMeshHit ha, 1.0f, NavMesh.AllAreas), okB = NavMesh.SamplePosition(b, out NavMeshHit hb, 1.0f, NavMesh.AllAreas);
                    float length = 0f;
                    bool through = okA && okB && Complete(ha.position, hb.position, out length);
                    if (!through) faults++;
                    rows.Add($"open\t{room}\t{check}: {name}\t{(through ? "ok" : "FAULT")}\t{(through ? length.ToString("0.0") + " m" : "no path")}\tthe leaves off, the saved NavMesh data with no carve");
                }
            }
            dump.vertices = tri.vertices.SelectMany(v => new[] { v.x, v.y, v.z }).ToArray();
            dump.triangles = tri.indices;
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "runs", "stills", "wing");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "nav_proof.tsv"), string.Join("\n", rows) + "\n");
            File.WriteAllText(Path.Combine(folder, "nav_proof.json"), JsonUtility.ToJson(dump));
            foreach (string row in rows.Where(r => r.Contains("\tFAULT\t"))) Debug.Log("[Act1Wing] NavProof " + row.Replace('\t', ' '));
            Debug.Log($"[Act1Wing] NavProof: {rows.Count - 1} rows, {faults} faults, {tri.indices.Length / 3} triangles; nav_proof.tsv and nav_proof.json in {folder}");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        /// <summary>No solid within NavClear of the point, from 0.1 m over the floor to 2.3 m (the floor itself is under the capsule).</summary>
        private static bool FreeFloor(Vector3 p, float clear) =>
            !Physics.CheckCapsule(p + Vector3.up * (clear + 0.1f), p + Vector3.up * (2.3f - clear), clear, ~0, QueryTriggerInteraction.Ignore);

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        /// <summary>A carving obstacle that is no door leaf, on within the distance: its name.</summary>
        private static bool ByACarve(Vector3 p, float within, out string name)
        {
            name = "";
            foreach (NavMeshObstacle o in Object.FindObjectsByType<NavMeshObstacle>(FindObjectsSortMode.None))
            {
                if (!o.carving || !o.isActiveAndEnabled || Flat(o.transform.position, p) > within || Mathf.Abs(o.transform.position.y - p.y) > 3f) continue;
                name = o.name;
                return true;
            }
            return false;
        }

        /// <summary>A carving obstacle that is a door leaf (its name or its parents' names say door, leaf or gate), on within the distance.</summary>
        private static bool BehindAShutLeaf(Vector3 p, float within)
        {
            foreach (NavMeshObstacle o in Object.FindObjectsByType<NavMeshObstacle>(FindObjectsSortMode.None))
            {
                if (!o.carving || !o.isActiveAndEnabled || Flat(o.transform.position, p) > within || Mathf.Abs(o.transform.position.y - p.y) > 3f) continue;
                string path = PathOf(o.transform);
                if (path.Contains("Door") || path.Contains("Leaf") || path.Contains("Gate")) return true;
            }
            return false;
        }

        /// <summary>The mesh point 1.2 m inside the first doorway of the room (its middle, for a room with no doorway).</summary>
        private static bool Anchor(Room room, out Vector3 anchor)
        {
            Vector3 o = room.transform.position;
            foreach (Room.Exit e in room.exits)
                if (NavMesh.SamplePosition(o + e.mouth - e.outward * 1.2f, out NavMeshHit hit, 1.0f, NavMesh.AllAreas)) { anchor = hit.position; return true; }
            bool found = NavMesh.SamplePosition(room.Centre, out NavMeshHit mid, 2.0f, NavMesh.AllAreas);
            anchor = mid.position;
            return found;
        }

        private static bool Complete(Vector3 a, Vector3 b, out float length)
        {
            var path = new NavMeshPath();
            length = 0f;
            if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return true;
        }

        private static string Points(List<Vector3> points)
        {
            var text = new StringBuilder();
            foreach (Vector3 p in points.Take(6)) text.Append($"({p.x:0.0}, {p.z:0.0}) ");
            if (points.Count > 6) text.Append($"and {points.Count - 6} more");
            return text.ToString().Trim();
        }
    }
}
#endif
