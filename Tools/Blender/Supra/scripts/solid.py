# Кузов как гладкое тело: F(p)>0 снаружи. Панели вырезаются из его поверхности контурами, нормали точные — по градиенту.
import numpy as np, math
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
from kit import OUT,crease,add,grid
def smax(a,b,r): h=np.maximum(r-abs(a-b),0)/r; return np.maximum(a,b)+h*h*r*.25
def smin(a,b,r): return -smax(-a,-b,r)
def curve(X,Y):                     # монотонная кубика по узлам, для массивов
    X=np.array(X,float);Y=np.array(Y,float); h=np.diff(X); d=np.diff(Y)/h; m=np.zeros(len(X)); m[0]=d[0]; m[-1]=d[-1]
    for i in range(1,len(X)-1): m[i]=0 if d[i-1]*d[i]<=0 else 3*(h[i-1]+h[i])/((2*h[i]+h[i-1])/d[i-1]+(h[i]+2*h[i-1])/d[i])
    def f(x):
        x=np.asarray(x,float); q=np.clip(x,X[0],X[-1]); i=np.clip(np.searchsorted(X,q,side='right')-1,0,len(X)-2); t=(q-X[i])/h[i]
        return Y[i]*(1+2*t)*(1-t)**2+m[i]*h[i]*t*(1-t)**2+Y[i+1]*t*t*(3-2*t)+m[i+1]*h[i]*t*t*(t-1)+np.where(x<X[0],(x-X[0])*m[0],0)+np.where(x>X[-1],(x-X[-1])*m[-1],0)
    return f
class Long:                         # лучи от продольной оси наружу; параметры (y, угол*R)
    R=.45
    def __init__(s,x0,z0): s.x0,s.z0=x0,z0
    def ray(s,q): a=q[:,1]/s.R; return np.stack([0*a+s.x0,q[:,0],0*a+s.z0],1),np.stack([np.cos(a),0*a,np.sin(a)],1)
    def inv(s,p): return np.stack([p[:,1],np.arctan2(p[:,2]-s.z0,p[:,0]-s.x0)*s.R],1)
class Vert:                         # лучи от отвесной оси; g=-1 нос, +1 корма; параметры (угол*R, z)
    R=.5
    def __init__(s,x0,y0,g): s.x0,s.y0,s.g=x0,y0,g
    def ray(s,q): a=q[:,0]/s.R; return np.stack([0*a+s.x0,0*a+s.y0,q[:,1]],1),np.stack([np.cos(a),s.g*np.sin(a),0*a],1)
    def inv(s,p): return np.stack([np.arctan2(s.g*(p[:,1]-s.y0),p[:,0]-s.x0)*s.R,p[:,2]],1)
class Flat:                         # параллельные лучи: d — куда смотрит поверхность
    def __init__(s,ax,sign,far=0.): s.ax,s.sg,s.far=ax,sign,far; s.k=[i for i in range(3) if i!=ax]
    def ray(s,q):
        o=np.zeros((len(q),3)); o[:,s.k[0]]=q[:,0]; o[:,s.k[1]]=q[:,1]; o[:,s.ax]=s.far; d=np.zeros_like(o); d[:,s.ax]=s.sg; return o,d
    def inv(s,p): return p[:,s.k]
class Body:
    def __init__(s,F,reach=2.6): s.F,s.reach=F,reach
    def hit(s,o,d,off=0.):          # первая поверхность наружу от точки внутри
        n=len(o); t=np.linspace(0,s.reach,105); lo=np.zeros(n); hi=np.full(n,s.reach); found=np.zeros(n,bool); prev=np.zeros(n)
        for k in t[1:]:
            v=s.F(o+d*k)>off; new=v&~found; hi[new]=k; lo[new]=prev[new]; found|=v; prev[:]=k
            if found.all(): break
        for _ in range(26):
            m=(lo+hi)/2; v=s.F(o+d*m[:,None])>off; hi=np.where(v,m,hi); lo=np.where(v,lo,m)
        return o+d*((lo+hi)/2)[:,None]
    def normal(s,p,e=8e-4):
        g=np.stack([s.F(p+np.eye(3)[i]*e)-s.F(p-np.eye(3)[i]*e) for i in range(3)],1); g[abs(p[:,0])<1e-5,0]=0; return g/(np.linalg.norm(g,axis=1)[:,None]+1e-12)
    # контурные точки: ('s',y,z) сбоку, ('t',x,y) сверху, ('n',x,z) спереди, ('r',x,z) сзади
    def pin(s,items,inside):
        out=[]
        for k,a,b in items:
            c=np.array(inside(k,a,b),float)
            d={'s':(1,0,0),'t':(0,0,1),'n':(0,-1,0),'r':(0,1,0)}[k]; o={'s':(c[0],a,b),'t':(a,b,c[2]),'n':(a,c[1],b),'r':(a,c[1],b)}[k]; out.append((o,d))
        return s.hit(np.array([q[0] for q in out],float),np.array([q[1] for q in out],float))
