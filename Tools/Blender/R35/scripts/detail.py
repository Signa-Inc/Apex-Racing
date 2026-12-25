# Начинка большого купе: линзовые фары, решётки, круглые фонари, трубы, антикрыло, шестилучевые диски, салон.
from lib import *
import body
from body import B,low3,FC,RC,RIM,n,r,s
at=lambda o,d:B.hit(np.array([o],float),np.array([d],float))[0]
def bars(rim,zs,xs,off,x1,m='Black',m2='RimDark'):                # решётка из рёбер вдоль края выреза
    P=rim[0]; on=onrim(P); sg=1 if P[:,1].mean()>0 else -1
    for z in zs:
        q=P[abs(P[:,2]-z)<.03]; w=min(x1,(q[:,0].max() if len(q) else x1)-.004); X=np.linspace(0,w,9)
        add('Body',m,*outward(*grid([[(x,on(x,z)-sg*(off+o),z+dz) for x in X] for o,dz in((.030,.003),(.004,.0025),(.002,0),(.004,-.0025),(.030,-.003))]),(w/2,0,z)),40)
    for x in xs:
        q=P[abs(abs(P[:,0])-x)<.05]; a,b=q[:,2].min()+.004,q[:,2].max()-.004; add('Body',m2,*box((x,on(x,(a+b)/2)-sg*(off+.012),(a+b)/2),(.0022,.006,(b-a)/2),.0006),20)
# ---- фары: чёрная чаша, линза, дальний, ряд огней, оранжевый угол ----
rim=RIM['lamp'][0]; bowl(rim,(.45,-.80,.35),.055,'Black',shrink=.95)
for x,z,R,dp in((.690,.735,.050,.045),(.775,.765,.040,.050)):
    p=at((x,-1.2,z),(0,-1,0)); c=(x,p[1]+dp,z); drum(c,(.10,-1,.08),R,.08,26); lathe(c,(.10,-1,.08),[(.002,R*1.02),(.006,R*1.12),(-.02,R*1.2),(-.05,R*1.1)],26,mat='Chrome')
for k in range(5):
    t_=k/4; y=-1.93+.27*t_; p=at((.3,y,.735+.105*t_),(1,0,0)); dome('Body','Light',(p[0]-.022,y,p[2]+.006),(.8,-.4,.45),.011,.006,10)
p=at((.3,-1.625,.845),(1,0,0)); dome('Body','GlassOrange',(p[0]-.030,-1.625,.846),(.7,-.1,.7),.020,.010,12)
# ---- верхняя решётка с хромом, маска, сетка ----
rim=RIM['gr']; bowl(rim,(0,-1,0),.07,'Black',shrink=1.,mirror=False); bars(rim,np.linspace(.600,.676,5),np.linspace(.04,.42,10),.014,.49); P=rim[0]
low_=[p for p in P if p[2]<.600]; low_=sorted(low_,key=lambda p:p[0]); add('Body','Chrome',*tube([(p[0],p[1]-.003,p[2]) for p in low_],.007,8),60,mirror=False)
q=[(.050*math.cos(a),.026*math.sin(a)) for a in np.linspace(0,2*math.pi,21)[:-1]]; y=float(onrim(P)(0,.638)); add('Body','Chrome',*tube([(a,y-.002,.638+b) for a,b in q+q[:2]],.004,8),60,mirror=False)
rim=RIM['mouth']; bowl(rim,(0,-1,0),.10,'Black',shrink=.98,mirror=False); bars(rim,np.linspace(.262,.384,8),np.linspace(.03,.36,12),.030,.41); on=onrim(rim[0])
add('Body','Plate',*box((0,float(at((0,-1.2,.47),(0,-1,0))[1])+.004,.462),(.26,.004,.052),.002),20,mirror=False)
rim=RIM['bump'][1]; bowl(rim,(.3,-1,0),.02,'Chrome',shrink=.96); cover(rim,(.3,-1,0),'Light',bulge=.003)
rim=RIM['hood'][1]; bowl(rim,(0,0,1),.02,'Black',shrink=.96)
for x in(.36,.40,.44): p=at((x,-1.17,.5),(0,0,1)); add('Body','Black',*box((x,-1.17,p[2]-.006),(.004,.040,.004),.001),20)
# ---- жабра за колесом ----
rim=RIM['fend'][1]; bowl(rim,(1,0,0),.035,'Black',shrink=.95)
X=lambda y,z:float(at((.3,y,z),(1,0,0))[0]); W_=[]
for y in np.linspace(-.925,-.690,7): W_.append([(X(y,z)+o,y,z) for z,o in((.748,-.002),(.750,.007),(.768,.009),(.786,.007),(.788,-.002))])
add('Body','Chrome',*outward(*grid(W_),(.6,-.8,.768)),40)
# ---- четыре круглых фонаря ----
for k,(c,R) in enumerate(((body.C1,.083),(body.C2,.070))):
    x,z,_=c; p=at((x,1.35,z),(0,1,0)); d=B.normal(np.array([p]))[0]; d=d/np.linalg.norm(d); m=p-d*.006
    bowl(RIM['tail'][1+k],tuple(d),.05,'Black',shrink=1.); lathe(tuple(m),tuple(d),[(-.05,R*.98),(-.002,R),(.004,R*.98),(.002,R*.94)],30,mat='Chrome')
    lathe(tuple(m),tuple(d),[(.002,R*.94),(.007,R*.80),(.008,R*.62)],30,mat='Taillight',ang=60); lathe(tuple(m),tuple(d),[(.008,R*.62),(.002,R*.58),(.001,R*.56)],30,mat='Chrome'); lathe(tuple(m),tuple(d),[(.001,R*.56),(.005,R*.3),(.006,.0005)],30,mat='GlassRed' if k else 'Light',ang=60)
