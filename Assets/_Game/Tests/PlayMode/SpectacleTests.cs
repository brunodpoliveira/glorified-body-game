#if UNITY_INCLUDE_TESTS
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.Destruction;
using GlorifiedBody.Enemy;
using GlorifiedBody.Gore;
using GlorifiedBody.Gore.ThatIndividual;
using GlorifiedBody.Player;
using GlorifiedBody.Saving;
using GlorifiedBody.Spectacle;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The combat spectacle (T64, Bruno 2026-11-25), in COVER TEST: the blood that stays (item 3), the muzzle flash and the
    /// smoke (2, 4), the heavy report (2.1), the wall hits and the plaster tears (1), the imported props that break (1.1), the
    /// side wave of mk_warspite (5). Each test prints its numbers. Batch: tools/unity.sh test playmode SpectacleTests.
    /// </summary>
    public class SpectacleTests
    {
        private GameObject lucy;
        private PsychicPowers powers;
        private int savedGore;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SpectacleFx.Enabled = true;
            SaveSystem.Folder = Path.Combine(Application.temporaryCachePath, "gb_spectacle_tests");
            if (Directory.Exists(SaveSystem.Folder)) Directory.Delete(SaveSystem.Folder, true);
            SceneManager.LoadScene("Main_Menu");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Main_Menu" && GameManager.Instance != null && GameManager.Instance.IsInMenu, 10f);
            savedGore = SettingsManager.Instance.GoreLevel;
            SettingsManager.Instance.GoreLevel = 2;
            GameManager.Instance.LoadLevel("CoverTest");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "CoverTest" && GameManager.Instance.IsPlaying, 10f);
            yield return null;
            lucy = GameObject.FindGameObjectWithTag("Player");
            lucy.GetComponentInChildren<Health>().SetInvulnerable(true);
            powers = lucy.GetComponent<PsychicPowers>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SpectacleFx.Enabled = true;
            if (SettingsManager.Instance != null) SettingsManager.Instance.GoreLevel = savedGore;
            SaveSystem.Folder = null;
            yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float seconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - t0 < seconds) yield return null;
        }

        private static int WallStains() => FloorStains.All.Count(g => g != null && Mathf.Abs(g.transform.forward.y) < 0.5f);

        /// <summary>A gruesome kill (the short's death: the full burst, a wall stain for sure) with her south of him.</summary>
        private void Kill(string soldier)
        {
            GameObject s = GameObject.Find(soldier);
            Health h = s.GetComponentInChildren<Health>() ?? s.GetComponentInParent<Health>();
            // He may have moved (a death in the room alerts him): he stands 1.4 m from the north wall for the kill.
            Vector3 spot = new Vector3(h.transform.position.x, 0f, 4.6f);
            UnityEngine.AI.NavMeshAgent agent = h.GetComponentInChildren<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.isOnNavMesh) agent.Warp(spot); else h.transform.position = spot;
            lucy.GetComponent<TankController>().Teleport(new Vector3(spot.x, 0f, spot.z - 4f), 0f);
            h.TakeDamage(99999f);
            HitEventBus.Raise(new HitInfo
            {
                Attacker = lucy, Victim = h.gameObject, HitTransform = h.transform,
                HitPoint = h.transform.position + Vector3.up * 1.3f, HitNormal = Vector3.back,
                DamageAmount = 200f, DamageType = DamageType.ShortShock, WasFatal = true
            });
        }

        [UnityTest]
        public IEnumerator Item3_TheBloodOnTheWall_Stays()
        {
            ThatIndividualGoreDriver driver = ThatIndividualGoreDriver.Instance;
            Assert.IsNotNull(driver, "the gore driver");
            // Before T64: the wall stain was a slot of the stain ring, and it went after its 6 s.
            SpectacleFx.Enabled = false;
            int ring0 = driver.LiveStains;
            Kill("Rifleman_A");
            yield return new WaitForSeconds(1f);
            int ring1 = driver.LiveStains;
            yield return new WaitForSeconds(7.5f);
            int ring8 = driver.LiveStains;
            Debug.Log($"[SpectacleTests] blood, before T64: ring stains {ring0} at the kill, {ring1} at 1 s, {ring8} at 8.5 s (the fade: stainLifetime 6 s)");

            // T64: a flat stain that stays.
            SpectacleFx.Enabled = true;
            int walls0 = WallStains(), all0 = FloorStains.Count, laid0 = driver.WallStainsLaid;
            Kill("Soldier_B");
            yield return new WaitForSeconds(1f);
            int walls1 = WallStains();
            yield return new WaitForSeconds(11f);
            int walls12 = WallStains(), all12 = FloorStains.Count;
            Debug.Log($"[SpectacleTests] blood, T64: wall stains {walls0} before, {walls1} at 1 s, {walls12} at 12 s; all stains {all0} then {all12}; " +
                      $"laid {driver.WallStainsLaid - laid0}; cap {FloorStains.Cap} (was {FloorStains.MaxStains}); ring stains now {driver.LiveStains}");
            Assert.Greater(ring1, ring0, "before: the wall stain showed");
            Assert.LessOrEqual(ring8, ring0, "before: the wall stain was gone at 8.5 s (what faded)");
            Assert.Greater(walls1, walls0, "T64: a wall stain");
            Assert.AreEqual(walls1, walls12, "T64: the wall stain is still there at 12 s");
            Assert.GreaterOrEqual(FloorStains.Cap, 1000, "the stain cap is high");
        }

        [UnityTest]
        public IEnumerator Items2And4_TheMuzzleFlash_TheLight_TheSmokeThatHangs()
        {
            SpectacleRig rig = SpectacleRig.Get();
            int star0 = rig.Star.Emitted, jet0 = rig.Jet.Emitted;
            Vector3 at = new Vector3(0f, 1.3f, 0f);
            SpectacleFx.Muzzle(at, Vector3.forward, 1.3f);
            float light = rig.LitIntensity;
            yield return null;
            int stars = rig.Star.Emitted - star0, jets = rig.Jet.Emitted - jet0, starAlive = rig.Star.Alive;
            yield return new WaitForSeconds(0.2f);
            float lightAfter = rig.LitIntensity;
            int starAfter = rig.Star.Alive;
            yield return new WaitForSeconds(2.3f);
            int smoke25 = rig.Smoke.Alive;
            int haze25 = rig.Haze.Alive;
            yield return new WaitForSeconds(12.5f);
            int haze15 = rig.Haze.Alive;
            Debug.Log($"[SpectacleTests] the flash: {stars} stars ({SpectacleFx.StarSize * 1.3f:0.00} m), {jets} jets, {starAlive} stars alive the next frame, {starAfter} at 0.2 s; " +
                      $"light {light:0.0} then {lightAfter:0.0} at 0.2 s; smoke alive at 2.5 s {smoke25}; haze {haze25} at 2.5 s, {haze15} at 15 s");
            Assert.GreaterOrEqual(stars, 2, "the star and its core");
            Assert.GreaterOrEqual(jets, 10, "the jets and the petals");
            Assert.GreaterOrEqual(light, SpectacleFx.FlashLight, "a strong light");
            Assert.AreEqual(0f, lightAfter, "the light is off after one or two frames");
            Assert.AreEqual(0, starAfter, "the star is gone at 0.2 s");
            Assert.Greater(smoke25, 0, "the smoke hangs at 2.5 s");
            Assert.Greater(haze15, 0, "the room haze is still there at 15 s");
        }

        [UnityTest]
        public IEnumerator Item4_TheHaze_IsCapped_AndGoneInAMinute()
        {
            // Round 2 (Bruno): "a medium-haze that covers up parts of the screen yet it is thin enough to maintain readability of
            // the level, and eventually dissipates". Forty puffs at one point: the cells cap the stack, the rest spread or wait.
            // No gun fires meanwhile (their shots lay haze of their own).
            foreach (Health h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsSortMode.None))
                if (!h.CompareTag("Player") && h.GetComponentInParent<SoldierBrain>() != null) h.TakeDamage(99999f);
            yield return null;
            SpectacleRig rig = SpectacleRig.Get();
            int capped0 = SpectacleFx.HazeCapped;
            for (int i = 0; i < 20; i++) SpectacleFx.Haze(new Vector3(-2f, 1.3f, 0f), 1.2f, 2);
            yield return null;
            int most = SpectacleFx.HazeCellMax(), alive0 = rig.Haze.Alive;
            yield return new WaitForSeconds(2f);
            float a2 = rig.HazeAlphaSum(), h2 = rig.HazeMeanHeight();
            yield return new WaitForSeconds(13f);
            float a15 = rig.HazeAlphaSum(), h15 = rig.HazeMeanHeight();
            yield return new WaitForSeconds(15f);
            int alive30 = rig.Haze.Alive;
            float a30 = rig.HazeAlphaSum(), h30 = rig.HazeMeanHeight();
            yield return new WaitForSeconds(15f);
            float a45 = rig.HazeAlphaSum();
            yield return new WaitForSeconds(17f);
            int alive62 = rig.Haze.Alive;
            Debug.Log($"[SpectacleTests] the haze: 40 puffs asked, {alive0} laid, {SpectacleFx.HazeCapped - capped0} capped; most in one cell {most} (cap {SpectacleFx.HazePerCell}, " +
                      $"summed opacity cap {SpectacleFx.HazeCellOpacityCap:0.00}); the summed haze alpha {a2:0.00} at 2 s, {a15:0.00} at 15 s ({a15 / Mathf.Max(0.001f, a2):0%}), " +
                      $"{a30:0.00} at 30 s ({a30 / Mathf.Max(0.001f, a2):0%}), {a45:0.00} at 45 s ({a45 / Mathf.Max(0.001f, a2):0%}); alive {alive30} at 30 s, {alive62} at 62 s; mean height {h2:0.00} m at 2 s, {h15:0.00} m at 15 s, {h30:0.00} m at 30 s");
            Assert.LessOrEqual(most, SpectacleFx.HazePerCell, "no cell holds more than the cap");
            Assert.LessOrEqual(SpectacleFx.HazeCellOpacityCap, 0.5f, "a cell stays see-through (half or less)");
            Assert.GreaterOrEqual(a15, a2 * 0.6f, "at 15 s the haze is still about 70 % of the 2 s level");
            Assert.That(a30, Is.InRange(a2 * 0.3f, a2 * 0.75f), "at 30 s about half");
            Assert.Less(a45, a2 * 0.25f, "at 45 s nearly gone");
            Assert.Less(Mathf.Max(h2, Mathf.Max(h15, h30)), 2.5f, "the haze hangs in the fight's volume, not at the ceiling");
            Assert.AreEqual(0, alive62, "the haze is gone a minute later");
        }

        [UnityTest]
        public IEnumerator Items2And21_ASoldiersShot_FlashSmokeAndTheHeavyReport()
        {
            SoldierBrain brain = GameObject.Find("Rifleman_A").GetComponentInChildren<SoldierBrain>() ?? GameObject.Find("Rifleman_A").GetComponentInParent<SoldierBrain>();
            EnemyGun gun = brain.GetComponentInChildren<EnemyGun>();
            lucy.GetComponent<TankController>().Teleport(new Vector3(-4f, 0f, -1.5f), 0f);
            int flashes0 = SpectacleFx.Flashes, heavy0 = SpectacleFx.HeavyPlayed, wisps0 = GunSmoke.Wisps;
            brain.Alert("test", callOthers: false);
            yield return WaitUntil(() => gun.Shots >= 2, 30f);
            yield return new WaitForSeconds(0.6f);
            AudioSource source = gun.GetComponentInChildren<AudioSource>();
            Debug.Log($"[SpectacleTests] the soldier's shots: {gun.Shots}, flashes {SpectacleFx.Flashes - flashes0}, heavy reports {SpectacleFx.HeavyPlayed - heavy0} " +
                      $"(last {SpectacleFx.LastHeavy}), barrel wisps {GunSmoke.Wisps - wisps0}, report full-volume distance {(source != null ? source.minDistance : -1f):0.0} m");
            Assert.GreaterOrEqual(gun.Shots, 2, "he fired");
            Assert.GreaterOrEqual(SpectacleFx.Flashes - flashes0, gun.Shots, "a spectacle flash for each shot");
            Assert.GreaterOrEqual(SpectacleFx.HeavyPlayed - heavy0, 1, "the heavy report played");
            StringAssert.StartsWith("heavy/", SpectacleFx.LastHeavy);
            Assert.Greater(GunSmoke.Wisps - wisps0, 2, "smoke leaves the barrel after the shot");
        }

        [UnityTest]
        public IEnumerator Item21_ThreeRifleShots_DoNotSumPastFullScale()
        {
            // Bruno: "make all shots a tad lower, they are clipping". The game's own heavy clip and the game's own gains
            // (SpectacleFx.ShotVolume), three shots 0.08 s apart at the full-volume distance, the SFX slider at 1.
            AudioClip clip = SpectacleFx.Heavy(Resources.Load<AudioClip>("Spectacle/Heavy/rifle_shot_1"), false);
            Assert.IsNotNull(clip, "the heavy rifle clip");
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0), "the clip's samples");
            float[] gains = { SpectacleFx.ShotVolume(), SpectacleFx.ShotVolume(), SpectacleFx.ShotVolume() };
            int step = Mathf.RoundToInt(0.08f * clip.frequency) * clip.channels;
            var sum = new float[data.Length + step * 2];
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < data.Length; i++) sum[i + step * k] += data[i] * gains[k];
            float one = 0f, three = 0f, unscaled = 0f;
            for (int i = 0; i < data.Length; i++) one = Mathf.Max(one, Mathf.Abs(data[i]));
            for (int i = 0; i < sum.Length; i++) three = Mathf.Max(three, Mathf.Abs(sum[i]));
            var raw = new float[sum.Length];
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < data.Length; i++) raw[i + step * k] += data[i];
            for (int i = 0; i < raw.Length; i++) unscaled = Mathf.Max(unscaled, Mathf.Abs(raw[i]));
            Debug.Log($"[SpectacleTests] three rifle shots in 0.16 s: one clip peak {one:0.00} ({20f * Mathf.Log10(one):0.0} dBFS), gains {gains[0]:0.00}/{gains[1]:0.00}/{gains[2]:0.00}, " +
                      $"the sum peak {three:0.00} ({20f * Mathf.Log10(three):0.0} dBFS); at full gain it was {unscaled:0.00} ({20f * Mathf.Log10(unscaled):0.0} dBFS)");
            Assert.Less(one, 0.76f, "one clip peaks near -3 dBFS in the game (Normalize off; the compressed import may add a little)");
            Assert.Less(three, 1f, "three shots stay under full scale");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Item1_WallHits_TearThePlaster_TheCoreStillStopsShots()
        {
            // Twelve shots into one spot of the pillar's west face (a column), from 3 m.
            GameObject pillar = GameObject.Find("Pillar");
            Collider pc = pillar.GetComponent<Collider>();
            Vector3 face = new Vector3(pc.bounds.min.x, 1.4f, -2.6f); // the middle of one 0.4 m cell (WallDamage.CellSize)
            Vector3 from = face + Vector3.left * 3f;
            Assert.IsTrue(Physics.Raycast(from, Vector3.right, out RaycastHit before, 5f), "the pillar is there");
            int chips0 = SpectacleFx.ChipsEmitted, hits0 = SpectacleFx.RoomHits;
            int[] stages = new int[12];
            for (int i = 0; i < 12; i++)
            {
                Vector3 jitter = new Vector3(0f, UnityEngine.Random.Range(-0.1f, 0.1f), UnityEngine.Random.Range(-0.08f, 0.08f));
                SpectacleFx.TestBullet(from + jitter, Vector3.right);
                stages[i] = WallDamage.MaxStage;
                yield return new WaitForSeconds(0.08f);
            }
            int dustAlive = SpectacleRig.Get().Dust.Alive;
            yield return new WaitForSeconds(4f);
            int chunks = WallDamage.Chunks, pocks = WallDamage.Pocks, tears = WallDamage.Tears;
            yield return new WaitForSeconds(6f);
            int pocks10 = WallDamage.Pocks, tears10 = WallDamage.Tears;
            bool core = Physics.Raycast(from, Vector3.right, out RaycastHit after, 5f) && after.collider == before.collider && Mathf.Abs(after.distance - before.distance) < 0.01f;
            Debug.Log($"[SpectacleTests] the pillar: {SpectacleFx.RoomHits - hits0} hits, stage by hit {string.Join(",", stages)}, max stage {WallDamage.MaxStage}; " +
                      $"dust alive {dustAlive}; chips {SpectacleFx.ChipsEmitted - chips0}; loose chunks {chunks}; pocks {pocks} at 4 s, {pocks10} at 10 s; tears {tears} at 4 s, {tears10} at 10 s; " +
                      $"the core stops the shot: {core} ({before.distance:0.000} m then {after.distance:0.000} m)");
            Assert.GreaterOrEqual(SpectacleFx.RoomHits - hits0, 12, "the twelve shots (the soldiers' own bullets count too)");
            Assert.AreEqual(4, WallDamage.MaxStage, "twelve shots in a spot: stage 4 of 5 (11 hits)");
            Assert.GreaterOrEqual(SpectacleFx.ChipsEmitted - chips0, 36, "3 to 8 chips a hit");
            Assert.GreaterOrEqual(chunks, 3, "loose pieces lie on the floor");
            Assert.GreaterOrEqual(tears10, 1, "the tear stays");
            Assert.AreEqual(pocks, pocks10, "the pocks stay");
            Assert.IsTrue(core, "the plaster is the skin: the column still stops the shot at the same depth");
        }

        [UnityTest]
        public IEnumerator ABigScour_SharesTheFrameBudget_AndEveryMarkLands()
        {
            int pocksAtLoad = WallDamage.Pocks, tearsAtLoad = WallDamage.Tears, madeAtLoad = WallDamage.TearsMade;
            Assert.AreEqual(0, madeAtLoad, "the warm-up mark leaves no tear count");
            Assert.AreEqual(0, tearsAtLoad + pocksAtLoad, "the warm-up mark leaves no pock or tear in the room");
            // Round 547 (an H7 Blast: 39 marks in one frame cost 22 ms): 40 new marks of weight 4 (a tear and its chunks each) in
            // one frame. The first marks land at once, the rest wait for the next frames (WallDamage.FrameBudgetMs), and all land.
            yield return new WaitForSeconds(0.5f);
            var spots = new System.Collections.Generic.List<(Collider c, Vector3 p, Vector3 n)>();
            Vector3 centre = lucy.transform.position + Vector3.up * 1.4f;
            for (int i = 0; i < 72 && spots.Count < 40; i++)
            {
                float a = i * Mathf.PI * 2f / 36f;
                Vector3 dir = new Vector3(Mathf.Cos(a), i < 36 ? 0f : 0.25f, Mathf.Sin(a)).normalized;
                if (!Physics.Raycast(centre, dir, out RaycastHit h, 20f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) continue;
                if (!WallDamage.IsRoom(h.collider) || !WallDamage.Tearable(h.collider) || Mathf.Abs(h.normal.y) > 0.5f) continue;
                spots.Add((h.collider, h.point, h.normal));
            }
            Assert.GreaterOrEqual(spots.Count, 20, "the room has walls round her");
            // One tear first, a frame before. Round 548: the load's warm-up (WallDamage.WarmPath) makes one whole mark, so the first
            // tear of the scene costs about as much as the next ones (before: 10 to 28 ms in the editor).
            var first = System.Diagnostics.Stopwatch.StartNew();
            WallDamage.Hit(spots[0].c, spots[0].p + Vector3.up * 0.5f, spots[0].n, 4);
            double firstMs = first.Elapsed.TotalMilliseconds;
            yield return null;
            int landed = 0, torn = 0;
            System.Action<int> done = stage => { landed++; if (stage > 0) torn++; };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var s in spots) WallDamage.HitSoon(s.c, s.p, s.n, 4, done);
            double callMs = watch.Elapsed.TotalMilliseconds;
            int atOnce = landed, waiting = WallDamage.Queued, frames = 0;
            while (landed < spots.Count && frames < 300) { yield return null; frames++; }
            Debug.Log($"[SpectacleTests] the big scour: {spots.Count} marks, {atOnce} at once in {callMs:0.0} ms, {waiting} waited, all landed in {frames} frames; " +
                      $"{torn} tore; the first tear of the scene {firstMs:0.0} ms; the most in one frame {WallDamage.MostFrameMs:0.0} ms (budget {WallDamage.FrameBudgetMs:0.0}), the most waiting {WallDamage.MostQueued}");
            Assert.AreEqual(spots.Count, landed, "every mark lands");
            Assert.IsTrue(WallDamage.PathWarm, "the load made one whole mark on its probe wall");
            Assert.Less(firstMs, 6.0, "the first tear of the scene costs about as much as the next ones (round 548)");
            Assert.Greater(waiting, 0, "the marks past the budget wait for the next frames");
            Assert.Less(callMs, 8.0, "the frame of the scour pays for its first marks only (the budget and one mark)");
            Assert.Greater(torn, spots.Count / 2, "the marks tear the plaster");
        }

        [UnityTest]
        public IEnumerator Item11_AnImportedChairAndTable_Break_WithTheirOwnMaterial()
        {
            // A room of the real level in small: [Props] with a box and its stock model beside it (Act1Art's way).
            Material wood = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "test_wood_veneer" };
            var props = new GameObject("[Props]");
            Transform Prop(string name, Vector3 at, Vector3 size)
            {
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = name;
                box.transform.SetParent(props.transform, false);
                box.transform.position = at + Vector3.up * size.y * 0.5f;
                box.transform.localScale = size;
                box.GetComponent<Renderer>().enabled = false;
                GameObject model = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                model.name = name + "_Model";
                UnityEngine.Object.Destroy(model.GetComponent<Collider>());
                model.transform.SetParent(props.transform, false);
                model.transform.position = at + Vector3.up * size.y * 0.5f;
                model.transform.localScale = new Vector3(size.x, size.y * 0.5f, size.z);
                model.GetComponent<Renderer>().sharedMaterial = wood;
                return box.transform;
            }
            Prop("Chair_9", new Vector3(-2f, 0f, -3.5f), new Vector3(0.5f, 0.9f, 0.5f));
            Prop("Table_9", new Vector3(-0.8f, 0f, -3.5f), new Vector3(1.2f, 0.75f, 0.8f));
            Prop("Fridge_9", new Vector3(4.2f, 0f, -4.6f), new Vector3(0.7f, 1.8f, 0.7f)); // out of the first splash
            // A movable hall chair (the level's way since 2026-11-25): its model under its box, a body, a lock.
            Transform hall = Prop("Hall_Chair_9", new Vector3(-1.6f, 0f, -2.6f), new Vector3(0.5f, 0.9f, 0.5f));
            Transform hallModel = props.transform.Find("Hall_Chair_9_Model");
            hallModel.SetParent(hall, true);
            hall.gameObject.AddComponent<Rigidbody>().mass = 8f;
            hall.gameObject.AddComponent<LockOnTargetable>();
            int made = PropBreakables.Install(SceneManager.GetActiveScene());
            yield return null;
            Breakable chair = Breakable.All.FirstOrDefault(b => b.name == "Chair_9_Break");
            Breakable table = Breakable.All.FirstOrDefault(b => b.name == "Table_9_Break");
            PropShatter hallChair = hall.GetComponent<PropShatter>();
            Breakable fridge = Breakable.All.FirstOrDefault(b => b.name == "Fridge_9_Break");
            Assert.AreEqual(4, made, "the chair, the table, the hall chair and the fridge (round 2: heavy props break too)");
            Assert.IsNotNull(fridge, "the fridge is breakable");
            Assert.GreaterOrEqual(fridge.MaxHealth, 200f, "a heavy prop: its health by its size");
            Assert.IsNotNull(hallChair, "the movable hall chair breaks where it is");
            Assert.IsNotNull(chair);
            Assert.IsNotNull(table);
            int splinters0 = SpectacleFx.SplintersEmitted, chips0 = SpectacleFx.ChipsEmitted, bursts0 = SpectacleFx.BreakBursts;
            // A bullet chips the chair; the explosion breaks both.
            SpectacleFx.TestBullet(new Vector3(-2f, 0.5f, -5.5f), Vector3.forward);
            float chairHit = chair.Health;
            Breakables.Splash(new Vector3(-1.4f, 0.4f, -3.5f), 2f, 120f, DamageType.Explosion);
            yield return new WaitForSeconds(1.2f);
            float fridgeBurst = fridge.Health;
            Vector3 atFridge = fridge.Bounds.center + Vector3.back * 0.6f;
            Breakables.Splash(atFridge, 2.2f, 110f, DamageType.Grenade);
            float fridgeOne = fridge.Health;
            bool fridgeAfterOne = fridge.IsBroken;
            Breakables.Splash(atFridge, 2.2f, 110f, DamageType.Grenade);
            yield return null;
            bool hallGone = hallChair.IsBroken && !hall.GetComponent<Collider>().enabled && hall.GetComponent<Rigidbody>().isKinematic && hall.Find("Debris") == null;
            bool sameMaterial = table.Pieces.All(p => p.GetComponent<Renderer>().sharedMaterial == wood);
            float flew = table.Pieces.Max(p => p.transform.position.y);
            Debug.Log($"[SpectacleTests] imported props: {made} made (fridge left: {PropBreakables.SkippedByType.ContainsKey("Fridge")}), chair {chairHit:0}/{chair.MaxHealth:0} after a bullet, broken chair {chair.IsBroken} " +
                      $"({chair.Pieces.Count} pieces), table {table.IsBroken} ({table.Pieces.Count} pieces, their material is the model's: {sameMaterial}); " +
                      $"splinters {SpectacleFx.SplintersEmitted - splinters0}, chips {SpectacleFx.ChipsEmitted - chips0}, break bursts {SpectacleFx.BreakBursts - bursts0}; " +
                      $"the movable hall chair broken {hallChair.IsBroken} ({hallChair.Pieces.Count} pieces), its collider, body and debris gone {hallGone}");
            Assert.IsTrue(hallGone, "the hall chair breaks: no collider, no free body, its debris leaves it");
            Debug.Log($"[SpectacleTests] the fridge: health {fridge.MaxHealth:0}, {fridgeBurst:0} after the bullet and the first splash, {fridgeOne:0} after a grenade in front of it, broken {fridge.IsBroken} after two");
            Assert.IsFalse(fridgeAfterOne, "one grenade does not break a fridge");
            Assert.IsTrue(fridge.IsBroken, "two grenades do");
            Assert.Less(chairHit, chair.MaxHealth, "a bullet chips the chair");
            Assert.IsTrue(chair.IsBroken && table.IsBroken, "the explosion breaks both");
            Assert.GreaterOrEqual(table.Pieces.Count, 6);
            Assert.IsTrue(sameMaterial, "the pieces wear the model's material");
            Assert.GreaterOrEqual(SpectacleFx.BreakBursts - bursts0, 2);
            Assert.Greater(SpectacleFx.SplintersEmitted - splinters0, 10, "the table splinters (wood)");
            Assert.IsFalse(chair.IntactRoot.activeSelf, "the stock model is gone with the break");
        }

        [UnityTest]
        public IEnumerator Item5_TheWave_HitsBothSides_ShakesAndScours()
        {
            powers.Select(PowerKind.Blast);
            // A target at the east end; her line runs along z = -2.3, past the pillar (on the line), Table_2 (1.5 m north) and
            // Screen_2 (1.1 m south).
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.name = "WaveTarget";
            target.transform.position = new Vector3(7f, 1f, -2.3f);
            target.transform.localScale = new Vector3(0.4f, 2f, 0.4f);
            LockOnTargetable lockOn = target.AddComponent<LockOnTargetable>();
            // A crate 1.8 m to the side of the line (out of the old 0.75 m corridor).
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "WaveCrate";
            crate.transform.position = new Vector3(3.6f, 0.25f, -4.1f);
            crate.transform.localScale = Vector3.one * 0.5f;
            crate.AddComponent<Rigidbody>().mass = 20f;
            yield return new WaitForSeconds(0.5f);
            Breakable table = Breakable.All.First(b => b.Id == "Table_2" || b.name == "Table_2");
            Breakable screen = Breakable.All.First(b => b.Id == "Screen_2" || b.name == "Screen_2");
            float table0 = table.Health, screen0 = screen.Health;
            Vector3 crate0 = crate.transform.position;
            int tears0 = WallDamage.TearsMade, damaged0 = WaveSides.Damaged, thrown0 = WaveSides.Thrown, scoured0 = WaveSides.Scoured;

            // Before T64: nothing beside the corridor moves or breaks.
            SpectacleFx.Enabled = false;
            lucy.GetComponent<TankController>().Teleport(new Vector3(0f, 0f, -2.3f), 90f);
            yield return null;
            powers.FireAt(powers.Selected, 1f, lockOn);
            yield return new WaitForSeconds(0.8f);
            float tableOld = table.Health, screenOld = screen.Health, crateOld = Vector3.Distance(crate.transform.position, crate0);

            SpectacleFx.Enabled = true;
            powers.FireAt(powers.Selected, 1f, lockOn);
            yield return new WaitForSeconds(1.2f);
            float crateNew = Vector3.Distance(crate.transform.position, crate0);
            Debug.Log($"[SpectacleTests] the wave, before T64: table {table0:0} -> {tableOld:0}, screen {screen0:0} -> {screenOld:0}, crate moved {crateOld:0.00} m. " +
                      $"T64: table {table.Health:0}/{table.MaxHealth:0} broken {table.IsBroken}, screen {screen.Health:0}/{screen.MaxHealth:0}, crate moved {crateNew:0.00} m; " +
                      $"side damage {WaveSides.Damaged - damaged0}, thrown {WaveSides.Thrown - thrown0}, scoured {WaveSides.Scoured - scoured0}, new tears {WallDamage.TearsMade - tears0}");
            Assert.AreEqual(table0, tableOld, 0.01f, "before: the table beside the line took nothing");
            Assert.Less(crateOld, 0.05f, "before: the crate 1.8 m aside stayed");
            Assert.IsTrue(table.IsBroken || table.Health < tableOld, "T64: the table 1.5 m aside is damaged");
            Assert.IsTrue(screen.IsBroken || screen.Health < screenOld, "T64: the screen 1.1 m aside is damaged");
            Assert.Greater(crateNew, 0.3f, "T64: the crate is thrown out of place");
            Assert.Greater(WaveSides.Scoured - scoured0, 0, "T64: the pillar on the way is scoured");
        }
    }
}
#endif
