"""Exports a weapon with its worn paint: runs the mod's own export_*.py, but bakes the paint into textures and writes UVs.
python wornfile.py NAME MODELS_DIR OUT_DIR [SCALE]   SCALE < 1 = quick test
Mesh format: as before, but 8 floats a vertex (position, normal, UV). Behind the old palette stand the painted materials:
their number (byte), then the length (byte) and text of each name; material number = old palette + place in that list. Palette entries stay where they were."""
import os, sys, time, struct, runpy
from pathlib import Path
NAME, MODELS, DEST = sys.argv[1], Path(sys.argv[2]).resolve(), Path(sys.argv[3]).resolve(); SCALE = float(sys.argv[4]) if len(sys.argv) > 4 else 1
H = Path(__file__).resolve().parent; sys.path[:0] = [str(H), str(MODELS)]; DEST.mkdir(parents=True, exist_ok=True)
import bpy, numpy as np
from PIL import Image
from mathutils import Matrix, Vector
import worn, marks, dress, meshfile
SWAP = meshfile.SWAP
srgb = lambda c: np.clip(np.where(c <= .0031308, c * 12.92, 1.055 * np.clip(c, 1e-9, 1) ** (1 / 2.4) - .055), 0, 1)
worn.LEVEL = 1.0; worn.FINE = 3
bpy.ops.wm.read_factory_settings(use_empty=True)
real_ops = bpy.ops


