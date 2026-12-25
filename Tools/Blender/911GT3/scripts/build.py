"""Blender 5 offline GT3 build. Use -t 6. Helpers share this build namespace.
A normal run measures the supplied model, renders both sets and audits the GLB.
The optional -- quick roundN mode only renders the new design for iteration.
"""
import bpy, os, sys,time,math,numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from math import *
start=time.time()
os.chdir(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0,os.getcwd())
os.makedirs('work',exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.threads_mode='FIXED'
sc.render.threads=6
bpy.ops.import_scene.gltf(filepath=os.path.abspath('ref/original.glb'))
obs=[o for o in sc.objects if o.type=='MESH']
def coords(o):
    a=np.empty(3*len(o.data.vertices),'f')
    o.data.vertices.foreach_get('co',a)
    m=np.array(o.matrix_world)
    return (a.reshape(-1,3)@m[:3,:3].T+m[:3,3])*100
arr=[coords(o) for o in obs]
for o,a in zip(obs,arr):
    o.parent=None
    o.matrix_world=Matrix.Identity(4)
    o.data.vertices.foreach_set('co',a.astype('f').ravel())
    o.data.update()
views={
'front':((4.3,-6,2.85),(0,-.08,.56),5.24),
'rear':((4.6,6.1,2.52),(0,.12,.58),5.25),
'side':((8,.04,.65),(0,.04,.65),5.26),
'face':((0,-7,.67),(0,0,.67),2.77),
'back':((0,7,.67),(0,0,.67),2.77),
'top':((0,.04,8),(0,.04,0),5.25),
'head':((1.65,-4.5,2.25),(.65,-1.73,.65),.98),
'tail':((2.3,4,1.52),(.56,2.12,.73),1.18),
'wheel':((4,-1.77,.86),(.78,-1.2,.35),1.51)}
def render(prefix,names=None,stripes=False):
    sc.render.engine='BLENDER_WORKBENCH'
    sc.render.resolution_x=1280
    sc.render.resolution_y=720
    sc.render.resolution_percentage=100
    sc.display.render_aa='FXAA'
    sh=sc.display.shading
    sh.light='MATCAP' if stripes else 'STUDIO'
    sh.studio_light='check_reflection_horizontal.exr' if stripes else 'studio.sl'
    sh.color_type='SINGLE' if stripes else 'MATERIAL'
    sh.show_cavity=not stripes
    sh.cavity_type='BOTH'
    sh.curvature_ridge_factor=1.2
    sh.curvature_valley_factor=1.3
    sh.show_object_outline=False
    sc.world=sc.world or bpy.data.worlds.new('Studio')
    sc.world.color=(.20,.23,.27)
    sc.view_settings.view_transform='Standard'
    cam=bpy.data.objects.new('Cam',bpy.data.cameras.new('Cam'))
    sc.collection.objects.link(cam)
    sc.camera=cam
    cam.data.type='ORTHO'
    for name in names or views:
        c,t,s=views[name]
        cam.location=c
        cam.rotation_euler=(Vector(t)-Vector(c)).to_track_quat('-Z','Y').to_euler()
        if name=='top':cam.rotation_euler=(0,0,pi/2)
        cam.data.ortho_scale=s
        sc.render.filepath=os.path.abspath('work/'+prefix+name+'.png')
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam,do_unlink=True)
def ref_render():
    for i,o in enumerate(obs):
        col={20:(.065,.31,.64),14:(.065,.31,.64),16:(.044,.08,.105),17:(.5,.008,.01),13:(.19,.21,.23),3:(.16,.16,.17),7:(.038,.045,.055)}.get(i,(.018,.021,.027))
        if i>=22:
            a=arr[i]
            col=(.13,.14,.155) if np.ptp(a,0)[2]<.59 else (.021,.022,.025)
            if 'Calliper' in o.name:col=(.68,.04,.01)
        m=bpy.data.materials.new(str(i))
        m.diffuse_color=(*col,1)
        m.roughness=.29 if i==20 else .43
        m.metallic=.35
        o.data.materials.clear()
        o.data.materials.append(m)
    render('ref_')
    for i in [15,16,17]:obs[i].hide_render=True
    render('clear_ref_')
    for i in [15,16,17]:obs[i].hide_render=False
    render('stripe_ref_',['front','rear'],True)
def run(file):
    exec(compile(open(file,encoding='utf-8-sig').read(),file,'exec'),globals())
if 'quick' not in sys.argv:ref_render()
run('survey.py')
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.threads_mode='FIXED'
sc.render.threads=6
for file in ('mesh.py','body.py','ends.py','features.py','trim.py','wheels.py','inside.py'):
    run(file)
counts=finish()
prefix=next((x for x in sys.argv if x.startswith('round')),'new')+'_'
render(prefix)
panes=[o for o in sc.objects if o.name.startswith('Glass_')]
for o in panes:o.hide_render=True
render('clear_'+prefix)
for o in panes:o.hide_render=False
render('stripe_'+prefix,['front','rear'],True)
run('export.py')
if 'quick' not in sys.argv:
    run('compare.py')
    run('report.py')
print('elapsed',time.time()-start)
