using StarterAssets;
using UnityEngine;

// Player stamina, shown under the health bar. Sprinting, flying, boosting and laser eyes drain it;
// how fast it drains and refills depends on which character is worn. When it runs out the player
// can't sprint, fly or fire until it refills to RecoverAt.
[DefaultExecutionOrder(-50)] // Runs before ThirdPersonController so a blocked sprint never applies.
public class Stamina : MonoBehaviour
{
    [System.Serializable]
    public class CharacterProfile
    {
        [Tooltip("Model name, as listed in CharacterSwitcher")]
        public string Character;
        public float MaxStamina = 100f;
        [Tooltip("Above 1 tires faster, below 1 tires slower")]
        public float DrainMultiplier = 1f;
        public float RegenMultiplier = 1f;
    }

    [Header("Drain per second")]
    public float SprintDrain = 15f;
    public float FlyDrain = 5f;
    public float BoostDrain = 20f;
    public float LaserDrain = 20f;

    [Header("Recovery")]
    public float RegenRate = 20f;
    [Tooltip("Seconds without draining before stamina refills")]
    public float RegenDelay = 1f;
    [Tooltip("Fraction of max stamina needed to use abilities again after running out")]
    [Range(0f, 1f)] public float RecoverAt = 0.3f;

    [Header("Characters")]
    public CharacterProfile Default = new() { Character = "Default" };
    public CharacterProfile[] Characters =
    {
        new() { Character = "SuperHuman", MaxStamina = 150f, DrainMultiplier = 0.5f, RegenMultiplier = 1.5f },
        new() { Character = "Armature", MaxStamina = 100f, DrainMultiplier = 1.5f, RegenMultiplier = 1f },
        new() { Character = "Hulk", MaxStamina = 120f, DrainMultiplier = 1.2f, RegenMultiplier = 1.3f },
        new() { Character = "Flash", MaxStamina = 130f, DrainMultiplier = 0.8f, RegenMultiplier = 2f },
    };

    public float Current { get; private set; }
    public float Max => Profile.MaxStamina * _statMultiplier;
    public bool Exhausted { get; private set; }

    StarterAssetsInputs _input;
    SuperPowers _powers;
    CharacterSwitcher _switcher;
    CharacterProfile _profile;
    float _statMultiplier = 1f;
    float _lastDrainTime = float.NegativeInfinity;
    float _shownFraction = 1f;

    CharacterProfile Profile => _profile ??= FindProfile();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<Stamina>(out _))
                player.gameObject.AddComponent<Stamina>();
    }

    void Start()
    {
        _input = GetComponent<StarterAssetsInputs>();
        _powers = GetComponent<SuperPowers>();
        if (TryGetComponent(out _switcher))
            _switcher.Switched += OnSwitched;
        Current = Max;
    }

    void OnDestroy()
    {
        if (_switcher != null)
            _switcher.Switched -= OnSwitched;
    }

    // Keep the same fraction of stamina across characters with different maximums.
    void OnSwitched()
    {
        float fraction = Current / Max;
        _profile = null;
        Current = fraction * Max;
    }

    void Update()
    {
        bool moving = _input.move != Vector2.zero;
        bool flying = _powers != null && _powers.Flying;
        bool firing = _powers != null && _powers.Firing;

        float drain = 0f;
        if (flying) drain += FlyDrain + (_input.sprint && moving ? BoostDrain : 0f);
        else if (_input.sprint && moving) drain += SprintDrain;
        if (firing) drain += LaserDrain;

        if (drain > 0f && !Exhausted)
        {
            Current = Mathf.Max(0f, Current - drain * Profile.DrainMultiplier / _statMultiplier * Time.deltaTime);
            _lastDrainTime = Time.time;
            if (Current <= 0f)
                Exhausted = true;
        }
        else if (Time.time - _lastDrainTime >= RegenDelay)
        {
            Current = Mathf.Min(Max, Current + RegenRate * Profile.RegenMultiplier * Time.deltaTime);
        }

        if (Exhausted && Current >= Max * RecoverAt)
            Exhausted = false;
        if (Exhausted)
            _input.sprint = false;

        _shownFraction = Mathf.MoveTowards(_shownFraction, Current / Max, Time.deltaTime * 0.5f);
    }

    // One-off cost for an action (leap, smash); false if there isn't enough stamina for it.
    public bool TrySpend(float amount)
    {
        float cost = amount * Profile.DrainMultiplier / _statMultiplier;
        if (Exhausted || Current < cost) return false;
        Current -= cost;
        _lastDrainTime = Time.time;
        if (Current <= 0f) Exhausted = true;
        return true;
    }

    public void Refill()
    {
        Current = Max;
        Exhausted = false;
    }

    // CharacterStats scales max stamina by Endurance and divides drain by it.
    public void SetStatMultiplier(float multiplier)
    {
        float fraction = Max > 0f ? Current / Max : 1f;
        _statMultiplier = multiplier;
        Current = fraction * Max;
    }

    CharacterProfile FindProfile()
    {
        var name = CharacterSwitcher.CurrentCharacter(gameObject);
        foreach (var profile in Characters)
            if (profile.Character == name)
                return profile;
        return Default;
    }

    void OnGUI()
    {
        // GTA's special-ability yellow, dimmed while exhausted.
        var color = Exhausted ? new Color(0.5f, 0.42f, 0.18f) : new Color(0.96f, 0.78f, 0.25f);
        HudBar.Draw(1, Current / Max, _shownFraction, color);
    }
}
