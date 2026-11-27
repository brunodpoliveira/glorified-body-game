using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace GlorifiedBody.Automation
{
    /// <summary>
    /// The game's sound for a recorded clip (2026-11-26, the T70 Guard's final pass): Unity's AudioRenderer mixes the game's
    /// audio for each captured frame (Time.captureFramerate, FrameRecorder), and End() writes it as a 16-bit WAV beside the
    /// frames (runs/&lt;id&gt;/frames/&lt;clip&gt;.wav). ffmpeg joins the frames and the WAV. In a batch run with no sound device
    /// the mix can come back silent: End() logs the peak, so the caller sees it.
    /// </summary>
    [DefaultExecutionOrder(10001)]
    public sealed class AudioCapture : MonoBehaviour
    {
        private readonly List<float> samples = new List<float>();
        private string path;
        private int channels;

        public bool Capturing => path != null;
        public float Peak { get; private set; }
        public float Seconds => channels > 0 ? samples.Count / (float)channels / AudioSettings.outputSampleRate : 0f;

        public static AudioCapture Ensure()
        {
            AudioCapture c = FindFirstObjectByType<AudioCapture>();
            if (c != null) return c;
            var go = new GameObject("[AudioCapture]");
            DontDestroyOnLoad(go);
            return go.AddComponent<AudioCapture>();
        }

        public bool Begin(string file)
        {
            End();
            samples.Clear();
            Peak = 0f;
            channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            if (!AudioRenderer.Start())
            {
                Debug.LogWarning("[AudioCapture] AudioRenderer.Start failed: no sound for this clip");
                return false;
            }
            path = file;
            Debug.Log($"[AudioCapture] begin {file}: {AudioSettings.outputSampleRate} Hz, {channels} channels, speaker mode {AudioSettings.speakerMode}");
            return true;
        }

        private void LateUpdate()
        {
            if (path == null) return;
            int n = AudioRenderer.GetSampleCountForCaptureFrame();
            if (n <= 0) return;
            var buffer = new NativeArray<float>(n * channels, Allocator.Temp);
            if (AudioRenderer.Render(buffer))
                for (int i = 0; i < buffer.Length; i++)
                {
                    float v = buffer[i];
                    samples.Add(v);
                    if (Mathf.Abs(v) > Peak) Peak = Mathf.Abs(v);
                }
            buffer.Dispose();
        }

        public void End()
        {
            if (path == null) return;
            AudioRenderer.Stop();
            int rate = AudioSettings.outputSampleRate;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = samples.Count * 2;
                w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                w.Write(36 + bytes);
                w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                w.Write(16);
                w.Write((short)1);
                w.Write((short)channels);
                w.Write(rate);
                w.Write(rate * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                w.Write(bytes);
                foreach (float v in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
            }
            Debug.Log($"[AudioCapture] end {path}: {Seconds:0.00} s, peak {Peak:0.000}");
            path = null;
        }

        private void OnDestroy() => End();
    }
}
