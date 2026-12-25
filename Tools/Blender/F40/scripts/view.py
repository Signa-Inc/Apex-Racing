# рендер с одних и тех же камер: view.py -- файл.glb папка_вывода [вид…]
import bpy,sys,math,os
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; src,out=a[:2]; want=a[2:]
bpy.ops.wm.read_factory_settings(use_empty=True)
if src.endswith('.blend'): bpy.ops.wm.open_mainfile(filepath=src)
else: bpy.ops.import_scene.gltf(filepath=src)
sc=bpy.context.scene
me=[o for o in sc.objects if o.type=='MESH']
lo=Vector((1e9,)*3); hi=Vector((-1e9,)*3)
for o in me:
    for c in o.bound_box:
        p=o.matrix_world@Vector(c)
        lo=Vector(map(min,lo,p)); hi=Vector(map(max,hi,p))
print('BOUNDS',lo,hi,'tris',sum(len(o.data.loop_triangles) if o.data.calc_loop_triangles() is None else 0 for o in me),'objs',len(me))
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; n=w.node_tree.nodes; l=w.node_tree.links
tc=n.new('ShaderNodeTexCoord'); sep=n.new('ShaderNodeSeparateXYZ'); ramp=n.new('ShaderNodeValToRGB'); l.new(tc.outputs['Generated'],sep.inputs[0]); l.new(sep.outputs['Z'],ramp.inputs[0])
mr=n.new('ShaderNodeMapRange'); mr.inputs[1].default_value=-1; l.new(sep.outputs['Z'],mr.inputs[0]); l.new(mr.outputs[0],ramp.inputs[0])
e=ramp.color_ramp.elements; e[0].position=.49; e[0].color=(.05,.05,.055,1); e[1].position=.52; e[1].color=(.55,.6,.68,1)
for p,c in ((.72,(.5,.55,.62,1)),(.76,(2.2,2.2,2.2,1)),(.84,(2.2,2.2,2.2,1)),(.88,(.4,.45,.5,1))):
    x=e.new(p); x.color=c
l.new(ramp.outputs[0],n['Background'].inputs[0]); n['Background'].inputs[1].default_value=.8
s=bpy.data.lights.new('s','SUN'); s.energy=2.5; s.angle=.1; so=bpy.data.objects.new('s',s); so.rotation_euler=(.7,.3,.6); sc.collection.objects.link(so)
bpy.ops.mesh.primitive_plane_add(size=40,location=(0,0,lo.z)); g=bpy.context.object; gm=bpy.data.materials.new('g'); gm.use_nodes=True; gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.12,.12,.125,1); gm.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.6; g.data.materials.append(gm)
cam=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co
sc.render.engine='BLENDER_EEVEE' if 'BLENDER_EEVEE' in [i.identifier for i in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
sc.eevee.taa_render_samples=16; sc.render.resolution_x=1280; sc.render.resolution_y=720; sc.view_settings.view_transform='AgX'
V={'front34':((-4.2,-5.0,1.7),(0,-.1,.5),50),'rear34':((4.2,5.0,1.9),(0,.2,.5),50),'side':((-9,0,.75),(0,0,.55),70),'front':((0,-9,.9),(0,0,.5),85),'rear':((0,9,.9),(0,0,.5),85),'top':((0,-.01,11),(0,0,0),75),
 'lamp':((-1.6,-3.4,1.0),(-.55,-1.9,.5),70),'tail':((1.5,3.9,1.0),(.4,2.1,.6),70),'wheel':((-3.0,-1.6,.5),(-.8,-1.2,.33),60),'fin':((4.0,2.6,1.3),(.9,1.6,.7),75),'deck':((1.6,3.6,2.2),(0,1.75,.8),60),'door':((-3.6,-.2,.9),(-.8,.35,.55),55),'cabin':((-2.6,-1.2,1.7),(0,-.1,.75),50)}
out=os.path.abspath(out); os.makedirs(out,exist_ok=True)
for k,(p,t,f) in V.items():
    if want and k not in want: continue
    co.location=p; co.rotation_euler=(Vector(t)-Vector(p)).to_track_quat('-Z','Y').to_euler(); cam.lens=f
    if k=='top': co.rotation_euler=(0,0,0)
    sc.render.filepath=f'{out}/{k}.png'; bpy.ops.render.render(write_still=True)