def settle(body,P,st=.03):           # длинные отрезки контура дробит в пространстве и кладёт на поверхность: у соседних панелей край общий
    o=[]
    for a,b in zip(P,np.roll(P,-1,0)):
        k=max(1,int(np.linalg.norm(b-a)/st)); o+=[a+(b-a)*i/k for i in range(k)]
    Q=np.array(o); new=np.array([min(np.linalg.norm(P-q,axis=1))>1e-9 for q in Q])
    if new.any():
        q=Q[new]
        for _ in range(12):
            e=1e-3; g=np.stack([body.F(q+np.eye(3)[i]*e)-body.F(q-np.eye(3)[i]*e) for i in range(3)],1)/(2*e); q=q-g*(body.F(q)/((g*g).sum(1)+1e-9))[:,None]*.9
        Q[new]=q
    Q[abs(Q[:,0])<1e-4,0]=0; return Q
import pickle,hashlib,os,inspect
def cached(fn,shape,folder):          # готовые панели хранит на диске: пересобирается только то, что изменилось
    os.makedirs(folder,exist_ok=True); src=inspect.getsource(fn)
    def run(body,chart,outer,holes=(),**k):
        f=k.get('paint'); rest=sorted((a,repr(b)) for a,b in k.items() if a not in('paint','cuts'))
        key=hashlib.md5(pickle.dumps((shape,src,type(chart).__name__,sorted(chart.__dict__.items()),np.round(outer,6).tobytes(),[np.round(h,6).tobytes() for h in holes],[np.round(c,6).tobytes() for c in k.get('cuts',())],inspect.getsource(f) if f else '',rest))).hexdigest(); p=folder+'/'+key
        if os.path.exists(p): o,r=pickle.load(open(p,'rb')); OUT.extend(o); return r
        b=len(OUT); r=fn(body,chart,outer,holes,**k); pickle.dump((OUT[b:],r),open(p,'wb')); return r
    return run
def fillet(P,r,n=5):                # скругляет углы многоугольника (x, y[, r])
    Q=[]; m=len(P)
    for i in range(m):
        a,b,c=[np.array(P[(i+k)%m][-2-(len(P[(i+k)%m])>2):][:2] if False else P[(i+k)%m][:2],float) for k in(-1,0,1)]; rr=P[i][2] if len(P[i])>2 else r
        u,v=a-b,c-b; lu,lv=np.linalg.norm(u),np.linalg.norm(v); u/=lu; v/=lv; h=math.acos(np.clip(u@v,-1,1))/2
        if rr<=0 or h>math.radians(86): Q.append(tuple(b)); continue
        t=min(rr/math.tan(h),lu*.48,lv*.48); rr=t*math.tan(h); w=(u+v)/np.linalg.norm(u+v); o=b+w*rr/math.sin(h); p,q=b+u*t-o,b+v*t-o; A=math.atan2(*p[::-1]); B=math.atan2(*q[::-1]); d=(B-A+math.pi)%(2*math.pi)-math.pi
        Q+=[tuple(o+rr*np.array([math.cos(A+d*k/n),math.sin(A+d*k/n)])) for k in range(n+1)]
    return Q
