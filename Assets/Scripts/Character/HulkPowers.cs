using System.Collections;
using System.Collections.Generic;
using Frefe.City;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

// Hulk's powers.
//   Super leap: hold Jump to crouch and charge, release to leap the way you're pushing (or where the
//               camera faces). A longer charge leaps higher and farther. Move steers in mid-air.
//   Landing smash: landing from a leap smashes the ground; the harder the landing, the bigger.
//   Thunder slam: left mouse (pad right trigger) slams the ground around Hulk.
//   Tough skin: takes DamageTaken of normal damage.
// Smashes launch anything with physics, knock traffic loose and hurt anything with Health.
[DefaultExecutionOrder(-40)] // Before ThirdPersonController, so charging never starts a normal jump.
[RequireComponent(typeof(ThirdPersonController))]
public class HulkPowers : MonoBehaviour
{
    public const string Summary = "Super leap, landing smash, thunder slam and tough skin.";

    [Tooltip("Characters who have these powers; empty means everyone")]
    public string[] Characters = { "Hulk" };

    [Header("Super Leap")]
    public float ChargeTime = 1f;
    public float MinLeapHeight = 3f, MaxLeapHeight = 20f;
    public float MinLeapSpeed = 6f, MaxLeapSpeed = 28f;
    public float LeapGravity = -25f;
    [Tooltip("Mid-air steering acceleration, m/s²")]
    public float AirControl = 8f;
    [Tooltip("Stamina for a full charge; shorter charges cost less")]
    public float LeapStamina = 25f;
    [Tooltip("How far the body crouches at full charge, in metres")]
    public float CrouchDepth = 0.35f;

    [Header("Smash")]
    public float SlamRadius = 6f;
    [Tooltip("Speed given to objects at the centre of a smash, m/s")]
    public float SlamLaunch = 14f;
    public float SlamDamage = 40f;
    public float SlamStamina = 30f;
    public float SlamCooldown = 0.8f;
    [Tooltip("Landing speed (m/s) that makes a full-size landing smash")]
    public float FullLandingSpeed = 30f;
    public Color ShockwaveColor = new(0.6f, 1f, 0.4f);

    [Header("Tough Skin")]
    [Range(0f, 1f)] public float DamageTaken = 0.5f;

    public bool Active { get; private set; }
    public bool Charging { get; private set; }
    public bool Leaping { get; private set; }

    ThirdPersonController _thirdPerson;
    CharacterController _controller;
    StarterAssetsInputs _input;
    Animator _animator;
    Health _health;
    Stamina _stamina;
    CharacterStats _stats;
    CharacterSwitcher _switcher;
    Transform _camera;
    Transform _hips;

    float _charge, _dip, _slamReadyTime;
    Vector3 _velocity;
    readonly Collider[] _overlaps = new Collider[128];
    readonly HashSet<Object> _smashed = new();
    static Material _shockwaveMaterial;

    static readonly int AnimSpeed = Animator.StringToHash("Speed");
    static readonly int AnimGrounded = Animator.StringToHash("Grounded");
    static readonly int AnimJump = Animator.StringToHash("Jump");
    static readonly int AnimFreeFall = Animator.StringToHash("FreeFall");

