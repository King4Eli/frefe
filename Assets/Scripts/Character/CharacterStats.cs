using System;
using System.Linq;
using StarterAssets;
using UnityEngine;

// Stat trade-off: every character spreads a fixed budget of points over four stats, so raising
// one means lowering another. Each point above or below 5 changes that stat's effect by 10%.
// Spreads are saved per character and applied to Health, Stamina, movement and SuperPowers.
public class CharacterStats : MonoBehaviour
{
    public enum Stat { Vitality, Endurance, Speed, Power }
    public static readonly Stat[] All = (Stat[])Enum.GetValues(typeof(Stat));

    public const int MinPoints = 1, MaxPoints = 10, Budget = 20;

    [Serializable]
    public class Preset
    {
        [Tooltip("Model name, as listed in CharacterSwitcher")]
        public string Character;
        public int Vitality = 5, Endurance = 5, Speed = 5, Power = 5;

        public int[] ToArray() => new[] { Vitality, Endurance, Speed, Power };
    }

    [Tooltip("Starting spread per character; characters not listed start at 5 in everything")]
    public Preset[] Presets =
    {
        new() { Character = "SuperHuman", Vitality = 3, Endurance = 4, Speed = 6, Power = 7 },
        new() { Character = "Armature", Vitality = 6, Endurance = 6, Speed = 5, Power = 3 },
        new() { Character = "Hulk", Vitality = 8, Endurance = 4, Speed = 2, Power = 6 },
        new() { Character = "Flash", Vitality = 4, Endurance = 5, Speed = 9, Power = 2 },
        new() { Character = "Human", Vitality = 5, Endurance = 5, Speed = 5, Power = 5 },
    };

    public event Action Changed;
    public string Character { get; private set; }
    public int Unspent => Budget - _points.Sum();

    int[] _points = { 5, 5, 5, 5 };

    ThirdPersonController _thirdPerson;
    SuperPowers _powers;
    Health _health;
    Stamina _stamina;
    CharacterSwitcher _switcher;
    float _baseHealth, _baseMove, _baseSprint, _baseFly, _baseBoost, _baseLaserForce, _baseLaserRange;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<CharacterStats>(out _))
                player.gameObject.AddComponent<CharacterStats>();
    }

    void Start()
    {
        _thirdPerson = GetComponent<ThirdPersonController>();
        _powers = GetComponent<SuperPowers>();
        _health = GetComponent<Health>();
        _stamina = GetComponent<Stamina>();

        // Stats scale these inspector values rather than replacing them.
        _baseMove = _thirdPerson.MoveSpeed;
        _baseSprint = _thirdPerson.SprintSpeed;
        if (_health != null) _baseHealth = _health.MaxHealth;
        if (_powers != null)
        {
            _baseFly = _powers.FlySpeed;
            _baseBoost = _powers.BoostSpeed;
            _baseLaserForce = _powers.LaserForce;
            _baseLaserRange = _powers.LaserRange;
        }

        if (TryGetComponent(out _switcher))
            _switcher.Switched += LoadCurrentCharacter;
        LoadCurrentCharacter();
    }

    void OnDestroy()
    {
        if (_switcher != null)
            _switcher.Switched -= LoadCurrentCharacter;
    }

    public int Get(Stat stat) => _points[(int)stat];
    public float Multiplier(Stat stat) => 1f + (Get(stat) - 5) * 0.1f;
    public bool CanRaise(Stat stat) => Get(stat) < MaxPoints && Unspent > 0;
    public bool CanLower(Stat stat) => Get(stat) > MinPoints;

    public void Raise(Stat stat)
    {
        if (!CanRaise(stat)) return;
        _points[(int)stat]++;
        Commit();
    }

    public void Lower(Stat stat)
    {
        if (!CanLower(stat)) return;
        _points[(int)stat]--;
        Commit();
    }

    public void ResetToPreset()
    {
        _points = PresetFor(Character);
        Commit();
    }

    public static string Description(Stat stat) => stat switch
    {
        Stat.Vitality => "Maximum health.",
        Stat.Endurance => "Maximum stamina, and how slowly sprinting, flying and lasers drain it.",
        Stat.Speed => "Running, sprinting and flight speed.",
        Stat.Power => "Strength of your powers: laser push and reach, the size and force of Hulk's smashes, the hit at the end of Flash's dash, or weapon damage.",
        _ => "",
    };

    // The stat's current effect, e.g. "130 HP" or "x1.2".
    public string Effect(Stat stat) => stat switch
    {
        Stat.Vitality when _health != null => $"{_health.MaxHealth:0} HP",
        Stat.Endurance when _stamina != null => $"{_stamina.Max:0} stamina",
        _ => $"x{Multiplier(stat):0.0}",
    };

    void Commit()
    {
        Save();
        Apply();
        Changed?.Invoke();
    }

    void Apply()
    {
        if (_health != null)
            _health.SetMaxHealth(_baseHealth * Multiplier(Stat.Vitality));
        if (_stamina != null)
            _stamina.SetStatMultiplier(Multiplier(Stat.Endurance));

        float speed = Multiplier(Stat.Speed);
        _thirdPerson.MoveSpeed = _baseMove * speed;
        _thirdPerson.SprintSpeed = _baseSprint * speed;

        if (_powers != null)
        {
            float power = Multiplier(Stat.Power);
            _powers.FlySpeed = _baseFly * speed;
            _powers.BoostSpeed = _baseBoost * speed;
            _powers.LaserForce = _baseLaserForce * power;
            _powers.LaserRange = _baseLaserRange * power;
        }
    }

    void LoadCurrentCharacter()
    {
        Character = CharacterSwitcher.CurrentCharacter(gameObject) ?? "Player";
        _points = Load(Character) ?? PresetFor(Character);
        Apply();
        Changed?.Invoke();
    }

    int[] PresetFor(string character)
    {
        var preset = Presets.FirstOrDefault(p => p.Character == character);
        return preset != null && IsValid(preset.ToArray()) ? preset.ToArray() : new[] { 5, 5, 5, 5 };
    }

    static bool IsValid(int[] points) =>
        points.Length == All.Length && points.All(p => p >= MinPoints && p <= MaxPoints) && points.Sum() <= Budget;

    static string SaveKey(string character) => $"frefe.stats.{character}";

    void Save()
    {
        PlayerPrefs.SetString(SaveKey(Character), string.Join(",", _points));
        PlayerPrefs.Save();
    }

    static int[] Load(string character)
    {
        var saved = PlayerPrefs.GetString(SaveKey(character), "");
        var parts = saved.Split(',');
        var points = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i], out points[i]))
                return null;
        return IsValid(points) ? points : null;
    }
}
