# Общие детали для моих машин: колёса, фары, зеркала, сиденья, руль, ниши.
import numpy as np, math
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
from kit import *
def dome(o,mat,c,n,r,h,seg=10):
    n=np.array(n,float); n/=np.linalg.norm(n); a=np.cross(n,(0,0,1) if abs(n[2])<.9 else (1,0,0)); a/=np.linalg.norm(a); b=np.cross(n,a); R=[[np.array(c)+n*h*t+(a*math.cos(2*math.pi*k/seg)+b*math.sin(2*math.pi*k/seg))*r*q for k in range(seg)] for t,q in((-.2,1),(.35,.95),(.8,.6),(1,.02))]; V,F=grid(R,True); V,F=outward(V,F,np.array(c)-n*r); add(o,mat,V,F,50)
def wheel(tag,c,R0,w0,w1,face,ringr,lip,phase,spokes=5,hw=.375,ri=.101,hub=.085,mat="Rim",caliper=None,holes=None,dish=None,bolts=22):
    # w0,w1 — внутренний и наружный край шины; face — плоскость звезды; ringr — радиус полки; lip — наружная кромка диска
    c=(0,c[1],c[2]) if False else c; n=44; O='Wheel_'+tag
    gx=lambda k:w0+(w1-w0)*k; tp=[(lip-.006,ringr+.030),(lip+.004,ringr+.040),(w1-.001,R0-.050),(w1-.003,R0-.027),(w1-.016,R0-.009),(w1-.034,R0-.001)]
    for k in(.72,.5,.28): tp+=[(gx(k)+.005,R0),(gx(k)+.004,R0-.006),(gx(k)-.004,R0-.006),(gx(k)-.005,R0)]
    tp+=[(w0+.034,R0-.001),(w0+.016,R0-.009),(w0+.002,R0-.03),(w0,R0-.06),(w0+.02,R0-.09)]
    V,F=rev(c,tp,n); add(O,'Tire',V,F,42,mirror=False)
    # обод: полка, бочка наружу, кромка
    rp=[(face+.008,ringr-.026),(face+.0085,ringr-.004),(face+.012,ringr+.004),(lip-.012,ringr+.014),(lip-.003,ringr+.018),(lip,ringr+.024),(lip-.001,ringr+.030),(lip-.008,ringr+.033)]
    V,F=rev(c,rp,n); add(O,mat,V,F,35,mirror=False)
    V,F=rev(c,[(face-.004,ringr-.024),(w0+.03,ringr-.012)],36); add(O,'RimDark',V,F,60,mirror=False,flip=True); V,F=rev(c,[(w0+.030,ringr-.012),(w0+.030,.0005)],36); add(O,'Black',V,F,30,mirror=False,flip=True)
    V,F=rev(c,[(face-.080,ringr-.018),(face-.080,.0005)],36); add(O,'Black',V,F,30,mirror=False,flip=True)
    # звезда
    ro=ringr-.026; pts=[];ed=[]; loops=[]
    def loop(L):
        b=len(pts); pts.extend(L); ed.extend((b+i,b+(i+1)%len(L)) for i in range(len(L))); loops.append((b,len(L)))
    rc=.064; loop([(ro*math.cos(2*math.pi*k/n),ro*math.sin(2*math.pi*k/n)) for k in range(n)]); loop([(rc*math.cos(2*math.pi*k/20),rc*math.sin(2*math.pi*k/20)) for k in range(20)][::-1])
    rh=ro-.012; H=[]
    dish=dish or (lambda r:.004*min(1,max(0,(r-.06)/.1)))
    for k in range(spokes if holes is None else holes[0]):
        a=phase+k*2*math.pi/(holes[0] if holes else spokes); pol=lambda r,t:(r*math.cos(a+t),r*math.sin(a+t))
        if holes:
            o_=pol(holes[1],0); L=[(o_[0]+holes[2]*math.cos(b),o_[1]+holes[2]*math.sin(b)) for b in np.linspace(0,2*math.pi,11)[:-1]]; loop(L); H.append(L); continue
        L=[pol(ri,-.05),pol(ri,.05)]; 
        A=np.array(pol(ri+.003,hub));Bp=np.array(pol(rh-.004,hw)); L+=[tuple(A),tuple(A*.12+Bp*.88)]; L+=[pol(rh-.004,hw-.015)]; L+=[pol(rh,hw*q) for q in(.78,.4,0,-.4,-.78)]; L+=[pol(rh-.004,-hw+.015)]
        A=np.array(pol(ri+.003,-hub));Bp=np.array(pol(rh-.004,-hw)); L+=[tuple(A*.12+Bp*.88),tuple(A)]; loop(L); H.append(L)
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
    V=[(face+dish(np.hypot(*p)),c[1]+p[0],c[2]+p[1]) for p in P2]; add(O,mat,V,F,25,mirror=False)
    for L in H:             # стенки окон: скруглённая кромка и глубина
        m=np.mean(L,0); dd=dish(np.hypot(*m))-.004 if holes else 0.; at=lambda k,x:[(x,c[1]+m[0]+(p[0]-m[0])*k,c[2]+m[1]+(p[1]-m[1])*k) for p in L]
        V,F=grid([at(1.,face+.0032+dd),at(.96,face-.003+dd),at(.95,face-.026+dd)],True); add(O,mat,V,F,65,mirror=False,flip=True)
    V,F=rev(c,[(face,.064),(face-.012,.055),(face-.013,.036)],20); add(O,mat,V,F,30,mirror=False,flip=True)
    V,F=rev(c,[(face-.013,.036),(face+.016,.034),(face+.019,.030),(face+.012,.024),(face+.012,.0005)],14); add(O,'RimDark',V,F,30,mirror=False,flip=True)
    for k in range(bolts):     # болты разборного обода
        a=2*math.pi*(k+.5)/bolts; r=ringr-.012; p=(c[1]+r*math.cos(a),c[2]+r*math.sin(a)); V=[(face+.0135,*p)]+[(face+.008,p[0]+.0055*math.cos(b),p[1]+.0055*math.sin(b)) for b in(0,1.571,3.142,4.712)]; add(O,'RimDark',V,[(0,1,2),(0,2,3),(0,3,4),(0,4,1)],20,mirror=False)
    x=face-.062; V,F=rev(c,[(x,.158),(x+.002,.155),(x+.002,.092),(x+.012,.088),(x+.012,.03)],32); add(O,'Disc',V,F,30,mirror=False,flip=True); V,F=rev(c,[(x-.022,.092),(x-.022,.155),(x,.158)],32); add(O,'Disc',V,F,30,mirror=False,flip=True)
    # суппорт — отдельно, он не крутится
    a0=caliper if caliper is not None else 2.5 if c[1]<0 else .64; R=[]
    for k in range(6):
        a=a0-.42+.84*k/5; R.append([(x+.034 if u else x-.045,c[1]+r*math.cos(a),c[2]+r*math.sin(a)) for u,r in((1,.098),(1,.150),(1,.166),(0,.166),(0,.098))])
    V,F=grid(R,True); m=[tuple(np.mean(r,0)) for r in R]; V=V+[]; F=F+[tuple(range(5)),tuple(range(25,30))]; V,F=outward(V,F,(x-.005,c[1]+.132*math.cos(a0),c[2]+.132*math.sin(a0))); add('Caliper_'+tag,'Caliper',V,F,30,mirror=False)
