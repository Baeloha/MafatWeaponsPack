"""look.py DIR NAME OUT.png parts(comma) cam(x,y,z) at(x,y,z) lens [ground]: draws the exported file as the game gets it."""
import sys, struct, numpy as np
D, N, O, P, C, A, LENS = sys.argv[1:8]; G = float(sys.argv[8]) if len(sys.argv) > 8 else -.55
import os; os.environ.setdefault('PCT', '60'); os.environ.setdefault('SPP', '12')
from stage import *
SOCK = {'mpb': 1, 'caracal': 2, 'dragon': 7}
b = open(f'{D}/{N}.mesh', 'rb').read(); o = 4 + 12 * int(os.environ.get('SOCK', SOCK.get(N, 0)))
def rd(f):
    global o; v = struct.unpack_from('<' + f, b, o); o += struct.calcsize('<' + f); return v
pal = [rd('5f') for _ in range(rd('B')[0])]; gr = [b[o + 1:(o := o + 1 + b[o])].decode() for _ in range(rd('B')[0])]
start(G); mats = []
for c in pal:
    m = bpy.data.materials.new('f'); m.use_nodes = True; B = m.node_tree.nodes['Principled BSDF']; B.inputs['Base Color'].default_value = (*c[:3], 1); B.inputs['Metallic'].default_value = c[3]; B.inputs['Roughness'].default_value = 1 - c[4]; mats.append(m)
for g in gr:
    m = bpy.data.materials.new(g); m.use_nodes = True; t = m.node_tree; B = t.nodes['Principled BSDF']
    def im(k, nc=True):
        i = t.nodes.new('ShaderNodeTexImage'); i.image = bpy.data.images.load(f'{D}/{g}_{k}.jpg')
        if nc: i.image.colorspace_settings.name = 'Non-Color'
        return i.outputs[0]
    t.links.new(im('color', False), B.inputs['Base Color']); t.links.new(im('metal'), B.inputs['Metallic']); v = t.nodes.new('ShaderNodeInvert'); t.links.new(im('smooth'), v.inputs[1]); t.links.new(v.outputs[0], B.inputs['Roughness']); q = t.nodes.new('ShaderNodeNormalMap'); t.links.new(im('normal'), q.inputs[1]); t.links.new(q.outputs[0], B.inputs['Normal']); mats.append(m)
want = [int(x) for x in P.split(',')]; k = 0
while k <= max(want):
    n, = rd('H'); V = np.frombuffer(b, '<f4', n * 8, o).reshape(-1, 8); o += n * 32; T = []; M = []
    for _ in range(rd('B')[0]): mi, c = rd('BI'); t = np.frombuffer(b, '<u2', c, o).reshape(-1, 3); o += c * 2; T.append(t); M += [mi] * len(t)
    if k in want:
        T = np.vstack(T).astype(int)[:, ::-1]; me = bpy.data.meshes.new('x'); me.from_pydata(V[:, [0, 2, 1]].tolist(), [], T.tolist()); uv = me.uv_layers.new(name='uv'); li = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', li); uv.data.foreach_set('uv', V[li, 6:8].ravel())
        [me.materials.append(m) for m in mats]; me.polygons.foreach_set('material_index', M); me.shade_smooth(); me.normals_split_custom_set_from_vertices(V[:, [3, 5, 4]].tolist()); ob = bpy.data.objects.new('x', me); bpy.context.collection.objects.link(ob); ob.location.x = want.index(k) * float(os.environ.get('GAP', 0))
    k += 1
f = lambda s: tuple(float(x) for x in s.split(',')); p = Path(O); bpy.context.scene.render.filepath = O; import stage; stage.OUT = p.parent; shoot(p.stem, f(C), f(A), float(LENS)); print(pal and len(pal), gr)
