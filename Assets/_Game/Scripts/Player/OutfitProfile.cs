using UnityEngine;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// The two outfits of the design (§4.4). Nude: a doll body, little inventory, MK recharges and SHORT drains by
    /// itself. Security guard: more HP and inventory, no passive recharge. No outfit recharges HP (Bruno, 2026-10-30:
    /// only feeding gives HP). Numbers are PROPOSED.
    /// </summary>
    [CreateAssetMenu(fileName = "outfit", menuName = "GlorifiedBody/Outfit Profile")]
    public sealed class OutfitProfile : ScriptableObject
    {
        public string outfitId = "nude";
        public string displayName = "NUDE";
        [Min(1f)] public float maxHp = 100f;
        [Min(0f)] public float nalconRegenPerSecond = 0f; // MK is ammunition (Bruno, 2026-11-06)
        [Min(0f)] public float shortDecayPerSecond = 1f;
        [Min(0)] public int drugSlotsPerType = 2;
        /// <summary>The item slots of the inventory (keys, logs, objects). Bruno, 2026-10-22: the guard outfit has more. PROPOSED numbers.</summary>
        [Min(1)] public int itemSlots = 4;
        /// <summary>Her model in this outfit: a class of the character catalog (2026-10-31, the outfit change).</summary>
        public string modelClass = "lucy_bare";

        [Header("Movement (TankController)")]
        /// <summary>The walk, back and run speeds in this outfit (round 376: the heavy armour x0.7).</summary>
        [Range(0.1f, 2f)] public float moveSpeedScale = 1f;
        /// <summary>The distance of the dodge in this outfit (round 376: the heavy armour x0.6).</summary>
        [Range(0.1f, 2f)] public float dodgeDistanceScale = 1f;
        /// <summary>The recovery after a dodge (the cooldown) in this outfit (round 376: the heavy armour x1.5).</summary>
        [Range(0.1f, 4f)] public float dodgeRecoveryScale = 1f;

        [Header("Armour (ArmourPlates)")]
        /// <summary>The HP of the welded plates, part of maxHp (round 377: the heavy armour 150 of its 250). 0 = no plates.</summary>
        [Min(0f)] public float armourHp = 0f;
        /// <summary>No stagger in this outfit (round 320): no hit flinch, and the slap of the power armour does not throw her.</summary>
        public bool staggerProof = false;
        /// <summary>The outfit she is in when the last plate falls (round 355: at zero plates the armour is gone).</summary>
        public string armourGoneOutfit = "";
    }
}
