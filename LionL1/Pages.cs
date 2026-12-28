using System;
using System.Collections.Generic;
using UnityEngine;

namespace LionL1
{
    public enum StoreKind { None, Missile, Bomb, Pod, Tank }

    /// <summary>What hangs on one of the eleven places.</summary>
    public struct Store { public StoreKind Kind; public string Label; public int Left, Full; public bool Selected; }

    /// <summary>Bearing in degrees from the nose. Far is 0 to 1 on the round display. Across and Ahead place it on the map: 1 is the edge.</summary>
    public struct Threat { public float Bearing, Far, Across, Ahead, Metres; public string Label; public bool Locked; }

    /// <summary>Everything the left screen needs, so it can be drawn from made-up numbers outside the game too.</summary>
    public sealed class StoresView
    {
        public readonly Store[] At = new Store[11];
        public string Weapon = ""; public int WeaponLeft; public bool GunSelected; public int Rounds, RoundsFull = 150, Flares, FlaresFull = 64;
        /// <summary>The radar jammer: its electric charge from 0 to 1, and whether it is working right now.</summary>
        public float JamCharge = 1f; public bool Jamming, HasJammer = true;
    }

    /// <summary>What the target camera knows, in the game's own words and units. The strip under the picture shows it.</summary>
    public sealed class CameraView
    {
        public bool HasTarget, Landing;
        public string Name = "", Pilot = "", Range = "", Heading = "", Altitude = "", Higher = "", Speed = "", Closing = "", Grid = "", Mode = "", Zoom = "";
        public Color32 Side = Pages.White;
        /// <summary>Where the camera looks, in degrees from the nose, clockwise.</summary>
        public float Bearing;
    }

    /// <summary>The drawings on the cockpit's screens.</summary>
    public static class Pages
    {
        public static readonly Color32 Green = new Color32(90, 255, 120, 255), White = new Color32(235, 240, 240, 255), Blue = new Color32(90, 215, 255, 255), Yellow = new Color32(255, 214, 70, 255),
            Red = new Color32(255, 60, 45, 255), Dark = new Color32(3, 7, 10, 255), Grey = new Color32(120, 140, 145, 255);
        private static readonly Color32 Body = new Color32(10, 34, 40, 255), DimGreen = new Color32(40, 130, 65, 255);

        /// <summary>Half of the jet seen from above: across, along (metres from the nose).</summary>
        private static readonly float[] Half = { 0, 0, .14f, .6f, .33f, 1.4f, .50f, 2.4f, .62f, 3.4f, .66f, 4.45f, 2.12f, 6.34f, 2.12f, 6.90f, .72f, 6.50f, .72f, 5.60f, 4.26f, 11.13f, 4.26f, 11.85f, .92f, 11.45f, .92f, 12.05f, .60f, 12.4f, .56f, 13.65f, 0, 13.65f };
        /// <summary>Centre of each place: across, along; the order of Weapons.Pylons.</summary>
        private static readonly float[] Spot = { 0, 8.5f, -.62f, 6.75f, .62f, 6.75f, -.60f, 10.3f, .60f, 10.3f, -2f, 9.45f, 2f, 9.45f, -3.1f, 10.5f, 3.1f, 10.5f, -4.31f, 11.15f, 4.31f, 11.15f };

