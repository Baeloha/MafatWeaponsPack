"""blender -b --factory-startup --python-exit-code 1 -P models/export_lm50.py

Only lm50.py geometry, never the aircraft used in the preview scene.
Little-endian LMF1: sockets, palette, pod, folded round, body, hinged parts.
"""
import os
import struct
import sys
from pathlib import Path

import bpy
from mathutils import Matrix

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import lm50

swap = Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0)))
names = list(lm50.COLOURS)
data = bytearray(b'LMF1')


def put(fmt, *values):
    data.extend(struct.pack('<' + fmt, *values))


def rotation(q):
    u = (swap @ q.to_matrix() @ swap).to_quaternion()
    put('4f', u.x, u.y, u.z, u.w)


def mesh(root, skip=()):
    """Bake static descendants, preserving split normals at sharp edges."""
    vertices, groups = {}, {}
    inverse = root.matrix_world.inverted()
    for obj in [root, *root.children_recursive]:
        if obj in skip or obj.type != 'MESH':
            continue
        transform = inverse @ obj.matrix_world
        normals = transform.to_3x3().inverted().transposed()
        m = obj.data
        m.calc_loop_triangles()
        for tri in m.loop_triangles:
            material = names.index(m.materials[tri.material_index].name)
            indices = groups.setdefault(material, [])
            for i in reversed(tri.loops):  # Y/Z swap changes handedness
                p = swap @ (transform @ m.vertices[m.loops[i].vertex_index].co)
                n = swap @ (normals @ m.corner_normals[i].vector).normalized()
                indices.append(vertices.setdefault((*p, *n), len(vertices)))
    assert 0 < len(vertices) < 65536
    put('H', len(vertices))
    for vertex in vertices:
        put('6f', *vertex)
    put('B', len(groups))
    for material, indices in groups.items():
        put('BI', material, len(indices))
        put(f'{len(indices)}H', *indices)
    print(root.name, len(vertices), 'vertices', sum(map(len, groups.values())) // 3, 'triangles')


bpy.ops.wm.read_factory_settings(use_empty=True)
pod = lm50.build_pod()
round_ = lm50.build_munition()
round_.deploy(0)
bpy.context.view_layer.update()
for side in (-1, 1):
    put('3f', *(swap @ lm50.tube_position(side)))
put('B', len(names))
for rgb, metal, rough in lm50.COLOURS.values():
    put('5f', *rgb, metal, 1 - rough)
mesh(pod)
mesh(round_.root)
moving = {o for part, *_ in round_.hinges for o in [part, *part.children_recursive]}
mesh(round_.root, moving)
put('3f', *(swap @ round_.prop.location))
put('B', len(round_.hinges))
for part, folded, opened, kind in round_.hinges:
    put('B', ('main', 'tail', 'blade').index(kind))
    put('3f', *(swap @ part.matrix_world.translation))
    parent = part.parent.matrix_world.to_quaternion()
    rotation(parent @ folded)
    rotation(parent @ opened)
    mesh(part)
dest = here / 'lm50.mesh'
temp = dest.with_suffix('.tmp')
temp.write_bytes(data)
os.replace(temp, dest)
print(dest, len(data), 'bytes')
