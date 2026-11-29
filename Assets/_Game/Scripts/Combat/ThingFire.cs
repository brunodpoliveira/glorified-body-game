using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Destruction;
using GlorifiedBody.Rendering;

namespace GlorifiedBody.Combat
{
    /// <summary>
    /// A thing on fire (the laser stream, LaserFire, round 445). The flames of the game (FireFx in its box form) burn on the top
    /// of the thing and follow it when it moves. The fire lasts Seconds. Each tick it hurts the thing's breakable by heat
    /// (DamageType.PsychicFire: wood and plastic take it in full), so a table burns until it breaks, and the fire goes out at the
    /// break. The thing chars darker while it burns, and the sprinklers of the room start (Sprinklers.FireAt, the rule of §3.5);
    /// their water puts the fire out (it stops the flames, and the fire ends). The fire is its own object, not a child: a scaled thing would scale the flames.
    /// In a paper room (PaperRooms, round 483: DEMO_PLAN §3.5 rule 4, CANON "Fire spreads in paper rooms (G8)") each tick heats the
    /// burnable things round it (LaserFire.HeatAround), so the fire walks from desk to shelf until the sprinklers put it out.
    /// Numbers PROPOSED.
    /// </summary>
    public sealed class ThingFire : MonoBehaviour
    {
        public const float Seconds = 9f;
        public const float DamagePerSecond = 6f;
        public const float TickSeconds = 0.5f;
        /// <summary>The spread in a paper room: the reach in metres, and the heat a second at the fire (a third at the edge). PROPOSED.</summary>
        public const float SpreadRadius = 1.6f, SpreadHeatPerSecond = 1.4f;
        /// <summary>The rooms where fire spreads from thing to thing (CANON: G8, the offices and records).</summary>
        public static readonly HashSet<string> PaperRooms = new HashSet<string> { "G8" };
        private static readonly Color Char = new Color(0.32f, 0.28f, 0.25f);

        private static readonly Dictionary<int, ThingFire> byThing = new Dictionary<int, ThingFire>();

        /// <summary>The fires that burn now.</summary>
        public static int Burning { get { Prune(); return byThing.Count; } }

        // A fire whose object went with its scene (an unload: its thing can go first, so OnDisable cannot find its key) leaves a dead
        // entry, and the dead entries filled the cap of LaserFire.MaxFires (round 529: "fires 24 to 24" in a test run).
        private static readonly List<int> dead = new List<int>();
        private static void Prune()
        {
            dead.Clear();
            foreach (KeyValuePair<int, ThingFire> kv in byThing) if (kv.Value == null || kv.Value.ending) dead.Add(kv.Key);
            foreach (int key in dead) byThing.Remove(key);
        }

