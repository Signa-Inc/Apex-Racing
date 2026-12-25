# Наружная оболочка: пять развёрток, в каждой панели по меткам. Кусок с готовым результатом кладёт в npz-кэш.
import sys,os,time,pickle; H0=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,H0)
from ref import *; from charts import *; from skin import *; from feat import *
only=sys.argv[sys.argv.index('--')+1:]
R=Ref(skip=('Badge','orange','Plate'))
P=CL.index; PI=np.unique(R.i[:-1][R.c[:-1]==0])
def isl(cond):
    out=set()
    for k in PI:
        f=R.F[R.i[:-1]==k]; v=R.V[f].reshape(-1,3)
        if cond(v.min(0),v.max(0),len(f)): out.add(int(k))
    return out
CLIP=isl(lambda a,b,n:n>1500 and b[1]<-.6); BUMP=isl(lambda a,b,n:n>800 and b[1]<-1.4 and b[2]<.45)
CAB=isl(lambda a,b,n:n>1500 and a[1]<-.7 and b[1]>.9); DOOR=isl(lambda a,b,n:400<n and a[1]<-.7 and .3<b[1]<.5)
REARC=isl(lambda a,b,n:n>1500 and a[1]>.5 and b[2]>1.); RB=isl(lambda a,b,n:n>800 and a[1]>1.5 and b[2]<.5)
CAP=isl(lambda a,b,n:n<200 and a[1]>.7 and b[1]<.9 and a[2]>.75)
print('ISL',CLIP,BUMP,CAB,DOOR,REARC,RB,CAP)
def FINE(s,t):
    if .535<t<.755 and s<.9: return s>float(np.interp(t,[.535,.55,.65,.74,.755],[.846,.843,.833,.819,.812]))
    if t<.80: return True
    o,d=sk.ch.ray(s,t); h=sk.hit(s,t)[0]; return h==h and .70<o[0]+d[0]*h and o[1]+d[1]*h<2.033
LIPZ=lambda s:float(np.interp(s,[0,.3,.6,.72],[.8105,.8090,.8065,.8035]))
def lampy(s,t):
    o,d=sk.ch.ray(s,t); h=sk.hit(s,t)[0]; x,y=o[0]+d[0]*h,o[1]+d[1]*h; return .49<x<.81 and y>-2.165
def high(s,t):
    o,d=sk.ch.ray(s,t); return o[2]+d[2]*sk.hit(s,t)[0]
BLACK={P(x) for x in('Coloured','Kevlar','Carbon','Grille','Base')}
BA=np.zeros(len(CL)+1,bool)
for x in BLACK: BA[x]=True
def rules(k):
    # имя → (материал, условие на (s,t,треугольник))
    pi=lambda S,dom=lambda s,t:True:(lambda s,t,f:R.i[f] in S and dom(s,t))
    bl=lambda dom:(lambda s,t,f:BA[R.c[f]] and dom(s,t))
    gl=lambda dom:(lambda s,t,f:R.c[f]==P('Window') and dom(s,t))
    return {
     'front':[('Paint',pi(CLIP)),('Black',bl(lambda s,t:s>.8))],
     'nose':[('Paint',pi(BUMP,lambda s,t:t<float(np.interp(s,[0,.7,.78,.9,1.0,1.1,1.22,1.35],[.3465,.343,.347,.361,.372,.384,.399,.415])))),('Black',bl(lambda s,t:t<.30))],
     'cabin':[('Paint',pi(CAB)),('Paint',pi(DOOR)),('Glass',gl(lambda s,t:True)),('Black',bl(lambda s,t:t<.95 and t>-1.12))],
     'rear':[('Paint',pi(REARC,lambda s,t:t<1.72)),('Paint',pi(CAP)),('Glass',gl(lambda s,t:t>.66)),('Black',bl(lambda s,t:t<1.86 and t>.66))],
     'deck':[('Paint',pi(REARC,lambda s,t:t>=1.72 and high(s,t)>=.795)),('Glass',gl(lambda s,t:t>1.72)),('Black',bl(lambda s,t:t<1.9 and t>1.72))],
     'tail':[('Paint',pi(REARC,lambda s,t:s<.70 and t<LIPZ(s) or s>=.70 and TAIL.ray(s,t)[0][1]>1.712 and t<1.04 and FINE(s,t))),('Paint',pi(RB)),('Black',bl(lambda s,t:t<.50 or s>.86 and t<.77))],
    }[k]
