"""blender -b --factory-startup -P models/icon_lm50.py -- OUT.png (2048x1024) : LM-50 line drawing in the style of the game's weapon icons."""
import bpy, sys, math
from mathutils import Vector
import os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import lm50
out=sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
m=lm50.build_munition(); m.deploy(1); m.prop.rotation_euler=(0,math.radians(90),0)   # blades upright
bpy.context.view_layer.update()
pts=[o.matrix_world@v.co for o in m.root.children_recursive if o.type=='MESH' for v in o.data.vertices]
lo=[min(p[i] for p in pts) for i in range(3)]; hi=[max(p[i] for p in pts) for i in range(3)]; print('bounds',lo,hi)
for mat in bpy.data.materials:
    mat.use_nodes=True; t=mat.node_tree; t.nodes.clear()
    e=t.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(0,0,0,1)
    t.links.new(e.outputs[0],t.nodes.new('ShaderNodeOutputMaterial').inputs[0])
w=bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(0,0,0,1)
c=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',c); s.collection.objects.link(co); s.camera=co
c.type='ORTHO'; c.ortho_scale=max((hi[1]-lo[1])/0.86,(hi[2]-lo[2])*2/0.88)
co.location=(-20,(lo[1]+hi[1])/2,(lo[2]+hi[2])/2); co.rotation_euler=(math.radians(90),0,math.radians(-90))   # seen from its left: nose to the left
s.render.engine='BLENDER_EEVEE'; s.render.resolution_x,s.render.resolution_y=2048,1024; s.view_settings.view_transform='Standard'
s.render.use_freestyle=True; s.render.line_thickness_mode='ABSOLUTE'
fs=bpy.context.view_layer.freestyle_settings; fs.crease_angle=math.radians(135)
ls=fs.linesets[0] if fs.linesets else fs.linesets.new('l')
if ls.linestyle is None: ls.linestyle=bpy.data.linestyles.new('l')
for a in ('silhouette','border','crease','external_contour'): setattr(ls,'select_'+a,True)
ls.select_material_boundary=True
ls.linestyle.color=(1,1,1); ls.linestyle.thickness=7
s.render.filepath=out; s.render.image_settings.file_format='PNG'; bpy.ops.render.render(write_still=True)