# ---- номер, значок, трубы, сетка ----
rim=RIM['plate']; bowl(rim,(0,1,0),.02,'Black',shrink=.97,mirror=False); y=float(rim[0][:,1].min()); add('Body','Plate',*box((0,y-.010,.600),(.20,.004,.055),.002),20,mirror=False)
y=float(at((0,1.35,.885),(0,1,0))[1]); add('Body','Chrome',*tube([(a*1.0,y+.003,.890+b*1.5) for a,b in q+q[:2]],.0045,8),60,mirror=False)
for x,z,R in(body.X1,body.X2): lathe((x,2.150,z),(.03,1,0),[(-.35,R*.80),(.055,R*.90),(.062,R*.88),(.058,R*.80),(-.12,R*.78)],28,mat='Pipe'); lathe((x,2.150,z),(.03,1,0),[(-.12,R*.78),(-.12,.0005)],28,mat='Black')
rim=RIM['mesh']; bowl(rim,(0,1,0),.05,'Black',shrink=1.,mirror=False); bars(rim,np.linspace(.278,.360,5),np.linspace(.03,.40,12),.012,.45)
for x in(.14,.28): add('Body','Black',*box((x,2.16,.196),(.004,.09,.020),.001),20)
# ---- ручки ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95); c=rim[0].mean(0); add('Body','Chrome',*box((c[0]-.003,c[1],c[2]+.002),(.007,.066,.012),.005),35)
# ---- антикрыло: перо и стойки, переходящие в крышку ----
CH=[(0,0),(.012,.012),(.05,.020),(.12,.021),(.19,.020),(.250,.030),(.254,.027),(.240,.012),(.17,.000),(.10,-.007),(.04,-.008),(.012,-.006)]
def rib(x):
    u=min(1,max(0,(x-.55)/.17)); y0=2.050-.36*x*x-.10*u*u; ch=1-.10*u; zz=1.128+.018*(1-(x/.6)**2)*(x<.6)-.115*u**1.6; return [(x+(-.35*h if u else 0),y0+c*ch,zz+h*(1+.8*u)) for c,h in CH]
R=[rib(x) for x in(0,.2,.4,.52,.58,.63,.67,.70,.72)]; V,F=grid(R,True); add('Wing','Black',*outward(V,F,(.3,2.1,1.12)),45)
for e in(1,): add('Wing','Black',R[-1],[tuple(range(len(CH)))],20); add('Wing','Black',R[-1],[tuple(range(len(CH)))[::-1]],20)
add('Wing','Black',*outward(*grid([[(.004*k,2.10,1.040),(.010*k,2.17,1.030),(.010*k,2.25,1.030),(.004*k,2.27,1.150),(.004*k,2.16,1.140)] for k in(-1,1)],True),(0,2.18,1.09)),30,mirror=False)
# ---- зеркала, дворники ----
mirror((.915,-.350,1.058),.090,.058,(.795,-.430,1.000))
for a,b in(((.08,-.985,1.000),(-.56,-.835,1.020)),((.62,-.850,1.000),(.02,-.915,1.030))): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.02,a[2]+.018),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.355,.672,.924,.862,.272,.912,math.radians(90),spokes=6,hw=.37,ri=.085,hub=.046,mat='Rim'); wheel('R',(0,*RC),.355,.652,.940,.872,.272,.927,math.radians(90),spokes=6,hw=.37,ri=.085,hub=.046,mat='Rim')
for c,rad in((FC,body.RF_+.006),(RC,body.RR_+.006)): arch((0,*c),rad,.50,.905,(-.30,math.pi+.30))
for P in([(0,-2.26,.176),(.50,-2.20,.176),(.50,1.76,.176),(0,1.76,.176)],[(.50,-1.02,.176),(.880,-1.02,.176),(.900,.96,.176),(.50,.96,.176)],[(.50,-2.20,.176),(.76,-2.08,.176),(.86,-1.80,.176),(.50,-1.80,.176)],[(0,1.76,.176),(.50,1.76,.176),(.50,2.16,.212),(0,2.20,.212)],[(.50,1.76,.216),(.88,1.76,.232),(.80,2.08,.226),(.50,2.16,.212)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.150,dz=.080,w=.735,front=-.93,back=.50,shelf=(1.02,1.60),belt=.975,wall=(None,1.05),roof=1.292,mir=-.26,floor=.22)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
