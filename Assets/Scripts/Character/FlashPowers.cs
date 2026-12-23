using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// The Flash's powers.
//   Super speed: Sprint runs SprintBoost times faster, crackling with lightning.
//   Speed force: F (pad Y) slows the world to a crawl while Flash keeps full speed. Drains stamina.
//   Lightning dash: left mouse (pad right trigger) blinks forward and slams into whatever is there.
[RequireComponent(typeof(ThirdPersonController))]
public class FlashPowers : MonoBehaviour
{
    public const string Summary = "Super speed, speed force slow-motion and lightning dash.";

    [Tooltip("Characters who have these powers; empty means everyone")]
    public string[] Characters = { "Flash" };

    [Header("Super Speed")]
    public float SprintBoost = 6f;
    [Tooltip("Speed (m/s) above which lightning crackles around Flash")]
    public float LightningSpeed = 10f;
    public Color LightningColor = new(1f, 0.85f, 0.25f);

    [Header("Speed Force")]
    [Range(0.05f, 1f)] public float WorldTimeScale = 0.2f;
    [Tooltip("Stamina per real second")]
    public float SpeedForceDrain = 12f;

    [Header("Lightning Dash")]
    public float DashDistance = 14f;
    public float DashTime = 0.15f;
    public float DashStamina = 15f;
    public float DashCooldown = 0.5f;
    public float DashRadius = 2.5f;
    [Tooltip("Speed given to objects at the end of a dash, m/s")]
    public float DashLaunch = 12f;
    public float DashDamage = 30f;

    public bool Active { get; private set; }
    public bool SpeedForce { get; private set; }
    public bool Dashing { get; private set; }

    ThirdPersonController _thirdPerson;
    CharacterController _controller;
    StarterAssetsInputs _input;
    Animator _animator;
    Stamina _stamina;
    CharacterStats _stats;
    CharacterSwitcher _switcher;
    CinemachineBrain _brain;
    Transform _camera;

    TrailRenderer _trail;
    LineRenderer _arc;
    float _nextArcTime;

    Vector3 _dashDirection, _dashStart;
    float _dashElapsed, _dashReadyTime;

