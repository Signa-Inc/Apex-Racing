# Начинка седана: круглые фары, ноздри, фонари, молдинги, диски с тонкими спицами, салон.
from lib import *
import body
from body import B,low3,FC,RC,RIM,n,r,s
at=lambda o,d:B.hit(np.array([o],float),np.array([d],float))[0]
fy=lambda x,z:float(at((x,-1.2,z),(0,-1,0))[1]); ry=lambda x,z:float(at((x,1.35,z),(0,1,0))[1]); sx=lambda y,z:float(at((.3,y,z),(1,0,0))[0])
def ribs(f,x0,x1,zs,d,sg,m='Black',nx=8,mir=True):
    X=np.linspace(x0,x1,nx)
    for z in zs: add('Body',m,*outward(*grid([[(x,f(x,z)-sg*(d+o),z+dz) for x in X] for o,dz in((.025,.003),(.004,.0025),(.002,0),(.004,-.0025),(.025,-.003))]),((x0+x1)/2,0,z)),40,mirror=mir)
# ---- блок фар ----
rim=RIM['fascia'][1]; bowl(rim,(0,-1,0),.055,'Black',shrink=1.)
for x in(.415,.592): drum((x,fy(x,.552)+.012,.552),(.10 if x>.5 else .04,-1,0),.060,.05,28); lathe((x,fy(x,.552)+.012,.552),(.10 if x>.5 else .04,-1,0),[(.002,.0605),(.004,.0635),(-.02,.0645),(-.04,.062)],28,mat='Black')
ribs(fy,.190,.340,np.linspace(.490,.602,7),.012,-1)
def pane(f,sg,x0,x1,z0,z1,m,o=.002,nx=5):
    X=np.linspace(x0,x1,nx); add('Body',m,*outward(*grid([[(x,f(x,z)-sg*q,z) for x in X] for z,q in((z0,o+.012),(z0+.0015,o),((z0+z1)/2,o-.004),(z1-.0015,o),(z1,o+.012))]),((x0+x1)/2,0,(z0+z1)/2)),45)
pane(fy,-1,.662,.708,.480,.594,'GlassOrange'); add('Body','Chrome',*grid([[(x,fy(x,z)+.010,z) for x in(.662,.685,.708)] for z in(.482,.592)]),30,flip=True)
rim=RIM['fascia'][2]; bowl(rim,(0,-1,0),.05,'Black',shrink=1.); P=rim[0]; c=P.mean(0); Q=[(c[0]+(p[0]-c[0])*1.02,p[1]-.004,c[2]+(p[2]-c[2])*1.02) for p in P]; add('Body','Chrome',*tube(Q+Q[:2],.0065,8),60)
for x in np.linspace(.028,.146,7): add('Body','Chrome',*box((x,fy(x,.555)+.012,.555),(.0022,.010,.066),.0008),25)
p=at((0,-1.72,.4),(0,0,1)); q=[(.034*math.cos(a),.034*math.sin(a)) for a in np.linspace(0,2*math.pi,21)[:-1]]; add('Body','Chrome',*tube([(a,-2.02+b,float(at((a,-2.02+b,.4),(0,0,1))[2])+.002) for a,b in q+q[:2]],.0035,6),60,mirror=False)
# ---- бампер спереди ----
rim=RIM['mouth']; bowl(rim,(0,-1,0),.07,'Black',shrink=1.,mirror=False); ribs(fy,0,.38,(.245,.262,.279),.012,-1,'RimDark')
rim=RIM['bump'][1]; bowl(rim,(0,-1,0),.03,'Chrome',shrink=.94); cover(rim,(0,-1,0),'Light',bulge=.003)
add('Body','Plate',*box((0,fy(0,.35)-.006,.350),(.225,.004,.050),.002),20,mirror=False)
add('Body','Black',*box((.545,fy(.545,.455)+.006,.468),(.020,.016,.012),.005),35)
# ---- фонари ----
rim=RIM['boot'][1]; bowl(rim,(0,1,0),.02,'Black',shrink=1.); pane(ry,1,.359,.505,.602,.744,'Taillight'); pane(ry,1,.507,.618,.602,.744,'Taillight')
for z in(.648,.697): add('Body','RimDark',*tube([(x,ry(x,z)+.0035,z) for x in np.linspace(.360,.618,8)],.0012,4),60)
rim=RIM['tail'][1]; bowl(rim,(.5,.8,0),.02,'Black',shrink=.96)
def wrap(k0,k1,m,o=.003,nx=9,nz=5):            # стекло огибает угол кузова
    G=[]
    for v in np.linspace(0,1,nz):
        row=[]
        for u in np.linspace(0,1,nx):
            a=math.radians(26.5+(56.5-26.5)*u); z=(.598+(.590-.598)*u)*(1-v)+(.794+(.813-.794)*u)*v; z=z*(1-0)+0; h=k0+(k1-k0)*v; z0=.597-.008*u; z1=.797+.022*u; z=z0+(z1-z0)*h
            d=(math.cos(a),math.sin(a),0); p=at((.45,1.85,z),d); q=o if 0<u<1 else o-.008; row.append((p[0]+d[0]*q,p[1]+d[1]*q,z))
        G.append(row)
    add('Body',m,*outward(*grid(G),(.55,1.95,.7)),45)
