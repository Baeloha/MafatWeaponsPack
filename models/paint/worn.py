"""Worn paint for the Mafat weapons: replaces the flat colours of kit.mat after a model is built. wear: 0.5 light, 1 used, 1.7 hard used."""
import math, bpy
from mathutils import Vector
SPIN = {}
LEVEL = 1.0
FINE = 6   # fewer when baking
GLASS = ('lens', 'window', 'glass', 'gold', 'red', 'ember')
STEEL = ('steel', 'metal', 'deck')
CLOTH = ('cloth', 'strap')
NOFLAKE = ('dark', 'black', 'podframe', 'rack', 'frame')


def paint(old, atlas=None, size=1.0, turn=0.0, tag='', chips=1.0):
    """A worn copy of a flat material. size = body radius / 0.27, so that small weapons get small scratches."""
    key = f'{old.name}|{tag}|{LEVEL}'
    if key in bpy.data.materials: return bpy.data.materials[key]
    b0 = old.node_tree.nodes['Principled BSDF']; base = tuple(b0.inputs['Base Color'].default_value)[:3]; metal = b0.inputs['Metallic'].default_value; rough = b0.inputs['Roughness'].default_value
    low = old.name.lower()
    if any(k in low for k in GLASS): return old
    steel, cloth, dark = any(k in low for k in STEEL), any(k in low for k in CLOTH), any(k in low for k in NOFLAKE)
    wear = LEVEL * chips
    m = bpy.data.materials.new(key); m.use_nodes = True; t = m.node_tree; N = t.nodes.new; L = t.links.new; B = t.nodes['Principled BSDF']
    co = N('ShaderNodeTexCoord').outputs['Object']; f = 1 / size

    def noise(scale, detail=6, sc=(1, 1, 1), r=.6, off=0.):
        mp = N('ShaderNodeMapping'); mp.inputs['Scale'].default_value = sc; mp.inputs['Location'].default_value = (off, off * 1.7, off * .6); L(co, mp.inputs[0]); n = N('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale * f; n.inputs['Detail'].default_value = detail; n.inputs['Roughness'].default_value = r; L(mp.outputs[0], n.inputs[0]); return n.outputs[0]

    def ramp(x, a, b, lo=0., hi=1.):
        r = N('ShaderNodeMapRange'); L(x, r.inputs[0])
        for i, v in zip((1, 2, 3, 4), (a, b, lo, hi)): r.inputs[i].default_value = v
        return r.outputs[0]

    def ma(op, a, b=0., clamp=True):
        x = N('ShaderNodeMath'); x.operation = op; x.use_clamp = clamp
        for i, q in enumerate((a, b)):
            if isinstance(q, (int, float)): x.inputs[i].default_value = q
            else: L(q, x.inputs[i])
        return x.outputs[0]

    def mix(k, a, b):
        x = N('ShaderNodeMix'); x.data_type = 'RGBA'
        if isinstance(k, (int, float)): x.inputs[0].default_value = k
        else: L(k, x.inputs[0])
        for i, q in ((6, a), (7, b)):
            if isinstance(q, tuple): x.inputs[i].default_value = (*q, 1)
            else: L(q, x.inputs[i])
        return x.outputs[2]
    bright = sum(base) / 3
    shade = lambda k, add=0.: tuple(min(q * k + add, 1) for q in base)

    # the paint itself: faded and uneven, in long soft patches along the airflow
    c = mix(ramp(noise(2.6, 4, (1, .45, 1)), .34, .68), shade(.80), shade(1.10, .006))
    c = mix(ramp(noise(13, 8, (1, .6, 1), .7), .40, .72, 0, .38), c, shade(1.28, .012))
    line = dirt = soft = None
    if atlas:
        sp = N('ShaderNodeSeparateXYZ'); L(co, sp.inputs[0]); X, Y, Z = sp.outputs
        if atlas.flat: u = ma('DIVIDE', ma('SUBTRACT', X, atlas.y0, False), atlas.y1 - atlas.y0, False); v = ma('ADD', ma('DIVIDE', ma('MULTIPLY', Y, ma('SUBTRACT', 1, ma('MULTIPLY', ma('LESS_THAN', Z, -1e-5, False), 2, False), False), False), atlas.flat, False), .5, False)   # readable on both faces
        else:
            u = ma('DIVIDE', ma('SUBTRACT', Y, atlas.y0, False), atlas.y1 - atlas.y0, False); v = ma('ADD', ma('DIVIDE', ma('ARCTAN2', Z, X, False), 2 * math.pi, False), .25 + turn / 360, False)
        cb = N('ShaderNodeCombineXYZ'); L(u, cb.inputs[0]); L(v, cb.inputs[1])
        def image(path, data):
            i = N('ShaderNodeTexImage'); i.image = bpy.data.images.load(path, check_existing=True); i.extension = 'CLIP' if atlas.flat else 'REPEAT'; L(cb.outputs[0], i.inputs[0])
            if data: i.image.colorspace_settings.name = 'Non-Color'
            return i
        rel = N('ShaderNodeSeparateColor'); L(image(atlas.rel_path, True).outputs[0], rel.inputs[0]); line, dirt, soft = rel.outputs
        ink = image(atlas.ink_path, False)
        # letters were sprayed: thin in places
        thin = ramp(noise(32, 6, (1, 1, 1), .7), .30, .44, .35, 1)
        c = mix(ma('MULTIPLY', ma('MULTIPLY', ink.outputs[1], thin), .93), c, ink.outputs[0])

    # edges: a normal that a bevel would turn is an edge
    bv = N('ShaderNodeBevel'); bv.samples = FINE; bv.inputs[0].default_value = .011 * min(size, 1.2) * (.6 + .4 * wear); g = N('ShaderNodeNewGeometry'); d = N('ShaderNodeVectorMath'); d.operation = 'DOT_PRODUCT'; L(bv.outputs[0], d.inputs[0]); L(g.outputs['Normal'], d.inputs[1])
    edge = ma('MULTIPLY', ramp(d.outputs['Value'], .995, .955), ramp(noise(24, 7), .60 - .15 * wear, .64 - .13 * wear))
    # small sharp chips in groups, more around hatches and hooks
    group = ramp(noise(2.4, 3, off=3.), .47, .64)
    if soft: group = ma('MAXIMUM', ma('MULTIPLY', group, .75), soft)
    limit = ma('SUBTRACT', .700, ma('MULTIPLY', group, .075 + .050 * min(wear, 1.9)), False)
    def chip(margin): return ramp(ma('SUBTRACT', noise(24, 9, (1, .75, 1), .68, 7.), ma('SUBTRACT', limit, margin, False), False), 0, .012)
    inner, outer = chip(0.), chip(.022)
    # scratches along the body from loading, a few across
    s1 = ma('MULTIPLY', ramp(noise(70, 2, (1, .025, 1), .4), .665 - .022 * wear, .69 - .022 * wear), ramp(noise(3.4, 3, off=11.), .50, .60))
    s2 = ma('MULTIPLY', ramp(noise(60, 2, (.06, 1, .06), .4, 5.), .69 - .018 * wear, .71 - .018 * wear), ramp(noise(3.0, 3, off=17.), .54, .64))
    scr = ma('MAXIMUM', s1, s2)
    bare = ma('MAXIMUM', edge, inner)
    if not cloth:
        if steel: c = mix(ramp(noise(9, 9, r=.7), .42, .70, 0, .7), c, shade(.40)); c = mix(ma('MULTIPLY', ma('MAXIMUM', edge, scr), .7), c, shade(1.9))
        elif dark: c = mix(ma('MULTIPLY', ma('MAXIMUM', bare, scr), .55), c, (.17, .168, .16))
        else:
            c = mix(ma('MULTIPLY', outer, .75), c, (.155, .145, .085) if bright < .15 else (.20, .205, .17))   # primer around a chip
            c = mix(ma('MULTIPLY', scr, .55), c, shade(1.55, .05) if bright < .3 else shade(.55))
            c = mix(bare, c, mix(ramp(noise(40, 5), .4, .6), (.40, .395, .38), (.15, .145, .135)))
    # dirt: corners, panel lines, streaks blown back, fine specks, a little oil
    ao = N('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value = .055 * size; ao.samples = FINE
    c = mix(ma('MULTIPLY', ramp(ao.outputs['AO'], .85, .35), .55 + .15 * min(wear, 1.5)), c, (.022, .020, .016))
    k = min(wear, 1.8)
    c = mix(ma('MULTIPLY', ramp(noise(11, 7, (1, .07, 1), .62, 2.), .44, .70), .55 * k), c, (.045, .040, .031))
    c = mix(ma('MULTIPLY', ramp(noise(5, 9, (1, .55, 1), .72, 9.), .47, .70), .50 * k), c, (.075, .062, .044))
    c = mix(ramp(noise(95, 3, r=.5), .68, .74, 0, .45), c, (.04, .035, .028))
    if line:
        c = mix(ma('MULTIPLY', ma('MULTIPLY', dirt, ramp(noise(8, 7, (1, .35, 1)), .25, .65, .25, 1)), min(.95, .55 + .30 * k)), c, (.030, .027, .022)); c = mix(ma('MULTIPLY', line, .86), c, (.012, .012, .012))
    L(c, B.inputs['Base Color'])
    if cloth: B.inputs['Roughness'].default_value = .95
    else:
        shine = ramp(noise(7, 8, r=.68), .3, .7, max(rough - .12, .18), min(rough + .24, .9))
        L(shine, B.inputs['Roughness']); L(ramp(noise(9, 8), .42, .68, metal, metal * .45), B.inputs['Metallic']) if steel else L(ma('MULTIPLY', bare, .0 if dark else .5), B.inputs['Metallic'])
    # height: fine orange-peel, dents, chips and lines go in
    h = ma('MULTIPLY', noise(3.4, 3, off=21.), 2.2 * min(1, .5 + .5 * wear), False); h = ma('ADD', h, ma('MULTIPLY', noise(75, 4), .16, False), False); h = ma('SUBTRACT', h, ma('MULTIPLY', bare, .20, False), False)
    if line: h = ma('SUBTRACT', h, ma('MULTIPLY', line, 1.1, False), False)
    if cloth:
        for s_ in ((1, .03, 1), (.03, 1, .03)): h = ma('ADD', h, ma('MULTIPLY', noise(90, 2, s_), .5, False), False)
    bp = N('ShaderNodeBump'); bp.inputs['Strength'].default_value = .55; bp.inputs['Distance'].default_value = .0026 * size; L(h, bp.inputs['Height']); L(bp.outputs[0], B.inputs['Normal'])
    return m


def apply(root, atlas=None, fins=None, r=.27, skip=('name',), frame=(0, 0, 0)):
    """atlas for the round parts; fins = {object name: atlas}. skip = old lettering, which is hidden."""
    if LEVEL == 0: return
    fins = fins or {}; size = max(.32, min(1.3, r / .27))
    bpy.context.view_layer.update(); inv = root.matrix_world.inverted()
    for o in [root, *root.children_recursive]:
        if o.type != 'MESH': continue
        n = o.name.split('.')[0]
        if n in skip: o.hide_render = True; continue
        flat = fins.get(n); rel = inv @ o.matrix_world; ax = rel.to_3x3() @ Vector((1, 0, 0)); spin = round(math.degrees(math.atan2(ax.z, ax.x)), 1); at = (rel.to_translation() - Vector(frame)).length < 1e-4 and abs((rel.to_3x3() @ Vector((0, 1, 0))).y - 1) < 1e-5 and not flat
        a = flat or (atlas if at else None)
        for i, mt in enumerate(o.data.materials):
            if '|' not in mt.name: o.data.materials[i] = paint(mt, a, size, spin, f'{a.rel_path if a else ""}{"" if flat else (at, spin) if a else ""}')
