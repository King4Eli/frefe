using Frefe.City;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// GTA V style pause menu. Esc (pad Start) opens and closes it and pauses the game.
// Q/E (pad bumpers) change tab, Up/Down select, Left/Right adjust, Enter (pad A) activates.
public class PauseMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    enum Tab { Map, Character, Controls, Game }
    static readonly string[] TabNames = { "MAP", "CHARACTER", "CONTROLS", "GAME" };
    static readonly string[] GameItems = { "Resume", "Respawn", "Quit Game" };

    // Left column of the Controls tab. Entries starting with "#" are section headings.
    static readonly (string action, string keys)[] GeneralControls =
    {
        ("# EVERYONE", ""),
        ("Move", "W A S D  /  Left stick"),
        ("Look", "Mouse  /  Right stick"),
        ("Jump", "Space  /  A"),
        ("Sprint", "Left Shift  /  Left trigger"),
        ("Switch character", "Hold Left Alt + mouse  /  Hold d-pad down"),
        ("Pause menu", "Esc  /  Start"),
        ("# HUMAN", ""),
        ("Weapon wheel", "Hold Tab + mouse  /  Hold left bumper"),
        ("Quick select", "1 - 6"),
        ("Aim", "Hold right mouse  /  Right bumper"),
        ("Fire / punch / throw", "Left mouse  /  Right trigger"),
        ("Reload", "R  /  X"),
    };

    // Right column: each character's powers.
    static readonly (string action, string keys)[] PowerControls =
    {
        ("# SUPERHUMAN & MANNEQUIN", ""),
        ("Take off", "Jump in mid-air, or F  /  Y"),
        ("Fly up / down", "Space / Ctrl or C  /  A / B"),
        ("Boost while flying", "Left Shift  /  Left trigger"),
        ("Land", "Fly onto the ground, or F  /  Y"),
        ("Laser eyes", "Hold left mouse  /  Right trigger"),
        ("# HULK", ""),
        ("Super leap", "Hold Space, release  /  Hold A"),
        ("Thunder slam", "Left mouse  /  Right trigger"),
        ("# FLASH", ""),
        ("Super speed", "Left Shift  /  Left trigger"),
        ("Speed force", "F  /  Y"),
        ("Lightning dash", "Left mouse  /  Right trigger"),
    };

    const float RefHeight = 1080f, RowHeight = 50f;
    static readonly Color Accent = new(0.27f, 0.6f, 0.95f);
    static readonly Color Panel = new(0f, 0f, 0f, 0.6f);

    Tab _tab;
    int _row;

    PlayerInput _playerInput;
    StarterAssetsInputs _input;
    CharacterStats _stats;
    CharacterSwitcher _switcher;
    Health _health;
    Stamina _stamina;

    Texture2D _white, _arrow;
    Vector2 _mapCenter;
    float _mapZoom = 3f;
    GUIStyle _title, _heading, _text, _paragraph, _textRight, _small, _centered, _compact, _compactRight;

    // Character tab rows: the character picker, one row per stat, then reset.
    int CharacterRows => 1 + CharacterStats.All.Length + 1;
    int ResetRow => CharacterRows - 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<PauseMenu>(out _))
                player.gameObject.AddComponent<PauseMenu>();
    }

    void Start()
    {
        _playerInput = GetComponent<PlayerInput>();
        _input = GetComponent<StarterAssetsInputs>();
        _stats = GetComponent<CharacterStats>();
        _switcher = GetComponent<CharacterSwitcher>();
        _health = GetComponent<Health>();
        _stamina = GetComponent<Stamina>();
        // Testing aid: `frefe.exe -pausemap` opens the menu on the map at startup.
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pausemap") >= 0) Open();
    }

    void OnDestroy()
    {
        if (IsOpen) Close();
    }

    void Update()
    {
        if (SwitchWheel.Busy || WeaponWheel.IsOpen) return;

        var keyboard = Keyboard.current;
        var pad = Gamepad.current;

        if (Pressed(keyboard?.escapeKey, pad?.startButton))
        {
            if (IsOpen) Close();
            else Open();
            return;
        }
        if (!IsOpen) return;

        if (_tab == Tab.Map) UpdateMap(keyboard, pad);
        if (Pressed(keyboard?.qKey, pad?.leftShoulder)) SelectTab((int)_tab - 1);
        if (Pressed(keyboard?.eKey, pad?.rightShoulder)) SelectTab((int)_tab + 1);

        int rows = RowCount();
        if (rows > 0)
        {
            if (Pressed(keyboard?.upArrowKey, pad?.dpad.up) || Pressed(keyboard?.wKey, null)) _row = (_row + rows - 1) % rows;
            if (Pressed(keyboard?.downArrowKey, pad?.dpad.down) || Pressed(keyboard?.sKey, null)) _row = (_row + 1) % rows;
        }
        if (Pressed(keyboard?.leftArrowKey, pad?.dpad.left) || Pressed(keyboard?.aKey, null)) Adjust(-1);
        if (Pressed(keyboard?.rightArrowKey, pad?.dpad.right) || Pressed(keyboard?.dKey, null)) Adjust(+1);
        if (Pressed(keyboard?.enterKey, pad?.buttonSouth) || Pressed(keyboard?.spaceKey, null)) Activate();
        if (Pressed(null, pad?.buttonEast)) Close();
    }

    static bool Pressed(ButtonControl key, ButtonControl button) =>
        key?.wasPressedThisFrame == true || button?.wasPressedThisFrame == true;

    void Open()
    {
        IsOpen = true;
        TimeControl.Request(this, 0f);
        // Like GTA, the menu opens on the map centred on the player.
        _tab = Tab.Map;
        _row = 0;
        _mapCenter = new Vector2(transform.position.x, transform.position.z);
        _mapZoom = 3f;
        AudioListener.pause = true;
        if (_playerInput != null) _playerInput.DeactivateInput();
        if (_input != null)
        {
            // Inputs stop updating while deactivated, so clear anything held.
            _input.move = _input.look = Vector2.zero;
            _input.jump = _input.sprint = false;
            _input.cursorLocked = false;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Close()
    {
        IsOpen = false;
        TimeControl.Release(this);
        AudioListener.pause = false;
        if (_playerInput != null) _playerInput.ActivateInput();
        if (_input != null) _input.cursorLocked = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void SelectTab(int index)
    {
        _tab = (Tab)((index + TabNames.Length) % TabNames.Length);
        _row = 0;
    }

    int RowCount() => _tab switch
    {
        Tab.Character => CharacterRows,
        Tab.Game => GameItems.Length,
        _ => 0,
    };

    void Adjust(int direction)
    {
        if (_tab != Tab.Character) return;
        if (_row == 0)
        {
            if (_switcher != null && _switcher.Characters.Length > 1)
            {
                int count = _switcher.Characters.Length;
                _switcher.Switch((Mathf.Max(0, _switcher.CurrentIndex) + direction + count) % count);
            }
        }
        else if (_row < ResetRow && _stats != null)
        {
            var stat = CharacterStats.All[_row - 1];
            if (direction > 0) _stats.Raise(stat);
            else _stats.Lower(stat);
        }
    }

    void Activate()
    {
        if (_tab == Tab.Character && _row == ResetRow && _stats != null)
            _stats.ResetToPreset();
        else if (_tab == Tab.Game)
            RunGameItem(_row);
    }

    void RunGameItem(int index)
    {
        switch (index)
        {
            case 0:
                Close();
                break;
            case 1:
                if (_health != null) _health.Respawn();
                Close();
                break;
            case 2:
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                break;
        }
    }

    // ---- Drawing ---------------------------------------------------------------------------

    void OnGUI()
    {
        if (!IsOpen) return;
        EnsureStyles();
        GUI.depth = -100; // above the HUD

        // Lay out at 1080p and scale to the real screen.
        float scale = Screen.height / RefHeight;
        var savedMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;

        Fill(new Rect(0f, 0f, width, RefHeight), new Color(0f, 0f, 0f, 0.55f));

        float contentWidth = Mathf.Min(1300f, width - 80f);
        float x = (width - contentWidth) / 2f, y = 80f;

        // Header: game title on the left, character and status on the right.
        GUI.Label(new Rect(x, y, contentWidth, 80f), "frefe", _title);
        _textRight.fontSize = 26;
        GUI.Label(new Rect(x, y + 6f, contentWidth, 34f), (_stats != null ? _stats.Character : "Player").ToUpper(), _textRight);
        _textRight.fontSize = 20;
        GUI.Label(new Rect(x, y + 40f, contentWidth, 28f), StatusLine(), _textRight);
        _textRight.fontSize = 22;
        y += 100f;

        // Tab bar.
        float tabWidth = contentWidth / TabNames.Length;
        for (int i = 0; i < TabNames.Length; i++)
        {
            var tab = new Rect(x + i * tabWidth, y, tabWidth - 4f, 46f);
            bool selected = (int)_tab == i;
            Fill(tab, selected ? Color.white : Panel);
            if (selected) Fill(new Rect(tab.x, tab.y, tab.width, 5f), Accent);
            _centered.normal.textColor = selected ? Color.black : Color.white;
            GUI.Label(tab, TabNames[i], _centered);
            if (Clicked(tab)) SelectTab(i);
        }
        y += 54f;

        var content = new Rect(x, y, contentWidth, 600f);
        switch (_tab)
        {
            case Tab.Map: content = new Rect(x, y, contentWidth, RefHeight - y - 60f); DrawMapTab(content); break;
            case Tab.Character: DrawCharacterTab(content); break;
            case Tab.Controls: DrawControlsTab(content); break;
            case Tab.Game: DrawGameTab(content); break;
        }

        // Button hints, bottom right.
        _small.alignment = TextAnchor.MiddleRight;
        GUI.Label(new Rect(x, content.yMax + 14f, contentWidth, 30f),
            _tab == Tab.Map
                ? "Q / E  Tab      W A S D / Drag  Pan      Scroll / + -  Zoom      Home  Centre      Esc  Back"
                : "Q / E  Tab      ↑ ↓  Select      ← →  Adjust      Enter  Accept      Esc  Back", _small);

        GUI.matrix = savedMatrix;
    }

    string StatusLine()
    {
        var parts = new System.Collections.Generic.List<string>();
        if (_health != null) parts.Add($"Health {Mathf.CeilToInt(_health.Current)}/{Mathf.CeilToInt(_health.MaxHealth)}");
        if (_stamina != null) parts.Add($"Stamina {Mathf.CeilToInt(_stamina.Current)}/{Mathf.CeilToInt(_stamina.Max)}");
        parts.Add("PAUSED");
        return string.Join("     ", parts);
    }

    void DrawCharacterTab(Rect area)
    {
        var list = new Rect(area.x, area.y, area.width * 0.55f - 6f, area.height);
        var info = new Rect(list.xMax + 12f, area.y, area.width - list.width - 12f, area.height);
        Fill(list, Panel);
        Fill(info, Panel);

        // Rows.
        for (int i = 0; i < CharacterRows; i++)
        {
            var row = new Rect(list.x + 10f, list.y + 10f + i * (RowHeight + 4f), list.width - 20f, RowHeight);
            bool selected = _row == i;
            Fill(row, selected ? Color.white : new Color(1f, 1f, 1f, 0.06f));
            var textColor = selected ? Color.black : Color.white;
            _text.normal.textColor = _textRight.normal.textColor = textColor;
            var label = new Rect(row.x + 16f, row.y, row.width * 0.4f, row.height);
            var value = new Rect(row.x + row.width * 0.4f, row.y, row.width * 0.6f - 16f, row.height);

            if (i == 0)
            {
                GUI.Label(label, "Character", _text);
                bool canSwitch = _switcher != null && _switcher.Characters.Length > 1;
                string name = _stats != null ? _stats.Character : "Player";
                GUI.Label(value, canSwitch ? $"<   {name}   >" : name, _textRight);
                if (canSwitch) ArrowButtons(value, 0);
            }
            else if (i < ResetRow)
            {
                var stat = CharacterStats.All[i - 1];
                GUI.Label(label, stat.ToString(), _text);
                if (_stats != null)
                {
                    DrawSegments(value, _stats.Get(stat), selected);
                    ArrowButtons(value, i);
                }
            }
            else
            {
                GUI.Label(label, "Reset to default", _text);
                if (Clicked(row)) { _row = i; Activate(); }
            }

            if (Clicked(row)) _row = i;
        }

        // Points left to spend.
        if (_stats != null)
        {
            var pool = new Rect(list.x + 10f, list.yMax - 70f, list.width - 20f, 60f);
            Fill(pool, _stats.Unspent > 0 ? new Color(Accent.r, Accent.g, Accent.b, 0.35f) : new Color(1f, 1f, 1f, 0.06f));
            _text.normal.textColor = _textRight.normal.textColor = Color.white;
            GUI.Label(new Rect(pool.x + 16f, pool.y, pool.width, pool.height), "POINTS TO SPEND", _text);
            _textRight.fontSize = 30;
            GUI.Label(new Rect(pool.x, pool.y, pool.width - 16f, pool.height), _stats.Unspent.ToString(), _textRight);
            _textRight.fontSize = 22;
        }

        DrawCharacterInfo(info);
    }

    string PowersLine()
    {
        var powers = new System.Collections.Generic.List<string>();
        if (TryGetComponent<SuperPowers>(out var super) && super.Active) powers.Add(SuperPowers.Summary);
        if (TryGetComponent<HulkPowers>(out var hulk) && hulk.Active) powers.Add(HulkPowers.Summary);
        if (TryGetComponent<FlashPowers>(out var flash) && flash.Active) powers.Add(FlashPowers.Summary);
        if (TryGetComponent<Weapons>(out var weapons) && weapons.Active) powers.Add(Weapons.Summary);
        return powers.Count > 0 ? string.Join(" ", powers) : "None.";
    }

    void DrawCharacterInfo(Rect area)
    {
        float x = area.x + 24f, w = area.width - 48f, y = area.y + 20f;
        _text.normal.textColor = Color.white;

        if (_row == 0)
        {
            GUI.Label(new Rect(x, y, w, 40f), "CHARACTER", _heading);
            GUI.Label(new Rect(x, y + 50f, w, 220f),
                $"Choose who to play as. Every character keeps their own stat spread.\n\nPowers: {PowersLine()}\n\nIn game, hold Left Alt to switch.",
                _paragraph);
        }
        else if (_row < ResetRow && _stats != null)
        {
            var stat = CharacterStats.All[_row - 1];
            GUI.Label(new Rect(x, y, w, 40f), stat.ToString().ToUpper(), _heading);
            GUI.Label(new Rect(x, y + 50f, w, 80f), CharacterStats.Description(stat), _paragraph);
            _textRight.normal.textColor = Color.white;
            GUI.Label(new Rect(x, y + 130f, w, 34f), "Points", _text);
            GUI.Label(new Rect(x, y + 130f, w, 34f), $"{_stats.Get(stat)} / {CharacterStats.MaxPoints}", _textRight);
            GUI.Label(new Rect(x, y + 166f, w, 34f), "Effect", _text);
            GUI.Label(new Rect(x, y + 166f, w, 34f), _stats.Effect(stat), _textRight);
        }
        else
        {
            GUI.Label(new Rect(x, y, w, 40f), "RESET", _heading);
            GUI.Label(new Rect(x, y + 50f, w, 80f), "Put this character's points back to their starting spread.", _paragraph);
        }

        // Every stat at a glance, plus how the trade-off works.
        if (_stats == null) return;
        float summaryY = area.yMax - 250f;
        Fill(new Rect(x, summaryY - 14f, w, 2f), new Color(1f, 1f, 1f, 0.25f));
        _textRight.normal.textColor = Color.white;
        foreach (var stat in CharacterStats.All)
        {
            GUI.Label(new Rect(x, summaryY, w, 30f), stat.ToString(), _text);
            GUI.Label(new Rect(x, summaryY, w, 30f), _stats.Effect(stat), _textRight);
            summaryY += 32f;
        }
        _small.alignment = TextAnchor.UpperLeft;
        GUI.Label(new Rect(x, summaryY + 12f, w, 80f),
            $"Each character has {CharacterStats.Budget} points. To raise a stat, first lower another to free up a point.",
            _small);
    }

    // Ten segments filled up to points, GTA skill-bar style.
    void DrawSegments(Rect value, int points, bool selected)
    {
        const float segmentWidth = 22f, gap = 4f, height = 14f;
        float total = CharacterStats.MaxPoints * segmentWidth + (CharacterStats.MaxPoints - 1) * gap;
        float x = value.xMax - total - 34f, y = value.center.y - height / 2f;
        var on = selected ? Accent : Color.white;
        var off = selected ? new Color(0f, 0f, 0f, 0.2f) : new Color(1f, 1f, 1f, 0.15f);
        for (int i = 0; i < CharacterStats.MaxPoints; i++)
            Fill(new Rect(x + i * (segmentWidth + gap), y, segmentWidth, height), i < points ? on : off);

        _centered.normal.textColor = selected ? Color.black : Color.white;
        GUI.Label(new Rect(x - 40f, value.y, 30f, value.height), "<", _centered);
        GUI.Label(new Rect(value.xMax - 30f, value.y, 30f, value.height), ">", _centered);
    }

    // Clicking the left or right part of a value adjusts it.
    void ArrowButtons(Rect value, int row)
    {
        var left = new Rect(value.x, value.y, value.width / 2f, value.height);
        var right = new Rect(value.center.x, value.y, value.width / 2f, value.height);
        if (Clicked(left)) { _row = row; Adjust(-1); }
        if (Clicked(right)) { _row = row; Adjust(+1); }
    }

    // ---- Map tab ---------------------------------------------------------------------------

    const float MapMinZoom = 1f, MapMaxZoom = 24f;

    void UpdateMap(Keyboard keyboard, Gamepad pad)
    {
        var pan = Vector2.zero;
        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) pan.y += 1;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) pan.y -= 1;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) pan.x += 1;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) pan.x -= 1;
            if (keyboard.equalsKey.isPressed || keyboard.numpadPlusKey.isPressed) ZoomMap(1f + Time.unscaledDeltaTime * 2f);
            if (keyboard.minusKey.isPressed || keyboard.numpadMinusKey.isPressed) ZoomMap(1f / (1f + Time.unscaledDeltaTime * 2f));
            if (keyboard.homeKey.wasPressedThisFrame) _mapCenter = new Vector2(transform.position.x, transform.position.z);
        }
        if (pad != null)
        {
            pan += pad.leftStick.ReadValue();
            ZoomMap(1f + (pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue()) * Time.unscaledDeltaTime * 2f);
            if (pad.buttonNorth.wasPressedThisFrame) _mapCenter = new Vector2(transform.position.x, transform.position.z);
        }
        float span = Countryside.Size / _mapZoom;
        _mapCenter += Vector2.ClampMagnitude(pan, 1f) * span * 0.6f * Time.unscaledDeltaTime;
        _mapCenter = Vector2.Max(Vector2.one * -Countryside.Size / 2, Vector2.Min(Vector2.one * Countryside.Size / 2, _mapCenter));
    }

    void ZoomMap(float factor) => _mapZoom = Mathf.Clamp(_mapZoom * factor, MapMinZoom, MapMaxZoom);

    void DrawMapTab(Rect area)
    {
        var city = CityGenerator.Current;
        var tex = city ? city.MapTexture : null;
        Fill(area, Panel);
        if (tex == null)
        {
            GUI.Label(area, "No map available", _centered);
            return;
        }

        // Mouse: drag to pan, wheel to zoom.
        var e = Event.current;
        float spanX = Countryside.Size / _mapZoom, spanZ = spanX * area.height / area.width;
        if (area.Contains(e.mousePosition))
        {
            if (e.type == EventType.MouseDrag)
            {
                _mapCenter += new Vector2(-e.delta.x * spanX / area.width, e.delta.y * spanZ / area.height);
                e.Use();
            }
            else if (e.type == EventType.ScrollWheel)
            {
                ZoomMap(e.delta.y > 0 ? 1f / 1.15f : 1.15f);
                e.Use();
            }
        }
        spanX = Countryside.Size / _mapZoom;
        spanZ = spanX * area.height / area.width;

        float half = Countryside.Size / 2;
        float minX = _mapCenter.x - spanX / 2, minZ = _mapCenter.y - spanZ / 2;
        GUI.DrawTextureWithTexCoords(area, tex, new Rect((minX + half) / Countryside.Size, (minZ + half) / Countryside.Size, spanX / Countryside.Size, spanZ / Countryside.Size));

        // Player marker, pointing the way the player faces.
        var p = transform.position;
        var marker = new Vector2(area.x + (p.x - minX) / spanX * area.width, area.y + (1f - (p.z - minZ) / spanZ) * area.height);
        if (area.Contains(marker))
        {
            var saved = GUI.matrix;
            GUIUtility.RotateAroundPivot(transform.eulerAngles.y, marker);
            GUI.DrawTexture(new Rect(marker.x - 14f, marker.y - 16f, 28f, 32f), _arrow);
            GUI.matrix = saved;
        }

        // Legend and location, bottom-left.
        var legend = new Rect(area.x + 16f, area.yMax - 230f, 250f, 214f);
        Fill(legend, new Color(0f, 0f, 0f, 0.65f));
        (string label, Color color)[] keys =
        {
            ("City streets", new Color(0.72f, 0.74f, 0.76f)), ("Dirt roads", new Color(0.78f, 0.66f, 0.47f)),
            ("Forest", new Color(0.26f, 0.4f, 0.25f)), ("Farmland", new Color(0.66f, 0.63f, 0.4f)),
            ("Beach", new Color(0.82f, 0.76f, 0.58f)), ("Mountains", new Color(0.68f, 0.66f, 0.63f)), ("Sea", new Color(0.16f, 0.3f, 0.43f)),
        };
        for (int i = 0; i < keys.Length; i++)
        {
            var row = new Rect(legend.x + 14f, legend.y + 12f + i * 28f, legend.width - 28f, 24f);
            Fill(new Rect(row.x, row.y + 4f, 16f, 16f), keys[i].color);
            GUI.Label(new Rect(row.x + 26f, row.y, row.width - 26f, row.height), keys[i].label, _small);
        }
        city.Describe(p, out var street, out var district);
        var where = new Rect(area.xMax - 470f, area.yMax - 74f, 454f, 58f);
        Fill(where, new Color(0f, 0f, 0f, 0.65f));
        _textRight.fontSize = 24;
        GUI.Label(new Rect(where.x, where.y + 4f, where.width - 14f, 28f), street, _textRight);
        _textRight.fontSize = 18;
        GUI.Label(new Rect(where.x, where.y + 30f, where.width - 14f, 24f), district, _textRight);
        _textRight.fontSize = 22;
    }

    void DrawControlsTab(Rect area)
    {
        float half = (area.width - 12f) / 2f;
        DrawControlColumn(new Rect(area.x, area.y, half, area.height), GeneralControls);
        DrawControlColumn(new Rect(area.x + half + 12f, area.y, half, area.height), PowerControls);
    }

    void DrawControlColumn(Rect area, (string action, string keys)[] controls)
    {
        const float rowHeight = 30f, spacing = 32f;
        Fill(area, Panel);
        float y = area.y + 10f;
        int stripe = 0;
        foreach (var (action, keys) in controls)
        {
            var row = new Rect(area.x + 10f, y, area.width - 20f, rowHeight);
            if (action.StartsWith("#"))
            {
                Fill(new Rect(row.x, row.yMax - 2f, row.width, 2f), Accent);
                _compact.normal.textColor = Accent;
                GUI.Label(new Rect(row.x + 8f, row.y, row.width, row.height), action.Substring(2), _compact);
                stripe = 0;
            }
            else
            {
                if (stripe++ % 2 == 0) Fill(row, new Color(1f, 1f, 1f, 0.05f));
                _compact.normal.textColor = Color.white;
                GUI.Label(new Rect(row.x + 8f, row.y, row.width, row.height), action, _compact);
                GUI.Label(new Rect(row.x, row.y, row.width - 8f, row.height), keys, _compactRight);
            }
            y += spacing;
        }
    }

    void DrawGameTab(Rect area)
    {
        var list = new Rect(area.x, area.y, area.width * 0.4f, 20f + GameItems.Length * (RowHeight + 4f));
        Fill(list, Panel);
        for (int i = 0; i < GameItems.Length; i++)
        {
            var row = new Rect(list.x + 10f, list.y + 10f + i * (RowHeight + 4f), list.width - 20f, RowHeight);
            bool selected = _row == i;
            Fill(row, selected ? Color.white : new Color(1f, 1f, 1f, 0.06f));
            _text.normal.textColor = selected ? Color.black : Color.white;
            GUI.Label(new Rect(row.x + 16f, row.y, row.width, row.height), GameItems[i], _text);
            if (Clicked(row)) { _row = i; RunGameItem(i); }
        }
    }

    static bool Clicked(Rect rect) => GUI.Button(rect, GUIContent.none, GUIStyle.none);

    void Fill(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, _white);
        GUI.color = previous;
    }

    // Map marker: white chevron with a dark outline, pointing up.
    static Texture2D MakeArrow()
    {
        const int w = 56, h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Vector2 tip = new(28, 4), left = new(4, 60), right = new(52, 60), notch = new(28, 44);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            var p = new Vector2(x + 0.5f, y + 0.5f);
            float d = Mathf.Max(Tri(p, tip, left, right), -Tri(p, left, notch, right));
            // GUI textures are drawn top-down, so flip rows.
            tex.SetPixel(x, h - 1 - y, d < -3f ? Color.white : d < 0.5f ? new Color(0.1f, 0.1f, 0.1f, Mathf.Clamp01(0.5f - d)) : Color.clear);
        }
        tex.Apply();
        return tex;

        static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            var g = (a + b + c) / 3f;
            return Mathf.Max(Edge(p, a, b, g), Mathf.Max(Edge(p, b, c, g), Edge(p, c, a, g)));
        }
        static float Edge(Vector2 p, Vector2 a, Vector2 b, Vector2 inside)
        {
            var e = (b - a).normalized;
            var n = new Vector2(e.y, -e.x);
            if (Vector2.Dot(inside - a, n) > 0) n = -n;
            return Vector2.Dot(p - a, n);
        }
    }

    void EnsureStyles()
    {
        if (_white == null)
        {
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
        }
        if (_arrow == null) _arrow = MakeArrow();
        if (_title != null) return;

        GUIStyle Make(int size, FontStyle style, TextAnchor anchor) => new(GUI.skin.label)
        {
            fontSize = size,
            fontStyle = style,
            alignment = anchor,
            wordWrap = true,
            normal = { textColor = Color.white },
        };
        _title = Make(64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft);
        _heading = Make(30, FontStyle.Bold, TextAnchor.UpperLeft);
        _text = Make(22, FontStyle.Normal, TextAnchor.MiddleLeft);
        _paragraph = Make(22, FontStyle.Normal, TextAnchor.UpperLeft);
        _compact = Make(18, FontStyle.Bold, TextAnchor.MiddleLeft);
        _compactRight = Make(18, FontStyle.Normal, TextAnchor.MiddleRight);
        _compactRight.wordWrap = false;
        _textRight = Make(22, FontStyle.Normal, TextAnchor.MiddleRight);
        _small = Make(18, FontStyle.Normal, TextAnchor.MiddleRight);
        _small.normal.textColor = new Color(1f, 1f, 1f, 0.75f);
        _centered = Make(22, FontStyle.Bold, TextAnchor.MiddleCenter);
    }
}
