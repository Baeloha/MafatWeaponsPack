"""blender -b --factory-startup --python-exit-code 1 -P models/export_popeye.py

POP1: palette, Popeye-HE, Popeye-BB."""
import sys
from pathlib import Path

import bpy

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import popeye
from meshfile import MeshFile

bpy.ops.wm.read_factory_settings(use_empty=True)
parts = [popeye.build_missile(kind) for kind in popeye.KINDS]
bpy.context.view_layer.update()
for part in parts:
    pts = [o.matrix_world @ v.co for o in part.children_recursive for v in o.data.vertices]
    print(part.name, *(f'{n} {min(p[k] for p in pts):.3f}..{max(p[k] for p in pts):.3f}' for k, n in enumerate('XYZ')))
out = MeshFile(b'POP1', [], popeye.COLOURS)
for part in parts:
    out.mesh(part)
out.save(here / 'popeye.mesh')
