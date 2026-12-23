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

    public float Current { get; private set; }
    public bool IsDead => Current <= 0f;

    Vector3 _spawnPosition;
    Quaternion _spawnRotation;
    float _lastDamageTime = float.NegativeInfinity;
    float _shownFraction = 1f;

    GUIStyle _label;
    static Texture2D _white;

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
        Current = Mathf.Max(0f, Current - amount);
        _lastDamageTime = Time.time;
        if (IsDead)
            Respawn();
    }

    public void Heal(float amount)
    {
        if (amount <= 0f) return;
        Current = Mathf.Min(MaxHealth, Current + amount);
    }

    void Respawn()
    {
        // CharacterController overrides position changes while enabled.
        var controller = GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
        if (controller != null) controller.enabled = true;
        Current = MaxHealth;
        _shownFraction = 1f;
    }

    void OnGUI()
    {
        if (_white == null)
        {
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
        }
        _label ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white },
        };

        const float width = 240f, height = 22f, margin = 20f, border = 2f;
        var outer = new Rect(Screen.width - width - margin, margin, width, height);
        var inner = new Rect(outer.x + border, outer.y + border, outer.width - border * 2f, outer.height - border * 2f);
        float fraction = Current / MaxHealth;

        DrawRect(outer, new Color(0f, 0f, 0f, 0.7f));
        // Recent damage lingers as a lighter strip that drains down to the real value.
        DrawRect(new Rect(inner.x, inner.y, inner.width * Mathf.Max(_shownFraction, fraction), inner.height),
            new Color(1f, 0.85f, 0.6f, 0.8f));
        DrawRect(new Rect(inner.x, inner.y, inner.width * fraction, inner.height),
            Color.Lerp(new Color(0.85f, 0.1f, 0.1f), new Color(0.2f, 0.85f, 0.25f), fraction));
        GUI.Label(outer, $"{Mathf.CeilToInt(Current)} / {Mathf.CeilToInt(MaxHealth)}", _label);
    }

    static void DrawRect(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, _white);
        GUI.color = previous;
    }
}