        private const float K = 56f, MidX = 465f, Top = 92f;
        private static Vector2 At(float across, float along) => new Vector2(MidX + across * K, Top + along * K);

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
            // the shape: body, wings and foreplanes, then the outline over it
            Vector2 M(Vector2 p) => new Vector2(2f * MidX - p.x, p.y);
            void Both(Vector2 a, Vector2 b, Vector2 c, Vector2 e) { d.Quad(a, b, c, e, Body); d.Quad(M(a), M(b), M(c), M(e), Body); }
            for (int i = 0; i < 10; i += 2) Both(At(0f, Half[i + 1]), At(Half[i], Half[i + 1]), At(Half[i + 2], Half[i + 3]), At(0f, Half[i + 3]));
            Both(At(0f, 4.45f), At(.72f, 4.45f), At(.80f, 12.05f), At(0f, 12.05f)); Both(At(0f, 12.05f), At(.80f, 12.05f), At(.56f, 13.65f), At(0f, 13.65f));
            Both(At(.66f, 4.45f), At(2.12f, 6.34f), At(2.12f, 6.90f), At(.72f, 6.50f)); Both(At(.72f, 5.60f), At(4.26f, 11.13f), At(4.26f, 11.85f), At(.72f, 11.45f));
            for (int i = 0; i + 3 < Half.Length; i += 2)
            {
                if (i == 16) continue; // under the foreplane
                Vector2 a = At(Half[i], Half[i + 1]), b = At(Half[i + 2], Half[i + 3]); d.Line(a, b, Blue, 5f); d.Line(M(a), M(b), Blue, 5f);
            }
            foreach (float x in new[] { -4.31f, 4.31f }) d.Line(At(x, 10.1f), At(x, 12.5f), Blue, 6f); // rails at the wing tips
            Vector2 c0 = At(0, 2.45f), c1 = At(.30f, 3.0f), c2 = At(.36f, 5.0f), c3 = At(-.36f, 5.0f), c4 = At(-.30f, 3.0f);
            d.Line(c0, c1, Blue, 3f); d.Line(c1, c2, Blue, 3f); d.Line(c2, c3, Blue, 3f); d.Line(c3, c4, Blue, 3f); d.Line(c4, c0, Blue, 3f);
            d.Line(At(0, 11.2f), At(0, 14.3f), Blue, 7f);
            var gun = v.Rounds == 0 ? Red : v.GunSelected ? Green : White; // the muzzle beside the intake
            d.Line(At(-.86f, 4.75f), At(-.86f, 5.9f), gun, v.GunSelected ? 9f : 5f);

            for (int i = 0; i < 11; i++) Hanging(d, Spot[i * 2], Spot[i * 2 + 1], i, v.At[i]);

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
            if (!v.HasJammer) return;
            float full = Math.Max(0f, Math.Min(1f, v.JamCharge)); var jam = v.Jamming ? Green : full < .25f ? Yellow : White; y = 1166f;
            d.Text(50f, y, v.Jamming ? "JAMMING" : "JAMMER", 34f, jam, -1); d.Box(230f, y - 11f, 780f, y + 11f, jam, 3f); d.Fill(235f, y - 6f, 235f + 540f * full, y + 6f, jam); d.Text(880f, y, $"{full * 100f:0}", 34f, jam, 1);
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
            float row = index == 0 ? 200f : index <= 2 ? 270f : index <= 4 ? 860f : index <= 6 ? 380f : index <= 8 ? 450f : 520f;
            if (index == 0) { x = 906f; where = 1; }
            string name = s.Label.Length > 11 ? s.Label.Substring(0, 11) : s.Label;
            d.Text(x, row, name, 30f, col, where);
            float len2 = name.Length * 18f; Vector2 from = new Vector2(where < 0 ? x + len2 + 8f : x - len2 - 8f, row);
            if (index >= 5) d.Line(from, new Vector2(p.x, t - 6f), new Color32(70, 90, 95, 255), 2.5f);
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
            for (int i = 0; i < rows.Count && i < 15; i++)
            {
                float y = 124f + i * 73f; var col = rows[i].level == 2 ? Red : rows[i].level == 1 ? Yellow : Green;
                d.Text(50f, y, rows[i].name, 40f, White, -1); d.Text(880f, y, rows[i].value, 44f, col, 1); d.Fill(50f, y + 36f, 880f, y + 38f, new Color32(40, 60, 64, 255));
            }
        }

        /// <summary>Height of the camera picture at the top of the middle screen. The game draws it 360 x 240, so it fits the width whole.</summary>
        public const float CameraHeight = 620f;