    // Flash's own actions run on real time during the speed force.
    float DeltaTime => SpeedForce ? Time.unscaledDeltaTime : Time.deltaTime;
    float Power => _stats != null ? _stats.Multiplier(CharacterStats.Stat.Power) : 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<FlashPowers>(out _))
                player.gameObject.AddComponent<FlashPowers>();
    }

    void Start()
    {
        _thirdPerson = GetComponent<ThirdPersonController>();
        _controller = GetComponent<CharacterController>();
        _input = GetComponent<StarterAssetsInputs>();
        _animator = GetComponent<Animator>();
        _stamina = GetComponent<Stamina>();
        _stats = GetComponent<CharacterStats>();
        if (Camera.main != null)
        {
            _camera = Camera.main.transform;
            _brain = Camera.main.GetComponent<CinemachineBrain>();
        }
        CreateLightning();
        if (TryGetComponent(out _switcher))
            _switcher.Switched += RefreshActive;
        RefreshActive();
    }

    void OnDestroy()
    {
        if (_switcher != null)
            _switcher.Switched -= RefreshActive;
        TimeControl.Release(this);
    }

    void RefreshActive()
    {
        Active = CharacterSwitcher.IsWorn(gameObject, Characters);
        _thirdPerson.SprintBoost = Active ? SprintBoost : 1f;
        if (!Active)
        {
            SetSpeedForce(false);
            EndDash();
            ShowLightning(false);
        }
    }

    void Update()
    {
        if (!Active || PauseMenu.IsOpen) return;
        if (SwitchWheel.Busy)
        {
            SetSpeedForce(false);
            if (Dashing) Dash();
            return;
        }

        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        var pad = Gamepad.current;
        bool togglePressed = keyboard?.fKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true;
        bool dashPressed = mouse?.leftButton.wasPressedThisFrame == true || pad?.rightTrigger.wasPressedThisFrame == true;

        if (togglePressed)
            SetSpeedForce(!SpeedForce && Spend(1f));
        if (SpeedForce && !Spend(SpeedForceDrain * Time.unscaledDeltaTime))
            SetSpeedForce(false);

        if (Dashing)
            Dash();
        else if (dashPressed && Time.unscaledTime >= _dashReadyTime && Spend(DashStamina))
            StartDash();

        var flat = new Vector3(_controller.velocity.x, 0f, _controller.velocity.z);
        ShowLightning(Dashing || flat.magnitude > LightningSpeed);
        if (_arc.enabled && Time.unscaledTime >= _nextArcTime)
            JitterArc();
    }

    void SetSpeedForce(bool on)
    {
        if (SpeedForce == on) return;
        SpeedForce = on;
        _thirdPerson.IgnoreTimeScale = on;
        if (_animator != null) _animator.updateMode = on ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;
        // Keep the camera keeping up with Flash rather than with the slowed world.
        if (_brain != null) _brain.IgnoreTimeScale = on;
        if (on) TimeControl.Request(this, WorldTimeScale);
        else TimeControl.Release(this);
    }

    void StartDash()
    {
        var forward = Flatten(_camera != null ? _camera.forward : transform.forward);
        var right = Vector3.Cross(Vector3.up, forward);
        var pushed = forward * _input.move.y + right * _input.move.x;
        _dashDirection = pushed.sqrMagnitude > 0.01f ? pushed.normalized : forward;
        _dashStart = transform.position;
        _dashElapsed = 0f;
        Dashing = true;
        _thirdPerson.Flying = true;
        transform.rotation = Quaternion.LookRotation(_dashDirection);
    }

    void Dash()
    {
        float dt = DeltaTime;
        _dashElapsed += dt;
        var flags = _controller.Move(_dashDirection * (DashDistance / DashTime * dt) + Vector3.down * (2f * dt));
        bool blocked = (flags & CollisionFlags.Sides) != 0;
        if (!blocked && _dashElapsed < DashTime) return;

        // Slam into whatever is at the end of the dash.
        var end = transform.position + _dashDirection * 0.8f + Vector3.up;
        Impact.Blast(end, DashRadius * Power, DashLaunch * Power, DashDamage * Power, transform);
        Impact.Tracer(this, _dashStart + Vector3.up, transform.position + Vector3.up, LightningColor, 0.35f, 0.3f);
        Impact.LightFlash(this, end, LightningColor, 6f, 8f, 0.25f);
        EndDash();
        _dashReadyTime = Time.unscaledTime + DashCooldown;
    }

    void EndDash()
    {
        if (!Dashing) return;
        Dashing = false;
        _thirdPerson.Flying = false;
    }

    // ---- Lightning -----------------------------------------------------------------------------

    void CreateLightning()
    {
        var material = Impact.Unlit();

        var trailObject = new GameObject("LightningTrail");
        trailObject.transform.SetParent(transform, false);
        trailObject.transform.localPosition = Vector3.up;
        _trail = trailObject.AddComponent<TrailRenderer>();
        _trail.sharedMaterial = material;
        _trail.time = 0.3f;
        _trail.minVertexDistance = 0.1f;
        _trail.widthCurve = AnimationCurve.Linear(0f, 0.6f, 1f, 0f);
        _trail.colorGradient = new Gradient
        {
            colorKeys = new[]
            {
                new GradientColorKey(LightningColor, 0f),
                new GradientColorKey(new Color(1f, 0.35f, 0.1f), 1f),
            },
            alphaKeys = new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) },
        };
        _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _trail.emitting = false;

        _arc = Impact.NewLine("LightningArc", 10);
        _arc.transform.SetParent(transform, false);
        _arc.useWorldSpace = true;
        _arc.widthMultiplier = 0.04f;
        _arc.startColor = _arc.endColor = Color.Lerp(LightningColor, Color.white, 0.5f);
        _arc.enabled = false;
    }

    void ShowLightning(bool on)
    {
        if (_trail == null) return;
        _trail.emitting = on;
        _arc.enabled = on;
    }

    // A fresh zigzag from feet to head every few hundredths of a second.
    void JitterArc()
    {
        _nextArcTime = Time.unscaledTime + 0.04f;
        float height = _controller.height * transform.lossyScale.y;
        var side = transform.right * Random.Range(-0.4f, 0.4f);
        for (int i = 0; i < _arc.positionCount; i++)
        {
            float k = i / (_arc.positionCount - 1f);
            var jitter = Random.insideUnitSphere * 0.25f;
            _arc.SetPosition(i, transform.position + Vector3.up * (height * k) + side * (1f - k) + jitter - transform.forward * 0.3f);
        }
    }

    bool Spend(float amount) => _stamina == null || _stamina.TrySpend(amount);

    static Vector3 Flatten(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
    }
}
