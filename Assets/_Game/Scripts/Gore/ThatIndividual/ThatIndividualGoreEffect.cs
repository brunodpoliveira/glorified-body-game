using UnityEngine;

namespace GlorifiedBody.Gore.ThatIndividual
{
    /// <summary>
    /// Root of one pooled ThatIndividual effect (a sanitized vendor particle prefab).
    /// Caches its particle systems once, so a replay does not allocate.
    /// </summary>
    public sealed class ThatIndividualGoreEffect : MonoBehaviour
    {
        private ParticleSystem[] systems;
        // Round 477: a finished effect draws nothing (after a fight 6 to 16 of each stayed with their renderers on): its renderers go off when
        // no particle is alive, and Play turns them on.
        private ParticleSystemRenderer[] renderers;
        private float nextCheck;
        private ParticleSystem rootSystem;
        private Vector3 baseScale = Vector3.one;

        private void Awake()
        {
            Cache();
        }

        private void Cache()
        {
            if (systems != null)
            {
                return;
            }

            // Inactive children are layers the builder switched off (puddles). They stay off.
            systems = GetComponentsInChildren<ParticleSystem>(false);
            renderers = GetComponentsInChildren<ParticleSystemRenderer>(false);
            rootSystem = GetComponent<ParticleSystem>();
            baseScale = transform.localScale;
        }

        public void Play(float scale)
        {
            Cache();
            Draw(true);
            enabled = true;
            nextCheck = Time.time + 0.5f;
            transform.localScale = baseScale * scale;
            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].Clear(false);
            }

            if (rootSystem != null)
            {
                rootSystem.Play(true);
                return;
            }

            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].Play(false);
            }
        }

        private void Draw(bool on)
        {
            foreach (ParticleSystemRenderer r in renderers) if (r != null && r.enabled != on) r.enabled = on;
        }

        private void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 0.5f;
            bool alive = false;
            foreach (ParticleSystem s in systems) if (s != null && s.IsAlive(false)) { alive = true; break; }
            if (alive) return;
            Draw(false);
            enabled = false;
        }

        public void StopAndClear()
        {
            Cache();
            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}
