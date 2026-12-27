"""MPB-1000 and MPB-1000G: a 1-ton guided bomb, plain and with a folding wing kit. Runs inside Blender.
Axes: X right, Y forward, Z up, metres. Origin: the middle of the bomb body, on its axis. No real markings.
The wing kit hangs under the body, so the lugs on top stay free for the pylon. The wings fold back about Z."""
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import lm50 as kit
from lm50 import basis, box, loft, ring

R = 0.272                                     # body, a fifth thicker than a real 1-ton bomb
W = R / 0.229                                 # the nose and tail kits grow with it
FRONT, TAIL, END = 1.10, -1.02, -1.92
WING_HINGE = Vector((0.125, 0.36, -0.303))    # right wing; the left one is its mirror image
SEAMS = {1.28: 0.1700 * W, 1.60: 0.1555 * W}   # seams on the long nose
WING_SPAN, WING_CHORD, WING_SWEEP = 1.36, 0.205, 14.0

COLOURS = {  # name: (colour, metallic, roughness)
    'MP_olive': ((0.085, 0.105, 0.045), 0.0, 0.6), 'MP_yellow': ((0.72, 0.46, 0.02), 0.0, 0.5),
    'MP_grey': ((0.33, 0.345, 0.355), 0.0, 0.5), 'MP_wing': ((0.27, 0.285, 0.295), 0.0, 0.5),
    'MP_dark': ((0.03, 0.032, 0.035), 0.0, 0.5), 'MP_lens': ((0.010, 0.016, 0.030), 0.3, 0.05),
    'MP_metal': ((0.32, 0.32, 0.33), 0.9, 0.35), 'MP_strap': ((0.16, 0.17, 0.175), 0.4, 0.45),
}
kit.COLOURS.update(COLOURS)


def empty(name):
    o = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(o)
    return o


def radius(y):
    """The bomb's skin: long pointed front, straight middle, narrowing tail."""
    if y > 0.30:
        k = (y - 0.30) / (FRONT - 0.30)
        return R - 0.078 * k ** 2.6
    if y < -0.42:
        k = (-0.42 - y) / (-0.42 - TAIL)
        return R - 0.050 * k ** 2.0
    return R


def fins(name, y, root_r, span, chord, tip, sweep, thick, parent, turn=45):
    """Four fins in an X. chord and tip = lengths at the root and the tip, sweep = how far back the tip's front edge lies."""
    fwd = Vector((0, 1, 0))
    for q in range(4):
        a = math.radians(turn + 90 * q)
        out = Vector((math.cos(a), 0, math.sin(a)))

        def at(x, front, rear, t):
            e = min(0.05, (front - rear) * 0.3)
            return [(x, p, z) for p, z in ((front, 0), (front - e, t / 2), (rear + e, t / 2), (rear, 0), (rear + e, -t / 2), (front - e, -t / 2))]
        o = loft(name, [at(root_r - 0.02, 0, -chord, thick), at(root_r + span, -sweep, -sweep - tip, thick * 0.6)], 'MP_wing', parent, 20)
        o.rotation_mode = 'QUATERNION'
        o.rotation_quaternion = basis(out, fwd, out.cross(fwd))
        o.location = (0, y, 0)


