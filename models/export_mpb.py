"""models/mpb.py -> models/mpb.mesh, read by Mafat/Mpb/Model.cs. Runs with Blender's Python: python export_mpb.py [OUT]
Parts: for the plain bomb, then for the glide bomb: open fins, pushed in with lugs (pylon), pushed in without lugs (bay).
Then the right and the left wing, open, with the hinge as origin."""
import sys
from pathlib import Path

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
import mpb
from meshfile import MeshFile


def main(dest):
    out = MeshFile(b'MPB1', [mpb.WING_HINGE], mpb.COLOURS)
    for glide in (False, True):
        for carried, lugs in ((False, True), (True, True), (True, False)):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            root = mpb.build_body(glide, carried, lugs)
            bpy.context.view_layer.update()
            out.mesh(root)
    for side in (1, -1):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        root = mpb.build_wing(side)
        bpy.context.view_layer.update()
        out.mesh(root)
    out.save(dest)


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else Path(__file__).resolve().parent / 'mpb.mesh')
