"""python models/export_dragon.py   (or blender -b --factory-startup --python-exit-code 1 -P models/export_dragon.py)

DRG1: 6 sockets (the missiles' places in the pallet), palette, then the parts Pallet, RoundFolded, Body, WingRight, WingLeft, Canopy.
Origins: the middle of the pallet's six cells, the middle of the missile, each wing's hinge, and the pallet's tail plate for the canopy."""
import sys
from pathlib import Path

import bpy

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import dragon
from meshfile import MeshFile

bpy.ops.wm.read_factory_settings(use_empty=True)
parts = [dragon.build_pallet(), dragon.build_round(0), dragon.build_missile(), dragon.build_wing(1), dragon.build_wing(-1), dragon.build_canopy()]
for part, name in zip(parts, ('Pallet', 'RoundFolded', 'Body', 'WingRight', 'WingLeft', 'Canopy')):
    part.name = name
bpy.context.view_layer.update()
for part in parts:
    pts = [o.matrix_world @ v.co for o in part.children_recursive if o.type == 'MESH' for v in o.data.vertices]
    print(part.name, *(f'{n} {min(p[k] for p in pts):.2f}..{max(p[k] for p in pts):.2f}' for k, n in enumerate('XYZ')))
out = MeshFile(b'DRG1', dragon.SOCKETS, dragon.COLOURS)
for part in parts:
    out.mesh(part)
out.save(here / 'dragon.mesh')
