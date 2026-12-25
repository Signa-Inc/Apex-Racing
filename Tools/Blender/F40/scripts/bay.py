# Заднее стекло F40 с прорезями-жабрами и мотор под ним: всё по формулам и обмеру эталона.
import numpy as np, math, os
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
from parts import add,grid,tube,box,revy,outward,crease
H=os.path.dirname(os.path.abspath(__file__))
# ---------- поверхность стекла ----------
YC=[.66,.74,.90,1.10,1.30,1.50,1.60,1.70,1.78,1.83]; ZC=[1.076,1.0594,1.0244,.9846,.9433,.8989,.8760,.8547,.8370,.8262]
XD=[0,.1,.2,.3,.4,.45,.5,.55,.62]
D=[(.74,[0,.0010,.0026,.0053,.0095,.0140,.0225,.038,.062]),(.94,[0,.0012,.0030,.0063,.0112,.0170,.0284,.045,.070]),(1.10,[0,.0014,.0035,.0078,.0155,.0232,.0351,.0532,.078]),
   (1.30,[0,.0018,.0042,.0100,.0205,.0302,.0441,.0641,.094]),(1.50,[0,.0020,.0048,.0118,.0240,.0344,.0488,.069,.10]),(1.74,[0,.0018,.0060,.0165,.034,.046,.060,.08,.11])]
def curve(x,X,Y):                                   # монотонная кубика по узлам
    X=np.array(X,float);Y=np.array(Y,float); h=np.diff(X); d=np.diff(Y)/h; m=np.zeros(len(X)); m[0]=d[0]; m[-1]=d[-1]
    for i in range(1,len(X)-1): m[i]=0 if d[i-1]*d[i]<=0 else 3*(h[i-1]+h[i])/((2*h[i]+h[i-1])/d[i-1]+(h[i]+2*h[i-1])/d[i])
    x=min(max(x,X[0]),X[-1]); i=min(np.searchsorted(X,x,side='right')-1,len(X)-2); t=(x-X[i])/h[i]
    return Y[i]*(1+2*t)*(1-t)**2+m[i]*h[i]*t*(1-t)**2+Y[i+1]*t*t*(3-2*t)+m[i+1]*h[i]*t*t*(t-1)
def zs(x,y): return curve(y,YC,ZC)-curve(y,[d[0] for d in D],[curve(abs(x),XD,d[1]) for d in D])
def normal(x,y,e=.004):
    n=np.array([-(zs(x+e,y)-zs(x-e,y))/2/e,-(zs(x,y+e)-zs(x,y-e))/2/e,1]); return n/np.linalg.norm(n)
# ---------- обвод ----------
r=np.load(H+'/rim.npy'); r=r[:164]; a=np.arctan2(r[:,1]-1.25,r[:,0]); q=np.hypot(r[:,0],r[:,1]-1.25); zr=r[:,2]
a=np.append(a,math.pi/2); q=np.append(q,.5665); zr=np.append(zr,.8245)
A=np.linspace(-math.pi/2,math.pi/2,121); Q=np.interp(A,a,q); Z=np.interp(A,a,zr)
def smooth(v,n):
    k=np.exp(-np.linspace(-2,2,2*n+1)**2); k/=k.sum(); w=np.concatenate([v[n:0:-1],v,v[-2:-n-2:-1]]); return np.convolve(w,k,'valid')
