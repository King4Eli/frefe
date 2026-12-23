using System;
using System.Collections.Generic;
using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// Weapons for regular humans. Pick one on the weapon wheel (hold Tab) or with the number keys.
//   Aim: hold right mouse (pad right bumper) to zoom over the shoulder and raise the weapon.
//   Fire: left mouse (pad right trigger). Reload: R (pad X).
// Bullets are hitscan from the muzzle toward the camera's aim point; grenades are thrown and
// explode after a fuse. Damage scales with the Power stat.
[RequireComponent(typeof(ThirdPersonController))]
public class Weapons : MonoBehaviour
{
    public const string Summary = "Fists, guns and grenades, picked from the weapon wheel.";

    public enum Kind { Melee, Gun, Thrown }

    [Serializable]
    public class Weapon
    {
        public string Name;
        public Kind Kind;
        [Tooltip("Per bullet or pellet; for grenades, at the centre of the blast")]
        public float Damage;
        [Tooltip("Shots, swings or throws per second")]
        public float FireRate;
        public bool Automatic;
        public int Pellets = 1;
        [Tooltip("Cone half-angle in degrees; halved while aiming")]
        public float Spread;
        [Tooltip("Bullet range, or a grenade's blast radius")]
        public float Range;
        [Tooltip("Impulse on what a bullet hits, or a grenade's launch speed")]
        public float Force;
        public int MagazineSize;
        [Tooltip("Spare ammo carried at the start")]
        public int SpareAmmo;
        public float ReloadTime;
        [Tooltip("Held with both hands when aiming")]
        public bool TwoHanded;

        [NonSerialized] public int Loaded, Spare;
        public bool UsesAmmo => Kind != Kind.Melee;
    }

    [Tooltip("Characters who carry these weapons; empty means everyone")]
    public string[] Characters = { "Human" };

    public Weapon[] Arsenal =
    {
        new() { Name = "Fists", Kind = Kind.Melee, Damage = 15f, FireRate = 2.5f, Range = 1.6f, Force = 5f },
        new() { Name = "Pistol", Kind = Kind.Gun, Damage = 20f, FireRate = 4f, Spread = 1.5f, Range = 120f, Force = 8f,
                MagazineSize = 12, SpareAmmo = 96, ReloadTime = 1.2f },
        new() { Name = "SMG", Kind = Kind.Gun, Damage = 12f, FireRate = 12f, Automatic = true, Spread = 3.5f, Range = 90f, Force = 5f,
                MagazineSize = 30, SpareAmmo = 240, ReloadTime = 1.6f, TwoHanded = true },
        new() { Name = "Shotgun", Kind = Kind.Gun, Damage = 12f, FireRate = 1.2f, Pellets = 8, Spread = 7f, Range = 40f, Force = 10f,
                MagazineSize = 8, SpareAmmo = 48, ReloadTime = 2.2f, TwoHanded = true },
        new() { Name = "Rifle", Kind = Kind.Gun, Damage = 18f, FireRate = 9f, Automatic = true, Spread = 1.5f, Range = 200f, Force = 8f,
                MagazineSize = 30, SpareAmmo = 210, ReloadTime = 1.8f, TwoHanded = true },
        new() { Name = "Grenade", Kind = Kind.Thrown, Damage = 90f, FireRate = 1f, Range = 7f, Force = 15f,
                MagazineSize = 1, SpareAmmo = 4, ReloadTime = 0.6f },
    };

    [Header("Aiming")]
    [Tooltip("Camera distance while aiming, as a fraction of the normal distance")]
    public float AimDistanceScale = 0.45f;
    public float GrenadeThrowSpeed = 16f;
    public float GrenadeFuse = 2.5f;
    public Color TracerColor = new(1f, 0.9f, 0.6f);

    public bool Active { get; private set; }
    public int Current { get; private set; }
    public Weapon Equipped => Arsenal[Current];
    public bool Aiming { get; private set; }
    public bool Reloading => _reloadDoneTime > 0f;

