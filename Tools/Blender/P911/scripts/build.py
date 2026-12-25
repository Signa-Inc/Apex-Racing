"""Blender 5 offline 991 build. Use -t 4. Helpers share this build namespace.
A normal run renders both sets and audits the GLB. Geometry is built only
from the local section book, independently of the comparison rendering.
The optional -- quick roundN mode only renders the new design for iteration.
"""
import os
for env in ('OPENBLAS_NUM_THREADS','MKL_NUM_THREADS','OMP_NUM_THREADS'):
    os.environ[env]='1'
import bpy, sys,time,math,numpy as np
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
sc.render.threads=4
if 'quick' not in sys.argv and 'cached' not in sys.argv:
    # Reference scene is destroyed before any export geometry is created.
    bpy.ops.import_scene.gltf(filepath=os.path.abspath('ref/original.glb'))
    obs=[o for o in sc.objects if o.type=='MESH']
    def coords(o):
        a=np.empty(3*len(o.data.vertices),'f')
        o.data.vertices.foreach_get('co',a)
        m=np.array(o.matrix_world)
        return (a.reshape(-1,3)@m[:3,:3].T+m[:3,3])+[.01528,.05335,.63250]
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
'wheel':((4,-1.77,.86),(.78,-1.2,.35),1.51)}
mainviews=['front','face','rear','back','side','top','wheel','cabin']
lamps=[]
for side_id,s in [('L',1),('R',-1)]:
    center=(s*.683,-1.683,.675)
    for angle,offset,span in [('lens',(.10,-1,.18),.595),('flank',(.96,-.38,.26),.64),('high',(.08,-.14,1),.69),('skim',(.87,-.47,-.28),.76)]:
        key=angle+side_id
        lamps.append(key)
        views[key]=((center[0]+s*offset[0],center[1]+offset[1],center[2]+offset[2]),center,span)
views.update(cabin=((.362,.247,1.036),(.237,-.55,.687),1.59),
             fender=((3.5,-3.12,1.92),(.697,-1.29,.571),1.65),
             low=((3.22,-4.1,.22),(0,-.18,.54),5.18),
             aft=((3.2,4.2,.26),(0,.22,.52),5.19),
             rearhub=((-1.63,2.73,.45),(-.86,1.26,.36),1.51),
             hub=((2.2,-2.36,.41),(.84,-1.2,.35),1.44))
details={
'nose':((2.1,-5,.82),(.598,-2.015,.307),.97),
'quarter':((3.45,3.8,.72),(.68,1.94,.37),1.1),
'blade':((2.65,4.2,1.02),(.586,1.96,.68),.88),
'vents':((.05,2.23,4.6),(0,1.789,.972),1.27),
'seat':((.13,-.24,1.069),(.355,.424,.842),1.035),
'mirrorL':((1.14,2.51,.99),(.89,-.21,.89),.36),
'arch':((2.14,-2.03,.33),(.903,-1.006,.54),.833)}
views.update(details)
mainviews+=list(details)
def render(prefix,names=None,stripes=False,green=False):
    sc.render.engine='BLENDER_WORKBENCH'
    sc.render.resolution_x=1280
    sc.render.resolution_y=720
    sc.render.resolution_percentage=100
    sc.display.render_aa='FXAA'
    sh=sc.display.shading
    sh.show_backface_culling=True
    sh.light='MATCAP' if stripes else 'STUDIO'
    sh.studio_light='check_reflection_horizontal.exr' if stripes else 'studio.sl'
    sh.color_type='SINGLE' if stripes else 'MATERIAL'
    sh.show_cavity=not stripes
    sh.cavity_type='BOTH'
    sh.curvature_ridge_factor=1.2
    sh.curvature_valley_factor=1.3
    sh.show_object_outline=False
    sc.world=sc.world or bpy.data.worlds.new('Studio')
    sc.world.color=(0,1,0) if green else (.20,.23,.27)
    sc.render.image_settings.file_format='PNG'
    sc.render.image_settings.compression=15
    sc.render.dither_intensity=0
    sc.view_settings.view_transform='Standard'
    cam=bpy.data.objects.new('Cam',bpy.data.cameras.new('Cam'))
    sc.collection.objects.link(cam)
    sc.camera=cam
    cam.data.type='ORTHO'
    for name in names or views:
        c,t,s=views[name]
        cam.location=c
        cam.data.type='PERSP' if name=='cabin' or name in lamps else 'ORTHO'
        sc.display.render_aa='8' if green or 'quick' not in sys.argv else 'FXAA'
        cam.data.clip_start={'seat':.41,'brace':.101,'mirrorL':2.46,'mirrorR':2.46}.get(name,.01)
        cam.data.lens=36*(Vector(t)-Vector(c)).length/s
        cam.rotation_euler=(Vector(t)-Vector(c)).to_track_quat('-Z','Y').to_euler()
        if name=='top':cam.rotation_euler=(0,0,pi/2)
        cam.data.ortho_scale=s
        sc.render.filepath=os.path.abspath('work/'+prefix+name+'.png')
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam,do_unlink=True)

def run(file):
    exec(compile(open(file,encoding='utf-8-sig').read(),file,'exec'),globals())
def ref_render():
    for i,o in enumerate(obs):
        if i in (3,4,5,12,36,42,43):
            o.hide_render=True
        col=(.017,.021,.027)
        if i in (24,25,33,39):col=(.065,.31,.64)
        if i in (0,1,28,17,23):col=(.054,.094,.124)
        if i in (8,29,14,20,40,37,38):col=(.43,.47,.51)
        if i in (11,32):col=(.68,.04,.01)
        if i in (15,21,18):col=(.83,.93,1)
        if i==26:col=(.68,.006,.009)
        m=bpy.data.materials.new(str(i))
        m.diffuse_color=(*col,1)
        m.roughness=.24 if i in (24,25,33,39) else .39
        m.metallic=.4
        o.data.materials.clear()
        o.data.materials.append(m)
    render('ref_',mainviews+lamps[:3])
    for i in [0,1,28,17,23]:obs[i].hide_render=True
    render('clear_ref_',mainviews+lamps[:3])
    for i in [0,1,28,17,23]:obs[i].hide_render=False
    render('stripe_ref_',['fender'],True)
    print('reference elapsed',time.time()-start,flush=True)
if 'quick' not in sys.argv and 'cached' not in sys.argv:ref_render()
if 'refs' in sys.argv:sys.exit(0)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.threads_mode='FIXED'
sc.render.threads=4
for file in ('mesh.py','body.py','ends.py','optics.py','trim.py','wheels.py','inside.py'):
    run(file)
run('audit.py')
counts=finish()
prefix=next((x for x in sys.argv if x.startswith('round')),'new')+'_'
quick='quick' in sys.argv
checks=mainviews+lamps[:3]
if not quick:
    assert not any(contacts.values()),contacts
    run('export.py')
render(prefix,checks)
panes=[o for o in sc.objects if o.name.startswith('Glass_')]
for o in panes:o.hide_render=True
render('clear_'+prefix,checks)
render('green_'+prefix,['low','aft','hub','rearhub','face','side','back','arch','quarter','nose']+lamps,green=True)
for o in panes:o.hide_render=False
render('stripe_'+prefix,['fender'],True)
exec(open('compare.py').read().split('def envelope')[0])
def tile(keys,scale=3):
    return np.hstack([readpic(k)[::scale,::scale] for k in keys])
run('review.py')
run('visibility.py')
if not quick:
    run('compare.py')
    run('report.py')
print('elapsed',time.time()-start)