Q=smooth(Q,4); Z=smooth(Z,3)
P=np.stack([Q*np.cos(A),1.25+Q*np.sin(A)],1); P[0,0]=P[-1,0]=0
T=np.gradient(P,axis=0); T/=np.linalg.norm(T,axis=1)[:,None]; NO=np.stack([T[:,1],-T[:,0]],1); NO[0]=(0,-1); NO[-1]=(0,1)     # наружу
ring=lambda o,dz,own:[(max(0,P[i,0]+NO[i,0]*o) if 0<i<120 else 0,P[i,1]+NO[i,1]*o,(Z[i] if own else zs(P[i,0]+NO[i,0]*o,P[i,1]+NO[i,1]*o))+dz) for i in range(len(P))]
IN=.022
# резиновый уплотнитель: наружный край ложится на краску, внутренний на стекло
mid=ring(-.010,0,False); mid=[(x,y,max(z+.002,.5*(z+Z[i])+.002)) for i,(x,y,z) in enumerate(mid)]
V,F=grid([ring(.0045,-.003,True),ring(.0035,.0012,True),ring(-.002,.0022,True),mid,ring(-IN+.003,.0022,False),ring(-IN,.0006,False),ring(-IN,-.02,False)]); add('Body','Black',V,F,50)
# ---------- стекло с прорезями ----------
SL=[(.790,.930,.440),(.940,1.076,.435),(1.090,1.224,.430),(1.236,1.366,.425),(1.378,1.520,.400),(1.532,1.655,.315)]; X0=.075; DROP=.028
out=[p[:2] for p in ring(-IN+.004,0,False)]; pts=[];ed=[];holes=[]
def loop(L):
    b=len(pts); pts.extend(L); ed.extend((b+i,b+(i+1)%len(L)) for i in range(len(L)))
loop([tuple(p) for p in out])
def edge(x): return x
for y0,y1,x1 in SL:
    L=[(X0,y0+(y1-y0)*k/5) for k in range(6)]+[(X0+(x1-X0)*k/9,y1) for k in range(1,10)]+[(x1,y1-(y1-y0)*k/5) for k in range(1,6)]+[(x1-(x1-X0)*k/9,y0) for k in range(1,9)]; loop(L); holes.append((X0,x1,y0,y1))
def inside(p,L):
    c=False
    for (x0,y0),(x1,y1) in zip(L,L[1:]+L[:1]):
        if (y0>p[1])!=(y1>p[1]) and p[0]<x0+(p[1]-y0)/(y1-y0)*(x1-x0): c=not c
    return c
O=[tuple(p) for p in out]
for y in np.arange(.72,1.80,.030):
    for x in (.0375,.075,.46,.49,.52,.55,.58,.12,.17,.22,.27,.32,.37,.42):
        if any(a-.006<x<b+.006 and c-.006<y<d+.006 for a,b,c,d in holes): continue
        if inside((x,y),O) and min(np.hypot(P[:,0]-NO[:,0]*IN-x,P[:,1]-NO[:,1]*IN-y))>.010: pts.append((x,y))
res=delaunay_2d_cdt([Vector(p) for p in pts],ed,[],0,1e-6); W=[tuple(v) for v in res[0]]; F=[]
for f in res[2]:
    g=np.mean([W[v] for v in f],0)
    if inside(g,O) and not any(a<g[0]<b and c<g[1]<d for a,b,c,d in holes): F.append(tuple(f) if np.cross(np.subtract(W[f[1]],W[f[0]]),np.subtract(W[f[2]],W[f[0]]))>0 else tuple(f[::-1]))