    ThirdPersonController _thirdPerson;
    CharacterController _controller;
    Animator _animator;
    CharacterStats _stats;
    CharacterSwitcher _switcher;
    Transform _camera;
    CinemachineThirdPersonFollow _follow;
    float _baseCameraDistance, _zoom;

    Transform _rightUpperArm, _rightHand, _leftUpperArm, _leftHand;
    GameObject _model;
    Transform _muzzle, _frontGrip;
    Material _baseMaterial;
    readonly Dictionary<Color, Material> _materials = new();

    float _nextFireTime, _reloadDoneTime, _poseUntil, _punchUntil;
    GUIStyle _ammoStyle;
    Texture2D _white;

    float Power => _stats != null ? _stats.Multiplier(CharacterStats.Stat.Power) : 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToPlayers()
    {
        foreach (var player in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!player.TryGetComponent<Weapons>(out _))
                player.gameObject.AddComponent<Weapons>();
    }

    void Start()
    {
        _thirdPerson = GetComponent<ThirdPersonController>();
        _controller = GetComponent<CharacterController>();
        _animator = GetComponent<Animator>();
        _stats = GetComponent<CharacterStats>();
        if (Camera.main != null)
            _camera = Camera.main.transform;
        _follow = FindAnyObjectByType<CinemachineThirdPersonFollow>();
        if (_follow != null)
            _baseCameraDistance = _follow.CameraDistance;

        foreach (var weapon in Arsenal)
        {
            weapon.Loaded = weapon.MagazineSize;
            weapon.Spare = weapon.SpareAmmo;
        }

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
        Aiming = false;
        _reloadDoneTime = 0f;
        _zoom = 0f;
        ApplyZoom();

        _rightUpperArm = _rightHand = _leftUpperArm = _leftHand = null;
        if (_animator != null && _animator.isHuman)
        {
            _rightUpperArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            _leftUpperArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _leftHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
        }
        BuildModel();
    }

    public void Equip(int index)
    {
        if (index < 0 || index >= Arsenal.Length || index == Current) return;
        Current = index;
        _reloadDoneTime = 0f;
        BuildModel();
    }

