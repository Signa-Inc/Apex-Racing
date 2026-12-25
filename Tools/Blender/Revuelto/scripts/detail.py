# Начинка итальянского клина: маска с Y-светом, молния в борту, шестигранные трубы, мотор под стеклом, диски, салон.
from lib import *
import body
from body import B,low3,FC,RC,RIM,n,r,s
at=lambda o,d:B.hit(np.array([o],float),np.array([d],float))[0]
fy=lambda x,z:float(at((x,-1.35,z),(0,-1,0))[1]); ry=lambda x,z:float(at((x,1.35,z),(0,1,0))[1]); sx=lambda y,z:float(at((.3,y,z),(1,0,0))[0])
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
zt=lambda x,y:float(at((x,y,.28 if y<-1.4 else .50),(0,0,1))[2])
# ---- маска: решётки, Y-образный свет, губа ----
rim=RIM['mask'][1]; bowl(rim,(.05,-1,0),.10,'Black',shrink=.96); mesh(rim,np.linspace(.230,.330,6),np.linspace(.05,.46,12),.030,.50,x0=.02)
rim=RIM['mask'][2]; bowl(rim,(.25,-1,0),.09,'Black',shrink=.95); mesh(rim,np.linspace(.225,.340,7),np.linspace(.62,.82,7),.022,.85,x0=.55)
def led(P,w=.0085,m='Light'):
    Q=[(x,fy(x,z)-.004,z) for x,z in body.sm(P,5)]; add('Body',m,*tube(Q,w,8),60); add('Body','Chrome',*tube([(x,y+.010,z-.012) for x,y,z in Q],w*.9,8),60)
led([(.868,.575),(.876,.500),(.856,.412)]); led([(.856,.412),(.700,.392),(.480,.384)]); led([(.856,.412),(.884,.330),(.892,.240)])
c=(.730,fy(.730,.485)+.004,.485); lathe(c,(.10,-1,.25),[(-.03,.040),(.004,.040),(.009,.036)],6,mat='Chrome'); lathe(c,(.10,-1,.25),[(.006,.0365),(.010,.020),(.011,.0005)],6,mat='Light')
L_=[]
for x in np.linspace(0,.90,18):
    y=fy(x,.185); L_.append([(x,y+.05,.186),(x,y-.030,.176),(x,y-.042,.168),(x,y-.030,.157),(x,y+.05,.152)])
add('Body','Black',*outward(*grid(L_),(.4,-1.9,.168)),40)
R=[]
for x in np.linspace(.36,.900,12):
    y=fy(x,.195); h=.030*min(1,(x-.33)/.12); R.append([(x,y+.04,.187+h),(x,y-.036,.183+h),(x,y-.046,.176+h*.5),(x,y-.040,.170),(x,y+.04,.168)])
add('Body','Paint',*outward(*grid(R),(.65,-1.9,.185)),35)
# ---- молния-заборник ----
rim=RIM['quarter'][1]; bowl(rim,(1,0,0),.075,'Black',shrink=.97)
# ---- корма: шестигранные трубы, красные Y, планки, плавники ----
rim=RIM['op']; bowl(rim,(0,1,0),.075,'Black',shrink=1.,mirror=False)
yc=ry(.17,.66)
lathe((.165,yc-.030,.658),(0,1,0),[(-.06,.078),(.022,.084),(.028,.080),(.022,.072),(-.06,.068)],6,mat='Metal'); lathe((.165,yc-.030,.658),(0,1,0),[(-.03,.072),(-.03,.0005)],6,mat='Black')
for x in(.133,.197): lathe((x,yc-.030,.658),(0,1,0),[(-.05,.024),(.010,.026),(.014,.024),(.008,.020),(-.03,.018)],20,mat='Pipe'); lathe((x,yc-.030,.658),(0,1,0),[(-.028,.0185),(-.028,.0005)],16,mat='Black')
for P in([(.385,.664),(.690,.672)],[(.690,.672),(.775,.712)],[(.690,.672),(.765,.634)]): add('Body','Taillight',*tube([(x,ry(x,z)-.010,z) for x,z in body.sm(P,4)],.0100,8),60)
for x in(.36,.62,.80): add('Body','Black',*box((x,ry(min(x,.72),.30)+.012,.300),(.0045,.075,.105),.002),20)
add('Body','Plate',*box((0,ry(.02,.315)+.004,.315),(.25,.004,.052),.002),20,mirror=False)
add('Body','Taillight',*box((.49,ry(.49,.330)+.001,.330),(.085,.004,.009),.002),20)
R=[]
for x in np.linspace(0,.78,12): y=ry(min(x,.72),.20); R.append([(x,y-.05,.200),(x,y+.050,.196),(x,y+.064,.188),(x,y+.050,.180),(x,y-.05,.178)])
add('Body','Black',*outward(*grid(R),(.4,1.95,.189)),40)
# ---- мотор под стеклом, планки крышки ----
rim=RIM['mid'][1]; bowl(rim,(0,0,1),.150,'Black',shrink=1.); sl=-.16
R=[[(x,y,zz+(y-1.2)*sl) for y in(.98,1.02,1.42,1.46)] for x,zz in((.045,.770),(.060,.860),(.150,.868),(.205,.845),(.215,.770))]; add('Body','Metal',*outward(*grid(R),(.12,1.2,.80)),40)
for y in np.linspace(1.04,1.40,6): add('Body','RimDark',*tube([(.210,y,.815+(y-1.2)*sl),(.245,y,.820+(y-1.2)*sl),(.268,y,.765+(y-1.2)*sl)],.013,10),60)
for y,x1 in((.955,.330),(1.44,.275),(1.52,.240)): add('Body','Black',*box((x1/2,y,zt(x1/2,y)-.002),(x1/2,.014,.004),.0015),25)
# ---- ручка, зеркала, дворник ----
rim=RIM['door'][1]; bowl(rim,(1,0,0),.018,'Black',shrink=.95)
mirror((.985,-.690,.835),.092,.046,(.838,-.760,zt(.838,-.760)-.004),mat='Paint')
for a,b in(((.05,-1.135,.745),(-.55,-1.030,.762)),): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.040,a[2]+.028),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
wheel('F',(0,*FC),.336,.700,.966,.908,.268,.955,math.radians(90),spokes=10,hw=.42,ri=.080,hub=.045,mat='RimDark',bolts=0); wheel('R',(0,*RC),.345,.640,.960,.900,.276,.948,math.radians(90),spokes=10,hw=.42,ri=.085,hub=.045,mat='RimDark',bolts=0)
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.58,.935,(-.10,math.pi+.10))
for P in([(0,-2.03,.164),(.45,-1.94,.164),(.45,1.76,.164),(0,1.76,.164)],[(.45,-.80,.164),(.880,-.80,.164),(.880,1.02,.164),(.45,1.02,.164)],[(.45,-1.94,.164),(.68,-1.82,.166),(.84,-1.56,.170),(.45,-1.56,.164)],[(0,1.76,.164),(.45,1.76,.164),(.45,1.88,.184),(0,1.93,.184)],[(.45,1.74,.200),(.84,1.74,.204),(.76,1.84,.196),(.45,1.88,.184)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.270,dz=-.205,w=.640,front=-.92,back=.30,shelf=(.34,.62),belt=.705,bench=False,wall=(None,.44),roof=.970,mir=-.380,cx=.35,floor=.185,inset=.055)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
