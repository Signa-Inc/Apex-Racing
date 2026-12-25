# Детали F40, построенные формулами и профилями: антикрыло, зеркала, колёса, фары, выхлоп, салон, мотор.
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

# ---------- антикрыло: сечение полки переходит в стойку через угол ----------
def sweep():
    T=[(0,0),(.03,.55),(.12,1),(.32,.98),(.52,.93),(.72,.88),(.90,1.04),(1,1.12)]           # верх (наружная сторона): доля хорды, доля толщины
    B=[(1,.80),(.90,.10),(.72,-.08),(.52,-.28),(.32,-.26),(.12,-.06),(.03,.10)]
    R=[]
    def blade(x,y0,y1,z0,zt):
        R.append([(x,y0+(y1-y0)*u,z0+(zt-z0)*w) for u,w in T+B])
    blade(0,1.820,2.079,1.0465,1.0745); blade(.2,1.815,2.076,1.047,1.0755); blade(.4,1.809,2.071,1.0475,1.077); blade(.60,1.800,2.055,1.047,1.0765); blade(.690,1.793,2.047,1.044,1.0755)
    # наружная и внутренняя кромки по высоте: y0, y1, (x перёд, середина, зад) снаружи, внутри
    def fin(z0,z1,y0,y1,o,i,dz=0):
        r=[]
        for u,w in T:
            x=np.interp(u,[0,.5,1],o); xi=np.interp(u,[0,.5,1],i); r.append((xi+(x-xi)*min(1,w) if u<.1 else x,y0+(y1-y0)*u,z0))
        for u,w in B:
            x=np.interp(u,[0,.5,1],o); xi=np.interp(u,[0,.5,1],i); r.append((xi+(x-xi)*(.75 if u==1 else .12 if u<.1 else 0),y0+(y1-y0)*u,z1))
        R.append(r)
    fin(1.0725,1.034,1.787,2.045,(.758,.752,.744),(.722,.716,.712)); fin(1.0575,1.022,1.779,2.044,(.779,.766,.755),(.735,.728,.725))
    fin(1.02,1.005,1.766,2.043,(.794,.776,.763),(.742,.735,.734)); fin(.96,.955,1.742,2.036,(.824,.806,.791),(.772,.763,.766)); fin(.90,.90,1.724,2.034,(.855,.832,.816),(.792,.788,.795)); fin(.84,.84,1.73,2.040,(.884,.855,.837),(.803,.801,.818)); fin(.79,.80,1.74,2.045,(.897,.868,.850),(.812,.815,.835))
    V,F=grid(R,True); add('Wing','Paint',V,F,38,flip=False)
sweep()

# ---------- зеркала ----------
def mirror():
    c=np.array([.905,-.606,.772]); R=[]
    for t in (0,.12,.32,.58,.82,1.):
        k=math.sqrt(max(0,1-(1-t)**2.3)); y=-.678+.128*t; s=[]
        for j in range(16):
            a=2*math.pi*j/16; ca,sa=math.cos(a),math.sin(a); e=.72; x=.078*k*math.copysign(abs(ca)**e,ca); z=.056*k*math.copysign(abs(sa)**e,sa); s.append((c[0]+x-.012*(1-t),y+.018*(x/.078),c[2]+z+.006*(1-t)))
        R.append(s)
    V,F=grid(R,True); V,F=outward(V,F,c); add('Body','Paint',V,F,50)
    n=16; rim=R[-1]; inn=[(c[0]+(p[0]-c[0])*.9,p[1]-.002,c[2]+(p[2]-c[2])*.88) for p in rim]; deep=[(p[0],p[1]-.008,p[2]) for p in inn]
    V,F=grid([rim,inn],True); add('Body','Paint',V,F,20,flip=True)
    V,F=grid([inn,deep],True); add('Body','Black',V,F,20,flip=True); add('Body','Mirror',deep,[tuple(range(n))[::-1]],20,flip=True)
    P=[]
    for t in(0,.5,1): 
        q=np.array([.800,-.655,.722])*(1-t)+np.array([.858,-.632,.758])*t; w=.034-.010*t; h=.020-.004*t; P.append([(q[0]+dx*.4*h,q[1]+dy*w,q[2]+dz*h) for dx,dy,dz in((0,-1,0),(-.5,-.6,.9),(-.5,.6,.9),(0,1,0),(.5,.6,-.9),(.5,-.6,-.9))])
    V,F=grid(P,True); V,F=outward(V,F,(.829,-.643,.74)); add('Body','Paint',V,F,50)
