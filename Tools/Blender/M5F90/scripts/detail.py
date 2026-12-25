# Начинка спорт-седана: ноздри, линзовые фары с огнями, заборники, фонари вокруг угла, четыре трубы, диффузор, диски, салон.
from lib import *
import body
from body import B,low3,FC,RC,RIM,n,r,s
at=lambda o,d:B.hit(np.array([o],float),np.array([d],float))[0]
fy=lambda x,z:float(at((x,-1.35,z),(0,-1,0))[1]); ry=lambda x,z:float(at((x,1.50,z),(0,1,0))[1]); sx=lambda y,z:float(at((.3,y,z),(1,0,0))[0])
def slats(rim,xs,off,dep=.010,w=.0045,m='Black'):          # вертикальные планки ноздрей
    P=rim[0]; on=onrim(P)
    for x in xs:
        q=P[abs(P[:,0]-x)<.03]; a,b=q[:,2].min()+.004,q[:,2].max()-.004; zz=np.linspace(a,b,5); add('Body',m,*outward(*grid([[(x+dx,on(x,z)+off+o,z) for z in zz] for dx,o in((-w,.030),(-w,.004),(0,-dep*.4),(w,.004),(w,.030))]),(x,on(x,(a+b)/2)+.05,(a+b)/2)),40)
def mesh(rim,zs,xs,off,x1,sg=-1,m='Black',m2='RimDark',x0=0,mir=True):
    P=rim[0]; on=onrim(P)
    for z in zs:
        q=P[abs(P[:,2]-z)<.03]; a=max(x0,q[:,0].min()+.004) if x0 else 0; w=min(x1,q[:,0].max()-.004); X=np.linspace(a,w,8)
        add('Body',m,*outward(*grid([[(x,on(x,z)-sg*(off+o),z+dz) for x in X] for o,dz in((.030,.003),(.004,.0025),(.002,0),(.004,-.0025),(.030,-.003))]),((a+w)/2,0,z)),40)
    for x in xs:
        q=P[abs(P[:,0]-x)<.05]; a,b=q[:,2].min()+.004,q[:,2].max()-.004; add('Body',m2,*box((x,on(x,(a+b)/2)-sg*(off+.012),(a+b)/2),(.0022,.006,(b-a)/2),.0006),20)
# ---- ноздри ----
rim=RIM['bump'][1]; bowl(rim,(0,-1,0),.07,'Black',shrink=1.); P=[tuple(p) for p in rim[0]]; c=np.mean(P,0); Q=[(c[0]+(p[0]-c[0])*1.015,p[1]-.004,c[2]+(p[2]-c[2])*1.02) for p in P]; add('Body','Black',*tube(Q+Q[:2],.0085,8),60); slats(rim,np.linspace(.065,.375,8),.012)
q=[(.034*math.cos(a),.034*math.sin(a)) for a in np.linspace(0,2*math.pi,21)[:-1]]; T=lambda a,b:(a,-2.255+b,float(at((a,-2.255+b,.45),(0,0,1))[2])+.002); add('Body','Chrome',*tube([T(a,b) for a,b in q+q[:2]],.0035,6),60,mirror=False)
# ---- фары ----
rim=RIM['bump'][2]; bowl(rim,(.45,-.89,.05),.060,'Black',shrink=.95)
for x,z,R in((.555,.640,.036),(.690,.640,.036)):
    y=fy(x,z)+.040; c=(x,y,z); d=(.18,-1,.03); drum(c,d,R,.06,26); H_=[(R*1.18*math.cos(a),R*1.12*math.sin(a)) for a in np.linspace(math.radians(150),math.radians(385),14)]; add('Body','Light',*tube([(x+a,y-.012+.18*a,z+b) for a,b in H_],.0042,6),60)