def extr(o,mat,P,x0,x1,ang=35,mirror=False,flip=False):   # профиль (y, z) вдоль X, торцы закрыты
    V=[(x0,*p) for p in P]+[(x1,*p) for p in P]; n=len(P); F=[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]+[tuple(range(n))[::-1],tuple(range(n,2*n))]; add(o,mat,V,F,ang,mirror,flip)
def seat(cx,dy=0,dz=0,mat="Leather",back="Black"):
    # путь по сиденью: подушка и спинка; ширина и высота валиков на каждой станции
    S=[(-.46,.285,.21,.02),(-.44,.325,.235,.05),(-.30,.300,.245,.085),(-.12,.262,.245,.095),(.00,.262,.235,.090),(.07,.330,.235,.085),(.115,.470,.245,.100),(.155,.620,.250,.095),(.195,.740,.205,.045),(.225,.830,.120,.018),(.245,.905,.105,.012),(.262,.935,.085,.0)]
    S=[(a+dy,b+dz,c_,d_) for a,b,c_,d_ in S]; R=[];Bk=[]
    for i,(y,z,w,h) in enumerate(S):
        a=np.array(S[min(i+1,len(S)-1)][:2])-np.array(S[max(i-1,0)][:2]); a/=np.linalg.norm(a); n=np.array([-a[1],a[0]]); R.append([(cx+w*u,y+n[0]*h*v,z+n[1]*h*v) for u,v in((-1.04,.15),(-1,.85),(-.88,1.),(-.70,.55),(-.52,.06),(0,0),(.52,.06),(.70,.55),(.88,1.),(1,.85),(1.04,.15))]); Bk.append([(cx+w*u,y-n[0]*d,z-n[1]*d) for u,d in((1.04,-h*.15),(.92,.035),(0,.045),(-.92,.035),(-1.04,-h*.15))])
    add('Interior',mat,*grid(R),50,mirror=False,flip=True); add('Interior',back,*grid(Bk),50,mirror=False,flip=True)
    for q in(R[0]+Bk[0][1:4],R[-1]+Bk[-1][1:4]): add('Interior','Black',q,[tuple(range(len(q)))],30,mirror=False,flip=q is not None and q[0][2]>.6+dz)
