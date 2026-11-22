using System.Collections.Generic;
using UnityEngine;
using GlorifiedBody.Combat;
using GlorifiedBody.Core;
using GlorifiedBody.DebugTools;
using GlorifiedBody.Systems;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// The welded plates of the heavy armour (CANON, rounds 355 and 377). The suit gives more HP instead of a damage cut, so
    /// the bigger HP bar shows the armour. The HP above the floor (the HP she had before she put the suit on) are the
    /// plates: each plate holds an equal share (OutfitProfile.armourHp / the plate count). When her HP goes under a plate's
    /// share, the plate nearest the last hit falls off the suit to the floor. At the floor the last plate falls, the suit
    /// is gone, and she wears OutfitProfile.armourGoneOutfit with the HP she has. A plate never comes back (feeding gives
    /// HP, not steel). The plates are the model's "slab_*" renderers (HeavyArmourAssets). Numbers PROPOSED.
    /// PsychicStats.SetOutfit calls Wear on every outfit change.
    /// </summary>
    public sealed class ArmourPlates : MonoBehaviour
    {
        public const string PlatePrefix = "slab_";
        public const float PlateMass = 12f;        // kg, a scrap steel plate
        public const float PlatePush = 1.6f;       // m/s away from the hit
        public const float PlateLift = 1.2f;       // m/s up

        private readonly List<Renderer> plates = new List<Renderer>();
        private readonly List<GameObject> fallen = new List<GameObject>();
        private PsychicStats stats;
        private Health health;
        private OutfitProfile worn;
        private float floorHp, plateHp;
        private bool checkPending;
        private Vector3 lastHitPoint;
        private int lastHitFrame = -1;

        /// <summary>The plates still on the suit.</summary>
        public int Remaining => plates.Count;
        /// <summary>The plates on the suit when she put it on.</summary>
        public int Total { get; private set; }
        public int Fallen => Total - Remaining;
        /// <summary>The HP of one plate.</summary>
        public float PlateHp => plateHp;
        /// <summary>At this HP the last plate falls and the suit is gone.</summary>
        public float FloorHp => floorHp;
        /// <summary>The fallen plates in the world (the newest last).</summary>
        public IReadOnlyList<GameObject> FallenPlates => fallen;
        public bool Active => worn != null;

        /// <summary>The outfit she put on: the plates begin when it has armour HP, and stop when it has none.</summary>
        public static void Wear(GameObject lucy, OutfitProfile outfit)
        {
            if (lucy == null) return;
            ArmourPlates armour = lucy.GetComponent<ArmourPlates>();
            if (outfit == null || outfit.armourHp <= 0f)
            {
                if (armour != null) armour.Stop();
                return;
            }
            if (armour == null) armour = lucy.AddComponent<ArmourPlates>();
            armour.Begin(outfit);
        }

        private void Awake()
        {
            stats = GetComponent<PsychicStats>();
            health = GetComponent<Health>() ?? GetComponentInChildren<Health>();
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.OnDamaged ??= new UnityEngine.Events.UnityEvent<float>();
                health.OnDamaged.AddListener(OnDamaged);
            }
            HitEventBus.OnHit += OnHit;
        }

        private void OnDisable()
        {
            health?.OnDamaged?.RemoveListener(OnDamaged);
            HitEventBus.OnHit -= OnHit;
        }

        private void Begin(OutfitProfile outfit)
        {
            if (health == null) Awake();
            worn = outfit;
            plates.Clear();
            Transform model = transform.Find(GlorifiedBody.Characters.LucyModel.ModelName);
            if (model != null)
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                    if (r.gameObject.name.StartsWith(PlatePrefix)) plates.Add(r);
            Total = plates.Count;
            // The armour HP sit on top of the HP she had: a fresh suit at full HP has its floor at the HP of the outfit under it.
            // The difficulty scales them as it scales her maximum HP (PsychicStats.MaxHpTarget).
            float armour = outfit.armourHp * (DifficultyManager.Instance != null ? DifficultyManager.Instance.PlayerMaxHpScale : 1f);
            floorHp = Mathf.Max(1f, health.CurrentHealth - armour);
            plateHp = Total > 0 ? armour / Total : armour;
            checkPending = false;
            RunTelemetry.Event("armour_on", $"{outfit.outfitId}:plates={Total}:floor={floorHp:0}");
        }

        private void Stop()
        {
            worn = null;
            plates.Clear();
            Total = 0;
            checkPending = false;
        }

        private void OnDamaged(float amount)
        {
            if (worn != null) checkPending = true;
        }

        private void OnHit(HitInfo hit)
        {
            if (hit == null || hit.Victim == null) return;
            if (hit.Victim != gameObject && !hit.Victim.transform.IsChildOf(transform)) return;
            lastHitPoint = hit.HitPoint;
            lastHitFrame = Time.frameCount;
        }

        // The hit event comes after the damage (EnemyProjectile): the plates fall at the end of the frame, at the hit point.
        private void LateUpdate()
        {
            if (!checkPending || worn == null) return;
            checkPending = false;
            Check();
        }

        /// <summary>The plates her HP holds now: the share above the floor, rounded up. Never more than are left.</summary>
        public int PlatesFor(float hp) => plateHp <= 0f ? 0 : Mathf.Clamp(Mathf.CeilToInt((hp - floorHp) / plateHp - 0.001f), 0, Total);

        /// <summary>Drops the plates her HP no longer holds; at the floor the suit is gone.</summary>
        public void Check()
        {
            if (worn == null || health == null) return;
            int keep = PlatesFor(health.CurrentHealth);
            Vector3 from = lastHitFrame >= 0 ? lastHitPoint : transform.position + transform.forward + Vector3.up * 1.3f;
            while (plates.Count > keep) Drop(Nearest(from), from);
            if (plates.Count == 0 && health.CurrentHealth <= floorHp + 0.001f && !health.IsDead) Gone();
        }

        private int Nearest(Vector3 point)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < plates.Count; i++)
            {
                if (plates[i] == null) return i;
                float d = (plates[i].bounds.center - point).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        private void Drop(int index, Vector3 from)
        {
            Renderer plate = plates[index];
            plates.RemoveAt(index);
            if (plate == null) return;
            GameObject loose = LoosePlate(plate);
            plate.enabled = false;
            if (loose == null) return;
            var body = loose.AddComponent<Rigidbody>();
            body.mass = PlateMass;
            Vector3 away = loose.transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            body.linearVelocity = away.normalized * PlatePush + Vector3.up * PlateLift;
            body.angularVelocity = Random.insideUnitSphere * 4f;
            fallen.Add(loose);
            RunTelemetry.Event("armour_plate", $"{plate.gameObject.name}:left={plates.Count}");
        }

        /// <summary>A copy of the plate in the world, where it sits now: its mesh, its materials, a box collider on the Ignore Raycast layer (no shot or sight line stops on it).</summary>
        private static GameObject LoosePlate(Renderer plate)
        {
            Mesh mesh = null;
            bool baked = false;
            if (plate is SkinnedMeshRenderer skinned)
            {
                mesh = new Mesh { name = plate.gameObject.name + "_fallen" };
                skinned.BakeMesh(mesh, true);
                baked = true;
            }
            else if (plate.TryGetComponent(out MeshFilter filter)) mesh = filter.sharedMesh;
            if (mesh == null) return null;
            var loose = new GameObject(plate.gameObject.name + "_fallen");
            loose.layer = LayerMask.NameToLayer("Ignore Raycast");
            Transform t = plate.transform;
            loose.transform.SetPositionAndRotation(t.position, t.rotation);
            loose.transform.localScale = baked ? Vector3.one : t.lossyScale;
            loose.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = loose.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = plate.sharedMaterials;
            renderer.shadowCastingMode = plate.shadowCastingMode;
            loose.AddComponent<BoxCollider>();
            return loose;
        }

        /// <summary>The last plate fell: the suit is gone. She keeps the HP she has, in the outfit under the suit.</summary>
        private void Gone()
        {
            OutfitProfile was = worn;
            string goneId = was.armourGoneOutfit;
            OutfitProfile under = string.IsNullOrEmpty(goneId) ? null : Resources.Load<OutfitProfile>("Outfits/outfit_" + goneId);
            float hp = health.CurrentHealth;
            Stop();
            RunTelemetry.Event("armour_gone", $"{was.outfitId}>{goneId}:hp={hp:0}");
            if (under == null || stats == null) return;
            stats.SetOutfit(under, keepDamage: true);
            health.SetHealth(Mathf.Clamp(hp, 1f, health.MaxHealth));
        }
    }
}
