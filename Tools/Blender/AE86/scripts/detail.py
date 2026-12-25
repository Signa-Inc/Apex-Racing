# Начинка хэтчбека: подъёмные фары, решётка, фонари, диски, салон.
from lib import *
import body
from body import B,low3,FC,RC,RIM,n,r,s
at=lambda o,d:B.hit(np.array([o],float),np.array([d],float))[0]
def ledge(items,inn,z,mat='Black',up=1):         # полка над бампером: от его края внутрь
    P=np.array(low3(*items)); P=P[np.argsort(-P[:,1]*np.sign(P[:,1].mean()))] if 0 else P; c=np.array([0,0.,0]); Q=P*(1-inn); V=[(p[0],p[1],z) for p in P]+[(q[0],q[1],z) for q in Q]; m=len(P)
    F=[(i,i+1,m+i+1,m+i) for i in range(m-1) if np.linalg.norm(P[i]-P[i+1])<.3]; A=np.array(V); F=[f if np.cross(A[f[1]]-A[f[0]],A[f[2]]-A[f[0]])[2]*up>0 else f[::-1] for f in F]; add('Body',mat,V,F,30)
fr_=[('n',x,.545) for x in np.linspace(0,.74,16)]+[('s',y,.545) for y in np.linspace(-1.86,-1.50,8)]; bk_=[('r',x,.541) for x in np.linspace(0,.74,16)]+[('s',y,.541) for y in np.linspace(1.88,1.40,9)]
ledge(fr_[:],.10,.5515); ledge(bk_[:],.12,.5495); ledge([('r',x,.345) for x in np.linspace(0,.74,16)]+[('s',y,.345) for y in np.linspace(1.88,1.47,9)],.45,.338,up=-1)
# ---- подъёмные фары ----
top=[(-2.018,.655),(-2.018,.838),(-1.995,.850),(-1.90,.842),(-1.78,.800),(-1.735,.752),(-1.735,.700),(-1.90,.655)]
extr('Body','Paint',body.fillet(top,.010,3),.400,.696,35,mirror=True)
def rr(x0,x1,z0,z1,rd,y): return [(a,y,b) for a,b in body.fillet([(x0,z0),(x1,z0),(x1,z1),(x0,z1)],rd,4)]
F_=[rr(.400,.696,.655,.838,.012,-2.0185),rr(.432,.670,.676,.822,.022,-2.0195),rr(.436,.666,.680,.818,.020,-2.008)]; V,F=grid(F_,True); add('Body','Black',*outward(V,F,(.55,-1.8,.75)),30)
G_=[rr(.436,.666,.680,.818,.020,-2.010),rr(.455,.647,.697,.801,.020,-2.018),rr(.52,.58,.735,.765,.012,-2.0215)]; V,F=grid(G_,True); k=len(V); V=list(V)+[(.551,-2.022,.749)]; m=len(G_[0]); F=list(F)+[(2*m+i,2*m+(i+1)%m,k) for i in range(m)]; add('Body','Light',*outward(V,F,(.55,-1.6,.75)),50)
add('Body','Chrome',*tube(rr(.438,.664,.682,.816,.020,-2.019)+rr(.438,.664,.682,.816,.020,-2.019)[:2],.003,6),60)
extr('Body','Black',[(-1.950,.632),(-1.950,.655),(-1.90,.670),(-1.735,.725),(-1.735,.632)],.400,.700,20,mirror=True)
# ---- угловые фонари и поворотники ----
rim=RIM['fascia'][1]; bowl(rim,(.6,-.8,0),.03,'Black',shrink=.95); cover(rim,(.6,-.8,0),'GlassOrange',bulge=.004)
rim=RIM['bump'][1]; bowl(rim,(0,-1,0),.035,'Chrome',shrink=.95); cover(rim,(0,-1,0),'GlassOrange',bulge=.004)
# ---- решётка ----
rim=RIM['bump'][2]; bowl(rim,(0,-1,0),.07,'Black',shrink=1.); P=rim[0]; on=onrim(P); a,b=P[:,0].min(),P[:,0].max(); z0,z1=P[:,2].min(),P[:,2].max()
for z in np.linspace(z0,z1,5)[1:-1]: X=np.linspace(a+.002,b-.002,6); add('Body','Black',*outward(*grid([[(x,on(x,z)+o,z+dz) for x in X] for o,dz in((.030,.003),(.010,.003),(.008,0),(.010,-.003),(.030,-.003))]),(.2,-1.7,z)),40)
for x in np.linspace(a,b,6)[1:-1]: add('Body','Black',*box((x,on(x,.47)+.022,(z0+z1)/2),(.003,.014,(z1-z0)/2),.001),20)
q=[(.034*math.cos(a_),.017*math.sin(a_)) for a_ in np.linspace(0,2*math.pi,17)[:-1]]; y=float(at((0,-1.2,.474),(0,-1,0))[1]); add('Body','Chrome',*tube([(a_,y-.003,.474+b_) for a_,b_ in q+q[:2]],.003,6),60,mirror=False)
rim=RIM['val'][1]; bowl(rim,(0,-1,0),.08,'Black',shrink=1.); P=rim[0]; on=onrim(P)
for x in np.linspace(P[:,0].min(),P[:,0].max(),14)[1:-1]: add('Body','RimDark',*box((x,on(x,.265)+.03,.266),(.001,.003,.034),.0004),20)
for z in(.249,.266,.283): add('Body','RimDark',*box((.235,on(.235,z)+.034,z),(.20,.002,.001),.0004),20)
# ---- фонари ----
rim=RIM['tail'][1]; bowl(rim,(0,1,0),.03,'Black',shrink=.98); P=rim[0]; x0,x1=P[:,0].min()+.004,P[:,0].max()-.004; z0,z1=P[:,2].min()+.004,P[:,2].max()-.004; X=lambda u:x0+(x1-x0)*u; Z=lambda v:z0+(z1-z0)*v
def lens(u0,u1,v0,v1,m):
    xs=np.linspace(X(u0),X(u1),5); yy=lambda x,z:float(at((x,1.35,z),(0,1,0))[1]); R=[[(x,yy(x,z)-o,z) for x in xs] for z,o in((Z(v0)+.0012,.012),(Z(v0)+.002,.003),(Z((v0+v1)/2),.0005),(Z(v1)-.002,.003),(Z(v1)-.0012,.012))]; add('Body',m,*outward(*grid(R),(X((u0+u1)/2),1.5,Z((v0+v1)/2))),40)