mirror()

# ---------- колёса ----------
def wheel(tag,c,R0,w0,w1,face,ringr,lip,phase):
    # w0,w1 — внутренний и наружный край шины; face — плоскость звезды; ringr — радиус полки; lip — наружная кромка диска
    c=(0,c[1],c[2]) if False else c; n=44; O='Wheel_'+tag
    gx=lambda k:w0+(w1-w0)*k; tp=[(lip-.006,ringr+.030),(lip+.004,ringr+.040),(w1-.001,R0-.050),(w1-.003,R0-.027),(w1-.016,R0-.009),(w1-.034,R0-.001)]
    for k in(.72,.5,.28): tp+=[(gx(k)+.005,R0),(gx(k)+.004,R0-.006),(gx(k)-.004,R0-.006),(gx(k)-.005,R0)]
    tp+=[(w0+.034,R0-.001),(w0+.016,R0-.009),(w0+.002,R0-.03),(w0,R0-.06),(w0+.02,R0-.09)]
    V,F=rev(c,tp,n); add(O,'Tire',V,F,42,mirror=False)
    # обод: полка, бочка наружу, кромка
    rp=[(face+.008,ringr-.026),(face+.0085,ringr-.004),(face+.012,ringr+.004),(lip-.012,ringr+.014),(lip-.003,ringr+.018),(lip,ringr+.024),(lip-.001,ringr+.030),(lip-.008,ringr+.033)]
    V,F=rev(c,rp,n); add(O,'Rim',V,F,35,mirror=False)
    V,F=rev(c,[(face-.004,ringr-.024),(w0+.03,ringr-.012)],36); add(O,'RimDark',V,F,60,mirror=False,flip=True); V,F=rev(c,[(w0+.030,ringr-.012),(w0+.030,.0005)],36); add(O,'Black',V,F,30,mirror=False,flip=True)
    V,F=rev(c,[(face-.080,ringr-.018),(face-.080,.0005)],36); add(O,'Black',V,F,30,mirror=False,flip=True)
    # звезда
    ro=ringr-.026; pts=[];ed=[]; loops=[]
    def loop(L):
        b=len(pts); pts.extend(L); ed.extend((b+i,b+(i+1)%len(L)) for i in range(len(L))); loops.append((b,len(L)))
    rc=.064; loop([(ro*math.cos(2*math.pi*k/n),ro*math.sin(2*math.pi*k/n)) for k in range(n)]); loop([(rc*math.cos(2*math.pi*k/20),rc*math.sin(2*math.pi*k/20)) for k in range(20)][::-1])
    rh=ro-.012; H=[]
    for k in range(5):
        a=phase+k*2*math.pi/5; hw=.375; pol=lambda r,t:(r*math.cos(a+t),r*math.sin(a+t))
        L=[pol(.101,-.05),pol(.101,.05)]; 
        A=np.array(pol(.104,.085));Bp=np.array(pol(rh-.004,hw)); L+=[tuple(A),tuple(A*.12+Bp*.88)]; L+=[pol(rh-.004,hw-.015)]; L+=[pol(rh,hw*q) for q in(.78,.4,0,-.4,-.78)]; L+=[pol(rh-.004,-hw+.015)]
        A=np.array(pol(.104,-.085));Bp=np.array(pol(rh-.004,-hw)); L+=[tuple(A*.12+Bp*.88),tuple(A)]; loop(L); H.append(L)
    res=delaunay_2d_cdt([Vector(p) for p in pts],ed,[],3,1e-7); P2=[tuple(v) for v in res[0]]
    F=[]
    for f in res[2]:
        g=np.mean([P2[v] for v in f],0); r=np.hypot(*g)
        if r<rc*.985: continue
        bad=False
        for L in H:
            q=False
            for (x0,y0),(x1,y1) in zip(L,L[1:]+L[:1]):
                if (y0>g[1])!=(y1>g[1]) and g[0]<x0+(g[1]-y0)/(y1-y0)*(x1-x0): q=not q
            bad|=q
        if not bad: F.append(tuple(f))
    V=[(face+.004*min(1,max(0,(np.hypot(*p)-.06)/.1)),c[1]+p[0],c[2]+p[1]) for p in P2]; add(O,'Rim',V,F,25,mirror=False)
    for L in H:             # стенки окон: скруглённая кромка и глубина
        m=np.mean(L,0); at=lambda k,x:[(x,c[1]+m[0]+(p[0]-m[0])*k,c[2]+m[1]+(p[1]-m[1])*k) for p in L]
        V,F=grid([at(1.,face+.0032),at(.96,face-.003),at(.95,face-.026)],True); add(O,'Rim',V,F,65,mirror=False,flip=True)
    V,F=rev(c,[(face,.064),(face-.012,.055),(face-.013,.036)],20); add(O,'Rim',V,F,30,mirror=False,flip=True)
    V,F=rev(c,[(face-.013,.036),(face+.016,.034),(face+.019,.030),(face+.012,.024),(face+.012,.0005)],14); add(O,'RimDark',V,F,30,mirror=False,flip=True)
    for k in range(22):     # болты разборного обода
        a=2*math.pi*(k+.5)/22; r=ringr-.012; p=(c[1]+r*math.cos(a),c[2]+r*math.sin(a)); V=[(face+.0135,*p)]+[(face+.008,p[0]+.0055*math.cos(b),p[1]+.0055*math.sin(b)) for b in(0,1.571,3.142,4.712)]; add(O,'RimDark',V,[(0,1,2),(0,2,3),(0,3,4),(0,4,1)],20,mirror=False)
    x=face-.062; V,F=rev(c,[(x,.158),(x+.002,.155),(x+.002,.092),(x+.012,.088),(x+.012,.03)],32); add(O,'Disc',V,F,30,mirror=False,flip=True); V,F=rev(c,[(x-.022,.092),(x-.022,.155),(x,.158)],32); add(O,'Disc',V,F,30,mirror=False,flip=True)
    # суппорт — отдельно, он не крутится
    a0=2.5 if c[1]<0 else .64; R=[]
    for k in range(6):
        a=a0-.42+.84*k/5; R.append([(x+.034 if u else x-.045,c[1]+r*math.cos(a),c[2]+r*math.sin(a)) for u,r in((1,.098),(1,.150),(1,.166),(0,.166),(0,.098))])
    V,F=grid(R,True); m=[tuple(np.mean(r,0)) for r in R]; V=V+[]; F=F+[tuple(range(5)),tuple(range(25,30))]; V,F=outward(V,F,(x-.005,c[1]+.132*math.cos(a0),c[2]+.132*math.sin(a0))); add('Caliper_'+tag,'Caliper',V,F,30,mirror=False)
