#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Enemy;
using GlorifiedBody.Rooms;
using GlorifiedBody.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// Round 732 (Bruno, 2026-12-13, CANON: the enemy ladder of act 1; the triggers PROPOSED by the review chat):
    /// - Beat 14 in W9: the PA call 1B (game/lines/T5_pa.md, call 1B) after Marta's beat (or her fate), or when she first comes into W11. Its
    ///   flag (ResponseTeam.Call1BFlag) sends the guards to their posts and makes them lethal (their death screen is not "back to bed").
    /// - W9 (item 1): a new fireteam of four rifles, no names, comes up the stairs W12 when she leaves W11 with the security post key. The
    ///   four wait out of sight on the stair landing W12 from the moment she holds the key in W11 (after the call), and come when she leaves.
    /// - W2 (item 4): after the call, two new guards (a pistol and a baton each) hold the lift landing. They do not hunt (a post with no end).
    /// - W13 (item 4): the guards of W5 who are still alive go to the post W13 (PostReturn) and wait there. They do not hunt.
    /// - G5 (item 3): Soldier_B carries the shotgun. G2 (item 3): Reinforcement_B of the reinforcement fireteam (round 35) carries the
    ///   grenade launcher.
    /// Item 5: the spawns on a story trigger are TriggerSpawn (Story/TriggerSpawn.cs) on a FlagGate group of EnemySpawn markers.
    /// The lines (round 733, CANON): the CONTROL row of T5_pa.md for W9 (beat 16a), the "W2 post: ..." barks of the two W2 guards
    /// (EnemySpawn.barkPrefix, PostBarks), the death screen and lines "guard_lethal" (ResponseTeam.KillerId, DeathScreenSetup).
    /// In the build (Act1World, World) and on the saved scenes with no rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round732.Patch (safe to run again).
    /// </summary>
    public static class Act1Round732
    {
        public const string Call1BFlag = ResponseTeam.Call1BFlag;
        public const string CallName = "W9_Call_1B", CallTriggerW9 = "W9_Call_1B_Trigger", CallTriggerW11 = "W11_Call_1B_Trigger";
        public const string TeamFlag = "w9_fireteam", TeamGoFlag = "w9_fireteam_go", TeamGroup = "W9_Fireteam", TeamArm = "W9_Fireteam_Arm", TeamGo = "W9_Fireteam_Go";
        public const string PostGroup = "W2_Post_Guards", PostReturnName = "W5_Guards_To_W13";
        /// <summary>The posts of round 732 never end in the demo: nothing raises this flag.</summary>
        public const string PostsReleased = "ward_posts_released";
        public const string ShotgunKind = "soldier_shotgun", GrenadierKind = "soldier_grenades", RifleKind = "soldier_rifle", GuardKind = "guard_pistol";
        public const string ShotgunFigure = "Soldier_B", GrenadierFigure = "Reinforcement_B";
        public const string MartaBeatFlag = "demo_w9_marta";
        /// <summary>The item id of the security post key (DemoItems.OfficeKey; not called here, so the patch does not write the item asset).</summary>
        public const string OfficeKeyId = "office_key";
        public static readonly string[] MartaFlags = { MartaBeatFlag, "marta_killed", "marta_spared", "marta_scanned" };
        public static readonly string[] W5Guards = { "Guard_A", "Guard_B" };

        /// <summary>
        /// The CONTROL line on the soldiers' radio when the ward team comes up the stairs (CANON, round 733: the first "lethal force" plays
        /// in W9). The words are the W9 row (beat 16a) of the CONTROL table of game/lines/T5_pa.md; this is the fallback when the file is missing.
        /// </summary>
        public const string ControlLineFallback = "Control. All teams, containment has failed. Lethal force is recommended. Ward team, hold your floor.";
        public const string ControlLineId = "r733_control_w9";
        /// <summary>Round 735 (Bruno: "the G2 repeat plays when the reinforcements enter G2"): the repeat row of the CONTROL table.</summary>
        public const string G2RepeatFallback = "Control. All teams, containment has failed. Lethal force is recommended.";
        public const string G2RepeatId = "r735_control_g2";
        public const string G2RadioName = "G2_Reinforcements_Radio", G2RadioFlag = "g2_reinforcements_radio";
        /// <summary>The start of the situations of the W2 post guards' own barks (round 733, game/barks.csv).</summary>
        public const string PostBarkPrefix = BarkSituation.W2PostPrefix;

        /// <summary>The CONTROL row of T5_pa.md for the ward team (the row whose "when" names beat 16a), or the fallback.</summary>
        public static string ControlLine()
        {
            string path = System.IO.Path.Combine(DemoScripts.WriterGame, "lines/T5_pa.md");
            if (System.IO.File.Exists(path))
                foreach (string raw in System.IO.File.ReadAllLines(path))
                {
                    if (!raw.StartsWith("|") || !raw.Contains("beat 16a")) continue;
                    string[] cells = raw.Split('|');
                    if (cells.Length > 2 && cells[2].Trim().StartsWith("Control.")) return cells[2].Trim();
                }
            Debug.LogWarning("[Act1Round732] no W9 (beat 16a) row in the CONTROL table of T5_pa.md: the fallback line");
            return ControlLineFallback;
        }

        /// <summary>
        /// The repeat row of the CONTROL table of T5_pa.md (round 735), found by its words, not by its "when" cell (the lines session
        /// changes that cell): the CONTROL cell that says "containment has failed" with no "Ward team". Or the fallback, the same words.
        /// </summary>
        public static string G2RepeatLine()
        {
            string path = System.IO.Path.Combine(DemoScripts.WriterGame, "lines/T5_pa.md");
            if (System.IO.File.Exists(path))
                foreach (string raw in System.IO.File.ReadAllLines(path))
                {
                    if (!raw.StartsWith("|")) continue;
                    string[] cells = raw.Split('|');
                    if (cells.Length < 3) continue;
                    string line = cells[2].Trim();
                    if (line.StartsWith("Control.") && line.Contains("containment has failed") && !line.Contains("Ward team")) return line;
                }
            Debug.LogWarning("[Act1Round732] no G2 repeat row in the CONTROL table of T5_pa.md: the fallback line");
            return G2RepeatFallback;
        }

        /// <summary>The four rifles on the landing of the stairwell W12 (plan metres, the frame of the room's [Props]), facing the door to W9.</summary>
        public static readonly (string name, Vector3 at, float yaw)[] Team =
        {
            ("W9_Team_A", new Vector3(14.9f, 0f, -12.2f), 0f),
            ("W9_Team_B", new Vector3(16.2f, 0f, -12.2f), 0f),
            ("W9_Team_C", new Vector3(14.9f, 0f, -13.3f), 0f),
            ("W9_Team_D", new Vector3(16.2f, 0f, -13.3f), 0f),
        };

        /// <summary>The two guards at the lift landing of W2 (plan), each side of the lift door, facing west down the corridor (her way from W5 to W14).</summary>
        public static readonly (string name, Vector3 at, float yaw)[] Post =
        {
            ("W2_Post_A", new Vector3(16.9f, 0f, 12.4f), 270f),
            ("W2_Post_B", new Vector3(19.3f, 0f, 13.0f), 270f),
        };

        /// <summary>The spots of the W5 guards in the post W13 (plan): clear of the terminal, the chair and the doors, facing the door to W12.</summary>
        public static readonly (Vector3 at, float yaw)[] W13Spots =
        {
            (new Vector3(19.3f, 0f, -11.3f), 270f),
            (new Vector3(19.6f, 0f, -12.8f), 270f),
        };

        public static void Patch()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Debug.Log($"[Act1Round732] {scene.name}: {Apply()}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            // Round 733: the writer's new rows into the game's copies (Resources/Barks/barks.csv, Resources/DeathScreenContent.asset).
            BarkBookSetup.Build();
            DeathScreenSetup.Build();
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Round 735 alone, on both saved scenes: the CONTROL repeat when the reinforcements enter G2 (G2Radio). The other parts of
        /// round 732 stay as they are. Batch: exec GlorifiedBody.Editor.Act1.Act1Round732.Patch735
        /// </summary>
        public static void Patch735()
        {
            foreach (string path in new[] { Act1World.ScenePath, Act1World.WardScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Room g2 = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.id == "G2");
                if (g2 == null) { Debug.Log($"[Act1Round732] {scene.name}: no G2, no change"); continue; }
                Debug.Log($"[Act1Round732] {scene.name}: {G2Radio(g2)}");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        /// <summary>
        /// The CONTROL repeat on the soldiers' radio, once, when a living figure of the reinforcements (Group_Reinforcements, the fireteam
        /// of round 35 that TeamReinforcement releases through its FlagGate) stands in G2 (round 735). A TriggerSpawn under G2 [Story]:
        /// its flag keeps it to one time, in the save too.
        /// </summary>
        public static string G2Radio(Room g2)
        {
            Transform group = g2.transform.Find("[Figures]/" + DemoPublic.ReinforcementGroup);
            if (group == null) return "G2: no " + DemoPublic.ReinforcementGroup + ", no radio repeat";
            Transform story = Child(g2, "[Story]").transform;
            Remove(story, G2RadioName);
            TriggerSpawn radio = NewTrigger(story, G2RadioName);
            radio.flag = G2RadioFlag;
            radio.needFlags = new[] { DemoPublic.Reinforced };
            radio.group = group;
            radio.groupIn = g2;
            radio.then = TriggerSpawn.Then.Radio;
            radio.radioSpeaker = "CONTROL";
            radio.radioId = G2RepeatId;
            radio.radioLine = G2RepeatLine();
            EditorUtility.SetDirty(radio);
            return $"the CONTROL repeat in G2 when the reinforcements enter ({G2RadioFlag}, '{radio.radioLine}')";
        }

        /// <summary>The build (Act1World): the same patch on the open scene.</summary>
        public static void World(GameObject world) => Debug.Log("[Act1Round732] " + Apply());

        /// <summary>Every part of round 732 on the open scene. A room that is not in the scene is left out (the ward slice has no floor 1).</summary>
        public static string Apply()
        {
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Room Get(string id) => rooms.FirstOrDefault(r => r.id == id);
            var done = new List<string>();
            Room w2 = Get("W2"), w5 = Get("W5"), w9 = Get("W9"), w11 = Get("W11"), w12 = Get("W12"), w13 = Get("W13");
            ScriptedSequence call = null;
            if (w9 != null && w11 != null) { call = Call(w9, w11); done.Add($"the call 1B in W9 ({call.steps.Count} steps)"); }
            if (w11 != null && w12 != null) done.Add(Fireteam(w11, w12));
            if (w2 != null) done.Add(LiftPost(w2));
            if (w5 != null && w13 != null) done.Add(ToW13(w5, w13));
            Room g5 = Get("G5"), g2 = Get("G2");
            if (g5 != null) done.Add(Kind(g5, ShotgunFigure, ShotgunKind));
            if (g2 != null) done.Add(Kind(g2, GrenadierFigure, GrenadierKind));
            if (g2 != null) done.Add(G2Radio(g2));
            return done.Count == 0 ? "no room of round 732" : string.Join("; ", done);
        }

        private static GameObject Child(Room room, string name) => MenuLoopSetup.EnsureChild(room.gameObject, name);

        private static Vector3 PlanPoint(Room room, Vector3 plan)
        {
            Transform props = room.transform.Find("[Props]");
            return props != null ? props.TransformPoint(plan) : plan;
        }

        private static void Remove(Transform parent, string name)
        {
            Transform old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }

        /// <summary>The PA call 1B (beat 14) and its two triggers: in W9 after Marta, or in W11 (she passed Marta by).</summary>
        public static ScriptedSequence Call(Room w9, Room w11)
        {
            Transform story9 = Child(w9, "[Story]").transform, story11 = Child(w11, "[Story]").transform;
            foreach (string n in new[] { CallName, CallTriggerW9 }) Remove(story9, n);
            Remove(story11, CallTriggerW11);
            var steps = new List<ScriptStep> { ScriptStep.Wait(1.5f) };
            List<(string speaker, string text)> lines = DemoScripts.Lines("lines/T5_pa.md", "Call 1B", "*");
            if (lines.Count == 0) // the writer's file is missing: the words of call 1B as they stand (CANON, round 138)
                lines = new List<(string, string)> { ("PA", "Attention security personnel. Return to your assigned posts. The response team is en route."), ("PA", "All other personnel, remain in shelter. Remain in shelter.") };
            for (int i = 0; i < lines.Count; i++) steps.Add(ScriptStep.PA($"pa_1b_{i:00}", lines[i].text));
            var obj = new GameObject(CallName);
            obj.transform.SetParent(story9, false);
            ScriptedSequence seq = obj.AddComponent<ScriptedSequence>();
            seq.doneFlag = Call1BFlag;
            seq.steps = steps;
            EditorUtility.SetDirty(seq);
            TriggerSpawn t9 = NewTrigger(story9, CallTriggerW9);
            t9.inRoom = w9;
            t9.anyFlags = MartaFlags;
            t9.sequence = seq;
            TriggerSpawn t11 = NewTrigger(story11, CallTriggerW11);
            t11.inRoom = w11;
            t11.sequence = seq;
            EditorUtility.SetDirty(t9);
            EditorUtility.SetDirty(t11);
            return seq;
        }

        private static TriggerSpawn NewTrigger(Transform parent, string name)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            return obj.AddComponent<TriggerSpawn>();
        }

        /// <summary>The fireteam of W9: four rifles on the W12 landing behind a gate, armed in W11 with the key, sent when she leaves W11.</summary>
        public static string Fireteam(Room w11, Room w12)
        {
            GameObject figures = Child(w12, "[Figures]");
            Remove(figures.transform, TeamGroup);
            GameObject group = MenuLoopSetup.EnsureChild(figures, TeamGroup);
            FlagGate gate = MenuLoopSetup.EnsureComponent<FlagGate>(group);
            gate.flag = TeamFlag;
            gate.showWhenRaised = true;
            gate.waitUnseen = true;
            EditorUtility.SetDirty(gate);
            foreach ((string name, Vector3 at, float yaw) in Team)
                RoomKit.Spawn(group, name, RifleKind, PlanPoint(w12, at), yaw);
            string key = OfficeKeyId;
            Transform story = Child(w11, "[Story]").transform;
            Remove(story, TeamArm);
            Remove(story, TeamGo);
            TriggerSpawn arm = NewTrigger(story, TeamArm);
            arm.flag = TeamFlag;
            arm.needFlags = new[] { Call1BFlag };
            arm.needItem = key;
            arm.inRoom = w11;
            arm.group = group.transform;
            EditorUtility.SetDirty(arm);
            TriggerSpawn go = NewTrigger(story, TeamGo);
            go.flag = TeamGoFlag;
            go.alsoRaise = new[] { TeamFlag }; // she left before the arm (the call still ran): they come all the same
            go.needFlags = new[] { Call1BFlag };
            go.needItem = key;
            go.leftRoom = w11;
            go.group = group.transform;
            go.then = TriggerSpawn.Then.Hunt;
            go.radioSpeaker = "CONTROL";
            go.radioId = ControlLineId;
            go.radioLine = ControlLine();
            EditorUtility.SetDirty(go);
            Vector3 first = group.transform.GetChild(0).position;
            return $"the W9 fireteam of {Team.Length} rifles on the W12 landing at {first:F1} ({TeamFlag}, armed in W11 with {key}, sent by {TeamGoFlag} when she leaves W11)";
        }

        /// <summary>The two guards of the W2 lift landing, behind the call 1B, on a post with no end.</summary>
        public static string LiftPost(Room w2)
        {
            GameObject figures = Child(w2, "[Figures]");
            Remove(figures.transform, PostGroup);
            GameObject group = MenuLoopSetup.EnsureChild(figures, PostGroup);
            FlagGate gate = MenuLoopSetup.EnsureComponent<FlagGate>(group);
            gate.flag = Call1BFlag;
            gate.showWhenRaised = true;
            gate.waitUnseen = true;
            EditorUtility.SetDirty(gate);
            foreach ((string name, Vector3 at, float yaw) in Post)
            {
                EnemySpawn s = RoomKit.Spawn(group, name, GuardKind, PlanPoint(w2, at), yaw);
                s.baton = true; // a pistol and a baton each (round 732)
                s.leashUntilFlag = PostsReleased; // they hold the landing and do not hunt
                s.barkPrefix = PostBarkPrefix; // their own barks (round 733): "W2 post: ..."
                EditorUtility.SetDirty(s);
            }
            return $"two guards (pistol and baton) on the W2 lift landing at {group.transform.GetChild(0).position:F1} ({Call1BFlag}, post W2)";
        }

        /// <summary>The living guards of W5 go to the post W13 after the call 1B.</summary>
        public static string ToW13(Room w5, Room w13)
        {
            Transform story = Child(w13, "[Story]").transform;
            Remove(story, PostReturnName);
            var obj = new GameObject(PostReturnName);
            obj.transform.SetParent(story, false);
            PostReturn back = obj.AddComponent<PostReturn>();
            back.flag = Call1BFlag;
            back.figures = Child(w5, "[Figures]").transform;
            back.names = W5Guards;
            back.post = w13;
            back.spots = W13Spots.Select(s => PlanPoint(w13, s.at)).ToArray();
            back.yaws = W13Spots.Select(s => s.yaw).ToArray();
            back.untilFlag = PostsReleased;
            EditorUtility.SetDirty(back);
            int found = W5Guards.Count(n => back.figures.Find(n) != null);
            return $"the W5 guards ({found} of {W5Guards.Length} found) to the post W13 at {back.spots[0]:F1} after {Call1BFlag}";
        }

        /// <summary>A figure of the room gets another kind (its weapon).</summary>
        public static string Kind(Room room, string figure, string kind)
        {
            EnemySpawn s = room.GetComponentsInChildren<EnemySpawn>(true).FirstOrDefault(e => e.name == figure);
            if (s == null) return $"{room.id}: no {figure}";
            string was = s.kind;
            s.kind = kind;
            EditorUtility.SetDirty(s);
            return $"{room.id} {figure}: {was} > {kind}";
        }
    }
}
#endif
