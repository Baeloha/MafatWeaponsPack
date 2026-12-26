using System;
using System.Collections.Generic;
using UnityEngine;

namespace CubC7
{
    public enum StoreKind { None, Missile, Bomb, Pod, Tank }

    /// <summary>What hangs on one of the nine places.</summary>
    public struct Store { public StoreKind Kind; public string Label; public int Left, Full; public bool Selected; }

    public struct Threat { public float Bearing, Far; public string Label; public bool Locked; }

    /// <summary>Everything the left screen needs, so it can be drawn from made-up numbers outside the game too.</summary>
    public sealed class StoresView
    {
        public readonly Store[] At = new Store[9];
        public string Weapon = ""; public int WeaponLeft; public bool GunSelected; public int Rounds, RoundsFull = 280, Flares, FlaresFull = 64;
    }

    /// <summary>The drawings on the cockpit's screens.</summary>
    public static class Pages
    {
        public static readonly Color32 Green = new Color32(90, 255, 120, 255), White = new Color32(235, 240, 240, 255), Blue = new Color32(90, 215, 255, 255), Yellow = new Color32(255, 214, 70, 255),
            Red = new Color32(255, 60, 45, 255), Dark = new Color32(3, 7, 10, 255), Grey = new Color32(120, 140, 145, 255);
        private static readonly Color32 Body = new Color32(10, 34, 40, 255), DimGreen = new Color32(40, 130, 65, 255);

        /// <summary>Half of the jet seen from above: across, along (metres from the nose).</summary>
        private static readonly float[] Half = { 0, .96f, .18f, 1.4f, .36f, 2.6f, .48f, 3.9f, .53f, 5.6f, 1.02f, 5.8f, 1.03f, 6.42f, 1.87f, 8.02f, 1.87f, 8.44f, 1f, 8.22f, .98f, 7.25f, 2.6f, 10.11f, 2.6f, 9.94f, 4.09f, 12.58f, 4.09f, 13.4f, .76f, 13.45f, .6f, 14.4f, .45f, 14.7f, 0, 14.7f };
        /// <summary>Centre of each place: across, along; the order of Weapons.Pylons.</summary>
        private static readonly float[] Spot = { 0, 8.6f, -.62f, 7.0f, .62f, 7.0f, -.62f, 11.5f, .62f, 11.5f, -2.25f, 11.3f, 2.25f, 11.3f, -3.25f, 12.4f, 3.25f, 12.4f };

        private const float K = 56f, MidX = 465f, Top = 92f;
        private static Vector2 At(float across, float along) => new Vector2(MidX + across * K, Top + (along - .9f) * K);

        private static void Tabs(Sheet d, int on, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                float x = 160f + i * 305f;
                if (i == on) d.Fill(x - 120f, 14f, x + 120f, 62f, Green); else d.Box(x - 120f, 14f, x + 120f, 62f, DimGreen, 3f);
                d.Text(x, 38f, names[i], 36f, i == on ? Dark : White);
            }
        }

        /// <summary>Left screen, page 1, 930 x 1200: the jet from above with what is really on it.</summary>
        public static void Stores(Sheet d, StoresView v)
        {
            d.Clear();
            Tabs(d, 0, "WEAPONS", "SYSTEMS");
            // the shape, filled in strips between left and right
            for (int i = 0; i + 3 < Half.Length; i += 2)
            {
                Vector2 a = At(Half[i], Half[i + 1]), b = At(Half[i + 2], Half[i + 3]), a2 = At(-Half[i], Half[i + 1]), b2 = At(-Half[i + 2], Half[i + 3]);
                if (Half[i + 3] >= Half[i + 1]) d.Quad(a2, a, b, b2, Body);
                d.Line(a, b, Blue, 5f); d.Line(a2, b2, Blue, 5f);
            }
            Vector2 c0 = At(0, 3.9f), c1 = At(.3f, 4.4f), c2 = At(.36f, 5.6f), c3 = At(-.36f, 5.6f), c4 = At(-.3f, 4.4f);
            d.Line(c0, c1, Blue, 3f); d.Line(c1, c2, Blue, 3f); d.Line(c2, c3, Blue, 3f); d.Line(c3, c4, Blue, 3f); d.Line(c4, c0, Blue, 3f);
            d.Line(At(0, 10.4f), At(0, 15.2f), Blue, 7f);
            var gun = v.Rounds == 0 ? Red : v.GunSelected ? Green : White; // the two muzzles
            foreach (float m in new[] { -.47f, .47f }) d.Line(At(m, 5.75f), At(m, 6.7f), gun, v.GunSelected ? 9f : 5f);

            for (int i = 0; i < 9; i++) Hanging(d, Spot[i * 2], Spot[i * 2 + 1], i, v.At[i]);

            float y = 930f;
            if (v.Weapon.Length > 0)
            {
                d.Box(36f, y, 894f, y + 94f, Green, 5f);
                d.Text(60f, y + 47f, v.Weapon.Length > 17 ? v.Weapon.Substring(0, 17) : v.Weapon, 54f, Green, -1);
                d.Text(870f, y + 47f, v.WeaponLeft.ToString(), 66f, v.WeaponLeft > 0 ? Green : Red, 1);
            }
            else { d.Box(36f, y, 894f, y + 94f, Grey, 4f); d.Text(465f, y + 47f, "NO WEAPON", 44f, Grey); }
            y += 118f;
            Bar(d, 50f, y, "GUN", v.Rounds, v.RoundsFull); Bar(d, 500f, y, "FLARES", v.Flares, v.FlaresFull);
        }