FW=((0,-1.2225,.3128),.3145,.662,.9155,.8655,.206,.908); RW=((0,1.230,.3280),.3340,.620,.9680,.8720,.198,.960)
wheel('F',*FW,math.radians(54)); wheel('R',*RW,math.radians(18))

# ---------- колёсные ниши, днище ----------
for c,r,x0,a in((FW[0],.352,.50,(-.30,math.pi+.30)),(RW[0],.372,.47,(-.25,math.pi+.30))):
    V,F=rev(c,[(x0,r),(.905,r)],14,*a); add('Body','Black',V,F,60,flip=True)
    m=15; V=[(x0,c[1]+r*math.cos(a[0]+(a[1]-a[0])*k/14),c[2]+r*math.sin(a[0]+(a[1]-a[0])*k/14)) for k in range(m)]+[(x0,c[1],c[2]-.1)]; add('Body','Black',V,[(k,k+1,m) for k in range(m-1)],60)
V=[(0,-2.10,.125),(.60,-2.02,.125),(.60,-1.62,.125),(.50,-1.60,.125),(.50,-.86,.125),(.84,-.80,.125),(.84,.80,.125),(.47,.84,.125),(.47,1.60,.125),(.60,1.62,.135),(.60,1.98,.16),(0,1.98,.16)]
add('Body','Black',V,[(0,1,2,3),(0,3,4),(0,4,7),(4,5,6,7),(0,7,8,11),(8,9,10,11)],30,flip=False)