used=sorted({v for f in F for v in f}); k={v:i for i,v in enumerate(used)}; F=[tuple(k[v] for v in f) for f in F]; W=[W[v] for v in used]
V=[(x,y,zs(x,y)) for x,y in W]; n=[normal(x,y) for x,y in W]
from parts import OUT
OUT.append(dict(obj='Glass',mat='GlassLight',V=V,F=F,N=[[n[v] for v in f] for f in F],G=[],mirror=True))
for y0,y1,x1 in SL:                                 # пластина жабры: спереди утоплена, сзади сходится со стеклом; щель смотрит назад
    xs=[X0+(x1-X0)*k/9 for k in range(10)]; low=lambda x,y:zs(x,y)-DROP*(1-(y-y0)/(y1-y0))**.9
    R=[[(x,y,low(x,y)) for x in xs] for y in np.linspace(y0-.004,y1,6)]; R[0]=[(x,y0-.004,low(x,y0)) for x in xs]; V,F=grid(R); add('Glass','GlassLight',V,F,60)
    for x,s in((X0,1),(x1,-1)):                     # щёки
        a=[(x,y,zs(x,y)) for y in np.linspace(y0,y1,6)]; b=[(x,y,low(x,y)) for y in np.linspace(y0,y1,6)]; V,F=grid([a,b]); add('Glass','GlassLight',V,F,40,flip=s>0)
    # тёмная кромка верхней губы и торцов: по ней прорезь видна издалека
    lip=[(x,y0,zs(x,y0)) for x in xs]; e=.0032
    V,F=grid([[(x,y-.006,z+.0007) for x,y,z in lip],[(x,y+.0008,z+.0007) for x,y,z in lip],[(x,y+.0008,z-e) for x,y,z in lip],[(x,y-.004,z-e) for x,y,z in lip]]); add('Body','Black',V,F,30)
    V,F=grid([[(x,y0-.006,low(x,y0)-.0005) for x in xs],[(x,y0+.003,low(x,y0+.003)+.0007) for x in xs]]); add('Body','Black',V,F,30)
    for x in(X0,x1):
        V,F=grid([[(x-.0022,y,zs(x,y)+.0007) for y in np.linspace(y0,y1-.02,5)],[(x+.0022,y,zs(x,y)+.0007) for y in np.linspace(y0,y1-.02,5)]]); add('Body','Black',V,F,30,flip=True)

# ---------- моторный отсек ----------
def b(c,s,m,f=.008,ang=30,mirror=None): V,F=box(c,s,f); add('Body',m,V,F,ang,mirror=c[0]>0 if mirror is None else mirror)
def pipe(P,r,m,n=10,mirror=True,caps=True):         # гладкая труба через точки
    P=np.array(P,float); L=np.append(0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))); k=max(3,int(L[-1]/.022)+2); t=np.linspace(0,L[-1],k); Q=np.stack([[curve(u,L,P[:,i]) for u in t] for i in range(3)],1)
    V,F=tube(Q,r,n); m_=len(Q)
    if caps: V=list(V)+[tuple(Q[0]),tuple(Q[-1])]; j=len(V)-2; F=list(F)+[(j,(i+1)%n,i) for i in range(n)]+[(j+1,(m_-1)*n+i,(m_-1)*n+(i+1)%n) for i in range(n)]
    A_=np.array(V); g=[]
    for f in F:                                     # наружу от оси
        c=A_[list(f)].mean(0); ax=Q[np.argmin(np.linalg.norm(Q-c,axis=1))]; nn=np.cross(A_[f[1]]-A_[f[0]],A_[f[2]]-A_[f[0]]); g.append(f if nn@(c-ax)>=0 else f[::-1])
    add('Body',m,V,g,60,mirror)
def collar(a,c,r,m,w=.007,mirror=True):             # хомут вокруг трубы: точка и направление
    a=np.array(a,float); c=np.array(c,float); c/=np.linalg.norm(c); pipe([a-c*w,a,a+c*w],r,m,14,mirror)
# стенки и пол
add('Body','Black',[(0,.66,.50),(.62,.66,.50),(.50,1.30,.50),(.52,1.95,.50),(0,1.95,.50),(.67,.66,.80),(.63,1.30,.80),(.56,1.72,.79)],[(0,1,2,3,4),(1,5,6,2),(2,6,7,3)],30)
add('Body','Black',[(0,.655,1.05),(.44,.655,1.04),(.66,.66,.76),(0,.655,.50),(.66,.66,.50)],[(0,1,2),(0,2,3),(3,2,4)],20)
n=len(P); lo=[(p[0],p[1],p[2]) for p in ring(-IN+.002,-.016,False)]; dn=[(max(x,.0)*1.03,1.25+(y-1.25)*1.02,min(z-.05,.80)) for x,y,z in lo]; V,F=grid([lo,dn]); add('Body','Black',V,F,60,flip=True)
b((0,1.80,.62),(.42,.10,.16),'Black')
# впускной коллектор: два продольных ресивера, гребёнка каналов, перемычка с надписью сзади
pipe([(.150,.672,.742),(.153,.70,.752),(.153,.80,.755),(.150,.95,.748),(.135,1.01,.740)],.052,'Engine',14)
for y in(.715,.785,.855,.925):
    pipe([(.150,y-.022,.752),(.105,y-.012,.786),(.045,y,.772),(0,y+.004,.764)],.033,'Engine',10,True,False); b((.105,y-.012,.8185),(.018,.026,.003),'Engine',.002)
