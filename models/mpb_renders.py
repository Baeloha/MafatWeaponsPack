"""python mpb_renders.py OUTDIR [picture numbers]: pictures of the two bombs for approval. No game models."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
src = (Path(__file__).resolve().parent / 'caracal_renders.py').read_text().split('\nstart()')[0]
args = sys.argv[1:]
sys.argv = [sys.argv[0], args[0]]
exec(src.replace('import caracal as pod', ''))  # start, shoot
import mpb

want = args[1:] or list('1234')


def scene():
    start()
    bpy.data.objects['Plane'].location.z = -0.75
    for o in bpy.data.objects:
        if o.type == 'LIGHT':
            o.location *= 1.6
            o.data.energy *= 3.5


def bounds(root):
    bpy.context.view_layer.update()
    p = [o.matrix_world @ v.co for o in root.children_recursive if o.type == 'MESH' for v in o.data.vertices]
    print(root.name, *(f'{n} {min(q[i] for q in p):.2f}..{max(q[i] for q in p):.2f}' for i, n in enumerate('XYZ')))


if '1' in want:
    scene()
    a, b = mpb.build(False), mpb.build(True, 0)
    bounds(a), bounds(b)
    a.location.x, b.location.x = 0.75, -0.75
    shoot('1_both.png', (4.3, 4.9, 1.7), (0, -0.05, -0.12), 47)
if '2' in want:
    scene()
    bounds(mpb.build(True, 1))
    shoot('2_glide_open.png', (3.0, 4.4, 3.3), (0, -0.10, -0.12), 46)
if '3' in want:
    scene()
    a, b = mpb.build(False), mpb.build(True, 0)
    a.location.z, b.location.z = 0.55, -0.35
    bpy.data.objects['Plane'].location.z = -0.95
    shoot('3_side.png', (8.5, 0.0, 0.25), (0, 0, 0.05), 68)
if '4' in want:
    scene()
    a, b = mpb.build(False), mpb.build(True, 0)
    a.location, b.location = (0.42, 0.30, 0), (-0.42, 0, 0)
    shoot('4_noses.png', (1.7, 4.2, 0.55), (0, 1.35, -0.03), 62)
if '5' in want:                                # one bay section, four of each
    scene()
    for i, (x, z) in enumerate(mpb.STACK):
        for glide, at in ((False, 0.85), (True, -0.85)):
            o = mpb.build(glide, 0, True, False)
            o.location = (at + x, 0, z)
            if i in (0, 3): bounds(o)
    shoot('5_bay_stack.png', (4.4, 6.0, 2.2), (0, 0.1, 0), 47)
if '6' in want:                                # the Darkreach's full load where it hangs, without the aircraft
    scene()
    bpy.data.objects['Plane'].location.z = -1.4
    first = mpb.build(False, 0, True, False)
    first.location = (0, 0, -900)
    spots = [(sx * 0.97 + x, y, z) for sx in (-1, 1) for y in (1.48, -3.08) for x, z in mpb.STACK]
    spots += [(sx * 3.43 + x, -0.86 + y, -0.36) for sx in (-1, 1) for y in (1.95, -1.95) for x in (-mpb.PITCH_X / 2, mpb.PITCH_X / 2)]
    print('bombs', len(spots))
    for at in spots:
        root = mpb.empty('bomb')
        for o in first.children:
            c = o.copy()
            bpy.context.collection.objects.link(c)
            c.parent = root
        root.location = at
    shoot('6_darkreach_load.png', (7.5, 11.5, 6.5), (0, -0.9, -0.3), 42)
