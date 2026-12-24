"""blender -b --factory-startup --python-exit-code 1 -P models/export_lm50.py

Only lm50.py geometry, never the aircraft used in the preview scene.
LMF1: sockets, palette, pod, folded round, body, hinged parts.
"""
import sys
from pathlib import Path

import bpy

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import lm50
from meshfile import MeshFile

bpy.ops.wm.read_factory_settings(use_empty=True)
pod = lm50.build_pod()
round_ = lm50.build_munition()
round_.deploy(0)
bpy.context.view_layer.update()
out = MeshFile(b'LMF1', [lm50.tube_position(side) for side in (-1, 1)], lm50.COLOURS)
out.mesh(pod)
out.mesh(round_.root)
moving = {o for part, *_ in round_.hinges for o in [part, *part.children_recursive]}
out.mesh(round_.root, moving)
out.point(round_.prop.location)
out.put('B', len(round_.hinges))
for part, folded, opened, kind in round_.hinges:
    out.put('B', ('main', 'tail', 'blade').index(kind))
    out.point(part.matrix_world.translation)
    parent = part.parent.matrix_world.to_quaternion()
    out.rotation(parent @ folded)
    out.rotation(parent @ opened)
    out.mesh(part)
out.save(here / 'lm50.mesh')
