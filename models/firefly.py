"""Firefly illumination missile, its 2-round rack, and the flare under its parachute. Runs inside Blender.
Axes: X right, Y forward, Z up, metres. Every part is built in the missile's own coordinates.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import lm50 as kit
from lm50 import box, loft, panel, ring

R = 0.076                       # body radius
TAIL, SPLIT, TIP = -0.80, 0.30, 0.82
RACK_X, RACK_Z = 0.165, -0.265
CANOPY_R, CANOPY_Z, GORES = 2.3, 5.2, 16

COLOURS = {  # name: (colour, metallic, roughness)
    'FF_body': ((0.42, 0.43, 0.41), 0.0, 0.5), 'FF_nose': ((0.50, 0.50, 0.47), 0.0, 0.45),
    'FF_white': ((0.80, 0.80, 0.76), 0.0, 0.5), 'FF_dark': ((0.035, 0.037, 0.04), 0.0, 0.5),
    'FF_fin': ((0.12, 0.13, 0.125), 0.0, 0.5), 'FF_metal': ((0.34, 0.34, 0.35), 0.9, 0.35),
    'FF_rack': ((0.16, 0.17, 0.165), 0.1, 0.55), 'FF_ember': ((1.0, 0.86, 0.55), 0.0, 0.4),
    'FF_cloth': ((0.62, 0.60, 0.53), 0.0, 0.9), 'FF_orange': ((0.75, 0.22, 0.03), 0.0, 0.8),
}
kit.COLOURS.update(COLOURS)


def empty(name):
    o = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(o)
    return o


def build_body():
    root = empty('Body')
    loft('tube', [ring(y, r, 48) for y, r in ((TAIL, 0.052), (-0.77, 0.066), (-0.70, R), (SPLIT - 0.004, R))], 'FF_body', root)
    loft('nozzle', [ring(TAIL - 0.028, 0.040), ring(TAIL + 0.01, 0.046)], 'FF_metal', root)
    loft('nozzle_hole', [ring(TAIL - 0.029, 0.031), ring(TAIL - 0.027, 0.031)], 'FF_dark', root)
    for y in (-0.44, 0.02):
        loft('seam', [ring(y, R + 0.0008, 48), ring(y + 0.006, R + 0.0008, 48)], 'FF_dark', root, caps=False)
    loft('band', [ring(y, R + 0.0012, 48) for y in (0.16, 0.225)], 'FF_white', root, caps=False)
    for kind, y, span, chord, material in (('tail', -0.62, 0.115, 0.16, 'FF_fin'), ('canard', 0.09, 0.055, 0.07, 'FF_fin')):
        for i in range(4):
            a = math.radians(45 + 90 * i)
            out, fwd = Vector((math.cos(a), 0, math.sin(a))), Vector((0, 1, 0))
            fin = panel(kind, span, chord, 0.009, material, root, 0.62, 0.45)
            fin.rotation_mode = 'QUATERNION'
            fin.rotation_quaternion = kit.basis(out, fwd, out.cross(fwd))
            fin.location = out * (R - 0.004) + fwd * y
    return root


NOSE = ((SPLIT, R), (0.60, R), (0.68, 0.0735), (0.74, 0.066), (0.785, 0.053), (0.81, 0.034), (TIP, 0.012))


def build_nose(side):
    """Half of the nose shell. side -1 = left, 1 = right."""
    root = empty('NoseLeft' if side < 0 else 'NoseRight')
    n = 24

    def arc(y, r, inner):
        k = r - 0.005 if inner else r
        return [(side * max(k, 0.002) * math.sin(math.pi * i / n) + side * 0.0006, y, max(k, 0.002) * math.cos(math.pi * i / n)) for i in range(n + 1)]

    rows = [arc(y, r, False) + arc(y, r, True)[::-1] for y, r in NOSE]
    loft('half', rows, 'FF_nose', root)
    loft('nose_band', [[(x * 1.012, y, z * 1.012) for x, _, z in arc(y, R, False)] + [(x, y, z) for x, _, z in arc(y, R, False)][::-1] for y in (0.36, 0.385)], 'FF_white', root)
    return root


def build_canister():
    """Hangs upright: the flare burns at its lower end."""
    root = empty('Canister')

    def level(z, r, n=32):
        return [(x, y, z) for x, _, y in ((p[0], 0, p[2]) for p in ring(0, r, n))]
    loft('case', [level(z, r) for z, r in ((-0.20, 0.060), (-0.19, 0.063), (0.22, 0.063), (0.25, 0.045))], 'FF_metal', root)
    loft('lip', [level(z, 0.066) for z in (-0.205, -0.16)], 'FF_dark', root)
    loft('ember', [level(z, r) for z, r in ((-0.27, 0.012), (-0.25, 0.038), (-0.205, 0.052))], 'FF_ember', root)
    loft('ring', [level(z, 0.022, 16) for z in (0.25, 0.30)], 'FF_dark', root)
    return root


def build_canopy():
    """Origin at the canister, so that it opens from there."""
    root = empty('Canopy')
    n = GORES * 4

    def level(k, inner):
        """k = 0 at the vent, 1 at the hem; the cloth bulges between the lines."""
        a = math.radians(6 + 80 * k)
        out = []
        for i in range(n):
            t = 2 * math.pi * i / n
            bulge = 1 - 0.055 * k * abs(math.cos(GORES * t / 2))
            r = (CANOPY_R - (0.02 if inner else 0)) * math.sin(a) * bulge
            out.append((r * math.cos(t), r * math.sin(t), CANOPY_Z + (CANOPY_R * 0.72 - (0.02 if inner else 0)) * math.cos(a)))
        return out

    ks = [i / 10 for i in range(11)]
    for a, b, material in ((0, 8, 'FF_cloth'), (8, 9, 'FF_orange'), (9, 10, 'FF_cloth')):
        part = ks[a:b + 1]
        rows = [level(k, False) for k in part] + [level(k, True) for k in reversed(part)]
        loft('cloth', rows + [rows[0]], material, root, 50, caps=False)
    hem = level(1, False)
    for g in range(GORES):
        top, low = Vector(hem[(4 * g + 0) % n]), Vector((0, 0, 0.29))
        side = (top - low).cross(Vector((0, 0, 1))).normalized() * 0.006
        up = side.cross((top - low).normalized())
        loft('line', [[tuple(p + side), tuple(p - side * 0.5 + up), tuple(p - side * 0.5 - up)] for p in (low, top)], 'FF_dark', root, 0)
    return root


def build_rack():
    """Origin = the aircraft's pylon point."""
    root = empty('Rack')
    prof = [(-0.05, 0.0), (0.05, 0.0), (0.07, -0.05), (0.07, -0.12), (-0.07, -0.12), (-0.07, -0.05)]
    loft('beam', [[(x * k, y, z) for x, z in prof] for y, k in ((-0.62, 0.4), (-0.52, 1), (0.50, 1), (0.64, 0.3))], 'FF_rack', root, 30)
    for y in (-0.34, 0.30):
        box('arm', (2 * RACK_X + 0.05, 0.09, 0.045), (0, y, -0.120), 'FF_rack', root, 0.012)
    for s in (-1, 1):
        box('rail', (0.045, 0.98, 0.038), (s * RACK_X, -0.04, -0.155), 'FF_dark', root, 0.008)
        for y in (-0.36, 0.20):
            box('shoe', (0.030, 0.07, 0.022), (s * RACK_X, y, RACK_Z + R + 0.004), 'FF_metal', root, 0.004)
        box('stop', (0.052, 0.05, 0.05), (s * RACK_X, -0.52, -0.158), 'FF_metal', root, 0.008)
    return root


def socket(side):
    return Vector((side * RACK_X, 0, RACK_Z))


def build_missile():
    """Body with the nose closed."""
    root = empty('Stowed')
    for part in (build_body(), build_nose(-1), build_nose(1)):
        part.parent = root
    return root
