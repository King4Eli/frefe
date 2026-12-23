using System.Collections;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// GTA V style character switch. Hold Left Alt (pad d-pad down): time slows, the world drains of
// colour and a wheel of characters appears. Move the mouse (or a stick / WASD) toward one and
// release to switch: the camera leaps into the sky in steps, the swap happens up there, and it
// drops back down onto the new character. Releasing on the current character cancels.
[DefaultExecutionOrder(100)] // After ThirdPersonController, so the sky camera overrides its aim.
[RequireComponent(typeof(CharacterSwitcher))]
public class SwitchWheel : MonoBehaviour
{
    // True while the wheel is open or a switch is playing; gameplay ignores input meanwhile.
    public static bool Busy { get; private set; }

    [Header("Wheel")]
    [Range(0.05f, 1f)] public float SlowMotion = 0.25f;
    public float MouseSensitivity = 0.01f;

    [Header("Sky Camera")]
    [Tooltip("Heights the camera jumps to on the way up, in metres")]
    public float[] SkyHeights = { 12f, 40f, 110f };
    [Tooltip("Seconds per jump (real time)")]
    public float StepTime = 0.3f;
    public float StepPause = 0.15f;
    [Tooltip("Camera pitch when looking down from the sky, in degrees")]
    public float SkyPitch = 85f;

    // Like GTA's Michael / Franklin / Trevor colours.
    static readonly (string character, Color color)[] CharacterColors =
    {
        ("SuperHuman", new Color(0.2f, 0.5f, 0.95f)),
        ("Hulk", new Color(0.3f, 0.75f, 0.25f)),
        ("Armature", new Color(0.95f, 0.55f, 0.15f)),
    };

    const float RefHeight = 1080f, WheelRadius = 230f, TileSize = 170f;

    CharacterSwitcher _switcher;
    PlayerInput _playerInput;
    StarterAssetsInputs _input;
    Transform _cameraTarget;
    Vector3 _cameraTargetLocal;
    Volume _volume;

    bool _wheelOpen, _skyCam;
    int _selected;
    Vector2 _pointer;
    float _timeScaleBeforeOpen = 1f;
    float _skyHeight;

