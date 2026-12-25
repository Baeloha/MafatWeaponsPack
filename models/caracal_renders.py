"""blender -b --factory-startup -P models/pod_renders.py -- OUTDIR : pictures of the targeting pod for approval. No game models."""
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import caracal as pod

out = Path(sys.argv[-1])


def start():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.device = 'CPU'
    s.cycles.samples = 24
    s.cycles.use_denoising = True
    s.render.resolution_x, s.render.resolution_y = 1280, 720
    s.view_settings.view_transform = 'AgX'
    s.world = w = bpy.data.worlds.new('w')
    w.use_nodes = True
    b = w.node_tree.nodes.get('Background') or w.node_tree.nodes.new('ShaderNodeBackground')
    b.inputs[0].default_value, b.inputs[1].default_value = (0.55, 0.6, 0.66, 1), 0.6
    sky, at = w.node_tree.nodes.new('ShaderNodeTexGradient'), w.node_tree.nodes.new('ShaderNodeTexCoord')
    turn, ramp = w.node_tree.nodes.new('ShaderNodeMapping'), w.node_tree.nodes.new('ShaderNodeValToRGB')
    turn.inputs['Rotation'].default_value = (0, 1.5708, 0)
    ramp.color_ramp.elements[0].color, ramp.color_ramp.elements[1].color = (0.75, 0.80, 0.86, 1), (0.22, 0.36, 0.62, 1)
    link = w.node_tree.links.new
    link(at.outputs['Generated'], turn.inputs['Vector'])
    link(turn.outputs['Vector'], sky.inputs['Vector'])
    link(sky.outputs['Color'], ramp.inputs['Fac'])
    link(ramp.outputs['Color'], b.inputs[0])
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -0.95))
    m = bpy.data.materials.new('floor')
    m.use_nodes = True
    p = m.node_tree.nodes['Principled BSDF']
    p.inputs['Base Color'].default_value, p.inputs['Roughness'].default_value = (0.30, 0.31, 0.32, 1), 0.8
    bpy.context.object.data.materials.append(m)
    for at, power, size, colour in (((3, 3, 4), 260, 3, (1, 1, 1)), ((-4, 1, 2), 120, 3, (0.8, 0.9, 1)), ((0.5, 5, 1.0), 60, 1.5, (1, 1, 1)), ((0, -4, 3), 90, 2, (1, 1, 1))):
        d = bpy.data.lights.new('l', 'AREA')
        d.energy, d.size, d.color = power, size, colour
        o = bpy.data.objects.new('l', d)
        bpy.context.collection.objects.link(o)
        o.location = at
        o.rotation_euler = (Vector((0, 0, -0.2)) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()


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


start()
pod.build_pod(0, -8)
shoot('1_pod.png', (1.75, 2.75, -0.05), (0, 0.0, -0.27), 52)
shoot('2_side.png', (4.6, 0.0, -0.15), (0, 0.0, -0.27), 62)
start()
pod.build_pod(-20, -22)
shoot('3_sensor_ball.png', (0.62, 2.0, -0.62), (0, 0.84, -0.27), 62)
