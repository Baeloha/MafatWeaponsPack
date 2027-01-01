"""Draws one weapon's markings and panel lines on the unrolled skin.
Along the picture: Y from back to nose. Up the picture: the angle around the body, 0 = right side, 90 = top, 180 = left side; the seam is at the bottom.
Two pictures: ink (colour + alpha) and relief (red = lines and screws, green = dirt around them, blue = where paint chips most)."""
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageChops
F = Path(__file__).resolve().parent.parent / 'fonts'
WHITE, BLACK, YELLOW, RED, ORANGE = (214, 212, 200), (22, 23, 25), (222, 170, 40), (170, 32, 24), (214, 98, 28)


class Atlas:
    def __init__(s, y0, y1, r, ppm=1100, flat=None):
        """flat = a height in metres instead of a radius: for fins (x = span, y = chord, centre in the middle)."""
        s.y0, s.y1, s.r, s.ppm, s.flat = y0, y1, r, ppm, flat
        s.w, s.h = int((y1 - y0) * ppm), int((flat or 2 * math.pi * r) * ppm)
        s.ink = Image.new('RGBA', (s.w, s.h), (0, 0, 0, 0))
        s.line, s.dirt, s.chip = (Image.new('L', (s.w, s.h), 0) for _ in range(3))

    def xy(s, y, d):
        v = d / s.flat + 0.5 if s.flat else ((d + 90) % 360) / 360
        return (y - s.y0) * s.ppm, s.h * (1 - v)

    def deg(s, metres): return metres if s.flat else math.degrees(metres / s.r)

    def put(s, im, y, d, turn=0):
        if not s.flat and 92 < d % 360 < 268: turn += 180
        if turn: im = im.rotate(turn, expand=True, resample=Image.BICUBIC)
        x, v = s.xy(y, d)
        s.ink.alpha_composite(im, (max(0, int(x - im.width / 2)), max(0, int(v - im.height / 2))))

    def text(s, t, y, d, size, col=WHITE, font='small', turn=0, gap=0.25, track=0):
        f = ImageFont.truetype(str(F / f'{font}.ttf'), max(6, int(size * s.ppm * 1.38)))
        rows = t.split('\n'); step = int(size * s.ppm * (1 + gap))
        w = max(int(f.getlength(q)) + track * len(q) for q in rows) + 8
        m = Image.new('L', (w, step * len(rows) + step), 0); g = ImageDraw.Draw(m)
        for i, q in enumerate(rows): g.text((w / 2, step * (i + 1)), q, 255, f, 'mm')
        im = Image.new('RGBA', m.size, (*col, 0)); im.putalpha(m); im = im.crop(m.getbbox()); s.put(im, y, d, turn)

    def both(s, t, y, d, *a, **k):
        """The same on both sides."""
        s.text(t, y, d, *a, **k); s.text(t, y, 180 - d, *a, **k)

    def shape(s, draw, size, y, d, turn=0):
        """draw(ImageDraw, pixels) on a square, four times too big, then shrunk."""
        n = max(8, int(size * s.ppm)); im = Image.new('RGBA', (n * 4, n * 4), (0, 0, 0, 0)); draw(ImageDraw.Draw(im), n * 4)
        s.put(im.resize((n, n), Image.LANCZOS), y, d, turn)

    def arrow(s, y, d, size, col=WHITE, turn=0):
        """Points to the nose on the right side with turn 0; turn 90 = up."""
        if not s.flat and 92 < d % 360 < 268: turn += 180 if turn in (0, 180) else 0
        s.shape(lambda g, n: g.polygon([(0, .40 * n), (.55 * n, .40 * n), (.55 * n, .18 * n), (n - 1, .5 * n), (.55 * n, .82 * n), (.55 * n, .60 * n), (0, .60 * n)], fill=(*col, 255)), size, y, d, turn)

    def caution(s, y, d, size, col=YELLOW):
        def q(g, n):
            g.polygon([(.5 * n, .04 * n), (.98 * n, .92 * n), (.02 * n, .92 * n)], fill=(*BLACK, 255)); g.polygon([(.5 * n, .15 * n), (.89 * n, .865 * n), (.11 * n, .865 * n)], fill=(*col, 255))
            g.polygon([(.455 * n, .38 * n), (.545 * n, .38 * n), (.525 * n, .66 * n), (.475 * n, .66 * n)], fill=(*BLACK, 255)); g.ellipse([.455 * n, .71 * n, .545 * n, .80 * n], fill=(*BLACK, 255))
        s.shape(q, size, y, d)

    def hazard(s, y, d, size, t='1.1'):
        """Orange explosives diamond."""
        def q(g, n):
            g.polygon([(.5 * n, 0), (n, .5 * n), (.5 * n, n), (0, .5 * n)], fill=(*ORANGE, 255)); g.line([(.5 * n, .07 * n), (.93 * n, .5 * n), (.5 * n, .93 * n), (.07 * n, .5 * n), (.5 * n, .07 * n)], fill=(*BLACK, 255), width=int(.022 * n))
            g.text((.5 * n, .47 * n), t, (*BLACK, 255), ImageFont.truetype(str(F / 'small.ttf'), int(.36 * n)), 'mm'); g.text((.5 * n, .74 * n), 'D', (*BLACK, 255), ImageFont.truetype(str(F / 'small.ttf'), int(.18 * n)), 'mm')
        s.shape(q, size, y, d)

    def centre(s, y, d, size, col=WHITE):
        """Centre of gravity: a quartered circle."""
        def q(g, n):
            g.ellipse([.04 * n, .04 * n, .96 * n, .96 * n], outline=(*col, 255), width=int(.07 * n)); g.pieslice([.08 * n, .08 * n, .92 * n, .92 * n], 0, 90, fill=(*col, 255)); g.pieslice([.08 * n, .08 * n, .92 * n, .92 * n], 180, 270, fill=(*col, 255))
        s.shape(q, size, y, d)

    def block(s, y0, y1, d0, d1, col, a=255):
        (x0, v0), (x1, v1) = s.xy(y0, d1), s.xy(y1, d0); ImageDraw.Draw(s.ink).rectangle([x0, v0, x1, v1], fill=(*col, a))

    def frame(s, y0, y1, d0, d1, col, w=0.003):
        (x0, v0), (x1, v1) = s.xy(y0, d1), s.xy(y1, d0); ImageDraw.Draw(s.ink).rounded_rectangle([x0, v0, x1, v1], radius=int(.01 * s.ppm), outline=(*col, 255), width=max(1, int(w * s.ppm)))

    def stripes(s, y0, y1, d0, d1, pitch=0.03):
        """Black and yellow warning stripes."""
        (x0, v0), (x1, v1) = s.xy(y0, d1), s.xy(y1, d0); w, h = int(x1 - x0), int(v1 - v0); X, Y = np.meshgrid(np.arange(w), np.arange(h)); k = ((X + Y) / (pitch * s.ppm)) % 1 < .5
        a = np.zeros((h, w, 4), np.uint8); a[..., 3] = 255; a[k, :3] = YELLOW; a[~k, :3] = BLACK; s.ink.alpha_composite(Image.fromarray(a), (int(x0), int(v0)))

    def _mark(s, f, soft, strength):
        f(ImageDraw.Draw(s.line), 255)
        m = Image.new('L', s.line.size, 0); f(ImageDraw.Draw(m), 255); m = m.filter(ImageFilter.GaussianBlur(soft * s.ppm)); s.dirt = ImageChops.add(s.dirt, m.point(lambda v: min(255, int(v * strength))))

    def seam(s, y, w=0.0035, d0=None, d1=None, dirt=3.0):
        """Joint around the body, or a part of it."""
        x = (y - s.y0) * s.ppm; p = max(2, int(w * s.ppm)); v0, v1 = (0, s.h) if d0 is None else (s.xy(y, d1)[1], s.xy(y, d0)[1])
        s._mark(lambda g, c: g.line([(x, v0), (x, v1)], fill=c, width=p), .012, dirt)

    def run(s, y0, y1, d, w=0.003):
        (x0, v), (x1, _) = s.xy(y0, d), s.xy(y1, d); p = max(2, int(w * s.ppm)); s._mark(lambda g, c: g.line([(x0, v), (x1, v)], fill=c, width=p), .010, 2.5)

    def screw(s, y, d, r=0.005):
        x, v = s.xy(y, d); q = r * s.ppm
        def f(g, c): g.ellipse([x - q, v - q, x + q, v + q], outline=c, width=max(1, int(q * .38))); g.line([(x - q * .6, v - q * .3), (x + q * .6, v + q * .3)], fill=c, width=max(1, int(q * .3)))
        s._mark(f, .006, 1.6); ImageDraw.Draw(s.chip).ellipse([x - 2.2 * q, v - 2.2 * q, x + 2.2 * q, v + 2.2 * q], fill=170)

    def screws(s, y, n, off=0, r=0.005):
        for i in range(n): s.screw(y, off + 360 * i / n, r)

    def panel(s, y0, y1, d0, d1, r=0.0045, every=0.07, screws=True):
        """Service hatch with screws."""
        (x0, v0), (x1, v1) = s.xy(y0, d1), s.xy(y1, d0); p = max(2, int(.003 * s.ppm)); q = int(.012 * s.ppm)
        s._mark(lambda g, c: g.rounded_rectangle([x0, v0, x1, v1], radius=q, outline=c, width=p), .010, 2.6)
        ImageDraw.Draw(s.chip).rounded_rectangle([x0 - q, v0 - q, x1 + q, v1 + q], radius=q, outline=230, width=q * 2)
        if not screws: return
        e, k = 2.9 * r, s.deg(2.9 * r); nx = max(1, round((y1 - y0 - 2 * e) / every)); nv = max(1, round(((d1 - d0) - 2 * k) / s.deg(every)))
        for i in range(nx + 1):
            for d in (d0 + k, d1 - k): s.screw(y0 + e + (y1 - y0 - 2 * e) * i / nx, d, r)
        for i in range(1, nv):
            for y in (y0 + e, y1 - e): s.screw(y, d0 + k + (d1 - d0 - 2 * k) * i / nv, r)

    def soot(s, y0, y1, k=0.8):
        """Burnt look, strongest at y0, gone at y1."""
        Y = s.y0 + (np.arange(s.w) + .5) / s.ppm; a = np.clip((y1 - Y) / (y1 - y0), 0, 1) ** 1.6 * 255 * k; a = Image.fromarray(np.tile(a.astype(np.uint8), (s.h, 1))); s.dirt = ImageChops.add(s.dirt, a)

    def rough(s, y0, y1, d0=-90, d1=270, k=150):
        """Handled a lot here: more chips."""
        (x0, v0), (x1, v1) = s.xy(y0, d1 - .01), s.xy(y1, d0); m = Image.new('L', s.chip.size, 0); ImageDraw.Draw(m).rectangle([x0, min(v0, v1), x1, max(v0, v1)], fill=k); s.chip = ImageChops.lighter(s.chip, m.filter(ImageFilter.GaussianBlur(.02 * s.ppm)))

    def save(s, path):
        a = np.asarray(s.ink).copy(); s.ink_path, s.rel_path = f'{path}_ink.png', f'{path}_rel.png'
        Image.fromarray(a).save(s.ink_path, compress_level=1); Image.merge('RGB', (s.line, s.dirt, s.chip.filter(ImageFilter.GaussianBlur(.006 * s.ppm)))).save(s.rel_path, compress_level=1); return s
