import sys,os; H=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,H)
import bpy,numpy as np,time
bpy.ops.wm.read_factory_settings(use_empty=True); t0=time.time()
import kit,body
from seal import seal
for nm,P,N in body.SEAL: seal(P,N,.014,.010,half=nm in('ws','rw'))
print('BODY',round(time.time()-t0,1))
try: import detail
except ImportError as e:
    if 'detail' not in str(e): raise
MAT=dict(Paint=((.80,.80,.78),0,.12),Yellow=((.80,.36,.015),0,.15),Red=((.55,.02,.012),0,.15),Grey=((.36,.33,.29),0,.2),Black=((.012,.012,.013),0,.5),Glass=((.01,.012,.015),0,.03),GlassLight=((.02,.02,.02),0,.03),GlassRed=((.4,.01,.01),0,.05),GlassOrange=((.75,.20,.01),0,.1),Mirror=((.8,.8,.82),1,.04),Tire=((.016,.016,.017),0,.75),Rim=((.75,.75,.74),.1,.3),RimDark=((.06,.06,.065),.6,.4),Disc=((.30,.30,.31),.9,.35),Caliper=((.45,.02,.015),.2,.4),Chrome=((.62,.62,.64),1,.16),Light=((.80,.80,.78),.2,.1),Taillight=((.45,.008,.008),0,.12),Pipe=((.25,.25,.26),.9,.35),Badge=((.6,.6,.62),1,.2),Plate=((.55,.55,.53),0,.5),Leather=((.03,.03,.032),0,.8),Metal=((.32,.33,.35),.8,.38))
B={}
for g in kit.OUT:
    for sx in((1,-1) if g['mirror'] or g['obj'].startswith(('Wheel','Caliper')) else (1,)):
        o=g['obj']+('L' if sx>0 else 'R') if g['obj'].startswith(('Wheel','Caliper')) else g['obj']; a=B.setdefault((o,g['mat']),[[],[],[]]); b=len(a[0]); a[0]+=[(x*sx,y,z) for x,y,z in g['V']]
        for f,n in zip(g['F'],g['N']):
            if sx<0: f,n=f[::-1],n[::-1]
            a[1].append(tuple(b+v for v in f)); a[2]+=[tuple(np.array(q)*(sx,1,1)) for q in n]
mats={}
for m in {k[1] for k in B}:
    c,mt,ro=MAT[m]; a=bpy.data.materials.new(m); a.use_nodes=True; s=a.node_tree.nodes['Principled BSDF']; s.inputs['Base Color'].default_value=(*c,1); s.inputs['Metallic'].default_value=mt; s.inputs['Roughness'].default_value=ro; mats[m]=a
    if m.startswith('Glass'): s.inputs['Alpha'].default_value={'Glass':.35,'GlassLight':.08}.get(m,.6); a.surface_render_method='BLENDED'
objs={}
for (o,m),v in B.items(): objs.setdefault(o,[]).append((m,*v))
ORG={k:v for k,v in getattr(sys.modules.get('detail'),'ORG',{}).items()}; tot=0
for o,L in objs.items():
    V=[];F=[];N=[];M=[]; names=sorted({l[0] for l in L}); org=np.zeros(3)
    for k,c in ORG.items():
        if o.startswith(k): org=np.array(c)*((1 if o.endswith('L') else -1) if o.startswith(('Wheel','Caliper')) else 1,1,1)
    for m,v,f,n in L: b=len(V); V+=[tuple(np.array(p)-org) for p in v]; F+=[tuple(b+i for i in q) for q in f]; N+=n; M+=[names.index(m)]*len(f)
    me=bpy.data.meshes.new(o); me.from_pydata(V,[],F)
    for m in names: me.materials.append(mats[m])
    me.polygons.foreach_set('material_index',M); me.polygons.foreach_set('use_smooth',[True]*len(F)); me.normals_split_custom_set(N); ob=bpy.data.objects.new(o,me); ob.location=org; bpy.context.scene.collection.objects.link(ob); me.calc_loop_triangles(); k=len(me.loop_triangles); tot+=k; print('OBJ',o,k)
print('TOTAL',tot,round(time.time()-t0,1)); bpy.ops.wm.save_as_mainfile(filepath=H+'/car.blend')
if '--glb' in sys.argv: bpy.ops.export_scene.gltf(filepath=H+'/car.glb',export_format='GLB',export_yup=True)
