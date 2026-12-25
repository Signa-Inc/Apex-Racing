# Из обмера строит новую сетку: контур панели, точки только там, где поверхность гнётся, и отбортовка по краю.
import numpy as np, math
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
class Skin:
    def __init__(self,ref,chart,dom,st=.0025,far=3.): self.R,self.ch,self.st,self.far=ref,chart,st,far; (self.a0,self.a1),(self.b0,self.b1)=dom
    zones=(); seams=(); share=staticmethod(lambda s,t:False); joint=staticmethod(lambda s,t:False); keen=staticmethod(lambda s,t:False)
    def hit(self,s,t):
        for P,ax,box in self.zones:
            if box[0]<s<box[2] and box[1]<t<box[3]:
                if ax==2:   # карман: снаружи продолжаем ровную поверхность, внутри пусто
                    A,B=P; e=.0065; k=min(max(t,A[0][1]),A[-1][1]); lo=float(np.interp(k,A[:,1],A[:,0]))-e; hi=float(np.interp(k,B[:,1],B[:,0]))+e
                    if not lo<s<hi: continue
                    m=(lo+hi)/2
                    if t>A[-1][1]-.001: f=lambda q:self.raw(s,A[-1][1]+e+q); x=A[-1][1]+e-t
                    elif s<m: f=lambda q:self.raw(lo-q,t); x=s-lo
                    else: f=lambda q:self.raw(hi+q,t); x=hi-s
                    a,b=f(0),f(.008)
                    if a[1]<0: a=b
                    if a[1]<0: return a
                    return (a[0]+((a[0]-b[0])/.008*x if b[1]>=0 and abs(a[0]-b[0])<.008 else 0),a[1])
                if ax: u,lo,hi=t,box[1],box[3]
                else:       # косая прорезь: края свои на каждой высоте
                    (x0,y0),(x1,_),(x2,y2),(x3,_)=P; k=(t-y0)/(y2-y0); u,lo,hi=s,x0+(x3-x0)*k-.0055,x1+(x2-x1)*k+.0055
                    if not lo<s<hi: continue
                a=self.raw(s,lo) if ax else self.raw(lo,t); b=self.raw(s,hi) if ax else self.raw(hi,t); w=(u-lo)/(hi-lo)
                if ax==0 and a[1]>=0 and b[1]>=0:       # выше и ниже прорезей плавно переходим к обмеру
                    o=max(P[0][1]-t,t-P[2][1])-.004
                    if o>0:
                        q=self.raw(s,t); o=min(1,o/.008)
                        if q[1]>=0: return ((a[0]*(1-w)+b[0]*w)*(1-o)+q[0]*o,q[1])
                return (a[0]*(1-w)+b[0]*w,a[1] if w<.5 else b[1]) if a[1]>=0 and b[1]>=0 else a if a[1]>=0 else b
        return self.raw(s,t)
    patches=()
    # Ровная заплатка вместо рваной щели: многочлен по точкам вокруг и внутри, у края сходит на обмер.
    def patch(self,box,avoid,deg=4,far=.045,keep=.020):
        a,b,c,d=box; X=[];Y=[]; C=np.array([(a+c)/2,(b+d)/2]); K=max(c-a,d-b)/2; A=dense(np.array(avoid,float),.004)
        for s in np.arange(a-far,c+far,.008):
            for t in np.arange(b-far,d+far,.008):
                if np.hypot(*(A-(s,t)).T).min()<keep: continue
                z,f=self.raw0(s,t)
                if f>=0 and self.R.c[f]==0: X.append((s,t)); Y.append(z)
        X=(np.array(X)-C)/K; Y=np.array(Y); T=[(i,j) for i in range(deg+1) for j in range(deg+1-i)]; M=np.stack([X[:,0]**i*X[:,1]**j for i,j in T],1); k=np.linalg.lstsq(M,Y,rcond=None)[0]; e=Y-M@k
        for _ in range(3): g=abs(e)<max(.0008,2.*np.median(abs(e))); k=np.linalg.lstsq(M[g],Y[g],rcond=None)[0]; e=Y-M@k
        print('PATCH',len(Y),'err',float(np.median(abs(e))),float(np.percentile(abs(e),90))); self.patches=list(self.patches)+[(box,C,K,T,k)]
    def raw0(self,s,t):
        o,d=self.ch.ray(s,t); h=self.R.t.ray_cast(o,d,self.far)
        return (h[3],h[2]) if h[0] else (float('nan'),-1)
    def mix(self,s,t):
        for box,C,K,T,k in self.patches:
            e=min(s-box[0],box[2]-s,t-box[1],box[3]-t)
            if e>0: x,y=(s-C[0])/K,(t-C[1])/K; w=min(1,e/.02); return w*w*(3-2*w),sum(c*x**i*y**j for (i,j),c in zip(T,k))
        return 0,0
    def raw(self,s,t):
        z,f=self.raw0(s,t); w,p=self.mix(s,t)
        return (z*(1-w)+p*w,f) if w and f>=0 else (z,f)
    def flat(self,s,t):                 # нормаль заплатки по соседям
        e=.004; q=[np.array(self.pos(s+a,t+b,self.raw(s+a,t+b)[0])) for a,b in((e,0),(-e,0),(0,e),(0,-e))]; n=np.cross(q[0]-q[1],q[2]-q[3]); n/=np.linalg.norm(n)+1e-12; return -n if n@np.array(self.ch.ray(s,t)[1])>0 else n
    def look(self,s,t):
        d,f=self.hit(s,t)
        if f<0: return d,f,np.zeros(3)
        if self.mix(s,t)[0]>.02: return d,f,self.flat(s,t)
        o,r=self.ch.ray(s,t); n=self.R.normal((o[0]+r[0]*d,o[1]+r[1]*d,o[2]+r[2]*d),f)
        return d,f,(-n if n@np.array(r)>0 else n)
    def scan(self):
        st=self.st; self.na=int(round((self.a1-self.a0)/st)); self.nb=int(round((self.b1-self.b0)/st))
        D=np.full((self.nb,self.na),np.nan); P=np.full((self.nb,self.na),-1); Pk=P; X=np.zeros((self.nb,self.na,3)); Y=np.zeros((self.nb,self.na,3))
        for j in range(self.nb):
            for i in range(self.na):
                s,y=self.a0+(i+.5)*st,self.b0+(j+.5)*st; o,d=self.ch.ray(s,y); h=self.R.t.ray_cast(o,d,self.far); Y[j,i]=d
                if h[0]: D[j,i]=h[3]; P[j,i]=h[2]; X[j,i]=h[0]
        for _,ax,box in self.zones:
            for j in range(max(0,int((box[1]-self.b0)/st)),min(self.nb,int((box[3]-self.b0)/st)+1)):
                for i in range(max(0,int((box[0]-self.a0)/st)),min(self.na,int((box[2]-self.a0)/st)+1)):
                    s,y=self.a0+(i+.5)*st,self.b0+(j+.5)*st; h=self.hit(s,y); o,d=self.ch.ray(s,y); D[j,i],P_=h; Pk[j,i]=P_; X[j,i]=[o[q]+d[q]*h[0] for q in range(3)] if P_>=0 else X[j,i]
        # нормали разом для всего обмера
        T=self.R.V[self.R.F[P]]; e0=T[...,1,:]-T[...,0,:]; e1=T[...,2,:]-T[...,0,:]; e2=X-T[...,0,:]; dt=lambda a,b:(a*b).sum(-1)
        a,b,c,d,e=dt(e0,e0),dt(e0,e1),dt(e1,e1),dt(e2,e0),dt(e2,e1); q=a*c-b*b; q[abs(q)<1e-16]=1.; v=((c*d-b*e)/q)[...,None]; w=((a*e-b*d)/q)[...,None]
        n=self.R.nn[P]; n=n[...,0,:]*(1-v-w)+n[...,1,:]*v+n[...,2,:]*w; n/=np.linalg.norm(n,axis=-1,keepdims=True)+1e-12; n*=-np.sign(dt(n,Y))[...,None]; n[P<0]=0; self.Nn=n
        for box,*_ in self.patches:
            for j in range(max(0,int((box[1]-self.b0)/st)),min(self.nb,int((box[3]-self.b0)/st)+1)):
                for i in range(max(0,int((box[0]-self.a0)/st)),min(self.na,int((box[2]-self.a0)/st)+1)):
                    s,y=self.a0+(i+.5)*st,self.b0+(j+.5)*st
                    if P[j,i]>=0 and self.mix(s,y)[0]>.02: D[j,i]=self.raw(s,y)[0]; n[j,i]=self.flat(s,y)
        self.D=D; self.P=P; self.C=self.R.c[P]; self.I=self.R.i[P]; return self
    def pos(self,s,t,d,up=0.):
        o,r=self.ch.ray(s,t); d-=up; return (o[0]+r[0]*d,o[1]+r[1]*d,o[2]+r[2]*d)
    # куски одной метки, разорванные скачком глубины
    def parts(self,label,jump=.009,least=1.5e-4,bend=.86):
        Nn=self.Nn; nb,na=label.shape; out=np.full(label.shape,-1); n=0; D=self.D; L=[]
        with np.errstate(invalid='ignore'):
            U=(label[1:]==label[:-1])&~(abs(D[1:]-D[:-1])>jump)&((Nn[1:]*Nn[:-1]).sum(-1)>bend); W=(label[:,1:]==label[:,:-1])&~(abs(D[:,1:]-D[:,:-1])>jump)&((Nn[:,1:]*Nn[:,:-1]).sum(-1)>bend)
        U=U.tolist(); W=W.tolist()
        for j0,i0 in zip(*[a.tolist() for a in np.nonzero(label>=0)]):
            if out[j0,i0]>=0: continue
            st=[(j0,i0)]; out[j0,i0]=n; k=0; l=label[j0,i0]
            while st:
                j,i=st.pop(); k+=1
                for y,x,ok in ((j+1,i,j+1<nb and U[j][i]),(j-1,i,j>0 and U[j-1][i]),(j,i+1,i+1<na and W[j][i]),(j,i-1,i>0 and W[j][i-1])):
                    if ok and out[y,x]<0: out[y,x]=n; st.append((y,x))
            L.append((n,l,k*self.st**2)); n+=1
        return out,[p for p in L if p[2]>=least]
    def loops(self,M,test,label=None):
        nb,na=M.shape; Q=np.zeros((nb+2,na+2),bool); Q[1:-1,1:-1]=M; st=self.st; E={}
        def cen(j,i): return (self.a0+(i-.5)*st,self.b0+(j-.5)*st)
        def cut(a,b):
            k=(a,b) if Q[a] else (b,a)
            if k in cut.m: return cut.m[k]
            p=cen(*k[0]);q=cen(*k[1]); lo,hi=0.,1.
            # Сосед той же метки: граница проходит по складке или уступу, ищем её по тому, на какую сторону точка похожа.
            A,B=(k[0][0]-1,k[0][1]-1),(k[1][0]-1,k[1][1]-1); near=None
            if 0<=B[0]<nb and 0<=B[1]<na and label is not None and label[A]==label[B]:
                da,db,na_,nb_=self.D[A],self.D[B],self.Nn[A],self.Nn[B]
                def near(s,t):
                    d,f,n=self.look(s,t)
                    return f>=0 and abs(d-da)/.009-n@na_/.15<abs(d-db)/.009-n@nb_/.15
            for _ in range(6):
                m=(lo+hi)/2; s,t=p[0]+(q[0]-p[0])*m,p[1]+(q[1]-p[1])*m
                if self.a0-1e-6<=s<=self.a1+1e-6 and self.b0-1e-6<=t<=self.b1+1e-6 and (near or test)(s,t): lo=m
                else: hi=m
            if hi==1.: lo=.5
            cut.m[k]=(p[0]+(q[0]-p[0])*lo,p[1]+(q[1]-p[1])*lo); return cut.m[k]
        cut.m={}
        q=Q.astype(int); KK=q[:-1,:-1]|q[:-1,1:]<<1|q[1:,1:]<<2|q[1:,:-1]<<3
        for j,i in zip(*[a.tolist() for a in np.nonzero((KK>0)&(KK<15))]):
            if 1:
                a,b,c,d=(j,i),(j,i+1),(j+1,i+1),(j+1,i); k=KK[j,i]
                s=[(a,b),(b,c),(c,d),(d,a)]; T={1:[(3,0)],2:[(0,1)],3:[(3,1)],4:[(1,2)],5:[(3,0),(1,2)],6:[(0,2)],7:[(3,2)],8:[(2,3)],9:[(2,0)],10:[(0,1),(2,3)],11:[(2,1)],12:[(1,3)],13:[(1,0)],14:[(0,3)]}[int(k)]
                ek=lambda e:(min(e),max(e))
                for u,v in T: cut(*s[u]);cut(*s[v]); E[(ek(s[u]),j,i)]=ek(s[v])
        # Связываем по рёбрам сетки, а не по координатам: совпавшие точки не рвут контур.
        G={}; B={ek_(k):v for k,v in cut.m.items()}
        for (e,j,i),v in E.items(): G.setdefault(e,[]).append(v)
        R=[]
        while G:
            s0=next(iter(G)); L=[s0]; n=G[s0].pop()
            if not G[s0]: del G[s0]
            while n!=s0 and n in G:
                L.append(n); m=G[n].pop()
                if not G[n]: del G[n]
                n=m
            if len(L)>5: R.append(np.array([B[e] for e in L]))
        return R
