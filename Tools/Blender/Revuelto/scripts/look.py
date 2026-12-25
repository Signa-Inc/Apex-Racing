import bpy,sys,os,math
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.abspath(a[0])) if a[0].endswith('glb') else bpy.ops.wm.open_mainfile(filepath=os.path.abspath(a[0]))
sc=bpy.context.scene; ms=[o for o in sc.objects if o.type=='MESH']; P=[o.matrix_world@Vector(c) for o in ms for c in o.bound_box]; print('BOX',[round(min(p[i] for p in P),3) for i in range(3)],[round(max(p[i] for p in P),3) for i in range(3)])
for o in ms: Q=[o.matrix_world@Vector(c) for c in o.bound_box]; print(o.name,len(o.data.polygons),[m.name for m in o.data.materials],[round(min(p[i] for p in Q),2) for i in range(3)],[round(max(p[i] for p in Q),2) for i in range(3)])
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.6,.65,.72,1); w.node_tree.nodes['Background'].inputs[1].default_value=.7
s=bpy.data.lights.new('s','SUN'); s.energy=2.5; so=bpy.data.objects.new('s',s); so.rotation_euler=(.7,.3,.6); sc.collection.objects.link(so)
c=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',c); sc.collection.objects.link(co); sc.camera=co; c.clip_start=.01
sc.render.engine='BLENDER_EEVEE' if 'BLENDER_EEVEE' in [i.identifier for i in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
sc.eevee.taa_render_samples=8; sc.render.resolution_x=960; sc.render.resolution_y=540; sc.view_settings.view_transform='AgX'
V={'seam':((1.6,2.6,1.7),(.72,1.6,.98),90),'f34':((-4.2,-5,1.8),(0,-.1,.6),50),'r34':((4.2,5,1.9),(0,.2,.6),50),'side':((-9,0,.8),(0,0,.65),70),'front':((0,-9,.9),(0,0,.65),85),'rear':((0,9,.9),(0,0,.65),85),'top':((0,0,9),(0,0,0),70),'lamp':((-1.1,-3.0,1.0),(-.55,-1.85,.55),50),'wheel':((-2.6,-1.6,.6),(-.85,-1.0,.35),50),'rw':((2.0,3.0,1.35),(.6,1.6,.85),45),'win':((-2.6,-1.0,1.5),(-.3,.3,.95),45),'drv2':((.36,.42,1.17),(.28,-.6,.95),20),'drv':((.36,.32,1.05),(.30,-.6,.85),18),'cowl':((-1.2,-1.9,1.7),(-.2,-.5,.9),45),'low':((-3,-3.4,.25),(0,-.6,.45),50),'deck':((1.2,3.0,2.2),(.2,1.2,.6),50),'nose':((-.9,-4.6,.7),(-.35,-2.1,.38),75),'tail':((1.2,4.4,1.1),(.35,2.0,.60),60),'hood':((0,-3.3,1.9),(0,-1.2,.75),45)}
for k in a[2:] or V:
    p,t,f=V[k]; co.location=p; co.rotation_euler=(Vector(t)-Vector(p)).to_track_quat('-Z','Y').to_euler() if k!='top' else (0,0,math.pi/2); c.lens=f; sc.render.filepath=os.path.abspath(a[1]+'_'+k+'.png'); bpy.ops.render.render(write_still=True)