def circle(y,z,r,a0=0,a1=360,n=40): return [(y+r*math.cos(math.radians(a0+(a1-a0)*k/n)),z+r*math.sin(math.radians(a0+(a1-a0)*k/n))) for k in range(n+(abs(a1-a0)<360))]
def dense(P,st,closed=True):
    P=[np.array(p,float) for p in P]; o=[]
    for a,b in zip(P,P[1:]+(P[:1] if closed else [])):
        k=max(1,int(math.ceil(np.linalg.norm(b-a)/st))); o+=[a+(b-a)*i/k for i in range(k)]
    return np.array(o+([] if closed else [P[-1]]))
def simplify(Q,P3,tol):             # убирает лишние точки замкнутой линии, пока отход меньше tol
    n=len(P3); far=int(np.argmax(np.linalg.norm(P3-P3[0],axis=1))); keep=np.zeros(n,bool); keep[0]=keep[far]=True; st=[(0,far),(far,n)]
    while st:
        a,b=st.pop()
        if b-a<2: continue
        A,B=P3[a],P3[b%n]; d=B-A; l=np.linalg.norm(d)+1e-12; m=P3[a+1:b]-A; e=np.linalg.norm(m-np.outer(np.clip(m@d/l/l,0,1),d),axis=1); i=int(np.argmax(e))
        if e[i]>tol or l>.16 and b-a>1: i=i if e[i]>tol else (b-a)//2-1; keep[a+1+i]=True; st+=[(a,a+1+i),(a+1+i,b)]
    return Q[keep]
def within(q,L):
    A=L;B=np.roll(L,-1,0); c=np.zeros(len(q),bool)
    for a,b in zip(A,B):
        m=(a[1]>q[:,1])!=(b[1]>q[:,1])
        if m.any(): c^=m&(q[:,0]<a[0]+(q[:,1]-a[1])/(b[1]-a[1] if b[1]!=a[1] else 1)*(b[0]-a[0]))
    return c
