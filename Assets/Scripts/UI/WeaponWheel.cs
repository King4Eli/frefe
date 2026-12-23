using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

// GTA V style weapon wheel. Hold Tab (pad left bumper): time slows, the world greys out and the
// arsenal is laid out in a ring. Move the mouse (or right stick) toward a weapon and release to
// equip it. You can keep moving while the wheel is open; only the camera is held still.
[RequireComponent(typeof(Weapons))]
public class WeaponWheel : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    [Range(0.05f, 1f)] public float SlowMotion = 0.3f;
    public float MouseSensitivity = 0.01f;

    const float RefHeight = 1080f, WheelRadius = 270f;
    static readonly Vector2 SlotSize = new(210f, 110f);
    static readonly Color Accent = new(0.27f, 0.6f, 0.95f);

    Weapons _weapons;
    StarterAssetsInputs _input;
    Desaturation _desaturation;
    int _selected;
    Vector2 _pointer;

    Texture2D _white;
    GUIStyle _name, _ammo, _centerName, _centerAmmo, _hint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        // Search for the controller: Weapons may not be attached yet, and RequireComponent adds it.
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<WeaponWheel>(out _))
                player.gameObject.AddComponent<WeaponWheel>();
    }

    void Start()
    {
        _weapons = GetComponent<Weapons>();
        _input = GetComponent<StarterAssetsInputs>();
        _desaturation = new Desaturation(transform);
    }

    void OnDestroy()
    {
        if (IsOpen) Close(false);
    }

    void Update()
    {
        _desaturation.Fade(IsOpen);

        if (!_weapons.Active || PauseMenu.IsOpen || SwitchWheel.Busy)
        {
            if (IsOpen) Close(false);
            return;
        }

        bool holding = Keyboard.current?.tabKey.isPressed == true || Gamepad.current?.leftShoulder.isPressed == true;
        if (holding && !IsOpen)
            Open();
        else if (!holding && IsOpen)
            Close(true);

        if (IsOpen)
            Aim();
    }

    void Open()
    {
        IsOpen = true;
        TimeControl.Request(this, SlowMotion);
        if (_input != null)
        {
            _input.cursorInputForLook = false;
            _input.look = Vector2.zero;
        }
        _pointer = Vector2.zero;
        _selected = _weapons.Current;
    }

    void Close(bool equip)
    {
        IsOpen = false;
        TimeControl.Release(this);
        if (_input != null) _input.cursorInputForLook = true;
        if (equip) _weapons.Equip(_selected);
    }

    void Aim()
    {
        if (Mouse.current != null)
            _pointer += Mouse.current.delta.ReadValue() * MouseSensitivity;
        var stick = Gamepad.current?.rightStick.ReadValue() ?? Vector2.zero;
        if (stick.sqrMagnitude >= 0.25f) _pointer = stick;

        _pointer = Vector2.ClampMagnitude(_pointer, 1f);
        if (_pointer.magnitude < 0.4f) return;

        float best = float.MinValue;
        for (int i = 0; i < _weapons.Arsenal.Length; i++)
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
        float angle = (90f - index * 360f / _weapons.Arsenal.Length) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    static string AmmoText(Weapons.Weapon weapon) =>
        !weapon.UsesAmmo ? "" : weapon.Kind == Weapons.Kind.Thrown
            ? $"x {weapon.Loaded + weapon.Spare}"
            : $"{weapon.Loaded}  |  {weapon.Spare}";

    // ---- Drawing ---------------------------------------------------------------------------

    void OnGUI()
    {
        if (!IsOpen) return;
        EnsureStyles();
        GUI.depth = -50;

        float scale = Screen.height / RefHeight;
        var savedMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        var center = new Vector2(Screen.width / scale / 2f, RefHeight / 2f);

        Fill(new Rect(0f, 0f, Screen.width / scale, RefHeight), new Color(0f, 0f, 0f, 0.25f));

        // Dark disc behind the ring, approximated with a square, then the slots.
        Fill(new Rect(center.x - WheelRadius - 40f, center.y - WheelRadius - 40f, (WheelRadius + 40f) * 2f, (WheelRadius + 40f) * 2f),
            new Color(0f, 0f, 0f, 0.35f));
        for (int i = 0; i < _weapons.Arsenal.Length; i++)
        {
            var direction = SlotDirection(i);
            DrawSlot(_weapons.Arsenal[i], center + new Vector2(direction.x, -direction.y) * WheelRadius,
                i == _selected, i == _weapons.Current);
        }

        // The highlighted weapon, large, in the middle.
        var chosen = _weapons.Arsenal[_selected];
        GUI.Label(new Rect(center.x - 200f, center.y - 40f, 400f, 50f), chosen.Name.ToUpper(), _centerName);
        GUI.Label(new Rect(center.x - 200f, center.y + 10f, 400f, 34f), AmmoText(chosen), _centerAmmo);

        var pointer = center + new Vector2(_pointer.x, -_pointer.y) * (WheelRadius * 0.45f);
        Fill(new Rect(pointer.x - 5f, pointer.y - 5f, 10f, 10f), Color.white);

        GUI.Label(new Rect(center.x - 300f, center.y + WheelRadius + 90f, 600f, 30f),
            "Move the mouse to choose      Release Tab to equip", _hint);

        GUI.matrix = savedMatrix;
    }

    void DrawSlot(Weapons.Weapon weapon, Vector2 position, bool selected, bool equipped)
    {
        var size = selected ? SlotSize * 1.1f : SlotSize;
        var slot = new Rect(position.x - size.x / 2f, position.y - size.y / 2f, size.x, size.y);
        float border = selected ? 4f : 2f;
        Fill(new Rect(slot.x - border, slot.y - border, slot.width + border * 2f, slot.height + border * 2f),
            selected ? Color.white : new Color(0f, 0f, 0f, 0.6f));
        Fill(slot, selected ? new Color(1f, 1f, 1f, 0.92f) : new Color(0.08f, 0.08f, 0.1f, 0.85f));
        if (equipped) Fill(new Rect(slot.x, slot.y, slot.width, 5f), Accent);

        var textColor = selected ? Color.black : Color.white;
        _name.normal.textColor = _ammo.normal.textColor = textColor;
        GUI.Label(new Rect(slot.x, slot.y + 14f, slot.width, 40f), weapon.Name.ToUpper(), _name);
        GUI.Label(new Rect(slot.x, slot.y + 56f, slot.width, 30f), AmmoText(weapon), _ammo);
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
        if (_name != null) return;

        GUIStyle Make(int size, FontStyle style) => new(GUI.skin.label)
        {
            fontSize = size,
            fontStyle = style,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white },
        };
        _name = Make(24, FontStyle.Bold);
        _ammo = Make(20, FontStyle.Normal);
        _centerName = Make(36, FontStyle.BoldAndItalic);
        _centerAmmo = Make(24, FontStyle.Normal);
        _hint = Make(20, FontStyle.Normal);
        _hint.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
    }
}