def thin(M):            # прореживание до линии в один шаг
    M=np.pad(M,1).astype(np.uint8)
    while True:
        ch=False
        for k in (0,1):
            p=[np.roll(M,s,(0,1)) for s in((1,0),(1,-1),(0,-1),(-1,-1),(-1,0),(-1,1),(0,1),(1,1))]
            B=sum(a.astype(int) for a in p); A=sum(((p[i]==0)&(p[(i+1)%8]==1)).astype(int) for i in range(8))
            c=(p[0]*p[2]*p[4]==0)&(p[2]*p[4]*p[6]==0) if k==0 else (p[0]*p[2]*p[6]==0)&(p[0]*p[4]*p[6]==0)
            d=(M==1)&(B>=2)&(B<=6)&(A==1)&c
            if d.any(): M[d]=0; ch=True
        if not ch: return M[1:-1,1:-1].astype(bool)
def chains(K):
    S={(int(j),int(i)) for j,i in zip(*np.nonzero(K))}; nb=lambda p:[q for q in((p[0]+a,p[1]+b) for a in(-1,0,1) for b in(-1,0,1) if a or b) if q in S]
    out=[]; used=set(); ends=[p for p in S if len(nb(p))!=2]
    for e in ends+list(S):
        for q in nb(e):
            if (e,q) in used: continue
            L=[e,q]; used|={(e,q),(q,e)}
            while len(nb(L[-1]))==2 and L[-1]!=e:
                a,b=nb(L[-1]); n=a if b==L[-2] else b
                if (L[-1],n) in used: break
                used|={(L[-1],n),(n,L[-1])}; L.append(n)
            out.append(L)
    return out
