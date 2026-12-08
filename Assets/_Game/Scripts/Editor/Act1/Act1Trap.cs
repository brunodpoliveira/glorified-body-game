#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Enemy;
using GlorifiedBody.Interaction;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Sweep items 2 and 3 (2026-11-20), DEMO_PLAN §10.5c, in the real level only:
    ///   The fetch quest (CANON): the four statue copies of the art puzzle leave the foyer G5 for four rooms; she carries each back
    ///   to its plinth. The rooms (PROPOSED by the game agent, as CANON allows, on map v3): Modesty in the cold room W16 (CANON: one
    ///   copy there, the trap), Tuccia in the chapel G4, Puritas in the conference room G12, the Veiled Christ in the donor wall G3
    ///   behind a door with an electric lock that needs the fuse (the one chain, CANON round 188).
    ///   The fuse room (PROPOSED: the riser room G16, where the building's power risers run): the fuse past the gap; taking it shuts
    ///   the room's own door (FuseLock); the breaker panel by the door gives the lock power again; she keeps the fuse.
    ///   The cold room trap (CANON): ColdTrap, the sleepers (the patients of the pods and the hybrid of the hatch bay), the vent
    ///   valve, the L40 temperature log (the words of §8, PROPOSED). The door lock is the fire door's lever on the W11 face.
    /// </summary>
    public static class Act1Trap
    {
        public const string FuseId = "fuse", FuseTaken = "g16_fuse_taken", FusePower = "g16_breaker_on";

        /// <summary>The tag of the fuse (round 639, CANON: draft F3). "(by hand)" reads "By hand:", as on every log (2026-11-15).</summary>
        public const string FuseText = "A cartridge fuse from the riser room. Its tag: DOOR LOCK SUPPLY, 2 A. By hand: Don't pull this one while the riser works are on, because it holds the door of this room and the door locks without it. If you have to pull it, switch the lock over to Line 2 at the panel by the door. — Ray, Electrical";

        /// <summary>The fuse item asset (the build and Act1Round639.Patch).</summary>
        public static ItemDefinition Fuse() => ItemAssets.Item(FuseId, "A FUSE", ItemKind.Key, ItemAssets.KeyColour, FuseText, "", GlorifiedBody.Player.DrugType.Nalcon);

        // ── At the plan place (before the rooms below the stair move down) ──

        /// <summary>
        /// Sign_Fuse_Lock from the middle of the wall to the G3 side (T59 phase 4, fault 3): the wall face is 0.15 m from the middle, so at
        /// 0.12 m the sign stood 3 cm inside the wall and only its part over the doorway showed. 0.17 m: 2 cm in front of the face.
        /// </summary>
        public const float FuseSignOff = 0.17f;

        /// <summary>The fuse room G16 and the fuse door of G3 (plan metres: run from Act1Lower, before the move).</summary>
        public static void PlanPhase(Dictionary<string, DemoRoom> lower)
        {
            if (lower.TryGetValue("G3", out DemoRoom g3))
            {
                Door d = g3.Spec.Doors.FirstOrDefault(x => x.To == "G2");
                if (d != null)
                {
                    GameObject door = g3.LockedLeaf(d, FuseId, "power: the lock has no fuse");
                    LockedDoor ld = door.GetComponent<LockedDoor>();
                    ld.openedFlag = "g3_fuse_door_open";
                    RoomKit.Sign(g3.Props, "Sign_Fuse_Lock", "ELECTRIC LOCK. NO FUSE.", door.transform.position + new Vector3(d.Width * 0.5f + 0.55f, 1.6f, 0f) + Vector3.forward * FuseSignOff, Vector3.forward, new Vector2(0.7f, 0.16f), 26);
                }
            }
            if (!lower.TryGetValue("G16", out DemoRoom g16)) return;
            RoomSpec s = g16.Spec;
            Door gd = s.Doors.FirstOrDefault(x => x.To == "G2");
            if (gd == null) return;
            GameObject g16door = g16.LockedLeaf(gd, "g16_lock_power", "power for the lock");
            FuseLock fl = MenuLoopSetup.EnsureComponent<FuseLock>(g16door);
            fl.door = g16door.GetComponent<LockedDoor>();
            fl.fuseItemId = FuseId;
            fl.takenFlag = FuseTaken;
            fl.powerFlag = FusePower;
            float cz = (s.Z0 + s.Z1) * 0.5f;
            // The fuse box on the far (east) wall, past the gap, with the fuse in it.
            Vector3 boxAt = new Vector3(s.X1 - DemoRoom.Wall * 0.5f - 0.1f, 1.3f, cz);
            GameObject fuseBox = RoomKit.Box(g16.Props, "Fuse_Box", boxAt, new Vector3(0.2f, 0.5f, 0.4f));
            fuseBox.GetComponent<Renderer>().sharedMaterial = Act1Art.LitColour("fuse_box_grey", new Color(0.55f, 0.57f, 0.58f), 0.3f);
            RoomKit.Sign(g16.Props, "Sign_Fuse_Box", "DOOR LOCK SUPPLY", boxAt + new Vector3(-0.11f, 0.4f, 0f), Vector3.left, new Vector2(0.5f, 0.12f), 24);
            ItemDefinition fuse = Fuse();
            g16.Item("Fuse", fuse, boxAt + new Vector3(-0.14f, 0f, 0f), new Vector3(0.06f, 0.06f, 0.16f));
            // The breaker panel by the door, on the near side of the gap: it gives the lock power from another line.
            Vector3 panelAt = new Vector3(s.X0 + DemoRoom.Wall * 0.5f + 0.06f, 1.35f, cz + 1.6f);
            FlagSwitch breaker = g16.Switch("Breaker_Panel", panelAt, FusePower, "Throw the breaker of the door lock?", "throw the breaker", "");
            breaker.requiredFlag = FuseTaken;
            breaker.waitingText = "The door lock has power.";
            breaker.sound = GlorifiedBody.Audio.Sfx.BreakerThrow;
            EditorUtility.SetDirty(breaker);
            RoomKit.Sign(g16.Props, "Sign_Breaker", "BREAKERS. DOOR LOCK: LINE 2.", panelAt + new Vector3(0.06f, 0.42f, 0f), Vector3.right, new Vector2(0.7f, 0.14f), 24);
            Act1Art.Changes.Add("G16\tFuse_Box\tthe fuse room (sweep item 3, PROPOSED room): the fuse past the gap, the door shuts when she takes it, the breaker panel by the door");
            Act1Art.Changes.Add("G3\tDoor_G2\tthe electric lock that the fuse opens (sweep item 3, CANON round 188: one chain)");
        }

        // ── In the world (after the art, every room at its place) ──

        public static void Build(GameObject world, Dictionary<string, DemoRoom> all)
        {
            Fetch(all);
            if (all.TryGetValue("W16", out DemoRoom w16)) Trap(w16);
        }

        /// <summary>A free floor point in a room for a copy (its box clear, 0.9 m each side at least; 1 m from the walls, away from the doors), nearest the room's middle of its far half.</summary>
        private static Vector3? FreeSpot(DemoRoom r, float half = 0.45f)
        {
            RoomSpec s = r.Spec;
            Vector3 o = r.Root.transform.position;
            int solid = 1 << LayerMask.NameToLayer("Default");
            Vector3 middle = o + new Vector3((s.X0 + s.X1) * 0.5f, 0f, (s.Z0 + s.Z1) * 0.5f);
            var spots = new List<Vector3>();
            for (float x = s.X0 + 1f; x <= s.X1 - 1f; x += 0.5f)
                for (float z = s.Z0 + 1f; z <= s.Z1 - 1f; z += 0.5f)
                {
                    Vector3 p = o + new Vector3(x, 0f, z);
                    if (s.Doors.Any(d => Vector3.Distance(p, o + r.Mouth(d)) < 2f)) continue;
                    if (Physics.CheckBox(p + Vector3.up * 0.95f, new Vector3(half, 0.9f, half), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) continue;
                    spots.Add(p);
                }
            if (spots.Count == 0) return null;
            // Against a wall (round 295: a copy in the middle of G3 hid the floor behind it from the camera), far from the doors.
            float Wall(Vector3 p) => Mathf.Min(Mathf.Min(p.x - o.x - s.X0, s.X1 - (p.x - o.x)), Mathf.Min(p.z - o.z - s.Z0, s.Z1 - (p.z - o.z)));
            return spots.OrderBy(p => Wall(p)).ThenByDescending(p => s.Doors.Min(d => Vector3.Distance(p, o + r.Mouth(d)))).First();
        }

        /// <summary>The point is in the frame of the camera (16:9, 5 % in from each edge, 1 m to 20 m away).</summary>
        private static bool InFrame(GlorifiedBody.Cameras.FixedCamera fc, Vector3 p)
        {
            Vector3 local = fc.transform.InverseTransformPoint(p);
            if (local.z < 1f || local.z > 20f) return false;
            float tanV = Mathf.Tan(fc.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * 16f / 9f;
            return Mathf.Abs(local.x / local.z) < tanH * 0.95f && Mathf.Abs(local.y / local.z) < tanV * 0.95f;
        }

        private static void Fetch(Dictionary<string, DemoRoom> all)
        {
            if (!all.TryGetValue("G5", out DemoRoom g5)) return;
            Physics.SyncTransforms();
            foreach ((string copy, string room) in new[] { ("Copy_Tuccia", "G4"), ("Copy_Puritas", "G12"), ("Copy_Veiled_Christ", "G3"), ("Copy_Modesty", "W16") })
            {
                Transform t = g5.Props.transform.Find(copy);
                if (t == null || !all.TryGetValue(room, out DemoRoom r)) { Debug.LogWarning($"[Act1Trap] the fetch: no {copy} or no {room}"); continue; }
                Vector3? at;
                BoxCollider box = t.GetComponent<BoxCollider>();
                Vector3 face; // where the statue's face looks: into the room (its middle), on the cart to the cold room's centre
                if (room == "W16")
                {
                    // On the cart of the cold room, in place of the built copy (its figure goes, the cart stays).
                    Transform built = r.Props.transform.Find("Statue_Copy");
                    if (built == null) { Debug.LogWarning("[Act1Trap] W16: no Statue_Copy"); continue; }
                    foreach (Transform p in built.Cast<Transform>().ToList()) if (p.name.StartsWith("Statue_Copy_")) Object.DestroyImmediate(p.gameObject);
                    Transform cart = built.Find("Statue_Cart");
                    if (cart != null && cart.GetComponent<Collider>() == null) cart.gameObject.AddComponent<BoxCollider>(); // the copy stands on it (it fell through and sprang the trap)
                    // The solid of the built statue (Act1Art.Colliders: the box of the cart and the figure, 1.6 m high) filled the place of
                    // the copy: the physics pushed the copy out at the load, off the cart to the floor (sweep 2026-11-20). It now stops under
                    // the cart's top: the cart stays solid, the copy stands on the top.
                    Transform solid = built.Find("Solid");
                    if (solid != null && cart != null)
                    {
                        Bounds top = cart.GetComponent<Renderer>().bounds;
                        BoxCollider sb = solid.GetComponent<BoxCollider>();
                        float floorY = built.position.y;
                        solid.position = new Vector3(top.center.x, (floorY + top.min.y) * 0.5f, top.center.z);
                        solid.rotation = Quaternion.identity;
                        Vector3 ls = solid.lossyScale;
                        sb.center = Vector3.zero;
                        sb.size = new Vector3(top.size.x / ls.x, (top.min.y - floorY) / ls.y, top.size.z / ls.z);
                    }
                    at = cart != null ? new Vector3(cart.position.x, cart.GetComponent<Renderer>().bounds.max.y, cart.position.z) : built.position;
                    face = new Vector3(Act1Details.ColdCentre.x, 0f, Act1Details.ColdCentre.y) - built.position;
                }
                else
                {
                    at = FreeSpot(r, box != null ? Mathf.Max(0.45f, Mathf.Max(box.size.x, box.size.z) * 0.5f + 0.1f) : 0.45f); // the Veiled Christ's box is 1.3 m long
                    face = r.Root.transform.position + new Vector3((r.Spec.X0 + r.Spec.X1) * 0.5f, 0f, (r.Spec.Z0 + r.Spec.Z1) * 0.5f) - (at ?? Vector3.zero);
                }
                if (at == null) { Debug.LogWarning($"[Act1Trap] the fetch: no free floor in {room} for {copy}"); continue; }
                t.SetParent(r.Props.transform, true);
                t.position = at.Value + Vector3.up * 0.9f; // the copy's root is 0.9 m over its foot (DemoPublic.StatueCopy)
                // Round 372: the face of the statue to the nearest camera of the room that has the copy in its frame (the cameras of floor 1
                // stand before the fetch; W16 gets its ring later, so its copy faces the machine). With none, the room's middle.
                Vector3 chest = at.Value + Vector3.up * 1.2f;
                GlorifiedBody.Cameras.FixedCamera seer = room == "W16" ? null : r.Root.GetComponentsInChildren<GlorifiedBody.Cameras.FixedCamera>(true)
                    .Where(fc => InFrame(fc, chest)).OrderBy(fc => Vector3.Distance(fc.transform.position, chest)).FirstOrDefault();
                if (seer != null) face = seer.transform.position - at.Value;
                face.y = 0f;
                if (face.sqrMagnitude > 0.01f) t.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
                // Its collider up to the chest only: the camera's line to her head (1.6 m) passes over it (the coverage rule). Its footprint stays.
                if (box != null) { box.center = new Vector3(0f, -0.35f, 0f); box.size = new Vector3(box.size.x, 1.1f, box.size.z); }
                Act1Art.Changes.Add($"{room}\t{copy}\tthe statue copy waits here for the fetch quest (sweep item 3; the room PROPOSED{(room == "W16" ? ", CANON for W16" : "")})");
            }
        }

        // ── The cold room ──

        private static void Trap(DemoRoom r)
        {
            RoomSpec s = r.Spec;
            Transform machine = r.Props.transform.Find("Cryo_Machine");
            var holder = new GameObject("Cold_Trap");
            holder.transform.SetParent(r.Story.transform, false);
            holder.transform.position = machine != null ? machine.position + Vector3.up * 2f : new Vector3(Act1Details.ColdCentre.x, 2f, Act1Details.ColdCentre.y);
            ColdTrap trap = holder.AddComponent<ColdTrap>();
            trap.copy = r.Props.transform.Find("Copy_Modesty");
            // The blast in the doorway to W11: a wall of cold she cannot pass, the mist in it.
            Door d = s.Doors.FirstOrDefault(x => x.To == "W11");
            if (d != null)
            {
                Vector3 mouth = r.Root.transform.position + r.Mouth(d) - DemoRoom.Outward(d.Side) * 0.45f;
                bool alongX = d.Side == 'N' || d.Side == 'S';
                var blast = new GameObject("Cold_Blast");
                blast.transform.SetParent(holder.transform, false);
                blast.transform.position = mouth + Vector3.up * 1.2f;
                BoxCollider wall = blast.AddComponent<BoxCollider>();
                wall.size = alongX ? new Vector3(d.Width + 0.2f, 2.4f, 0.3f) : new Vector3(0.3f, 2.4f, d.Width + 0.2f);
                ParticleSystem mist = Mist(blast, alongX ? new Vector3(d.Width, 0.2f, 0.3f) : new Vector3(0.3f, 0.2f, d.Width));
                trap.blast = blast;
                blast.SetActive(false); // off until the trap springs (the walk mode turns the trap off: a live blast walled the door, round 295 walk)
                trap.vents = new[] { mist };
            }
            // The sleepers: each posed patient gets an awake double, off until the trap wakes it.
            var sleepers = new List<Sleeper>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Characters/Prefabs/patient.prefab");
            Vector3 centre = new Vector3(Act1Details.ColdCentre.x, 0f, Act1Details.ColdCentre.y);
            foreach (Transform posed in r.Props.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Patient_")).ToList())
            {
                if (prefab == null) break;
                Vector3 foot = new Vector3(posed.position.x, 0f, posed.position.z);
                Vector3 inward = (centre - foot); inward.y = 0f; inward.Normalize();
                Vector3 stand = foot + inward * 1.1f;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = "Sleeper_" + posed.name;
                go.transform.SetParent(r.Story.transform, false);
                go.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(inward));
                Sleeper sl = Arm(go, 20f, 0.9f, 0.3f, "", 6f, 1.3f);
                sl.asleepLook = posed.gameObject;
                go.SetActive(false);
                sleepers.Add(sl);
            }
            trap.sleepers = sleepers.ToArray();
            Transform hybrid = r.Props.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Cryo_Hybrid");
            if (hybrid != null)
            {
                Object.DestroyImmediate(hybrid.GetComponent<CapsuleCollider>());
                Bounds b = Act1Audit.Bounds(hybrid.gameObject);
                Sleeper h = Arm(hybrid.gameObject, 180f, b.size.y, Mathf.Min(0.45f, Mathf.Min(b.size.x, b.size.z) * 0.5f), "cryo_hybrid", 14f, 1.7f);
                h.speed = 2.2f;
                h.strikeSeconds = 1.2f;
                trap.hybrid = h;
            }
            // The vent valve: the wheel turns the blast off.
            Transform valve = r.Props.transform.Find("Vent_Valve");
            if (valve != null)
            {
                Transform wheel = valve.Find("Vent_Valve_Wheel");
                Vector3 at = wheel != null ? wheel.position : valve.position + Vector3.up * 1.15f;
                GameObject point = RoomKit.Box(r.Props, "Vent_Valve_Handle", at, new Vector3(0.3f, 0.3f, 0.3f));
                point.GetComponent<Renderer>().enabled = false;
                FlagSwitch sw = MenuLoopSetup.EnsureComponent<FlagSwitch>(point);
                sw.flag = ColdTrap.ValveFlag;
                sw.question = "Close the coolant vent?";
                sw.hint = "turn the valve";
                sw.requiredFlag = ColdTrap.TrapFlag;
                sw.waitingText = "The valve is shut.";
                sw.sound = GlorifiedBody.Audio.Sfx.ValveTurn;
                sw.point = point.transform;
                sw.range = 1.6f;
                EditorUtility.SetDirty(sw);
            }
            // The log of temperatures L40 (§8, PROPOSED words): on the clipboard by the freezers (Temperature_Log).
            Transform log = r.Props.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Temperature_Log");
            Vector3 logAt = log != null ? log.position : new Vector3(s.X1 - 1f, 1.4f, s.Z1 - 1f);
            Vector3 face = (centre + Vector3.up * logAt.y - logAt); face.y = 0f; face.Normalize();
            r.Item("L40_Temperature_Log", DemoItems.Log("l40_temperature_log", "THE LOG OF TEMPERATURES", DemoPlan.Log("L40",
                "COLD ROOM. TEMPERATURE LOG. READ EVERY 4 HOURS. INITIAL EACH LINE.")), logAt + face * 0.04f, new Vector3(0.24f, 0.32f, 0.04f));
            EditorUtility.SetDirty(trap);
            Act1Art.Changes.Add($"W16\tCold_Trap\tthe trap (sweep item 2): the blast at the door, the temperature alarm, {sleepers.Count} sleepers and the hybrid (Sleeper), the vent valve, L40");
            Debug.Log($"[Act1Trap] W16: the trap with {sleepers.Count} sleepers, the hybrid {(trap.hybrid != null ? "armed" : "MISSING")}, the copy {(trap.copy != null ? trap.copy.position.ToString() : "MISSING")}");
        }

        /// <summary>A body that fights: a capsule, the Enemy layer and tag, Health (it stays when it dies), the lock-on, the morale rank, the brain.</summary>
        private static Sleeper Arm(GameObject go, float hp, float height, float radius, string barkGroup, float damage, float reach)
        {
            int enemy = LayerMask.NameToLayer("Enemy");
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = enemy;
            go.tag = "Enemy";
            CapsuleCollider cap = go.AddComponent<CapsuleCollider>();
            cap.center = Vector3.up * height * 0.5f;
            cap.height = height;
            cap.radius = radius;
            NavMeshAgent agent = go.AddComponent<NavMeshAgent>();
            agent.radius = radius;
            agent.height = height;
            agent.angularSpeed = 360f;
            agent.acceleration = 8f;
            GlorifiedBody.Core.Health health = go.AddComponent<GlorifiedBody.Core.Health>();
            var so = new SerializedObject(health);
            SerializedProperty max = so.FindProperty("maxHealth");
            if (max != null) max.floatValue = hp;
            SerializedProperty cur = so.FindProperty("currentHealth");
            if (cur != null) cur.floatValue = hp;
            SerializedProperty destroy = so.FindProperty("destroyOnDeath");
            if (destroy != null) destroy.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            go.AddComponent<GlorifiedBody.Combat.LockOnTargetable>();
            EnemyMorale morale = go.AddComponent<EnemyMorale>();
            var mo = new SerializedObject(morale);
            SerializedProperty rank = mo.FindProperty("rank");
            if (rank != null) rank.enumValueIndex = barkGroup == "" ? (int)EnemyMorale.Rank.UnarmedCivilian : (int)EnemyMorale.Rank.Heavy;
            mo.ApplyModifiedPropertiesWithoutUndo();
            Sleeper sl = go.AddComponent<Sleeper>();
            sl.barkGroup = barkGroup;
            sl.damage = damage;
            sl.reach = reach;
            Animator an = go.GetComponentInChildren<Animator>();
            if (an != null) an.applyRootMotion = false;
            return sl;
        }

        private static ParticleSystem Mist(GameObject host, Vector3 box)
        {
            var go = new GameObject("Blast_Mist");
            go.transform.SetParent(host.transform, false);
            go.transform.localPosition = Vector3.down * 1.1f;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 1.6f;
            main.startSpeed = 2.5f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startColor = new Color(0.85f, 0.92f, 1f, 0.5f);
            main.maxParticles = 400;
            var em = ps.emission;
            em.rateOverTime = 120f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.8f);
            ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = Act1Art.LitColour("cold_mist", new Color(0.9f, 0.95f, 1f, 1f), 0.1f);
            return ps;
        }
    }
}
#endif