    Texture2D _white;
    GUIStyle _initial, _name, _tag, _hint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<CharacterSwitcher>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<SwitchWheel>(out _))
                player.gameObject.AddComponent<SwitchWheel>();
    }

    void Start()
    {
        _switcher = GetComponent<CharacterSwitcher>();
        _playerInput = GetComponent<PlayerInput>();
        _input = GetComponent<StarterAssetsInputs>();
        if (TryGetComponent<ThirdPersonController>(out var thirdPerson) && thirdPerson.CinemachineCameraTarget != null)
        {
            _cameraTarget = thirdPerson.CinemachineCameraTarget.transform;
            _cameraTargetLocal = _cameraTarget.localPosition;
        }
        _volume = CreateDesaturation();
    }

    void OnDestroy()
    {
        if (_wheelOpen || _skyCam)
        {
            Time.timeScale = _timeScaleBeforeOpen;
            Busy = false;
        }
    }

    // Grey, darkened, vignetted world while switching. Needs post-processing on the camera.
    Volume CreateDesaturation()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var color = profile.Add<ColorAdjustments>(true);
        color.saturation.Override(-85f);
        color.postExposure.Override(-0.4f);
        profile.Add<Vignette>(true).intensity.Override(0.35f);

        var holder = new GameObject("SwitchWheelFX");
        holder.transform.SetParent(transform, false);
        var volume = holder.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.profile = profile;
        volume.weight = 0f;
        return volume;
    }

    void Update()
    {
        _volume.weight = Mathf.MoveTowards(_volume.weight, _wheelOpen || _skyCam ? 1f : 0f, Time.unscaledDeltaTime * 4f);

        if (_skyCam || PauseMenu.IsOpen || _switcher.Characters == null || _switcher.Characters.Length < 2) return;

        bool holding = Keyboard.current?.leftAltKey.isPressed == true || Gamepad.current?.dpad.down.isPressed == true;
        if (holding && !_wheelOpen)
            OpenWheel();
        else if (!holding && _wheelOpen)
            CloseWheel(_selected);

        if (_wheelOpen)
            Aim();
    }

    void OpenWheel()
    {
        _wheelOpen = Busy = true;
        _timeScaleBeforeOpen = Time.timeScale;
        Time.timeScale = SlowMotion;
        if (_playerInput != null) _playerInput.DeactivateInput();
        if (_input != null)
        {
            _input.move = _input.look = Vector2.zero;
            _input.jump = _input.sprint = false;
        }
        _pointer = Vector2.zero;
        _selected = Mathf.Max(0, _switcher.CurrentIndex);
    }

    void CloseWheel(int choice)
    {
        _wheelOpen = false;
        Time.timeScale = _timeScaleBeforeOpen;
        if (choice != _switcher.CurrentIndex)
        {
            StartCoroutine(SkyCamSwitch(choice));
            return;
        }
        Busy = false;
        if (_playerInput != null) _playerInput.ActivateInput();
    }

    // Mouse movement nudges a pointer around the wheel; a stick or WASD points directly.
    void Aim()
    {
        if (Mouse.current != null)
            _pointer += Mouse.current.delta.ReadValue() * MouseSensitivity;

        var pad = Gamepad.current;
        if (pad != null)
        {
            var stick = pad.rightStick.ReadValue();
            if (stick.sqrMagnitude < 0.25f) stick = pad.leftStick.ReadValue();
            if (stick.sqrMagnitude >= 0.25f) _pointer = stick;
        }

        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            var keys = Vector2.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) keys.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) keys.y -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) keys.x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) keys.x -= 1f;
            if (keys != Vector2.zero) _pointer = keys.normalized;
        }

        _pointer = Vector2.ClampMagnitude(_pointer, 1f);
        if (_pointer.magnitude < 0.4f) return;

        float best = float.MinValue;
        for (int i = 0; i < _switcher.Characters.Length; i++)
        {
            float dot = Vector2.Dot(SlotDirection(i), _pointer.normalized);
            if (dot > best)
            {
                best = dot;
                _selected = i;
            }
        }
    }

    // First slot at the top, the rest clockwise. y is up.
    Vector2 SlotDirection(int index)
    {
        float angle = (90f - index * 360f / _switcher.Characters.Length) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    IEnumerator SkyCamSwitch(int index)
    {
        _skyCam = true;
        float height = 0f;
        foreach (var target in SkyHeights)
        {
            yield return MoveSkyCamera(height, target);
            height = target;
            yield return new WaitForSecondsRealtime(StepPause);
        }

        _switcher.Switch(index);
        yield return new WaitForSecondsRealtime(StepPause * 2f);

        for (int i = SkyHeights.Length - 2; i >= -1; i--)
        {
            float target = i >= 0 ? SkyHeights[i] : 0f;
            yield return MoveSkyCamera(height, target);
            height = target;
            if (i >= 0) yield return new WaitForSecondsRealtime(StepPause);
        }

        _skyCam = Busy = false;
        if (_cameraTarget != null) _cameraTarget.localPosition = _cameraTargetLocal;
        if (_playerInput != null) _playerInput.ActivateInput();
    }

    IEnumerator MoveSkyCamera(float from, float to)
    {
        for (float t = 0f; t < StepTime; t += Time.unscaledDeltaTime)
        {
            _skyHeight = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / StepTime));
            yield return null;
        }
        _skyHeight = to;
    }

    void LateUpdate()
    {
        if (!_skyCam || _cameraTarget == null) return;

        // ThirdPersonController re-aims the target every frame, so blend from its aim each time.
        var parent = _cameraTarget.parent;
        _cameraTarget.position = (parent != null ? parent.TransformPoint(_cameraTargetLocal) : _cameraTargetLocal)
                                 + Vector3.up * _skyHeight;
        var euler = _cameraTarget.rotation.eulerAngles;
        float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        float lookDown = SkyHeights.Length > 0 ? Mathf.Clamp01(_skyHeight / SkyHeights[0]) : 1f;
        _cameraTarget.rotation = Quaternion.Euler(Mathf.Lerp(pitch, SkyPitch, lookDown), euler.y, 0f);
    }

    // ---- Drawing ---------------------------------------------------------------------------

    void OnGUI()
    {
        if (!_wheelOpen) return;
        EnsureStyles();
        GUI.depth = -50;

        float scale = Screen.height / RefHeight;
        var savedMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        var center = new Vector2(Screen.width / scale / 2f, RefHeight / 2f);

        Fill(new Rect(0f, 0f, Screen.width / scale, RefHeight), new Color(0f, 0f, 0f, 0.25f));

        for (int i = 0; i < _switcher.Characters.Length; i++)
        {
            var direction = SlotDirection(i);
            var position = center + new Vector2(direction.x, -direction.y) * WheelRadius;
            DrawTile(i, position, i == _selected, i == _switcher.CurrentIndex);
        }

        // Where the mouse is pointing.
        var dot = center + new Vector2(_pointer.x, -_pointer.y) * (WheelRadius * 0.45f);
        Fill(new Rect(dot.x - 5f, dot.y - 5f, 10f, 10f), Color.white);

        GUI.Label(new Rect(center.x - 300f, center.y + WheelRadius + TileSize * 0.5f + 50f, 600f, 30f),
            "Move the mouse to choose      Release Alt to switch", _hint);

        GUI.matrix = savedMatrix;
    }

    void DrawTile(int index, Vector2 position, bool selected, bool current)
    {
        string characterName = _switcher.Characters[index].name;
        float size = selected ? TileSize * 1.15f : TileSize;
        var tile = new Rect(position.x - size / 2f, position.y - size / 2f, size, size);
        var color = ColorOf(characterName);

        // Border, then portrait fill, then a darker band behind the name.
        float border = selected ? 5f : 2f;
        Fill(new Rect(tile.x - border, tile.y - border, tile.width + border * 2f, tile.height + border * 2f),
            selected ? Color.white : new Color(0f, 0f, 0f, 0.7f));
        Fill(tile, Color.Lerp(Color.black, color, selected ? 0.9f : 0.55f));
        _initial.fontSize = Mathf.RoundToInt(size * 0.55f);
        GUI.Label(new Rect(tile.x, tile.y, tile.width, tile.height - 30f), characterName.Substring(0, 1), _initial);

        var band = new Rect(tile.x, tile.yMax - 38f, tile.width, 38f);
        Fill(band, new Color(0f, 0f, 0f, 0.55f));
        GUI.Label(band, characterName.ToUpper(), _name);

        if (current)
        {
            var tag = new Rect(tile.x, tile.y - 30f - border, tile.width, 24f);
            GUI.Label(tag, "CURRENT", _tag);
        }
    }

    static Color ColorOf(string characterName)
    {
        foreach (var (character, color) in CharacterColors)
            if (character == characterName)
                return color;
        // Unlisted characters get a stable colour from their name.
        return Color.HSVToRGB(Mathf.Abs(characterName.GetHashCode() % 360) / 360f, 0.6f, 0.85f);
    }

    void Fill(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, _white);
        GUI.color = previous;
    }

    void EnsureStyles()
    {
        if (_white == null)
        {
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
        }
        if (_initial != null) return;

        GUIStyle Make(int size, FontStyle style) => new(GUI.skin.label)
        {
            fontSize = size,
            fontStyle = style,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white },
        };
        _initial = Make(90, FontStyle.Bold);
        _name = Make(20, FontStyle.Bold);
        _tag = Make(16, FontStyle.Bold);
        _hint = Make(20, FontStyle.Normal);
        _hint.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
    }
}
