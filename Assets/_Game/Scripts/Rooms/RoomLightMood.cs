using System.Collections.Generic;
using GlorifiedBody.Destruction;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Rooms
{
    /// <summary>
    /// The mood of a room's light, lit or broken (round 449: "breaking the light will make a substantial change in the mood of the room";
    /// W16, rounds 452 and 454). The room is broken when brokenShare of its breakable lamps are dark. Then the lamps of litOnly go off, the
    /// lamps and objects of brokenOnly come on (an emergency lamp, the light through a door), the glowing parts of the room drop to
    /// brokenGlow of their light, and while she is in the room the ambient light is brokenAmbient. Lit, the glowing parts keep litGlow.
    /// The room cull still decides what is drawn: a brokenOnly lamp is on only while the room is drawn. A broken room stays broken.
    /// </summary>
    [DefaultExecutionOrder(700)]
    public sealed class RoomLightMood : MonoBehaviour
    {
        public Room room;
        public BreakableLight[] lamps = new BreakableLight[0];
        [Range(0.1f, 1f)] public float brokenShare = 0.75f;
        [Tooltip("Lamps on while the room is lit (the room cull may still take them away): off when it is broken.")]
        public Light[] litOnly = new Light[0];
        [Tooltip("Lamps that come on when the room is broken.")]
        public Light[] brokenOnly = new Light[0];
        [Tooltip("Objects shown only when the room is broken (the lens of the emergency lamp).")]
        public GameObject[] brokenObjects = new GameObject[0];
        [Tooltip("Objects shown only while the room is lit (the floor mist: its particles take no light, so in the dark they glow).")]
        public GameObject[] litObjects = new GameObject[0];
        [Tooltip("The haze of the room (RoomFog): its colour takes no light either, so it goes dark with the room.")]
        public GlorifiedBody.Rendering.RoomFog fog;
        public Color brokenFogColour = new Color(0.02f, 0.05f, 0.06f);
        [Tooltip("The glow of the room's glowing parts (not the lamp panels), lit and broken, as a share of their own.")]
        public float litGlow = 1f, brokenGlow = 0.03f;
        public Color brokenAmbient = new Color(0.012f, 0.035f, 0.042f);

        private readonly List<(Renderer r, int slot, Color glow)> glows = new List<(Renderer, int, Color)>();
        private MaterialPropertyBlock block;
        private float next;
        private bool ambientOn;
        private Color savedLight;
        private SphericalHarmonicsL2 savedProbe;
        private AmbientMode savedMode;
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        public bool Broken { get; private set; }

        private void Start()
        {
            if (room == null) room = GetComponentInParent<Room>();
            var skip = new HashSet<Renderer>();
            foreach (GameObject o in brokenObjects) if (o != null) foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) skip.Add(r);
            foreach (BreakableLight b in lamps) if (b != null) foreach (Renderer r in b.GetComponentsInChildren<Renderer>(true)) skip.Add(r);
            if (room != null)
                foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true))
                {
                    if (skip.Contains(r)) continue;
                    Material[] ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        Material m = ms[i];
                        if (m == null || !m.IsKeywordEnabled("_EMISSION") || !m.HasProperty(Emission) || m.name.Contains("light_panel")) continue;
                        glows.Add((r, i, m.GetColor(Emission)));
                    }
                }
            foreach (GameObject o in brokenObjects) if (o != null) o.SetActive(false);
            foreach (Light l in brokenOnly) if (l != null) l.enabled = false;
            Glow(litGlow);
        }

        private void LateUpdate()
        {
            if (!Broken && Time.time >= next)
            {
                next = Time.time + 0.25f;
                int dark = 0, all = 0;
                foreach (BreakableLight b in lamps) { if (b == null) continue; all++; if (b.IsDark) dark++; }
                if (all > 0 && dark >= Mathf.CeilToInt(brokenShare * all)) Break();
            }
            if (!Broken) return;
            bool drawn = room == null || RoomTracker.IsDrawn(room);
            foreach (Light l in litOnly) if (l != null && l.enabled) l.enabled = false;
            foreach (Light l in brokenOnly) if (l != null && l.enabled != drawn) l.enabled = drawn;
            Ambient(room != null && RoomTracker.Current == room);
        }

        /// <summary>The room goes to its broken mood now (the lamps, the tests).</summary>
        public void Break()
        {
            if (Broken) return;
            Broken = true;
            foreach (GameObject o in brokenObjects) if (o != null) o.SetActive(true);
            foreach (GameObject o in litObjects) if (o != null) o.SetActive(false);
            if (fog != null)
            {
                fog.colour = brokenFogColour;
                if (room != null && RoomTracker.Current == room && RenderSettings.fog) RenderSettings.fogColor = brokenFogColour;
            }
            Glow(brokenGlow);
            Debug.Log($"[RoomLightMood] {(room != null ? room.id : name)}: broken");
        }

        private void Glow(float share)
        {
            if (glows.Count == 0) return;
            block ??= new MaterialPropertyBlock();
            foreach ((Renderer r, int slot, Color glow) in glows)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block, slot);
                block.SetColor(Emission, glow * share);
                r.SetPropertyBlock(block, slot);
            }
        }

        private void Ambient(bool on)
        {
            if (on == ambientOn) return;
            ambientOn = on;
            if (on)
            {
                savedMode = RenderSettings.ambientMode;
                savedLight = RenderSettings.ambientLight;
                savedProbe = RenderSettings.ambientProbe;
                var sh = new SphericalHarmonicsL2();
                sh.AddAmbientLight(brokenAmbient);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = brokenAmbient;
                RenderSettings.ambientProbe = sh;
            }
            else
            {
                RenderSettings.ambientMode = savedMode;
                RenderSettings.ambientLight = savedLight;
                RenderSettings.ambientProbe = savedProbe;
            }
        }

        private void OnDisable() => Ambient(false);
    }
}