        /// <summary>Middle screen, 930 x 1200: the whole camera picture at the top, and under it the words that the game writes over the picture.</summary>
        public static void Camera(Sheet d, CameraView v, bool picture)
        {
            d.Clear(); d.Fill(0f, picture ? CameraHeight : 0f, 930f, 1200f, Dark); d.Fill(0f, CameraHeight, 930f, CameraHeight + 4f, DimGreen);
            if (!picture) d.Text(465f, CameraHeight / 2f, "CAMERA OFF", 50f, DimGreen);
            if (v.Landing) { d.Text(465f, 900f, "LANDING CAMERA", 60f, Green); return; }
            if (!v.HasTarget) { d.Text(465f, 900f, "NO TARGET", 60f, DimGreen); return; }

            Fitted(d, 36f, v.Pilot.Length > 0 ? 672f : 692f, v.Name, 56f, 730f, v.Side);
            if (v.Pilot.Length > 0) Fitted(d, 36f, 728f, v.Pilot, 38f, 730f, v.Side);
            // where the camera looks: up is the jet's nose
            var c = new Vector2(850f, 694f); d.Arc(c, 48f, 0f, 360f, DimGreen, 4f); d.Fill(c.x - 3f, c.y - 58f, c.x + 3f, c.y - 42f, Green);
            Vector2 tip = Sheet.On(c, 42f, v.Bearing); d.Line(c, tip, Green, 6f); d.Tri(tip, Sheet.On(c, 25f, v.Bearing - 28f), Sheet.On(c, 25f, v.Bearing + 28f), Green);

            Cell(d, 0, 0, "RANGE", v.Range); Cell(d, 1, 0, "HEADING", v.Heading);
            Cell(d, 0, 1, "ALTITUDE", v.Altitude); Cell(d, 1, 1, "REL ALT", v.Higher);
            Cell(d, 0, 2, "SPEED", v.Speed); Cell(d, 1, 2, "CLOSING", v.Closing);
            Cell(d, 0, 3, "GRID", v.Grid); Cell(d, 1, 3, "CAMERA", v.Zoom.Length > 0 ? v.Mode + " " + v.Zoom : v.Mode);
        }

        private static void Cell(Sheet d, int column, int row, string name, string value)
        {
            float x = 36f + column * 444f, y = 822f + row * 102f; d.Fill(x, y - 48f, x + 414f, y - 46f, new Color32(40, 60, 64, 255));
            d.Text(x, y, name, 32f, Grey, -1); float room = 414f - name.Length * 19.2f - 14f, size = Math.Min(54f, room / (Math.Max(1, value.Length) * .6f)); d.Text(x + 414f, y, value, size, White, 1);
        }

        /// <summary>Text that gets smaller, and then shorter, rather than run out of its place.</summary>
        private static void Fitted(Sheet d, float x, float y, string s, float size, float room, Color32 col)
        {
            size = Math.Max(size * .6f, Math.Min(size, room / (Math.Max(1, s.Length) * .6f))); int most = (int)(room / (size * .6f));
            d.Text(x, y, s.Length > most ? s.Substring(0, most) : s, size, col, -1);
        }

        /// <summary>Right screen, page 2, a round display: who looks at the jet with radar, and missiles on the way. Up is straight ahead.</summary>
        public static void Threats(Sheet d, List<Threat> radars, List<Threat> missiles, bool blink)
        {
            d.Clear(); Tabs(d, 1, "MAP", "THREATS"); var c = new Vector2(465f, 500f);
            foreach (float r in new[] { 400f, 267f, 134f }) d.Arc(c, r, 0f, 360f, DimGreen, 4f);
            for (int a = 0; a < 360; a += 30) d.Line(Sheet.On(c, a % 90 == 0 ? 352f : 372f, a), Sheet.On(c, 400f, a), Green, 5f);
            Own(d, c);
            foreach (var t in radars)
            {
                var p = Sheet.On(c, 115f + 245f * Math.Min(1f, t.Far), t.Bearing); var col = t.Locked ? Yellow : Green;
                d.Text(p.x, p.y, t.Label, 56f, col); if (t.Locked) d.Box(p.x - 56f, p.y - 42f, p.x + 56f, p.y + 42f, col, 6f);
            }
            foreach (var t in missiles)
            {
                d.Line(Sheet.On(c, 50f, t.Bearing), Sheet.On(c, 392f, t.Bearing), Red, blink ? 18f : 9f); d.Arc(c, 400f, t.Bearing - 17f, t.Bearing + 17f, Red, 14f);
                var p = Sheet.On(c, 115f + 245f * Math.Min(1f, t.Far), t.Bearing); d.Fill(p.x - 34f, p.y - 38f, p.x + 34f, p.y + 38f, Dark); d.Box(p.x - 34f, p.y - 38f, p.x + 34f, p.y + 38f, Red, 6f); d.Text(p.x, p.y, "M", 56f, Red);
            }
            List(d, radars, missiles, blink);
        }

