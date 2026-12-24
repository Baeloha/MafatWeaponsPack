"""LM-50 Hornet and its 2-tube pod, modelled in code. Runs inside Blender. Axes: X right, Y forward, Z up, metres.

build_munition() -> Munition: body, four main wings, four tail fins, two folding propeller blades.
Every moving panel turns about ONE fixed hinge axis, so the mod can move it the same way: deploy(0) = folded, deploy(1) = open.
build_pod() -> the launcher, origin = the aircraft's pylon point.
"""
import bpy, bmesh, math
from mathutils import Vector, Matrix, Quaternion

TUBE_IN, TUBE_OUT, TUBE_X, TUBE_Z, TUBE_LEN = 0.132, 0.146, 0.156, -0.315, 2.0
MUNITION_IN_TUBE = Vector((0, 0.14, 0))          # munition origin inside the tube
HALF = 0.085                                      # half width of the square body
MAIN = dict(y=0.40, span=0.72, chord=0.13, thick=0.014)
TAIL = dict(y=-0.60, span=0.46, chord=0.11, thick=0.012)

COLOURS = {  # name: (colour, metallic, roughness)
    'LM50_body': ((0.36, 0.38, 0.36), 0.0, 0.55), 'LM50_dark': ((0.035, 0.037, 0.04), 0.0, 0.5),
    'LM50_wing': ((0.115, 0.125, 0.12), 0.0, 0.5), 'LM50_yellow': ((0.62, 0.40, 0.03), 0.0, 0.5),
    'LM50_lens': ((0.01, 0.018, 0.04), 0.3, 0.06), 'LM50_metal': ((0.32, 0.32, 0.33), 0.9, 0.35),
    'LM50_pod': ((0.105, 0.115, 0.09), 0.0, 0.6), 'LM50_podframe': ((0.05, 0.052, 0.05), 0.2, 0.5),
    'LM50_white': ((0.6, 0.6, 0.58), 0.0, 0.6),
}

def mat(name):
    m = bpy.data.materials.get(name)
    if m: return m
    c, metal, rough = COLOURS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    m.diffuse_color = (*c, 1)
    return m

def obj(name, bm, material, parent=None, smooth=35):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(mat(material))
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    if smooth:
        me.shade_smooth()
        me.set_sharp_from_angle(angle=math.radians(smooth))
    o.parent = parent
    return o

def loft(name, rings, material, parent=None, smooth=35, caps=True):
    """Skin through a list of closed rings with the same point count."""
    bm = bmesh.new()
    rows = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(rows[0])
    for a, b in zip(rows, rows[1:]):
        for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    if caps: bm.faces.new(rows[0]); bm.faces.new(rows[-1])
    return obj(name, bm, material, parent, smooth)

def section(y, half, corner, n=6, centre=(0, 0)):
    """Rounded square, corner == half gives a circle."""
    pts = []
    for q in range(4):
        cx, cz = [(1, 1), (-1, 1), (-1, -1), (1, -1)][q]
        for i in range(n):
            a = math.pi / 2 * (q + i / (n - 1))
            pts.append((centre[0] + cx * (half - corner) + corner * math.cos(a), y, centre[1] + cz * (half - corner) + corner * math.sin(a)))
    return pts

def ring(y, r, n=40, centre=(0, 0)):
    return [(centre[0] + r * math.cos(2 * math.pi * i / n), y, centre[1] + r * math.sin(2 * math.pi * i / n)) for i in range(n)]

def box(name, size, at, material, parent=None, bevel=0.006):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel: bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(size) * 0.4), segments=2, affect='EDGES', profile=0.7)
    o = obj(name, bm, material, parent); o.location = at
    return o

def ball(name, r, at, material, parent=None, scale=(1, 1, 1)):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=16, radius=r)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    o = obj(name, bm, material, parent, 60); o.location = at
    return o

