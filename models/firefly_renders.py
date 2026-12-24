"""blender -b --factory-startup -P models/firefly_renders.py -- OUTDIR : pictures of the Firefly for approval. No game models."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import firefly as ff
import lm50 as kit

out = Path(sys.argv[-1])


def start(sky, strength, ground=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = 'BLENDER_EEVEE'
    s.render.resolution_x, s.render.resolution_y = 1600, 900
    s.view_settings.view_transform = 'AgX'
    w = bpy.data.worlds.new('w')
    s.world = w
    w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (*sky, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = strength
    if ground is not None:
        bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, ground))
        m = bpy.data.materials.new('floor')
        m.use_nodes = True
        m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.30, 0.31, 0.32, 1)
        m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.8
        bpy.context.object.data.materials.append(m)
    return s


def light(at, to, power, size, colour=(1, 1, 1)):
    d = bpy.data.lights.new('l', 'AREA')
    d.energy, d.size, d.color = power, size, colour
    o = bpy.data.objects.new('l', d)
    bpy.context.collection.objects.link(o)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()


def shoot(name, at, to, lens):
    c = bpy.data.cameras.new('c')
    c.lens = lens
    o = bpy.data.objects.new('c', c)
    bpy.context.collection.objects.link(o)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()
    s = bpy.context.scene
    s.camera = o
    s.render.filepath = str(out / name)
    bpy.ops.render.render(write_still=True)


def studio():
    light((3, 3, 4), (0, 0, 0), 260, 3)
    light((-4, 1, 2), (0, 0, 0), 120, 3, (0.8, 0.9, 1))
    light((0, -4, 3), (0, 0, 0), 90, 2)


# 1: rack with both missiles, as it hangs under the wing
start((0.55, 0.6, 0.66), 0.5, -1.1)
studio()
ff.build_rack()
for side in (-1, 1):
    ff.build_missile().location = ff.socket(side)
shoot('1_rack.png', (2.1, 2.3, 0.35), (0, 0.02, -0.2), 58)

# 2: one missile from the side, and one with the nose open
start((0.55, 0.6, 0.66), 0.5, -0.75)
studio()
ff.build_missile().location = (0, 0, 0.28)
body = ff.build_body()
body.location = (0, -0.12, -0.28)
for side in (-1, 1):
    n = ff.build_nose(side)
    n.location = (side * 0.15, 0.10, -0.28)
    n.rotation_euler = (0, 0, -side * math.radians(16))
c = ff.build_canister()
c.location = (0, 0.42, -0.28)
c.rotation_euler = (math.radians(90), 0, 0)
shoot('2_closed_and_open.png', (3.0, 1.1, 0.75), (0, 0.02, 0.0), 52)

# 3: burning under the parachute, at night
s = start((0.006, 0.010, 0.022), 1.0)
ff.build_canister()
ff.build_canopy()
ember = bpy.data.materials['FF_ember'].node_tree.nodes['Principled BSDF']
ember.inputs['Emission Color'].default_value = (1, 0.86, 0.55, 1)
ember.inputs['Emission Strength'].default_value = 400
d = bpy.data.lights.new('flare', 'POINT')
d.energy, d.color, d.shadow_soft_size = 2600, (1, 0.9, 0.7), 0.05
o = bpy.data.objects.new('flare', d)
bpy.context.collection.objects.link(o)
o.location = (0, 0, -0.45)
light((6, -8, 9), (0, 0, 5), 160, 4, (0.6, 0.7, 1))
shoot('3_flare_and_parachute.png', (9.0, -13.8, 0.4), (0, 0, 2.9), 38)
