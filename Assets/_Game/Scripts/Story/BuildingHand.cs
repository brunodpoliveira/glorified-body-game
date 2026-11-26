using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Audio;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Rooms;

namespace GlorifiedBody.Story
{
    /// <summary>
    /// The building's hand (DEMO_PLAN §11, CANON round 58: small touches; the details PROPOSED, the game agent picks the rooms and
    /// the timings). Azoth runs the heat, the air and the lights, and uses them on her softly:
    /// - a light flickers over the door it wants her to take: she stays LingerOnWay seconds in a room of the main way, and a lamp over
    ///   the doorway to the next room of the way she has not seen flickers, with the buzz (light_buzz);
    /// - the vents hum louder when she turns the wrong way: she steps from a room of the main way into a side room (vent_swell);
    /// - a side room she lingers in goes cold: after LingerInSide seconds the vents swell again and the room's lamps turn a cold
    ///   blue; they come back when she leaves.
    /// No touch locks a door, blocks a way or leaves her in the dark. The main way: Act1Playthrough.Way (the walk of the beats).
    /// Off in a cutscene and in a scene with no rooms. Numbers PROPOSED.
    /// </summary>
    public sealed class BuildingHand : MonoBehaviour
    {
        public static float LingerOnWay = 20f, LingerInSide = 25f, FlickerSeconds = 2.5f, ColdShare = 0.4f;
        public static readonly Color Cold = new Color(0.62f, 0.8f, 1f);
        /// <summary>Off: the walk bot and the tests that do not want it.</summary>
        public static bool Enabled = true;

        public static int Flickers { get; private set; }
        public static int Swells { get; private set; }
        public static string LastDoorTo { get; private set; } = "";
        public static string ColdRoom { get; private set; } = "";

        private static BuildingHand instance;
        private static HashSet<string> way;
        private Room room;
        private float stayed;
        private bool nudged;
        private readonly List<(Light light, Color colour)> cooled = new List<(Light, Color)>();

        public static bool OnTheWay(string id)
        {
            if (way == null) way = new HashSet<string>(GlorifiedBody.Automation.Act1Playthrough.Way);
            return way.Contains(id);
        }

        // BeforeSceneLoad: after RoomTracker clears its listeners (SubsystemRegistration).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            Flickers = 0; Swells = 0; LastDoorTo = ""; ColdRoom = ""; Enabled = true;
            RoomTracker.OnChanged -= Changed;
            RoomTracker.OnChanged += Changed;
        }

        private static void Changed(Room from, Room to)
        {
            if (!Enabled || to == null) return;
            if (instance == null)
            {
                var go = new GameObject("[BuildingHand]");
                instance = go.AddComponent<BuildingHand>();
            }
            instance.Enter(from, to);
        }

        private void Enter(Room from, Room to)
        {
            Warm();
            room = to;
            stayed = 0f;
            nudged = false;
            // The wrong turn: from the way into a side room.
            if (from != null && OnTheWay(from.id) && !OnTheWay(to.id) && !CutscenePlayer.IsPlaying) Swell(to, 0.6f, "the wrong turn");
        }

        private void Update()
        {
            if (!Enabled || room == null || nudged || CutscenePlayer.IsPlaying) return;
            // Only the time she is really here: not the time in another window (round 399, "everytime i alt tab back then in the lighting changes").
            if (Application.isFocused || Application.isBatchMode) stayed += Time.deltaTime;
            float stay = stayed;
            if (OnTheWay(room.id))
            {
                if (stay < LingerOnWay) return;
                nudged = true;
                foreach (Room.Exit e in room.exits)
                {
                    if (!OnTheWay(e.to) || RoomTracker.WasIn(e.to) || e.to == "HT") continue;
                    StartCoroutine(Flicker(room, e));
                    break;
                }
            }
            else if (stay >= LingerInSide)
            {
                nudged = true;
                Swell(room, 1f, "the room goes cold");
                StartCoroutine(Chill(room));
            }
        }

        private static void Swell(Room r, float volume, string why)
        {
            Swells++;
            Sfx.Play(Sfx.VentSwell, r.Centre + Vector3.up * Mathf.Min(2.6f, r.height - 0.3f), volume);
            RunTelemetry.Event("building_hand", $"{r.id}: {why}");
        }

        /// <summary>A lamp over the doorway, inside the room, flickers with the buzz, then goes.</summary>
        private IEnumerator Flicker(Room r, Room.Exit e)
        {
            Flickers++;
            LastDoorTo = e.to;
            RunTelemetry.Event("building_hand", $"{r.id}: the light over the door to {e.to}");
            Vector3 at = r.transform.position + e.mouth - e.outward * 0.35f + Vector3.up * Mathf.Min(2.4f, r.height - 0.2f);
            var go = new GameObject("Hand_Flicker_" + e.to);
            go.transform.position = at;
            Light lamp = go.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 3.5f;
            lamp.color = new Color(1f, 0.93f, 0.8f);
            lamp.shadows = LightShadows.None;
            lamp.renderingLayerMask = (int)GlorifiedBody.Rendering.Darkness.LitLayer;
            Sfx.Play(Sfx.LightBuzz, at, 0.8f);
            float t0 = Time.time;
            while (Time.time - t0 < FlickerSeconds && room == r)
            {
                float n = Mathf.PerlinNoise((Time.time - t0) * 9f, 0.37f);
                lamp.intensity = n > 0.45f ? 2.2f * n : 0.1f;
                yield return null;
            }
            Destroy(go);
        }

        /// <summary>The room's lamps turn a cold blue over four seconds (the heat goes off; nothing goes dark).</summary>
        private IEnumerator Chill(Room r)
        {
            ColdRoom = r.id;
            cooled.Clear();
            foreach (Light l in r.GetComponentsInChildren<Light>())
                if (l.enabled) cooled.Add((l, l.color));
            float t0 = Time.time;
            while (room == r && Time.time - t0 < 4f)
            {
                float k = (Time.time - t0) / 4f * ColdShare;
                foreach ((Light l, Color c) in cooled) if (l != null) l.color = Color.Lerp(c, Cold, k);
                yield return null;
            }
        }

        /// <summary>She left the cold room: its lamps come back.</summary>
        private void Warm()
        {
            StopAllCoroutines();
            foreach ((Light l, Color c) in cooled) if (l != null) l.color = c;
            cooled.Clear();
            ColdRoom = "";
            foreach (Transform t in transform) Destroy(t.gameObject);
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l != null && l.name.StartsWith("Hand_Flicker_")) Destroy(l.gameObject);
        }

        /// <summary>The cold colour of the room's lamps now (the tests): the share of the way to Cold of the first lamp.</summary>
        public static float ChillOf(Room r)
        {
            if (instance == null) return 0f;
            foreach ((Light l, Color c) in instance.cooled)
                if (l != null && l.transform.IsChildOf(r.transform))
                {
                    Color now = l.color;
                    float d = Vector3.Distance(new Vector3(c.r, c.g, c.b), new Vector3(Cold.r, Cold.g, Cold.b));
                    return d < 0.001f ? 0f : Vector3.Distance(new Vector3(c.r, c.g, c.b), new Vector3(now.r, now.g, now.b)) / d;
                }
            return 0f;
        }
    }
}