def steer(c,r=.170,rim="Leather"):
    c=np.array(c,float); ax=np.array([0,.92,.39]); ax/=np.linalg.norm(ax); u=np.array([1.,0,0]); v=np.cross(ax,u); R=[]
    for i in range(28):
        a=2*math.pi*i/28; d=u*math.cos(a)+v*math.sin(a); R.append([c+d*(r+.0135*math.cos(b))+ax*.0135*math.sin(b) for b in [2*math.pi*k/7 for k in range(7)]])
    R.append(R[0]); V,F=grid(R,True); add('SteeringWheel',rim,V,F,70,mirror=False,flip=True)
    for a in(math.radians(0),math.radians(180),math.radians(90)):
        d=u*math.cos(a)+v*math.sin(a); e=np.cross(ax,d); V=[]
        for r_,w in((.03,.022),(r-.005,.013)):
            for s,t in((-1,-1),(1,-1),(1,1),(-1,1)): V.append(c-ax*.018*(1-r_/.17)+d*r_+e*w*s+ax*.003*t)
        V,F=outward(V,[(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],c-ax*.01+d*.1); add('SteeringWheel','Black',V,F,20,mirror=False)
    a=[[c+(u*math.cos(2*math.pi*k/16)+v*math.sin(2*math.pi*k/16))*r+ax*h for k in range(16)] for r,h in((.036,-.055),(.036,-.012),(.030,-.004),(.001,-.002))]; V,F=grid(a,True); V,F=outward(V,F,c-ax*.03); add('SteeringWheel','Black',V,F,40,mirror=False)

def bowl(rim,d,depth,mat='Black',obj='Body',shrink=.9,floor=None,mirror=True,off=0.):   # закрытая чаша внутрь от края выреза; d — куда смотрит фара
    P=np.array(rim[0],float); d=np.array(d,float); d/=np.linalg.norm(d); m=P.mean(0); flat=lambda k:P+(m-P-np.outer((m-P)@d,d))*(1-k)
    deep=(P@d).min()-depth; R=[P+0,flat(.985)-d*.004]; e=flat(shrink); e=e+np.outer(deep-e@d,d); R+=[e]; n=len(P); c=e.mean(0); V=[tuple(p) for r in R for p in r]+[tuple(c)]; F=[]
    for r in range(len(R)-1):
        for i in range(n): F.append((r*n+i,r*n+(i+1)%n,r*n+n+(i+1)%n,r*n+n+i))
    F+=[((len(R)-1)*n+i,(len(R)-1)*n+(i+1)%n,len(V)-1) for i in range(n)]; A=np.array(V); q=m+d*.0; G=[]
    for f in F:
        a=A[list(f)]; nn=np.cross(a[1]-a[0],a[2]-a[0]); G.append(f if nn@(q-a.mean(0))>0 else f[::-1])
    add(obj,mat,V,G,30,mirror); return c,d
def cover(rim,d,mat='GlassLight',obj='Body',off=-.0015,bulge=.004,mirror=True,k0=1.):   # стекло фары: край по вырезу, середина чуть выпуклая
    P=np.array(rim[0],float); d=np.array(d,float); d/=np.linalg.norm(d); m=P.mean(0); N=np.array(rim[1],float); L=[]
    for k,b in((k0,0),(.92*k0,.35),(.75*k0,.7),(.45*k0,.93)): L.append(P*k+m*(1-k)+N*off+d*bulge*b)
    n=len(P); V=[tuple(p) for r in L for p in r]+[tuple(m+d*(bulge+0*off)+N.mean(0)*off)]; F=[(r*n+i,r*n+(i+1)%n,r*n+n+(i+1)%n,r*n+n+i) for r in range(3) for i in range(n)]+[(3*n+i,3*n+(i+1)%n,4*n) for i in range(n)]; V,F=outward(V,F,tuple(m-d*.3)); add(obj,mat,V,F,60,mirror)
def lathe(c,d,prof,n=28,obj='Body',mat='Black',mirror=True,ang=35,flip=False):          # тело вращения вокруг d: (вперёд, радиус)
    d=np.array(d,float); d/=np.linalg.norm(d); a=np.cross(d,(0,0,1)); a/=np.linalg.norm(a); b=np.cross(a,d); c=np.array(c,float)
    V,F=grid([[c+d*t+(a*math.cos(2*math.pi*k/n)+b*math.sin(2*math.pi*k/n))*r for k in range(n)] for t,r in prof],True); A=np.array(V); f=F[0]; add(obj,mat,V,F,ang,mirror,flip)
def drum(c,d,R,depth=.09,n=28,lens='Light',mirror=True,body='Black',ring='Chrome'):     # круглая фара: корпус, ободок, рифлёное стекло
    lathe(c,d,[(-depth,.0005),(-depth*.95,R*.45),(-depth*.6,R*.80),(-depth*.2,R*.98),(0,R),(.004,R*.995)],n,mat=body,mirror=mirror)
    lathe(c,d,[(.004,R*.995),(.006,R*.97),(.004,R*.93),(-.001,R*.915)],n,mat=ring,mirror=mirror); lathe(c,d,[(-.001,R*.915),(.006,R*.7),(.010,R*.36),(.0115,.0005)],n,mat=lens,mirror=mirror,ang=60)
def mirror(c,w,h,foot,mat='Paint',depth=.12):                # зеркало: корпус, стекло, ножка до точки foot
    c=np.array(c,float); R=[]
    for t in(0,.12,.32,.58,.82,1.):
        k=math.sqrt(max(0,1-(1-t)**2.3)); y=c[1]-depth*.55+depth*t; s=[]
        for j in range(18):
            a=2*math.pi*j/18; ca,sa=math.cos(a),math.sin(a); e=.62; s.append((c[0]+w*k*math.copysign(abs(ca)**e,ca),y,c[2]+h*k*math.copysign(abs(sa)**e,sa)))
        R.append(s)
    V,F=outward(*grid(R,True),c); add('Body',mat,V,F,50); n=18; rim=R[-1]; inn=[(c[0]+(p[0]-c[0])*.9,p[1]-.002,c[2]+(p[2]-c[2])*.88) for p in rim]; deep=[(p[0],p[1]-.008,p[2]) for p in inn]
    add('Body',mat,*grid([rim,inn],True),20,flip=True); add('Body','Black',*grid([inn,deep],True),20,flip=True); add('Body','Mirror',deep,[tuple(range(n))[::-1]],20,flip=True)
    f=np.array(foot,float); g=c+np.array([-w*.55,-.005,-h*.35]); P=[[tuple(f*(1-t)+g*t+np.array([dx*.4*q,dy*o,dz*q])) for dx,dy,dz in((0,-1,0),(-.5,-.6,.9),(-.5,.6,.9),(0,1,0),(.5,.6,-.9),(.5,-.6,-.9))] for t,o,q in((0,.034,.020),(.5,.028,.018),(1,.022,.015))]
    V,F=outward(*grid(P,True),(f+g)/2); add('Body',mat,V,F,50)
def arch(c,r,x0,x1,a,mat='Black',n=18):                      # колёсная ниша с закрытой внутренней стенкой
    add('Body',mat,*rev(c,[(x0,r),(x1,r)],n,*a),60,flip=True); add('Body',mat,*rev(c,[(x0,r),(x0,.0005)],n,*a),30,flip=True)
def plate(o,mat,P,mirror=True,up=(0,0,1)):
    A=np.array(P,float); n=np.cross(A[1]-A[0],A[2]-A[0]); add(o,mat,P,[tuple(range(len(P))) if n@np.array(up)>0 else tuple(range(len(P)))[::-1]],20,mirror)

def onrim(P):                    # поверхность через край выреза: y от x и z
    P=np.array(P); A=lambda x,z:np.stack([0*x+1,x,x*x,z],-1); k=np.linalg.lstsq(A(P[:,0],P[:,2]),P[:,1],rcond=None)[0]; return lambda x,z:float(A(np.float64(x),np.float64(z))@k)

def cabin(at,dy=0.,dz=0.,w=.69,front=-.76,back=.60,shelf=(1.17,1.60),belt=.835,bench=True,seats='Leather',wall=(None,1.12),roof=1.150,mir=-.11,cx=.36,floor=.20,inset=.035,tunnel=True):
    """Салон: пол, перегородки по форме кузова, панель, приборы, кресла, руль. at(o,d) — точка на кузове, dy/dz — сдвиг всего набора, w — полуширина панели."""
    import body; fl=body.fillet; wall=(front if wall[0] is None else wall[0],wall[1]); I='Interior'; B_=lambda *a,**k:add(I,*a,**k); Y=lambda P:[(y+dy,z+dz) for y,z in P]
    plate(I,'Black',[(0,front,floor),(w+.08,front,floor),(w+.08,back,floor),(0,back,floor)]); plate(I,'Black',[(0,front,floor),(w+.08,front,floor),(w+.05,front+.05,belt-.03),(0,front+.02,belt-.02)],up=(0,1,0))
    G_=[[(float(at((.3,y,z),(1,0,0))[0])-inset,y,z) for y in np.linspace(*wall,9)] for z in(floor,floor+.25,belt-.13,belt)]; G_=[[(min(x,w+.105),y,z) for x,y,z in r] for r in G_]; V,F=grid(G_); A=np.array(V); B_('Leather',V,F,40,flip=np.cross(A[F[0][1]]-A[F[0][0]],A[F[0][2]]-A[F[0][0]])[0]>0)
    if shelf:
        plate(I,'Black',[(0,back+.02,floor),(w+.08,back+.02,floor),(w+.08,back+.06,floor+.24),(0,back+.06,floor+.24)],up=(0,-1,0)); a,b=shelf; za,zb=belt+.04,belt+.075; plate(I,'Black',[(0,a,za),(w-.02,a,za),(w-.06,b,zb),(0,b,zb)])
    if bench:
        for s_ in(1,-1): x0,x1=sorted((.05*s_,(w-.07)*s_)); extr(I,'Leather',fl([(back+.02,floor+.16),(back+.02,floor+.275),(back+.42,floor+.245),(shelf[0]-.01,belt+.02),(shelf[0]+.10,belt+.02),(shelf[0]-.02,floor+.14)],.04,3),x0,x1,45,mirror=False)
    extr(I,'Black',fl(Y([(-.755,.50),(-.765,.845),(-.62,.880),(-.52,.876),(-.500,.845),(-.505,.800),(-.56,.66),(-.62,.52)]),.03,3),-w,w,45); extr(I,'Black',fl(Y([(-.66,.862),(-.60,.922),(-.51,.930),(-.488,.910),(-.500,.840)]),.02,3),cx-.20,cx+.18,40,mirror=False)
    c=lambda x,y,z:(x+cx-.36,y+dy,z+dz); out=c(.35,-.8,.86)
    B_('RimDark',*outward([c(.185,-.492,.822),c(.515,-.492,.822),c(.515,-.484,.905),c(.185,-.484,.905)],[(0,1,2,3)],out),20,mirror=False)
    for x,r in((.255,.030),(.355,.036),(.450,.030)):
        lathe(c(x,-.488,.864),(0,1,-.10),[(.0,r),(.006,r),(.006,r*.86),(.002,r*.84)],18,I,'Chrome',mirror=False); lathe(c(x,-.488,.864),(0,1,-.10),[(.002,r*.84),(.002,.0005)],18,I,'Black',mirror=False)
        B_('Red',*outward([c(x-.002,-.4835,.862),c(x+.002,-.4835,.862),c(x-r*.45,-.4835,.862+r*.55)],[(0,1,2)],out),20,mirror=False)
    m=lambda x,y,z:(x,y+dy,z+dz)
    if tunnel:
        B_('RimDark',*box(m(0,-.512,.760),(.085,.010,.050),.004),30,mirror=False)
        for x in(-.055,0,.055): lathe(m(x,-.506,.690),(0,1,.1),[(0,.020),(.012,.018),(.014,.0005)],14,I,'Chrome',mirror=False)
        extr(I,'Black',fl([(-.60+dy,floor),(-.60+dy,.50+dz),(-.34+dy,.40+dz),(back-.03,.40+dz),(back-.01,floor)],.03,3),-.10,.10,40); B_('Chrome',*tube([m(0,-.24,.39),m(-.005,-.25,.53)],.007,8),60,mirror=False); dome(I,'Black',m(-.005,-.25,.525),(0,0,1),.022,.030,10); B_('Black',*tube([m(.05,.00,.40),m(.05,.14,.45),m(.05,.20,.455)],.011,8),60,mirror=False)
    seat(cx,.13+dy,.01+dz,seats); seat(-cx,.13+dy,.01+dz,seats); st=c(.36,-.345,.800); steer(st,.175)
    B_('Black',*box((0,mir,roof),(.10,.010,.028),.006),30,mirror=False); plate(I,'Mirror',[(-.09,mir+.012,roof-.024),(.09,mir+.012,roof-.024),(.09,mir+.010,roof+.024),(-.09,mir+.010,roof+.024)],False,(0,1,0)); return st
def wrap(at,o,a0,a1,lo,hi,m,k0=0.,k1=1.,off=.003,nx=10,nz=5,g=1,obj='Body',inset=.010):   # стекло фонаря огибает угол кузова: лучи из o под углом a (0 — вбок, 90 — назад, g=-1 — вперёд); lo,hi — z от доли пути
    G=[]
    for v in np.linspace(0,1,nz):
        row=[]
        for u in np.linspace(0,1,nx):
            a=math.radians(a0+(a1-a0)*u); z=lo(u)+(hi(u)-lo(u))*(k0+(k1-k0)*v); d=(math.cos(a),g*math.sin(a),0); p=at((o[0],o[1],z),d); q=off if 0<u<1 else off-inset; row.append((p[0]+d[0]*q,p[1]+d[1]*q,z))
        G.append(row)
    e=[tuple(np.array(p)-np.array([math.cos(math.radians(a0+(a1-a0)*u))*inset,g*math.sin(math.radians(a0+(a1-a0)*u))*inset,0])) for p,u in zip(G[0],np.linspace(0,1,nx))]; e2=[tuple(np.array(p)-np.array([math.cos(math.radians(a0+(a1-a0)*u))*inset,g*math.sin(math.radians(a0+(a1-a0)*u))*inset,0])) for p,u in zip(G[-1],np.linspace(0,1,nx))]
    c=np.mean([q for r in G for q in r],0)-np.array([.3,g*.3,0]); add(obj,m,*outward(*grid([e]+G+[e2]),c),45)
def strip(f,sg,x0,x1,z0,z1,m,o=.003,nx=8,obj='Body',mirror=True,zf=None):   # накладка по поверхности f(x,z)->y, sg=-1 перед, +1 зад; z0,z1 — числа или функции x
    Z0=z0 if callable(z0) else (lambda x:z0); Z1=z1 if callable(z1) else (lambda x:z1); X=np.linspace(x0,x1,nx); R=[]
    for t,q in((0,o-.012),(.015,o),(.5,o),(.985,o),(1,o-.012)): R.append([(x,f(x,Z0(x)+(Z1(x)-Z0(x))*t)+sg*q,Z0(x)+(Z1(x)-Z0(x))*t) for x in X])
    c=np.mean([p for r in R for p in r],0)-np.array([0,sg*.3,0]); add(obj,m,*outward(*grid(R),c),45,mirror)
