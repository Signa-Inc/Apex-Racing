"""Blender 5 offline GT3 build. Use -t 4. Helpers share this build namespace.
A normal run measures the supplied model, renders both sets and audits the GLB.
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
mainviews=['front','face','rear','back','side','top','wheel','cabin']
lamps=[]
for side_id,s in [('L',1),('R',-1)]:
    center=(s*.696,-1.686,.681)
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
'duct':((.8,-5,.235),(.62,-2.03,.286),.64),
'quarter':((3.45,3.8,.72),(.696,2.035,.365),1.1),
'diffuser':((.55,5,.029),(0,2.21,.294),1.66),
'blade':((2.65,4.2,1.02),(.637,2.048,.748),.88),
'lip':((.93,4.1,1.23),(0,2.142,.859),1.42),
'vents':((.05,2.23,4.6),(0,1.789,.972),1.27),
'seat':((.13,-.24,1.069),(.355,.424,.842),1.035),
'brace':((.03,.53,1.03),(0,.86,.956),1.47),
'slot':((.94,-3.51,1.83),(.225,-1.936,.626),.76),
'door':((4,-.79,1.07),(.84,-.04,.571),1.57),
'panel':((1.82,-3.43,1.73),(.592,-1.878,.553),.93),
'mirrorL':((1.14,2.51,.99),(.91,-.223,.92),.36),
'mirrorR':((-1.14,2.51,.99),(-.91,-.223,.92),.36),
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
        sc.display.render_aa='8' if name in ['front','rear','face','back','side','top'] and not green and 'ref' not in prefix else 'FXAA'
        cam.data.clip_start={'seat':.41,'brace':.101,'mirrorL':2.48,'mirrorR':2.48}.get(name,.01)
        cam.data.lens=36*(Vector(t)-Vector(c)).length/s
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
    render('ref_',mainviews+lamps[:3])
    for i in [15,16,17]:obs[i].hide_render=True
    render('clear_ref_',mainviews+lamps[:3])
    for i in [15,16,17]:obs[i].hide_render=False
    render('stripe_ref_',['fender'],True)
def run(file):
    exec(compile(open(file,encoding='utf-8-sig').read(),file,'exec'),globals())
if 'quick' not in sys.argv and 'cached' not in sys.argv:ref_render()
if 'measure' in sys.argv:
    run('survey.py')
    for s in (-1,1):
        for z in ([160,220,322,350,380,410,440,480,515] if s<0 else [225,280,340,380,425,490,560,580,630,680,715,745,775,800,850,890]):
            print('END',s,z,[round(1000*(end(x/1000,z/1000,s,paint) or 0)) for x in [0,250,425,480,530,600,650,700,740,780,810,840,870,890,905]])
    for y in [1580,1660,1700,1800,1900,1960,2010,2080,2140,2190,2220,2250]:
        print('DECK',y,[round(1000*(top(x/1000,y/1000) or 0)) for x in [0,200,350,425,480,520,560,600,650,700,740]])
    sys.exit(0)
run('survey.py')
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.threads_mode='FIXED'
sc.render.threads=4
for file in ('mesh.py','body.py','ends.py','features.py','trim.py','wheels.py','inside.py'):
    run(file)
counts=finish()
prefix=next((x for x in sys.argv if x.startswith('round')),'new')+'_'
quick='quick' in sys.argv
if 'test' in sys.argv:
    chosen=sys.argv[sys.argv.index('test')+1:]
    render(prefix,chosen or list(details)+['face','back','front','rear','side'])
    for o in sc.objects:
        if o.name.startswith('Glass_'):o.hide_render=True
    render('green_'+prefix,['low','aft','side','face','back','arch','quarter','nose'],green=True)
    render('stripe_'+prefix,['fender'],True)
    sys.exit(0)
checks=lamps+['cabin','wheel','front','rear','side'] if quick else mainviews+lamps
render(prefix,checks)
panes=[o for o in sc.objects if o.name.startswith('Glass_')]
for o in panes:o.hide_render=True
render('clear_'+prefix,checks,green=quick)
render('green_'+prefix,['low','aft','hub','rearhub','face','side','back','arch','quarter','nose']+([] if quick else lamps),green=True)
for o in panes:o.hide_render=False
render('stripe_'+prefix,['fender'],True)
run('proof.py')
run('visibility.py')
if 'quick' not in sys.argv:
    run('export.py')
    run('compare.py')
    run('report.py')
print('elapsed',time.time()-start)

