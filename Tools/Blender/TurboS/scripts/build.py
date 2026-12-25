"""Independent 992 Turbo S. Millimetre section book, metric export."""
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
        v=a.reshape(-1,3)@m[:3,:3].T+m[:3,3]
        return np.stack([-v[:,1],-v[:,0]-2.270,v[:,2]+.16],axis=1)
    arr=[coords(o) for o in obs]
    # Undo the measured 45 degree door pose for the studio views.
    for a in arr[60:]:
        a[:,:2]=a[:,:2]@np.array([[1,-1],[1,1]])/sqrt(2)+[.211186,-.775629]
    for o,a in zip(obs,arr):
        a[:,0]*=-1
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
    center=(s*.696,-1.71,.721)
    for angle,offset,span in [('lens',(.10,-1,.18),.595),('flank',(.96,-.38,.26),.64),('high',(.08,-.14,1),.69),('skim',(.87,-.47,-.28),.76)]:
        key=angle+side_id
        lamps.append(key)
        views[key]=((center[0]+s*offset[0],center[1]+offset[1],center[2]+offset[2]),center,span)
views.update(cabin=((.338,.204,1.079),(.218,-.55,.743),1.59),
             fender=((3.5,-3.12,1.92),(.697,-1.29,.571),1.65),
             low=((3.22,-4.1,.22),(0,-.18,.54),5.18),
             aft=((3.2,4.2,.26),(0,.22,.52),5.19),
             rearhub=((-1.63,2.73,.45),(-.86,1.26,.36),1.51),
             hub=((2.2,-2.36,.41),(.84,-1.2,.35),1.44))
details={
'nose':((2.1,-5,.82),(.615,-2.059,.362),1.12),
'quarter':((3.45,3.8,.72),(.635,2.095,.424),1.27),
'blade':((2.65,4.2,1.02),(.592,2.026,.755),1.05),
'vents':((.05,2.23,4.6),(0,1.864,.946),1.84),
'seat':((.114,-.34,1.064),(.34,.34,.853),1.20),
'mirrorL':((1.14,2.51,.99),(.912,-.27,.942),.44),
'arch':((2.14,-2.03,.33),(.903,-1.006,.54),.833)}
details['duct']=((3.2,-.89,.83),(.874,.789,.672),1.14)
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
        cam.data.clip_start={'seat':.41,'brace':.101,'mirrorL':2.57,'mirrorR':2.57}.get(name,.01)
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
        if i in (12,17,25,31,42,49,69):o.hide_render=True
        col=(.014,.018,.024)
        if i in (7,11,53,61,66):col=(.065,.31,.64)
        if i in (2,54,75,28):col=(.055,.10,.138)
        if i in (8,13,19,22,24,34,42,43,60,5):col=(.43,.47,.51)
        if i in (36,38,26,51,59,71,63):col=(.053,.06,.073)
        if i==10:col=(.72,.05,.01)
        if i==20:col=(.205,)*3
        if i==23:col=(.83,.93,1)
        if i in (15,16):col=(.68,.006,.009)
        m=bpy.data.materials.new(str(i))
        m.diffuse_color=(*col,1)
        m.roughness=.225 if i in (7,11,53,61) else .39
        m.metallic=.4
        o.data.materials.clear()
        o.data.materials.append(m)
    render('ref_',mainviews+lamps[:3])
    for i in [2,28,54,75,9]:obs[i].hide_render=True
    render('clear_ref_',mainviews+lamps[:3])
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
    print(file,sum(len(f)-2 for faces in data.values() for _,f,_ in faces),flush=True)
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
