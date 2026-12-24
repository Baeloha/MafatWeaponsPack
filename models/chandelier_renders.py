"""blender -b --factory-startup -P models/chandelier_renders.py -- OUTDIR : pictures of the Chandelier for approval. No game models."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
src = (Path(__file__).resolve().parent / 'firefly_renders.py').read_text().split('# 1: rack')[0]
exec(src)  # start, light, shoot, studio
import chandelier as ch

# 1: as it hangs on the aircraft (fins folded), and in flight (fins out)
start((0.55, 0.6, 0.66), 0.5, -0.75)
studio()
ch.build_bomb(True).location = (0.32, 0.1, -0.05)
ch.build_bomb(False).location = (-0.42, -0.1, 0.18)
shoot('1_closed.png', (3.6, 2.7, 1.5), (-0.03, 0.0, 0.02), 50)

# 2: opening
start((0.55, 0.6, 0.66), 0.5, -0.95)
studio()
tail = ch.build_tail()
tail.location = (0, -0.42, 0)
for i in range(4):
    fin = ch.build_fin()
    fin.parent = tail
    fin.matrix_local = ch.fin_at(i, False)
for side in (-1, 1):
    s = ch.build_shell(side)
    s.location = (side * 0.34, 0.05, 0.02)
    s.rotation_euler = (0, side * math.radians(14), -side * math.radians(7))
for i in range(3):
    c = ff.build_canister()
    c.location = (0, -0.42 + 0.60 * i, 0.02)
    c.rotation_euler = (math.radians(90), 0, 0)
shoot('2_opening.png', (2.7, 2.5, 2.5), (0, 0.0, -0.05), 48)

# 3: the strip at night (brought together: 20 m apart instead of 1 km)
s = start((0.006, 0.010, 0.022), 1.0, -26)
bpy.data.objects['Plane'].scale = (40, 40, 1)
for i, y in enumerate((-14, 6, 26)):
    ff.build_canister().location = (0, y, 0)
    ff.build_canopy().location = (0, y, 0)
    d = bpy.data.lights.new('flare', 'POINT')
    d.energy, d.color, d.shadow_soft_size = 26000, (1, 0.9, 0.7), 0.05
    o = bpy.data.objects.new('flare', d)
    bpy.context.collection.objects.link(o)
    o.location = (0, y, -0.45)
ember = bpy.data.materials['FF_ember'].node_tree.nodes['Principled BSDF']
ember.inputs['Emission Color'].default_value = (1, 0.86, 0.55, 1)
ember.inputs['Emission Strength'].default_value = 400
shoot('3_strip.png', (34, -40, 4), (0, 6, -5), 38)
