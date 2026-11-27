using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using GlorifiedBody.Characters;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Enemy;
using GlorifiedBody.Player;
using GlorifiedBody.Subtitles;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The agent bot (2026-11-26): the three men in black in AGENT TEST, for the eye.
    /// 1. The street: the three walk in the street look (AgentLook, T69) with the box of roses (the model, not the placeholder). Shots
    ///    of each from the front.
    /// 2. The draw: she steps onto the street; each stops, the box bursts, the roses fly, the weapon comes out, and he wears the battle
    ///    look from that frame. Shots of each from the front, then the coat in the fight.
    /// 3. The powers: one agent at a time on his spot (brain off), the circle on her, his hands glow, the power lands.
    /// Shots: shots/agents_&lt;n&gt;_&lt;moment&gt;.png. Active only when BotArgs.Bot == "agents":
    /// tools/unity.sh play AgentTest Main_Menu agents 400
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class AgentPlaythrough : MonoBehaviour
    {
        [Serializable]
        private class Step { public string name; public bool ok; public string detail; public float t; }

        private static readonly string[] Names = { "Agent_Warspite", "Agent_Erebus", "Agent_Orzabal" };
        private readonly List<Step> steps = new List<Step>();
        private float startTime;
        private bool finished;
        private int shotIndex;
        private Health herHealth;
        private bool topUp;

        public static bool IsRequested => string.Equals(BotArgs.Bot, "agents", StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!IsRequested || FindFirstObjectByType<AgentPlaythrough>() != null) return;
            var go = new GameObject("[AgentPlaythrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<AgentPlaythrough>();
        }

        private void Start()
        {
            startTime = Time.unscaledTime;
            StartCoroutine(Run());
            StartCoroutine(Watchdog());
        }

        private void LateUpdate()
        {
            if (!topUp || herHealth == null || herHealth.IsDead) return;
            if (herHealth.CurrentHealth < herHealth.MaxHealth * 0.5f) herHealth.SetHealth(herHealth.MaxHealth);
        }

        private IEnumerator Watchdog()
        {
            float limit = BotArgs.TimeoutSeconds;
            while (!finished && Time.unscaledTime - startTime < limit) yield return null;
            if (!finished) { Record("timeout", false, $"bot did not finish in {limit:0}s"); Finish(); }
        }

        private void Record(string name, bool ok, string detail = "")
        {
            steps.Add(new Step { name = name, ok = ok, detail = detail, t = Time.unscaledTime - startTime });
            string line = $"[AgentBot] {(ok ? "OK  " : "FAIL")} {name} {detail}";
            if (ok) Debug.Log(line); else Debug.LogWarning(line);
        }

        private IEnumerator Run()
        {
            yield return BotClock.Wait(1f);
            Directory.CreateDirectory(Path.Combine(BotArgs.RunDir, "shots"));
            GameManager gm = GameManager.Instance;
            gm.LoadLevel("AgentTest");
            float t0 = BotClock.Now;
            while ((SceneManager.GetActiveScene().name != "AgentTest" || !gm.IsPlaying) && BotClock.Now - t0 < 30f) yield return null;
            yield return BotClock.Wait(1.5f);
            GameObject lucy = GameObject.FindGameObjectWithTag("Player");
            herHealth = lucy.GetComponentInChildren<Health>();
            herHealth.SetInvulnerable(false);
            topUp = true;
            GameObject[] agents = Names.Select(GameObject.Find).ToArray();
            if (agents.Any(a => a == null)) { Record("agents_in_room", false, "an agent is missing (AgentTestSetup, BuildEnemyPrefabs -gbKinds agent_*)"); Finish(); yield break; }
            Record("agents_in_room", true, string.Join(", ", agents.Select(a => $"{a.name} {a.GetComponent<AgentPower>().PowerName}")));

            // 1. The street.
            yield return BotClock.Wait(2.5f);
            foreach (GameObject a in agents)
            {
                AgentDraw d = a.GetComponent<AgentDraw>();
                AgentLook look = a.GetComponent<AgentLook>();
                Record($"street_{a.name}", d.Current == AgentDraw.Phase.Street && d.Box != null && !d.BoxIsPlaceholder && d.StreetDistance > 0.3f
                    && look != null && look.Current == AgentLook.Look.Street && look.StreetShown && !look.BattleShown && look.HeadMiss < 0.15f && look.HandMiss < 0.06f,
                    $"phase {d.Current}, box {(d.Box != null ? (d.BoxIsPlaceholder ? "placeholder" : "model") : "none")}, walked {d.StreetDistance:0.00} m, " +
                    $"look {(look != null ? $"{look.Current}, street shown {look.StreetShown}, battle shown {look.BattleShown} ({look.BattleParts} parts) {look.Error}; head miss {look.HeadMiss:0.00} m, hand miss {look.HandMiss:0.000} m; {look.Describe()}" : "none")}");
                yield return Shot($"street_{a.name}", a.transform.position + a.transform.forward * 2.6f + Vector3.up * 1.4f, a.transform.position + Vector3.up * 1.05f);
            }
            yield return Shot("street_wide", new Vector3(0f, 3.2f, -1.5f), new Vector3(0f, 1f, 6f));

            // 2. The draw: she steps onto the street.
            Move(lucy, new Vector3(0f, 0f, 4.2f));
            AgentDraw first = null;
            t0 = BotClock.Now;
            while (BotClock.Now - t0 < 6f && (first = agents.Select(a => a.GetComponent<AgentDraw>()).FirstOrDefault(d => d.OpenedAt > 0f)) == null) yield return null;
            if (first != null)
            {
                yield return Shot($"draw_open_{first.name}", first.transform.position + first.transform.forward * 2.4f + first.transform.right * 1.2f + Vector3.up * 1.5f, first.transform.position + Vector3.up * 1.2f);
                yield return BotClock.Wait(0.25f);
                yield return Shot($"draw_roses_{first.name}", first.transform.position + first.transform.forward * 2.8f + Vector3.up * 1.7f, first.transform.position + Vector3.up * 0.9f);
            }
            t0 = BotClock.Now;
            while (BotClock.Now - t0 < 6f && agents.Any(a => a.GetComponent<AgentDraw>().Current != AgentDraw.Phase.Drawn)) yield return null;
            foreach (GameObject a in agents)
            {
                AgentDraw d = a.GetComponent<AgentDraw>();
                AgentLook look = a.GetComponent<AgentLook>();
                bool changed = look != null && look.Current == AgentLook.Look.Battle && !look.StreetShown && look.BattleShown && Mathf.Abs(look.BattleAt - d.OpenedAt) < 0.1f;
                Record($"draw_{a.name}", d.Current == AgentDraw.Phase.Drawn && d.RosesThrown == AgentDraw.Roses && d.WeaponShown && changed,
                    $"reason {d.DrawReason}, open +{d.OpenedAt - d.DrawStartedAt:0.00} s, drawn +{d.DrawnAt - d.DrawStartedAt:0.00} s, {d.RosesThrown} roses, weapon shown {d.WeaponShown}, " +
                    $"look {(look != null ? $"{look.Current} at +{look.BattleAt - d.DrawStartedAt:0.00} s, street shown {look.StreetShown}, battle shown {look.BattleShown}" : "none")}");
            }
            yield return Shot("after_the_draw");
            foreach (GameObject a in agents)
                yield return Shot($"battle_{a.name}", a.transform.position + a.transform.forward * 2.6f + Vector3.up * 1.4f, a.transform.position + Vector3.up * 1.05f);

            // The coat in the fight (rounds 455, 476), with graphics: the skinning runs, so the sway does. After the draw: on the street the
            // battle coat is off (AgentLook).
            foreach (GameObject a in agents)
            {
                CoatCloth coat = a.GetComponent<CoatCloth>();
                float widest = 0f, pinned = 0f, lag = 0f;
                int inside = 0;
                bool nan = false;
                float c0 = BotClock.Now;
                while (BotClock.Now - c0 < 1.2f)
                {
                    float p = 0f;
                    float w = coat != null ? coat.WidestSwing(out p) : -1f;
                    if (float.IsNaN(w)) nan = true;
                    else { widest = Mathf.Max(widest, w); pinned = Mathf.Max(pinned, p); }
                    if (coat != null) { inside = Mathf.Max(inside, coat.InsideBody(0.01f)); lag = Mathf.Max(lag, coat.Offset.magnitude); }
                    yield return null;
                }
                // The drawn coat (the renderer's bounds, which follow the cloth): its middle over his hips, its size a coat's.
                Transform hipsBone = a.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Hips);
                Bounds drawn = coat != null && coat.Coat != null ? coat.Coat.bounds : new Bounds();
                Vector3 off = drawn.center - hipsBone.position;
                off.y = 0f;
                Record($"coat_bounds_{a.name}", coat != null && off.magnitude < 0.4f && drawn.size.y > 0.8f && drawn.size.y < 1.6f && drawn.size.x < 1.6f && drawn.size.z < 1.6f,
                    $"bounds {drawn.size.x:0.00} x {drawn.size.y:0.00} x {drawn.size.z:0.00} m, middle {off.magnitude:0.00} m off the hips");
                // The particle readings (Cloth.vertices) are in no space this code can pin down (a pinned particle "moves" 0.5 to 0.7 m
                // in them while the drawn coat stays on him): information only. The pass is the cloth on, with no NaN.
                bool ok = coat != null && (coat.Cloth != null || coat.Swaying) && !nan;
                Record($"coat_particles_{a.name}", ok, coat == null ? "no coat" : $"INFORMATION ONLY: {(coat.Swaying ? "sway (round 476)" : "cloth")}, {coat.Vertices} vertices, {coat.Pinned} pinned; widest swing {widest:0.000} m, pinned {pinned:0.000} m, " +
                    $"readings behind the body {lag:0.00} m (space {coat.Space}), inside a body capsule {inside}, nan {nan}");
            }


            // 3. The powers, one agent at a time.
            foreach (GameObject a in agents)
            {
                foreach (GameObject o in agents) o.SetActive(o == a);
                Move(lucy, new Vector3(0f, 0f, -4.5f));
                SoldierBrain brain = a.GetComponent<SoldierBrain>();
                brain.enabled = false;
                brain.Body?.Suspend(true);
                NavMeshAgent nav = a.GetComponent<NavMeshAgent>();
                if (nav != null && nav.isOnNavMesh) nav.isStopped = true;
                DummyShooter gun = a.GetComponent<DummyShooter>();
                gun.RequireLineOfSight = false;
                gun.HoldFire = false;
                a.transform.SetPositionAndRotation(new Vector3(0f, 0f, 1.5f), Quaternion.LookRotation(Vector3.back));
                Physics.SyncTransforms();
                AgentPower power = a.GetComponent<AgentPower>();
                int before = power.Releases;
                t0 = BotClock.Now;
                while (BotClock.Now - t0 < 8f && !(gun.Current == DummyShooter.State.Telegraph && gun.TelegraphProgress > 0.6f)) yield return null;
                herHealth.SetHealth(herHealth.MaxHealth);
                yield return Shot($"circle_{power.PowerName}", new Vector3(5f, 2.3f, -1.5f), new Vector3(0f, 1f, -1.5f));
                while (BotClock.Now - t0 < 10f && power.Releases == before) yield return null;
                float hp = herHealth.CurrentHealth;
                yield return BotClock.Wait(0.12f);
                yield return Shot($"power_{power.PowerName}", new Vector3(5f, 2.3f, -1.5f), new Vector3(0f, 1f, -1.5f));
                yield return BotClock.Wait(0.5f);
                yield return Shot($"power_after_{power.PowerName}");
                Record($"power_{power.PowerName}", power.Releases > before && power.LastResult == "her",
                    $"result {power.LastResult}, damage {power.LastDamage:0.0}, HP after {hp:0}, things moved {power.LastThingsMoved}, things lit {power.LastThingsLit}, down {PlayerKnockdown.Down(lucy)}");
                yield return BotClock.Wait(2.5f);
            }
            Finish();
        }

        private static void Move(GameObject lucy, Vector3 to)
        {
            CharacterController cc = lucy.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            lucy.transform.position = to;
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
        }

        private IEnumerator Shot(string moment, Vector3 from, Vector3 at)
        {
            Camera main = Camera.main;
            var obj = new GameObject("[ShotCamera]");
            Camera cam = obj.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 55f;
            obj.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.enabled = false;
            yield return Shot(moment, cam);
            Destroy(obj);
        }

        private IEnumerator Shot(string moment, Camera own = null)
        {
            shotIndex++;
            yield return null; // not WaitForEndOfFrame: it never comes in a batch run
            Camera cam = own != null ? own : Camera.main;
            if (cam == null) yield break;
            var canvases = new List<Canvas>();
            if (SubtitleUI.Instance != null) canvases.Add(SubtitleUI.Instance.GetComponent<Canvas>());
            GlorifiedBody.UI.PlayerHud hud = FindFirstObjectByType<GlorifiedBody.UI.PlayerHud>();
            Canvas hudCanvas = hud != null ? hud.GetComponentInChildren<Canvas>() : null;
            if (hudCanvas != null) canvases.Add(hudCanvas);
            var old = canvases.Select(c => (c.renderMode, c.worldCamera, c.planeDistance)).ToList();
            foreach (Canvas c in canvases)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.05f;
            }
            Canvas.ForceUpdateCanvases();
            try { ShotRenderer.Render(cam, Path.Combine(BotArgs.RunDir, "shots", $"agents_{shotIndex:00}_{moment}.png"), useTargetTexture: true); }
            finally
            {
                for (int i = 0; i < canvases.Count; i++)
                {
                    canvases[i].renderMode = old[i].renderMode;
                    canvases[i].worldCamera = old[i].worldCamera;
                    canvases[i].planeDistance = old[i].planeDistance;
                }
            }
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            topUp = false;
            bool pass = steps.Count > 0 && steps.All(s => s.ok);
            var sb = new StringBuilder();
            sb.Append("{\n  \"bot\": \"agents\",\n  \"pass\": ").Append(pass ? "true" : "false").Append(",\n  \"steps\": [\n");
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                sb.Append("    {\"name\": \"").Append(Esc(s.name)).Append("\", \"ok\": ").Append(s.ok ? "true" : "false")
                  .Append(", \"t\": ").Append(s.t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(", \"detail\": \"").Append(Esc(s.detail)).Append("\"}").Append(i < steps.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            string dir = BotArgs.RunDir;
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "playthrough.json"), sb.ToString());
            }
            Debug.Log($"[AgentBot] finished pass={pass} steps={steps.Count} ok={steps.Count(s => s.ok)}");
            RunTelemetry.Event("agent_bot_done", pass ? "pass" : "fail");
        }

        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");
    }
}