lens(0,.42,.42,1,'Taillight'); lens(.42,1,.42,1,'Taillight'); lens(0,.24,0,.42,'Taillight'); lens(.24,.44,0,.42,'Light'); lens(.44,.78,0,.42,'GlassOrange'); lens(.78,1,0,.42,'Taillight')
y=float(at((0,1.35,.645),(0,1,0))[1]); add('Body','Plate',*box((0,y+.004,.645),(.165,.004,.052),.002),20,mirror=False); add('Body','Black',*box((0,y+.012,.712),(.10,.014,.007),.003),30,mirror=False); dome('Body','Light',(.05,y+.014,.704),(0,0,-1),.012,.004,10)
y=float(at((0,1.35,.80),(0,1,0))[1]); add('Body','Chrome',*tube([(a_,y+.002,.815+b_) for a_,b_ in q+q[:2]],.0028,6),60,mirror=False)
lathe((-.50,2.0,.235),(0,1,-.03),[(-.5,.025),(.075,.027),(.078,.025),(.074,.022),(-.05,.021)],20,mat='Pipe',mirror=False); lathe((-.50,2.0,.235),(0,1,-.03),[(-.05,.021),(-.05,.0005)],20,mat='Black',mirror=False)
extr('Body','Black',[(1.485,.14),(1.485,.36),(1.492,.36),(1.492,.14)],.60,.80,20,mirror=True); extr('Body','Black',[(-.86,.15),(-.86,.30),(-.853,.30),(-.853,.15)],.60,.79,20,mirror=True)
# ---- кромка багажника: небольшой спойлер ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.014,'Black',shrink=.95); c=rim[0].mean(0); add('Body','Black',*box((c[0]-.002,c[1],c[2]+.005),(.006,.062,.009),.003),35)
# ---- зеркала, дворники, антенна ----
mirror((.850,-.470,.890),.082,.052,(.745,-.520,.850),'Black')
for a,b in(((.06,-.725,.912),(-.50,-.62,.930)),((.55,-.70,.905),(.02,-.66,.948))): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.02,a[2]+.018),b],.0055,6),60,mirror=False)
add('Body','Black',*tube([(-.10,1.80,.945),(-.12,1.78,.965),(.30,1.71,.968)],.0055,6),60,mirror=False)
p=at((.3,-.80,.62),(1,0,0)); dome('Body','GlassOrange',tuple(p-np.array([.002,0,0])),(1,0,0),.018,.006,12)
# ---- колёса: классические восемь спиц ----
wheel('F',(0,*FC),.302,.622,.832,.775,.190,.822,math.radians(90),spokes=8,hw=.24,ri=.062,hub=.075,mat='Rim'); wheel('R',(0,*RC),.302,.620,.834,.775,.190,.824,math.radians(90),spokes=8,hw=.24,ri=.062,hub=.075,mat='Rim')
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.46,.805,(-.30,math.pi+.30))
for P in([(0,-1.98,.175),(.46,-1.96,.175),(.46,1.45,.175),(0,1.45,.175)],[(.46,-.88,.178),(.77,-.88,.178),(.77,.78,.178),(.46,.78,.178)],[(.46,-1.96,.178),(.66,-1.90,.178),(.74,-1.56,.178),(.46,-1.56,.178)]): plate('Body','Black',P,up=(0,0,-1))
plate('Body','Black',[(0,1.45,.175),(.46,1.45,.175),(.46,1.75,.33),(0,1.75,.33)],up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=.015,dz=-.025,w=.68,front=-.735,back=.62,shelf=(1.12,1.66),belt=.800,wall=(None,1.45),roof=1.150,mir=-.17)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
