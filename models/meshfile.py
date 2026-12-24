"""Shared by the exporters: Blender geometry -> the mod's model files (little-endian, read by Mafat/ModelFile.cs)."""
import os
import struct
from pathlib import Path

from mathutils import Matrix

SWAP = Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0)))  # Blender X right, Y forward, Z up -> Unity


class MeshFile:
    def __init__(self, magic, sockets, colours):
        self.data = bytearray(magic)
        self.names = list(colours)
        for at in sockets:
            self.point(at)
        self.put('B', len(self.names))
        for rgb, metal, rough in colours.values():
            self.put('5f', *rgb, metal, 1 - rough)

    def put(self, fmt, *values):
        self.data.extend(struct.pack('<' + fmt, *values))

    def point(self, at):
        self.put('3f', *(SWAP @ at))

    def rotation(self, q):
        u = (SWAP @ q.to_matrix() @ SWAP).to_quaternion()
        self.put('4f', u.x, u.y, u.z, u.w)

    def mesh(self, root, skip=()):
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
                material = self.names.index(m.materials[tri.material_index].name)
                indices = groups.setdefault(material, [])
                for i in reversed(tri.loops):  # Y/Z swap changes handedness
                    p = SWAP @ (transform @ m.vertices[m.loops[i].vertex_index].co)
                    n = SWAP @ (normals @ m.corner_normals[i].vector).normalized()
                    indices.append(vertices.setdefault((*p, *n), len(vertices)))
        assert 0 < len(vertices) < 65536
        self.put('H', len(vertices))
        for vertex in vertices:
            self.put('6f', *vertex)
        self.put('B', len(groups))
        for material, indices in groups.items():
            self.put('BI', material, len(indices))
            self.put(f'{len(indices)}H', *indices)
        print(root.name, len(vertices), 'vertices', sum(map(len, groups.values())) // 3, 'triangles')

    def save(self, dest):
        dest = Path(dest)
        temp = dest.with_suffix('.tmp')
        temp.write_bytes(self.data)
        os.replace(temp, dest)
        print(dest, len(self.data), 'bytes')