# ---------- фары под стеклом ----------
def inward(V,F,c):
    V,F=outward(V,F,c); return V,[f[::-1] for f in F]
def lamp():
    import pickle,os
    g=next(g for g in pickle.load(open(os.path.dirname(os.path.abspath(__file__))+'/shell_front.pkl','rb')) if g['mat']=='GlassLight'); top=[tuple(v) for v in g['V'][:-1]]     # край стекла по вырезу
    m=np.mean(top,0); K=len(top); lay=lambda k,z:[(m[0]+(x-m[0])*k,m[1]+(y-m[1])*k,z(q)) for x,y,q in top]
    rows=[lay(1.03,lambda q:q-.003),lay(1.0,lambda q:q-.006),lay(.97,lambda q:min(q-.030,.415)),lay(.84,lambda q:max(.334,min(q-.045,.345)))]
    V,F=grid(rows,True); V=list(V)+[(m[0],m[1],.334)]; n=len(V)-1; F=list(F)+[(3*K+a,3*K+(a+1)%K,n) for a in range(K)]; c=np.array([m[0],m[1],.41]); g=[]
    for f in F:
        a=np.array([V[q] for q in f]); q=np.cross(a[1]-a[0],a[2]-a[0]); g.append(f if q@(c-a.mean(0))>0 else f[::-1])
    add('Body','Black',V,g,25)
    # полка, на которой стоят лампы
    V,F=box((.655,-1.945,.352),(.085,.040,.014),.006); add('Body','Black',V,F,25)
    # два прямоугольных фонаря: корпус, хромированный ободок, рифлёное стекло
    for x0,x1,y,z,h in((.553,.655,-2.000,.398,.034),(.668,.752,-1.968,.410,.032)):
        cx=(x0+x1)/2; w=(x1-x0)/2; d=np.array([.06,-.93,.36]); d/=np.linalg.norm(d); sd=np.cross(d,(0,0,1)); sd/=-np.linalg.norm(sd); up=np.cross(d,sd); up*=np.sign(up[2]); o=np.array([cx,y,z]); q=lambda a,b,e:tuple(o+sd*a*w+up*b*h+d*e)
        ring=[(-.90,-1),(-.45,-1),(0,-1),(.45,-1),(.90,-1),(1,-.82),(1,0),(1,.82),(.90,1),(.45,1),(0,1),(-.45,1),(-.90,1),(-1,.82),(-1,0),(-1,-.82)]
        lay=lambda k,e:[q(a*k,b*k,e) for a,b in ring]; mid=tuple(o-d*.02)
        V,F=grid([lay(.80,-.055),lay(1.02,-.035),lay(1.02,-.004)],True); V,F=outward(V,F,mid); add('Body','Black',V,F,30)
        V,F=grid([lay(1.02,-.004),lay(1.0,.001),lay(.94,.002),lay(.92,-.002)],True); V,F=outward(V,F,tuple(o-d*.05)); add('Body','Chrome',V,F,40)
        V,F=grid([lay(.92,-.002),lay(.70,.0045),lay(.35,.0070)],True); V=list(V)+[q(0,0,.0078)]; F=list(F)+[(32+a,32+(a+1)%16,48) for a in range(16)]; V,F=outward(V,F,tuple(o-d*.05)); add('Body','Light',V,F,60)
        for k in range(1,6):
            a=-1+k/3.; V=[q(a-.02,-.86,.0062),q(a+.02,-.86,.0062),q(a+.02,.86,.0062),q(a-.02,.86,.0062)]; V,F=outward(V,[(0,1,2,3)],mid); add('Body','Chrome',V,F,20)
    # нити обогрева на стекле
    for k in range(4):
        y=-2.085+.052*k; z=lambda x:.372+(y+2.140)*(.4865-.372)/.272+.0035; a,b=(.545,.705+.085*(k+.4)/4); V=[(a,y-.0009,z(a)),(b,y-.0009,z(b)),(b,y+.0009,z(b)),(a,y+.0009,z(a))]; V,F=outward(V,[(0,1,2,3)],(.65,-2,.2)); add('Body','GlassOrange',V,F,20)
