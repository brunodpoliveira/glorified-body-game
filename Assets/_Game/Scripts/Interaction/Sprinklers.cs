using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.Combat;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Interaction
{
    /// <summary>
    /// The sprinklers of one room (DEMO_PLAN §3.5 rule 4, CANON: "When she ignites an enemy, the sprinklers and the fire alarm start";
    /// round 399, Bruno: "apply the water sprinkler logic"). A victim on fire in the room, or the room's fire alarm, starts them: water
    /// falls from every head, the bell rings and the strobes of the pull stations flash for Seconds. The water makes steam on a burning
    /// body and puts out a fire of the room (drapes, crates) after QuenchSeconds. It does not shorten her burn on a victim: the damage
    /// of mk_erebus does not change. PROPOSED: the seconds, and which rooms are dry (the builder: Act1Finish.Water).
    /// Round 483: the strobes. The builder gave none, so at the first run each pull station of the room (the fire alarm model on a
    /// fire door lever, Act1Finish.Levers) gets a small white strobe that flashes while the water runs.
    /// </summary>
    public sealed class Sprinklers : MonoBehaviour
    {
        public const float Seconds = 20f, QuenchSeconds = 7f;

        [Tooltip("The heads on the ceiling.")]
        public Transform[] heads = new Transform[0];
        [Tooltip("The height of a head over the floor, metres.")]
        public float fall = 3f;
        [Tooltip("The strobes of the alarm: on and off while it rings.")]
        public GameObject[] strobes = new GameObject[0];

        private static readonly Dictionary<string, Sprinklers> byRoom = new Dictionary<string, Sprinklers>();
        private static Material streak, puff;

        public bool Running { get; private set; }
        public int Starts { get; private set; }

        private Room room;
        private readonly List<ParticleSystem> water = new List<ParticleSystem>();
        private AudioSource bell, spray;
        private float stopAt, quenchAt;
        private bool made;

        private void OnEnable()
        {
            room = GetComponentInParent<Room>();
            if (room != null) byRoom[room.id] = this;
            foreach (GameObject s in strobes) if (s != null) s.SetActive(false);
        }

        private void OnDisable()
        {
            if (room != null && byRoom.TryGetValue(room.id, out Sprinklers s) && s == this) byRoom.Remove(room.id);
            Stop();
        }

        public static Sprinklers Of(string roomId) => roomId != null && byRoom.TryGetValue(roomId, out Sprinklers s) ? s : null;

        /// <summary>A fire at the point: the sprinklers of its room start (a room with none stays dry).</summary>
        public static void FireAt(Vector3 at, string cause)
        {
            Room r = Room.Any ? Room.At(at + Vector3.up * 0.1f) : null;
            Sprinklers s = r != null ? Of(r.id) : null;
            if (s != null) s.Run(cause);
        }

        public void Run(string cause)
        {
            stopAt = Time.time + Seconds;
            if (Running) return;
            Running = true;
            Starts++;
            quenchAt = Time.time + QuenchSeconds;
            Make();
            if (strobes.Length == 0) strobes = MakeStrobes();
            foreach (ParticleSystem p in water) if (p != null) p.Play(true);
            bell = Sfx.Loop(Sfx.FireAlarmBell, gameObject, 0.5f);
            spray = Sfx.Loop(Sfx.Sprinklers, gameObject, 0.7f);
            RunTelemetry.Event("sprinklers", (room != null ? room.id : "-") + ":" + cause);
        }

        public void Stop()
        {
            if (!Running) return;
            Running = false;
            foreach (ParticleSystem p in water) if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (bell != null) Destroy(bell);
            if (spray != null) Destroy(spray);
            bell = spray = null;
            foreach (GameObject s in strobes) if (s != null) s.SetActive(false);
        }

        private float nextWet;

        private void Update()
        {
            if (!Running) return;
            if (Time.time >= stopAt) { Stop(); return; }
            bool flash = Time.time % 1f < 0.12f;
            foreach (GameObject s in strobes) if (s != null && s.activeSelf != flash) s.SetActive(flash);
            if (Time.time < nextWet) return;
            nextWet = Time.time + 0.5f;
            for (int i = FireFx.Live.Count - 1; i >= 0; i--)
            {
                FireFx fire = FireFx.Live[i];
                if (fire == null || room == null || !room.Contains(fire.transform.position + Vector3.up * 0.1f, 0.2f)) continue;
                fire.Wet(1f);
                if (Time.time >= quenchAt && fire.GetComponentInParent<BurningStatus>() == null) fire.Stop(); // a fire of the room
            }
        }

        private void Make()
        {
            if (made) return;
            made = true;
            if (streak == null) streak = Resources.Load<Material>("Effects/Fx/M_Fx_streak");
            if (puff == null) puff = Resources.Load<Material>("Effects/Fx/M_Fx_puff");
            foreach (Transform head in heads)
            {
                if (head == null) continue;
                // The spray: a wide cone of streaks that falls.
                ParticleSystem p = New(head, "Spray", streak, 220);
                ParticleSystem.MainModule m = p.main;
                m.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
                m.gravityModifier = 1f;
                m.startLifetime = Mathf.Sqrt(2f * fall / 9.81f) * 0.86f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.009f, 0.018f);
                m.startColor = new Color(0.82f, 0.9f, 1f, 0.34f);
                ParticleSystem.EmissionModule e = p.emission;
                e.rateOverTime = 240f;
                ParticleSystem.ShapeModule s = p.shape;
                s.shapeType = ParticleSystemShapeType.Cone;
                s.angle = 62f;
                s.radius = 0.02f;
                s.rotation = new Vector3(90f, 0f, 0f); // down
                ParticleSystemRenderer r = p.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.035f;
                r.lengthScale = 2f;
                // The splash on the floor, and a thin mist over it.
                ParticleSystem splash = New(head, "Splash", streak, 120);
                m = splash.main;
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
                m.gravityModifier = 1f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.3f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.016f);
                m.startColor = new Color(0.85f, 0.92f, 1f, 0.4f);
                e = splash.emission;
                e.rateOverTime = 180f;
                s = splash.shape;
                s.shapeType = ParticleSystemShapeType.Circle;
                s.radius = 1.5f;
                s.position = new Vector3(0f, -fall + 0.02f, 0f);
                s.rotation = new Vector3(-90f, 0f, 0f);
                s.randomDirectionAmount = 0.5f;
                ParticleSystem mist = New(head, "Mist", puff, 24);
                m = mist.main;
                m.startSpeed = 0.1f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                m.startColor = new Color(0.8f, 0.86f, 0.95f, 0.06f);
                e = mist.emission;
                e.rateOverTime = 6f;
                s = mist.shape;
                s.shapeType = ParticleSystemShapeType.Circle;
                s.radius = 1.4f;
                s.position = new Vector3(0f, -fall + 0.35f, 0f);
                s.rotation = new Vector3(-90f, 0f, 0f);
                ParticleSystem.ColorOverLifetimeModule c = mist.colorOverLifetime;
                c.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
                c.color = g;
            }
        }

        /// <summary>A strobe on each pull station of the room: a white dot on the front of the alarm model (round 483).</summary>
        private GameObject[] MakeStrobes()
        {
            if (room == null) return new GameObject[0];
            if (puffDot == null) puffDot = Resources.Load<Material>("Effects/Fx/M_Fx_dot");
            var made = new List<GameObject>();
            foreach (DoorLever lever in room.GetComponentsInChildren<DoorLever>(true))
            {
                Transform model = lever.transform.Find("Alarm_Model");
                if (model == null || puffDot == null) continue;
                Bounds b = new Bounds(model.position, Vector3.zero);
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Strobe";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(model, true);
                Vector3 front = lever.transform.forward;
                go.transform.position = new Vector3(b.center.x, b.max.y + 0.06f, b.center.z) + front * (Vector3.Dot(b.extents, new Vector3(Mathf.Abs(front.x), 0f, Mathf.Abs(front.z))) + 0.01f);
                go.transform.rotation = Quaternion.LookRotation(-front, Vector3.up);
                go.transform.localScale = Vector3.one;
                go.transform.localScale = new Vector3(0.22f / Mathf.Max(0.001f, go.transform.lossyScale.x), 0.22f / Mathf.Max(0.001f, go.transform.lossyScale.y), 1f);
                Renderer qr = go.GetComponent<Renderer>();
                qr.sharedMaterial = puffDot;
                qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                qr.receiveShadows = false;
                go.SetActive(false);
                made.Add(go);
            }
            return made.ToArray();
        }

        private static Material puffDot;

        private ParticleSystem New(Transform head, string name, Material material, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(head, false);
            go.transform.rotation = Quaternion.identity;
            ParticleSystem p = go.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = p.main;
            m.loop = true;
            m.playOnAwake = false;
            m.maxParticles = max;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.scalingMode = ParticleSystemScalingMode.Local;
            ParticleSystemRenderer r = p.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            water.Add(p);
            return p;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            byRoom.Clear();
            streak = puff = puffDot = null;
        }
    }
}
