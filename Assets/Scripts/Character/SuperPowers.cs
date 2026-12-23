using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

// Flight and laser eyes for the third-person player.
//   Flight: press Jump in mid-air (or F / pad Y) to take off. Move flies toward where the camera
//           looks, Jump rises, Ctrl/C (pad B) sinks, Sprint boosts. Sink onto the ground or press F to land.
//   Laser eyes: hold the left mouse button (pad right trigger) to fire at the camera's aim point.
[RequireComponent(typeof(ThirdPersonController))]
public class SuperPowers : MonoBehaviour
{
    public const string Summary = "Flight and laser eyes.";

    [Tooltip("Characters who have these powers; empty means everyone")]
    public string[] Characters = { "SuperHuman", "Armature" };

    [Header("Flight")]
    public float FlySpeed = 12f;
    public float BoostSpeed = 35f;
    public float VerticalSpeed = 8f;
    [Tooltip("How quickly flight velocity catches up with input")]
    public float FlyAcceleration = 4f;
    [Tooltip("How far the body leans forward at full speed, in degrees")]
    public float MaxLean = 75f;

    [Header("Laser Eyes")]
    public Material LaserMaterial;
    public Color LaserColor = new(1f, 0.1f, 0.05f);
    public float LaserRange = 200f;
    public float LaserWidth = 0.04f;
    [Tooltip("Push applied to rigidbodies the beams hit")]
    public float LaserForce = 30f;
    [Tooltip("Left eye offset from the head bone (x is mirrored for the right eye). Used when the model has no eye bones")]
    public Vector3 EyeOffset = new(0.035f, 0.08f, 0.1f);

    public bool Active { get; private set; } = true;
    public bool Flying { get; private set; }
    public bool Firing { get; private set; }

    ThirdPersonController _thirdPerson;
    CharacterSwitcher _switcher;
    CharacterController _controller;
    StarterAssetsInputs _input;
    Animator _animator;
    Stamina _stamina;
    Transform _camera;
    Transform _hips, _head, _leftEye, _rightEye;
    Quaternion _headToRoot;

    Vector3 _velocity;
    float _lean, _targetLean;

    LineRenderer[] _beams;
    Light _impactLight;
    readonly RaycastHit[] _hits = new RaycastHit[16];

    static readonly int AnimSpeed = Animator.StringToHash("Speed");
    static readonly int AnimMotionSpeed = Animator.StringToHash("MotionSpeed");
    static readonly int AnimGrounded = Animator.StringToHash("Grounded");
    static readonly int AnimJump = Animator.StringToHash("Jump");
    static readonly int AnimFreeFall = Animator.StringToHash("FreeFall");