def panel(name, span, chord, thick, material, parent, taper=0.72, sweep=0.12, tip=None):
    """Wing panel in its own axes: X = span from the hinge, Y = chord, Z = thickness."""
    prof = [(-0.5, 0), (-0.32, 0.34), (0.05, 0.5), (0.34, 0.36), (0.5, 0), (0.34, -0.36), (0.05, -0.5), (-0.32, -0.34)]
    def at(x, k): return [(x, p * chord * k - sweep * chord * (x / span), t * thick * (0.55 + 0.45 * k)) for p, t in prof]
    w = loft(name, [at(0.0, 0.55), at(span * 0.05, 1), at(span * 0.97, taper), at(span, taper * 0.86)], material, parent, 30)
    if tip:
        k0, k1 = 1 - (1 - taper) * 0.86, 1 - (1 - taper) * 0.93
        def band(x, k): return [(x, p * chord * k * 1.01 - sweep * chord * (x / span), t * (thick + 0.0015) * (0.55 + 0.45 * k)) for p, t in prof]
        loft(name + '_tip', [band(span * 0.86, k0), band(span * 0.93, k1)], tip, w, 30, caps=False)
    return w

def basis(x, y, z): return Matrix((x, y, z)).transposed().to_quaternion()

class Munition:
    def deploy(self, main, tail=None, blades=None):
        tail = main if tail is None else tail; blades = main if blades is None else blades
        for o, folded, opened, kind in self.hinges:
            k = {'main': main, 'tail': tail, 'blade': blades}[kind]
            o.rotation_quaternion = folded.slerp(opened, max(0.0, min(1.0, k)))

def build_munition(name='LM50'):
    m = Munition(); m.hinges = []
    root = m.root = bpy.data.objects.new(name, None); bpy.context.collection.objects.link(root)
    roll = m.roll = bpy.data.objects.new(name + '_roll', None); bpy.context.collection.objects.link(roll)
    roll.parent = root; roll.rotation_euler = (0, math.radians(45), 0)      # wings fly as an X
    loft('body', [ring(y, r, 64) for y, r in ((-0.80, 0.046), (-0.74, 0.068), (-0.66, HALF), (0.56, HALF), (0.62, 0.080), (0.665, 0.070))], 'LM50_body', roll)
    loft('band_yellow', [ring(y, HALF + 0.0012, 64) for y in (0.505, 0.545)], 'LM50_yellow', roll, caps=False)
    for y in (-0.52, -0.02, 0.22): loft('seam', [ring(y, HALF + 0.0008, 64), ring(y + 0.006, HALF + 0.0008, 64)], 'LM50_dark', roll, caps=False)
    # camera nose: collar, turning ball and window
    loft('collar', [ring(0.655, 0.060), ring(0.662, 0.0745), ring(0.70, 0.0735), ring(0.712, 0.064)], 'LM50_dark', roll)
    ball('camera', 0.062, (0, 0.725, 0), 'LM50_dark', root)
    win = ball('window', 0.040, (0, 0.758, -0.012), 'LM50_lens', root)
    # heat sensor window beside the camera
    ball('heat_window', 0.013, (0.034, 0.765, 0.022), 'LM50_yellow', root)
    # tail: motor collar, booster nozzle ring
    loft('motor', [ring(-0.835, 0.040), ring(-0.795, 0.047)], 'LM50_metal', roll)
    # propeller
    prop = m.prop = bpy.data.objects.new(name + '_prop', None); bpy.context.collection.objects.link(prop)
    prop.parent = root; prop.location = (0, -0.862, 0)
    loft('hub', [ring(-0.045, 0.006), ring(-0.03, 0.020), ring(-0.005, 0.028), ring(0.028, 0.030)], 'LM50_dark', prop)
    for s in (1, -1):
        b = panel('blade', 0.23, 0.040, 0.007, 'LM50_dark', prop, 0.6, 0.1, 'LM50_yellow')
        b.location = (s * 0.022, 0, 0); b.rotation_mode = 'QUATERNION'
        pitch = math.radians(28)
        opened = basis(Vector((s, 0, 0)), Vector((0, math.sin(pitch), s * math.cos(pitch))), Vector((s, 0, 0)).cross(Vector((0, math.sin(pitch), s * math.cos(pitch)))))
        folded = Quaternion((0, 0, 1), -s * math.radians(88)) @ opened   # trails straight back
        m.hinges.append((b, folded, opened, 'blade'))
    # wings
    for kind, d, tip in (('main', MAIN, 'LM50_yellow'), ('tail', TAIL, None)):
        for r in (Vector((1, 0, 0)), Vector((0, 0, 1)), Vector((-1, 0, 0)), Vector((0, 0, -1))):
            fwd = Vector((0, 1, 0)); t = fwd.cross(r)
            w = panel(kind + '_wing', d['span'], d['chord'], d['thick'], 'LM50_wing', roll, tip=tip)
            w.rotation_mode = 'QUATERNION'; w.location = r * (HALF + d['thick'] * 0.62) + fwd * d['y']
            opened, folded = basis(r, fwd, r.cross(fwd)), basis(-fwd, t, (-fwd).cross(t))
            m.hinges.append((w, folded, opened, kind))
            k = box('hinge', (0.050 if r.x else 0.020, 0.050, 0.020 if r.x else 0.050) if not r.x else (0.020, 0.050, 0.050), r * HALF + fwd * d['y'], 'LM50_metal', roll, 0.004)
    m.deploy(1)
    return m