def grow(a, steps):
    "fills the empty space around each island with its edge colours, so that nothing foreign bleeds in"
    c, k = a[..., :3].copy(), a[..., 3] > .5; c[k] = a[k, :3]; fill = c[k].mean(0); print('filled', round(float(k.mean()), 3))
    for _ in range(steps):
        t, w = np.zeros_like(c), np.zeros(k.shape, np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            q = np.roll(k, (dy, dx), (0, 1)); t += np.roll(c, (dy, dx), (0, 1)) * q[..., None]; w += q
        new = ~k & (w > 0); c[new] = t[new] / w[new][:, None]; k = k | new
    c[~k] = fill; return c


class Worn(meshfile.MeshFile):
    def __init__(s, magic, sockets, colours):
        s.chunks = []; s.groups = []; s.pool = {}; s.n = 0; s.colours = colours
        super().__init__(magic, sockets, colours); s.at = len(s.data)

    def mesh(s, root, skip=()):
        bpy.context.view_layer.update(); flat = {o: o.data.materials[0].name for o in [root, *root.children_recursive] if o.type == 'MESH'}
        group = dress.dress(NAME, root, len(s.chunks)); bpy.context.view_layer.update()
        if group and group not in s.groups: s.groups.append(group)
        inv = root.matrix_world.inverted(); move = Matrix.Translation((40 * (len(s.chunks) + 1), 0, 0)); items = []
        for o in [root, *root.children_recursive]:
            if o in skip or o.type != 'MESH' or o.hide_render: continue
            rel = inv @ o.matrix_world; c = bpy.data.objects.new('p_' + o.name, o.data.copy()); bpy.context.collection.objects.link(c); c.matrix_world = move @ rel
            m = o.data.materials[0].name; painted = '|' in m
            if painted:
                v = np.empty(len(c.data.vertices) * 3, np.float32); c.data.vertices.foreach_get('co', v); key = (group, m, tuple(round(x, 3) for x in o.scale), (np.round(v, 4) + 0.).tobytes()); first = s.pool.setdefault(key, c)
            else: first = None
            items.append((c, rel, first, m if not painted else group, flat.get(o)))
        s.chunks.append((root.name, len(s.data), items))

    def unwrap(s, group):
        obs = [o for k, o in s.pool.items() if k[0] == group]; bpy.ops.object.select_all(action='DESELECT')
        for o in obs:
            o.select_set(True)
            if not o.data.uv_layers: o.data.uv_layers.new(name='uv')
        bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=1.10, island_margin=.0012, area_weight=.6, correct_aspect=True); bpy.ops.uv.select_all(action='SELECT')
        bpy.ops.uv.average_islands_scale(); dress.weights(group, obs); bpy.ops.uv.pack_islands(rotate=True, margin=.0012, shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT'); return obs

    def bake(s, group, obs):
        size = int(dress.SIZE.get(group, 2048) * SCALE); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.use_denoising = False; sc.cycles.use_adaptive_sampling = False; b = sc.render.bake; b.use_clear = True; b.margin = 0
        mats = {m for o in obs for m in o.data.materials}; got = {}
        for key in ('Base Color', 'Metallic', 'Roughness', 'Normal'):
            n = size if key == 'Base Color' else size // 2; sc.cycles.samples = {'Base Color': 4, 'Normal': 3}.get(key, 1); t0 = time.time()
            im = bpy.data.images.new('t', n, n, alpha=True, float_buffer=True); im.generated_color = (0, 0, 0, 0); im.colorspace_settings.name = 'Non-Color'
            for m in mats:
                t = m.node_tree; B = t.nodes['Principled BSDF']; O = [q for q in t.nodes if q.type == 'OUTPUT_MATERIAL'][0]
                q = t.nodes.get('bk_i') or t.nodes.new('ShaderNodeTexImage'); q.name = 'bk_i'; q.image = im; t.nodes.active = q
                if key == 'Normal': t.links.new(B.outputs[0], O.inputs[0]); continue
                e = t.nodes.get('bk_e') or t.nodes.new('ShaderNodeEmission'); e.name = 'bk_e'
                for l in list(e.inputs[0].links): t.links.remove(l)
                k = B.inputs[key]
                if k.is_linked: t.links.new(k.links[0].from_socket, e.inputs[0])
                else: v = k.default_value; e.inputs[0].default_value = tuple(v) if key == 'Base Color' else (v, v, v, 1)
                t.links.new(e.outputs[0], O.inputs[0])
            bpy.ops.object.select_all(action='DESELECT')
            for o in obs: o.select_set(True)
            bpy.context.view_layer.objects.active = obs[0]; b.normal_space = 'TANGENT'
            bpy.ops.object.bake(type='NORMAL' if key == 'Normal' else 'EMIT'); a = np.empty(n * n * 4, np.float32); im.pixels.foreach_get(a); got[key] = grow(a.reshape(n, n, 4)[::-1], 10 if key != 'Base Color' else 20); bpy.data.images.remove(im)
            print(group, key, n, round(time.time() - t0, 1), 's', flush=True)
        f = f'{DEST}/{group}'; Image.fromarray((srgb(got['Base Color']) * 255 + .5).astype(np.uint8)).save(f + '_color.jpg', quality=88, subsampling=0)
        h = size // 2; m = np.zeros((h, h, 4), np.uint8); m[..., 0] = m[..., 1] = m[..., 2] = np.clip(got['Metallic'][..., 0], 0, 1) * 255; m[..., 3] = np.clip(1 - got['Roughness'][..., 0], 0, 1) * 255
        Image.fromarray(m[..., 0]).save(f + '_metal.jpg', quality=85); Image.fromarray(m[..., 3]).save(f + '_smooth.jpg', quality=85)
        Image.fromarray((np.clip(got['Normal'], 0, 1) * 255 + .5).astype(np.uint8)).save(f + '_normal.jpg', quality=90, subsampling=0)

    def save(s, dest):
        for o in bpy.data.objects:
            if o.type == 'MESH' and not o.name.startswith('p_'): o.hide_render = True
        for g in s.groups: s.bake(g, s.unwrap(g))
        out = bytearray(s.data[:s.at]); out += struct.pack('<B', len(s.groups)) + b''.join(bytes([len(g)]) + g.encode() for g in s.groups); pos = s.at; total = 0
        for name, at, items in s.chunks:
            out += s.data[pos:at]; pos = at; verts, groups = {}, {}
            for c, rel, first, mat, old in items:
                m = c.data; nm = rel.to_3x3().inverted().transposed(); m.calc_loop_triangles(); uv = first.data.uv_layers[0].data if first else None
                k = s.names.index(mat) if first is None else len(s.names) + s.groups.index(mat); idx = groups.setdefault(k, [])
                for tri in m.loop_triangles:
                    for i in reversed(tri.loops):
                        p = SWAP @ (rel @ m.vertices[m.loops[i].vertex_index].co); n = SWAP @ (nm @ m.corner_normals[i].vector).normalized(); u = uv[i].uv if uv else (0, 0)
                        idx.append(verts.setdefault((*[round(x, 6) for x in p], *[round(x, 4) for x in n], *[round(x, 6) for x in u]), len(verts)))
            assert 0 < len(verts) < 65536, (name, len(verts)); out += struct.pack('<H', len(verts)) + np.array(list(verts), '<f4').tobytes() + struct.pack('<B', len(groups))
            for k, idx in groups.items(): out += struct.pack('<BI', k, len(idx)) + np.array(idx, '<u2').tobytes()
            total += sum(map(len, groups.values())) // 3; print(name, len(verts), 'vertices', sum(map(len, groups.values())) // 3, 'triangles', sorted(groups))
        out += s.data[pos:]; (DEST / f'{NAME}.mesh').write_bytes(out); print(NAME, len(out), 'bytes; unique painted', len(s.pool), 'of', sum(len(i) for *_, i in s.chunks))


meshfile.MeshFile = Worn
src = (MODELS / f'export_{NAME}.py').read_text().replace('bpy.ops.wm.read_factory_settings(use_empty=True)', 'pass')
sys.argv = [str(MODELS / f'export_{NAME}.py')]
exec(compile(src, sys.argv[0], 'exec'), {'__name__': '__main__', '__file__': sys.argv[0]})
