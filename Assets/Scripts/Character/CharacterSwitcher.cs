using System.Collections.Generic;
using System.Linq;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

// Hold Left Alt (pad left shoulder) to swap the player's model for the next humanoid character.
// Does nothing when only one character is available.
[RequireComponent(typeof(Animator))]
public class CharacterSwitcher : MonoBehaviour
{
    public const string CharactersFolder = "Assets/Characters";
    public const string MannequinPath = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Models/Armature.fbx";

    [Tooltip("Humanoid model assets to cycle through")]
    public GameObject[] Characters;
    [Tooltip("Seconds Left Alt must be held to switch")]
    public float HoldTime = 0.5f;

    // Name of the model currently worn, or null if it isn't one of Characters.
    public string CurrentName => Characters != null && _current >= 0 && _current < Characters.Length ? Characters[_current].name : null;
    public int CurrentIndex => _current;
    public event System.Action Switched;

    // The worn character's name: from the switcher when there is one, else from the avatar
    // ("SuperHumanAvatar" -> "SuperHuman"). Works before the switcher has started.
    public static string CurrentCharacter(GameObject player)
    {
        if (player.TryGetComponent<CharacterSwitcher>(out var switcher) && switcher.CurrentName != null)
            return switcher.CurrentName;
        if (player.TryGetComponent<Animator>(out var animator) && animator.avatar != null)
            return animator.avatar.name.Replace("Avatar", "");
        return null;
    }

    // Whether the worn character is one of characters; an empty list means everyone.
    public static bool IsWorn(GameObject player, string[] characters) =>
        characters == null || characters.Length == 0 || System.Array.IndexOf(characters, CurrentCharacter(player)) >= 0;

    Animator _animator;
    int _current = -1;
    float _held;
    bool _waitForRelease;
    List<GameObject> _skin;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<CharacterSwitcher>(out _))
                player.gameObject.AddComponent<CharacterSwitcher>();
    }

    void Start()
    {
        _animator = GetComponent<Animator>();
#if UNITY_EDITOR
        if (Characters == null || Characters.Length == 0)
            Characters = FindCharacters();
#endif
        Characters = (Characters ?? new GameObject[0]).Where(c => AvatarOf(c) != null).ToArray();
        _current = System.Array.FindIndex(Characters, c => AvatarOf(c) == _animator.avatar);
        _skin = FindCurrentSkin();
    }

    void Update()
    {
        if (Characters.Length < 2) return;
        if (PauseMenu.IsOpen)
        {
            _held = 0f;
            return;
        }

        bool holding = Keyboard.current?.leftAltKey.isPressed == true || Gamepad.current?.leftShoulder.isPressed == true;
        if (!holding)
        {
            _held = 0f;
            _waitForRelease = false;
            return;
        }
        if (_waitForRelease) return;

        _held += Time.deltaTime;
        if (_held >= HoldTime)
        {
            Switch((_current + 1) % Characters.Length);
            _waitForRelease = true;
        }
    }

    void OnGUI()
    {
        if (Characters.Length < 2 || _held <= 0f || _waitForRelease) return;
        var next = Characters[(_current + 1) % Characters.Length].name;
        var bar = new Rect(Screen.width / 2f - 100f, Screen.height - 80f, 200f, 24f);
        GUI.Box(bar, GUIContent.none);
        GUI.Box(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(_held / HoldTime), bar.height), GUIContent.none);
        GUI.Label(bar, $"  Switching to {next}...");
    }

    public void Switch(int index)
    {
        var model = Characters[index];

        // Detach the old skin first so the new skeleton's bones are the only ones Rebind can find.
        foreach (var part in _skin)
        {
            part.transform.SetParent(null);
            part.SetActive(false);
            Destroy(part);
        }

        // Bones must sit directly under the Animator so the avatar's paths resolve.
        var instance = Instantiate(model);
        _skin = new List<GameObject>();
        foreach (Transform child in instance.transform.Cast<Transform>().ToList())
        {
            child.SetParent(transform, false);
            foreach (var t in child.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = gameObject.layer;
            _skin.Add(child.gameObject);
        }
        Destroy(instance);

        _animator.avatar = AvatarOf(model);
        _animator.Rebind();
        _current = index;

        if (TryGetComponent<SuperPowers>(out var powers))
            powers.BindSkeleton();
        Switched?.Invoke();
    }

    // The current model is every top-level child holding a humanoid bone or a mesh.
    List<GameObject> FindCurrentSkin()
    {
        var bones = new HashSet<Transform>();
        if (_animator.isHuman)
            for (var bone = HumanBodyBones.Hips; bone < HumanBodyBones.LastBone; bone++)
            {
                var t = _animator.GetBoneTransform(bone);
                if (t != null) bones.Add(t);
            }
        return transform.Cast<Transform>()
            .Where(c => c.GetComponentsInChildren<Transform>(true).Any(bones.Contains)
                        || c.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
            .Select(c => c.gameObject)
            .ToList();
    }

    static Avatar AvatarOf(GameObject model)
    {
        if (model == null || !model.TryGetComponent<Animator>(out var animator)) return null;
        var avatar = animator.avatar;
        return avatar != null && avatar.isValid && avatar.isHuman ? avatar : null;
    }

#if UNITY_EDITOR
    // Every humanoid model under Assets/Characters, plus the Starter Assets mannequin.
    public static GameObject[] FindCharacters()
    {
        return UnityEditor.AssetDatabase.FindAssets("t:Model", new[] { CharactersFolder })
            .Select(UnityEditor.AssetDatabase.GUIDToAssetPath)
            .Append(MannequinPath)
            .Distinct()
            .Select(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>)
            .Where(m => AvatarOf(m) != null)
            .ToArray();
    }
#endif
}
