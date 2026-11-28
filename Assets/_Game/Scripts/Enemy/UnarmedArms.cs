using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Enemy
{
    /// <summary>
    /// The arms of a figure with no gun. The shared Invector controller (Invector@ShooterMelee) has four arm layers over the base
    /// layer. With no gun (UpperBody_ID 0) they hold both hands up at the chest, the stance of the guard's pistol (Bruno, 2026-11-28:
    /// "it always uses the hands up pistol pose from the guard as a fallback which looks weird. i see the scientists also doing it").
    /// This component sets those layers to 0 each frame, so the arms follow the full-body idle, walk and run clips of the base
    /// layer: the arms down, with a swing in the walk. Armed true gives the layers back (fireman B aims his launcher with them).
    /// PoseOverride (the fear clips, the kneel) drives the Animator by its own graph and does not need the layers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnarmedArms : MonoBehaviour
    {
        public static readonly string[] ArmLayers = { "RightArm", "LeftArm", "OnlyArms", "UpperBody", "Shot" };

        /// <summary>True: the arm layers of the controller play (an aim). False: the arms of the base layer.</summary>
        public bool Armed;

        private Animator animator;
        private readonly List<int> layers = new List<int>();

        /// <summary>The weight of the arm layers now (the tests): 0 with no gun.</summary>
        public float Weight => animator != null && layers.Count > 0 ? animator.GetLayerWeight(layers[0]) : 0f;

        private void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (string name in ArmLayers)
            {
                int i = animator.GetLayerIndex(name);
                if (i >= 0) layers.Add(i);
            }
        }

        private void Update()
        {
            if (animator == null) return;
            float w = Armed ? 1f : 0f;
            foreach (int i in layers) animator.SetLayerWeight(i, w);
        }
    }
}
