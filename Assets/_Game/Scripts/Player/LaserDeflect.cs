using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Characters;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Rendering;
using GlorifiedBody.Spectacle;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// The laser deflect (rounds 407 and 408). mk_orzabal cannot return a laser stream, only bend it. The input is the one
    /// that returns a bullet or a grenade (round 408: "the same as the reflect bullet/grenade"): the defend key with mk_orzabal.
    /// A press (or the key held) while a stream is on her raises a dome of force in front of her palms; the key held keeps it
    /// up, and the release lets it fall. The look is the Akira frame (reference/characters/akira_laser_deflect_tetsuo.png): a
    /// gold dome, the stream bends along its curve and flies off to the sides, never back to the shooter; her feet slide back,
    /// the floor cracks and throws debris behind her.
    ///
    /// The geometry: a sphere of DomeRadius whose centre is DomeAhead in front of her chest, toward the stream's muzzle. The cap
    /// faces the muzzle out to CapAngle. The stream meets the cap and follows the sphere in two strands, one on each side of the
    /// contact (the side of the contact, else her right and her left), to the rim; there each strand leaves at ExitSpread past
    /// the line of the rim, away from the muzzle (LaserStream draws and casts them). The strands are hers, as a returned bullet:
    /// they burn what they strike and never strike her.
    ///
    /// The cost: RaiseCost at the raise (a bullet's catch), then MkPerSecond while the dome bends a stream (no guard rails: the
    /// MK is spent). Out of MK the dome breaks and the stream reaches her. While the dome is up she does not walk, she turns to
    /// the stream, and she slides back up to MaxSlide. PsychicPowers calls Tick each frame. Numbers PROPOSED.
    ///
    /// The parry (Bruno, 2026-12-02, Parry): a defend press at most Parry.Window before the stream starts, with any power. The
    /// dome rises in the frame the stream starts and stays up for the whole stream with no key held. It costs no MK, she keeps
    /// her feet and her walk (no lock, no slide), and the strands go where they go in the paid deflect. A press outside the
    /// window is the paid deflect above (mk_orzabal only).
    /// </summary>
    public sealed class LaserDeflect : MonoBehaviour
    {
        public const float DomeRadius = 0.85f;     // m
        public const float DomeAhead = 0.5f;       // m from her chest to the centre of the sphere
        public const float CapAngle = 72f;         // degrees from the axis to the rim
        public const float ExitSpread = 38f;       // degrees from the rim's line, out to the side
        public const float RaiseCost = PsychicPowers.CatchNalconCost; // as the catch of a bullet
        public const float MkPerSecond = 4f;       // while it bends a stream: a full stream costs 10 + 20
        public const float MinSeconds = 0.35f;     // a tap keeps it up this long
        public const float SlideSpeed = 0.3f;      // m/s back, while it bends a stream
        public const float MaxSlide = 1.1f;        // m over one raise
        public const float GoneAfter = 0.25f;      // s with no stream on it, and it falls
        public static readonly Color Gold = new Color(1f, 0.7f, 0.24f, 1f);

        private Material material;
        private GameObject dome;
        private Light glow;
        private float raisedAt = -10f, pressUntil = -10f, lastBent = -10f, slid, nextDebris, fade;
        private bool wantedNow, blockedTillRelease;
        private Vector3 axis = Vector3.forward, source;
        private CharacterController body;
        private TankController lockedTank;
        private AudioSource hum;

        /// <summary>The dome is up.</summary>
        public bool Up { get; private set; }
        /// <summary>The dome of a parry: free, held up by the stream, not by the key.</summary>
        public bool Parried { get; private set; }
        /// <summary>The muzzle of the stream it faces.</summary>
        public Vector3 Source => source;
        /// <summary>The sphere's centre and its axis (to the muzzle).</summary>
        public Vector3 Centre => Chest + axis * DomeAhead;
        public Vector3 Axis => axis;
        /// <summary>Frames in which it bent a stream, and the raises (the tests and the bots).</summary>
        public int BentFrames { get; private set; }
        public int Raises { get; private set; }
        public float Slid => slid;
        public Vector3 LastContact { get; private set; }

        private Vector3 Chest => transform.position + Vector3.up * Body.ChestHeight;

        public static LaserDeflect Of(GameObject her) => her.GetComponent<LaserDeflect>() ?? her.AddComponent<LaserDeflect>();

        private void Awake() => body = GetComponent<CharacterController>();

        /// <summary>
        /// The input of this frame (PsychicPowers). pressed: the defend key went down; held: it is down; orzabal: mk_orzabal is
        /// selected. Returns a result for the HUD ("deflect", "no_nalcon") or null.
        /// </summary>
        public string Tick(bool pressed, bool held, bool orzabal, PsychicStats stats, TankController tank, bool dead)
        {
            float now = Time.time;
            if (!held) blockedTillRelease = false;
            if (pressed && orzabal) pressUntil = now + PsychicPowers.CatchBuffer;
            wantedNow = orzabal && !dead && !blockedTillRelease && (held || now <= pressUntil);
            GlorifiedBody.Enemy.LaserStream stream = GlorifiedBody.Enemy.LaserStream.OnHer(transform);
            if (!Up)
            {
                if (!wantedNow || stream == null) return null;
                return Raise(stream, stats, tank);
            }
            if (Parried)
            {
                // Up while a stream bends on it, whatever the key and the power.
                if (dead || now - lastBent >= GoneAfter + MinSeconds) Drop();
                else if (stream != null) Face(stream.Origin, null);
                return null;
            }
            bool keep = orzabal && !dead && (held || now < raisedAt + MinSeconds) && now - lastBent < GoneAfter + MinSeconds;
            if (!keep)
            {
                Drop();
                return null;
            }
            if (stream != null) Face(stream.Origin, tank);
            return null;
        }

        /// <summary>A stream starts: the dome rises in the same frame when she wants it (the key held, a press in its buffer).</summary>
        public void OnStreamStart(GlorifiedBody.Enemy.LaserStream stream)
        {
            if (Up) return;
            Parry parry = GetComponent<Parry>();
            if (parry != null && parry.TakeLaser(stream))
            {
                RaiseParried(stream);
                GetComponent<PsychicPowers>()?.ReportDeflect("parry_laser");
                return;
            }
            if (!wantedNow) return;
            PsychicStats stats = GetComponent<PsychicStats>();
            if (stats == null) return;
            string r = Raise(stream, stats, GetComponent<TankController>());
            if (r != null) GetComponent<PsychicPowers>()?.ReportDeflect(r);
        }

        private string Raise(GlorifiedBody.Enemy.LaserStream stream, PsychicStats stats, TankController tank)
        {
            if (!stats.TrySpendMk(PowerKind.Telekinesis, RaiseCost))
            {
                blockedTillRelease = true; // one notice; the key must rise first
                pressUntil = -10f;
                return "no_nalcon";
            }
            Up = true;
            Raises++;
            raisedAt = lastBent = Time.time;
            slid = 0f;
            fade = 0f;
            if (tank != null && lockedTank == null) { tank.LockMovement(true); lockedTank = tank; }
            Face(stream.Origin, tank);
            Show(true);
            if (hum == null) hum = GlorifiedBody.Audio.Sfx.Loop(DeflectSfx, gameObject, 0.8f);
            else if (!hum.isPlaying) hum.Play();
            GlorifiedBody.Audio.Sfx.Play(RaiseSfx, Centre, 0.9f);
            RunTelemetry.Event("laser_deflect_up", stream.name);
            return "deflect";
        }

        /// <summary>The parry: the dome rises for free, with no lock on her feet.</summary>
        private void RaiseParried(GlorifiedBody.Enemy.LaserStream stream)
        {
            Up = true;
            Parried = true;
            Raises++;
            raisedAt = lastBent = Time.time;
            slid = 0f;
            fade = 0f;
            Face(stream.Origin, null);
            Show(true);
            if (hum == null) hum = GlorifiedBody.Audio.Sfx.Loop(DeflectSfx, gameObject, 0.8f);
            else if (!hum.isPlaying) hum.Play();
            GlorifiedBody.Audio.Sfx.Play(RaiseSfx, Centre, 0.9f);
            RunTelemetry.Event("laser_deflect_up", stream.name + " parry");
        }

        public const string DeflectSfx = "laser_deflect", RaiseSfx = "catch";

        /// <summary>The dome falls (the release, no stream, no MK, a hit that ends it).</summary>
        public void Drop()
        {
            if (!Up) return;
            Up = false;
            Parried = false;
            if (lockedTank != null) { lockedTank.LockMovement(false); lockedTank = null; }
            if (hum != null) hum.Stop();
            RunTelemetry.Event("laser_deflect_down", $"{BentFrames} frames, slid {slid:0.00} m");
        }

        private void Face(Vector3 muzzle, TankController tank)
        {
            source = muzzle;
            Vector3 to = muzzle - Chest;
            if (to.sqrMagnitude < 0.01f) return;
            Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
            // The axis points at the muzzle, its pitch held inside 35 degrees (a shooter on a gallery).
            float pitch = Mathf.Clamp(Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg, -35f, 35f);
            Vector3 f = flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward;
            axis = (Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, f).normalized) * f).normalized;
            if (tank != null) tank.FaceTowards(muzzle, 540f);
        }

        /// <summary>
        /// The ray meets the cap: the distance along the ray and the contact point. A ray that passes beside the dome or meets
        /// the sphere outside the cap goes on.
        /// </summary>
        public bool Catches(Vector3 from, Vector3 dir, float length, out float distance, out Vector3 point)
        {
            distance = 0f;
            point = Vector3.zero;
            if (!Up) return false;
            Vector3 c = Centre, oc = from - c;
            float b = Vector3.Dot(oc, dir), cc = oc.sqrMagnitude - DomeRadius * DomeRadius;
            float disc = b * b - cc;
            if (disc < 0f) return false;
            float t = -b - Mathf.Sqrt(disc);
            if (t <= 0f || t > length) return false;
            Vector3 p = from + dir * t;
            if (Vector3.Angle(p - c, axis) > CapAngle) return false;
            distance = t;
            point = p;
            return true;
        }

        /// <summary>
        /// The two strands of a stream that meets the cap at the contact: each one an arc on the sphere to the rim (arcPoints
        /// points from the contact), then the way out. The way out always leads away from the muzzle (its line along the axis
        /// is negative): never back to the shooter.
        /// </summary>
        public void Bend(Vector3 contact, List<Vector3> arcA, List<Vector3> arcB, out Vector3 outA, out Vector3 outB, int arcPoints = 9)
        {
            Vector3 c = Centre;
            Vector3 p = (contact - c).normalized;
            Vector3 off = p - axis * Vector3.Dot(p, axis);
            Vector3 right = Vector3.Cross(Vector3.up, axis).normalized;
            if (right.sqrMagnitude < 0.01f) right = transform.right;
            // The side of the contact; near the middle, her right a little up (the Akira frame: they part up and down too).
            Vector3 sideA = off.magnitude > 0.12f ? off.normalized : (right * 0.94f + Vector3.up * 0.34f).normalized;
            // The other strand goes the other way, a little turned so the two do not mirror.
            Vector3 sideB = Quaternion.AngleAxis(160f, axis) * sideA;
            outA = Arc(c, p, sideA, arcA, arcPoints);
            outB = Arc(c, p, sideB, arcB, arcPoints);
            LastContact = contact;
            lastBent = Time.time;
            BentFrames++;
        }

        private Vector3 Arc(Vector3 c, Vector3 p, Vector3 side, List<Vector3> into, int n)
        {
            float rim = CapAngle * Mathf.Deg2Rad;
            Vector3 exit = axis * Mathf.Cos(rim) + side * Mathf.Sin(rim);
            into.Clear();
            for (int i = 0; i < n; i++)
            {
                float k = n > 1 ? i / (float)(n - 1) : 1f;
                into.Add(c + Vector3.Slerp(p, exit, k) * DomeRadius);
            }
            // The rim's line (the tangent along the meridian) is -sin(rim) axis + cos(rim) side; turn it out by ExitSpread.
            float beta = (90f - CapAngle + ExitSpread) * Mathf.Deg2Rad;
            return (-axis * Mathf.Cos(beta) + side * Mathf.Sin(beta)).normalized;
        }

        /// <summary>
        /// The stream bends on it this frame (LaserStream): the MK of the frame, the slide, the debris behind her feet and the
        /// light at the contact. False: out of MK, and the dome broke.
        /// </summary>
        public bool Bending(float dt, Vector3 contact)
        {
            PsychicStats stats = GetComponent<PsychicStats>();
            if (!Parried && stats != null && !stats.TrySpendMk(PowerKind.Telekinesis, MkPerSecond * dt))
            {
                Drop();
                blockedTillRelease = true;
                GetComponent<PsychicPowers>()?.ReportDeflect("no_nalcon");
                return false;
            }
            if (material != null)
            {
                material.SetVector("_HitPoint", contact);
                material.SetFloat("_HitStrength", 1f);
            }
            if (glow != null)
            {
                glow.transform.position = contact - axis * 0.2f;
                glow.intensity = 3.2f + 1.5f * Mathf.PerlinNoise(Time.time * 15f, 2f);
            }
            Vector3 back = -Vector3.ProjectOnPlane(axis, Vector3.up).normalized;
            if (!Parried && slid < MaxSlide && body != null && body.enabled)
            {
                float step = Mathf.Min(SlideSpeed * dt, MaxSlide - slid);
                body.Move(back * step);
                slid += step;
            }
            if (Time.time >= nextDebris)
            {
                nextDebris = Time.time + 0.14f;
                if (!Parried) // the slide throws the floor up behind her heels; a parry has no slide
                {
                    Vector3 heel = transform.position + back * 0.25f + Vector3.up * 0.03f;
                    Vector3 kick = (back + Vector3.up * 0.8f).normalized;
                    SpectacleFx.Debris(heel, kick, new Color(0.9f, 0.88f, 0.84f, 0.75f), 3, 0.55f);
                    SpectacleFx.Chips(heel, kick, 2, new Color(0.62f, 0.6f, 0.57f), new Color(0.48f, 0.46f, 0.44f));
                    if (slid < MaxSlide - 0.01f && Random.value < 0.5f) LaserScorch.Crack(new Vector3(heel.x, transform.position.y, heel.z), Vector3.up, Random.Range(0.45f, 0.7f));
                }
                SpectacleRig rig = SpectacleRig.Get();
                for (int i = 0; i < 3; i++)
                    SpectacleRig.Emit(rig.Spark, contact, (Vector3.Slerp(-axis, Random.onUnitSphere, 0.6f)).normalized * Random.Range(2f, 6f), Random.Range(0.012f, 0.025f), Random.Range(0.2f, 0.5f), Gold);
            }
            return true;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            fade = Mathf.MoveTowards(fade, Up ? 1f : 0f, dt * (Up ? 9f : 5f));
            if (dome == null) { if (fade > 0f) Show(true); else return; }
            bool shown = fade > 0.001f;
            if (dome.activeSelf != shown) dome.SetActive(shown);
            if (!shown) return;
            dome.transform.SetPositionAndRotation(Centre, Quaternion.LookRotation(axis, Vector3.up));
            float pop = Up ? Mathf.SmoothStep(0.6f, 1f, Mathf.Clamp01((Time.time - raisedAt) / 0.12f)) : 1f + (1f - fade) * 0.15f;
            dome.transform.localScale = Vector3.one * (DomeRadius * pop);
            if (material != null)
            {
                material.SetFloat("_Fade", fade * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 11f, 5f)));
                material.SetFloat("_HitStrength", Mathf.MoveTowards(material.GetFloat("_HitStrength"), 0f, dt * 3f));
            }
            if (glow != null)
            {
                glow.enabled = fade > 0.05f;
                if (Time.time - lastBent > 0.1f) glow.intensity = Mathf.MoveTowards(glow.intensity, 1.4f * fade, dt * 10f);
            }
        }

        private void Show(bool on)
        {
            if (dome == null)
            {
                dome = new GameObject("[LaserDome]");
                dome.layer = gameObject.layer;
                dome.AddComponent<MeshFilter>().sharedMesh = CapMesh();
                var r = dome.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                Shader shader = Resources.Load<Shader>("Shaders/GB_ForceDome");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                material = new Material(shader) { name = "M_LaserDome" };
                material.SetColor("_Color", Gold);
                r.sharedMaterial = material;
                var lightGo = new GameObject("DomeLight");
                lightGo.transform.SetParent(dome.transform, false);
                glow = lightGo.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = Gold;
                glow.range = 4.5f;
                glow.shadows = LightShadows.None;
            }
            dome.SetActive(on);
        }

        private static Mesh cap;

        // The cap of a unit sphere round +z out to CapAngle, both faces drawn by the shader. v: 0 at the axis, 1 at the rim.
        private static Mesh CapMesh()
        {
            if (cap != null) return cap;
            const int rings = 14, segs = 40;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float rim = CapAngle * Mathf.Deg2Rad;
            for (int i = 0; i <= rings; i++)
            {
                float th = rim * i / rings;
                for (int j = 0; j <= segs; j++)
                {
                    float ph = Mathf.PI * 2f * j / segs;
                    var n = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th));
                    verts.Add(n);
                    normals.Add(n);
                    uvs.Add(new Vector2(j / (float)segs, i / (float)rings));
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a = i * (segs + 1) + j, b = a + segs + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            cap = new Mesh { name = "LaserDomeCap" };
            cap.SetVertices(verts);
            cap.SetNormals(normals);
            cap.SetUVs(0, uvs);
            cap.SetTriangles(tris, 0);
            cap.RecalculateBounds();
            return cap;
        }

        private void OnDisable() => Drop();

        private void OnDestroy()
        {
            if (dome != null) Destroy(dome);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => cap = null;
    }
}
