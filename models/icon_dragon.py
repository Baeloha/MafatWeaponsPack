"""Weapon icons for the Dragon, 512x256 like the game's: white lines on black.
usage: python icon_dragon.py OUTDIR   (needs Pillow). Original drawings, same proportions as dragon.py.
A = the loaded pallet from the side, front left. B = the drop: parachute, pallet and missiles."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

S, W = 8, 2.0  # oversampling, line width


class Pad:
    def __init__(self):
        self.im = Image.new('L', (512 * S, 256 * S), 0)
        self.d = ImageDraw.Draw(self.im)

    def line(self, pts, w=W, fill=None, closed=False):
        p = [(x * S, y * S) for x, y in pts]
        if fill is not None:
            self.d.polygon(p, fill=fill)
        if closed:
            p = p + p[:2]
        self.d.line(p, fill=255, width=round(w * S), joint='curve')

    def save(self, dest):
        im = self.im.resize((512, 256), Image.LANCZOS)
        Image.merge('RGBA', (im, im, im, Image.new('L', im.size, 255))).save(dest)


def missile(pad, at, k, turn=0.0, wing=False, w=W):
    """Side view, nose left. k = pixels per metre, turn in degrees (positive = nose down)."""
    c, s = math.cos(math.radians(-turn)), math.sin(math.radians(-turn))

    def go(pts):
        return [(at[0] + (-y * k) * c - (-z * k) * s, at[1] + (-y * k) * s + (-z * k) * c) for y, z in pts]
    for z in (1, -1):
        pad.line(go([(-1.58, z * 0.16), (-1.76, z * 0.33), (-1.98, z * 0.33), (-1.95, z * 0.16)]), w, 0)
    # nose with the raked window, hump ahead of the wings, belly rising into the intake
    pad.line(go([(2.0, 0.04), (1.50, 0.14), (1.10, 0.195), (0.76, 0.222), (0.30, 0.232), (0.24, 0.17), (-1.94, 0.175), (-2.0, 0.16),
                 (-2.0, -0.16), (-1.94, -0.175), (-1.06, -0.175), (-1.02, -0.05), (-0.86, -0.09), (-0.66, -0.175), (1.10, -0.172), (1.45, -0.158), (1.77, -0.118)]), w, 0, True)
    pad.line(go([(1.93, 0.02), (1.70, -0.08), (1.76, -0.115)]), w * 0.8)
    pad.line(go([(0.76, 0.222), (0.76, -0.175)]), w)
    if wing:
        pad.line(go([(0.24, 0.19), (0.06, 0.19), (-0.45, 0.80), (-0.31, 0.80)]), w, 0, True)
    else:
        pad.line(go([(0.22, 0.215), (-0.90, 0.215)]), w)


def pallet():
    pad, k = Pad(), 82.0
    X, Y = 252, 122

    def go(pts):
        return [(X - y * k, Y - z * k) for y, z in pts]
    for z in (0.38, -0.38):
        missile(pad, (X, Y - z * k), k)
    for y in (2.07, 0.72, -0.72, -2.15):
        pad.line(go([(y - 0.035, -0.86), (y - 0.035, 0.82), (y + 0.035, 0.82), (y + 0.035, -0.86)]), 1.6, 0, True)
    pad.line(go([(2.12, 0.86), (-2.20, 0.86), (-2.20, 0.78), (2.12, 0.78)]), 1.6, 0, True)
    pad.line(go([(2.12, 0.03), (-2.20, 0.03), (-2.20, -0.03), (2.12, -0.03)]), 1.6, 0, True)
    pad.line(go([(-2.24, 0.34), (-2.46, 0.30), (-2.46, -0.30), (-2.24, -0.34)]), W, 0, True)
    pad.line(go([(2.18, -0.86), (-2.26, -0.86), (-2.26, -0.94), (2.18, -0.94)]), W, 255, True)
    for y in (1.7, 0.6, -0.6, -1.75):
        pad.line(go([(y + 0.12, -0.96), (y + 0.12, -1.02), (y - 0.12, -1.02), (y - 0.12, -0.96)]), W, 255, True)
    return pad


def drop():
    pad = Pad()
    # parachute on the right, pallet hanging nose-down below it, missiles leaving to the left
    cx, cy, r = 396, 92, 84
    dome = [(cx + r * math.cos(a), cy - r * 0.86 * math.sin(a)) for a in (math.pi * i / 40 for i in range(41))]
    hem = [(cx + r * (1 - i / 3), cy) for i in range(7)]
    for x, y in hem:
        pad.line([(x, y), (cx, 158)], 1.4)
    scallops = []
    for (a, _), (b, _) in zip(hem[::-1], hem[::-1][1:]):
        scallops += [(a + (b - a) * t / 8, cy - 7 * math.sin(math.pi * t / 8)) for t in range(9)]
    pad.line(dome + scallops, W, 0, True)
    for q in (-0.62, 0.0, 0.62):
        pad.line([(cx + q * r * math.cos(a), cy - r * 0.86 * math.sin(a)) for a in (math.pi / 2 * i / 12 for i in range(1, 13))] if q else [(cx, cy - 7), (cx, cy - r * 0.86)], 1.4)
    w, h = 44, 82
    x0, y0 = cx - w / 2, 170
    for x in (x0, x0 + w):
        pad.line([(cx, 158), (x, y0)], 1.4)
    pad.line([(x0, y0), (x0 + w, y0), (x0 + w, y0 + h), (x0, y0 + h)], W, 0, True)
    for x in (x0 + w / 3, x0 + 2 * w / 3):
        pad.line([(x, y0), (x, y0 + h)], 1.4)
    for y in (y0 + h / 3, y0 + 2 * h / 3):
        pad.line([(x0, y), (x0 + w, y)], 1.4)
    pad.line([(x0, y0), (x0 + w, y0), (x0 + w, y0 + 7), (x0, y0 + 7)], W, 255, True)
    missile(pad, (300, 196), 25, 52, False, 1.6)
    missile(pad, (206, 190), 32, 12, True, 1.8)
    missile(pad, (100, 104), 42, -14, True, 2.0)
    return pad


out = Path(sys.argv[1])
pallet().save(out / 'Dragon_A.png')
drop().save(out / 'Dragon_B.png')
