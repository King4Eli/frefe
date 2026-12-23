using Frefe.City;
using StarterAssets;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Frefe.UI
{
    // GTA-style HUD: a rotating minimap in the bottom-left with a player arrow, north marker and
    // health / armour / stamina bars, plus the current street and district in the bottom-right.
    public class Minimap : MonoBehaviour
    {
        public Transform player;
        public CityGenerator city;
        public float zoom = 70f;
        public Vector2 mapSize = new(380, 240);

        Camera mapCam;
        RectTransform arrow, north, staminaFill;
        Text streetText, areaText;
        CanvasGroup locationGroup;
        StarterAssetsInputs input;
        float stamina = 1f, locationTimer;
        string lastStreet;
        Font font;

        void Start()
        {
            if (player == null) player = GameObject.FindGameObjectWithTag("Player")?.transform;
            input = player ? player.GetComponent<StarterAssetsInputs>() : null;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (Camera.main) Camera.main.cullingMask &= ~(1 << city.mapLayer);
            BuildCamera();
            BuildUI();
        }

        void BuildCamera()
        {
            var go = new GameObject("MinimapCamera");
            go.transform.SetParent(transform, false);
            mapCam = go.AddComponent<Camera>();
            mapCam.orthographic = true;
            mapCam.orthographicSize = zoom;
            mapCam.cullingMask = 1 << city.mapLayer;
            mapCam.clearFlags = CameraClearFlags.SolidColor;
            mapCam.backgroundColor = city.materials.mapWater;
            mapCam.nearClipPlane = 1f;
            mapCam.farClipPlane = 300f;
            mapCam.targetTexture = new RenderTexture((int)mapSize.x * 2, (int)mapSize.y * 2, 16) { antiAliasing = 4, name = "Minimap" };
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = false;
            data.renderPostProcessing = false;
        }

        void BuildUI()
        {
            var canvasGo = new GameObject("HUDCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var rounded = RoundedSprite(64, 14);
            const float pad = 6, barH = 9;

            // Minimap frame
            var root = Rect("Minimap", canvasGo.transform, new Vector2(0, 0), new Vector2(36, 36), mapSize + new Vector2(pad * 2, pad * 3 + barH));
            Img(root, rounded, new Color(0, 0, 0, 0.55f), true);

            var maskRt = Rect("Mask", root, new Vector2(0, 0), new Vector2(pad, pad * 2 + barH), mapSize);
            Img(maskRt, rounded, Color.white, true);
            maskRt.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            var mapImg = Rect("Map", maskRt, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(mapImg);
            mapImg.gameObject.AddComponent<RawImage>().texture = mapCam.targetTexture;

            arrow = Rect("Player", maskRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 34));
            arrow.pivot = new Vector2(0.5f, 0.45f);
            arrow.anchoredPosition = Vector2.zero;
            Img(arrow, ArrowSprite(), Color.white, false);

            north = Rect("North", root, new Vector2(0, 0), Vector2.zero, new Vector2(22, 22));
            north.pivot = new Vector2(0.5f, 0.5f);
            Img(north, CircleSprite(32), new Color(0.1f, 0.1f, 0.1f, 0.85f), false);
            var n = Label(north, "N", 13, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(n.rectTransform);

            // Health, armour, stamina
            float w = mapSize.x, gap = 4;
            Bar(root, new Vector2(pad, pad), new Vector2(w * 0.5f - gap, barH), new Color(0.36f, 0.66f, 0.33f), 1f);
            Bar(root, new Vector2(pad + w * 0.5f, pad), new Vector2(w * 0.25f - gap, barH), new Color(0.3f, 0.55f, 0.85f), 1f);
            staminaFill = Bar(root, new Vector2(pad + w * 0.75f, pad), new Vector2(w * 0.25f, barH), new Color(0.95f, 0.8f, 0.3f), 1f);

            // Street / district, bottom-right
            var loc = Rect("Location", canvasGo.transform, new Vector2(1, 0), new Vector2(-40, 40), new Vector2(700, 90));
            loc.pivot = new Vector2(1, 0);
            locationGroup = loc.gameObject.AddComponent<CanvasGroup>();
            locationGroup.alpha = 0;
            streetText = Label(loc, "", 40, TextAnchor.LowerRight, FontStyle.BoldAndItalic);
            streetText.rectTransform.anchorMin = new Vector2(0, 0.35f); streetText.rectTransform.anchorMax = Vector2.one;
            streetText.rectTransform.offsetMin = streetText.rectTransform.offsetMax = Vector2.zero;
            areaText = Label(loc, "", 22, TextAnchor.LowerRight, FontStyle.Italic);
            areaText.color = new Color(0.85f, 0.85f, 0.85f);
            areaText.rectTransform.anchorMin = Vector2.zero; areaText.rectTransform.anchorMax = new Vector2(1, 0.38f);
            areaText.rectTransform.offsetMin = areaText.rectTransform.offsetMax = Vector2.zero;
        }

        void LateUpdate()
        {
            if (!player || !mapCam) return;
            var cam = Camera.main;
            float camYaw = cam ? cam.transform.eulerAngles.y : 0f;
            float playerYaw = player.eulerAngles.y;

            mapCam.transform.SetPositionAndRotation(
                new Vector3(player.position.x, city.mapHeight + 100f, player.position.z),
                Quaternion.Euler(90f, camYaw, 0f));
            arrow.localEulerAngles = new Vector3(0, 0, camYaw - playerYaw);

            // North sits on the frame edge in the direction world +Z appears on the rotated map.
            float r = camYaw * Mathf.Deg2Rad;
            var dir = new Vector2(-Mathf.Sin(r), Mathf.Cos(r));
            var half = mapSize * 0.5f - new Vector2(4, 4);
            float k = 1f / Mathf.Max(Mathf.Abs(dir.x) / half.x, Mathf.Abs(dir.y) / half.y);
            var maskCenter = new Vector2(6, 6 * 2 + 9) + mapSize * 0.5f;
            north.anchoredPosition = maskCenter + dir * k;

            // Stamina drains while sprinting
            bool sprinting = input && input.sprint && input.move.sqrMagnitude > 0.01f;
            stamina = Mathf.Clamp01(stamina + (sprinting ? -0.12f : 0.2f) * Time.deltaTime);
            staminaFill.anchorMax = new Vector2(stamina, 1);

            // Show the street name for a few seconds whenever it changes
            city.Describe(player.position, out var street, out var area);
            if (street != lastStreet)
            {
                lastStreet = street;
                streetText.text = street;
                areaText.text = area;
                locationTimer = 5f;
            }
            locationTimer -= Time.deltaTime;
            locationGroup.alpha = Mathf.Clamp01(locationTimer);
        }

        // ---------------------------------------------------------------- UI helpers

        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static Image Img(RectTransform rt, Sprite sprite, Color color, bool sliced)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        Text Label(RectTransform parent, string text, int size, TextAnchor align, FontStyle style)
        {
            var rt = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.alignment = align; t.fontStyle = style;
            t.color = Color.white; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.8f);
            shadow.effectDistance = new Vector2(2, -2);
            return t;
        }

        static RectTransform Bar(RectTransform parent, Vector2 pos, Vector2 size, Color color, float fill)
        {
            var bg = Rect("Bar", parent, Vector2.zero, pos, size);
            Img(bg, null, color * new Color(0.35f, 0.35f, 0.35f, 1f), false);
            var fg = Rect("Fill", bg, Vector2.zero, Vector2.zero, Vector2.zero);
            fg.anchorMin = Vector2.zero; fg.anchorMax = new Vector2(fill, 1);
            fg.offsetMin = fg.offsetMax = Vector2.zero;
            Img(fg, null, color, false);
            return fg;
        }

        static Sprite RoundedSprite(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(radius - d + 0.5f)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        static Sprite CircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        // Chevron arrow pointing up, white with a dark outline.
        static Sprite ArrowSprite()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var tip = new Vector2(32, 60); var left = new Vector2(6, 6); var right = new Vector2(58, 6); var notch = new Vector2(32, 20);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                // Big triangle minus the notch triangle at the bottom (approximate signed distance).
                float d = Mathf.Max(Tri(p, tip, left, right), -Tri(p, left, notch, right));
                Color c = d < -3f ? Color.white : d < 0.5f ? new Color(0.15f, 0.15f, 0.15f, Mathf.Clamp01(0.5f - d)) : Color.clear;
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));

            // Negative inside the triangle, positive outside.
            static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            {
                var g = (a + b + c) / 3f;
                return Mathf.Max(Edge(p, a, b, g), Edge(p, b, c, g), Edge(p, c, a, g));
            }
            static float Edge(Vector2 p, Vector2 a, Vector2 b, Vector2 inside)
            {
                var e = (b - a).normalized;
                var n = new Vector2(e.y, -e.x);
                if (Vector2.Dot(inside - a, n) > 0) n = -n;
                return Vector2.Dot(p - a, n);
            }
        }
    }
}