lamp()
# боковые повторители и передние габариты
V,F=revy((0,0,0),[(0,0)],3)
def dome(o,mat,c,n,r,h,seg=10):
    n=np.array(n,float); n/=np.linalg.norm(n); a=np.cross(n,(0,0,1)); a/=np.linalg.norm(a); b=np.cross(n,a); R=[[np.array(c)+n*h*t+(a*math.cos(2*math.pi*k/seg)+b*math.sin(2*math.pi*k/seg))*r*q for k in range(seg)] for t,q in((-.2,1),(.35,.95),(.8,.6),(1,.02))]; V,F=grid(R,True); V,F=outward(V,F,np.array(c)-n*r); add(o,mat,V,F,50)
dome('Body','Chrome',(.903,-1.626,.481),(1,-.30,.05),.0155,.008,12)
# щиток на крыле и знак на носу
SH=[(-.078/2,.0415),(.078/2,.0415),(.037,.010),(.026,-.020),(.012,-.038),(0,-.0465),(-.012,-.038),(-.026,-.020),(-.037,.010)]
# решётка между фонарями и номер
L=[(0,2.0275),(.2,2.0265),(.4,2.0175),(.62,2.000),(.75,1.984),(.84,1.970)]; R=[[(x,y-.002+.004*k,z) for x,y in L] for k,z in((0,.488),(1,.790))]; V,F=grid(R); add('Body','Black',V,F,40)
def tailframe():                                # рамка проёма: плавная кромка краски и чёрный уплотнитель
    q=np.load(__import__('os').path.dirname(__import__('os').path.abspath(__file__))+'/rim2.npy'); C=q[:,:2].copy(); y=np.nanmax(q[:,3:6],1); s=np.append(0,np.cumsum(np.hypot(*np.diff(C,axis=0).T))); u=np.linspace(0,s[-1],110); C=np.stack([np.interp(u,s,C[:,0]),np.interp(u,s,C[:,1])],1); y=np.interp(u,s,y)
    k=np.array([1,2,3,2,1])/9.; sm=lambda v:np.convolve(np.pad(v,2,mode='edge'),k,'valid'); C=np.stack([sm(C[:,0]),sm(C[:,1])],1); y=sm(sm(y)); C[0,0]=C[-1,0]=0
    T=np.gradient(C,axis=0); T/=np.linalg.norm(T,axis=1)[:,None]; N=np.stack([T[:,1],-T[:,0]],1); N[0]=(0,-1); N[-1]=(0,1)
    at=lambda o,d:[(max(0,c[0]+n[0]*o),v+d,c[1]+n[1]*o) for c,n,v in zip(C,N,y)]
    for rows,m,a in(([at(.0135,-.0012),at(.0120,.0009),at(.003,.0012),at(.0002,-.0010),at(-.0012,-.030)],'Paint',40),([at(-.0010,-.012),at(-.0035,-.010),at(-.0065,-.012),at(-.0065,-.040)],'Black',40)):
        V,F=grid(rows); f=F[len(F)//2-60]; P_=np.array(V); nn=np.cross(P_[F[0][1]]-P_[F[0][0]],P_[F[0][2]]-P_[F[0][0]]); add('Body',m,V,F,a,flip=nn[1]<0)
tailframe()
for x in np.arange(.06,.80,.105):               # винты сетки
    for z in(.532,.752): dome('Body','Chrome',(x,float(np.interp(x,[p[0] for p in L],[p[1] for p in L]))+.0015,z),(0,1,0),.0035,.0015,6)
V=[(x,2.0385+.004*(z>.6),z) for x,z in((-.150,.578),(-.144,.572),(.144,.572),(.150,.578),(.150,.718),(.144,.724),(-.144,.724),(-.150,.718))]; add('Body','Plate',V,[tuple(range(8))],20,mirror=False,flip=True)
# ---------- круглые фонари сзади ----------
for x,y in((.553,2.022),(.721,2.008)):
    c=(x,0,.650); add('Body','Black',*revy(c,[(y-.06,.074),(y+.030,.074),(y+.036,.071),(y+.037,.064),(y+.026,.060)],28),35,flip=True)
    add('Body','Taillight',*revy(c,[(y+.026,.060),(y+.033,.052),(y+.036,.034)],28),50,flip=True); add('Body','Chrome',*revy(c,[(y+.036,.034),(y+.034,.030)],28),30,flip=True); add('Body','GlassOrange' if x>.6 else 'Light',*revy(c,[(y+.034,.030),(y+.039,.018),(y+.040,.0005)],20),50,flip=True)
# противотуманные прямоугольники в бампере
V,F=box((.715,1.992,.352),(.076,.020,.031),.005); add('Body','Chrome',V,F,25); V,F=box((.715,2.0105,.352),(.069,.004,.025),.003); add('Body','Light',V,F,25)
# ---------- выхлоп: три трубы ----------
for x in(0,.088):
    c=(x,0,.303); V,F=revy(c,[(1.95,.040),(2.092,.040),(2.095,.038),(2.092,.035),(1.99,.034)],22); add('Body','Pipe',V,F,40,flip=True,mirror=x>0); V,F=revy(c,[(1.99,.034),(1.99,.0005)],22); add('Body','Black',V,F,40,flip=True,mirror=x>0)
V=[(x,2.015,z) for x,z in((0,.245),(.12,.250),(.150,.303),(.12,.356),(0,.361))]; add('Body','Black',V,[(0,1,2,3,4)],20,flip=True)
# ---------- дворник ----------
add('Body','Black',*tube([(.02,-1.085,.768),(-.12,-1.035,.785),(-.42,-.915,.790)],.006,6),60,mirror=False); add('Body','Black',*tube([(-.20,-.985,.800),(-.62,-.875,.735)],.0045,5),60,mirror=False)

# ---------- салон ----------
def extr(o,mat,P,x0,x1,ang=35,mirror=False,flip=False):   # профиль (y, z) вдоль X, торцы закрыты
    V=[(x0,*p) for p in P]+[(x1,*p) for p in P]; n=len(P); F=[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]+[tuple(range(n))[::-1],tuple(range(n,2*n))]; add(o,mat,V,F,ang,mirror,flip)
extr('Interior','Black',[(-1.05,.44),(-1.03,.715),(-.86,.758),(-.70,.765),(-.655,.750),(-.640,.715),(-.665,.62),(-.72,.50)],-.66,.66,40,flip=True)
extr('Interior','Black',[(-.90,.755),(-.82,.808),(-.70,.822),(-.640,.812),(-.635,.795),(-.665,.70)],.14,.49,40,flip=True)
V=[(.158,-.6455,.708),(.472,-.6455,.708),(.472,-.638,.796),(.158,-.638,.796)]; add('Interior','RimDark',V,[(0,1,2,3)],20,mirror=False,flip=True)
for x,r in((.255,.036),(.375,.036),(.315,.020)):
    n=16; V=[(x,-.6365,.752)]+[(x+r*math.cos(2*math.pi*k/n),-.6372,.752+r*math.sin(2*math.pi*k/n)) for k in range(n)]; add('Interior','Chrome',V,[(0,1+k,1+(k+1)%n) for k in range(n)],20,mirror=False,flip=True)
# пол, пороги, перегородка, тоннель
V=[(0,-1.05,.15),(.67,-1.05,.15),(.70,.60,.15),(0,.60,.15),(.67,-1.05,.715),(.70,.60,.745),(0,.64,.90),(.47,.64,.90)]
add('Interior','Black',V,[(0,1,2,3),(1,4,5,2),(3,2,5,7,6)],30)
extr('Interior','Black',[(-.75,.15),(-.75,.33),(-.45,.36),(.10,.37),(.42,.40),(.62,.40),(.62,.15)],-.085,.085,30,flip=True)
add('Interior','Chrome',*tube([(.0,-.30,.36),(.0,-.31,.46)],.006,6),60,mirror=False); dome('Interior','Black',(0,-.31,.465),(0,.01,1),.022,.024,10)
def seat(cx):
    # путь по сиденью: подушка и спинка; ширина и высота валиков на каждой станции
    S=[(-.46,.285,.21,.02),(-.44,.325,.235,.05),(-.30,.300,.245,.085),(-.12,.262,.245,.095),(.00,.262,.235,.090),(.07,.330,.235,.085),(.115,.470,.245,.100),(.155,.620,.250,.095),(.195,.740,.205,.045),(.225,.830,.120,.018),(.245,.905,.105,.012),(.262,.935,.085,.0)]
    R=[];Bk=[]
    for i,(y,z,w,h) in enumerate(S):
        a=np.array(S[min(i+1,len(S)-1)][:2])-np.array(S[max(i-1,0)][:2]); a/=np.linalg.norm(a); n=np.array([-a[1],a[0]]); R.append([(cx+w*u,y+n[0]*h*v,z+n[1]*h*v) for u,v in((-1.04,.15),(-1,.85),(-.88,1.),(-.70,.55),(-.52,.06),(0,0),(.52,.06),(.70,.55),(.88,1.),(1,.85),(1.04,.15))]); Bk.append([(cx+w*u,y-n[0]*d,z-n[1]*d) for u,d in((1.04,-h*.15),(.92,.035),(0,.045),(-.92,.035),(-1.04,-h*.15))])
    add('Interior','Leather',*grid(R),50,mirror=False,flip=True); add('Interior','Black',*grid(Bk),50,mirror=False,flip=True)
    for q in(R[0]+Bk[0][1:4],R[-1]+Bk[-1][1:4]): add('Interior','Black',q,[tuple(range(len(q)))],30,mirror=False,flip=q[0][1]>0)
seat(.315); seat(-.315)
def steer():
    c=np.array([.315,-.492,.700]); ax=np.array([0,.92,.39]); ax/=np.linalg.norm(ax); u=np.array([1.,0,0]); v=np.cross(ax,u); R=[]
    for i in range(28):
        a=2*math.pi*i/28; d=u*math.cos(a)+v*math.sin(a); R.append([c+d*(.170+.0135*math.cos(b))+ax*.0135*math.sin(b) for b in [2*math.pi*k/7 for k in range(7)]])
    R.append(R[0]); V,F=grid(R,True); add('SteeringWheel','Leather',V,F,70,mirror=False,flip=True)
    for a in(math.radians(0),math.radians(180),math.radians(90)):
        d=u*math.cos(a)+v*math.sin(a); e=np.cross(ax,d); V=[]
        for r,w in((.03,.022),(.165,.013)):
            for s,t in((-1,-1),(1,-1),(1,1),(-1,1)): V.append(c-ax*.018*(1-r/.17)+d*r+e*w*s+ax*.003*t)
        V,F=outward(V,[(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],c-ax*.01+d*.1); add('SteeringWheel','Black',V,F,20,mirror=False)
    a=[[c+(u*math.cos(2*math.pi*k/16)+v*math.sin(2*math.pi*k/16))*r+ax*h for k in range(16)] for r,h in((.036,-.055),(.036,-.012),(.030,-.004),(.001,-.002))]; V,F=grid(a,True); V,F=outward(V,F,c-ax*.03); add('SteeringWheel','Black',V,F,40,mirror=False)
steer()