        private static void Own(Sheet d, Vector2 c)
        {
            Vector2 n = new Vector2(c.x, c.y - 36f), l = new Vector2(c.x - 27f, c.y + 30f), m = new Vector2(c.x, c.y + 14f), q = new Vector2(c.x + 27f, c.y + 30f);
            d.Line(n, q, Green, 5f); d.Line(q, m, Green, 5f); d.Line(m, l, Green, 5f); d.Line(l, n, Green, 5f);
        }

        /// <summary>The three nearest dangers in words, under the map or the round display.</summary>
        private static void List(Sheet d, List<Threat> radars, List<Threat> missiles, bool blink)
        {
            d.Fill(0f, MapSize, 930f, 1200f, Dark); d.Fill(0f, MapSize, 930f, MapSize + 4f, DimGreen);
            int row = 0;
            void Row(Threat t, string what, Color32 col)
            {
                if (row > 2) return;
                float y = MapSize + 54f + row++ * 76f, b = (t.Bearing % 360f + 360f) % 360f;
                d.Text(30f, y, what, 46f, col, -1); d.Text(560f, y, $"{b:000}", 46f, col, 1); d.Text(900f, y, $"{t.Metres / 1000f:0.0} KM", 46f, col, 1);
            }
            foreach (var t in missiles) Row(t, "MISSILE", blink ? Red : White);
            foreach (var t in radars) if (t.Locked) Row(t, "LOCK " + t.Label, Yellow);
            foreach (var t in radars) if (!t.Locked) Row(t, "RADAR " + t.Label, Green);
            if (row == 0) d.Text(465f, MapSize + 130f, "NO THREATS", 50f, DimGreen);
        }

        /// <summary>The map is a square across the whole width; the rest of the screen is the list.</summary>
        public const float MapSize = 930f;

        /// <summary>Right screen, page 1: drawn over the game's radar map, which turns with the jet, so up is straight ahead.</summary>
        public static void MapThreats(Sheet d, List<Threat> radars, List<Threat> missiles, bool blink)
        {
            d.Clear(); Vector2 c = new Vector2(MapSize / 2f, MapSize / 2f); const float half = MapSize / 2f - 64f;
            Vector2 On(Threat t, out bool outside)
            {
                float k = Math.Max(Math.Abs(t.Across), Math.Abs(t.Ahead)) * MapSize / 2f / half; outside = k > 1f; if (k < 1f) k = 1f;
                return new Vector2(c.x + t.Across / k * MapSize / 2f, c.y - t.Ahead / k * MapSize / 2f);
            }
            foreach (var t in radars)
            {
                var p = On(t, out bool outside); var col = t.Locked ? Yellow : Green; float w = 18f + t.Label.Length * 14f;
                if (t.Locked) d.Line(c, p, col, 4f);
                d.Fill(p.x - w, p.y - 26f, p.x + w, p.y + 26f, Dark); d.Box(p.x - w, p.y - 26f, p.x + w, p.y + 26f, col, outside ? 2f : 5f); d.Text(p.x, p.y, t.Label, 42f, col);
            }
            foreach (var t in missiles)
            {
                var p = On(t, out _); d.Line(c, p, Red, blink ? 14f : 7f);
                d.Fill(p.x - 30f, p.y - 32f, p.x + 30f, p.y + 32f, Dark); d.Box(p.x - 30f, p.y - 32f, p.x + 30f, p.y + 32f, Red, 6f); d.Text(p.x, p.y, "M", 50f, Red);
            }
            Tabs(d, 0, "MAP", "THREATS"); List(d, radars, missiles, blink);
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

        /// <summary>The four lines of the keypad under the glass sight, 520 x 480. The last one has the state of the jet on the left and the mission's clock on the right.</summary>
        public static void Lines(Sheet d, string a, string b, string c, string last, Color32 lastColour, string clock)
        {
            d.Clear(); d.Text(18f, 60f, a, 60f, Green, -1); d.Text(18f, 180f, b, 60f, Green, -1); d.Text(18f, 300f, c, 60f, Green, -1); d.Text(18f, 420f, last, 60f, lastColour, -1); d.Text(502f, 420f, clock, 60f, Green, 1);
        }
    }
}