b((0,.83,.700),(.215,.160,.050),'Engine',.016); b((.232,.83,.668),(.014,.140,.018),'Gold',.004)
for y in(.71,.77,.83,.89,.95): b((.232,y,.6885),(.0095,.0095,.005),'Chrome',.002)
pipe([(.128,.965,.752),(.126,1.015,.762),(.095,1.052,.768),(.040,1.060,.770),(0,1.060,.770)],.026,'Engine',12); b((0,1.060,.7965),(.062,.0105,.0016),'Badge',.0008,mirror=False)
for x in(.022,.150): 
    for y in(.72,.80,.88,.94): b((x if x>.1 else x,y,.8065 if x>.1 else .7515),(.0045,.030,.0022),'Metal',.001)
# рукава к интеркулерам
h0=np.array([.150,.985,.744]); h1=np.array([.262,1.045,.742]); d=h1-h0; pipe([h0,h0+d*.5+(0,.006,.006),h1],.044,'HoseRed',14)
for t in(.22,.80): collar(h0+d*t+(0,.004*math.sin(t*3.1),.004),d,.0462,'Chrome',.0045)
# интеркулеры: литая воронка, соты, поперечный пояс
def cooler():
    S_=[(1.035,.200,.330,.700,.770),(1.085,.168,.372,.690,.806),(1.110,.166,.374,.680,.8085),(1.400,.166,.374,.640,.778),(1.415,.172,.368,.640,.768)]; R=[]
    for y,x0,x1,z0,z1 in S_:
        e=.012; R.append([(x0+e,y,z0),(x1-e,y,z0),(x1,y,z0+e),(x1,y,z1-e),(x1-e,y,z1),(x0+e,y,z1),(x0,y,z1-e),(x0,y,z0+e)])
    V,F=grid(R,True); V=list(V); k=len(V)-8; F=list(F)+[tuple(range(8)),tuple(range(k,k+8))]; V,F=outward(V,F,(.27,1.24,.725)); add('Body','Core',V,F,28)
    top=lambda y:.8085+(y-1.110)*(.778-.8085)/.29
    for i in range(11):                              # рёбра вдоль, поверх них ряды штырьков
        x=.178+i*.0184; V=[];F=[]
        for y in(1.118,1.392): V+=[(x-.0056,y,top(y)-.001),(x-.0034,y,top(y)+.0048),(x+.0034,y,top(y)+.0048),(x+.0056,y,top(y)-.001)]
        F=[(j,j+1,j+5,j+4) for j in range(3)]+[(3,2,1,0),(4,5,6,7)]; V,F=outward(V,F,(x,1.255,top(1.255)-.004)); add('Body','Core',V,F,20)
    for y in(1.150,1.255,1.360): b((.270,y,top(y)+.0058),(.1035,.0085,.0022),'Metal',.001)
    b((.388,1.16,.752),(.012,.018,.012),'Metal',.003); b((.388,1.35,.735),(.012,.018,.012),'Metal',.003)
    pipe([(.235,1.415,.700),(.235,1.455,.690),(.200,1.500,.660)],.030,'Black',10); collar((.235,1.435,.695),(0,1,-.2),.033,'Chrome',.005)
