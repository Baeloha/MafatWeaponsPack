"""blender -b --factory-startup --python-exit-code 1 -P models/export_chandelier.py

CHD1: hinge of the first fin, palette, closed bomb with folded fins, tail, shell halves, fin."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import chandelier as ch
from meshfile import MeshFile

bpy.ops.wm.read_factory_settings(use_empty=True)
parts = [ch.build_bomb(), ch.build_tail(), ch.build_shell(-1), ch.build_shell(1), ch.build_fin()]
bpy.context.view_layer.update()
pts = [o.matrix_world @ v.co for o in parts[0].children_recursive if o.type == 'MESH' for v in o.data.vertices]
for name, k in (('X', 0), ('Y', 1), ('Z', 2)):
    print('closed', name, round(min(p[k] for p in pts), 3), round(max(p[k] for p in pts), 3))
print('widest radius', round(max(math.hypot(p.x, p.z) for p in pts), 3))
out = MeshFile(b'CHD1', [ch.fin_at(0, False).translation], ch.COLOURS)
for part in parts:
    out.mesh(part)
out.save(here / 'chandelier.mesh')
