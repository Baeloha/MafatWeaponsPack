"""python dragon_renders.py OUTDIR [picture numbers]: pictures of the Dragon for approval. No game models."""
import sys
from math import radians
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
src = (Path(__file__).resolve().parent / 'caracal_renders.py').read_text().split('\nstart()')[0]
args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
sys.argv = [sys.argv[0], args[0]]
exec(src.replace('import caracal as pod', ''))  # start, shoot
import dragon

want = args[1:] or list('12345')


def loaded(skip=()):
    p = dragon.build_pallet()
    for i, at in enumerate(dragon.SOCKETS):
        if i not in skip:
            m = dragon.build_round(0)
            m.parent = p
            m.location = at
    return p


def scene(floor):
    start()
    bpy.data.objects['Plane'].location.z = floor
    for o in bpy.data.objects:
        if o.type == 'LIGHT':
            o.location *= 1.7
            o.data.energy *= 4


if '1' in want:
    scene(dragon.FLOOR)
    loaded()
    shoot('1_pallet.png', (5.6, 8.0, 2.6), (0, 0.1, -0.15), 46)
if '2' in want:
    scene(-0.75)
    dragon.build_round(1)
    shoot('2_missile.png', (3.6, 5.0, 1.3), (0, 0.05, 0), 52)
if '5' in want:
    scene(-0.75)
    dragon.build_round(0)
    shoot('5_folded.png', (3.4, 3.7, 0.75), (0, 0.15, 0), 50)
if '3' in want:
    scene(dragon.FLOOR)
    loaded()
    shoot('3_parachute_end.png', (-5.6, -8.2, 2.6), (0, -0.2, -0.15), 46)
if '4' in want:
    start()
    bpy.data.objects['Plane'].hide_render = True
    for o in list(bpy.data.objects):
        if o.type == 'LIGHT':
            bpy.data.objects.remove(o)
    d = bpy.data.lights.new('sun', 'SUN')
    d.energy, d.angle = 4, 0.02
    s = bpy.data.objects.new('sun', d)
    bpy.context.collection.objects.link(s)
    s.rotation_euler = (radians(48), 0, radians(35))
    p = loaded((3, 4, 5, 2))
    c = dragon.build_canopy()
    c.parent = p
    c.location = (0, dragon.REAR, 0)
    p.rotation_euler = (radians(-90), 0, 0)
    for k, at, tilt, side in ((0.0, (0.76, -0.4, -4.6), -88, 0), (0.45, (-1.2, 1.2, -8.6), -70, -8), (1, (-0.4, 5.2, -11.6), -36, 6), (1, (1.0, 12.4, -11.2), 12, 0)):
        m = dragon.build_round(k)
        m.location, m.rotation_euler = at, (radians(tilt), 0, radians(side))
    bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y = 1080, 1280
    for link in list(bpy.context.scene.world.node_tree.links):
        if link.to_socket.name == 'Color' and link.to_node.type == 'BACKGROUND':
            bpy.context.scene.world.node_tree.links.remove(link)
    b = next(n for n in bpy.context.scene.world.node_tree.nodes if n.type == 'BACKGROUND')
    b.inputs[0].default_value, b.inputs[1].default_value = (0.20, 0.36, 0.62, 1), 0.9
    shoot('4_drop.png', (60, 14, -3), (0, 5.5, 3.6), 52)
