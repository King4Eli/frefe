using System;
using System.Linq;
using StarterAssets;
using UnityEngine;

// Per-character body shape and colouring, applied whenever that character is worn.
// Bone scales are uniform: humanoid animation only rotates bones, so a uniform scale bulks a
// limb without shearing the skin as it bends.
public class CharacterBuild : MonoBehaviour
{
    [Serializable]
    public class Build
    {
        [Tooltip("Model name, as listed in CharacterSwitcher")]
        public string Character;
        [Tooltip("Whole body, including the collider and camera height")]
        public float Scale = 1f;
        [Tooltip("Chest and everything above it (arms, neck, head)")]
        public float ChestScale = 1f;
        [Tooltip("Upper arms and everything below them")]
        public float ArmScale = 1f;
        [Tooltip("Head, on top of ChestScale")]
        public float HeadScale = 1f;
        [Tooltip("Base colour per material slot of the skin; empty keeps the model's own")]
        public Color[] Colors = Array.Empty<Color>();
    }

    public Build[] Builds =
    {
        new()
        {
            Character = "Hulk", Scale = 1.3f, ChestScale = 1.15f, ArmScale = 1.15f, HeadScale = 0.8f,
            Colors = new[] { new Color(0.25f, 0.55f, 0.15f), new Color(0.25f, 0.55f, 0.15f), new Color(0.35f, 0.15f, 0.45f) },
        },
        new()
        {
            // Lean runner in the red suit.
            Character = "Flash", Scale = 1f, ChestScale = 0.95f, ArmScale = 1f, HeadScale = 1f,
            Colors = new[] { new Color(0.8f, 0.07f, 0.05f), new Color(0.85f, 0.1f, 0.05f), new Color(0.7f, 0.06f, 0.04f) },
        },
        new()
        {
            // Everyday clothes: bare arms, dark jacket, jeans.
            Character = "Human",
            Colors = new[] { new Color(0.8f, 0.6f, 0.47f), new Color(0.14f, 0.16f, 0.2f), new Color(0.16f, 0.24f, 0.42f) },
        },
    };

    Animator _animator;
    CharacterSwitcher _switcher;
    Vector3 _baseScale = Vector3.one;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<CharacterBuild>(out _))
                player.gameObject.AddComponent<CharacterBuild>();
    }

    void Start()
    {
        _animator = GetComponent<Animator>();
        _baseScale = transform.localScale;
        if (TryGetComponent(out _switcher))
            _switcher.Switched += Apply;
        Apply();
    }

    void OnDestroy()
    {
        if (_switcher != null)
            _switcher.Switched -= Apply;
    }

    void Apply()
    {
        var character = CharacterSwitcher.CurrentCharacter(gameObject);
        var build = Builds.FirstOrDefault(b => b.Character == character);
        transform.localScale = _baseScale * (build?.Scale ?? 1f);
        // Each switch brings a fresh skeleton and skin, so other characters need no undoing.
        if (build == null || _animator == null || !_animator.isHuman) return;

        ScaleBone(HumanBodyBones.Chest, build.ChestScale);
        ScaleBone(HumanBodyBones.LeftUpperArm, build.ArmScale);
        ScaleBone(HumanBodyBones.RightUpperArm, build.ArmScale);
        ScaleBone(HumanBodyBones.Head, build.HeadScale);

        if (build.Colors.Length == 0) return;
        foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var materials = skin.materials; // per-renderer copies, so the model's own stay untouched
            for (int i = 0; i < materials.Length && i < build.Colors.Length; i++)
            {
                if (materials[i].HasProperty("_BaseColor")) materials[i].SetColor("_BaseColor", build.Colors[i]);
                if (materials[i].HasProperty("_Color")) materials[i].SetColor("_Color", build.Colors[i]);
            }
            skin.materials = materials;
        }
    }

    void ScaleBone(HumanBodyBones bone, float scale)
    {
        var t = _animator.GetBoneTransform(bone);
        if (t != null)
            t.localScale = Vector3.one * scale;
    }
}