    // Players that were not set up through the editor still get powers.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<SuperPowers>(out _))
                player.gameObject.AddComponent<SuperPowers>();
    }

    void Start()
    {
        _thirdPerson = GetComponent<ThirdPersonController>();
        _controller = GetComponent<CharacterController>();
        _input = GetComponent<StarterAssetsInputs>();
        _animator = GetComponent<Animator>();
        _stamina = GetComponent<Stamina>();
        BindSkeleton();
        if (Camera.main != null)
            _camera = Camera.main.transform;

        var material = LaserMaterial != null ? LaserMaterial : CreateLaserMaterial();
        _beams = new[] { CreateBeam("LeftEyeBeam", material), CreateBeam("RightEyeBeam", material) };

        var lightObject = new GameObject("LaserImpactLight");
        lightObject.transform.SetParent(transform, false);
        _impactLight = lightObject.AddComponent<Light>();
        _impactLight.type = LightType.Point;
        _impactLight.color = LaserColor;
        _impactLight.range = 4f;
        _impactLight.intensity = 6f;
        _impactLight.enabled = false;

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
        if (!Active)
        {
            SetFlying(false);
            Firing = false;
        }
    }

    // Called again by CharacterSwitcher whenever the model changes.
    public void BindSkeleton()
    {
        _hips = _head = _leftEye = _rightEye = null;
        if (_animator == null || !_animator.isHuman) return;
        _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
        _head = _animator.GetBoneTransform(HumanBodyBones.Head);
        _leftEye = _animator.GetBoneTransform(HumanBodyBones.LeftEye);
        _rightEye = _animator.GetBoneTransform(HumanBodyBones.RightEye);
        // Bone axes are arbitrary; remember how the head sits relative to the body's facing.
        if (_head != null)
            _headToRoot = Quaternion.Inverse(_head.rotation) * transform.rotation;
    }

    void Update()
    {
        if (PauseMenu.IsOpen || !Active)
        {
            Firing = false;
            return;
        }

        // While switching, flight carries on but takes no input.
        bool switching = SwitchWheel.Busy;
        var keyboard = switching ? null : Keyboard.current;
        var mouse = switching ? null : Mouse.current;
        var pad = switching ? null : Gamepad.current;

        bool togglePressed = keyboard?.fKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true;
        bool jumpPressed = keyboard?.spaceKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true;

        bool exhausted = _stamina != null && _stamina.Exhausted;

        if (togglePressed)
            SetFlying(!Flying && !exhausted);
        else if (jumpPressed && !Flying && !exhausted && !_thirdPerson.Grounded)
            SetFlying(true);
        else if (exhausted)
            SetFlying(false);

        if (Flying)
            Fly(keyboard, pad);

        Firing = !exhausted && (mouse?.leftButton.isPressed == true || pad?.rightTrigger.isPressed == true);
    }

    void LateUpdate()
    {
        // Lean the whole skeleton around the hips after the animator has posed it.
        _lean = Mathf.Lerp(_lean, Flying ? _targetLean : 0f, 1f - Mathf.Exp(-6f * Time.deltaTime));
        if (_hips != null && _lean > 0.1f)
            _hips.rotation = Quaternion.AngleAxis(_lean, transform.right) * _hips.rotation;

        UpdateLasers();
    }

    void SetFlying(bool fly)
    {
        if (Flying == fly) return;
        Flying = fly;
        _thirdPerson.Flying = fly;
        if (fly)
            _velocity = _controller.velocity + Vector3.up * 2f;
    }

    void Fly(Keyboard keyboard, Gamepad pad)
    {
        float rise = 0f;
        if (keyboard != null)
        {
            if (keyboard.spaceKey.isPressed) rise += 1f;
            if (keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed) rise -= 1f;
        }
        if (pad != null)
        {
            if (pad.buttonSouth.isPressed) rise += 1f;
            if (pad.buttonEast.isPressed) rise -= 1f;
        }
        rise = Mathf.Clamp(rise, -1f, 1f);

        var view = _camera != null ? _camera : transform;
        var wish = Vector3.ClampMagnitude(view.forward * _input.move.y + view.right * _input.move.x, 1f)
                   * (_input.sprint ? BoostSpeed : FlySpeed)
                   + Vector3.up * (rise * VerticalSpeed);
        _velocity = Vector3.Lerp(_velocity, wish, 1f - Mathf.Exp(-FlyAcceleration * Time.deltaTime));

        var flags = _controller.Move(_velocity * Time.deltaTime);
        if ((flags & CollisionFlags.Below) != 0 && _velocity.y < -0.1f)
        {
            SetFlying(false);
            return;
        }

        var flat = new Vector3(_velocity.x, 0f, _velocity.z);
        if (flat.sqrMagnitude > 0.25f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat),
                1f - Mathf.Exp(-8f * Time.deltaTime));
        _targetLean = MaxLean * Mathf.Clamp01(flat.magnitude / (FlySpeed * 1.5f));

        // Hold the idle pose; the lean in LateUpdate turns it into a flying pose.
        if (_animator != null)
        {
            _animator.SetFloat(AnimSpeed, 0f);
            _animator.SetFloat(AnimMotionSpeed, 1f);
            _animator.SetBool(AnimGrounded, true);
            _animator.SetBool(AnimJump, false);
            _animator.SetBool(AnimFreeFall, false);
        }
    }

    void UpdateLasers()
    {
        bool on = Firing && _head != null && _camera != null;
        foreach (var beam in _beams)
            beam.enabled = on;
        _impactLight.enabled = on;
        if (!on) return;

        var basis = _head.rotation * _headToRoot;
        var left = _leftEye != null ? _leftEye.position : _head.position + basis * EyeOffset;
        var right = _rightEye != null ? _rightEye.position
            : _head.position + basis * new Vector3(-EyeOffset.x, EyeOffset.y, EyeOffset.z);
        var eyes = (left + right) * 0.5f;

        // Aim where the camera looks, ignoring anything between the camera and the player.
        var aim = new Ray(_camera.position, _camera.forward);
        float behindPlayer = Mathf.Max(0f, Vector3.Dot(eyes - aim.origin, aim.direction));
        var target = Cast(aim, behindPlayer, LaserRange, out var aimHit) ? aimHit.point : aim.GetPoint(LaserRange);

        // Then stop the beams at whatever is actually in the way from the eyes.
        var toTarget = target - eyes;
        bool hit = Cast(new Ray(eyes, toTarget), 0f, toTarget.magnitude + 0.05f, out var beamHit);
        if (hit)
            target = beamHit.point;

        float width = LaserWidth * Random.Range(0.8f, 1.2f);
        SetBeam(_beams[0], left, target, width);
        SetBeam(_beams[1], right, target, width);
        _impactLight.transform.position = target - toTarget.normalized * 0.2f;

        if (hit && beamHit.rigidbody != null)
            beamHit.rigidbody.AddForceAtPosition(toTarget.normalized * LaserForce, beamHit.point, ForceMode.Force);
    }

    bool Cast(Ray ray, float minDistance, float maxDistance, out RaycastHit nearest)
    {
        nearest = default;
        int count = Physics.RaycastNonAlloc(ray, _hits, maxDistance, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var h = _hits[i];
            if (h.distance < minDistance || h.distance >= best || h.transform.IsChildOf(transform)) continue;
            best = h.distance;
            nearest = h;
        }
        return best < float.MaxValue;
    }

    static void SetBeam(LineRenderer beam, Vector3 from, Vector3 to, float width)
    {
        beam.SetPosition(0, from);
        beam.SetPosition(1, to);
        beam.startWidth = width * 0.5f;
        beam.endWidth = width;
    }

    LineRenderer CreateBeam(string beamName, Material material)
    {
        var beamObject = new GameObject(beamName);
        beamObject.transform.SetParent(transform, false);
        var beam = beamObject.AddComponent<LineRenderer>();
        beam.useWorldSpace = true;
        beam.positionCount = 2;
        beam.numCapVertices = 4;
        beam.sharedMaterial = material;
        beam.startColor = beam.endColor = LaserColor;
        beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beam.receiveShadows = false;
        beam.enabled = false;
        return beam;
    }

    Material CreateLaserMaterial()
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        var material = new Material(shader);
        var glow = LaserColor * 4f;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", glow);
        if (material.HasProperty("_Color")) material.SetColor("_Color", glow);
        return material;
    }
}
