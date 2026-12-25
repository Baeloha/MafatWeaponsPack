"""blender -b --factory-startup --python-exit-code 1 -P models/export_caracal.py

TPM1: sockets (roll section, ball inside it), palette, body, roll section, ball."""
import sys
from pathlib import Path

import bpy

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import caracal
from meshfile import MeshFile

bpy.ops.wm.read_factory_settings(use_empty=True)
parts = [caracal.build_body(), caracal.build_roll(), caracal.build_ball()]
bpy.context.view_layer.update()
out = MeshFile(b'TPM1', [caracal.ROLL_AT, caracal.BALL_AT], caracal.COLOURS)
for part in parts:
    out.mesh(part)
out.save(here / 'caracal.mesh')
