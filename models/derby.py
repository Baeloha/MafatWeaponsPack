"""Derby-LR, a scaled-up missile after the I-Derby ER. Runs inside Blender.
Axes: X right, Y forward, Z up, metres. Origin = middle of the missile. Our own shape, from public photos.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import lm50 as kit
from lm50 import basis, box, loft, ring

LENGTH, R = 5.0, 0.115
TIP, END = 2.5, -2.5
CONE = 1.72                                  # where the radome starts

COLOURS = {  # name: (colour, metallic, roughness)
    'DB_body': ((0.30, 0.42, 0.53), 0.0, 0.42), 'DB_radome': ((0.74, 0.72, 0.65), 0.0, 0.35),
    'DB_fin': ((0.24, 0.34, 0.44), 0.0, 0.48), 'DB_steel': ((0.30, 0.30, 0.31), 0.9, 0.35),
    'DB_yellow': ((0.70, 0.44, 0.02), 0.0, 0.5), 'DB_brown': ((0.20, 0.10, 0.04), 0.0, 0.5),
    'DB_black': ((0.025, 0.026, 0.028), 0.0, 0.5),
}
kit.COLOURS.update(COLOURS)


def ogive(y):
    t = (y - CONE) / (TIP - CONE)
    return R * (1 - t ** 1.75) ** 0.92


# name: middle of the root, reach from the skin, root chord, tip chord, how far the tip's middle lies behind the root's, thickness
FINS = {
    'front': (1.10, 0.300, 0.40, 0.17, 0.115, 0.022),   # the four that steer
    'strake': (0.66, 0.075, 0.24, 0.13, 0.055, 0.012),  # small fixed ones behind them
    'tail': (-2.10, 0.335, 0.62, 0.30, 0.160, 0.024),
}


def fin(name, angle, material, parent):
    y, reach, root, tip, back, thick = FINS[name]
    out, fwd = Vector((math.cos(angle), 0, math.sin(angle))), Vector((0, 1, 0))

    def at(x, chord, centre, t):
        h, b = chord / 2, chord * 0.14
        return [(x, centre + a, z) for a, z in ((h, 0), (h - b, t / 2), (b - h, t / 2), (-h, 0), (b - h, -t / 2), (h - b, -t / 2))]
    o = loft(name, [at(0, root, 0, thick), at(reach, tip, -back, thick * 0.45)], material, parent, 20)
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = basis(out, fwd, out.cross(fwd))
    o.location = out * (R - 0.006) + fwd * y


def band(y, width, material, parent, proud=0.0012):
    loft('band', [ring(v, R + proud, 48) for v in (y - width / 2, y + width / 2)], material, parent, caps=False)


def build_missile():
    root = bpy.data.objects.new('Derby-LR', None)
    bpy.context.collection.objects.link(root)
    loft('body', [ring(y, r, 48) for y, r in ((END, 0.100), (END + 0.05, 0.110), (END + 0.10, R), (CONE, R))], 'DB_body', root)
    ys = [CONE + (TIP - CONE) * k for k in (0, 0.08, 0.17, 0.27, 0.38, 0.5, 0.62, 0.73, 0.83, 0.91, 0.965, 0.992)]
    loft('radome', [ring(y, ogive(y), 48) for y in ys], 'DB_radome', root, 40)
    loft('tip', [ring(TIP - 0.030, ogive(TIP - 0.030) + 0.0012, 24), ring(TIP, 0.004, 24)], 'DB_steel', root)
    band(CONE - 0.012, 0.024, 'DB_steel', root)
    for y in (1.36, 0.84, 0.46, -0.18, -1.70):
        band(y, 0.008, 'DB_black', root, 0.0008)
    band(0.30, 0.05, 'DB_yellow', root)       # warhead
    band(-0.32, 0.05, 'DB_brown', root)       # first motor stage
    band(-0.42, 0.05, 'DB_brown', root)       # second one
    for i in range(4):
        a = math.radians(45 + 90 * i)
        for name in FINS:
            fin(name, a, 'DB_fin', root)
        out = Vector((math.cos(a), 0, math.sin(a)))
        hub = box('hub', (0.022, 0.13, 0.050), out * (R + 0.003) + Vector((0, FINS['front'][0], 0)), 'DB_steel', root, 0.008)
        hub.rotation_euler = (0, -a, 0)
    box('duct', (0.034, 1.95, 0.022), (0, -0.66, -R - 0.003), 'DB_body', root, 0.008)  # cable duct
    for y in (-0.75, 0.05, 1.45):             # hangers for the launch rail
        box('hanger', (0.050, 0.075, 0.030), (0, y, R + 0.008), 'DB_steel', root, 0.006)
    loft('nozzle', [ring(END - 0.035, 0.082, 32), ring(END + 0.01, 0.074, 32)], 'DB_steel', root)
    loft('nozzle_hole', [ring(END - 0.037, 0.068, 32), ring(END - 0.030, 0.068, 32)], 'DB_black', root)
    return root