def lettering(text, side, y, size, root):
    """Painted name along the round body, readable from outside on both sides."""
    curve = bpy.data.curves.new('text', 'FONT')
    curve.body, curve.size, curve.resolution_u, curve.align_x, curve.align_y = text, size, 3, 'CENTER', 'CENTER'
    o = bpy.data.objects.new('text', curve)
    bpy.context.collection.objects.link(o)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(o)
    bpy.data.objects.remove(o)
    bm = bmesh.new()
    bm.from_mesh(me)
    for i in range(-5, 6):
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, i * 0.0125, 0), plane_no=(0, 1, 0))
    for v in bm.verts:
        z = v.co.y + 0.03
        v.co = Vector((side * (math.sqrt(R * R - z * z) + 0.0015), y + side * v.co.x, z))
    bm.normal_update()
    if sum(f.normal.x * side * f.calc_area() for f in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new('name')
    bm.to_mesh(me)
    bm.free()
    me.materials.append(kit.mat('MP_yellow'))
    o = bpy.data.objects.new('name', me)
    bpy.context.collection.objects.link(o)
    o.parent = root


def build_body(glide, carried=False, lugs=True):
    """Everything but the wings. carried = the tail fins are pushed in, so that the bomb fits a square of 0.57 m."""
    root = empty('MPB1000G' if glide else 'MPB1000')
    n = 26
    ys = [FRONT + (TAIL - FRONT) * i / n for i in range(n + 1)]
    loft('body', [ring(y, radius(y), 56) for y in ys], 'MP_olive', root, 40)
    loft('band', [ring(y, radius(y) + 0.0015, 56) for y in (0.86, 0.89, 0.92)], 'MP_yellow', root, 40, caps=False)
    for y in (0.381, -0.381) if lugs else ():                  # lugs, 30 inches apart as on the real bombs
        box('lug_base', (0.07, 0.11, 0.02), (0, y, R + 0.004), 'MP_metal', root, 0.006)
        box('lug', (0.022, 0.065, 0.055), (0, y, R + 0.032), 'MP_metal', root, 0.010)
    for side in (1, -1):
        lettering('MPB-1000G' if glide else 'MPB-1000', side, -0.02, 0.17, root)

    # nose kit
    f = radius(FRONT)
    if glide:                                  # long nose with four fixed fins and a big window
        loft('nose', [ring(y, r * W, 56) for y, r in ((FRONT + 0.015, (f - 0.012) / W), (FRONT + 0.012, (f + 0.010) / W), (FRONT + 0.03, (f + 0.014) / W), (1.52, 0.158), (1.66, 0.150), (1.735, 0.138))], 'MP_grey', root, 30)
        loft('collar', [ring(y, r * W, 56) for y, r in ((1.728, 0.134), (1.732, 0.134), (1.765, 0.128), (1.775, 0.118))], 'MP_dark', root, 30)
        kit.ball('window', 0.116 * W, (0, 1.775, 0), 'MP_lens', root, (1, 0.95, 1))
        fins('nosefin', 1.55, 0.158 * W, 0.160, 0.30, 0.13, 0.15, 0.018, root)
        for y in SEAMS:
            loft('seam', [ring(y, SEAMS[y], 56), ring(y + 0.006, SEAMS[y], 56)], 'MP_dark', root, 40, caps=False)
    else:                                      # short nose with a small camera
        loft('nose', [ring(y, r * W, 56) for y, r in ((FRONT + 0.015, (f - 0.012) / W), (FRONT + 0.012, (f + 0.006) / W), (FRONT + 0.03, (f + 0.009) / W), (1.30, 0.128), (1.42, 0.096), (1.445, 0.090))], 'MP_grey', root, 30)
        loft('collar', [ring(y, r * W, 56) for y, r in ((1.438, 0.086), (1.442, 0.086), (1.465, 0.082), (1.472, 0.074))], 'MP_dark', root, 30)
        kit.ball('window', 0.072 * W, (0, 1.472, 0), 'MP_lens', root, (1, 0.85, 1))

    # tail kit: a sleeve over the bomb's tail and four big fins
    t = radius(TAIL)
    loft('sleeve', [ring(y, r * W, 56) for y, r in ((-0.86, (radius(-0.86) - 0.004) / W), (-0.862, (radius(-0.86) + 0.012) / W), (-0.90, 0.214), (-1.10, 0.205), (END + 0.10, 0.165), (END, 0.150))], 'MP_grey', root, 30)
    loft('tail_plate', [ring(END + 0.004, 0.125 * W, 40), ring(END - 0.004, 0.125 * W, 40)], 'MP_dark', root)
    loft('seam', [ring(-1.30, 0.1960 * W, 56), ring(-1.306, 0.1958 * W, 56)], 'MP_dark', root, 40, caps=False)
    fins('tailfin', -1.36, 0.17 * W, 0.195 if carried else 0.28, 0.50, 0.34 if carried else 0.27, 0.17 if carried else 0.25, 0.024, root)
    fwd = Vector((0, 1, 0))
    for q in range(4):                         # bulges over the fin hinges
        a = math.radians(45 + 90 * q)
        out = Vector((math.cos(a), 0, math.sin(a)))
        b = kit.ball('bulge', 0.032, out * 0.176 * W + Vector((0, -1.66, 0)), 'MP_grey', root, (0.8, 2.6, 0.9))
        b.rotation_mode = 'QUATERNION'
        b.rotation_quaternion = basis(out, fwd, out.cross(fwd))

    if glide:                                  # wing kit: a slim pack held by two straps
        def row(y, w, top, low):
            c = min(0.03, w * 0.4)
            half = [(0, top), (w, top), (w + 0.012, top - 0.02), (w + 0.012, low + c), (w - c, low), (0, low)]
            return [(x, y, z) for x, z in half + [(-x, z) for x, z in half[1:-1]][::-1]]
        loft('pack', [row(0.66, 0.06, -0.230, -0.262), row(0.58, 0.140, -0.20, -0.290), row(0.46, 0.215, -0.14, -0.292), row(-0.62, 0.215, -0.14, -0.292), row(-0.80, 0.11, -0.18, -0.268)], 'MP_grey', root, 25)
        for y in (0.49, -0.56):
            loft('strap', [ring(y + d, radius(y) + e, 56) for d, e in ((0.028, 0.0), (0.026, 0.007), (-0.026, 0.007), (-0.028, 0.0))], 'MP_strap', root, 25, caps=False)
        for x in (-1, 1):
            loft('pivot', [[(x * WING_HINGE.x + 0.058 * math.cos(b), WING_HINGE.y + 0.058 * math.sin(b), z) for b in [2 * math.pi * i / 28 for i in range(28)]] for z in (-0.285, -0.315)], 'MP_metal', root, 30)
    return root


def build_wing(side):
    """Right wing (side 1) or left one, open. The origin is the hinge."""
    root = empty('WingRight' if side > 0 else 'WingLeft')
    prof = [(0.5, 0), (0.30, 0.42), (0.0, 0.5), (-0.5, 0.06), (-0.5, -0.06), (0.0, -0.30), (0.30, -0.30)]
    turn = Matrix.Rotation(-side * math.radians(WING_SWEEP), 3, 'Z')
    cut = math.tan(math.radians(WING_SWEEP))

    def at(x, k, c=0.0):
        return [tuple(turn @ Vector((side * (x + c * p * WING_CHORD * k), p * WING_CHORD * k, t * 0.018 * k))) for p, t in prof]
    loft('wing', [at(-0.06, 0.70), at(0.05, 1.0), at(WING_SPAN - 0.03, 0.72, -cut), at(WING_SPAN, 0.66, -cut)], 'MP_wing', root, 25)
    return root


def fold(wing, side, k):
    """k = 0 folded back along the body, 1 = open. Folded, the wings lie side by side."""
    wing.location = (side * WING_HINGE.x, WING_HINGE.y, WING_HINGE.z)
    wing.rotation_euler = (0, 0, -side * math.radians(90 - WING_SWEEP) * (1 - k))


def build(glide, k=0.0, carried=None, lugs=True):
    """k = how far the wings are open. Fins are pushed in while carried."""
    root = build_body(glide, k == 0 if carried is None else carried, lugs)
    if glide:
        for side in (-1, 1):
            w = build_wing(side)
            w.parent = root
            fold(w, side, k)
    return root


PITCH_X, PITCH_Z = 0.58, 0.60                 # distance between bombs side by side, and between the two layers
STACK = [(x * PITCH_X / 2, z * PITCH_Z / 2) for z in (1, -1) for x in (-1, 1)]   # four bombs in one bay section
