# Общие кирпичики: сетки, тела вращения, коробки, трубы.
import numpy as np, math
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
OUT=[]
def crease(V,F,ang):            # сглаженные нормали углов с порогом по углу
    V=np.array(V,float); fn=[]
    for f in F:
        n=np.zeros(3)
        for i in range(len(f)): n+=np.cross(V[f[i]],V[f[(i+1)%len(f)]])
        fn.append(n)
    u=[n/(np.linalg.norm(n)+1e-15) for n in fn]; by={}
    for k,f in enumerate(F):
        for v in f: by.setdefault(v,[]).append(k)
    c=math.cos(math.radians(ang)); N=[]
    for k,f in enumerate(F):
        L=[]
        for v in f:
            s=sum((fn[j] for j in by[v] if u[j]@u[k]>c),np.zeros(3)); L.append(s/(np.linalg.norm(s)+1e-15))
        N.append(L)
    return N
def add(obj,mat,V,F,ang=40,mirror=True,flip=False,N=None):
    F=[tuple(f[::-1]) if flip else tuple(f) for f in F]; V=[tuple(map(float,v)) for v in V]
    if obj=='Interior': V=[(x,y,max(z,.172)) for x,y,z in V]      # салон не свисает ниже днища
    # совпавшие вершины сводим
    key={};M=[];W=[]
    for v in V:
        k=tuple(round(q,5) for q in v)
        if k not in key: key[k]=len(W); W.append(v)
        M.append(key[k])
    G=[]
    for f in F:
        g=[]
        for v in f:
            if M[v] not in g: g.append(M[v])
        if len(g)>2: G.append(tuple(g))
    OUT.append(dict(obj=obj,mat=mat,V=W,F=G,N=crease(W,G,ang) if N is None else N,G=[],mirror=mirror))
def grid(R,loop=False):         # ряды точек → четырёхугольники
    V=[p for r in R for p in r]; n=len(R[0]); F=[]
    for i in range(len(R)-1):
        for j in range(n if loop else n-1):
            k=(j+1)%n; F.append((i*n+j,i*n+k,(i+1)*n+k,(i+1)*n+j))
    return V,F
def rev(c,prof,n=40,a0=0,a1=2*math.pi):       # вокруг оси X: профиль (x, r)
    full=abs(a1-a0-2*math.pi)<1e-6; m=n if full else n+1
    R=[[(x,c[1]+r*math.cos(a0+(a1-a0)*k/n),c[2]+r*math.sin(a0+(a1-a0)*k/n)) for k in range(m)] for x,r in prof]
    return grid(R,full)
def revy(c,prof,n=24):          # вокруг оси Y: профиль (y, r)
    return grid([[(c[0]+r*math.sin(2*math.pi*k/n),y,c[2]+r*math.cos(2*math.pi*k/n)) for k in range(n)] for y,r in prof],True)
def box(c,s,b=.006):            # коробка с фаской, чтобы ребро ловило свет
    x,y,z=s; V=[];F=[]; q=lambda a,b_,c_:V.append((c[0]+a,c[1]+b_,c[2]+c_)) or len(V)-1
    P={}
    for sx in(-1,1):
        for sy in(-1,1):
            for sz in(-1,1):
                P[sx,sy,sz]=(q(sx*x,sy*(y-b),sz*(z-b)),q(sx*(x-b),sy*y,sz*(z-b)),q(sx*(x-b),sy*(y-b),sz*z))
    def f(*v):
        a=np.array([V[i] for i in v]); n=np.cross(a[1]-a[0],a[2]-a[0]); F.append(v if n@(a.mean(0)-np.array(c))>0 else v[::-1])
    for s_ in(-1,1):
        f(P[s_,-1,-1][0],P[s_,1,-1][0],P[s_,1,1][0],P[s_,-1,1][0]); f(P[-1,s_,-1][1],P[1,s_,-1][1],P[1,s_,1][1],P[-1,s_,1][1]); f(P[-1,-1,s_][2],P[1,-1,s_][2],P[1,1,s_][2],P[-1,1,s_][2])
    for a in(-1,1):
        for d in(-1,1):
            f(P[a,d,-1][0],P[a,d,1][0],P[a,d,1][1],P[a,d,-1][1]); f(P[a,-1,d][0],P[a,1,d][0],P[a,1,d][2],P[a,-1,d][2]); f(P[-1,a,d][1],P[1,a,d][1],P[1,a,d][2],P[-1,a,d][2])
            for e in(-1,1): f(P[a,d,e][0],P[a,d,e][1],P[a,d,e][2])
    return V,F
def tube(P,r,n=8):
    P=[np.array(p,float) for p in P]; R=[]
    for i,p in enumerate(P):
        d=P[min(i+1,len(P)-1)]-P[max(i-1,0)]; d/=np.linalg.norm(d); a=np.cross(d,(0,0,1) if abs(d[2])<.9 else (1,0,0)); a/=np.linalg.norm(a); b=np.cross(d,a); R.append([p+r*(a*math.cos(2*math.pi*k/n)+b*math.sin(2*math.pi*k/n)) for k in range(n)])
    return grid(R,True)
def outward(V,F,c):             # разворачивает грани наружу от точки c (для выпуклых тел)
    A=np.array(V,float); o=[]
    for f in F:
        a=A[list(f)]; n=np.cross(a[1]-a[0],a[2]-a[0]); o.append(f if n@(a.mean(0)-np.array(c))>0 else f[::-1])
    return V,o