cooler()
# между ними: распределитель, шланги, крышка масла
V,F=revy((0,0,0),[(0,0)],3)
def cyl(c,r,h,m,seg=20,bev=.004,mirror=None):
    R=[[(c[0]+q*math.cos(2*math.pi*k/seg),c[1]+q*math.sin(2*math.pi*k/seg),c[2]+z) for k in range(seg)] for q,z in((r,-h),(r,h-bev),(r-bev,h),(.0004,h))]; V,F=grid(R,True); V,F=outward(V,F,(c[0],c[1],c[2]-.3*h)); add('Body',m,V,F,40,mirror=c[0]>0 if mirror is None else mirror)
cyl((0,1.150,.690),.046,.020,'CapBlue'); cyl((0,1.150,.665),.054,.012,'Black'); cyl((0,1.150,.712),.012,.004,'Black',10)
pipe([(.13,1.085,.700),(.075,1.105,.712),(.02,1.098,.706),(0,1.098,.706)],.017,'HoseRed',10); pipe([(.14,1.115,.670),(.105,1.190,.690),(.055,1.215,.695),(0,1.222,.695)],.019,'Black',10)
pipe([(.148,1.08,.690),(.145,1.16,.690),(.148,1.27,.705),(.135,1.36,.700)],.0085,'Metal',8); pipe([(.138,1.285,.712),(.132,1.330,.712)],.016,'HoseRed',10); pipe([(.075,1.075,.735),(.090,1.125,.728),(.130,1.150,.715)],.007,'CapBlue',8)
# коробка: крышка, поперечина, щиток, горловина
b((0,1.30,.640),(.128,.095,.030),'Metal',.010); b((0,1.440,.700),(.080,.115,.007),'Core',.004,mirror=False); b((0,1.655,.655),(.140,.135,.045),'Metal',.014,mirror=False)
for y in(1.56,1.63,1.70): b((0,y,.704),(.105,.008,.005),'Metal',.002,mirror=False)
cyl((0,1.575,.712),.036,.016,'Gold',18); cyl((0,1.575,.732),.031,.010,'Black',18)
b((0,1.316,.712),(.425,.026,.013),'Black',.004,mirror=False); b((.425,1.316,.700),(.020,.034,.030),'Black',.004)
for x,y in((.060,1.350),(.060,1.530)): cyl((x,y,.708),.0065,.003,'Chrome',8,.001)
# опоры стоек
b((.512,1.233,.700),(.072,.075,.012),'Black',.006); cyl((.512,1.233,.724),.036,.010,'Core',22); cyl((.512,1.233,.738),.013,.006,'Metal',12)
for u,v in((-1,-1),(1,-1),(1,1),(-1,1)): b((.512+u*.046,1.233+v*.046,.716),(.010,.010,.005),'Metal',.002)
# чёрные короба по бокам сзади и спереди, блоки управления, бачок
b((.365,1.535,.700),(.165,.105,.090),'Black',.020); b((.42,.77,.650),(.110,.090,.080),'Black',.012); b((.395,.905,.735),(.060,.055,.007),'Metal',.003)
for i in range(5): b((.395,.875+.015*i,.7435),(.040,.0032,.0018),'Core',.0008)
b((.475,.800,.755),(.050,.075,.045),'Black',.014); cyl((.475,.800,.808),.024,.010,'Gold',12)
b((.455,1.075,.700),(.055,.060,.030),'Black',.008); pipe([(.44,1.02,.735),(.43,1.10,.742),(.44,1.17,.735)],.010,'Black',8)
for x,y in((.520,1.06),(.545,1.36)): b((x,y,.716),(.016,.030,.004),'Plate',.0015)
# наклейка и упор крышки (один, наискосок)
pipe([(.335,.735,.985),(-.480,1.320,.795)],.0085,'Black',10,False); pipe([(-.10,1.047,.8835),(-.480,1.320,.795)],.0125,'Black',10,False); b((-.482,1.322,.780),(.016,.016,.020),'Black',.004,mirror=False)