        private GameObject thing;
        private Breakable breakable;
        private FireFx fx;
        private int fxUse; // the rig is this fire's own while its Use is this (round 527: the rigs come from a pool)
        private Vector3 offset;    // the fire's place in the thing's frame (its top)
        private float left, tick, charred;
        private AudioSource crackle;
        private readonly List<Renderer> tinted = new List<Renderer>();
        private MaterialPropertyBlock block;
        private bool ending, paper;
        private float nextTint;
        /// <summary>Things this fire set alight by the spread (the tests).</summary>
        public int Spread { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => byThing.Clear();

        public static bool IsBurning(GameObject thing) => thing != null && byThing.ContainsKey(thing.GetInstanceID());

        /// <summary>Fire on the thing, over its bounds. Null when it burns already or the cap is full (LaserFire.MaxFires).</summary>
        public static ThingFire Start(GameObject thing, Bounds bounds)
        {
            Prune();
            if (thing == null || IsBurning(thing) || byThing.Count >= LaserFire.MaxFires) return null;
            var go = new GameObject("LaserFire_" + thing.name);
            ThingFire fire = go.AddComponent<ThingFire>();
            fire.Begin(thing, bounds);
            return fire;
        }

        private void Begin(GameObject target, Bounds bounds)
        {
            thing = target;
            byThing[thing.GetInstanceID()] = this;
            breakable = thing.GetComponentInParent<Breakable>();
            left = Seconds;
            Vector3 top = new Vector3(bounds.center.x, bounds.max.y - Mathf.Min(0.12f, bounds.size.y * 0.4f), bounds.center.z);
            offset = thing.transform.InverseTransformPoint(top);
            transform.position = top;
            fx = FireFx.Take(transform, null);
            fxUse = fx.Use;
            float wide = Mathf.Max(bounds.size.x, bounds.size.z);
            fx.size = new Vector3(Mathf.Max(0.12f, bounds.size.x * 0.85f), Mathf.Clamp(bounds.size.y * 0.25f, 0.05f, 0.3f), Mathf.Max(0.12f, bounds.size.z * 0.85f));
            fx.flameHeight = Mathf.Clamp(0.3f + 0.35f * wide, 0.3f, 1f);
            fx.rate = Mathf.Clamp(8f + 12f * bounds.size.x * bounds.size.z, 8f, 30f);
            foreach (Renderer r in thing.GetComponentsInChildren<Renderer>())
                if (!(r is LineRenderer) && !(r is ParticleSystemRenderer) && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor")) tinted.Add(r);
            crackle = GlorifiedBody.Audio.Sfx.Loop(GlorifiedBody.Audio.Sfx.BurnLoop, gameObject, 0.4f);
            GlorifiedBody.Interaction.Sprinklers.FireAt(top, thing.name);
            GlorifiedBody.Rooms.Room room = GlorifiedBody.Rooms.Room.Any ? GlorifiedBody.Rooms.Room.At(top + Vector3.up * 0.1f) : null;
            paper = room != null && PaperRooms.Contains(room.id);
            LaserFire.NoteIgnited(thing);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (ending) return;
            if (thing == null || !thing.activeInHierarchy || (breakable != null && breakable.IsBroken)) { End(); return; }
            // The sprinklers stopped the fire (Sprinklers: FireFx.Stop): this fire ends with it.
            if (fx == null || fx.Use != fxUse || fx.Stopping) { End(); return; }
            transform.position = thing.transform.TransformPoint(offset);
            left -= dt;
            charred = Mathf.MoveTowards(charred, 1f, dt * 0.4f);
            if (Time.time >= nextTint)
            {
                // The char darkens slowly: ten times a second is enough (round 547: every frame cost 0.5 ms a fire in a G18 fight).
                nextTint = Time.time + 0.1f;
                Tint();
            }
            if (left <= 0f) { End(); return; }
            tick += dt;
            if (tick < TickSeconds) return;
            tick -= TickSeconds;
            if (breakable != null) breakable.Damage(DamagePerSecond * TickSeconds, DamageType.PsychicFire, transform.position, Vector3.down);
            if (paper && fx != null && !fx.Stopping) Spread += LaserFire.HeatAround(transform.position, SpreadRadius, SpreadHeatPerSecond * TickSeconds, thing);
        }

        private void Forget()
        {
            if (thing != null) { byThing.Remove(thing.GetInstanceID()); return; }
            // The thing is gone: find our own entry.
            int key = 0;
            foreach (KeyValuePair<int, ThingFire> kv in byThing) if (kv.Value == this) key = kv.Key;
            if (key != 0) byThing.Remove(key);
        }

        private void Tint()
        {
            if (block == null) block = new MaterialPropertyBlock();
            foreach (Renderer r in tinted)
            {
                if (r == null || r.sharedMaterial == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", r.sharedMaterial.GetColor("_BaseColor") * Color.Lerp(Color.white, Char, charred));
                r.SetPropertyBlock(block);
            }
        }

        private void End()
        {
            if (ending) return;
            ending = true;
            Forget();
            if (crackle != null) crackle.Stop();
            if (fx != null && fx.Use == fxUse)
            {
                fx.Stop();
                fx.transform.SetParent(null, true); // its last flames die where they are, then the rig goes back to the pool
            }
            fx = null;
            Destroy(gameObject, 2f); // the last flames die; the char stays
        }

        // The sprinklers stop a fire of the room (Sprinklers: FireFx.Stop), and the stopped FireFx turns its object off.
        private void OnDisable()
        {
            if (ending) return;
            ending = true;
            Forget();
            if (crackle != null) crackle.Stop();
            Destroy(gameObject);
        }
    }
}
