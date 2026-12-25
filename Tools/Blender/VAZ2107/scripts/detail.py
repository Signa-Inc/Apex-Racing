# Начинка седана: прямоугольные фары, хромированная решётка, бамперы, фонари, штампованные диски, салон.
from lib import *
import body
from body import B,low3,FC,RC,RIM,n,r,s
at=lambda o,d:B.hit(np.array([o],float),np.array([d],float))[0]
def rr(x0,x1,z0,z1,rd,y): return [(a,y,b) for a,b in body.fillet([(x0,z0),(x1,z0),(x1,z1),(x0,z1)],rd,4)]
# ---- фары: чёрная рамка, отражатель, рифлёное стекло, оранжевый угол ----
rim=RIM['fascia'][0]; bowl(rim,(0,-1,0),.05,'Black',shrink=.97); P=rim[0]; on=onrim(P)
def pane(x0,x1,z0,z1,o,m,f=on,nx=5,dome_=.006,d=-1):
    X=np.linspace(x0,x1,nx); R=[[(x,f(x,z)+d*-1*o_*1.+0,z) for x in X] for z,o_ in((z0,o+.012),(z0+.0015,o+.002),((z0+z1)/2,o-dome_),(z1-.0015,o+.002),(z1,o+.012))]; c=(np.mean(X),f(np.mean(X),(z0+z1)/2)+d*-1*.3,(z0+z1)/2); add('Body',m,*outward(*grid(R),c),45)
x0,x1,z0,z1=.368,.706,.594,.762
pane(x0,.612,z0,z1,.004,'GlassLight'); pane(.615,x1,z0,z1,.004,'GlassOrange')
for x in np.linspace(x0,.612,8)[1:-1]: add('Body','Rim',*box((x,on(x,.68)+.004,.678),(.0009,.002,.078),.0003),20)
add('Body','Chrome',*grid([[(x,on(x,z)+.030-.016*abs(2*(x-.49)/.244)**2-.012*abs((z-.678)/.084)**2,z) for x in np.linspace(x0,.612,9)] for z in np.linspace(z0,z1,7)]),50,flip=True)
drum((.492,on(.492,.68)+.020,.678),(0,-1,0),.070,.02,24)
Q=[(.362,.588),(.712,.588),(.712,.768),(.362,.768)]; add('Body','Black',*tube([(x,on(x,z)-.002,z) for x,z in body.dense([(np.array(q),) and q for q in Q],.05)]+[(Q[0][0],on(*Q[0])-.002,Q[0][1]),(Q[0][0]+.02,on(*Q[0])-.002,Q[0][1])],.0055,6),50)
# ---- решётка: выступает вперёд, хром ----
gy=-2.030; W=.338
fr=[rr(-W,W,.590,.818,.012,-1.93),rr(-W,W,.590,.818,.012,gy+.006),rr(-W+.004,W-.004,.594,.814,.012,gy),rr(-W+.022,W-.022,.610,.792,.010,gy),rr(-W+.026,W-.026,.614,.788,.010,gy+.012),rr(-W+.026,W-.026,.614,.788,.010,gy+.055)]
V,F=grid(fr,True); k=len(F)//5; add('Body','Chrome',V,F[:4*k],35,mirror=False); add('Body','Black',V,F[4*k:],35,mirror=False); add('Body','Black',fr[-1],[tuple(range(len(fr[-1])))],20,mirror=False)
add('Body','Black',fr[-1],[tuple(range(len(fr[-1])))[::-1]],20,mirror=False)
for z in np.linspace(.614,.788,10)[1:-1]: add('Body','Chrome',*box((0,gy+.018,z),(W-.026,.010,.0032),.0012),30,mirror=False)
for x in np.linspace(0,W-.026,7)[1:-1]: add('Body','Chrome',*box((x,gy+.013,.701),(.0028,.008,.087),.001),30)
add('Body','Chrome',*box((0,gy+.013,.701),(.0028,.008,.087),.001),30,mirror=False); add('Body','Black',*box((0,gy+.006,.701),(.022,.008,.034),.004),35,mirror=False); add('Body','Chrome',*tube(rr(-.022,.022,.667,.735,.006,gy-.002)+rr(-.022,.022,.667,.735,.006,gy-.002)[:2],.0022,6),60,mirror=False)
# ---- бамперы: балка с хромом и чёрные клыки по углам ----
def bumper(yc,sg,z0,z1):
    X=[0,.2,.4,.55,.66,.715,.748,.760,.764]; Y=[0,-.004,-.012,-.022,-.034,-.050,-.085,-.13,-.225]; H=(z1-z0)/2; zc=(z0+z1)/2
    prof=[(-.050,-H),(-.006,-H),(.0,-H+.008),(.002,-.012),(-.006,-.006),(-.006,.006),(.002,.012),(0,H-.008),(-.006,H),(-.050,H)]
    P=np.array([(x,yc+sg*y,0) for x,y in zip(X,Y)]); T=np.gradient(P,axis=0); T/=np.linalg.norm(T,axis=1)[:,None]; N=np.stack([T[:,1]*-sg,T[:,0]*sg,0*T[:,0]],1)*1.; N=np.where((N[:,1:2]*sg>=0)|(N[:,0:1]>0),N,-N)
    R=[[tuple(p+nn*o+np.array([0,0,zc+h])) for o,h in prof] for p,nn in zip(P,N)]; V,F=grid(R,False); A=np.array(V)
    f=F[len(prof)*0+1]; q=np.cross(A[f[1]]-A[f[0]],A[f[2]]-A[f[0]]); F=[g if q[1]*sg>0 else g[::-1] for g in F]
    add('Body','Black',V,F,35); m=len(prof); add('Body','Black',R[-1],[tuple(range(m))],20); add('Body','Black',R[-1],[tuple(range(m))[::-1]],20)
    t=[(tuple(p+nn*.0+np.array([0,0,zc]))) for p,nn in zip(P,N)]; add('Body','Chrome',*tube([(-t[1][0],*t[1][1:])]+t,.0045,6),60)
    for x in(.60,): add('Body','Black',*outward(*grid([[(a,yc+sg*b,c) for a,c in((.62,z1),(.755,z1))] for b,c in((-.035,0),)]*2),(0,0,0)),20) if 0 else None
    add('Body','Black',*box((.690,yc-sg*.052,z1+.006),(.060,.034,.012),.006),40)
