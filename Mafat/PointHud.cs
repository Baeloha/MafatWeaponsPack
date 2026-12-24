using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mafat
{
    /// <summary>Flight HUD: where the shared map point is, the point the RQ-4D and the LM-50 launch towards.</summary>
    internal static class PointHud
    {
        private static readonly Color colour = new Color(1f, 0.85f, 0.3f, 1f);
        private static readonly RaycastHit[] hits = new RaycastHit[8];
        private static CombatHUD? builtFor;
        private static RectTransform? ring, arrow, label;
        private static TextMeshProUGUI? text;
        private static Sprite? ringSprite, arrowSprite;
        private static GlobalPosition shown;
        private static bool haveGround;
        private static float groundY;
        private static string lastText = "";

        public static void Tick()
        {
            var hud = SceneSingleton<CombatHUD>.i;
            var cam = SceneSingleton<CameraStateManager>.i != null ? SceneSingleton<CameraStateManager>.i.mainCamera : null;
            if (hud == null || hud.iconLayer == null || cam == null || hud.aircraft == null || hud.aircraft.disabled ||
                TeamMap.Point == null || DynamicMap.mapMaximized)
            {
                Hide();
                return;
            }
            if (!ReferenceEquals(builtFor, hud) || ring == null) Build(hud);

            var point = TeamMap.Point.Value;
            if (!haveGround || point.x != shown.x || point.z != shown.z)
            {
                shown = point;
                groundY = Ground(point);
                haveGround = true;
                lastText = "";
            }
            var at = new GlobalPosition(point.x, groundY, point.z);
            bool edge = HUDFunctions.PinToScreenEdge(at.ToLocalPosition(), out var screen, out float angle);
            ring!.gameObject.SetActive(!edge);
            arrow!.gameObject.SetActive(edge);
            label!.gameObject.SetActive(true);
            var mark = edge ? arrow : ring;
            mark.position = new Vector3(screen.x, screen.y, 0f);
            mark.eulerAngles = edge ? new Vector3(0f, 0f, angle * Mathf.Rad2Deg) : Vector3.zero;

            string reading = "TARGET " + UnitConverter.DistanceReading(FastMath.Distance(hud.aircraft.GlobalPosition(), at));
            if (reading != lastText) { text!.text = reading; lastText = reading; }
            float drop = edge ? 22f : 28f;
            label.position = new Vector3(
                Mathf.Clamp(screen.x, 70f, Screen.width - 70f),
                Mathf.Clamp(screen.y - drop, 16f, Screen.height - 16f),
                0f);
        }

        private static void Hide()
        {
            if (ring != null) ring.gameObject.SetActive(false);
            if (arrow != null) arrow.gameObject.SetActive(false);
            if (label != null) label.gameObject.SetActive(false);
        }

        private static void Build(CombatHUD hud)
        {
            builtFor = hud;
            haveGround = false;
            if (ringSprite == null) ringSprite = Ring();
            if (arrowSprite == null) arrowSprite = Chevron();
            ring = Picture(hud.iconLayer, "Mafat_point", ringSprite, 36f);
            arrow = Picture(hud.iconLayer, "Mafat_point_dir", arrowSprite, 28f);
            var sample = hud.GetComponentInChildren<TMP_Text>(true);
            text = new GameObject("Mafat_point_label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(hud.iconLayer, false);
            if (sample != null) text.font = sample.font;
            text.fontSize = 16;
            text.color = colour;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = new Vector2(160f, 22f);
            label = text.rectTransform;
            Hide();
        }

        private static RectTransform Picture(Transform parent, string name, Sprite sprite, float size)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = sprite;
            img.color = colour;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img.rectTransform;
        }

        /// <summary>Map points sit at height 0. Put the marker on the ground or the water.</summary>
        private static float Ground(GlobalPosition p)
        {
            var from = new GlobalPosition(p.x, 9000f, p.z).ToLocalPosition();
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, 10000f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++) best = Mathf.Max(best, hits[i].point.ToGlobalPosition().y);
            return float.IsNegativeInfinity(best) ? 0f : Mathf.Max(best, 0f);
        }

        private static Sprite Ring()
        {
            const int n = 64;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(2.2f - Mathf.Abs(r - 26f));
                    if (r < 3.2f) a = 1f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            return SpriteOf(px, n);
        }

        private static Sprite Chevron()
        {
            const int n = 64;
            var px = new Color32[n * n];
            // Points to the right. The HUD turns it toward the target point.
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float tip = 0.92f, back = 0.18f;
                    bool inside = u >= back && u <= tip && Mathf.Abs(v - 0.5f) <= (tip - u) * 0.55f;
                    bool hole = u >= back + 0.16f && u <= tip - 0.22f && Mathf.Abs(v - 0.5f) <= (tip - 0.22f - u) * 0.55f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(inside && !hole ? 255 : 0));
                }
            return SpriteOf(px, n);
        }

        private static Sprite SpriteOf(Color32[] px, int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }
    }
}
