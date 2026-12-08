using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.Combat;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Saving;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The fire alarm of a room (round 118, CANON: fire on the nurse starts the alarm and opens her door; DEMO_PLAN §3.5
    /// item 3, PROPOSED: the electric locks of the room release on a fire alarm, for life safety; §10.6: fire on the
    /// drapes of the table works too). A full circle of mk_erebus on anything inside the box raises the flag: the alarm
    /// lamps flash, the bell rings, and the doors that listen to the flag open (GlassDoor.openFlag). The flag is in the
    /// saves.
    /// </summary>
    public sealed class FireAlarm : MonoBehaviour
    {
        public string flag = "hold_h4_alarm";
        [Tooltip("The room's box, around this object.")]
        public Vector3 size = new Vector3(6f, 4f, 5f);
        public GameObject lamps;
        public GameObject flames;
        [Tooltip("The PA call of the alarm (the writer's T5_pa.md, call F): once for each alarm, under the bell.")]
        public string[] paLines = new string[0];

        public bool Ringing => StoryFlags.Has(flag);
        /// <summary>
        /// The drapes were the cause, so they burned (Bruno, 2026-12-08: "Yes, show flames" after a load). A story flag, so the save keeps
        /// it: LastCause is not in the save. The fire on the nurse rings the alarm and does not raise it.
        /// </summary>
        public string DrapesFlag => flag + "_drapes";
        /// <summary>The fire of the drapes went out (the sprinklers quench it after Sprinklers.QuenchSeconds). In the save too.</summary>
        public string DrapesOutFlag => flag + "_drapes_out";
        /// <summary>The flames of the drapes burn now (the tests).</summary>
        public bool DrapesBurning => burningDrapes;
        public string LastCause { get; private set; } = "";

        private static readonly System.Collections.Generic.List<FireAlarm> all = new System.Collections.Generic.List<FireAlarm>();

        /// <summary>True when an alarm shows its own flames for this thing (the drapes of H4): her fire does not light it again (round 483).</summary>
        public static bool OwnsFlames(GameObject thing)
        {
            if (thing == null) return false;
            foreach (FireAlarm a in all)
                if (a != null && a.OwnsDrape(thing)) return true;
            return false;
        }

        /// <summary>The drapes of this alarm: a thing named "Drape" inside the box, when the alarm has its flames.</summary>
        private bool OwnsDrape(GameObject thing) => flames != null && thing != null && thing.name.Contains("Drape") && Inside(thing.transform.position);

        /// <summary>The drapes this alarm took out of the lock (UntargetDrapes), so that a flag that goes down gives them back.</summary>
        private readonly System.Collections.Generic.List<LockOnTargetable> untargeted = new System.Collections.Generic.List<LockOnTargetable>();

        /// <summary>
        /// After the alarm the drapes are no target (Bruno, 2026-12-08: the lock stayed on the burnt drapes, and a second circle of
        /// mk_erebus on them did nothing but cost MK). The lock drops them (LockOnController drops a target that is not Selectable),
        /// and the auto-lock and the switch skip them. Show calls it at Start and at each flag change, so a load with the flag up
        /// takes them out too. Only the drapes of this alarm's box change.
        /// </summary>
        private void UntargetDrapes(bool ringing)
        {
            if (!ringing)
            {
                foreach (LockOnTargetable t in untargeted) if (t != null) t.SetSelectable(true);
                untargeted.Clear();
                return;
            }
            var targets = TargetRegistry.All;
            for (int i = 0; i < targets.Count; i++)
            {
                LockOnTargetable t = targets[i];
                if (t == null || untargeted.Contains(t) || !OwnsDrape(t.gameObject)) continue;
                t.SetSelectable(false);
                untargeted.Add(t);
            }
        }

        private bool Inside(Vector3 at)
        {
            Vector3 local = transform.InverseTransformPoint(at);
            return Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.z) <= size.z * 0.5f && local.y >= -1f && local.y <= size.y;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => all.Clear();

        private void OnEnable()
        {
            if (!all.Contains(this)) all.Add(this);
            HitEventBus.OnHit += OnHit;
            StoryFlags.OnChanged += OnFlag;
        }

        private void OnDisable()
        {
            all.Remove(this);
            HitEventBus.OnHit -= OnHit;
            StoryFlags.OnChanged -= OnFlag;
        }

        private void Start() => Show();

        private void OnFlag(string _) => Show();

        /// <summary>The bell and the water run this long after the alarm, then the lamps stay (round 399: they ran for the rest of the game).</summary>
        public const float RingSeconds = Sprinklers.Seconds;

        private AudioSource bell, sprinklers, burn;
        private float ringUntil = -1f;
        private bool burningDrapes;
        private float quenchAt = -1f;
        private GlorifiedBody.Rendering.FireFx drapeFire;

        private void Update()
        {
            if (ringUntil > 0f && Time.time >= ringUntil) { ringUntil = -1f; Show(); }
            if (burningDrapes) BurnDrapes();
        }

        /// <summary>
        /// The flames of the drapes start: at the alarm, and at Start after a load with the drapes flag up and the out flag down. In live
        /// play the sprinklers stop the fire after Sprinklers.QuenchSeconds. After a load the sprinklers do not run, so the alarm stops it
        /// at the same time, and the fire never burns for ever.
        /// </summary>
        private void StartDrapeFire()
        {
            burningDrapes = true;
            quenchAt = Time.time + Sprinklers.QuenchSeconds;
            flames.SetActive(true);
            drapeFire = flames.GetComponentInChildren<GlorifiedBody.Rendering.FireFx>(true);
            if (drapeFire != null && !drapeFire.gameObject.activeSelf) drapeFire.gameObject.SetActive(true); // a fire of an earlier burn
        }

        /// <summary>The fire dies when its FireFx goes off (a stopped FireFx turns itself off). Then the flames go and the out flag goes up.</summary>
        private void BurnDrapes()
        {
            if (quenchAt > 0f && Time.time >= quenchAt)
            {
                quenchAt = -1f;
                if (drapeFire != null) drapeFire.Stop(); // with sprinklers, they stopped it at this moment already
            }
            bool burnt = drapeFire != null ? !drapeFire.gameObject.activeInHierarchy : quenchAt < 0f;
            if (!burnt) return;
            burningDrapes = false;
            if (flames != null) flames.SetActive(false); // the crackle goes with them (Show)
            StoryFlags.Raise(DrapesOutFlag); // Show from the flag
            Show();
        }

        private void Show()
        {
            bool on = StoryFlags.Has(flag);
            UntargetDrapes(on);
            if (lamps != null) lamps.SetActive(on);
            if (flames != null && !on)
            {
                flames.SetActive(false);
                burningDrapes = false;
                quenchAt = -1f;
            }
            else if (flames != null && !burningDrapes && StoryFlags.Has(DrapesFlag) && !StoryFlags.Has(DrapesOutFlag)) StartDrapeFire();
            bool ringing = on && Time.time < ringUntil;
            // The room's sprinklers ring and rain: Raise starts them once (round 483: a call here ran them again at each story flag, so
            // they never stopped while flags changed). With sprinklers the bell is theirs.
            Sprinklers water = ringing ? Sprinklers.Of(GetComponentInParent<GlorifiedBody.Rooms.Room>()?.id) : null;
            // Round 290: the bell and the sprinklers (DEMO_PLAN §3.5 rule 4) run while the alarm rings; the flames crackle while they burn.
            Keep(ref bell, ringing && water == null, Sfx.FireAlarmBell, gameObject, 0.6f);
            Keep(ref sprinklers, ringing && water == null, Sfx.Sprinklers, gameObject, 0.75f);
            Keep(ref burn, flames != null && flames.activeInHierarchy, Sfx.BurnLoop, flames, 0.6f);
        }

        private static void Keep(ref AudioSource loop, bool wanted, string key, GameObject host, float volume)
        {
            if (wanted && loop == null && host != null) loop = Sfx.Loop(key, host, volume);
            else if (!wanted && loop != null) { Destroy(loop); loop = null; }
        }

        public int PaSaid { get; private set; }

        private System.Collections.IEnumerator Call()
        {
            for (int i = 0; i < paLines.Length; i++)
            {
                string id = $"pa_fire_{i:00}";
                Voice.PA(id, paLines[i]);
                PaSaid++;
                yield return new WaitForSeconds(Voice.PaDelay + GlorifiedBody.Story.ScriptedSequence.LineSeconds(id, paLines[i]) + GlorifiedBody.Story.ScriptedSequence.LineGap);
            }
        }

        private void OnHit(HitInfo hit)
        {
            if (hit == null || hit.Victim == null || Ringing) return;
            if (hit.DamageType != DamageType.PsychicFire || hit.Charge < 0.999f) return;
            if (!Inside(hit.Victim.transform.position)) return;
            Raise(hit.Victim.name);
        }

        /// <summary>The alarm (a test may call it): the flag, the lamps, the bell.</summary>
        public void Raise(string cause)
        {
            if (Ringing) return;
            LastCause = cause;
            ringUntil = Time.time + RingSeconds;
            if (flames != null && cause.Contains("Drape")) StoryFlags.Raise(DrapesFlag); // Show lights the flames when the alarm flag is up
            Sprinklers.Of(GetComponentInParent<GlorifiedBody.Rooms.Room>()?.id)?.Run(name);
            StoryFlags.Raise(flag);
            Show(); // the bell, the sprinklers and the flames (round 290: the bell was the flame sound, a placeholder)
            if (paLines.Length > 0) StartCoroutine(Call());
            RunTelemetry.Event("fire_alarm", $"{name}:{cause}");
        }
    }
}