def soft(P,closed,n=2):
    for _ in range(n):
        Q=P.copy()
        if closed: a,b=np.roll(P,1,0),np.roll(P,-1,0)
        else: a,b=np.vstack([P[:1],P[:-1]]),np.vstack([P[1:],P[-1:]])
        # настоящие углы не трогаем
        u,v=P-a,b-P; c=(u*v).sum(1)/(np.hypot(*u.T)*np.hypot(*v.T)+1e-12); Q=np.where((c>.8)[:,None],.25*a+.5*P+.25*b,P)
        if not closed: Q[0],Q[-1]=P[0],P[-1]
        P=Q
    return P
def ek_(e): return (min(e),max(e))
def rdp(P,tol):
    n=len(P)
    if n<4: return P
    a=int(np.argmax(((P-P.mean(0))**2).sum(1))); P=np.roll(P,-a,0); b=int(np.argmax(((P-P[0])**2).sum(1)))
    def go(i,j):
        if j<=i+1: return []
        p,q=P[i],P[j%n]; d=q-p; l=np.hypot(*d); W=P[i+1:j]-p; e=abs(W[:,0]*d[1]-W[:,1]*d[0])/l if l>1e-9 else np.hypot(*W.T); k=int(np.argmax(e))
        return go(i,i+1+k)+[i+1+k]+go(i+1+k,j) if e[k]>tol else []
    return P[[0]+go(0,b)+[b]+go(b,n)]