CH['deck']=(Wrap(.86,lambda y:.70,.09,L=.24),(0,.745),(1.70,2.12))
TOL={'Paint':.00045,'Black':.003,'Glass':.0018,'GlassLight':.0018}
for k in only or CH:
    t0=time.time(); c=CH[k][0]; sk=Skin(R,c,CH[k][1:],st=.0035); sk.zones=[(P,ax,(min(p[0] for p in P)-.006,min(p[1] for p in P)-.007,max(p[0] for p in P)+.006,max(p[1] for p in P)+.007)) for P,ax in SLOTS.get(k,())]
    if k=='tail':
        q=[P for P,_ in SLOTS[k]]; P=[q[0][0],q[3][1],q[3][2],q[0][3]]; sk.zones=[(P,0,(P[0][0]-.03,P[0][1]-.013,P[1][0]+.012,P[2][1]+.013))]
    PK=[(np.array(a),np.array(b)) for a,b in POCKETS.get(k,())]
    def snap(Q,g):      # край кармана ищем по обмеру: где поверхность проваливается
        T=np.unique(np.concatenate([np.arange(Q[0,1]+.05,Q[-1,1]-.03,.045),Q[[0,-3,-2,-1],1]])); s=np.interp(T,Q[:,1],Q[:,0]); d=np.zeros(len(T))
        for i,y in enumerate(T):
            if y<Q[0,1]+.06: continue
            x=np.arange(-.016,.0165,.001); z=np.array([sk.raw(s[i]+u,min(y,Q[-1,1]-.012))[0] for u in x]); e=abs(z[2:]-z[:-2]); j=int(np.nanargmax(e))
            if e[j]>.0025:
                w=np.nonzero(e>.3*e[j])[0]; w=[q for q in w if abs(q-j)<6]; d[i]=x[(min(w) if g<0 else max(w)+2)]
        q=np.pad(d,1,mode='edge'); d=np.median(np.stack([q[:-2],q[1:-1],q[2:]]),0); d[-1]=d[-2]=d[-3]
        return np.stack([s+d,T],1)
    PK=[(snap(A,-1),snap(B,1)) for A,B in PK]
    for A,B in PK:
        sk.zones.append(((A,B),2,(min(A[:,0].min(),B[:,0].min())-.007,A[0,1],max(A[:,0].max(),B[:,0].max())+.007,A[-1,1]+.0065)))
    def pocket(s,t,e=0.):
        if k=='cabin' and -.88<t<.655 and 1.2235-e<s<1.2375+e: return True
        for A,B in PK:
            if A[0,1]-e<t<A[-1,1]+e:
                q=min(max(t,A[0,1]),A[-1,1])
                if np.interp(q,A[:,1],A[:,0])-e<s<np.interp(q,B[:,1],B[:,0])+e: return True
        return False
    sk.joint=lambda s,t:pocket(s,t,.0035)
    if k=='front': sk.keen=lambda s,t:t<-2.15+.12*max(0,s-.35)/.4
    
    if k in('deck','tail'): sk.share=lambda s,t:s<.745 and (t>2.05-.03*s/.72 if k=='deck' else t>.79) or k=='tail' and s>1.1 and TAIL.ray(s,t)[0][1]<1.735
    if k=='rear': sk.share=lambda s,t:t>1.70
    if k=='tail': sk.keen=lambda s,t:.50<t<.80 and .74<s<1.02
    sk.seams=[P+P[:1] if c else P for P,c in SEAMS.get(k,())]
    if k=='front': sk.patch((.505,-1.872,.832,-1.545),SEAMS['front'][0][0])
    sk.scan(); out=[]
    for mat,rule in rules(k):
        def test(s,t):
            h=sk.hit(s,t); return h[1]>=0 and bool(rule(s,t,h[1])) and not pocket(s,t)
        lab=np.full(sk.D.shape,-1)
        for j in range(sk.nb):
            for i in range(sk.na):
                f=sk.P[j,i]
                if f>=0 and rule(sk.a0+(i+.5)*sk.st,sk.b0+(j+.5)*sk.st,f) and not pocket(sk.a0+(i+.5)*sk.st,sk.b0+(j+.5)*sk.st): lab[j,i]=R.i[f] if mat=='Paint' else 0
        o,L=sk.parts(lab,jump=(.014 if k in('nose','tail') else .06) if mat=='Paint' else .02,bend=-2,least=6e-4 if mat!='Black' else 5e-4)
        for n,l,a in L:
            if mat=='Paint':
                def test(s,t,l=l):
                    h=sk.hit(s,t); return h[1]>=0 and R.i[h[1]]==l and bool(rule(s,t,h[1])) and not pocket(s,t)
            g=fit(sk,o==n,test,lab,tol=TOL[mat],gap=.006,line=.0005 if mat=='Paint' else .0013,crease=.87 if mat=='Paint' and l in BUMP|RB else 0,least=.05,lines=LINES[k] if mat=='Paint' else (),folds=FOLDS.get(k,()) if mat=='Paint' else (),holes=[P for P,_ in SLOTS.get(k,()) if mat=='Paint' and (o==n)[int((P[0][1]-sk.b0)/sk.st)+3,int((P[0][0]-sk.a0)/sk.st)+3]],flange=.010 if mat=='Paint' else .004,side=.05,rounds=11,hole=3e-4 if k=='cabin' and mat=='Paint' else 6e-5,shrink=.0012 if mat=='Paint' else 0. if 'Glass' in mat else None)
            if g: g['mat']=mat; g['chart']=k; g['label']=int(l); out.append(g)
    from parts import crease as CR
    for A,B in PK:      # дно и стенки карманов
        T=np.unique(np.concatenate([A[:,1],B[:,1]])); T=T[np.concatenate([[True],np.diff(T)>.004])]; T[-1]=A[-1,1]; E=[];Fl=[]
        for y in T:
            a,b=float(np.interp(y,A[:,1],A[:,0])),float(np.interp(y,B[:,1],B[:,0])); da,db=sk.hit(a-.0015,y)[0],sk.hit(b+.0015,y)[0]; y_=min(y,A[-1,1]-.012); a_,b_=float(np.interp(y_,A[:,1],A[:,0])),float(np.interp(y_,B[:,1],B[:,0]))
            z=[max(da*(1-u)+db*u,sk.raw(a_+(b_-a_)*u,y_)[0]) for u in(.14,.38,.62,.86)]; z=[z[0]]+z+[z[-1]]
            E.append((sk.pos(a,y,da),sk.pos(b,y,db))); Fl.append([sk.pos(a+(b-a)*u,y,d) for u,d in zip((.004,.14,.38,.62,.86,.996),z)])
        ray=np.array(sk.ch.ray(.5*(A[len(A)//2,0]+B[len(B)//2,0]),A[len(A)//2,1])[1]); n=len(T)
        def put(V,F,mat,ang,face):
            V=[tuple(map(float,v)) for v in V]; F2=[]
            for f in F:
                q=np.cross(np.array(V[f[1]])-V[f[0]],np.array(V[f[2]])-V[f[0]]); F2.append(f if q@face(np.mean([V[i] for i in f],0))>0 else f[::-1])
            out.append(dict(V=V,F=F2,N=CR(V,F2,ang),G=[],rim=[],pts=[],dep=[],mat=mat,chart=k,label=-1))
        m=6; put([p for r_ in Fl for p in r_],[t_ for i in range(n-1) for j in range(m-1) for t_ in((i*m+j,i*m+j+1,i*m+m+j+1),(i*m+j,i*m+m+j+1,i*m+m+j))],'Paint',50,lambda c:-ray)
        for sd,q in((0,0),(1,5)):
            put([p for i in range(n) for p in(E[i][sd],Fl[i][q])],[t_ for i in range(n-1) for t_ in((2*i,2*i+1,2*i+3),(2*i,2*i+3,2*i+2))],'Paint',50,lambda c,sd=sd,q=q:np.array(Fl[int(np.argmin([np.linalg.norm(np.array(x[q])-c) for x in Fl]))][3 if sd==0 else 2])-c)
        put([E[-1][0],E[-1][1]]+Fl[-1],[(0,2,3),(0,3,4),(0,4,1),(4,5,1),(5,6,1),(6,7,1)],'Black',30,lambda c:np.array(Fl[-3][2])-c)
    def plate(P,mat,ray,up):      # знак, лежащий на поверхности
        n=len(P); c=np.mean(P,0); V=[]
        for k_ in(1.,.66,.33,0.):                   # кольцами к середине: знак повторяет изгиб крыла
            for q in (P if k_ else [c]):
                q=c+(np.array(q)-c)*k_; o,d=ray(tuple(q)); h=R.t.ray_cast(o,d); V.append(tuple(np.array(h[0])-np.array(d)*.0024))
        F=[f for r_ in(0,1) for i in range(n) for f in((r_*n+i,r_*n+(i+1)%n,r_*n+n+(i+1)%n),(r_*n+i,r_*n+n+(i+1)%n,r_*n+n+i))]+[(2*n+i,2*n+(i+1)%n,3*n) for i in range(n)]
        F=[f if np.cross(np.array(V[f[1]])-V[f[0]],np.array(V[f[2]])-V[f[0]])@np.array(up)>0 else f[::-1] for f in F]; out.append(dict(V=V,F=F,N=CR(V,F,60),G=[],rim=[],pts=[],dep=[],mat=mat,chart=k,label=-1))
    if k=='front':
        plate([(-.862+y,.6505+z) for y,z in((-.039,.044),(.039,.044),(.037,.010),(.026,-.020),(.012,-.038),(0,-.0465),(-.012,-.038),(-.026,-.020),(-.037,.010))],'Badge',lambda q:((2,q[0],q[1]),(-1,0,0)),(1,0,0))
        plate([(0,-2.163),(.016,-2.160),(.018,-2.115),(0,-2.112)],'Badge',lambda q:((q[0],q[1],1),(0,0,-1)),(0,0,1))
    if k=='cabin':      # полка порога под дверью
        T=np.append(np.arange(-.86,.655,.0605),.656); IN=lambda y:.085 if y<.33 else min(.085,max(.002,sk.raw(1.214,y)[0]-sk.raw(1.247,y)[0]+.006)); V=[p for y in T for p in(sk.pos(1.2375,y,sk.hit(1.247,y)[0]),sk.pos(1.2340,y,sk.hit(1.247,y)[0]+IN(y)),sk.pos(1.2160,y,sk.hit(1.247,y)[0]+IN(y)+.001))]; F=[f for i in range(len(T)-1) for j in(0,1) for f in((3*i+j,3*i+j+1,3*i+j+4),(3*i+j,3*i+j+4,3*i+j+3))]; F=[f if np.cross(np.array(V[f[1]])-V[f[0]],np.array(V[f[2]])-V[f[0]])@np.array([1,0,1.])>0 else f[::-1] for f in F]; out.append(dict(V=V,F=F,N=CR(V,F,60),G=[],rim=[],pts=[],dep=[],mat='Paint',chart=k,label=-1))
    if k=='nose':       # чёрная подложка в зазоре над бампером
        Q=[]
        for s in np.arange(0,1.345,.045):
            z=[q for q in np.arange(.30,.52,.003) if (h:=sk.hit(s,q))[1]>=0 and BA[R.c[h[1]]]]
            if z: Q.append((s,float(np.median(z))))
        m=np.array(Q); print('Q',m.round(3).tolist()); g=np.arange(m[0,0],m[-1,0]+.001,.025); m=np.stack([g,np.interp(g,m[:,0],m[:,1])],1); q1=np.pad(m[:,1],2,mode='edge'); q1=np.median(np.stack([q1[i:len(q1)-4+i] for i in range(5)]),0); ker=np.array([1,2,3,2,1])/9.; q1=np.convolve(np.pad(q1,2,mode='edge'),ker,'valid')
        dd=np.array([np.nanmin([sk.hit(s,q-.016)[0],sk.hit(s,q+.016)[0]]) for s,q in zip(m[:,0],q1)]); dd=np.where(np.isnan(dd),np.nanmedian(dd),dd); d1=np.pad(dd,2,mode='edge'); d1=np.median(np.stack([d1[i:len(d1)-4+i] for i in range(5)]),0); d1=np.convolve(np.pad(d1,1,mode='edge'),[.25,.5,.25],'valid')
        V=[sk.pos(s,q+e,d+.011) for s,q,d in zip(m[:,0],q1,d1) for e in(-.014,.014+.012*min(1,max(0,(s-.75)/.2)))]
        F=[f for i in range(len(Q)-1) for f in((2*i,2*i+2,2*i+3),(2*i,2*i+3,2*i+1))]; out.append(dict(V=V,F=F,N=CR(V,F,60),G=[],rim=[],pts=[],dep=[],mat='Black',chart=k,label=-1)); print('GAP',Q[::4])
    if k=='front':      # фара: рамка и стекло по вырезу в капоте
        g=max((g for g in out if g['mat']=='Paint'),key=lambda g:len(g['F']))
        for b,m in g['rim']:
            L=np.array(g['pts'][b:b+m]); c2=L.mean(0)
            if abs(c2[0]-.66)<.06 and abs(c2[1]+1.99)<.08 and L[:,0].max()-L[:,0].min()<.35:
                V=np.array(g['V'][b:b+m]); c=V.mean(0); I=V+(c-V)/np.linalg.norm(V-c,axis=1)[:,None]*.013; nn=np.zeros(3)
                for i in range(m): nn+=np.cross(V[i]-c,V[(i+1)%m]-c)
                nn/=np.linalg.norm(nn); nn=nn if nn[2]>0 else -nn; W=[tuple(x-nn*.002) for x in V]+[tuple(x-nn*.001) for x in I]; F=[t_ for i in range(m) for t_ in((i,(i+1)%m,m+(i+1)%m),(i,m+(i+1)%m,m+i))]; F=[f if np.cross(np.array(W[f[1]])-W[f[0]],np.array(W[f[2]])-W[f[0]])@nn>0 else f[::-1] for f in F]
                out.append(dict(V=W,F=F,N=[[nn]*3 for _ in F],G=[],rim=[],pts=[],dep=[],mat='Black',chart=k,label=-1)); W=[tuple(x-nn*.003) for x in I]+[tuple(c-nn*.001)]; F=[(i,(i+1)%m,m) for i in range(m)]; F=[f if np.cross(np.array(W[f[1]])-W[f[0]],np.array(W[f[2]])-W[f[0]])@nn>0 else f[::-1] for f in F]
                out.append(dict(V=W,F=F,N=CR(W,F,60),G=[],rim=[],pts=[],dep=[],mat='GlassLight',chart=k,label=-1)); print('LAMP',m,V.min(0).round(3),V.max(0).round(3))
    # полы прорезей и швы
    for P,ax in SLOTS.get(k,()):
        m=len(P)//2; V=[];n=[]
        for i,(s,y) in enumerate(P):
            h=sk.hit(s,y); deep=(i<m) if ax else (i in(1,2)); V.append(sk.pos(s,y,h[0]+(.024 if deep else .003)))
        a,b,c=[np.array(V[i]) for i in(0,1,m)]; q=np.cross(b-a,c-a); q/=np.linalg.norm(q); ray=np.array(c0) if (c0:=sk.ch.ray(*P[0])[1]) else 0
        F=[(i,i+1,2*m-2-i,2*m-1-i) for i in range(m-1)]; T=[t for f in F for t in((f[0],f[1],f[2]),(f[0],f[2],f[3]))]
        if q@ray>0: q=-q
        else: T=[t[::-1] for t in T]
        T=[t if np.cross(np.array(V[t[1]])-V[t[0]],np.array(V[t[2]])-V[t[0]])@q>0 else t[::-1] for t in T]
        out.append(dict(V=V,F=T,N=[[q]*3 for _ in T],G=[],rim=[],pts=P,dep=[],mat='Paint',chart=k,label=-1))
    ribs=[(P,c,.0016) for P,c in SEAMS.get(k,())]
    for P,closed,wide in ribs:
        P=np.array(P,float); P=dense(np.vstack([P,P[:1]]) if closed else P,.05); u=np.diff(P,axis=0); u/=np.hypot(*u.T)[:,None]; w=np.vstack([u[:1],u[:-1]+u[1:],u[-1:]]); w/=np.hypot(*w.T)[:,None]; w=np.stack([-w[:,1],w[:,0]],1)*wide; V=[];N=[]
        for p,q in zip(P,w):
            for z in(p-q,p+q):
                h=sk.look(*z); a=[(z[0]+x,z[1]+y) for x,y in((.012,0),(-.012,0),(0,.012),(0,-.012))]; a=[q for q in map(lambda z:sk.look(*z),a) if q[1]>=0]; d=min(float(np.median([q[0] for q in a])),h[0]) if a else h[0]; m=sum(q[2] for q in a) if a else h[2]; V.append(sk.pos(*z,d,.0011)); N.append(m/np.linalg.norm(m))
        T=[t for i in range(len(P)-1) for t in((2*i,2*i+1,2*i+3),(2*i,2*i+3,2*i+2))]; T=[t if np.cross(np.array(V[t[1]])-V[t[0]],np.array(V[t[2]])-V[t[0]])@N[t[0]]>0 else t[::-1] for t in T]
        out.append(dict(V=V,F=T,N=[[N[i] for i in t] for t in T],G=[],rim=[],pts=P,dep=[],mat='Black',chart=k,label=-1))
    for g in sorted(out,key=lambda g:-len(g['F']))[:5]: V=np.array(g['V']); print('  TOP',k,g['mat'],len(g['F']),len(g['G']),V.min(0).round(2),V.max(0).round(2))
    pickle.dump(out,open(f'{H0}/shell_{k}.pkl','wb')); print('SHELL',k,len(out),'tri',sum(len(g['F']) for g in out),'rim',sum(2*len(g['G']) for g in out),{m:sum(len(g['F']) for g in out if g['mat']==m) for m in TOL},round(time.time()-t0,1))
