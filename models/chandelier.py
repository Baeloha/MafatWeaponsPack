"""Chandelier illumination bomb: tail with four folding fins, and a shell that splits lengthwise. Runs inside Blender.
Axes: X right, Y forward, Z up, metres. Origin = middle of the bomb. Our own shape, no game parts.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import firefly
import lm50 as kit
from firefly import empty
from lm50 import box, loft, ring

R = 0.150                       # body radius
TAIL, SPLIT, TIP = -1.15, -0.62, 1.15
HINGE_R, HINGE_Y = 0.086, -0.95  # fins turn about a line along the body
SPAN, CHORD, THICK = 0.135, 0.25, 0.010
FOLDED = math.radians(97)        # from straight out to wrapped around the tail
LUG = 0.036                      # top of the hooks above the body

COLOURS = {  # the Firefly's greys and white bands
    'CH_body': firefly.COLOURS['FF_body'], 'CH_nose': firefly.COLOURS['FF_nose'], 'CH_white': firefly.COLOURS['FF_white'],
    'CH_dark': firefly.COLOURS['FF_dark'], 'CH_fin': firefly.COLOURS['FF_fin'], 'CH_metal': firefly.COLOURS['FF_metal'],
}
kit.COLOURS.update(COLOURS)


def build_tail():
    root = empty('Tail')
    loft('cone', [ring(y, r, 48) for y, r in ((TAIL, 0.066), (TAIL + 0.03, 0.078), (-0.82, 0.080), (-0.76, 0.098), (-0.70, 0.132), (-0.655, R), (SPLIT - 0.003, R))], 'CH_body', root, 28)
    loft('end', [ring(TAIL - 0.004, 0.044), ring(TAIL + 0.004, 0.044)], 'CH_dark', root)
    loft('band', [ring(y, R + 0.0012, 48) for y in (-0.652, -0.630)], 'CH_white', root, caps=False)
    loft('bulkhead', [ring(y, 0.118) for y in (SPLIT - 0.004, SPLIT + 0.012)], 'CH_metal', root)
    for i in range(4):  # hinge blocks
        a = math.radians(45 + 90 * i)
        loft('hinge', [ring(y, 0.010, 12, (HINGE_R * math.cos(a), HINGE_R * math.sin(a))) for y in (HINGE_Y - CHORD / 2, HINGE_Y + CHORD / 2)], 'CH_metal', root)
    return root


SHELL = ((SPLIT, R), (0.62, R), (0.76, 0.1465), (0.88, 0.134), (0.98, 0.113), (1.06, 0.084), (1.12, 0.050), (1.143, 0.027), (TIP, 0.010))


def build_shell(side):
    """Half of the shell with the nose. side -1 = left, 1 = right."""
    root = empty('ShellLeft' if side < 0 else 'ShellRight')
    n = 24

    def arc(y, r, wall):
        k = max(r - wall, 0.002)
        return [(side * (k * math.sin(math.pi * i / n) + 0.0008), y, k * math.cos(math.pi * i / n)) for i in range(n + 1)]

    def part(name, rows, material):
        loft(name, [arc(y, r, 0) + arc(y, r, 0.007)[::-1] for y, r in rows], material, root)
    part('side', [p for p in SHELL if p[0] <= 0.62], 'CH_body')
    part('nose', [p for p in SHELL if p[0] >= 0.62], 'CH_nose')

    def band(name, a, b, material, r=R):
        rows = []
        for y in (a, b):
            out = [(x + side * 0.0012 * math.sin(math.pi * i / n), y, z * (1 + 0.0012 / r)) for i, (x, _, z) in enumerate(arc(y, r, 0))]
            rows.append(out + [(x, y, z) for x, _, z in arc(y, r, 0.001)][::-1])
        loft(name, rows, material, root)
    band('wide', 0.44, 0.52, 'CH_white')
    band('thin', 0.555, 0.575, 'CH_white')
    for y in (-0.22, 0.17):
        band('seam', y, y + 0.007, 'CH_dark')
    for y in (-0.45, 0.02, 0.36):  # latches where the halves meet, below
        box('latch', (0.010, 0.045, 0.006), (side * 0.0065, y, -R - 0.0005), 'CH_metal', root, 0.002)
    if side > 0:  # hooks for the pylon, 14 inches apart
        for y in (-0.178, 0.178):
            box('foot', (0.034, 0.060, 0.008), (0, y, R + 0.002), 'CH_metal', root, 0.003)
            box('hook', (0.012, 0.030, 0.034), (0, y, R + 0.019), 'CH_metal', root, 0.004)
    return root


def build_fin():
    """Origin on the hinge line; points along +X, chord along Y."""
    root = empty('Fin')
    t, c = THICK / 2, CHORD / 2
    outline = [(0, -c), (SPAN, -c), (SPAN, c * 0.30), (0, c)]
    loft('plate', [[(x, y, z) for x, y in outline] for z in (-t, t)], 'CH_fin', root, 20)
    return root


def fin_at(i, folded):
    """Place of fin i on the bomb. The mod uses the same rule (ChandelierVisual)."""
    a = math.radians(45 + 90 * i)
    m = Matrix.Rotation(-(a + (FOLDED if folded else 0)), 4, 'Y')  # turns X towards Z
    m.translation = Vector((HINGE_R * math.cos(a), HINGE_Y, HINGE_R * math.sin(a)))
    return m


def build_bomb(folded=True):
    root = empty('Closed')
    for part in (build_tail(), build_shell(-1), build_shell(1)):
        part.parent = root
    for i in range(4):
        fin = build_fin()
        fin.parent = root
        fin.matrix_local = fin_at(i, folded)
    return root
