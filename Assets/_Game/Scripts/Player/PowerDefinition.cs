using UnityEngine;

namespace GlorifiedBody.Player
{
    /// <summary>The powers. Sargon (mk_sargon, round 320) is the short she starts at will: no MK bar, no capsule, it costs HP.
    /// Estate (mk_estate, rounds 325 to 334) takes the HP and the MK of the dead in her room: no MK bar, no capsule, no aim.
    /// New members go at the end: a save holds the MK bars by this order.</summary>
    public enum PowerKind { Blast, Fire, Telekinesis, Domination, Sargon, Estate }

    /// <summary>
    /// The drugs. Each does one thing (PsychicPowers.UseDrug). Nalcon, NalconFire and NalconLift fill the bar of one power
    /// (Bruno, 2026-11-06: "each power has its own separate mk bar (and a respective pill to restore said power bar)").
    /// New members go at the end: a save holds the counts by this order.
    /// </summary>
    public enum DrugType { Nalcon, Red, DFelon, NalconFire, NalconLift, NalconMind }

    public static class Capsules
    {
        /// <summary>The capsule that fills the bar of a power.</summary>
        public static DrugType Of(PowerKind kind) => kind == PowerKind.Fire ? DrugType.NalconFire : kind == PowerKind.Telekinesis ? DrugType.NalconLift : kind == PowerKind.Domination ? DrugType.NalconMind : DrugType.Nalcon;

        /// <summary>The power whose bar the drug fills, or null (the SHORT capsule, the second wind pill).</summary>
        public static PowerKind? PowerOf(DrugType type) => type == DrugType.Nalcon ? PowerKind.Blast : type == DrugType.NalconFire ? PowerKind.Fire : type == DrugType.NalconLift ? PowerKind.Telekinesis : type == DrugType.NalconMind ? PowerKind.Domination : (PowerKind?)null;
    }

    /// <summary>
    /// One psychic power. Every attack is a circle charge: the longer the charge, the stronger the attack,
    /// and the cost scales with it. Numbers are PROPOSED.
    /// </summary>
    [CreateAssetMenu(fileName = "power", menuName = "GlorifiedBody/Power Definition")]
    public sealed class PowerDefinition : ScriptableObject
    {
        public PowerKind kind = PowerKind.Blast;
        public string displayName = "mk_warspite";
        public DrugType drug = DrugType.Nalcon;

        [Header("Charge")]
        [Min(0.1f)] public float fullChargeTime = 1.5f;
        [Range(0.05f, 1f)] public float minCharge = 0.2f;
        [Min(1f)] public float range = 12f;

        [Header("Cost and damage at full charge")]
        [Min(0f)] public float nalconCost = 20f;
        [Min(0f)] public float baseDamage = 35f;

        [Header("Blast")]
        [Min(0f)] public float staggerSeconds = 0.8f;

        [Header("Fire")]
        [Min(0f)] public float burnSeconds = 4f;
        [Min(0f)] public float burnPerSecond = 6f;

        [Header("Telekinesis")]
        [Min(0f)] public float liftHeight = 1.5f;
        [Min(0f)] public float liftSeconds = 0.4f;
        [Min(0f)] public float holdSeconds = 0.8f;
    }
}
