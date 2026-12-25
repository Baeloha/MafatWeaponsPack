using System.Collections.Generic;
using Mafat.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mafat
{
    /// <summary>In-game map: the recon point (my own), and for my team's drones the circle, the footprint and a label.</summary>
    internal static class TeamMap
    {
        private sealed class View
        {
            public DroneInfo Info;
            public float Heard;
            public RectTransform Circle = null!, Footprint = null!, Label = null!;
            public RectTransform? Line; // armed Q-4D only
        }

        /// <summary>Where the next drone without a selected unit goes. Stays until moved or cleared.</summary>
        public static GlobalPosition? Point { get; private set; }

        private static readonly Dictionary<uint, View> views = new Dictionary<uint, View>();
        private static readonly List<uint> gone = new List<uint>();
        private static DynamicMap? builtFor;
        private static RectTransform? root, marker, markerLabel;
        private static Sprite? ring;
        private static TMP_FontAsset? font;
        private static readonly Color colour = new Color(0.35f, 0.9f, 1f, 0.9f), strikeColour = new Color(1f, 0.5f, 0.25f, 0.9f),
            flareColour = new Color(1f, 0.9f, 0.45f, 0.9f), enemyFlareColour = new Color(1f, 0.35f, 0.3f, 0.9f);

        public static void Receive(DroneInfo d)
        {
            if (!views.TryGetValue(d.Id, out var v)) views[d.Id] = v = new View();
            v.Info = d;
            v.Heard = Time.unscaledTime;
        }

        public static void Tick()
        {
            var map = SceneSingleton<DynamicMap>.i;
            if (map == null || map.iconLayer == null || map.mapImage == null)
            {
                if (!ReferenceEquals(builtFor, null)) { builtFor = null; root = null; Point = null; views.Clear(); } // mission ended
                return;
            }
            if (!ReferenceEquals(builtFor, map) || root == null) Build(map);
            Input_(map);
            Layout(map);
        }

        private static void Input_(DynamicMap map)
        {
            if (!DynamicMap.mapMaximized || !Input.GetKeyDown(Plugin.MapKey.Value) || Typing()) return;
            if (!GameManager.GetLocalAircraft(out _) || !map.TryGetCursorCoordinates(out var p)) return;
            float inv = 1f / map.mapImage.transform.localScale.x;
            if (Point is GlobalPosition old)
            {
                float dx = (old.x - p.x) * map.mapDisplayFactor, dz = (old.z - p.z) * map.mapDisplayFactor;
                if (dx * dx + dz * dz < 144 * inv * inv) { Point = null; Plugin.Say("Target point cleared"); return; }
            }
            Point = p;
            Plugin.Say("Target point set");
        }

        internal static bool Typing()
        {
            var es = EventSystem.current;
            var go = es != null ? es.currentSelectedGameObject : null;
            return go != null && (go.GetComponent<TMP_InputField>() != null || go.GetComponent<InputField>() != null);
        }

        private static void Build(DynamicMap map)
        {
            builtFor = map;
            views.Clear();
            Point = null;
            var existing = map.GetComponentInChildren<TMP_Text>(true);
            font = existing != null ? existing.font : TMP_Settings.defaultFontAsset;
            if (ring == null) ring = RingSprite();
            var go = new GameObject("Mafat_Map", typeof(RectTransform));
            root = (RectTransform)go.transform;
            root.SetParent(map.iconLayer.transform, false);
            root.SetAsFirstSibling(); // under the unit icons
            root.localPosition = Vector3.zero;
            marker = NewRing("point", new Color(1f, 0.85f, 0.3f, 1f));
            markerLabel = NewLabel("TARGET POINT", new Color(1f, 0.85f, 0.3f, 1f));
        }

        private static void Layout(DynamicMap map)
        {
            float f = map.mapDisplayFactor, inv = 1f / map.mapImage.transform.localScale.x;
            Show(marker!, Point != null);
            Show(markerLabel!, Point != null);
            if (Point is GlobalPosition at)
            {
                Place(marker!, at.x * f, at.z * f, 16 * inv);
                PlaceLabel(markerLabel!, at.x * f, at.z * f, 14, inv);
            }

            gone.Clear();
            foreach (var kv in views)
            {
                var v = kv.Value;
                var info = v.Info;
                if (Time.unscaledTime - v.Heard > 4 || !UnitRegistry.TryGetUnit(new PersistentID { Id = info.Id }, out Unit drone) || drone == null || drone.disabled)
                {
                    gone.Add(kv.Key);
                    continue;
                }
                if (v.Circle == null)
                {
                    var c = info.Strike ? strikeColour : !info.Flare ? colour : info.Enemy ? enemyFlareColour : flareColour;
                    v.Circle = NewRing("circle", c);
                    v.Footprint = NewRing("footprint", new Color(colour.r, colour.g, colour.b, 0.45f));
                    v.Label = NewLabel(info.Strike ? "STRIKE" : info.Hornet ? "LM-50" : info.Flare ? "FIREFLY" : "RECON", c);
                    if (info.Strike) v.Line = NewLine(strikeColour);
                }
                var p = drone.GlobalPosition();
                Show(v.Circle, !info.Strike && info.State != DroneState.Returning);
                Place(v.Circle, info.X * f, info.Z * f, 2 * info.Radius * f);
                Show(v.Footprint, !info.Hornet && !info.Strike && !info.Flare);
                if (v.Line != null) PlaceLine(v.Line, new Vector2(p.x * f, p.z * f), new Vector2(info.X * f, info.Z * f), 1.5f * inv);
                Place(v.Footprint, p.x * f, p.z * f, 2 * info.Footprint * f);
                if (info.Hornet || (info.Flare && info.State == DroneState.OnStation))
                {
                    int left = Mathf.CeilToInt(info.TimeLeft);
                    v.Label.GetComponent<TMP_Text>().text = $"{(info.Flare ? "FLARE" : "LM-50")} {left / 60}:{left % 60:00}";
                }
                PlaceLabel(v.Label, p.x * f, p.z * f, 16, inv);
            }
            foreach (var id in gone)
            {
                var v = views[id];
                if (v.Circle != null) Object.Destroy(v.Circle.gameObject);
                if (v.Footprint != null) Object.Destroy(v.Footprint.gameObject);
                if (v.Label != null) Object.Destroy(v.Label.gameObject);
                if (v.Line != null) Object.Destroy(v.Line.gameObject);
                views.Remove(id);
            }
        }

        private static void Show(RectTransform t, bool on) { if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }

        private static void Place(RectTransform t, float x, float y, float size)
        {
            t.localPosition = new Vector3(x, y, 0);
            t.sizeDelta = new Vector2(size, size);
        }

        private static void PlaceLabel(RectTransform t, float x, float y, float below, float inv)
        {
            t.eulerAngles = Vector3.zero; // readable on the turning minimap
            t.localScale = Vector3.one * inv;
            t.localPosition = new Vector3(x, y, 0) + t.localRotation * new Vector3(0, -below * inv, 0);
        }

        private static void PlaceLine(RectTransform t, Vector2 from, Vector2 to, float width)
        {
            var d = to - from;
            t.localPosition = (from + to) / 2;
            t.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            t.sizeDelta = new Vector2(d.magnitude, width);
        }

        private static RectTransform NewLine(Color c)
        {
            var img = new GameObject("Mafat_line", typeof(RectTransform)).AddComponent<Image>(); // no sprite: a plain rectangle
            img.transform.SetParent(root, false);
            img.color = c;
            img.raycastTarget = false;
            return img.rectTransform;
        }

        private static RectTransform NewRing(string name, Color c)
        {
            var img = new GameObject("RQ4D_" + name, typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(root, false);
            img.sprite = ring;
            img.color = c;
            img.raycastTarget = false; // never block clicks on the map
            return img.rectTransform;
        }

        private static RectTransform NewLabel(string text, Color c)
        {
            var t = new GameObject("RQ4D_label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.transform.SetParent(root, false);
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = 10;
            t.color = c;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.rectTransform.sizeDelta = new Vector2(120, 14);
            return t.rectTransform;
        }

        private static Sprite RingSprite()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Mathf.Sqrt((x + 0.5f - n / 2f) * (x + 0.5f - n / 2f) + (y + 0.5f - n / 2f) * (y + 0.5f - n / 2f));
                    float line = Mathf.Clamp01(5f - Mathf.Abs(r - 122f)); // about 8 px of 256
                    float a = Mathf.Max(line, r < 122f ? 0.10f : 0f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }
    }
}
