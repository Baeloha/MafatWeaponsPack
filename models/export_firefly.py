"""blender -b --factory-startup --python-exit-code 1 -P models/export_firefly.py

FFM1: sockets, palette, rack, stowed missile, body, nose halves, canister, canopy."""
import sys
from pathlib import Path

import bpy

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import firefly
from meshfile import MeshFile

bpy.ops.wm.read_factory_settings(use_empty=True)
parts = [firefly.build_rack(), firefly.build_missile(), firefly.build_body(), firefly.build_nose(-1), firefly.build_nose(1), firefly.build_canister(), firefly.build_canopy()]
bpy.context.view_layer.update()
out = MeshFile(b'FFM1', [firefly.socket(s) for s in (-1, 1)], firefly.COLOURS)
for part in parts:
    out.mesh(part)
out.save(here / 'firefly.mesh')
