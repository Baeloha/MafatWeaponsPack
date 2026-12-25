"""blender -b --factory-startup --python-exit-code 1 -P models/export_derby.py : palette and the one part of the Derby-LR (DLR1)."""
import sys
from pathlib import Path

import bpy

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import derby
from meshfile import MeshFile

bpy.ops.wm.read_factory_settings(use_empty=True)
part = derby.build_missile()
bpy.context.view_layer.update()
pts = [o.matrix_world @ v.co for o in part.children_recursive for v in o.data.vertices]
print(*(f'{n} {min(p[k] for p in pts):.3f}..{max(p[k] for p in pts):.3f}' for k, n in enumerate('XYZ')))
out = MeshFile(b'DLR1', [], derby.COLOURS)
out.mesh(part)
out.save(here / 'derby.mesh')
