using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Core;

namespace GlorifiedBody.Combat
{
    /// <summary>
    /// FIRE leaves this on the victim: damage over time in ticks, each tick a hit on the bus. A new burn
    /// refreshes the timer and keeps the stronger rate. The look (round 399): flames, embers and smoke off the body (FireFx) and a victim
    /// that chars darker while it burns. The sprinklers make steam on it and do not shorten the burn (Sprinklers; Douse is for a later rule).
    /// </summary>
    public sealed class BurningStatus : MonoBehaviour
    {
        public const float TickSeconds = 0.5f;
        private static readonly Color Char = new Color(0.4f, 0.34f, 0.31f);

        private Health health;
        private GameObject attacker;
        private float damagePerSecond;
        private float remaining;
        private float tickTimer;
        private readonly List<Renderer> tinted = new List<Renderer>();
        private MaterialPropertyBlock block;
        private GlorifiedBody.Rendering.FireFx fire;
        private int fireUse; // round 527: the rig comes from a pool, and is this burn's own while its Use is this
        private bool FireMine => fire != null && fire.Use == fireUse;
        private float charred;

        public bool IsBurning => remaining > 0f;
        public float Remaining => remaining;
        /// <summary>True while the victim chars (tests and bots read it).</summary>
        public bool IsTinted => tinted.Count > 0;

        public static BurningStatus Ignite(GameObject victim, GameObject attacker, float damagePerSecond, float seconds)
        {
            if (victim == null) return null;
            BurningStatus burn = victim.GetComponent<BurningStatus>() ?? victim.AddComponent<BurningStatus>();
            burn.health = victim.GetComponent<Health>() ?? victim.GetComponentInParent<Health>();
            burn.attacker = attacker;
            burn.damagePerSecond = Mathf.Max(burn.IsBurning ? burn.damagePerSecond : 0f, damagePerSecond);
            burn.remaining = Mathf.Max(burn.remaining, seconds);
            burn.ApplyTint();
            if (!burn.FireMine) { burn.fire = GlorifiedBody.Rendering.FireFx.On(victim); burn.fireUse = burn.fire.Use; }
            GlorifiedBody.Interaction.Sprinklers.FireAt(victim.transform.position, victim.name); // the rule of §3.5: a victim on fire starts them
            // The flames crackle while it burns (placeholder, 2026-10-26).
            if (burn.crackle == null) burn.crackle = GlorifiedBody.Audio.Sfx.Loop(GlorifiedBody.Audio.Sfx.BurnLoop, victim, 0.5f);
            else if (!burn.crackle.isPlaying) burn.crackle.Play();
            return burn;
        }

        private AudioSource crackle;

        private void Update()
        {
            if (!IsBurning)
            {
                if (crackle != null && crackle.isPlaying) crackle.Stop();
                return;
            }
            float dt = Time.deltaTime;
            remaining -= dt;
            tickTimer += dt;
            charred = Mathf.MoveTowards(charred, 1f, dt * 1.5f);
            Tint();
            if (remaining <= 0f)
            {
                RemoveTint();
                return;
            }
            if (tickTimer < TickSeconds) return;
            tickTimer -= TickSeconds;

            if (health == null || health.IsDead)
            {
                remaining = 0f;
                RemoveTint();
                return;
            }

            float damage = damagePerSecond * TickSeconds;
            health.TakeDamage(damage);
            HitEventBus.Raise(new HitInfo
            {
                Attacker = attacker,
                Victim = health.gameObject,
                HitTransform = health.transform,
                HitPoint = health.transform.position + Vector3.up,
                HitNormal = Vector3.up,
                DamageAmount = damage,
                DamageType = DamageType.PsychicFire,
                WasFatal = health.IsDead
            });
        }

        private void OnDestroy()
        {
            RemoveTint();
        }

        /// <summary>Water on the victim: the fire lasts this many seconds more at most (the sprinklers).</summary>
        public void Douse(float most)
        {
            if (!IsBurning) return;
            remaining = Mathf.Min(remaining, most);
            if (FireMine) fire.Wet(most + 1f);
        }

        private void ApplyTint()
        {
            if (tinted.Count > 0) return;
            charred = 0f;
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (r is LineRenderer || r is ParticleSystemRenderer || r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_BaseColor")) continue;
                tinted.Add(r);
            }
        }

        /// <summary>The colour of each material, darker. A property block: no copy of a material, nothing to clean up.</summary>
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

        private void RemoveTint()
        {
            foreach (Renderer r in tinted)
                if (r != null) r.SetPropertyBlock(null);
            tinted.Clear();
            if (FireMine) fire.Stop();
            fire = null;
        }
    }
}
