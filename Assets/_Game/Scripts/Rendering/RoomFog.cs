using GlorifiedBody.Rooms;
using UnityEngine;

namespace GlorifiedBody.Rendering
{
    /// <summary>
    /// A haze of the room's own colour while she is in that room (round 294: "we'll need more textures and fog effects to properly
    /// sell the cold"). The level has no fog (Act1Art); this turns the scene fog on with the room's colour and density when
    /// RoomTracker enters the room, and puts the old fog back when she leaves. The fixed cameras show only the room she is in,
    /// so the haze reads as the room's air. It never changes play.
    /// </summary>
    public sealed class RoomFog : MonoBehaviour
    {
        public string roomId = "W16";
        public Color colour = new Color(0.66f, 0.77f, 0.88f);
        [Range(0f, 0.2f)] public float density = 0.03f;

        private bool on;
        private bool oldFog;
        private Color oldColour;
        private FogMode oldMode;
        private float oldDensity;

        private void OnEnable() => RoomTracker.OnChanged += Changed;

        private void OnDisable()
        {
            RoomTracker.OnChanged -= Changed;
            Off();
        }

        private void Start() => Changed(null, RoomTracker.Current);

        private void Changed(Room from, Room to)
        {
            if (to != null && to.id == roomId) On();
            else Off();
        }

        private void On()
        {
            if (on) return;
            oldFog = RenderSettings.fog; oldColour = RenderSettings.fogColor; oldMode = RenderSettings.fogMode; oldDensity = RenderSettings.fogDensity;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = colour;
            RenderSettings.fogDensity = density;
            on = true;
        }

        private void Off()
        {
            if (!on) return;
            RenderSettings.fog = oldFog; RenderSettings.fogColor = oldColour; RenderSettings.fogMode = oldMode; RenderSettings.fogDensity = oldDensity;
            on = false;
        }
    }
}