    void Update()
    {
        if (!Active || PauseMenu.IsOpen) return;

        bool blocked = WeaponWheel.IsOpen || SwitchWheel.Busy;
        var keyboard = blocked ? null : Keyboard.current;
        var mouse = blocked ? null : Mouse.current;
        var pad = blocked ? null : Gamepad.current;

        if (keyboard != null)
            for (int i = 0; i < Arsenal.Length && i < 9; i++)
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                    Equip(i);

        Aiming = Equipped.Kind != Kind.Melee && (mouse?.rightButton.isPressed == true || pad?.rightShoulder.isPressed == true);
        bool fireHeld = mouse?.leftButton.isPressed == true || pad?.rightTrigger.isPressed == true;
        bool firePressed = mouse?.leftButton.wasPressedThisFrame == true || pad?.rightTrigger.wasPressedThisFrame == true;
        bool reloadPressed = keyboard?.rKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true;

        if (Reloading && Time.time >= _reloadDoneTime)
            FinishReload();
        if (reloadPressed)
            StartReload();

        if ((Equipped.Automatic ? fireHeld : firePressed) && Time.time >= _nextFireTime && !Reloading)
            Fire();

        _zoom = Mathf.MoveTowards(_zoom, Aiming ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        ApplyZoom();
    }

    void ApplyZoom()
    {
        if (_follow == null) return;
        float k = Mathf.SmoothStep(0f, 1f, _zoom);
        _follow.CameraDistance = Mathf.Lerp(_baseCameraDistance, _baseCameraDistance * AimDistanceScale, k);
    }

    // ---- Firing --------------------------------------------------------------------------------

    void Fire()
    {
        var weapon = Equipped;
        if (weapon.UsesAmmo && weapon.Loaded <= 0)
        {
            StartReload();
            return;
        }

        _nextFireTime = Time.time + 1f / weapon.FireRate;
        _poseUntil = Time.time + 0.6f; // raise the weapon and face the aim for a moment after firing
        FaceAim(1f);

        switch (weapon.Kind)
        {
            case Kind.Melee: Punch(weapon); break;
            case Kind.Gun: Shoot(weapon); break;
            case Kind.Thrown: Throw(weapon); break;
        }

        if (weapon.UsesAmmo)
        {
            weapon.Loaded--;
            if (weapon.Loaded <= 0)
                StartReload();
        }
    }

    void Shoot(Weapon weapon)
    {
        var muzzle = _muzzle != null ? _muzzle.position : Chest() + transform.forward * 0.5f;
        var aim = AimPoint() - muzzle;
        float spread = Aiming ? weapon.Spread * 0.5f : weapon.Spread;
        float damage = weapon.Damage * Power;

        for (int i = 0; i < weapon.Pellets; i++)
        {
            var direction = Quaternion.LookRotation(aim) * Quaternion.Euler(UnityEngine.Random.insideUnitCircle * spread) * Vector3.forward;
            var end = muzzle + direction * weapon.Range;
            if (Impact.Raycast(new Ray(muzzle, direction), 0f, weapon.Range, transform, out var hit))
            {
                Impact.Strike(hit, direction, weapon.Force, damage);
                end = hit.point;
            }
            Impact.Tracer(this, muzzle, end, TracerColor, 0.025f, 0.06f);
        }
        Impact.LightFlash(this, muzzle, new Color(1f, 0.8f, 0.4f), 4f, 6f, 0.05f);
    }

    void Punch(Weapon weapon)
    {
        _punchUntil = Time.time + 0.2f;
        var fist = Chest() + transform.forward * (weapon.Range * 0.6f);
        Impact.Blast(fist, weapon.Range * 0.6f, weapon.Force, weapon.Damage * Power, transform);
    }

    void Throw(Weapon weapon)
    {
        var start = _rightHand != null ? _rightHand.position + transform.forward * 0.3f : Chest() + transform.forward * 0.5f;
        var grenade = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        grenade.name = "Grenade";
        grenade.transform.position = start;
        grenade.transform.localScale = Vector3.one * 0.14f;
        grenade.GetComponent<Renderer>().sharedMaterial = MaterialFor(new Color(0.2f, 0.28f, 0.15f), grenade.GetComponent<Renderer>());
        Physics.IgnoreCollision(grenade.GetComponent<Collider>(), _controller);

        var body = grenade.AddComponent<Rigidbody>();
        body.mass = 0.4f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.linearVelocity = (AimPoint() - start).normalized * GrenadeThrowSpeed + Vector3.up * 3f + _controller.velocity;
        body.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;

        grenade.AddComponent<Grenade>().Arm(GrenadeFuse, weapon.Range, weapon.Force, weapon.Damage * Power, this);
    }

    void StartReload()
    {
        var weapon = Equipped;
        if (!weapon.UsesAmmo || Reloading || weapon.Loaded >= weapon.MagazineSize || weapon.Spare <= 0) return;
        _reloadDoneTime = Time.time + weapon.ReloadTime;
    }

    void FinishReload()
    {
        var weapon = Equipped;
        int taken = Mathf.Min(weapon.MagazineSize - weapon.Loaded, weapon.Spare);
        weapon.Loaded += taken;
        weapon.Spare -= taken;
        _reloadDoneTime = 0f;
    }

    // Where the camera's centre is pointing, ignoring anything between the camera and the player.
    Vector3 AimPoint()
    {
        if (_camera == null) return Chest() + transform.forward * 50f;
        var ray = new Ray(_camera.position, _camera.forward);
        float behindPlayer = Mathf.Max(0f, Vector3.Dot(Chest() - ray.origin, ray.direction));
        return Impact.Raycast(ray, behindPlayer, 300f, transform, out var hit) ? hit.point : ray.GetPoint(300f);
    }

    Vector3 Chest() => transform.position + Vector3.up * (1.3f * transform.lossyScale.y);

    // Turn the body toward where the camera looks; t is how far to turn this frame.
    void FaceAim(float t)
    {
        if (_camera == null) return;
        var yaw = Quaternion.Euler(0f, _camera.eulerAngles.y, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, yaw, t);
    }

    // ---- Pose and model ------------------------------------------------------------------------

    void LateUpdate()
    {
        if (!Active || _rightHand == null) return;

        bool posing = Aiming || Time.time < _poseUntil;
        var aim = AimPoint();
        if (posing)
        {
            FaceAim(1f - Mathf.Exp(-15f * Time.deltaTime));
            if (Equipped.Kind != Kind.Melee)
                PointArm(_rightUpperArm, _rightHand, aim);
        }
        if (Time.time < _punchUntil)
            PointArm(_rightUpperArm, _rightHand, Chest() + transform.forward * 2f);

        if (_model == null) return;
        var rotation = posing
            ? Quaternion.LookRotation(aim - _rightHand.position)
            : Quaternion.LookRotation(Vector3.Lerp(transform.forward, Vector3.down, 0.65f).normalized, transform.forward);
        _model.transform.SetPositionAndRotation(_rightHand.position + rotation * new Vector3(0f, -0.03f, 0.07f), rotation);

        if (posing && Equipped.TwoHanded && _frontGrip != null)
            PointArm(_leftUpperArm, _leftHand, _frontGrip.position);
    }

    // Swing the whole arm from the shoulder so the hand lines up with target, keeping the elbow bend.
    static void PointArm(Transform upperArm, Transform hand, Vector3 target)
    {
        if (upperArm == null || hand == null) return;
        upperArm.rotation = Quaternion.FromToRotation(hand.position - upperArm.position, target - upperArm.position) * upperArm.rotation;
    }

    // Weapon models are put together from primitives: x right, y up, z down the barrel, grip at the origin.
    void BuildModel()
    {
        if (_model != null) Destroy(_model);
        _model = null;
        _muzzle = _frontGrip = null;
        if (!Active || Equipped.Kind == Kind.Melee) return;

        _model = new GameObject(Equipped.Name + "Model");
        _model.transform.SetParent(transform, false);
        var metal = new Color(0.12f, 0.12f, 0.13f);
        var dark = new Color(0.06f, 0.06f, 0.06f);
        var wood = new Color(0.35f, 0.2f, 0.1f);

        switch (Equipped.Name)
        {
            case "Pistol":
                Part(new Vector3(0.035f, 0.045f, 0.19f), new Vector3(0f, 0.045f, 0.06f), metal);
                Part(new Vector3(0.03f, 0.1f, 0.045f), new Vector3(0f, -0.01f, -0.01f), dark, -15f);
                Point(ref _muzzle, new Vector3(0f, 0.045f, 0.16f));
                break;
            case "SMG":
                Part(new Vector3(0.05f, 0.08f, 0.32f), new Vector3(0f, 0.04f, 0.08f), metal);
                Part(new Vector3(0.025f, 0.025f, 0.12f), new Vector3(0f, 0.05f, 0.29f), dark);
                Part(new Vector3(0.03f, 0.15f, 0.04f), new Vector3(0f, -0.06f, 0.1f), dark);
                Part(new Vector3(0.03f, 0.09f, 0.04f), new Vector3(0f, -0.02f, -0.02f), dark, -15f);
                Point(ref _muzzle, new Vector3(0f, 0.05f, 0.36f));
                Point(ref _frontGrip, new Vector3(0f, 0f, 0.2f));
                break;
            case "Shotgun":
                Part(new Vector3(0.04f, 0.04f, 0.7f), new Vector3(0f, 0.06f, 0.32f), metal);
                Part(new Vector3(0.05f, 0.08f, 0.28f), new Vector3(0f, 0.03f, 0.02f), metal);
                Part(new Vector3(0.05f, 0.05f, 0.18f), new Vector3(0f, 0.02f, 0.38f), wood);
                Part(new Vector3(0.045f, 0.1f, 0.28f), new Vector3(0f, 0f, -0.24f), wood);
                Point(ref _muzzle, new Vector3(0f, 0.06f, 0.68f));
                Point(ref _frontGrip, new Vector3(0f, 0.02f, 0.38f));
                break;
            case "Rifle":
                Part(new Vector3(0.05f, 0.09f, 0.45f), new Vector3(0f, 0.04f, 0.1f), metal);
                Part(new Vector3(0.025f, 0.025f, 0.3f), new Vector3(0f, 0.05f, 0.45f), dark);
                Part(new Vector3(0.035f, 0.17f, 0.06f), new Vector3(0f, -0.07f, 0.15f), dark, 15f);
                Part(new Vector3(0.045f, 0.1f, 0.26f), new Vector3(0f, 0.02f, -0.24f), dark);
                Part(new Vector3(0.03f, 0.03f, 0.08f), new Vector3(0f, 0.11f, 0.08f), dark);
                Point(ref _muzzle, new Vector3(0f, 0.05f, 0.6f));
                Point(ref _frontGrip, new Vector3(0f, 0f, 0.3f));
                break;
            case "Grenade":
                Part(Vector3.one * 0.09f, new Vector3(0f, 0f, 0.03f), new Color(0.2f, 0.28f, 0.15f), 0f, PrimitiveType.Sphere);
                break;
            default:
                Part(new Vector3(0.05f, 0.08f, 0.3f), new Vector3(0f, 0.03f, 0.08f), metal);
                Point(ref _muzzle, new Vector3(0f, 0.04f, 0.24f));
                break;
        }
    }

    void Part(Vector3 size, Vector3 position, Color color, float tiltX = 0f, PrimitiveType type = PrimitiveType.Cube)
    {
        var part = GameObject.CreatePrimitive(type);
        Destroy(part.GetComponent<Collider>());
        part.transform.SetParent(_model.transform, false);
        part.transform.localPosition = position;
        part.transform.localRotation = Quaternion.Euler(tiltX, 0f, 0f);
        part.transform.localScale = size;
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = MaterialFor(color, renderer);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void Point(ref Transform point, Vector3 position)
    {
        point = new GameObject("Point").transform;
        point.SetParent(_model.transform, false);
        point.localPosition = position;
    }

    // Tinted copies of the pipeline's default material, which primitives come with.
    Material MaterialFor(Color color, Renderer primitive)
    {
        if (_baseMaterial == null) _baseMaterial = primitive.sharedMaterial;
        if (_materials.TryGetValue(color, out var material)) return material;
        material = new Material(_baseMaterial);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.55f);
        return _materials[color] = material;
    }

    // ---- HUD -----------------------------------------------------------------------------------

    void OnGUI()
    {
        if (!Active || PauseMenu.IsOpen) return;
        if (_white == null)
        {
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
        }
        float scale = Screen.height / 1080f;
        _ammoStyle ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleRight,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white },
        };
        _ammoStyle.fontSize = Mathf.RoundToInt(18 * scale);

        // Weapon and ammo under the health and stamina bars, GTA style.
        var weapon = Equipped;
        string ammo = !weapon.UsesAmmo ? "" : Reloading ? "   RELOADING" : $"   {weapon.Loaded}  |  {weapon.Spare}";
        GUI.Label(HudBar.Below(2, 28f), weapon.Name.ToUpper() + ammo, _ammoStyle);

        // A small dot reticle while aiming.
        if (Aiming)
        {
            float size = 6f * scale, border = 1.5f * scale;
            var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
            DrawRect(new Rect(center.x - size / 2f - border, center.y - size / 2f - border, size + border * 2f, size + border * 2f),
                new Color(0f, 0f, 0f, 0.6f));
            DrawRect(new Rect(center.x - size / 2f, center.y - size / 2f, size, size), Color.white);
        }
    }

    void DrawRect(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, _white);
        GUI.color = previous;
    }
}
