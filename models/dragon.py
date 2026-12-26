"""Dragon: a cargo pallet with six cruise missiles, its parachute and the missile. Runs inside Blender.
Axes: X right, Y forward, Z up, metres. Origins: the middle of the missile, the middle of the pallet's six cells.
The missile is our own model, shaped after public photos of a real cruise missile, without markings. The noses point forward in the plane, so the pallet leaves
tail first, hangs from its tail end with the noses down, and the missiles slide out of the open front.
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import lm50 as kit
from lm50 import basis, box, loft, ring

TIP, END = 2.0, -2.0                         # missile
BODY_R, SEAM, HUMP, INTAKE = 0.175, 0.76, 0.30, -1.06
BED = 0.158                                  # flat top under the folded wings
WING_HINGE = Vector((0.086, 0.165, 0.176))   # right wing; the left one is its mirror image
WING_SPAN, WING_CHORD, WING_SWEEP = 1.14, 0.168, 24.0
CELL_X, CELL_Z = 0.76, 0.76                  # distance between missiles in the pallet
FRONT, REAR = 2.12, -2.20                    # ends of the pallet's frame
SOCKETS = [Vector((x * CELL_X, 0, z * CELL_Z / 2)) for z in (1, -1) for x in (-1, 0, 1)]
FLOOR = -1.02                                # underside of the platform: stands on the plane's floor
CANOPY_R, CANOPY_UP, GORES = 6.5, 15.0, 20   # up = behind the pallet, along -Y

COLOURS = {  # name: (colour, metallic, roughness)
    'DR_body': ((0.56, 0.57, 0.58), 0.0, 0.45), 'DR_belly': ((0.36, 0.38, 0.39), 0.0, 0.5),
    'DR_stripe': ((0.27, 0.28, 0.29), 0.0, 0.5), 'DR_mark': ((0.05, 0.055, 0.065), 0.0, 0.5),
    'DR_wing': ((0.50, 0.51, 0.52), 0.0, 0.45), 'DR_dark': ((0.03, 0.032, 0.035), 0.0, 0.5),
    'DR_window': ((0.010, 0.016, 0.030), 0.3, 0.06), 'DR_yellow': ((0.70, 0.44, 0.02), 0.0, 0.5),
    'DR_metal': ((0.32, 0.32, 0.33), 0.9, 0.35), 'DR_frame': ((0.16, 0.18, 0.13), 0.1, 0.6),
    'DR_deck': ((0.40, 0.41, 0.42), 0.8, 0.45), 'DR_panel': ((0.21, 0.235, 0.165), 0.0, 0.65),
    'DR_cloth': ((0.30, 0.33, 0.22), 0.0, 0.9), 'DR_orange': ((0.75, 0.22, 0.03), 0.0, 0.8),
    'DR_strap': ((0.50, 0.44, 0.30), 0.0, 0.9),
}
kit.COLOURS.update(COLOURS)


def empty(name):
    o = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(o)
    return o


STEPS = 8                                     # points on each quarter-piece of a section


def forebody():
    """Rows along the front body: corners T (top middle), U (upper edge), L (lower edge), B (belly middle), and how flat-sided it is.
    From the photos: a round body that turns flat-sided towards the nose, and a hump on top that ends where the wings start."""
    top, up, low = Vector((0, TIP, 0.040)), Vector((0.122, 1.925, 0.026)), Vector((0.094, 1.800, -0.082))
    n = (up - top).cross(low - top)            # the window's half: the belly corner lies in the same plane
    belly = Vector((0, top.y - n.z * (-0.118 - top.z) / n.y, -0.118))
    return [
        (top, up, low, belly, 1.0),
        (Vector((0, 1.50, 0.138)), Vector((0.152, 1.49, 0.092)), Vector((0.138, 1.46, -0.122)), Vector((0, 1.45, -0.158)), 0.90),
        (Vector((0, 1.10, 0.194)), Vector((0.166, 1.10, 0.128)), Vector((0.150, 1.10, -0.118)), Vector((0, 1.10, -0.172)), 0.70),
        (Vector((0, SEAM, 0.222)), Vector((0.160, SEAM, 0.148)), Vector((0.140, SEAM, -0.112)), Vector((0, SEAM, -BODY_R)), 0.45),
        (Vector((0, HUMP, 0.232)), Vector((0.140, HUMP, 0.150)), Vector((0.134, HUMP, -0.112)), Vector((0, HUMP, -BODY_R)), 0.20),
    ]


def outline(t, u, l, b, flat):
    """Closed section through the corners: straight sides at flat = 1, a round body at 0."""
    half = []
    for p, q, a0, a1 in ((t, u, 90, 42), (u, l, 42, -40), (l, b, -40, -90)):
        for i in range(STEPS):
            k = i / STEPS
            v = p.lerp(q, k)
            a = math.radians(a0 + (a1 - a0) * k)
            z = math.sin(a)
            r = Vector((BODY_R * math.cos(a), v.y, z * (t.z if z > 0 else -b.z)))
            half.append(r.lerp(v, flat))
    half.append(b.copy())
    left = [Vector((-p.x, p.y, p.z)) for p in half[1:-1]]
    return half + left[::-1]


def front_rows(each=6):
    """The corner rows with smooth rows between them."""
    key = forebody()
    vals = [[*t, *u, *l, *b, f] for t, u, l, b, f in key]
    out = []
    for i in range(len(vals) - 1):
        p0, p1, p2, p3 = vals[max(i - 1, 0)], vals[i], vals[i + 1], vals[min(i + 2, len(vals) - 1)]
        for j in range(each):
            k = j / each
            out.append([0.5 * (2 * b + (c - a) * k + (2 * a - 5 * b + 4 * c - d) * k * k + (3 * b - a - 3 * c + d) * k ** 3) for a, b, c, d in zip(p0, p1, p2, p3)])
    out.append(vals[-1])
    return [outline(Vector(v[0:3]), Vector(v[3:6]), Vector(v[6:9]), Vector(v[9:12]), v[12]) for v in out]


def grown(row, by):
    """The same section, a little bigger: for lines and stripes on the skin."""
    mid = sum(row, Vector()) / len(row)
    return [p + Vector((p.x - mid.x, 0, p.z - mid.z)).normalized() * by for p in row]


def between(rows, y):
    """Section of the front body at this place, where its rows are upright."""
    for a, b in zip(rows, rows[1:]):
        if b[0].y <= y <= a[0].y:
            k = (y - a[0].y) / (b[0].y - a[0].y)
            return [p.lerp(q, k) for p, q in zip(a, b)]


def lettering(text, side, root):
    """Painted name along the round body, on both sides readable from outside."""
    curve = bpy.data.curves.new('text', 'FONT')
    curve.body, curve.size, curve.resolution_u, curve.align_x, curve.align_y = text, 0.135, 3, 'CENTER', 'CENTER'
    o = bpy.data.objects.new('text', curve)
    bpy.context.collection.objects.link(o)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(o)
    bpy.data.objects.remove(o)
    bm = bmesh.new()
    bm.from_mesh(me)
    for i in range(-4, 5):                    # cut into strips, so that the letters can follow the curve
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, i * 0.0125, 0), plane_no=(0, 1, 0))
    for v in bm.verts:
        z = v.co.y + 0.035
        v.co = Vector((side * (math.sqrt(BODY_R ** 2 - z * z) + 0.0012), -0.36 + side * v.co.x, z))
    bm.normal_update()
    if sum(f.normal.x * side * f.calc_area() for f in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new('name')
    bm.to_mesh(me)
    bm.free()
    me.materials.append(kit.mat('DR_mark'))
    o = bpy.data.objects.new('name', me)
    bpy.context.collection.objects.link(o)
    o.parent = root


def build_missile():
    """Body and tail; the wings are separate parts."""
    root = empty('Missile')
    rows = front_rows()

    # behind the hump: a bed for the folded wings, then the belly rises into the body in front of the intake
    def round_row(y, bed, corner, cut=None):
        """corner = how far down the side pieces reach, in degrees; below it the belly is round, or flat at the height cut."""
        if cut is not None:
            corner = math.degrees(math.asin(max(cut / BODY_R, -1)))
        half = []
        for a0, a1 in ((90, 42), (42, corner)):
            for i in range(STEPS):
                a = math.radians(a0 + (a1 - a0) * i / STEPS)
                half.append((BODY_R * math.cos(a), min(BODY_R * math.sin(a), bed)))
        for i in range(STEPS + 1):
            k = i / STEPS
            a = math.radians(corner + (-90 - corner) * k)
            half.append((BODY_R * math.cos(math.radians(corner)) * (1 - k), cut) if cut is not None else (BODY_R * math.cos(a), BODY_R * math.sin(a)))
        half[0], half[-1] = (0, half[0][1]), (0, half[-1][1])
        return [Vector((x, y, z)) for x, z in half + [(-x, z) for x, z in half[1:-1]][::-1]]
    back = [round_row(HUMP - 0.045, BED, -44)]
    for i in range(1, 7):
        back.append(round_row(HUMP - 0.045 - 0.905 * i / 6, BED, -44 - 43 * i / 6))
    for i in range(1, 13):                    # an S-shaped ramp
        k = i / 12
        back.append(round_row(-0.65 + (INTAKE + 0.65) * k, BED + (BODY_R - BED) * max(0, (k - 0.55) / 0.45), 0, -BODY_R + 0.135 * k * k * (3 - 2 * k)))
    loft('body', rows + back, 'DR_body', root, 24, caps=False)
    loft('rear', [ring(y, r, 40) for y, r in ((INTAKE + 0.012, BODY_R - 0.010), (INTAKE + 0.014, BODY_R - 0.004), (INTAKE, BODY_R), (-1.94, BODY_R), (END, BODY_R - 0.012))], 'DR_body', root, 30)
    loft('intake_hole', [ring(INTAKE + 0.012, BODY_R - 0.012, 40), ring(INTAKE + 0.0145, BODY_R - 0.012, 40)], 'DR_dark', root, 20)
    for x in (-0.055, 0.055):                 # splitters in the intake
        box('splitter', (0.008, 0.03, 0.10), (x, INTAKE + 0.012, -0.10), 'DR_belly', root, 0)

    # nose: a thin rim, and the seeker's window folded along its middle like a ship's bow
    t, u, l, b, _ = forebody()[0]
    mid = (t + b) / 2
    for side in (1, -1):
        def half(k, out):
            pts = [mid + (Vector(p) - mid) * k for p in (t, u, l, b)]
            n = (pts[1] - pts[0]).cross(pts[2] - pts[0]).normalized()
            n = n if n.y > 0 else -n
            return [tuple(Vector((side * p.x, p.y, p.z)) + Vector((side * n.x, n.y, n.z)) * out) for p in pts]
        for name, k, out, material in (('rim', 1.0, 0.0, 'DR_body'), ('window', 0.93, 0.002, 'DR_window')):
            bm = bmesh.new()
            f = bm.faces.new([bm.verts.new(p) for p in half(k, out)])
            f.normal_update()
            if f.normal.y < 0:
                f.normal_flip()
            me = bpy.data.meshes.new(name)
            bm.to_mesh(me)
            bm.free()
            me.materials.append(kit.mat(material))
            o = bpy.data.objects.new(name, me)
            bpy.context.collection.objects.link(o)
            o.parent = root

    # seam behind the seeker section and the three grey stripes ahead of the wings
    for y0, y1, material in ((SEAM - 0.004, SEAM + 0.004, 'DR_dark'), (0.900, 0.925, 'DR_stripe'), (0.955, 0.980, 'DR_stripe'), (1.010, 1.035, 'DR_stripe')):
        loft('line', [grown(between(rows, y), 0.0012) for y in (y0, (y0 + y1) / 2, y1)], material, root, 60, caps=False)
    for side in (1, -1):
        lettering('DRAGON', side, root)

    # engine
    loft('nozzle', [ring(END - 0.012, 0.072, 32), ring(END + 0.01, 0.080, 32)], 'DR_metal', root)
    loft('nozzle_hole', [ring(END - 0.014, 0.060, 32), ring(END - 0.010, 0.060, 32)], 'DR_dark', root)

    # X tail: big fins with a swept front edge and a bulge over each hinge
    for sx in (-1, 1):
        for sz in (-1, 1):
            out, fwd = Vector((sx, 0, sz)).normalized(), Vector((0, 1, 0))

            def at(x, front, rear, thick):
                e = 0.045
                return [(x, y, z) for y, z in ((front, 0), (front - e, thick / 2), (rear + e, thick / 2), (rear, 0), (rear + e, -thick / 2), (front - e, -thick / 2))]
            o = loft('tail', [at(BODY_R - 0.02, 0.185, -0.175, 0.024), at(BODY_R + 0.215, 0.030, -0.205, 0.013)], 'DR_wing', root, 20)
            o.rotation_mode = 'QUATERNION'
            o.rotation_quaternion = basis(out, fwd, out.cross(fwd))
            o.location = (0, -1.785, 0)
            bulge = kit.ball('bulge', 0.03, out * (BODY_R + 0.004) + Vector((0, -1.80, 0)), 'DR_body', root, (0.95, 2.4, 0.8))
            bulge.rotation_mode = 'QUATERNION'
            bulge.rotation_quaternion = basis(out, fwd, out.cross(fwd))
    for x in (-1, 1):                          # hinges
        box('pivot', (0.062, 0.062, 0.012), (x * WING_HINGE.x, WING_HINGE.y, WING_HINGE.z + 0.012), 'DR_metal', root, 0.004)
    return root


def build_wing(side):
    """Right wing (side 1) or left one, open and swept back. The origin is the hinge; it folds back about Z."""
    root = empty('WingRight' if side > 0 else 'WingLeft')
    prof = [(0.5, 0), (0.30, 0.42), (0.0, 0.5), (-0.5, 0.06), (-0.5, -0.06), (0.0, -0.30), (0.30, -0.30)]
    # drawn straight along X, then turned back; the tip is cut parallel to the body
    turn = Matrix.Rotation(-side * math.radians(WING_SWEEP), 3, 'Z')

    def at(x, k, cut=0.0):
        return [tuple(turn @ Vector((side * (x + cut * p * WING_CHORD * k), p * WING_CHORD * k, t * 0.024 * k))) for p, t in prof]
    cut = math.tan(math.radians(WING_SWEEP))
    loft('wing', [at(-0.06, 0.80), at(0.04, 1.0), at(WING_SPAN - 0.03, 0.80, -cut), at(WING_SPAN, 0.74, -cut)], 'DR_wing', root, 25)
    return root


def fold(wing, side, k):
    """k = 0 folded back along the body, 1 = open."""
    wing.location = (side * WING_HINGE.x, WING_HINGE.y, WING_HINGE.z)
    wing.rotation_euler = (0, 0, -side * math.radians(90 - WING_SWEEP) * (1 - k))


def build_round(k=0.0):
    """The complete missile, for pictures."""
    root = build_missile()
    for side in (-1, 1):
        w = build_wing(side)
        w.parent = root
        fold(w, side, k)
    return root


def beam(name, a, b, size, material, parent):
    a, b = Vector(a), Vector(b)
    o = box(name, (size, (b - a).length + size * 0.4, size), (a + b) / 2, material, parent, size * 0.15)
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = (b - a).to_track_quat('Y', 'Z')
    return o


def build_pallet():
    root = empty('Pallet')
    wide, high = 1.5 * CELL_X + 0.06, CELL_Z + 0.06
    # platform
    box('deck', (2 * wide + 0.12, FRONT - REAR + 0.10, 0.060), (0, (FRONT + REAR) / 2, FLOOR + 0.125), 'DR_deck', root, 0.012)
    for x in (-1.02, -0.34, 0.34, 1.02):
        box('skid', (0.14, FRONT - REAR, 0.095), (x, (FRONT + REAR) / 2, FLOOR + 0.0475), 'DR_metal', root, 0.015)
    for x in (-1, 1):                          # lock slots along both edges
        for i in range(9):
            box('slot', (0.05, 0.16, 0.05), (x * (wide + 0.065), -1.98 + i * 0.49, FLOOR + 0.125), 'DR_dark', root, 0.006)
    # frame
    s = 0.075
    stations = (REAR + 0.05, -0.72, 0.72, FRONT - 0.05)
    base = FLOOR + 0.155
    for x in (-wide, wide):
        for z in (base + s / 2, 0, high):
            beam('rail', (x, REAR + 0.05, z), (x, FRONT - 0.05, z), s, 'DR_frame', root)
        for y in stations:
            beam('post', (x, y, base), (x, y, high), s * 0.94, 'DR_frame', root)
        for y0, y1 in zip(stations, stations[1:]):
            beam('brace', (x, y0, 0), (x, y1, high), s * 0.55, 'DR_frame', root)
            beam('brace', (x, y1, 0), (x, y0, base + s), s * 0.55, 'DR_frame', root)
    for y in stations:
        beam('cross', (-wide, y, high), (wide, y, high), s * 0.88, 'DR_frame', root)
        beam('cross', (-wide, y, 0), (wide, y, 0), s * 0.8, 'DR_frame', root)
        for x in (-CELL_X / 2, CELL_X / 2):
            beam('divider', (x, y, base), (x, y, high), s * 0.7, 'DR_frame', root)
    for x in (-CELL_X / 2, CELL_X / 2):
        beam('top', (x, REAR + 0.05, high), (x, FRONT - 0.05, high), s * 0.7, 'DR_frame', root)
    # cradles under each missile
    for at in SOCKETS:
        for y in (-1.10, 0.85):
            box('cradle', (0.36, 0.10, 0.045), at + Vector((0, y, -0.1965)), 'DR_metal', root, 0.008)
            under = (base if at.z < 0 else 0.0)
            low, up = under, at.z - 0.217
            box('foot', (0.10, 0.08, up - low), (at.x, y, (up + low) / 2), 'DR_frame', root, 0.006)
    # tail end: closed plate, control box and the parachute pack; this end hangs from the parachute
    box('plate', (2 * wide, 0.045, high - base), (0, REAR - 0.01, (high + base) / 2), 'DR_panel', root, 0.008)
    for x in (-0.76, 0, 0.76):
        for z in (0.40, -0.44):
            box('rib', (0.52, 0.030, 0.50), (x, REAR - 0.035, z), 'DR_panel', root, 0.012)
    box('pack', (1.10, 0.34, 0.62), (0, REAR - 0.20, 0.0), 'DR_cloth', root, 0.09)
    for x in (-0.36, 0, 0.36):
        box('strap', (0.055, 0.355, 0.635), (x, REAR - 0.20, 0.0), 'DR_strap', root, 0.09)
    for x in (-1, 1):
        for z in (base + 0.10, high):
            box('lug', (0.09, 0.14, 0.09), (x * wide, REAR - 0.04, z), 'DR_metal', root, 0.015)
    box('box', (0.34, 0.16, 0.26), (0.90, REAR - 0.12, 0.42), 'DR_dark', root, 0.02)
    # yellow edge marks at the open front
    for x in (-wide, wide):
        box('mark', (s + 0.006, 0.10, 0.30), (x, FRONT - 0.05, high - 0.20), 'DR_yellow', root, 0.004)
    return root


def build_canopy():
    """Along -Y from the pallet's tail plate, which is the origin here. Scaled down it is also the small parachute that pulls the pallet out."""
    root = empty('Canopy')
    n = GORES * 4

    def level(k, inner):
        a = math.radians(5 + 79 * k)
        out = []
        for i in range(n):
            t = 2 * math.pi * i / n
            r = (CANOPY_R - (0.05 if inner else 0)) * math.sin(a) * (1 - 0.05 * k * abs(math.cos(GORES * t / 2)))
            out.append((r * math.cos(t), -(CANOPY_UP + (CANOPY_R * 0.70 - (0.05 if inner else 0)) * math.cos(a)), r * math.sin(t)))
        return out
    ks = [i / 10 for i in range(11)]
    for a, b, material in ((0, 8, 'DR_cloth'), (8, 9, 'DR_orange'), (9, 10, 'DR_cloth')):
        part = ks[a:b + 1]
        rows = [level(k, False) for k in part] + [level(k, True) for k in reversed(part)]
        loft('cloth', rows + [rows[0]], material, root, 50, caps=False)
    knot = Vector((0, -3.4, 0))

    def line(a, b, w):
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        side = d.cross(Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))).normalized() * w
        up = side.cross(d)
        loft('line', [[tuple(p + side), tuple(p - side * 0.5 + up), tuple(p - side * 0.5 - up)] for p in (a, b)], 'DR_strap', root, 0)
    hem = level(1, False)
    for g in range(GORES):
        line(knot, hem[4 * g], 0.016)
    wide, high, base = 1.5 * CELL_X + 0.06, CELL_Z + 0.06, FLOOR + 0.155
    for x in (-wide, wide):
        for z in (base + 0.10, high):
            line((x, -0.08, z), knot, 0.03)
    return root
