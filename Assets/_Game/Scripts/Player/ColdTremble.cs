using GlorifiedBody.Rooms;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GlorifiedBody.Player
{
    /// <summary>
    /// Lucy trembles in the cold room when she is naked (round 294, PROPOSED, a study: "no trembling if she's wearing the uniform.
    /// this has no gameplay effect"). After the Animator has posed her (LateUpdate), a small shiver turns her spine, chest, neck,
    /// head and arms by a few tenths of a degree to about two degrees, at 8 to 12 shakes a second. It fades in and out over about
    /// a second. Only the bones of the model turn: her root, her CharacterController, her movement and the controls do not change.
    /// THE FLAG: ColdTremble.Enabled (true). The rooms: ColdRooms. The outfit is read at run time from PsychicStats.Outfit
    /// (outfitId "nude" or "guard"); the room from RoomTracker.CurrentId.
    /// The component puts itself on the player when a scene loads (no scene change).
    /// </summary>
    public sealed class ColdTremble : MonoBehaviour
    {
        /// <summary>THE ONE FLAG of the study: false turns the tremble off everywhere.</summary>
        public static bool Enabled = true;
        public static readonly string[] ColdRooms = { "W16" };
        public const string NudeOutfit = "nude";

        [Tooltip("The largest turn of a bone, degrees (the chest; the other bones take a share).")]
        [Range(0f, 4f)] public float degrees = 1.8f;
        [Tooltip("Shakes a second.")]
        [Range(4f, 16f)] public float rate = 10f;

        /// <summary>0 to 1: how much she trembles now.</summary>
        public float Weight { get; private set; }
        /// <summary>The largest turn the tremble gave a bone in the last frame, degrees (the bot logs it).</summary>
        public float LastDegrees { get; private set; }

        private static readonly (HumanBodyBones bone, float share)[] Bones =
        {
            (HumanBodyBones.Spine, 0.45f), (HumanBodyBones.Chest, 0.7f), (HumanBodyBones.UpperChest, 1f), (HumanBodyBones.Neck, 0.5f),
            (HumanBodyBones.Head, 0.6f), (HumanBodyBones.LeftShoulder, 0.8f), (HumanBodyBones.RightShoulder, 0.8f),
            (HumanBodyBones.LeftUpperArm, 0.7f), (HumanBodyBones.RightUpperArm, 0.7f), (HumanBodyBones.LeftLowerArm, 0.9f),
            (HumanBodyBones.RightLowerArm, 0.9f), (HumanBodyBones.LeftHand, 1f), (HumanBodyBones.RightHand, 1f),
        };

        private PsychicStats stats;
        private Animator animator;
        private readonly Transform[] bones = new Transform[Bones.Length];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player"))
                if (p.GetComponent<PsychicStats>() != null && p.GetComponent<ColdTremble>() == null) p.AddComponent<ColdTremble>();
        }

        private void Awake() => stats = GetComponent<PsychicStats>();

        /// <summary>True when she should tremble now: the flag, a cold room, the nude outfit.</summary>
        public bool Wanted
        {
            get
            {
                if (!Enabled || stats == null || stats.Outfit == null || stats.Outfit.outfitId != NudeOutfit) return false;
                string room = RoomTracker.CurrentId;
                foreach (string id in ColdRooms) if (id == room) return true;
                return false;
            }
        }

        private void LateUpdate()
        {
            LastDegrees = 0f;
            Weight = Mathf.MoveTowards(Weight, Wanted ? 1f : 0f, Time.deltaTime / 1.2f);
            if (Weight <= 0f) return;
            if (animator == null || !animator.isActiveAndEnabled || !animator.isHuman)
            {
                // The outfit change puts a new model (LucyModel.Wear): find its Animator and bones again.
                animator = GetComponentInChildren<Animator>();
                if (animator == null || !animator.isHuman) return;
                for (int i = 0; i < Bones.Length; i++) bones[i] = animator.GetBoneTransform(Bones[i].bone);
            }
            float t = Time.time * rate, amp = degrees * Weight * Weight * (3f - 2f * Weight);
            for (int i = 0; i < Bones.Length; i++)
            {
                Transform b = bones[i];
                if (b == null) continue;
                // Two noises a bone: a fast shiver and a slower sway under it, each bone on its own track.
                float s = i * 7.31f;
                Vector3 n = new Vector3(Mathf.PerlinNoise(t, s) - 0.5f, Mathf.PerlinNoise(s, t * 1.13f) - 0.5f, Mathf.PerlinNoise(t * 0.91f + s, s * 0.5f) - 0.5f) * 2f;
                n += new Vector3(Mathf.Sin(t * 6.283f + s), Mathf.Sin(t * 5.7f + s * 1.7f), 0f) * 0.35f;
                Vector3 e = n * amp * Bones[i].share;
                b.localRotation *= Quaternion.Euler(e);
                LastDegrees = Mathf.Max(LastDegrees, e.magnitude);
            }
        }
    }
}