    float Power => _stats != null ? _stats.Multiplier(CharacterStats.Stat.Power) : 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<HulkPowers>(out _))
                player.gameObject.AddComponent<HulkPowers>();
    }

    void Start()
    {
        _thirdPerson = GetComponent<ThirdPersonController>();
        _controller = GetComponent<CharacterController>();
        _input = GetComponent<StarterAssetsInputs>();
        _animator = GetComponent<Animator>();
        _health = GetComponent<Health>();
        _stamina = GetComponent<Stamina>();
        _stats = GetComponent<CharacterStats>();
        if (Camera.main != null)
            _camera = Camera.main.transform;
        if (TryGetComponent(out _switcher))
            _switcher.Switched += RefreshActive;
        RefreshActive();
    }

    void OnDestroy()
    {
        if (_switcher != null)
            _switcher.Switched -= RefreshActive;
    }

    void RefreshActive()
    {
        Active = CharacterSwitcher.IsWorn(gameObject, Characters);
        _hips = _animator != null && _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (Charging || Leaping)
        {
            Charging = Leaping = false;
            _thirdPerson.Flying = false;
        }
        if (_health != null)
            _health.DamageMultiplier = Active ? DamageTaken : 1f;
    }

    void Update()
    {
        if (PauseMenu.IsOpen || !Active) return;

        // While switching, a leap carries on but takes no input, and a charge is dropped.
        bool switching = SwitchWheel.Busy;
        if (switching && Charging)
        {
            Charging = false;
            _thirdPerson.Flying = false;
        }
        var keyboard = switching ? null : Keyboard.current;
        var mouse = switching ? null : Mouse.current;
        var pad = switching ? null : Gamepad.current;
        bool jumpPressed = keyboard?.spaceKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true;
        bool jumpHeld = keyboard?.spaceKey.isPressed == true || pad?.buttonSouth.isPressed == true;
        bool slamPressed = mouse?.leftButton.wasPressedThisFrame == true || pad?.rightTrigger.wasPressedThisFrame == true;

        _dip = Mathf.MoveTowards(_dip, 0f, Time.deltaTime * 4f);

        if (Leaping)
        {
            Leap();
            return;
        }

        if (!Charging && jumpPressed && _thirdPerson.Grounded)
        {
            Charging = true;
            _charge = 0f;
            _input.jump = false;
            _thirdPerson.Flying = true;
        }
        if (Charging)
        {
            _charge = Mathf.Min(1f, _charge + Time.deltaTime / ChargeTime);
            _controller.Move(Vector3.down * (2f * Time.deltaTime)); // stay planted while crouching
            SetAnimator(grounded: true);
            if (!jumpHeld) Release();
            return;
        }

        if (slamPressed && _thirdPerson.Grounded && Time.time >= _slamReadyTime && Spend(SlamStamina))
        {
            _slamReadyTime = Time.time + SlamCooldown;
            _dip = 1f;
            Smash(transform.position, 1f);
        }
    }

    void LateUpdate()
    {
        if (!Active || _hips == null) return;
        float crouch = Charging ? _charge : _dip * 0.6f;
        if (crouch > 0.001f)
            _hips.position -= Vector3.up * (CrouchDepth * crouch * transform.lossyScale.y);
    }

    void Release()
    {
        Charging = false;
        if (!Spend(LeapStamina * Mathf.Lerp(0.3f, 1f, _charge)))
        {
            _thirdPerson.Flying = false;
            return;
        }

        var direction = InputDirection(out bool pushing);
        if (!pushing) direction = Flatten(_camera != null ? _camera.forward : transform.forward);
        float height = Mathf.Lerp(MinLeapHeight, MaxLeapHeight, _charge) * Power;
        float speed = Mathf.Lerp(MinLeapSpeed, MaxLeapSpeed, _charge) * Power;
        _velocity = direction * speed + Vector3.up * Mathf.Sqrt(2f * -LeapGravity * height);
        transform.rotation = Quaternion.LookRotation(direction);
        Leaping = true;
        if (_animator != null) _animator.SetBool(AnimJump, true);
    }

    void Leap()
    {
        float dt = Time.deltaTime;
        _velocity += InputDirection(out _) * (AirControl * dt);
        _velocity.y += LeapGravity * dt;

        var flags = _controller.Move(_velocity * dt);
        if ((flags & CollisionFlags.Above) != 0 && _velocity.y > 0f)
            _velocity.y = 0f;

        var flat = new Vector3(_velocity.x, 0f, _velocity.z);
        if (flat.sqrMagnitude > 0.25f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 1f - Mathf.Exp(-6f * dt));
        SetAnimator(grounded: false);

        if ((flags & CollisionFlags.Below) != 0 && _velocity.y <= 0f)
            Land(-_velocity.y);
    }

    void Land(float impactSpeed)
    {
        Leaping = false;
        _thirdPerson.Flying = false;
        _input.jump = false; // a jump held through the landing shouldn't hop
        _dip = 1f;
        SetAnimator(grounded: true);
        Smash(transform.position, Mathf.Clamp(impactSpeed / FullLandingSpeed, 0.3f, 1.5f));
    }

    void Smash(Vector3 center, float size)
    {
        float radius = SlamRadius * size * Power;
        float launch = SlamLaunch * size * Power;
        float damage = SlamDamage * size * Power;

        _smashed.Clear();
        int count = Physics.OverlapSphereNonAlloc(center, radius, _overlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = _overlaps[i];
            if (hit.transform.IsChildOf(transform)) continue;

            // Traffic is moved by script; give it a body so it can be thrown.
            var car = hit.GetComponentInParent<TrafficCar>();
            if (car != null && car.enabled && _smashed.Add(car))
            {
                car.enabled = false;
                var carBody = car.gameObject.AddComponent<Rigidbody>();
                carBody.mass = 1200f;
                carBody.interpolation = RigidbodyInterpolation.Interpolate;
                _smashed.Add(carBody);
                carBody.AddExplosionForce(launch, center, radius, 1f, ForceMode.VelocityChange);
            }

            var body = hit.attachedRigidbody;
            if (body != null && !body.isKinematic && _smashed.Add(body))
                body.AddExplosionForce(launch, center, radius, 1f, ForceMode.VelocityChange);

            var health = hit.GetComponentInParent<Health>();
            if (health != null && health != _health && _smashed.Add(health))
            {
                float falloff = 1f - Mathf.Clamp01(Vector3.Distance(center, hit.ClosestPoint(center)) / radius);
                health.TakeDamage(damage * falloff);
            }
        }

        var material = ShockwaveMaterial();
        if (material != null)
            StartCoroutine(Shockwave(center, radius, material));
    }

    // An expanding, fading ring along the ground.
    IEnumerator Shockwave(Vector3 center, float radius, Material material)
    {
        const int points = 48;
        const float duration = 0.4f;
        var ring = new GameObject("Shockwave").AddComponent<LineRenderer>();
        ring.transform.position = center + Vector3.up * 0.15f;
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = points;
        ring.sharedMaterial = material;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float r = Mathf.Lerp(0.5f, radius, 1f - (1f - k) * (1f - k));
            for (int i = 0; i < points; i++)
            {
                float angle = i * Mathf.PI * 2f / points;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r));
            }
            var color = ShockwaveColor;
            color.a = 1f - k;
            ring.startColor = ring.endColor = color;
            ring.widthMultiplier = Mathf.Lerp(0.6f, 0.05f, k);
            yield return null;
        }
        Destroy(ring.gameObject);
    }

    static Material ShockwaveMaterial()
    {
        if (_shockwaveMaterial != null) return _shockwaveMaterial;
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        return shader != null ? _shockwaveMaterial = new Material(shader) : null;
    }

    // Move input turned into a flat world direction relative to the camera.
    Vector3 InputDirection(out bool pushing)
    {
        var forward = Flatten(_camera != null ? _camera.forward : transform.forward);
        var right = Vector3.Cross(Vector3.up, forward);
        var direction = forward * _input.move.y + right * _input.move.x;
        pushing = direction.sqrMagnitude > 0.01f;
        return pushing ? direction.normalized : Vector3.zero;
    }

    static Vector3 Flatten(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
    }

    bool Spend(float amount) => _stamina == null || _stamina.TrySpend(amount);

    void SetAnimator(bool grounded)
    {
        if (_animator == null) return;
        if (grounded) _animator.SetFloat(AnimSpeed, 0f);
        _animator.SetBool(AnimGrounded, grounded);
        _animator.SetBool(AnimFreeFall, !grounded);
        if (grounded) _animator.SetBool(AnimJump, false);
    }
}