def panel(body,chart,outer,holes=(),mat='Paint',obj='Body',gap=.0018,off=0.,grid_=.09,tol=.0006,flange=.012,cuts=(),paint=None,mirror=True,hflange=None,view=None,rounds=5,flip=False,line=.0004,rimmat=None):
    """outer, holes — 3D-точки на поверхности (массивы). cuts — ломаные для смены цвета, paint(p)->материал."""
    look=lambda q:(lambda o,d:body.hit(o,d,off))(*chart.ray(q))
    loops=[]
    for h,L in enumerate([outer]+list(holes)):
        P3=np.array(L,float); Q=dense([tuple(q) for q in chart.inv(P3)],.012); P3=look(Q); Q=simplify(Q,P3,line); loops.append(Q)
    area=lambda L:.5*np.sum(L[:,0]*np.roll(L[:,1],-1)-np.roll(L[:,0],-1)*L[:,1])
    if gap:                         # зазор: край внутрь панели, кроме плоскости симметрии
        for i,L in enumerate(loops):
            sg=np.sign(area(L))*(1 if i==0 else -1); T=np.roll(L,-1,0)-L; T/=np.linalg.norm(T,axis=1)[:,None]+1e-12; N=np.stack([-T[:,1],T[:,0]],1)*sg; M=N+np.roll(N,1,0); l=np.linalg.norm(M,axis=1)[:,None]; M=np.where(l>.2,M/np.maximum(l,.2)**2*2,N); x=look(L)[:,0]; M[x<.002]=0; loops[i]=L+M*gap
    pts=[];ed=[]
    for L in loops: b=len(pts); pts+=[tuple(p) for p in L]; ed+=[(b+i,b+(i+1)%len(L)) for i in range(len(L))]
    for c in cuts:
        q=dense([tuple(p) for p in chart.inv(np.array(c,float))],.05,False); b=len(pts); pts+=[tuple(p) for p in q]; ed+=[(b+i,b+i+1) for i in range(len(q)-1)]
    nb=len(pts); lo=loops[0].min(0); hi=loops[0].max(0); g=np.array([(x,y+(i%2)*grid_/2) for i,x in enumerate(np.arange(lo[0]+grid_*.5,hi[0],grid_*.87)) for y in np.arange(lo[1]+grid_*.3,hi[1],grid_)]).reshape(-1,2)
    def ok(q):
        if not len(q): return q
        m=within(q,loops[0])
        for h in loops[1:]: m&=~within(q,h)
        return q[m]
    allb=np.vstack([dense([tuple(p) for p in L],.012) for L in loops])
    def far(q,d): return q[np.array([((allb-p)**2).sum(1).min()>d*d for p in q],bool)] if len(q) else q
    pts+=[tuple(p) for p in far(ok(g),grid_*.35)]
    for r in range(rounds):
        res=delaunay_2d_cdt([Vector(p) for p in pts],ed,[],0,1e-7); W=np.array([tuple(v) for v in res[0]]); F=np.array([f for f in res[2] if len(f)==3]); c=W[F].mean(1); m=within(c,loops[0])
        for h in loops[1:]: m&=~within(c,h)
        F=F[m]; P=look(W)
        if r==rounds-1: break
        E=np.unique(np.sort(np.vstack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]),1),axis=0); mid=(W[E[:,0]]+W[E[:,1]])/2; e=np.linalg.norm(look(mid)-(P[E[:,0]]+P[E[:,1]])/2,axis=1); L=np.linalg.norm(P[E[:,0]]-P[E[:,1]],axis=1)
        new=mid[(e>tol)&(L>.012)]; new=far(ok(new),.0045)
        if not len(new): break
        pts=[tuple(v) for v in W]+[tuple(v) for v in new]; ed=[tuple(x) for x in res[1]] if False else ed
        # точки границ стоят первыми и не двигаются
        pts=pts[:0]+[tuple(p) for p in (W if len(res[0])==len(W) else W)]+[tuple(v) for v in new]
        ed=[]; 
        for L_ in loops:
            d=[int(np.argmin(((W-p)**2).sum(1))) for p in L_]; ed+=[(d[i],d[(i+1)%len(d)]) for i in range(len(d))]
        for c_ in cuts:
            q=dense([tuple(p) for p in chart.inv(np.array(c_,float))],.05,False); d=[int(np.argmin(((W-p)**2).sum(1))) for p in q]; ed+=[(d[i],d[i+1]) for i in range(len(d)-1) if d[i]!=d[i+1]]
    P[abs(P[:,0])<.0022,0]=0 if mirror else P[abs(P[:,0])<.0022,0]
    N=body.normal(P); n=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); bad=(n*N[F].mean(1)).sum(1)<0; F[bad]=F[bad][:,::-1]
    mats=[paint(p) if paint else mat for p in P[F].mean(1)]; 
    for m_ in sorted(set(mats)):
        f=F[[k==m_ for k in mats]]; u,i=np.unique(f,return_inverse=True); i=i.reshape(-1,3)
        OUT.append(dict(obj=obj,mat=m_,V=[tuple(map(float,p)) for p in P[u]],F=[tuple(map(int,q)) for q in i],N=[[N[v]*(-1 if flip else 1) for v in q] for q in f],G=[],mirror=mirror))
    rims=[]
    for k,L in enumerate(loops):    # отбортовка
        p=look(L); p[abs(p[:,0])<.0022,0]=0; nn=body.normal(p); rims.append((p,nn)); fl=flange if k==0 or hflange is None else hflange
        if not fl: continue
        sg=np.sign(area(L))*(1 if k==0 else -1); T=np.roll(p,-1,0)-np.roll(p,1,0); T/=np.linalg.norm(T,axis=1)[:,None]+1e-12; O=np.cross(T,nn); q=chart.inv(p+O*.002)-L; Lm=np.roll(L,-1,0)-np.roll(L,1,0); s_=np.sign(np.median(Lm[:,0]*q[:,1]-Lm[:,1]*q[:,0]))*(-sg); O*=s_      # O — от панели наружу
        R=[p,p+O*.0011-nn*.0009,p+O*.0013-nn*(fl)]; m=len(p); V=[tuple(v) for r_ in R for v in r_]; FF=[]
        for i in range(m):
            j=(i+1)%m
            if p[i,0]<.001 and p[j,0]<.001: continue
            for a in range(2):
                t=(a*m+i,a*m+j,a*m+m+j,a*m+m+i); A=np.array([V[x] for x in t]); n_=np.cross(A[2]-A[0],A[3]-A[1]); FF.append(t if n_@(O[i]+nn[i]*(.8 if a==0 else 0))>0 else t[::-1])
        mm=rimmat or ('Paint' if paint else mat); add(obj,mm if mm!='Glass' else 'Black',V,FF,50,mirror)
    return rims