def dense(P,far):
    o=[P[0]]
    for a,b in zip(P,P[1:]):
        k=max(1,int(math.ceil(np.hypot(*(b-a))/far))); o+=[a+(b-a)*i/k for i in range(1,k+1)]
    return np.array(o)
def rdp1(P,tol):
    def go(i,j):
        if j<=i+1: return []
        p,q=P[i],P[j]; d=q-p; l=np.hypot(*d); W=P[i+1:j]-p; e=abs(W[:,0]*d[1]-W[:,1]*d[0])/l if l>1e-9 else np.hypot(*W.T); k=int(np.argmax(e))
        return go(i,i+1+k)+[i+1+k]+go(i+1+k,j) if e[k]>tol else []
    return P[[0]+go(0,len(P)-1)+[len(P)-1]]
def area(P): return .5*float(np.sum(P[:,0]*np.roll(P[:,1],-1)-np.roll(P[:,0],-1)*P[:,1]))
def split(L,far):       # длинные стороны контура делим
    o=[]
    for p,q in zip(L,np.roll(L,-1,0)):
        k=max(1,int(math.ceil(np.hypot(*(q-p))/far))); o+=[p+(q-p)*i/k for i in range(k)]
    return np.array(o)
# Плита панели: M — маска, test(s,t) — своя ли точка.
def fit(sk,M,test,label=None,lines=(),holes=(),folds=(),crease=.90,least=.03,gap=.006,tol=.0012,line=.0008,seed=.16,rounds=9,flange=.008,shrink=0.,cap=4000,side=.12,hole=6e-5):
    st=sk.st; loops=[l for l in sk.loops(M,test,label) if abs(area(l))>hole]
    if not loops: return None
    loops=[split(rdp(soft(l,True,1),line),side) for l in loops]; loops=[l for l in loops if len(l)>2]
    if not loops: return None
    for h in holes: loops.append(split(np.array(h),side))
    D=sk.D; pts=[];edges=[];rim=[]
    for l in loops:
        b=len(pts); k=len(l); pts+=[tuple(p) for p in l]; edges+=[(b+i,b+(i+1)%k) for i in range(k)]; rim.append((b,k))
    nb=len(pts)
    soft_=shrink is not None; have=np.zeros(M.shape,bool); wd=max(1,int(round(gap/st)))
    def mark(j,i): have[max(0,j-wd):j+wd+1,max(0,i-wd):i+wd+1]=True
    for p in pts: mark(int((p[1]-sk.b0)/st),int((p[0]-sk.a0)/st))
    near=np.zeros(M.shape,bool); v=int(round(.008/st))
    for P in sk.seams:
        for q in dense(np.array(P,float),.003):
            i=int((q[0]-sk.a0)/st);j=int((q[1]-sk.b0)/st)
            if -v<i<M.shape[1]+v and -v<j<M.shape[0]+v: near[max(0,j-v):j+v+1,max(0,i-v):i+v+1]=True
    have|=near
    def close(q):
        i=int((q[0]-sk.a0)/st);j=int((q[1]-sk.b0)/st); return 0<=j<M.shape[0] and 0<=i<M.shape[1] and near[j,i]
    # край панели: направление внутрь и ровная поверхность в 8 мм от кромки
    SA=np.vstack(loops); SB=np.vstack([np.roll(l,-1,0) for l in loops])
    def within(q):
        m=(SA[:,1]>q[1])!=(SB[:,1]>q[1]); return bool((q[0]<(SA[:,0]+(q[1]-SA[:,1])/np.where(m,SB[:,1]-SA[:,1],1.)*(SB[:,0]-SA[:,0]))[m]).sum()%2)
    calm=[]; mv={}
    for (b,k),l in zip(rim,loops):
        for i in range(k):
            p=l[i]
            if b>=rim[len(rim)-len(holes)][0] if holes else False: x=sk.look(*p); calm.append((x[0],x[2])); continue
            if soft_ is False: calm.append(None); continue
            if abs(p[0])<1.5e-3:
                x=sk.look(1e-3,p[1]); m=x[2]*(0,1,1); calm.append((x[0],m/np.linalg.norm(m))); continue
            u=p-l[i-1]; w=l[(i+1)%k]-p; u=u/(np.hypot(*u)+1e-12); w=w/(np.hypot(*w)+1e-12); n=np.array([-(u+w)[1],(u+w)[0]]); q=np.hypot(*n)
            n=n/q if q>.05 else np.array([-u[1],u[0]]); f=min(1.6,2/max(q,1e-3)); got=None
            for a,c in(((.003,.005),) if sk.keen(*p) else ((.0085,.014),(.0055,.009),(.003,.005))):
                for sg in(1,-1):
                    A,C=p+n*sg*a*f,p+n*sg*c*f
                    if abs(A[0])<1e-3 and False: continue
                    if within(A) and within(C) and test(*A) and test(*C):
                        x,y=sk.look(*A),sk.look(*C)
                        if sk.keen(*p): got=(x[0],x[2]); mv[b+i]=n*sg*f*(not sk.share(*p)); break
                        if abs(y[0]-x[0])<1.2*(c-a)*f: got=(x[0]-(y[0]-x[0])*a/(c-a),x[2]); mv[b+i]=n*sg*f*(not sk.share(*p)); break
                if got: break
            calm.append(got)
    g=max(1,int(seed/st))
    if shrink:      # зазор между панелями
        for v,n in mv.items():
            if not sk.joint(*pts[v]): pts[v]=tuple(np.array(pts[v])+n*shrink)
        q=0
        for i,l in enumerate(loops): loops[i]=np.array(pts[q:q+len(l)]); q+=len(l)
    # Складки и уступы: две линии по обе стороны, между ними узкая фаска.
    core0=M&~np.isnan(D); LN={}; SM={}
    if crease or lines or folds:
        Z=np.zeros(M.shape,bool); Nn=sk.Nn
        with np.errstate(invalid='ignore'):
            for ax in(0,1):
                a=(slice(1,None),slice(None)) if ax==0 else (slice(None),slice(1,None)); b=(slice(None,-1),slice(None)) if ax==0 else (slice(None),slice(None,-1))
                e=core0[a]&core0[b]&(((Nn[a]*Nn[b]).sum(-1)<crease)|(abs(D[a]-D[b])>.0045)); Z[a]|=e; Z[b]|=e
        far=M.copy()
        for _ in range(3): far[1:-1,1:-1]&=far[:-2,1:-1]&far[2:,1:-1]&far[1:-1,:-2]&far[1:-1,2:]
        far[[0,1,-1,-2]]=False; far[:,[-1,-2]]=False
        auto=[(rdp1(soft(np.array([(sk.a0+(i+.5)*st,sk.b0+(j+.5)*st) for j,i in L]),False,3),.0011),.0022) for L in chains(thin(Z)) if len(L)*st>=least] if crease else []
        for P,hw in auto+[(dense(np.array(p,float),.04),w) for p,w in lines]:
            hand=not any(P is a[0] for a in auto)
            if len(P)<2: continue
            u=np.diff(P,axis=0); u/=np.hypot(*u.T)[:,None]+1e-12; n=np.vstack([u[:1],u[:-1]+u[1:],u[-1:]]) if len(u)>1 else np.vstack([u,u]); n/=np.hypot(*n.T)[:,None]+1e-12; n=np.stack([-n[:,1],n[:,0]],1)
            off={-1:np.full(len(P),hw),1:np.full(len(P),hw)}
            if hand: off={-1:np.full(len(P),.0018),1:np.full(len(P),.0018)}
            for a,b in zip(P,P[1:]):        # вдоль линии свои точки не нужны
                for u in np.arange(0,1.001,.002/max(.002,np.hypot(*(b-a)))):
                    q=a+(b-a)*u; i=int((q[0]-sk.a0)/st);j=int((q[1]-sk.b0)/st); v=int(round((hw+.004)/st)); have[max(0,j-v):j+v+1,max(0,i-v):i+v+1]=True
            for sg in(-1,1):
                Q=P+n*sg*off[sg][:,None]; ok=[]
                for q in Q:
                    i=int((q[0]-sk.a0)/st);j=int((q[1]-sk.b0)/st); ok.append(0<=j<M.shape[0] and 0<=i<M.shape[1] and bool(far[j,i]))
                ix=[]
                for q,o in zip(Q,ok):
                    if o:
                        ix.append(len(pts)); pts.append(tuple(q))
                        if hand:
                            m=(q-P[len(ix)-1]); m/=np.hypot(*m); x,y=sk.look(*(q+m*.004)),sk.look(*(q+m*.009))
                            if x[1]>=0 and y[1]>=0 and abs(y[0]-x[0])<.006: LN[ix[-1]]=(x[0]-(y[0]-x[0])*.8,x[2])
                    else: ix.append(-1)
                edges+=[(a,b) for a,b in zip(ix,ix[1:]) if a>=0 and b>=0]
        for G_ in folds:
            P=dense(np.array(G_,float),.045)
            for k,p in enumerate(P):        # гребень ищем по повороту нормали
                x=np.arange(-.016,.0165,.002); e=[]
                for u in x:
                    a,b=sk.look(p[0]+u-.007,p[1]),sk.look(p[0]+u+.007,p[1]); e.append(-1. if a[1]<0 or b[1]<0 or abs(a[0]-b[0])>.03 else 1-a[2]@b[2])
                if max(e)>.05: P[k,0]=p[0]+x[int(np.argmax(e))]
            q=np.vstack([P[:1],P,P[-1:]]); P[:,0]=np.median(np.stack([q[:-2,0],q[1:-1,0],q[2:,0]]),0)
            for u in(-.0105,-.004,.004,.0105):
                ix=[]
                for p in P:
                    q=(p[0]+u,p[1]); i=int((q[0]-sk.a0)/st);j=int((q[1]-sk.b0)/st)
                    if 0<=j<M.shape[0] and 0<=i<M.shape[1] and far[j,i]: ix.append(len(pts)); x=sk.look(*q); SM[len(pts)]=x[2]; pts.append(q)
                    else: ix.append(-1)
                edges+=[(a,b) for a,b in zip(ix,ix[1:]) if a>=0 and b>=0]
            for a,b in zip(P,P[1:]):
                for u in np.arange(0,1.001,.03):
                    q=a+(b-a)*u; i=int((q[0]-sk.a0)/st);j=int((q[1]-sk.b0)/st); v=int(round(.014/st)); have[max(0,j-1):j+2,max(0,i-v):i+v+1]=True
        # пересечения линий становятся своими точками
        res=delaunay_2d_cdt([Vector(p) for p in pts],edges,[],0,1e-7); 
        extra=[tuple(v) for v,o in zip(res[0],res[3]) if not o]; idx={}
        new=[]
        for k,(v,o) in enumerate(zip(res[0],res[3])):
            if o: idx[k]=min(o)
            else: idx[k]=len(pts)+len(new); new.append(tuple(v))
        pts+=new; edges=[(idx[a],idx[b]) for (a,b),w in zip(res[1],res[4]) if w and idx[a]!=idx[b]]
    nl=len(pts); core=M.copy()
    for _ in range(3): core[1:-1,1:-1]&=core[:-2,1:-1]&core[2:,1:-1]&core[1:-1,:-2]&core[1:-1,2:]
    core[[0,-1]]=False; core[:,[0,-1]]=False; core&=~np.isnan(D)
    for j in range(g//2,M.shape[0],g):
        for i in range(g//2+(g//2)*((j//g)%2),M.shape[1],g):
            if core[j,i]: pts.append((sk.a0+(i+.5)*st,sk.b0+(j+.5)*st)); mark(j,i)
    # глубина на краю: чуть внутри своей области
    def edge_depth(p):
        i=int((p[0]-sk.a0)/st);j=int((p[1]-sk.b0)/st); best=None
        for r in range(1,5):
            y0,y1,x0,x1=max(0,j-r),j+r+1,max(0,i-r),i+r+1; m=M[y0:y1,x0:x1]&~np.isnan(D[y0:y1,x0:x1])
            if m.any():
                yy,xx=np.nonzero(m); cs=np.stack([sk.a0+(xx+x0+.5)*st,sk.b0+(yy+y0+.5)*st],1); d=np.hypot(*(cs-p).T); k=int(np.argmin(d)); c=cs[k]
                for f in (.12,.3,.6,1.):
                    q=np.array(p)+(c-p)*f
                    if test(*q):
                        h=sk.hit(*q)
                        # продолжаем наклон до самого края
                        h2=sk.hit(*(q+(c-p)*.4)) if test(*(q+(c-p)*.4)) else None
                        if h2 and abs(h2[0]-h[0])<.004 and np.hypot(*(c-p))>1e-6: return h[0]-(h2[0]-h[0])*(f/.4)*(1. if f<.4 else .5)
                        return h[0]
                return float(D[yy[k]+y0,xx[k]+x0])
        return None
    dep=[c[0] if c else edge_depth(p) for p,c in zip(pts[:nb],calm)]; ok=[d for d in dep if d is not None]; dep=[np.median(ok) if d is None else d for d in dep]
    for (b,k),l in zip(rim,loops):      # одиночные выбросы глубины вдоль кромки
        if k<8: continue
        for _ in range(2):
            z=np.array(dep[b:b+k]); q=np.array(l); L=np.hypot(*(q-np.roll(q,1,0)).T); L2=np.roll(L,-1); e=(np.roll(z,1)*L2+np.roll(z,-1)*L)/(L+L2+1e-9); e2=(np.roll(z,2)+np.roll(z,-2))/2
            for i in np.nonzero((abs(z-e)>.005)&(abs(np.roll(z,1)-np.roll(z,-1))<.006))[0]: dep[b+i]=float(e[i])
    dep+=[LN[i+nb][0] if i+nb in LN else sk.hit(*p)[0] for i,p in enumerate(pts[nb:])]
    for r in range(rounds):
        res=delaunay_2d_cdt([Vector(p) for p in pts],edges,[],3,1e-7); tri=[]
        for f in res[2]:
            f=[res[3][v][0] if res[3][v] else -1 for v in f]
            if min(f)<0: continue
            c=np.mean([pts[v] for v in f],0); i=int((c[0]-sk.a0)/st);j=int((c[1]-sk.b0)/st)
            tri.append(f)
        # внутри или снаружи: чётность по контурам
        if len(tri)==0: return None
        ce=np.array([np.mean([pts[v] for v in f],0) for f in tri]); ins=np.zeros(len(tri),int)
        for l in loops:
            for p,q in zip(l,np.roll(l,-1,0)):
                m=(p[1]>ce[:,1])!=(q[1]>ce[:,1]); x=p[0]+(ce[:,1]-p[1])/(q[1]-p[1]+1e-30)*(q[0]-p[0]); ins+=m&(ce[:,0]<x)
        tri=[f for f,k in zip(tri,ins) if k%2]
        if r==rounds-1 or len(pts)>cap: break
        new=0
        for f in tri:
            a,b,c=[np.array(pts[v]) for v in f]; lo=np.minimum(np.minimum(a,b),c);hi=np.maximum(np.maximum(a,b),c)
            i0,i1=max(0,int((lo[0]-sk.a0)/st)),min(M.shape[1],int((hi[0]-sk.a0)/st)+1);j0,j1=max(0,int((lo[1]-sk.b0)/st)),min(M.shape[0],int((hi[1]-sk.b0)/st)+1)
            if i1<=i0 or j1<=j0: continue
            x=sk.a0+(np.arange(i0,i1)+.5)*st;y=sk.b0+(np.arange(j0,j1)+.5)*st; X,Y=np.meshgrid(x,y); q=(b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
            if abs(q)<1e-10: continue
            v=((X-a[0])*(c[1]-a[1])-(c[0]-a[0])*(Y-a[1]))/q;w=((b[0]-a[0])*(Y-a[1])-(X-a[0])*(b[1]-a[1]))/q
            m=(v>.02)&(w>.02)&(v+w<.98)&core[j0:j1,i0:i1]&~have[j0:j1,i0:i1]
            if not m.any(): continue
            z=dep[f[0]]*(1-v-w)+dep[f[1]]*v+dep[f[2]]*w; e=np.where(m,abs(D[j0:j1,i0:i1]-z),0); k=int(np.argmax(e)); jy,ix=divmod(k,e.shape[1])
            if e[jy,ix]>tol and not have[j0+jy,i0+ix]: mark(j0+jy,i0+ix); pts.append((x[ix],y[jy])); dep.append(D[j0+jy,i0+ix]); new+=1
        if not new: rounds=r+2
    # нормали углов: берём чуть внутри треугольника, тогда складки остаются острыми, а плавное — плавным
    V=[sk.pos(*p,d) for p,d in zip(pts,dep)]; F=[];N=[]
    for f in tri:
        a,b,c=[np.array(V[v]) for v in f]; n=np.cross(b-a,c-a); ln=np.linalg.norm(n)
        if ln<1e-10: continue
        n/=ln; ray=np.array(sk.ch.ray(*pts[f[0]])[1])
        if n@ray>0: f=[f[0],f[2],f[1]]; n=-n
        ce=np.mean([pts[v] for v in f],0); cn=[]; fat=ln/max((b-a)@(b-a),(c-a)@(c-a),(c-b)@(c-b))>.08
        for v in f:
            p=np.array(pts[v]); d=ce-p; l=np.hypot(*d); m=None
            if v<nb and calm[v] and calm[v][1]@n>.75: cn.append(calm[v][1]); continue
            if v in SM and SM[v]@n>.35: cn.append(SM[v]); continue
            if v in LN: cn.append(LN[v][1] if LN[v][1]@n>.75 else n); continue
            for u in (min(.5,max(.10,(.006 if v<nl else .0012)/max(l,1e-6))),.25,.5,.8,1.):
                q=p+d*u
                if close(q) or not test(*q): continue
                h=sk.hit(*q); m=sk.R.normal(sk.pos(*q,h[0]),h[1])
                if m@ray>0: m=-m
                if fat and m@n<.6: m=None; continue
                break
            cn.append(m)
        k=[m for m in cn if m is not None]; e=sum(k) if k else n; e=e/np.linalg.norm(e); cn=[e if m is None else m for m in cn]
        F.append(tuple(f));N.append(cn)
    # одинаковые углы одной вершины сводим к одной нормали
    by={}
    for k,f in enumerate(F):
        for c,v in enumerate(f): by.setdefault(v,[]).append((k,c))
    for v,L in by.items():
        left=L[:]
        while left:
            a=np.array(N[left[0][0]][left[0][1]]); g=[x for x in left if np.array(N[x[0]][x[1]])@a>.965]; m=sum(np.array(N[k][c]) for k,c in g); m/=np.linalg.norm(m)
            for k,c in g: N[k][c]=m
            left=[x for x in left if x not in g]
    G=[]
    if flange:
        for (b,k),l in zip(rim,loops):
            sg=1
            low=[len(V)+i for i in range(k)]; V+=[sk.pos(*pts[b+i],dep[b+i]+flange) for i in range(k)]
            for i in range(k):
                j=(i+1)%k
                if sk.joint(*pts[b+i]) and sk.joint(*pts[b+j]): continue
                if abs(pts[b+i][0])<1.5e-3 and abs(pts[b+j][0])<1.5e-3: continue      # ось симметрии
                G.append((b+i,low[i],low[j],b+j))
    own=rim[len(rim)-len(holes)][0] if holes else 1<<30
    return dict(V=V,F=F,N=N,G=G,rim=rim,pts=pts,dep=dep,own=own)
