using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Naruthur
{
    public enum GameState { Loading, Title, Select, Countdown, Playing, Paused, Result }
    public enum GameMode { FreeRoam, Versus }

    /// <summary>Resets static state on entering Play mode (safe with domain reload disabled).
    /// The game itself is started by the "Naruthur Game" object in the Main scene.</summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            GameManager.Instance = null;
            Fighter.All.Clear();
            Mats.Clear();
            Tex.Clear();
            MeshGen.Clear();
        }
    }

    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance;

        public static Transform Dyn
        {
            get
            {
                if (Instance == null) return null;
                if (Instance.dyn == null) Instance.dyn = new GameObject("Dynamic").transform;
                return Instance.dyn;
            }
        }

        public GameState state = GameState.Loading;
        public GameMode mode = GameMode.FreeRoam;
        public int difficulty = 1;
        public World world;
        public Camera cam;
        public ThirdPersonCamera camCtl;
        public Fighter player, opponent;

        public bool ControlsEnabled => state == GameState.Playing && !resultPending;
        public bool CombatActive => state == GameState.Playing && !resultPending;
        public bool CursorLocked => state == GameState.Playing || state == GameState.Countdown;

        Transform dyn;
        int selIndex, oppIndex = 1;
        bool pickingOpponent;
        GameObject preview;
        NinjaAnimator previewAnim;
        float previewT;

        class CampState
        {
            public CampDef def;
            public readonly List<Fighter> members = new List<Fighter>();
            public float respawnT;
        }

        readonly List<CampState> camps = new List<CampState>();
        readonly System.Random rng = new System.Random();
        int kills;
        float countdown, resultT, respawnT, titleT;
        bool resultPending, playerWon, showHelp, bigMap;
        string currentRegion = "", banner = "";
        float bannerT;
        Color bannerColor = Color.white;

        struct Floater { public Vector3 pos; public string text; public Color color; public float t, life, size; }
        readonly List<Floater> floaters = new List<Floater>();

        Camera mapCam;
        RenderTexture mapRT;
        Texture2D white, arrow;
        GUIStyle sLabel, sCenter, sTitle, sBig, sSmall, sSmallCenter, sButton, sFloat;
        float guiScale = 1f;
        float VW => Screen.width / guiScale;
        const float VH = 1080f;

        static readonly Color Orange = new Color(1f, 0.55f, 0.1f);
        static readonly Color Ally = new Color(0.3f, 0.75f, 1f);
        static readonly Color Enemy = new Color(1f, 0.25f, 0.2f);
        static readonly string[] DiffNames = { "Easy", "Normal", "Hard" };

        void Awake()
        {
            Instance = this;
            white = Texture2D.whiteTexture;
            arrow = MakeArrow();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void Start() => StartCoroutine(Boot());

        IEnumerator Boot()
        {
            state = GameState.Loading;
            SetupScene();
            yield return null;
            yield return null;
            world = WorldBuilder.Build();
            SpawnVillagers();
            SetupMinimap();
            state = GameState.Title;
        }

        // ------------------------------------------------------------------ setup

        void SetupScene()
        {
            cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            cam.farClipPlane = 2000f;
            cam.nearClipPlane = 0.2f;
            cam.fieldOfView = 60f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camCtl = cam.gameObject.AddComponent<ThirdPersonCamera>();
            camCtl.enabled = false;
            Sfx.Init(cam.gameObject);

            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                var lg = GameObject.Find("Directional Light");
                if (lg != null) sun = lg.GetComponent<Light>();
            }
            if (sun == null)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.65f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.52f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.25f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.7f, 0.8f, 0.9f);
            RenderSettings.fogStartDistance = 280f;
            RenderSettings.fogEndDistance = 1100f;
        }

        void SpawnVillagers()
        {
            var root = new GameObject("Villagers").transform;
            var r = new System.Random(99);
            foreach (var reg in world.regions)
            {
                for (int i = 0; i < reg.villagers; i++)
                {
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        Vector2 c = Random.insideUnitCircle * reg.radius * 0.6f;
                        Vector3 p = world.G(reg.center.x + c.x, reg.center.z + c.y);
                        if (Physics.CheckCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.6f, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        var go = new GameObject("Villager");
                        go.transform.SetParent(root);
                        go.transform.position = p + Vector3.up * 0.1f;
                        go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                        go.AddComponent<Villager>().Init(CharacterDB.Villager(r), new Vector3(reg.center.x, p.y, reg.center.z), reg.radius * 0.6f);
                        break;
                    }
                }
            }
        }

        void SetupMinimap()
        {
            mapRT = new RenderTexture(512, 512, 24);
            mapRT.Create();
            var go = new GameObject("Map Camera");
            mapCam = go.AddComponent<Camera>();
            mapCam.orthographic = true;
            mapCam.orthographicSize = 80f;
            mapCam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            mapCam.targetTexture = mapRT;
            mapCam.clearFlags = CameraClearFlags.SolidColor;
            mapCam.backgroundColor = new Color(0.18f, 0.45f, 0.65f);
            mapCam.nearClipPlane = 1f;
            mapCam.farClipPlane = 600f;
            mapCam.depth = -10;
            var d = mapCam.GetUniversalAdditionalCameraData();
            d.renderShadows = false;
            d.renderPostProcessing = false;
            mapCam.enabled = false;
        }

        static Texture2D MakeArrow()
        {
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // Texture rows go bottom-up; tip at the top of the image.
                    float v = y / (float)(n - 1);
                    float half = (1f - v) * 0.5f;
                    float u = x / (float)(n - 1) - 0.5f;
                    bool inside = Mathf.Abs(u) <= half && v > 0.05f && !(v < 0.3f && Mathf.Abs(u) < half - 0.25f);
                    t.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            t.Apply();
            return t;
        }

        // ------------------------------------------------------------------ flow

        void GoTitle()
        {
            ClearDyn();
            if (preview) Destroy(preview);
            Time.timeScale = 1f;
            resultPending = false;
            state = GameState.Title;
            camCtl.enabled = false;
            if (mapCam) mapCam.enabled = false;
        }

        void GoSelect(GameMode m)
        {
            ClearDyn();
            Time.timeScale = 1f;
            resultPending = false;
            mode = m;
            pickingOpponent = false;
            state = GameState.Select;
            camCtl.enabled = false;
            if (mapCam) mapCam.enabled = false;
            BuildPreview(CharacterDB.Playable[selIndex]);
        }

        void StartMatch()
        {
            ClearDyn();
            if (preview) Destroy(preview);
            Time.timeScale = 1f;
            kills = 0;
            floaters.Clear();
            resultPending = false;
            currentRegion = "";
            var pdef = CharacterDB.Playable[selIndex];

            if (mode == GameMode.FreeRoam)
            {
                player = SpawnFighter(pdef, world.spawn, 0f, 0, true);
                foreach (var c in world.camps)
                {
                    var cs = new CampState { def = c };
                    SpawnCamp(cs);
                    camps.Add(cs);
                }
                state = GameState.Playing;
            }
            else
            {
                Vector3 a = world.arena;
                player = SpawnFighter(pdef, a + new Vector3(0, 0, -9f), 0f, 0, true);
                opponent = SpawnFighter(CharacterDB.Playable[oppIndex], a + new Vector3(0, 0, 9f), 180f, 1, false);
                var ai = opponent.GetComponent<AIController>();
                ai.unlimited = true;
                ai.aggroRange = 999f;
                ai.target = player;
                state = GameState.Countdown;
                countdown = 3.5f;
                currentRegion = "Training Ground 3";
            }

            camCtl.target = player.transform;
            camCtl.lockOn = null;
            camCtl.enabled = true;
            camCtl.SnapBehind();
            if (mapCam) mapCam.enabled = true;
        }

        void ClearDyn()
        {
            if (dyn != null) Destroy(dyn.gameObject);
            dyn = new GameObject("Dynamic").transform;
            Fighter.All.Clear();
            player = opponent = null;
            camps.Clear();
            floaters.Clear();
        }

        void Resume()
        {
            state = GameState.Playing;
            Time.timeScale = resultPending ? 0.35f : 1f;
        }

        public Fighter SpawnFighter(CharacterDef d, Vector3 pos, float yaw, int team, bool isPlayer, bool clone = false)
        {
            var go = new GameObject((clone ? "Clone of " : "") + d.name);
            go.transform.SetParent(Dyn, false);
            pos.y = Mathf.Max(world.Ground(pos.x, pos.z), world.water) + 0.2f;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            go.AddComponent<CharacterController>();
            var f = go.AddComponent<Fighter>();
            f.Init(d, team, isPlayer, clone);
            if (team != 0 && !clone) f.outScale = difficulty == 0 ? 0.75f : difficulty == 2 ? 1.15f : 1f;
            if (isPlayer)
            {
                var pc = go.AddComponent<PlayerController>();
                pc.me = f;
                pc.cam = camCtl;
            }
            else
            {
                var ai = go.AddComponent<AIController>();
                ai.me = f;
                ai.home = pos;
                ai.difficulty = difficulty;
            }
            return f;
        }

        void SpawnCamp(CampState c)
        {
            foreach (var m in c.members) if (m != null) Destroy(m.gameObject);
            c.members.Clear();
            c.respawnT = 0f;
            for (int i = 0; i < c.def.roster.Length; i++)
            {
                string id = c.def.roster[i];
                CharacterDef d = id == "rogue" ? CharacterDB.Rogue(rng) : CharacterDB.Get(id).Clone();
                if (id != "rogue") d.hp *= 1.25f;
                float a = i * Mathf.PI * 2f / c.def.roster.Length;
                Vector3 p = c.def.pos + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4f;
                var f = SpawnFighter(d, p, Random.Range(0f, 360f), 1, false);
                var ai = f.GetComponent<AIController>();
                ai.leash = 45f;
                ai.aggroRange = id == "rogue" ? 22f : 28f;
                c.members.Add(f);
            }
        }

        void BuildPreview(CharacterDef d)
        {
            if (preview) Destroy(preview);
            preview = new GameObject("Preview");
            preview.transform.SetPositionAndRotation(world.previewPos, Quaternion.Euler(0, 180f, 0));
            previewAnim = NinjaBuilder.Build(preview.transform, d);
            previewT = 0f;
            Fx.Poof(world.previewPos + Vector3.up, 1.3f);
            Sfx.Play2D(Sfx.poof, 0.5f);
        }

        // ------------------------------------------------------------------ callbacks used by gameplay code

        public void OnFighterDied(Fighter f)
        {
            Sfx.Play(Sfx.ko, f.transform.position, 0.7f);
            if (f.isClone) return;

            if (mode == GameMode.Versus)
            {
                if (state == GameState.Playing && !resultPending && (f == player || f == opponent))
                {
                    resultPending = true;
                    playerWon = f != player;
                    resultT = 2.2f;
                    Time.timeScale = 0.35f;
                    Banner("K.O.!", playerWon ? Orange : Enemy, 2.5f);
                }
            }
            else
            {
                if (f == player)
                {
                    respawnT = 4f;
                    Banner("You were defeated...", Enemy, 3.5f);
                }
                else if (f.team != 0)
                {
                    kills++;
                    FloatText(f.Center + Vector3.up, "Defeated!", new Color(1f, 0.85f, 0.3f), 30f, 1.5f);
                    Destroy(f.gameObject, 6f);
                }
            }
        }

        public void Callout(Fighter f, string text)
        {
            if (cam == null) return;
            if (!f.isPlayer && Vector3.Distance(cam.transform.position, f.transform.position) > 40f) return;
            FloatText(f.transform.position + Vector3.up * 2.9f, text, f.team == 0 ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.55f, 0.45f), 30f, 1.4f);
        }

        public void DamageNumber(Fighter f, float dmg, bool blocked)
        {
            if (dmg < 1f) return;
            Color c = blocked ? new Color(0.7f, 0.75f, 0.8f) : f.isPlayer || f.team == 0 ? new Color(1f, 0.35f, 0.3f) : dmg > 100f ? new Color(1f, 0.8f, 0.2f) : Color.white;
            Vector3 p = f.Center + Vector3.up * 1.1f + Random.insideUnitSphere * 0.4f;
            FloatText(p, Mathf.RoundToInt(dmg).ToString(), c, dmg > 100f ? 36f : 28f, 0.9f);
        }

        public void FloatText(Vector3 pos, string text, Color c, float size = 26f, float life = 0.9f)
        {
            if (floaters.Count > 60) floaters.RemoveAt(0);
            floaters.Add(new Floater { pos = pos, text = text, color = c, life = life, size = size });
        }

        public void CamShake(float a)
        {
            if (camCtl != null) camCtl.Shake(a);
        }

        void Banner(string text, Color c, float time = 3f)
        {
            banner = text;
            bannerColor = c;
            bannerT = time;
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            var kb = Keyboard.current;
            float udt = Time.unscaledDeltaTime;
            bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;

            switch (state)
            {
                case GameState.Title:
                    TitleCam(udt);
                    break;
                case GameState.Select:
                    SelectUpdate(udt);
                    if (esc) GoTitle();
                    break;
                case GameState.Countdown:
                    countdown -= udt;
                    if (countdown <= 0f)
                    {
                        state = GameState.Playing;
                        Banner("FIGHT!", Orange, 1.3f);
                        Sfx.Play2D(Sfx.boom, 0.6f);
                    }
                    break;
                case GameState.Playing:
                    if (esc) { state = GameState.Paused; Time.timeScale = 0f; }
                    else PlayingUpdate(Time.deltaTime);
                    break;
                case GameState.Paused:
                    if (esc) Resume();
                    break;
            }

            if (resultPending && state == GameState.Playing)
            {
                resultT -= udt;
                if (resultT <= 0f)
                {
                    resultPending = false;
                    Time.timeScale = 1f;
                    state = GameState.Result;
                }
            }

            if (kb != null && state != GameState.Loading)
            {
                if (kb.hKey.wasPressedThisFrame) showHelp = !showHelp;
                if (kb.mKey.wasPressedThisFrame) bigMap = !bigMap;
            }

            bannerT -= udt;
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var f = floaters[i];
                f.t += Time.deltaTime;
                if (f.t >= f.life) floaters.RemoveAt(i);
                else floaters[i] = f;
            }

            bool lockCursor = CursorLocked;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;

            if (mapCam != null && mapCam.enabled && player != null)
            {
                if (bigMap)
                {
                    mapCam.transform.position = new Vector3(world.size / 2f, 320f, world.size / 2f);
                    mapCam.orthographicSize = world.size / 2f;
                }
                else
                {
                    var p = player.transform.position;
                    mapCam.transform.position = new Vector3(p.x, 320f, p.z);
                    mapCam.orthographicSize = 80f;
                }
            }
        }

        void TitleCam(float dt)
        {
            titleT += dt * 0.05f;
            Vector3 c = world.G(600f, 470f);
            cam.transform.position = c + new Vector3(Mathf.Sin(titleT) * 170f, 75f, -Mathf.Cos(titleT) * 170f);
            cam.transform.LookAt(c + Vector3.up * 15f);
        }

        void SelectUpdate(float dt)
        {
            Vector3 p = world.previewPos;
            cam.transform.position = p + new Vector3(0f, 1.6f, -5.4f);
            cam.transform.LookAt(p + new Vector3(0f, 1.15f, 0f));
            if (preview)
            {
                previewT += dt;
                preview.transform.rotation = Quaternion.Euler(0, 180f + Mathf.Sin(previewT * 0.7f) * 35f, 0);
                if (previewAnim) previewAnim.casting = previewT % 4f > 2.8f;
            }
        }

        void PlayingUpdate(float dt)
        {
            if (player == null) return;

            if (mode == GameMode.FreeRoam)
            {
                if (player.Dead)
                {
                    respawnT -= dt;
                    if (respawnT <= 0f)
                    {
                        player.Revive(world.spawn, 0f);
                        camCtl.SnapBehind();
                    }
                }

                foreach (var c in camps)
                {
                    c.members.RemoveAll(m => m == null);
                    if (c.members.Exists(m => !m.Dead)) continue;
                    c.respawnT += dt;
                    if (c.respawnT > 75f && (player.transform.position - c.def.pos).Flat().magnitude > 70f) SpawnCamp(c);
                }

                var r = world.RegionAt(player.transform.position);
                string n = r != null ? r.name : "Land of Fire";
                if (n != currentRegion)
                {
                    currentRegion = n;
                    Banner(n, r != null && r.hostile ? Enemy : Color.white, 3f);
                }
            }
        }

        // ------------------------------------------------------------------ GUI

        void InitStyles()
        {
            if (sLabel != null) return;
            sLabel = new GUIStyle(GUI.skin.label) { fontSize = 22, richText = false, clipping = TextClipping.Overflow };
            sLabel.normal.textColor = Color.white;
            sCenter = new GUIStyle(sLabel) { alignment = TextAnchor.MiddleCenter };
            sTitle = new GUIStyle(sCenter) { fontSize = 104, fontStyle = FontStyle.Bold };
            sBig = new GUIStyle(sCenter) { fontSize = 56, fontStyle = FontStyle.Bold };
            sSmall = new GUIStyle(sLabel) { fontSize = 18, wordWrap = true };
            sSmallCenter = new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            sFloat = new GUIStyle(sCenter) { fontStyle = FontStyle.Bold };
            sButton = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
            sButton.normal.background = SolidTex(new Color(0.1f, 0.1f, 0.14f, 0.88f));
            sButton.hover.background = SolidTex(new Color(0.8f, 0.42f, 0.08f, 0.95f));
            sButton.active.background = SolidTex(Orange);
            sButton.normal.textColor = sButton.hover.textColor = sButton.active.textColor = Color.white;
            sButton.border = new RectOffset(0, 0, 0, 0);
        }

        static Texture2D SolidTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        void OnGUI()
        {
            InitStyles();
            guiScale = Screen.height / VH;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(guiScale, guiScale, 1f));

            switch (state)
            {
                case GameState.Loading: DrawLoading(); break;
                case GameState.Title: DrawTitle(); break;
                case GameState.Select: DrawSelect(); break;
                default:
                    DrawHUD();
                    if (state == GameState.Countdown) DrawCountdown();
                    if (state == GameState.Paused) DrawPause();
                    if (state == GameState.Result) DrawResult();
                    break;
            }
            if (showHelp && state != GameState.Loading) DrawHelp();
        }

        void Fill(Rect r, Color c)
        {
            var o = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = o;
        }

        void Frame(Rect r, Color c, float t = 2f)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        void Bar(Rect r, float frac, Color c)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.65f));
            Fill(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(frac), r.height - 4), c);
        }

        void Text(Rect r, string text, GUIStyle s, Color c)
        {
            var old = s.normal.textColor;
            s.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.85f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, s);
            s.normal.textColor = c;
            GUI.Label(r, text, s);
            s.normal.textColor = old;
        }

        static Color HpColor(float f) => f > 0.5f ? new Color(0.3f, 0.85f, 0.35f) : f > 0.25f ? new Color(1f, 0.75f, 0.2f) : new Color(1f, 0.3f, 0.25f);

        void Portrait(Rect r, CharacterDef d)
        {
            Fill(r, new Color(1f, 0.95f, 0.85f, 0.12f));
            float cx = r.x + r.width / 2f, s = r.width / 80f;
            Fill(new Rect(cx - 30 * s, r.y + 58 * s, 60 * s, 42 * s), d.outfit);
            Fill(new Rect(cx - 22 * s, r.y + 18 * s, 44 * s, 42 * s), d.skin);
            Fill(new Rect(cx - 25 * s, r.y + 8 * s, 50 * s, 16 * s), d.hair);
            Fill(new Rect(cx - 12 * s, r.y + 36 * s, 6 * s, 7 * s), d.eyes);
            Fill(new Rect(cx + 6 * s, r.y + 36 * s, 6 * s, 7 * s), d.eyes);
            if (d.id != "lee") Fill(new Rect(cx - 23 * s, r.y + 24 * s, 46 * s, 6 * s), d.band);
        }

        void DrawLoading()
        {
            Fill(new Rect(0, 0, VW, VH), new Color(0.05f, 0.05f, 0.08f));
            Text(new Rect(0, 380, VW, 120), "NARUTHUR", sTitle, Orange);
            Text(new Rect(0, 520, VW, 40), "Generating the Land of Fire...", sCenter, Color.white);
        }

        bool Button(Rect r, string label) => GUI.Button(r, label, sButton);

        void DrawTitle()
        {
            Fill(new Rect(0, 0, VW, VH), new Color(0f, 0f, 0f, 0.25f));
            Text(new Rect(0, 140, VW, 130), "NARUTHUR", sTitle, Orange);
            Text(new Rect(0, 265, VW, 40), "S H I N O B I    O P E N    W O R L D", sCenter, Color.white);

            float bw = 440f, x = VW / 2f - bw / 2f, y = 380f;
            if (Button(new Rect(x, y, bw, 64), "Free Roam")) GoSelect(GameMode.FreeRoam);
            y += 80f;
            if (Button(new Rect(x, y, bw, 64), "Versus Battle  (1 v 1 CPU)")) GoSelect(GameMode.Versus);
            y += 80f;
            if (Button(new Rect(x, y, 64, 64), "<")) difficulty = (difficulty + 2) % 3;
            Fill(new Rect(x + 70, y, bw - 140, 64), new Color(0.1f, 0.1f, 0.14f, 0.88f));
            Text(new Rect(x + 70, y, bw - 140, 64), "CPU: " + DiffNames[difficulty], sCenter, Color.white);
            if (Button(new Rect(x + bw - 64, y, 64, 64), ">")) difficulty = (difficulty + 1) % 3;
            y += 80f;
            if (Button(new Rect(x, y, bw, 64), showHelp ? "Hide Controls" : "Controls")) showHelp = !showHelp;
            y += 80f;
            if (Button(new Rect(x, y, bw, 64), "Quit"))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }

            Text(new Rect(0, VH - 60, VW, 30), "Explore villages, hunt rogue ninja camps, or duel the CPU at Training Ground 3.", sSmallCenter, new Color(1f, 1f, 1f, 0.8f));
        }

        void DrawSelect()
        {
            var list = CharacterDB.Playable;
            int cur = pickingOpponent ? oppIndex : selIndex;
            string head = pickingOpponent ? "CHOOSE YOUR OPPONENT" : "CHOOSE YOUR NINJA";
            Text(new Rect(0, 25, VW, 80), head, sBig, pickingOpponent ? Enemy : Orange);
            Text(new Rect(0, 92, VW, 30), (mode == GameMode.FreeRoam ? "Free Roam" : "Versus Battle") + "   |   CPU: " + DiffNames[difficulty], sSmallCenter, Color.white);

            float gx = 40f, gy = 140f, cw = 210f, ch = 170f;
            for (int i = 0; i < list.Count; i++)
            {
                var r = new Rect(gx + (i % 2) * (cw + 14f), gy + (i / 2) * (ch + 14f), cw, ch);
                bool sel = i == cur;
                Fill(r, sel ? new Color(0.85f, 0.42f, 0.05f, 0.9f) : new Color(0f, 0f, 0f, 0.6f));
                if (pickingOpponent && i == selIndex) Frame(r, Ally, 3f);
                Portrait(new Rect(r.x + cw / 2f - 45f, r.y + 10f, 90f, 112f), list[i]);
                Text(new Rect(r.x, r.y + 128f, cw, 30f), list[i].name, sSmallCenter, Color.white);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none) && !sel)
                {
                    if (pickingOpponent) oppIndex = i; else selIndex = i;
                    BuildPreview(list[i]);
                }
            }

            var d = list[cur];
            float pw = 540f;
            var p = new Rect(VW - pw - 40f, 140f, pw, 790f);
            Fill(p, new Color(0f, 0f, 0f, 0.65f));
            float x = p.x + 24f, y = p.y + 16f, w = pw - 48f;
            Text(new Rect(x, y, w, 50), d.name, new GUIStyle(sLabel) { fontSize = 38, fontStyle = FontStyle.Bold }, Color.white);
            y += 50f;
            Text(new Rect(x, y, w, 30), d.title, sLabel, Orange);
            y += 38f;
            Text(new Rect(x, y, w, 80), d.bio, sSmall, new Color(0.9f, 0.9f, 0.9f));
            y += 88f;

            StatRow(ref y, x, w, "Health", d.hp / 1250f, new Color(0.3f, 0.85f, 0.35f));
            StatRow(ref y, x, w, "Chakra", d.chakra / 160f, new Color(0.3f, 0.6f, 1f));
            StatRow(ref y, x, w, "Speed", d.speed / 11.5f, new Color(1f, 0.85f, 0.3f));
            StatRow(ref y, x, w, "Power", d.power / 1.35f, new Color(1f, 0.4f, 0.3f));
            y += 14f;
            Text(new Rect(x, y, w, 30), "JUTSU", sLabel, Orange);
            y += 34f;
            for (int i = 0; i < d.jutsus.Length; i++)
            {
                var j = d.jutsus[i];
                Fill(new Rect(x, y, w, 92), new Color(1f, 1f, 1f, 0.06f));
                Fill(new Rect(x, y, 6, 92), j.color);
                Text(new Rect(x + 16, y + 6, w - 20, 30), "[" + (i + 1) + "]  " + j.name, new GUIStyle(sLabel) { fontStyle = FontStyle.Bold }, Color.white);
                Text(new Rect(x + 16, y + 36, w - 20, 26), j.Describe(), sSmall, new Color(0.85f, 0.85f, 0.85f));
                Text(new Rect(x + 16, y + 62, w - 20, 26), "Chakra " + j.cost + "    Cooldown " + j.cooldown + "s", sSmall, new Color(0.55f, 0.75f, 1f));
                y += 100f;
            }

            float by = 960f;
            if (Button(new Rect(VW / 2f - 340f, by, 300f, 70f), "Back"))
            {
                if (pickingOpponent) { pickingOpponent = false; BuildPreview(list[selIndex]); }
                else GoTitle();
            }
            string go = mode == GameMode.Versus && !pickingOpponent ? "Next: Opponent" : "Start!";
            if (Button(new Rect(VW / 2f + 40f, by, 300f, 70f), go))
            {
                if (mode == GameMode.Versus && !pickingOpponent)
                {
                    pickingOpponent = true;
                    if (oppIndex == selIndex) oppIndex = (selIndex + 1) % list.Count;
                    BuildPreview(list[oppIndex]);
                }
                else StartMatch();
            }
            if (pickingOpponent && Button(new Rect(VW / 2f - 150f, by - 84f, 300f, 60f), "Random Opponent"))
            {
                oppIndex = Random.Range(0, list.Count);
                BuildPreview(list[oppIndex]);
            }
        }

        void StatRow(ref float y, float x, float w, string label, float frac, Color c)
        {
            Text(new Rect(x, y, 120, 26), label, sSmall, Color.white);
            Bar(new Rect(x + 120, y + 4, w - 120, 18), frac, c);
            y += 32f;
        }

        void DrawHUD()
        {
            if (player == null) return;

            DrawOverheads();
            DrawFloaters();
            DrawMinimap();

            // Player panel
            float x = 30f, y = VH - 215f;
            Fill(new Rect(x - 12, y - 12, 570, 205), new Color(0f, 0f, 0f, 0.45f));
            Portrait(new Rect(x, y, 80, 100), player.def);
            Text(new Rect(x + 95, y - 4, 400, 30), player.def.name, new GUIStyle(sLabel) { fontStyle = FontStyle.Bold }, Color.white);
            float hf = player.hp / player.maxHp;
            Bar(new Rect(x + 95, y + 28, 440, 26), hf, HpColor(hf));
            Text(new Rect(x + 95, y + 28, 440, 26), Mathf.CeilToInt(player.hp) + " / " + Mathf.RoundToInt(player.maxHp), sSmallCenter, Color.white);
            Bar(new Rect(x + 95, y + 60, 440, 18), player.chakra / player.maxChakra, new Color(0.25f, 0.55f, 1f));
            Text(new Rect(x + 95, y + 58, 440, 22), "Chakra " + Mathf.FloorToInt(player.chakra), sSmallCenter, Color.white);

            for (int i = 0; i < player.def.jutsus.Length; i++)
            {
                var j = player.def.jutsus[i];
                var r = new Rect(x + i * 182f, y + 110f, 172f, 72f);
                float cd = player.cooldowns[i];
                bool ready = cd <= 0f && player.chakra >= j.cost;
                Fill(r, new Color(0.12f, 0.12f, 0.16f, 0.92f));
                Fill(new Rect(r.x, r.y, 5, r.height), j.color);
                Text(new Rect(r.x + 10, r.y + 2, r.width - 14, 24), (i + 1) + "  " + j.name, new GUIStyle(sSmall) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip }, ready ? Color.white : new Color(0.6f, 0.6f, 0.6f));
                Text(new Rect(r.x + 10, r.y + 40, r.width - 14, 24), "Chakra " + j.cost, sSmall, player.chakra >= j.cost ? new Color(0.5f, 0.75f, 1f) : Enemy);
                if (cd > 0f)
                {
                    Fill(new Rect(r.x, r.y, r.width * cd / j.cooldown, r.height), new Color(0f, 0f, 0f, 0.55f));
                    Text(new Rect(r.x, r.y + 14, r.width, 44), cd.ToString("0.0"), new GUIStyle(sCenter) { fontSize = 30, fontStyle = FontStyle.Bold }, Color.white);
                }
                Frame(r, ready ? Orange : new Color(0.3f, 0.3f, 0.3f));
            }

            if (mode == GameMode.Versus && opponent != null)
            {
                float bw = Mathf.Min(620f, VW / 2f - 80f);
                Bar(new Rect(40, 30, bw, 34), player.hp / player.maxHp, HpColor(player.hp / player.maxHp));
                Text(new Rect(40, 66, bw, 30), player.def.name, sLabel, Ally);
                var rr = new Rect(VW - 40 - bw, 30, bw, 34);
                Fill(rr, new Color(0f, 0f, 0f, 0.65f));
                float of = opponent.hp / opponent.maxHp;
                float fw = (bw - 4) * Mathf.Clamp01(of);
                Fill(new Rect(rr.xMax - 2 - fw, rr.y + 2, fw, rr.height - 4), HpColor(of));
                Text(new Rect(rr.x, 66, bw, 30), opponent.def.name + "  (CPU " + DiffNames[difficulty] + ")", new GUIStyle(sLabel) { alignment = TextAnchor.UpperRight }, Enemy);
                Text(new Rect(VW / 2f - 50, 24, 100, 50), "VS", new GUIStyle(sCenter) { fontSize = 40, fontStyle = FontStyle.Bold }, Orange);
            }
            else
            {
                Fighter t = player.lockTarget;
                if (t == null && player.lastAttacker != null && !player.lastAttacker.Dead && Time.time - player.lastHurtTime < 5f) t = player.lastAttacker;
                if (t != null && !t.Dead)
                {
                    float bw = 520f;
                    var r = new Rect(VW / 2f - bw / 2f, 30, bw, 26);
                    Text(new Rect(r.x, r.y - 2, bw, 26), t.isClone ? "Shadow Clone" : t.def.name, sSmallCenter, t.team == 0 ? Ally : Enemy);
                    Bar(new Rect(r.x, r.y + 26, bw, 20), t.hp / t.maxHp, t.team == 0 ? Ally : Enemy);
                }
                Text(new Rect(VW - 290, bigMap ? 20 : 280, 270, 30), currentRegion, new GUIStyle(sSmall) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold }, Color.white);
                Text(new Rect(VW - 290, bigMap ? 46 : 306, 270, 30), "Enemies defeated: " + kills, new GUIStyle(sSmall) { alignment = TextAnchor.UpperRight }, new Color(1f, 0.85f, 0.4f));
                if (player.Dead)
                    Text(new Rect(0, VH / 2f + 40f, VW, 40), "Returning to the Hidden Leaf in " + Mathf.CeilToInt(Mathf.Max(0f, respawnT)) + "...", sCenter, Color.white);
            }

            if (bannerT > 0f)
            {
                var c = bannerColor;
                c.a = Mathf.Clamp01(bannerT);
                Text(new Rect(0, 170, VW, 90), banner, sBig, c);
            }

            Text(new Rect(VW / 2f - 300, VH - 34, 600, 30), "H: Controls    M: Map    Tab: Lock-on    Esc: Pause", sSmallCenter, new Color(1f, 1f, 1f, 0.6f));
        }

        void DrawOverheads()
        {
            if (cam == null) return;
            foreach (var f in Fighter.All)
            {
                if (f == null || f == player || f.Dead) continue;
                if (Vector3.Distance(cam.transform.position, f.transform.position) > 45f) continue;
                Vector3 sp = cam.WorldToScreenPoint(f.transform.position + Vector3.up * 2.55f);
                if (sp.z <= 0f) continue;
                var g = new Vector2(sp.x / guiScale, (Screen.height - sp.y) / guiScale);
                Color c = f.team == 0 ? Ally : Enemy;
                Bar(new Rect(g.x - 45, g.y, 90, 10), f.hp / f.maxHp, c);
                Text(new Rect(g.x - 120, g.y - 24, 240, 22), f.isClone ? "Shadow Clone" : f.def.name, sSmallCenter, Color.white);
            }

            var lt = player.lockTarget;
            if (lt != null && !lt.Dead)
            {
                Vector3 sp = cam.WorldToScreenPoint(lt.Center);
                if (sp.z > 0f)
                {
                    var g = new Vector2(sp.x / guiScale, (Screen.height - sp.y) / guiScale);
                    float s = 34f + Mathf.Sin(Time.unscaledTime * 6f) * 3f, l = 14f, t = 3f;
                    foreach (var sx in new[] { -1f, 1f })
                        foreach (var sy in new[] { -1f, 1f })
                        {
                            float cx = g.x + sx * s, cy = g.y + sy * s;
                            Fill(new Rect(sx < 0 ? cx : cx - l, cy - t / 2f, l, t), Orange);
                            Fill(new Rect(cx - t / 2f, sy < 0 ? cy : cy - l, t, l), Orange);
                        }
                }
            }
        }

        void DrawFloaters()
        {
            if (cam == null) return;
            foreach (var f in floaters)
            {
                float k = f.t / f.life;
                Vector3 sp = cam.WorldToScreenPoint(f.pos + Vector3.up * k * 1.2f);
                if (sp.z <= 0f) continue;
                var g = new Vector2(sp.x / guiScale, (Screen.height - sp.y) / guiScale);
                var c = f.color;
                c.a = 1f - k * k;
                sFloat.fontSize = Mathf.RoundToInt(f.size * (k < 0.15f ? 1f + (0.15f - k) * 3f : 1f));
                Text(new Rect(g.x - 200, g.y - 25, 400, 50), f.text, sFloat, c);
            }
        }

        Vector2 MapPoint(Rect r, Vector3 center, float size, Vector3 world)
        {
            float u = (world.x - center.x) / (2f * size) + 0.5f;
            float v = (world.z - center.z) / (2f * size) + 0.5f;
            return new Vector2(r.x + u * r.width, r.y + (1f - v) * r.height);
        }

        void DrawMinimap()
        {
            if (mapRT == null || mapCam == null || player == null) return;
            var r = bigMap ? new Rect(VW / 2f - 450f, 90f, 900f, 900f) : new Rect(VW - 270f, 20f, 250f, 250f);
            Fill(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), new Color(0f, 0f, 0f, 0.75f));
            GUI.DrawTexture(r, mapRT, ScaleMode.StretchToFill, false);
            Vector3 center = mapCam.transform.position;
            float size = mapCam.orthographicSize;

            foreach (var f in Fighter.All)
            {
                if (f == null || f == player || f.Dead) continue;
                var p = MapPoint(r, center, size, f.transform.position);
                if (!r.Contains(p)) continue;
                float px = bigMap ? 9f : 7f;
                Fill(new Rect(p.x - px / 2f, p.y - px / 2f, px, px), f.team == 0 ? Ally : Enemy);
            }

            if (bigMap)
            {
                foreach (var reg in world.regions)
                {
                    if (!reg.showOnMap) continue;
                    var p = MapPoint(r, center, size, reg.center);
                    Text(new Rect(p.x - 120, p.y - 12, 240, 24), reg.name, sSmallCenter, reg.hostile ? Enemy : Color.white);
                }
                Text(new Rect(r.x, r.yMax + 6, r.width, 26), "World Map  (M to close)", sSmallCenter, Color.white);
            }

            var pp = MapPoint(r, center, size, player.transform.position);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(player.transform.eulerAngles.y, pp * guiScale);
            var o = GUI.color;
            GUI.color = Orange;
            float a = bigMap ? 22f : 18f;
            GUI.DrawTexture(new Rect(pp.x - a / 2f, pp.y - a / 2f, a, a), arrow);
            GUI.color = o;
            GUI.matrix = m;
            Text(new Rect(r.x + r.width / 2f - 15, r.y + 2, 30, 24), "N", sSmallCenter, Color.white);
        }

        void DrawCountdown()
        {
            int n = Mathf.CeilToInt(countdown - 0.5f);
            string t = n > 0 ? n.ToString() : "FIGHT!";
            Text(new Rect(0, VH / 2f - 120, VW, 160), t, new GUIStyle(sTitle) { fontSize = 140 }, Orange);
            if (opponent != null)
                Text(new Rect(0, VH / 2f + 40, VW, 40), player.def.name + "   vs   " + opponent.def.name, sCenter, Color.white);
        }

        void DrawPause()
        {
            Fill(new Rect(0, 0, VW, VH), new Color(0f, 0f, 0f, 0.55f));
            Text(new Rect(0, 220, VW, 90), "PAUSED", sBig, Orange);
            float bw = 420f, x = VW / 2f - bw / 2f, y = 360f;
            if (Button(new Rect(x, y, bw, 62), "Resume")) Resume();
            y += 76f;
            if (Button(new Rect(x, y, bw, 62), mode == GameMode.Versus ? "Restart Match" : "Restart")) StartMatch();
            y += 76f;
            if (Button(new Rect(x, y, bw, 62), showHelp ? "Hide Controls" : "Controls")) showHelp = !showHelp;
            y += 76f;
            if (Button(new Rect(x, y, bw, 62), "Character Select")) GoSelect(mode);
            y += 76f;
            if (Button(new Rect(x, y, bw, 62), "Main Menu")) GoTitle();
        }

        void DrawResult()
        {
            Fill(new Rect(0, 0, VW, VH), new Color(0f, 0f, 0f, 0.5f));
            Text(new Rect(0, 200, VW, 130), playerWon ? "VICTORY!" : "DEFEAT", new GUIStyle(sTitle) { fontSize = 120 }, playerWon ? Orange : Enemy);
            string sub = opponent != null
                ? (playerWon ? player.def.name + " defeated " + opponent.def.name : opponent.def.name + " was too strong this time...")
                : "";
            Text(new Rect(0, 340, VW, 40), sub, sCenter, Color.white);
            float bw = 420f, x = VW / 2f - bw / 2f, y = 430f;
            if (Button(new Rect(x, y, bw, 62), "Rematch")) StartMatch();
            y += 76f;
            if (Button(new Rect(x, y, bw, 62), "Character Select")) GoSelect(GameMode.Versus);
            y += 76f;
            if (Button(new Rect(x, y, bw, 62), "Main Menu")) GoTitle();
        }

        void DrawHelp()
        {
            string[] lines =
            {
                "WASD / Arrows  -  Move",
                "Mouse  -  Camera     Scroll  -  Zoom",
                "Shift  -  Sprint (ninja run)",
                "Space  -  Jump  (press again to double jump)",
                "Left Mouse / J  -  Attack combo (hold)",
                "Right Mouse / K  -  Block",
                "Q / Ctrl  -  Dodge (costs chakra)",
                "1  2  3  -  Jutsu",
                "C (hold)  -  Charge chakra",
                "Tab / F / Middle Mouse  -  Lock-on",
                "M  -  World map      H  -  This help",
                "Esc  -  Pause",
                "",
                "Ninjas can walk on water!",
                "Red areas on the map are enemy camps.",
            };
            float w = 470f, h = 44f + lines.Length * 28f;
            var r = new Rect(VW - w - 30f, VH / 2f - h / 2f, w, h);
            Fill(r, new Color(0f, 0f, 0f, 0.8f));
            Frame(r, Orange);
            Text(new Rect(r.x + 18, r.y + 8, w, 30), "CONTROLS", new GUIStyle(sLabel) { fontStyle = FontStyle.Bold }, Orange);
            for (int i = 0; i < lines.Length; i++)
                Text(new Rect(r.x + 18, r.y + 40 + i * 28f, w - 30, 28), lines[i], new GUIStyle(sSmall) { wordWrap = false }, Color.white);
        }
    }
}
