# Обмер эталона лучами: у каждого треугольника класс материала, номер куска и сглаженные нормали углов.
import bpy, os, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
H=os.path.dirname(os.path.abspath(__file__))
CL=['Paint','Coloured','Kevlar','Carbon','Window','Light','Grille','Interior','Engine','Badge','red','orange','Base','Wheel','Plate','Calliper']
KEY=(('Coloured','Coloured'),('Paint_','Paint'),('Kevlar','Kevlar'),('Carbon1M','Carbon'),('Window_','Window'),('LightA','Light'),('Grille','Grille'),('Interior','Interior'),('Engine','Engine'),('Badge','Badge'),('Base_','Base'),('Plate','Plate'),('Wheel1A','Wheel'),('Calliper','Calliper'))
def cls(n):
    if n.startswith('red_'): return CL.index('red')
    if n.startswith('orange_'): return CL.index('orange')
    for k,c in KEY:
        if k in n: return CL.index(c)
    return 0
class Ref:
    def __init__(self, skip=(), only=None):
        bpy.ops.wm.open_mainfile(filepath=H+'/ref/norm.blend')
        V=[];F=[];C=[];NN=[];b=0
        for o in bpy.data.objects:
            if o.type!='MESH': continue
            c=cls(o.name)
            if CL[c] in skip or only and CL[c] not in only: continue
            m=o.data; m.calc_loop_triangles(); nv=len(m.vertices); nt=len(m.loop_triangles)
            v=np.empty(nv*3); m.vertices.foreach_get('co',v); t=np.empty(nt*3,int); m.loop_triangles.foreach_get('vertices',t); l=np.empty(nt*3,int); m.loop_triangles.foreach_get('loops',l)
            n=np.empty(len(m.loops)*3); m.corner_normals.foreach_get('vector',n)
            V.append(v.reshape(-1,3)); F.append(t.reshape(-1,3)+b); C+= [c]*nt; NN.append(n.reshape(-1,3)[l].reshape(-1,3,3)); b+=nv
        self.V=np.concatenate(V); self.F=np.concatenate(F); self.c=np.array(C+[-1]); self.nn=np.concatenate(NN)
        key,inv=np.unique(np.round(self.V,5)+self.c[np.zeros(len(self.V),int)][:,None]*0,axis=0,return_inverse=True); inv=inv.ravel()
        par=np.arange(len(key))
        def find(a):
            while par[a]!=a: par[a]=par[par[a]]; a=par[a]
            return a
        off={}
        W=inv[self.F]
        # Куски разных материалов не склеиваем.
        W=W+0
        # Кусок — треугольники одного материала с общими рёбрами: двери касаются кузова только углами.
        par=list(range(len(C))); ed={}
        for k,((x,y,z),c) in enumerate(zip(W.tolist(),C)):
            for e in ((x,y),(y,z),(z,x)):
                e=(c,min(e),max(e))
                if e in ed:
                    a=find(ed[e]);d=find(k)
                    if a!=d: par[d]=a
                else: ed[e]=k
        root=np.array([find(k) for k in range(len(C))]); u,i=np.unique(root,return_inverse=True); self.i=np.append(i,-1)
        self.box=[(self.V[self.F[i==k]].reshape(-1,3).min(0),self.V[self.F[i==k]].reshape(-1,3).max(0)) for k in range(len(u))] if only else None
        self.t=BVHTree.FromPolygons(self.V.tolist(),self.F.tolist())
    def normal(self,p,k):
        a,b,c=self.V[self.F[k]]; v0=b-a;v1=c-a;v2=np.array(p)-a; d00=v0@v0;d01=v0@v1;d11=v1@v1;d20=v2@v0;d21=v2@v1; q=d00*d11-d01*d01
        if abs(q)<1e-16: n=self.nn[k].mean(0)
        else:
            v=(d11*d20-d01*d21)/q;w=(d00*d21-d01*d20)/q; n=self.nn[k][0]*(1-v-w)+self.nn[k][1]*v+self.nn[k][2]*w
        return n/(np.linalg.norm(n)+1e-12)