add('Body','GlassOrange',*tube([(sx(y,.668)-.018,y,.668) for y in np.linspace(-1.975,-2.10,6)],.005,6),60)
cover(rim,(.45,-.89,.05),'GlassLight',bulge=.006,off=.001)
# ---- заборники, губа, номер ----
rim=RIM['bump'][3]; bowl(rim,(0,-1,0),.07,'Black',shrink=1.); mesh(rim,np.linspace(.292,.376,5),np.linspace(.54,.77,8),.014,.79,x0=.51)
rim=RIM['mouth']; bowl(rim,(0,-1,0),.09,'Black',shrink=1.,mirror=False); mesh(rim,np.linspace(.300,.380,5),np.linspace(.03,.39,12),.020,.42); mesh(rim,(.232,.262),(),.012,.36)
L_=[]
for x in np.linspace(0,.80,14): y=fy(x,.185); L_.append([(x,y+.04,.176),(x,y-.012,.176),(x,y-.016,.171),(x,y-.010,.166),(x,y+.04,.164)])
add('Body','Black',*outward(*grid(L_),(.4,-1.9,.17)),40)
add('Body','Plate',*box((0,fy(0,.470)-.006,.468),(.26,.004,.052),.002),20,mirror=False)
# ---- капот: рёбра; жабра за колесом ----
W_=[[(sx(y,z)+o,y,z) for z,o in((.742,-.003),(.746,.008),(.762,.010),(.776,.006),(.780,-.003))] for y in np.linspace(-1.130,-.925,7)]; add('Body','Black',*outward(*grid(W_),(.6,-1.0,.76)),40)
# ---- фонари ----
rim=RIM['tail'][1]; bowl(rim,(.5,.8,0),.022,'Black',shrink=.97)
import numpy as _n
_p=rim[0]; ang=np.degrees(np.arctan2(_p[:,1]-1.90,_p[:,0]-.42)); A0,A1=ang.min()+1.2,ang.max()-2.0
def edge(top):                       # край выреза как функция угла
    c=_p[:,2].mean(); X=np.linspace(A0,A1,40); Z=[]
    for a in X:
        o=[]
        for i in range(len(_p)):
            a0,a1=ang[i],ang[(i+1)%len(_p)]
            if (a0-a)*(a1-a)<=0 and a0!=a1: o.append(_p[i][2]+(_p[(i+1)%len(_p)][2]-_p[i][2])*(a-a0)/(a1-a0))
        Z.append((max(o)-.003 if top else min(o)+.003) if o else c)
    return lambda u:float(np.interp(A0+(A1-A0)*u,X,Z))
E0,E1=edge(False),edge(True)
for k0,k1,m in((0,.30,'Taillight'),(.33,.44,'Light'),(.47,1,'Taillight')): wrap(at,(.42,1.90),A0,A1,E0,E1,m,k0,k1)
rim=RIM['boot'][1]; bowl(rim,(0,1,0),.022,'Black',shrink=1.); P=rim[0]; on=lambda x,z:ry(x,z)
lo=lambda x:float(np.interp(x,[.306,.530],[.806,.797])); hi=lambda x:float(np.interp(x,[.306,.334,.540],[.850,.900,.938]))
for k0,k1,m in((0,.30,'Taillight'),(.33,.44,'Light'),(.47,1,'Taillight')): strip(ry,1,.310,.532,lambda x,k=k0:lo(x)+(hi(x)-lo(x))*k,lambda x,k=k1:lo(x)+(hi(x)-lo(x))*k,m,.002)
rim=RIM['plate']; bowl(rim,(0,1,0),.012,'Black',shrink=1.,mirror=False); y=ry(0,.745); add('Body','Plate',*box((0,y-.004,.745),(.26,.004,.052),.002),20,mirror=False)
q=[(.034*math.cos(a),.034*math.sin(a)) for a in np.linspace(0,2*math.pi,21)[:-1]]; add('Body','Chrome',*tube([(a,ry(abs(a),.905+b)+.002,.905+b) for a,b in q+q[:2]],.0035,6),60,mirror=False)
# ---- спойлер на кромке, диффузор, трубы ----
S_=[]
for x in np.linspace(0,.585,11):
    y=2.338-.10*x*x-.30*x**4; z=float(at((x,y-.05,.62),(0,0,1))[2]); S_.append([(x,y-.075,z-.002),(x,y-.03,z+.016),(x,y+.012,z+.036),(x,y+.016,z+.032),(x,y-.004,z-.012)])