wrap(0,.485,'Taillight'); wrap(.497,1,'Taillight')
rim=RIM['plate']; bowl(rim,(0,1,0),.012,'Black',shrink=1.,mirror=False); y=ry(0,.67); add('Body','Plate',*box((0,y-.004,.672),(.225,.004,.050),.002),20,mirror=False); add('Body','Chrome',*box((0,y+.004,.742),(.20,.008,.006),.002),30,mirror=False)
y=ry(0,.83); add('Body','Chrome',*tube([(a,ry(abs(a),.825+b)+.002,.825+b) for a,b in q+q[:2]],.0035,6),60,mirror=False)
for x in(-.555,-.640): lathe((x,2.150,.180),(0,1,0),[(-.4,.028),(.060,.034),(.063,.032),(.058,.029),(-.08,.028)],22,mat='Pipe',mirror=False); lathe((x,2.150,.180),(0,1,0),[(-.08,.028),(-.08,.0005)],22,mat='Black',mirror=False)
# ---- ручки, повторитель, зеркала, дворники, стойка заднего стекла ----
for nm in('door','door2'): rim=RIM[nm][1]; bowl(rim,(1,0,0),.016,'Black',shrink=.95); c=rim[0].mean(0); add('Body','Black',*box((c[0]-.002,c[1],c[2]+.006),(.007,.070,.009),.004),35)
add('Body','GlassOrange',*box((sx(-1.02,.505)+.002,-1.02,.505),(.004,.032,.011),.003),30)
add('Body','Black',*outward(*grid([[(sx(y,z)+o,y,z) for z in np.linspace(.835,1.186,7)] for y,o in((.722,-.006),(.722,.003),(.752,.003),(.752,-.006))]),(.3,.737,1.0)),30)
mirror((.830,-.585,.888),.078,.050,(.700,-.655,.835))
for a,b in(((.06,-.960,.870),(-.50,-.850,.900)),((.55,-.895,.862),(.02,-.900,.915))): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.016,a[2]+.018),b],.0055,6),60,mirror=False)
# ---- колёса, ниши, днище ----
for tag,c in(('F',FC),('R',RC)): wheel(tag,(0,*c),.308,.595,.808,.752,.232,.797,math.radians(90),spokes=14,hw=.125,ri=.090,hub=.012,mat='Rim',bolts=28)
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.46,.788,(-.10,math.pi+.10))
for P in([(0,-2.13,.172),(.46,-2.08,.172),(.46,1.52,.172),(0,1.52,.172)],[(.46,-1.12,.172),(.775,-1.12,.172),(.775,.84,.172),(.46,.84,.172)],[(.46,-2.08,.172),(.68,-1.98,.172),(.74,-1.77,.176),(.46,-1.77,.172)],[(0,1.52,.172),(.46,1.52,.172),(.46,2.12,.200),(0,2.13,.200)],[(.46,1.51,.206),(.77,1.51,.212),(.70,2.02,.204),(.46,2.12,.200)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.170,dz=-.050,w=.640,front=-.930,back=.440,shelf=(.90,1.55),belt=.800,wall=(None,1.02),roof=1.180,mir=-.400,floor=.205,inset=.032)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
