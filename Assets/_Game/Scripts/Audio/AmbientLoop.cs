using UnityEngine;

namespace GlorifiedBody.Audio
{
    /// <summary>
    /// A steady sound of a thing in the world (round 290, Bruno: "add the final sound effects"): the hum of a live console, a
    /// shower that runs. One looping Sfx event on this object (Sfx.Loop: the SFX channel, the shared 3D curve). It stops when the
    /// object is off (a culled room, a broken console) and starts again when it is on.
    /// </summary>
    public sealed class AmbientLoop : MonoBehaviour
    {
        public string key = Sfx.ConsoleHum;
        [Range(0f, 1f)] public float volume = 0.5f;
        private AudioSource source;

        private void OnEnable()
        {
            if (source == null) source = Sfx.Loop(key, gameObject, volume);
            else source.Play();
        }

        private void OnDisable()
        {
            if (source != null) source.Stop();
        }
    }
}