add('Body','Black',*outward(*grid(S_),(.3,2.28,1.03)),45)
rim=RIM['dif']; bowl(rim,(0,1,0),.10,'Black',shrink=1.,mirror=False)
for x in(.095,.215): add('Body','Black',*box((x,ry(x,.34)-.05,.335),(.005,.055,.070),.002),20)
for x in(.470,.590): lathe((x,2.365-.12*x*x,.292),(.03,1,0),[(-.30,.040),(.055,.047),(.063,.045),(.058,.040),(-.12,.039)],26,mat='Chrome'); lathe((x,2.365-.12*x*x,.292),(.03,1,0),[(-.12,.039),(-.12,.0005)],26,mat='Black')
rim=RIM['back'][1]; bowl(rim,(.6,.8,0),.015,'Black',shrink=.95); cover(rim,(.6,.8,0),'Taillight',bulge=.002)
# ---- ручки, зеркала, дворники, стойка заднего окна, антенна ----
for nm in('door','door2'): rim=RIM[nm][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95); c=rim[0].mean(0); add('Body','Paint',*box((c[0]-.001,c[1],c[2]+.006),(.008,.090,.010),.005),35)
add('Body','Black',*outward(*grid([[(sx(y,z)+o,y,z) for z in np.linspace(1.020,1.262,7)] for y,o in((1.020,-.006),(1.020,.003),(1.048,.003),(1.048,-.006))]),(.3,1.03,1.1)),30)
mirror((.945,-.610,1.075),.092,.062,(.800,-.660,1.000))
for a,b in(((.08,-1.000,1.022),(-.56,-.900,1.060)),((.62,-.935,1.008),(.04,-.935,1.060))): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.016,a[2]+.018),b],.0055,6),60,mirror=False)
z=float(at((0,1.10,.9),(0,0,1))[2]); add('Body','Black',*outward(*grid([[(0,1.02,z+.012),(0,1.08,z+.040),(0,1.15,z+.058),(0,1.165,z+.030)],[(.012,1.03,z+.006),(.014,1.08,z+.022),(.012,1.14,z+.030),(.012,1.165,z+.012)],[(.030,1.02,z-.010),(.034,1.08,z-.008),(.030,1.14,z-.012),(.026,1.17,z-.018)]]),(0,1.10,z-.05)),45)
# ---- колёса, ниши, днище ----
for tag,c in(('F',FC),('R',RC)): wheel(tag,(0,*c),.358,.640,.905,.845,.262,.893,math.radians(90),spokes=10,hw=.255,ri=.100,hub=.034,mat='Rim',bolts=0)
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.52,.880,(-.10,math.pi+.10))
for P in([(0,-2.34,.178),(.50,-2.28,.178),(.50,2.00,.178),(0,2.00,.178)],[(.50,-1.20,.186),(.865,-1.20,.186),(.865,1.02,.186),(.50,1.02,.186)],[(.50,-2.28,.178),(.74,-2.16,.180),(.83,-1.95,.184),(.50,-1.95,.178)],[(0,2.00,.178),(.50,2.00,.178),(.50,2.26,.250),(0,2.28,.250)],[(.50,1.77,.245),(.84,1.77,.245),(.74,2.12,.246),(.50,2.26,.250)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.120,dz=.105,w=.730,front=-.98,back=.62,shelf=(1.12,1.84),belt=.965,wall=(None,1.22),roof=1.330,mir=-.360,floor=.220,inset=.034)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