        private static void Hanging(Sheet d, float across, float along, int index, Store s)
        {
            Vector2 p = At(across, along);
            if (s.Kind == StoreKind.None) { d.Box(p.x - 5f, p.y - 5f, p.x + 5f, p.y + 5f, Grey, 2f); return; }
            bool gone = s.Kind != StoreKind.Pod && s.Kind != StoreKind.Tank && s.Left <= 0;
            var col = gone ? Grey : s.Selected ? Green : s.Kind == StoreKind.Pod ? Blue : s.Kind == StoreKind.Tank ? Yellow : White;
            float len = s.Kind == StoreKind.Tank ? 210f : s.Kind == StoreKind.Missile ? 160f : 105f, r = s.Kind == StoreKind.Tank ? 15f : s.Kind == StoreKind.Missile ? 7f : 10f;
            if (gone) { d.Line(new Vector2(p.x - 9f, p.y - 9f), new Vector2(p.x + 9f, p.y + 9f), Grey, 3f); d.Line(new Vector2(p.x - 9f, p.y + 9f), new Vector2(p.x + 9f, p.y - 9f), Grey, 3f); return; }
            float t = p.y - len / 2f, b = p.y + len / 2f;
            // body with a pointed nose, filled when it belongs to the selected weapon
            if (s.Selected) { d.Fill(p.x - r, t + r * 2f, p.x + r, b, col); d.Tri(new Vector2(p.x, t), new Vector2(p.x + r, t + r * 2f), new Vector2(p.x - r, t + r * 2f), col); }
            else
            {
                d.Fill(p.x - r, t + r * 2f, p.x + r, b, Dark); d.Box(p.x - r - 2f, t + r * 2f, p.x + r + 2f, b, col, 4f);
                d.Line(new Vector2(p.x - r, t + r * 2f), new Vector2(p.x, t), col, 4f); d.Line(new Vector2(p.x + r, t + r * 2f), new Vector2(p.x, t), col, 4f);
            }
            if (s.Kind != StoreKind.Pod) d.Line(new Vector2(p.x - r * 2.2f, b - 6f), new Vector2(p.x + r * 2.2f, b - 6f), col, 5f);
            if (s.Kind == StoreKind.Missile) d.Line(new Vector2(p.x - r * 2.2f, t + len * .42f), new Vector2(p.x + r * 2.2f, t + len * .42f), col, 5f);
            if (s.Full > 1) d.Text(p.x + (across < 0 ? -r - 26f : r + 26f), p.y, "x" + s.Left, 28f, col);
            // names stand beside the jet, one row for each pair of places
            float side = across < 0 ? -1f : 1f, x = side < 0 ? 24f : 906f; int where = side < 0 ? -1 : 1;
            float row = index == 0 ? 250f : index <= 2 ? 330f : index <= 4 ? 860f : index <= 6 ? 500f : 420f;
            if (index == 0) { x = 906f; where = 1; }
            string name = s.Label.Length > 11 ? s.Label.Substring(0, 11) : s.Label;
            d.Text(x, row, name, 30f, col, where);
            float len2 = name.Length * 18f; Vector2 from = new Vector2(where < 0 ? x + len2 + 8f : x - len2 - 8f, row);
            if (index is 5 or 6 or 7 or 8) d.Line(from, new Vector2(p.x, t - 6f), new Color32(70, 90, 95, 255), 2.5f);
            else if (index <= 2) d.Line(from, new Vector2(p.x + (index == 0 ? 0f : side * 12f), t + 12f), new Color32(70, 90, 95, 255), 2.5f);
            else d.Line(new Vector2(from.x, row), new Vector2(p.x + side * 12f, b - 14f), new Color32(70, 90, 95, 255), 2.5f);
        }

        private static void Bar(Sheet d, float x, float y, string name, int n, int full)
        {
            float part = full > 0 ? Math.Min(1f, n / (float)full) : 0f; var col = part <= .25f ? Red : part <= .5f ? Yellow : White;
            d.Text(x, y + 24f, name, 34f, col, -1); d.Text(x + 380f, y + 24f, n.ToString(), 54f, col, 1);
            d.Box(x, y + 58f, x + 380f, y + 80f, col, 3f); d.Fill(x + 5f, y + 63f, x + 5f + 370f * part, y + 75f, col);
        }