bumper(-2.075,-1,.375,.485); bumper(2.078,1,.375,.490)
for y,sg in((-1.98,-1),(1.98,1)): add('Body','Black',*box((.45,y,.43),(.022,.06,.03),.004),30)
add('Body','Plate',*box((0,-2.082,.432),(.26,.004,.052),.002),20,mirror=False)
# ---- фонари ----
rim=RIM['tail'][0]; bowl(rim,(0,1,0),.03,'Black',shrink=.97); onr=lambda x,z:float(at((x,1.35,z),(0,1,0))[1])
def tl(x0,x1,z0,z1,m):
    if m=='GlassOrange': add('Body','Chrome',*grid([[(x,onr(x,z)-.004,z) for x in np.linspace(x0,x1,4)] for z in(z0+.001,z1-.001)]),30)
    X=np.linspace(x0,x1,7); R=[[(x,onr(x,z)-o,z) for x in X] for z,o in((z0,.012),(z0+.002,-.004),((z0+z1)/2,-.008),(z1-.002,-.004),(z1,.012))]; add('Body',m,*outward(*grid(R),(np.mean(X),1.6,(z0+z1)/2)),40)
tl(.340,.4695,.690,.781,'Taillight'); tl(.4705,.5895,.690,.781,'Taillight'); tl(.5905,.701,.690,.781,'Taillight'); tl(.340,.528,.595,.688,'Light'); tl(.530,.701,.595,.688,'GlassOrange')
Q=[(.334,.590),(.706,.590),(.706,.786),(.334,.786)]; add('Body','Black',*tube([(x,onr(x,z)+.002,z) for x,z in body.dense([np.array(q) for q in Q],.05)]+[(Q[0][0],onr(*Q[0])+.002,Q[0][1]),(Q[0][0]+.02,onr(*Q[0])+.002,Q[0][1])],.0055,6),50)
y=float(at((0,1.35,.655),(0,1,0))[1]); add('Body','Plate',*box((0,y+.004,.655),(.26,.004,.052),.002),20,mirror=False)
for x in(.10,): add('Body','Chrome',*box((x,y+.012,.722),(.030,.012,.007),.003),30)
y=float(at((0,1.35,.80),(0,1,0))[1]); lathe((0,y-.002,.835),(0,1,.1),[(0,.013),(.004,.012),(.005,.0005)],14,mat='Black',mirror=False)
lathe((-.42,1.98,.235),(0,1,-.10),[(-.45,.020),(.075,.022),(.077,.020),(.074,.018),(-.05,.017)],18,mat='Pipe',mirror=False); lathe((-.42,1.98,.235),(0,1,-.10),[(-.05,.017),(-.05,.0005)],18,mat='Black',mirror=False)
extr('Body','Black',[(1.405,.13),(1.405,.34),(1.412,.34),(1.412,.13)],.56,.77,20,mirror=True)
# ---- ручки, молдинг, повторители, зеркала, дворники, антенна ----
for nm in('door','door2'):
    rim=RIM[nm][0]; bowl(rim,(1,0,0),.016,'Black',shrink=.95); c=rim[0].mean(0); add('Body','Chrome',*box((c[0]-.003,c[1],c[2]+.006),(.006,.064,.008),.003),35)
