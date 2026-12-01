using UnityEngine;
using GlorifiedBody.Core;
using GlorifiedBody.Systems;

namespace GlorifiedBody.DebugTools
{
    /// <summary>
    /// Manual check of the death flow: F4 kills the player. Shift+F4 turns the god cheat on and off (Bruno, 2026-12-01, round 557:
    /// "i'll need some invincibility cheat for debugging"): no hit lands on her (Health.PlayerGod), the status line shows GOD.
    /// F4 still kills her with the cheat on. F-keys are reserved and never rebound. Dev builds and the editor only.
    /// </summary>
    public sealed class DebugKillKey : MonoBehaviour
    {
        [SerializeField] private KeyCode key = KeyCode.F4;

        private void Update()
        {
            if (!GlorifiedBody.Systems.GameBuild.Dev || !Input.GetKeyDown(key)) return;
            GameManager gm = GameManager.Instance;
            if (gm != null && !gm.IsPlaying) return;

            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ToggleGod();
            else KillHer();
        }

        /// <summary>Shift+F4: the god cheat on or off. Returns the new state.</summary>
        public bool ToggleGod()
        {
            Health.PlayerGod = !Health.PlayerGod;
            Debug.Log($"[DebugKillKey] Shift+{key}: god cheat {(Health.PlayerGod ? "ON (no damage to her)" : "OFF")}.");
            return Health.PlayerGod;
        }

        /// <summary>F4: she dies now, also with the god cheat on (Kill passes it).</summary>
        public bool KillHer()
        {
            GameObject player = GameObject.FindWithTag("Player");
            Health health = player != null ? player.GetComponentInChildren<Health>() : null;
            if (health == null || health.IsDead) return false;

            health.SetSecondWindEnabled(false);
            health.SetRuntimeInvulnerable(false);
            health.Kill();
            Debug.Log($"[DebugKillKey] {key}: player killed{(Health.PlayerGod ? " (the god cheat stays on)" : "")}.");
            return true;
        }
    }
}