        /// <summary>Left screen, page 2: one line for each system.</summary>
        public static void Systems(Sheet d, IReadOnlyList<(string name, string value, int level)> rows)
        {
            d.Clear(); Tabs(d, 1, "WEAPONS", "SYSTEMS");
            for (int i = 0; i < rows.Count && i < 14; i++)
            {
                float y = 130f + i * 76f; var col = rows[i].level == 2 ? Red : rows[i].level == 1 ? Yellow : Green;
                d.Text(50f, y, rows[i].name, 40f, White, -1); d.Text(880f, y, rows[i].value, 44f, col, 1); d.Fill(50f, y + 36f, 880f, y + 38f, new Color32(40, 60, 64, 255));
            }
        }

        /// <summary>The round display, 720 x 720: who looks at the jet with radar, and missiles on the way. Up is straight ahead.</summary>
        public static void Threats(Sheet d, List<Threat> radars, List<Threat> missiles, bool blink)
        {
            d.Clear(); var c = new Vector2(360f, 360f);
            foreach (float r in new[] { 330f, 220f, 110f }) d.Arc(c, r, 0f, 360f, DimGreen, 4f);
            for (int a = 0; a < 360; a += 30) d.Line(Sheet.On(c, a % 90 == 0 ? 290f : 306f, a), Sheet.On(c, 330f, a), Green, 5f);
            Vector2 n = new Vector2(360f, 320f), l = new Vector2(330f, 394f), m = new Vector2(360f, 376f), q = new Vector2(390f, 394f);
            d.Line(n, q, Green, 5f); d.Line(q, m, Green, 5f); d.Line(m, l, Green, 5f); d.Line(l, n, Green, 5f);
            foreach (var t in radars)
            {
                var p = Sheet.On(c, 95f + 200f * Math.Min(1f, t.Far), t.Bearing); var col = t.Locked ? Yellow : Green;
                d.Text(p.x, p.y, t.Label, 56f, col); if (t.Locked) d.Box(p.x - 56f, p.y - 42f, p.x + 56f, p.y + 42f, col, 6f);
            }
            foreach (var t in missiles)
            {
                d.Line(Sheet.On(c, 50f, t.Bearing), Sheet.On(c, 322f, t.Bearing), Red, blink ? 18f : 9f); d.Arc(c, 330f, t.Bearing - 17f, t.Bearing + 17f, Red, 14f);
                var p = Sheet.On(c, 95f + 200f * Math.Min(1f, t.Far), t.Bearing); d.Fill(p.x - 34f, p.y - 38f, p.x + 34f, p.y + 38f, Dark); d.Box(p.x - 34f, p.y - 38f, p.x + 34f, p.y + 38f, Red, 6f); d.Text(p.x, p.y, "M", 56f, Red);
            }
            if (missiles.Count > 0 && blink) { d.Fill(220f, 78f, 500f, 150f, Dark); d.Text(360f, 114f, "MISSILE", 62f, Red); }
        }

        /// <summary>The small artificial horizon, 500 x 500. Angles in degrees; positive pitch is nose up, positive bank is right wing down.</summary>
        public static void Horizon(Sheet d, float pitch, float bank)
        {
            d.Clear(); var c = new Vector2(250f, 250f); double a = -bank * Math.PI / 180.0; float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
            Vector2 R(float x, float y) => new Vector2(c.x + x * ca - y * sa, c.y + x * sa + y * ca);
            float h = Math.Max(-420f, Math.Min(420f, pitch * 6.2f));
            d.Fill(0f, 0f, 500f, 500f, new Color32(40, 120, 200, 255)); d.Quad(R(-900f, h), R(900f, h), R(900f, h + 1500f), R(-900f, h + 1500f), new Color32(120, 74, 34, 255)); d.Line(R(-900f, h), R(900f, h), White, 5f);
            for (int k = -9; k <= 9; k++) if (k != 0) { float y = h - k * 62f; if (Math.Abs(y) > 230f) continue; float w = k % 2 != 0 ? 45f : 80f; d.Line(R(-w, y), R(w, y), White, 4f); }
            d.Line(new Vector2(110f, 250f), new Vector2(200f, 250f), Yellow, 10f); d.Line(new Vector2(200f, 250f), new Vector2(215f, 272f), Yellow, 10f);
            d.Line(new Vector2(390f, 250f), new Vector2(300f, 250f), Yellow, 10f); d.Line(new Vector2(300f, 250f), new Vector2(285f, 272f), Yellow, 10f); d.Disc(c, 9f, Yellow);
        }

        /// <summary>The four lines under the glass sight, 520 x 660.</summary>
        public static void Lines(Sheet d, string a, string b, string c, string last, Color32 lastColour, string clock)
        {
            d.Clear(); d.Text(24f, 66f, a, 62f, Green, -1); d.Text(24f, 198f, b, 62f, Green, -1); d.Text(24f, 330f, c, 62f, Green, -1); d.Text(24f, 462f, last, 62f, lastColour, -1); d.Text(24f, 594f, clock, 62f, White, -1);
        }
    }
}