p=at((.3,-1.86,.700),(1,0,0)); add('Body','GlassOrange',*box((p[0]+.002,-1.86,.700),(.005,.030,.012),.003),30)
mirror((.850,-.760,.930),.078,.046,(.712,-.800,.905),'Black',.10)
for a,b in(((.10,-1.010,.945),(-.42,-.945,.985)),((.58,-.975,.930),(.08,-.950,.990))): add('Body','Black',*tube([a,(a[0]*.6+b[0]*.4,a[1]+.014,a[2]+.022),b],.0055,6),60,mirror=False)
add('Body','Chrome',*tube([(-.690,-1.10,.885),(-.700,-1.02,1.15),(-.705,-.96,1.42)],.0022,5),60,mirror=False)
# ---- колёса ----
dish=lambda q:.020*math.exp(-((q-.112)/.030)**2)-.004+.010*max(0,1-q/.075)
for tag,c in(('F',FC),('R',RC)): wheel(tag,(0,*c),.283,.590,.762,.735,.178,.752,math.radians(90),mat='Rim',holes=(12,.122,.0125),dish=dish,bolts=0)
for tag,c in(('F',FC),('R',RC)):
    add('Wheel_'+tag,'Chrome',*rev((0,*c),[(.742,.034),(.760,.030),(.764,.020),(.765,.0005)],18),40,mirror=False)
    for k in range(4): a=math.pi/4+k*math.pi/2; add('Wheel_'+tag,'RimDark',*rev((0,c[0]+.049*math.cos(a),c[1]+.049*math.sin(a)),[(.730,.009),(.752,.009),(.754,.006),(.754,.0005)],6),30,mirror=False)
for c,rad in((FC,body.RF_+.005),(RC,body.RR_+.005)): arch((0,*c),rad,.44,.792,(-.25,math.pi+.25))
for P in([(0,-1.70,.215),(.44,-1.70,.215),(.44,1.45,.215),(0,1.45,.215)],[(0,-1.93,.302),(.44,-1.92,.302),(.44,-1.70,.215),(0,-1.70,.215)],[(0,1.45,.215),(.44,1.45,.215),(.44,1.90,.304),(0,1.92,.304)],[(.44,-1.06,.216),(.78,-1.06,.216),(.78,.64,.216),(.44,.64,.216)],[(.44,-1.90,.30),(.72,-1.86,.30),(.76,-1.74,.30),(.44,-1.74,.30)],[(.44,1.32,.300),(.77,1.32,.300),(.72,1.86,.300),(.44,1.88,.300)]): plate('Body','Black',P,up=(0,0,-1))
# ---- салон ----
ST=cabin(at,dy=-.190,dz=.030,w=.655,front=-.95,back=.32,shelf=(.70,.93),belt=.862,wall=(None,.86),roof=1.325,mir=-.56,floor=.22,inset=.030)
ORG={'Wheel_F':(0,*FC),'Wheel_R':(0,*RC),'SteeringWheel':ST}
