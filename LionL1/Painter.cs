using System;
using System.Collections.Generic;
using UnityEngine;

namespace LionL1
{
    /// <summary>
    /// Collects lines, shapes and text as triangles, in the picture's own pixels (0,0 is the top left corner). No Unity engine calls in
    /// here, so the screens can be drawn and checked outside the game.
    /// </summary>
    public sealed class Sheet
    {
        // the letter picture: 16 columns of 32 x 64 pixel cells from character 32 on, and a full white patch in the last cell
        public const int Atlas = 512, CellW = 32, CellH = 64; public const float LetterSize = 48f, Advance = 28.8f, Baseline = 32f;
        public readonly List<Vector3> P = new List<Vector3>(4096); public readonly List<Vector2> T = new List<Vector2>(4096); public readonly List<Color32> C = new List<Color32>(4096); public readonly List<int> I = new List<int>(8192);
        private static readonly Vector2 solid = new Vector2(496f / Atlas, 1f - 480f / Atlas);

        public void Clear() { P.Clear(); T.Clear(); C.Clear(); I.Clear(); }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
        {
            int n = P.Count;
            P.Add(a); P.Add(b); P.Add(c); P.Add(d);
            for (int i = 0; i < 4; i++) { T.Add(solid); C.Add(col); }
            I.Add(n); I.Add(n + 1); I.Add(n + 2); I.Add(n); I.Add(n + 2); I.Add(n + 3);
        }

        public void Tri(Vector2 a, Vector2 b, Vector2 c, Color32 col) => Quad(a, b, c, c, col);
        public void Fill(float x0, float y0, float x1, float y1, Color32 col) => Quad(new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1), col);

        public void Box(float x0, float y0, float x1, float y1, Color32 col, float w)
        {
            Fill(x0, y0, x1, y0 + w, col); Fill(x0, y1 - w, x1, y1, col); Fill(x0, y0 + w, x0 + w, y1 - w, col); Fill(x1 - w, y0 + w, x1, y1 - w, col);
        }

        public void Line(Vector2 a, Vector2 b, Color32 col, float w)
        {
            float dx = b.x - a.x, dy = b.y - a.y, l = (float)Math.Sqrt(dx * dx + dy * dy);
            if (l < .01f) return;
            var o = new Vector2(-dy / l * w * .5f, dx / l * w * .5f);
            Quad(new Vector2(a.x + o.x, a.y + o.y), new Vector2(b.x + o.x, b.y + o.y), new Vector2(b.x - o.x, b.y - o.y), new Vector2(a.x - o.x, a.y - o.y), col);
        }

        /// <summary>A ring part between two angles in degrees, clockwise from straight up.</summary>
        public void Arc(Vector2 c, float r, float from, float to, Color32 col, float w)
        {
            int n = Math.Max(2, (int)(Math.Abs(to - from) / 9f)); var last = On(c, r, from);
            for (int i = 1; i <= n; i++) { var p = On(c, r, from + (to - from) * i / n); Line(last, p, col, w); last = p; }
        }

        public void Disc(Vector2 c, float r, Color32 col)
        {
            for (int i = 0; i < 12; i++) Tri(c, On(c, r, i * 30f), On(c, r, i * 30f + 30f), col);
        }

        public static Vector2 On(Vector2 c, float r, float deg)
        {
            double a = deg * Math.PI / 180.0;
            return new Vector2(c.x + r * (float)Math.Sin(a), c.y - r * (float)Math.Cos(a));
        }

        /// <summary>One line of text. where: -1 starts at x, 0 is centred on x, 1 ends at x. y is the middle of the capitals.</summary>
        public void Text(float x, float y, string s, float size, Color32 col, int where = 0)
        {
            float k = size / LetterSize, step = Advance * k, w = CellW * k, h = CellH * k;
            x -= where == 0 ? s.Length * step / 2f : where > 0 ? s.Length * step : 0f;
            x -= (w - step) / 2f;
            foreach (char raw in s)
            {
                int ch = raw < 32 || raw > 126 ? '?' - 32 : raw - 32;
                if (ch != 0)
                {
                    float u = ch % 16 * CellW / (float)Atlas, v = 1f - ch / 16 * CellH / (float)Atlas, du = CellW / (float)Atlas, dv = CellH / (float)Atlas; int n = P.Count;
                    P.Add(new Vector2(x, y - h / 2f)); P.Add(new Vector2(x + w, y - h / 2f)); P.Add(new Vector2(x + w, y + h / 2f)); P.Add(new Vector2(x, y + h / 2f));
                    T.Add(new Vector2(u, v)); T.Add(new Vector2(u + du, v)); T.Add(new Vector2(u + du, v - dv)); T.Add(new Vector2(u, v - dv));
                    for (int i = 0; i < 4; i++) C.Add(col);
                    I.Add(n); I.Add(n + 1); I.Add(n + 2); I.Add(n); I.Add(n + 2); I.Add(n + 3);
                }
                x += step;
            }
        }
    }

    /// <summary>One small screen in the cockpit: a picture that is drawn again when something changes.</summary>
    internal sealed class Painter
    {
        private static Material? material;
        private readonly RenderTexture target; private readonly Mesh mesh; private readonly float w, h;
        private readonly List<Color32> linear = new List<Color32>();
        public readonly Sheet Sheet = new Sheet();

        /// <param name="w">width of the drawing in its own pixels</param>
        /// <param name="scale">real pixels per drawing pixel</param>
        public Painter(string name, Renderer screen, float w, float h, float scale)
        {
            this.w = w; this.h = h;
            target = new RenderTexture((int)(w * scale), (int)(h * scale), 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "lion_" + name, useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 4, antiAliasing = 4 };
            target.Create();
            mesh = new Mesh { name = "lion_" + name }; mesh.MarkDynamic();
            var m = screen.material; // this jet's own copy
            m.SetTexture("_EmissionMap", target); m.SetColor("_EmissionColor", Color.white * 1.6f); m.EnableKeyword("_EMISSION");
        }

        /// <param name="under">a picture that fills the screen behind the drawing, for example a piece of the game's own cockpit picture</param>
        /// <param name="piece">the piece of it, from 0 to 1, with 0,0 at the bottom left</param>
        /// <param name="same">only the picture behind changed: the drawing is the one of the last time</param>
        public void Paint(Color back, Texture? under = null, Rect piece = default, bool same = false)
        {
            if (material == null) material = new Material(Canvas.GetDefaultCanvasMaterial()) { name = "lion_letters", mainTexture = Assets.Texture("letters.png"), hideFlags = HideFlags.DontUnloadUnusedAsset };
            if (!same)
            {
                mesh.Clear();
                linear.Clear();
                foreach (var c in Sheet.C) { Color l = ((Color)c).linear; l.a = c.a / 255f; linear.Add(l); }
                mesh.SetVertices(Sheet.P); mesh.SetUVs(0, Sheet.T); mesh.SetColors(linear); mesh.SetTriangles(Sheet.I, 0);
            }
            var before = RenderTexture.active;
            if (under != null) Graphics.Blit(under, target, piece.size, piece.position);
            RenderTexture.active = target;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, w, h, 0f);
            if (under == null) GL.Clear(false, true, back);
            if (material.SetPass(0)) Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
            GL.PopMatrix();
            RenderTexture.active = before;
        }

        public void Release() { target.Release(); UnityEngine.Object.Destroy(target); UnityEngine.Object.Destroy(mesh); }
    }
}
