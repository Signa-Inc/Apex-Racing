import bpy,sys,os,pickle,glob,numpy as np
H=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,H)
bpy.ops.wm.read_factory_settings(use_empty=True)
import parts,bay,seals
DROP={'shell_rear':(3,6),'shell_cabin':(9,25),'shell_deck':(1,2)}
MAT={'Paint':((.95,.006,.003),0,.08),'Black':((.012,.012,.013),0,.5),'Glass':((.015,.017,.02),0,.03),'GlassLight':((.02,.02,.02),0,.03),'Mirror':((.8,.8,.82),1,.04),'Tire':((.016,.016,.017),0,.75),'Rim':((.70,.71,.72),.15,.32),'RimDark':((.07,.07,.075),.6,.4),'Disc':((.30,.30,.31),.9,.35),'Caliper':((.05,.05,.055),.3,.4),'Chrome':((.62,.62,.64),1,.16),'Light':((.75,.76,.78),.2,.12),'Taillight':((.35,.006,.006),0,.12),'GlassOrange':((.75,.20,.01),0,.12),'Pipe':((.10,.10,.105),.9,.35),'Badge':((.80,.58,.03),0,.3),'Plate':((.62,.63,.64),0,.4),'Leather':((.045,.006,.006),0,.7),'Engine':((.38,.43,.52),.35,.34),'Core':((.52,.53,.55),.75,.36),'Gold':((.55,.36,.10),.8,.32),'HoseRed':((.50,.012,.012),0,.35),'CapBlue':((.01,.09,.42),0,.3),'Metal':((.32,.33,.35),.8,.38)}
B={}
def put(o,m,V,F,N):
    a=B.setdefault((o,m),[[],[],[]]); b=len(a[0]); a[0]+=V; a[1]+=[tuple(b+v for v in f) for f in F]; a[2]+=[q for n in N for q in n]
def both(o,m,V,F,N,sides=(1,-1)):
    for sx in sides:
        put(o,m,[(x*sx,y,z) for x,y,z in V],[f if sx>0 else f[::-1] for f in F],[[np.array(q)*(sx,1,1) for q in (n if sx>0 else n[::-1])] for n in N])
for f in sorted(glob.glob(H+'/shell_*.pkl')):
    for num,g in enumerate(pickle.load(open(f,'rb'))):
        W=np.array(g['V'])
        if g['mat'] in('Glass','Black') and W[:,0].min()<.02 and W[:,1].min()>.66 and W[:,1].max()<1.86 and W[:,2].min()>.79: print('BACK',f[-12:],num,g['mat']); continue
        o='Glass' if 'Glass' in g['mat'] else 'Body'; both(o,g['mat'],g['V'],[tuple(f) for f in g['F']],g['N'])
        if not g['G']: continue
        W=np.array(g['V']); top={}
        for f_,n in zip(g['F'],g['N']):
            for v,q in zip(f_,n): top.setdefault(v,[]).append(q)
        F={};N={}
        for f_ in g['G']:
            p=W[list(f_)]; n=np.cross(p[1]-p[0],p[3]-p[0]); l=np.linalg.norm(n)
            if l<1e-10: continue
            n/=l; m='Paint' if g['mat']=='Paint' and (f_[0]>=g.get('own',1<<30) or g['chart']=='deck' or g['chart']=='tail' and W[f_[0]][2]>.50 or g['chart']=='rear' and W[f_[0]][1]>1.70 or g['chart']=='nose' and W[f_[0]][2]>.30) else 'Black' if 'Glass' not in g['mat'] else 'Black'
            F.setdefault(m,[]).append(f_); N.setdefault(m,[]).append([n]*4)
        for m in F:
            idx=sorted({v for f_ in F[m] for v in f_}); k={v:i for i,v in enumerate(idx)}; both('Body',m,[tuple(W[v]) for v in idx],[tuple(k[v] for v in f_) for f_ in F[m]],N[m])
SIDE={'Wheel_F':1,'Wheel_R':1,'Caliper_F':1,'Caliper_R':1}
for p in parts.OUT:
    if p['obj'] in SIDE:
        for sx,t in((1,'L'),(-1,'R')): both(p['obj']+t,p['mat'],p['V'],p['F'],p['N'],(sx,))
    else: both(p['obj'],p['mat'],p['V'],p['F'],p['N'],(1,-1) if p['mirror'] else (1,))
mats={}
for m,(c,mt,ro) in MAT.items():
    a=bpy.data.materials.new(m); a.use_nodes=True; s=a.node_tree.nodes['Principled BSDF']; s.inputs['Base Color'].default_value=(*c,1); s.inputs['Metallic'].default_value=mt; s.inputs['Roughness'].default_value=ro; mats[m]=a
    if m=='Paint': s.inputs['Specular IOR Level'].default_value=.2
    if m in('Glass','GlassLight'): s.inputs['Alpha'].default_value=.45 if m=='Glass' else .08; a.surface_render_method='BLENDED'
tot=0; ORG={'Wheel_F':(.795,-1.2225,.3128),'Wheel_R':(.7996,1.230,.328)}
objs={}
for (o,m),(V,F,N) in B.items(): objs.setdefault(o,[]).append((m,V,F,N))
for o,L in objs.items():
    V=[];F=[];N=[];M=[]
    for m,v,f,n in L: b=len(V); V+=v; F+=[tuple(b+i for i in q) for q in f]; N+=n; M+=[m]*len(f)
    me=bpy.data.meshes.new(o); org=np.zeros(3)
    for k,c in ORG.items():
        if o.startswith(k): org=np.array(c)*(1 if o.endswith('L') else -1,1,1)
    me.from_pydata([tuple(np.array(v)-org) for v in V],[],F); names=sorted(set(M))
    for m in names: me.materials.append(mats[m])
    me.polygons.foreach_set('material_index',[names.index(m) for m in M]); me.polygons.foreach_set('use_smooth',[True]*len(F)); me.normals_split_custom_set([tuple(n) for n in N])
    ob=bpy.data.objects.new(o,me); ob.location=org; bpy.context.scene.collection.objects.link(ob); me.calc_loop_triangles(); k=len(me.loop_triangles); tot+=k
    c={}; mi=np.empty(k,int); me.loop_triangles.foreach_get('material_index',mi); print('OBJ',o,k,{names[i]:int((mi==i).sum()) for i in range(len(names))})
print('OBJ TOTAL',tot); bpy.ops.wm.save_as_mainfile(filepath=H+'/shell.blend')

bpy.ops.wm.save_as_mainfile(filepath=H+'/car.blend'); bpy.ops.export_scene.gltf(filepath=H+'/car.glb',export_format='GLB',export_yup=True)