def build_pod(name='LM50_Pod'):
    root = bpy.data.objects.new(name, None); bpy.context.collection.objects.link(root)
    h = TUBE_LEN / 2
    for s in (-1, 1):
        c = (s * TUBE_X, TUBE_Z)
        loft('tube', [ring(-h, TUBE_IN, centre=c), ring(-h, TUBE_OUT, centre=c), ring(h, TUBE_OUT, centre=c), ring(h, TUBE_IN, centre=c), ring(-h, TUBE_IN, centre=c)], 'LM50_pod', root, caps=False)
        for y, w in ((-h + 0.03, 0.06), (h - 0.03, 0.06)):
            loft('lip', [ring(y - w / 2, TUBE_OUT + .001, centre=c), ring(y - w / 2, TUBE_OUT + 0.010, centre=c), ring(y + w / 2, TUBE_OUT + 0.010, centre=c), ring(y + w / 2, TUBE_OUT + .001, centre=c)], 'LM50_podframe', root, caps=False)
        loft('stripe', [ring(h - 0.13, TUBE_OUT + 0.0012, centre=c), ring(h - 0.10, TUBE_OUT + 0.0012, centre=c)], 'LM50_yellow', root, caps=False)
        for y in (-0.42, 0.42):
            loft('band', [ring(y - 0.035, TUBE_OUT + .001, centre=c), ring(y - 0.035, TUBE_OUT + 0.012, centre=c), ring(y + 0.035, TUBE_OUT + 0.012, centre=c), ring(y + 0.035, TUBE_OUT + .001, centre=c)], 'LM50_podframe', root, caps=False)
    for y in (-0.42, 0.42):
        box('saddle', (0.36, 0.09, 0.10), (0, y, -0.185), 'LM50_podframe', root)
        box('keel', (0.10, 0.07, 0.05), (0, y, TUBE_Z - 0.125), 'LM50_podframe', root)
    # rail that meets the aircraft's pylon
    bm = bmesh.new()
    prof = [(-0.055, 0.0), (0.055, 0.0), (0.075, -0.06), (0.075, -0.15), (-0.075, -0.15), (-0.075, -0.06)]
    rows = [[bm.verts.new((x * k, y, z * (1 if abs(y) < .6 else 1))) for x, z in prof] for y, k in ((-0.66, 0.45), (-0.56, 1), (0.56, 1), (0.70, 0.30))]
    for a, b in zip(rows, rows[1:]):
        for i in range(6): bm.faces.new((a[i], a[(i + 1) % 6], b[(i + 1) % 6], b[i]))
    bm.faces.new(rows[0]); bm.faces.new(rows[-1])
    obj('rail', bm, 'LM50_podframe', root)
    return root

def tube_position(side): return Vector((side * TUBE_X, 0, TUBE_Z)) + MUNITION_IN_TUBE
