"""Popeye-HE and Popeye-BB, after the short Popeye ("Lite"). Runs inside Blender.
Axes: X right, Y forward, Z up, metres. Origin = middle of the missile. Our own shape, from public photos.
HE: big gold glass dome, yellow bands. BB: slim steel nose with a small dark window, darker, black bands, clipped wings.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import lm50 as kit
from lm50 import basis, box, loft, ring

LENGTH = 4.24
R = 0.31                                    # body radius: thicker than the real 0.267, the user wants it chunky
TIP, END, BACK = 2.12, -2.00, -2.12         # nose, end of the body, end of the data link dome
WING_Y, TAIL_Y = -0.62, -1.76               # middle of the root chord
KINDS = ('HE', 'BB')
SPAN = {'HE': 1.62, 'BB': 1.44}             # main wings, tip to tip

COLOURS = {  # name: (colour, metallic, roughness)
    'PE_body': ((0.36, 0.40, 0.44), 0.0, 0.45), 'PE_dark_body': ((0.20, 0.22, 0.235), 0.0, 0.5),
    'PE_fin': ((0.30, 0.335, 0.37), 0.0, 0.5), 'PE_steel': ((0.30, 0.30, 0.31), 0.9, 0.35),
    'PE_yellow': ((0.70, 0.44, 0.02), 0.0, 0.5), 'PE_black': ((0.025, 0.026, 0.028), 0.0, 0.5),
    'PE_gold': ((0.42, 0.33, 0.10), 0.75, 0.10), 'PE_lens': ((0.008, 0.012, 0.022), 0.3, 0.06),
    'PE_link': ((0.55, 0.55, 0.52), 0.0, 0.5),
}
kit.COLOURS.update(COLOURS)

# Outline from the end of the body to where the glass starts: (y, radius)
REAR = ((END, 0.268), (-1.93, 0.288), (-1.80, 0.296), (-1.30, 0.299), (-1.18, R), (0.62, R))
NOSE = {
    'HE': ((0.62, R), (1.00, 0.309), (1.25, 0.303), (1.45, 0.292), (1.62, 0.275), (1.76, 0.253), (1.86, 0.231)),
    'BB': ((0.62, R), (0.90, 0.307), (1.15, 0.295), (1.38, 0.271), (1.58, 0.235), (1.76, 0.186), (1.88, 0.143), (1.96, 0.108)),
}


def empty(name):
    o = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(o)
    return o


def radius(kind, y):
    rows = REAR + NOSE[kind][1:]
    for (a, ra), (b, rb) in zip(rows, rows[1:]):
        if a <= y <= b:
            return ra + (rb - ra) * (y - a) / (b - a)
    return rows[-1][1]


def fin(name, angle, y, r0, reach, root, tip, back, thick, material, parent):
    """Flat fin with sharp edges. root, tip = chords; back = how far the middle of the tip lies behind the root's."""
    out, fwd = Vector((math.cos(angle), 0, math.sin(angle))), Vector((0, 1, 0))

    def at(x, chord, centre, t):
        h, b = chord / 2, chord * 0.14
        return [(x, centre + a, z) for a, z in ((h, 0), (h - b, t / 2), (b - h, t / 2), (-h, 0), (b - h, -t / 2), (h - b, -t / 2))]
    o = loft(name, [at(0, root, 0, thick), at(reach, tip, -back, thick * 0.45)], material, parent, 20)
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = basis(out, fwd, out.cross(fwd))
    o.location = out * r0 + fwd * y
    return o


def band(kind, y, width, material, parent, proud=0.0015):
    ys = (y - width / 2, y + width / 2)
    loft('band', [ring(v, radius(kind, v) + proud, 48) for v in ys], material, parent, caps=False)


def build_missile(kind):
    he = kind == 'HE'
    skin = 'PE_body' if he else 'PE_dark_body'
    root = empty('Popeye-' + kind)
    loft('body', [ring(y, r, 48) for y, r in REAR], skin, root)
    loft('nose', [ring(y, r, 48) for y, r in NOSE[kind]], skin if he else 'PE_steel', root)
    y0, r0 = NOSE[kind][-1]
    deep = TIP - y0
    loft('glass_ring', [ring(y0 - 0.022, radius(kind, y0 - 0.022) + 0.002, 48), ring(y0 + 0.004, r0 + 0.001, 48)], 'PE_steel' if he else 'PE_black', root)
    steps = [math.pi / 2 * i / 8 for i in range(8)]
    loft('glass', [ring(y0 + deep * math.sin(a), max(r0 * 0.985 * math.cos(a), 0.004), 48) for a in steps + [math.radians(88)]], 'PE_gold' if he else 'PE_lens', root, 60)

    # joints and markings
    for y in (1.22, 0.62, -0.18, -1.30):
        band(kind, y, 0.012, 'PE_steel' if he else 'PE_black', root, 0.001)
    if he:
        band(kind, 0.50, 0.065, 'PE_yellow', root)
        band(kind, -0.98, 0.045, 'PE_yellow', root)
    else:
        for y in (0.52, 0.40):
            band(kind, y, 0.055, 'PE_black', root)
        band(kind, 0.46, 0.055, 'PE_yellow', root)
        band(kind, -0.98, 0.045, 'PE_black', root)

    reach = SPAN[kind] / 2 - R + 0.01
    for i in range(4):
        a = math.radians(45 + 90 * i)
        fin('wing', a, WING_Y, R - 0.01, reach, 1.02, 0.30 if he else 0.42, 0.13, 0.036, 'PE_fin' if he else skin, root)
        fin('tail', a, TAIL_Y, 0.285, 0.32, 0.42, 0.22, 0.085, 0.029, 'PE_fin' if he else skin, root)
    for a in (0, math.pi):  # small fixed fins beside the nose
        fin('front', a, 1.10, radius(kind, 1.10) - 0.014, 0.17, 0.40, 0.13, 0.13, 0.016, 'PE_fin' if he else skin, root)
        side = math.cos(a)
        box('duct', (0.056, 1.95, 0.090), (side * (R + 0.004), -0.62, 0), skin, root, 0.018)  # cable duct
    for y in (-0.38, 0.38):  # hooks, 30 inches apart
        box('foot', (0.075, 0.13, 0.012), (0, y, R + 0.001), 'PE_steel', root, 0.004)
        box('hook', (0.024, 0.055, 0.050), (0, y, R + 0.025), 'PE_steel', root, 0.007)
    box('hatch', (0.17, 0.24, 0.010), (0, -0.02, R - 0.003), 'PE_steel', root, 0.003)

    # end: motor nozzle above, data link dome below
    loft('nozzle', [ring(END - 0.045, 0.108, 32, (0, 0.120)), ring(END + 0.01, 0.094, 32, (0, 0.120))], 'PE_steel', root)
    loft('nozzle_hole', [ring(END - 0.047, 0.090, 32, (0, 0.120)), ring(END - 0.040, 0.090, 32, (0, 0.120))], 'PE_black', root)
    deep = END - BACK
    loft('link', [ring(END + 0.01, 0.115, 32, (0, -0.13))] + [ring(END - deep * math.sin(a), max(0.115 * math.cos(a), 0.003), 32, (0, -0.13)) for a in (0, 0.35, 0.7, 1.05, 1.35, 1.54)], 'PE_link', root, 60)
    return root
