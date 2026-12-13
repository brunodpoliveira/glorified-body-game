#if UNITY_INCLUDE_TESTS
using System;
using UnityEngine;
using GlorifiedBody.Enemy;

namespace GlorifiedBody.Tests.PlayMode
{
    /// <summary>
    /// The baseline of the two-hand pistol (Bruno, 2026-12-13): with GB_ONE_HAND_PISTOLS=1 every play-mode test runs with the pistol hold
    /// of before that ruling (EnemyGun.OneHandPistols), so a test that fails after the change can be run on the old hold. Off by default.
    /// </summary>
    public static class OneHandPistolBaseline
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            if (Environment.GetEnvironmentVariable("GB_ONE_HAND_PISTOLS") != "1") return;
            EnemyGun.OneHandPistols = true;
            Debug.Log("[OneHandPistolBaseline] the pistol hold of before 2026-12-13 (one hand)");
        }
    }
}
#endif
