using StarterAssets;
using UnityEngine;

// Player health, shown as a bar in the top-right corner.
// Call TakeDamage / Heal from anything that hurts or helps the player; at zero health the
// player respawns where they started with full health.
public class Health : MonoBehaviour
{
    public float MaxHealth = 100f;
    [Tooltip("Health regained per second after not taking damage for RegenDelay seconds")]
    public float RegenRate = 5f;
    public float RegenDelay = 4f;
    [Tooltip("Scales incoming damage; tough characters set this below 1")]
    public float DamageMultiplier = 1f;

    public float Current { get; private set; }
    public bool IsDead => Current <= 0f;

    Vector3 _spawnPosition;
    Quaternion _spawnRotation;
    float _lastDamageTime = float.NegativeInfinity;
    float _shownFraction = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<Health>(out _))
                player.gameObject.AddComponent<Health>();
    }

    void Start()
    {
        Current = MaxHealth;
        _spawnPosition = transform.position;
        _spawnRotation = transform.rotation;
    }

    void Update()
    {
        if (Current < MaxHealth && Time.time - _lastDamageTime >= RegenDelay)
            Current = Mathf.Min(MaxHealth, Current + RegenRate * Time.deltaTime);
        _shownFraction = Mathf.MoveTowards(_shownFraction, Current / MaxHealth, Time.deltaTime * 0.5f);
    }

    public void TakeDamage(float amount)
    {
        if (amount <= 0f || IsDead) return;
        Current = Mathf.Max(0f, Current - amount * DamageMultiplier);
        _lastDamageTime = Time.time;
        if (IsDead)
            Respawn();
    }

    public void Heal(float amount)
    {
        if (amount <= 0f) return;
        Current = Mathf.Min(MaxHealth, Current + amount);
    }

    // Keeps the same fraction of health when the maximum changes.
    public void SetMaxHealth(float max)
    {
        float fraction = MaxHealth > 0f ? Current / MaxHealth : 1f;
        MaxHealth = max;
        Current = fraction * max;
    }

    public void Respawn()
    {
        // CharacterController overrides position changes while enabled.
        var controller = GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
        if (controller != null) controller.enabled = true;
        Current = MaxHealth;
        _shownFraction = 1f;
        if (TryGetComponent<Stamina>(out var stamina))
            stamina.Refill();
    }

    void OnGUI()
    {
        float fraction = Current / MaxHealth;
        HudBar.Draw(HudBar.Row(0, 22f), fraction, _shownFraction,
            Color.Lerp(new Color(0.85f, 0.1f, 0.1f), new Color(0.2f, 0.85f, 0.25f), fraction),
            $"{Mathf.CeilToInt(Current)} / {Mathf.CeilToInt(MaxHealth)}");
    }
}
