# Кузов ралли-купе группы Б: гладкое тело, раскрой на панели, прозрачные стёкла.
from solid import *
A=lambda v:np.asarray(v,float)
FC,RC=(-1.035,.297),(1.165,.297)               # центры колёс (y, z)
HOOD=curve([-1.95,-1.86,-1.75,-1.6,-1.4,-1.1,-.8,-.5,0,1.,1.7,2.05],[.655,.700,.744,.795,.840,.874,.893,.905,.905,.900,.897,.885])
TAILZ=curve([.2,.4,.6,.76,.9],[1.925,1.952,1.978,1.996,1.988])
FLZ=curve([-2.05,-1.92,-1.78,-1.62,-1.42,-1.18,-.85,-.66,-.5],[.30,.40,.505,.580,.630,.652,.652,.640,.600])
RFX=curve([.50,.60,.70,.80,.95],[.800,.832,.900,.930,.936])
APY=curve([.20,.27,.35,.44,.52,.58],[2.000,1.985,1.940,1.895,1.868,1.850])
def low(p):
    x,y,z=np.sqrt(p[:,0]**2+1e-8),p[:,1],p[:,2]; up=np.clip(-y-1.15,0,None)/.7; ub=np.clip(y-1.35,0,None)/.65
    side=x-(.828-.030*((z-.55)/.34)**2-.034*up**2-.016*ub**2)
    top=(z-(HOOD(y)-.030*(x/.8)**2+.010*np.exp(-((x-.36)/.16)**2)*np.exp(-((y+1.15)/.55)**4)))*.97
    nose=(-y-(1.848-.055*(x/.8)**2-.22*np.clip(z-.54,0,None)))*.98; tail=y-(TAILZ(z)-.055*(x/.85)**2)
    F=smax(smax(smax(side,top,.105),nose,.075),tail,.07)
    fl=smax(smax(x-(.877-.03*((z-.40)/.3)**2-.10*np.clip(-y-1.5,0,None)**2/.25),(z-FLZ(y)+.35*(np.maximum(x,.66)-.82))*.94,.055),smax(smax(y+.60,-y-1.99,.01),z-.72,.01),.10)
    ap=smax(smax(-y-(APY(z)-.085*(x/.85)**2),x-.872+.02*((z-.35)/.2)**2,.10),smax(z-.505,y+1.40,.02),.03)
    rf=smax(smax(x-RFX(y)+.02*((z-.5)/.3)**2+.02*ub**2,(z-.800+.95*(x-.845))*.72,.045),tail,.07); rf=smax(rf,smax(z-.80,.40-y,.01),.02)
    sk=smax(smax(x-.905+.35*np.clip(z-.225,0,None),z-.300+.5*(x-.83),.02),smax(y-.70,-y-.72,.01),.05)
    F=smin(smin(smin(F,fl,.030),ap,.035),smin(rf,sk,.015),.025); return smax(F,.155-z,.03)
ROOF=curve([-.3,-.10,.06,.3,.6,.9,1.15,1.5],[1.20,1.262,1.293,1.312,1.320,1.313,1.290,1.22])
def high(p):
    x,y,z=np.sqrt(p[:,0]**2+1e-8),p[:,1],p[:,2]
    side=(x-(.786-(z-.90)*.47+.020*(1-((z-1.08)/.2)**2)-.030*((y-.45)/1.)**2))*.905; roof=z-(ROOF(y)-.040*(x/.6)**2)
    ws=((z-.846)-.745*(y+.585-.075*(x/.7)**2)+.020*(1-((z-1.05)/.22)**2))*.80; rw=((z-1.286)+.43*(y-1.06+.05*(x/.6)**2)-.014*(1-((y-1.4)/.36)**2))*.92
    F=smax(smax(smax(side,roof,.10),ws,.045),rw,.060); return smax(F,.70-z,.02)
B=Body(low); G=Body(high)
RIM={}
CL=Long(.30,.50); CG=Long(.10,.80); CN=Vert(.40,-1.20,-1); CT=Vert(.40,1.35,1)
IL=lambda k,a,b:{'s':(.30,a,b),'t':(a,b,.50),'n':(a,-1.20,b),'r':(a,1.35,b)}[k]
IG=lambda k,a,b:{'s':(.10,a,b),'t':(a,b,.80),'n':(a,.3,b),'r':(a,.5,b)}[k]
def corner(k,deg,z):                            # угол кузова: луч под углом от отвесной оси (f — нос, b — корма)
    a=math.radians(deg); return ((.40,-1.20,z),(math.cos(a),-math.sin(a),0)) if k=='f' else ((.40,1.35,z),(math.cos(a),math.sin(a),0))
def low3(*it):
    it=line(it); o=[];d=[]
    for k,a,b in it:
        if k in 'fb': p,q=corner(k,a,b)
        else: c=IL(k,a,b); q={'s':(1,0,0),'t':(0,0,1),'n':(0,-1,0),'r':(0,1,0)}[k]; p={'s':(c[0],a,b),'t':(a,b,c[2]),'n':(a,c[1],b),'r':(a,c[1],b)}[k]
        o.append(p); d.append(q)
    return B.hit(np.array(o,float),np.array(d,float))
def high3(*it): return G.pin(line(it),IG)
def line(it):                                   # между точками одного вида — часто, чтобы линия шла по поверхности ровно
    o=[]
    for (k,a,b),(m,c,d) in zip(it,it[1:]+it[:1]):
        n=max(1,int(math.hypot((c-a)*(.008 if k in 'fb' else 1),d-b)/.03)) if k==m else 1; o+=[(k,a+(c-a)*i/n,b+(d-b)*i/n) for i in range(n)]
    return o
fr_=lambda P:[('f',a,z) for a,z in P]; bk=lambda P:[('b',a,z) for a,z in P]
s=lambda P:[('s',y,z) for y,z in P]; t=lambda P:[('t',x,y) for x,y in P]
arc=lambda c,r,a,b:[('s',y,z) for y,z in circle(*c,r,a,b,26)]
FA,BA=56,52
RF_,RR_=.352,.357
STR=[(-1.115,-1.02),(-1.02,-.90),(-.90,-.30)]   # косые полосы на капоте: красная, серая, чёрная
def hoodpaint(p):
    q=p[1]+.17*(abs(p[0])-.30)/.45
    if abs(p[0])>.285:
        for (a,b),m in zip(STR,('Red','Grey','Black')):
            if a<q<b: return m
    return 'Paint'
HX=.742; nosey=lambda x:-1.790+.055*(x/.8)**2
import os,pickle,hashlib
H=os.path.dirname(os.path.abspath(__file__)); KEY=hashlib.md5((open(H+'/body.py',encoding='utf-8').read()+open(H+'/solid.py',encoding='utf-8').read()).encode()).hexdigest(); CACHE=H+'/body.pkl'; SEAL=[]
_c=pickle.load(open(CACHE,'rb')) if os.path.exists(CACHE) else {}
if _c.get('key')==KEY:
    OUT.extend(_c['out']); RIM.update(_c['rim']); SEAL.extend(_c['seal'])
    panel=lambda *a,**k:[None]*9; _low,_high=low3,high3; low3=lambda *a:None; high3=lambda *a:None
# капот
hood=t([(0,nosey(0)),(.25,nosey(.25)),(.5,nosey(.5)),(.66,nosey(.66)),(HX-.02,nosey(HX)+.004),(HX,nosey(HX)+.03),(HX,-.655),(.70,-.612),(0,-.665)])
yq=lambda v,x:v-.17*(x-.30)/.45
panel(B,CL,low3(*hood),paint=hoodpaint,cuts=[] if _c.get('key')==KEY else [B.pin([('t',x,yq(v,x)) for x in np.linspace(.285,HX+.01,8)],IL) for v in(-1.115,-1.02,-.90)]+[B.pin([('t',.285,v) for v in np.linspace(-1.113,-.64,12)],IL)],grid_=.10)
# переднее крыло: вниз до арки, вперёд до бампера
wing=t([(HX,nosey(HX)+.03),(HX,-.655)])+t([(.775,-.625)])+s([(-.585,.800),(-.545,.72),(-.545,.322),(-.560,.322),(FC[0]+.351,.322)])+arc(FC,RF_,4,143)+s([(-1.40,.508),(-1.60,.508),])+fr_([(FA,.508),(FA,.60),(FA,.69)])
sidepaint=lambda p:'Yellow' if .690<p[2]<.795 else 'Paint'
belt=lambda y0,y1:[B.pin([('s',y,z) for y in np.linspace(y0,y1,30)],IL) for z in(.690,.795)]
panel(B,CL,low3(*wing),paint=sidepaint,cuts=belt(-1.70,-.56),grid_=.08)
# дверь
door=s([(-.538,.322),(-.538,.72),(-.578,.802)])+t([(.779,-.60),(.786,-.2),(.788,.2),(.786,.512)])+s([(.512,.80),(.500,.45),(.470,.322)])
handle=[('s',y,z) for y,z in fillet([(.33,.742),(.455,.742),(.455,.785),(.33,.785)],.014)]
RIM['door']=panel(B,CL,low3(*door),holes=[low3(*handle)],paint=sidepaint,cuts=belt(-.56,.52),hflange=.03)
# заднее крыло с воздухозаборником
quarter=s([(.480,.322),(.507,.45),(.519,.80)])+t([(.786,.519),(.780,1.0),(.772,1.4),(.762,1.72),(.745,1.80),(.735,1.905)])+bk([(BA,.80),(BA,.60),(BA,.345)])+s([(1.80,.345),(RC[0]+.353,.345)])+arc(RC,RR_,8,176)+s([(RC[0]-.356,.322)])
duct=[('s',y,z) for y,z in fillet([(.600,.345),(.728,.345),(.742,.735),(.600,.735)],.022)]
RIM['quarter']=panel(B,CL,low3(*quarter),holes=[low3(*duct)],paint=sidepaint,cuts=belt(.50,1.93),hflange=.045,grid_=.08)
# порог
sill=s([(-.547,.318),(.478,.318),(.500,.318),(RC[0]-.357,.318)])+arc(RC,RR_,176.6,199)[1:]+s([(.80,.170),(-.67,.170)])+arc(FC,RF_,-20,3.4)[:-1]
panel(B,CL,low3(*sill),mat='Yellow',grid_=.12)
# крышка сзади
deck=t([(0,1.70),(.745,1.70),(.757,1.722),(.742,1.80),(.728,1.905),(.60,1.925),(.3,1.945),(0,1.95)]); panel(B,CL,low3(*deck))
# корма: вокруг угла, лучи от отвесной оси
r=lambda P:[('r',x,z) for x,z in P]; lampR=fillet([(.560,.570),(.775,.570),(.790,.755),(.560,.755)],.012); rad=fillet([(.065,.565),(.500,.565),(.515,.735),(.065,.735)],.030)
tail=r([(0,.345),(.5,.345),(.78,.345)])+bk([(BA,.345),(BA,.60),(BA,.80)])+t([(.738,1.908),(.60,1.929),(.3,1.949),(0,1.954)])
slot=r([(0,.425),(.62,.425),(.640,.445),(.62,.465),(0,.465)])
RIM['tail']=panel(B,CT,low3(*tail),holes=[low3(*r(lampR)),low3(*r(rad))],hflange=.03)
low_t=r([(0,.205),(.5,.205),(.78,.205)])+s([(1.86,.205),(1.60,.205)])+arc(RC,RR_,-14,8)[1:]+s([(RC[0]+.357,.342),(1.80,.342)])+bk([(BA,.342)])+r([(.78,.342),(.5,.342),(0,.342)])
panel(B,CT,low3(*low_t),mat='Yellow')
# передний бампер-фартук
n=lambda P:[('n',x,z) for x,z in P]; mouth=fillet([(.055,.335),(.560,.335),(.600,.425),(.055,.425)],.022); brake=fillet([(.655,.335),(.775,.345),(.775,.425),(.665,.425)],.018)
ap=n([(0,.262),(.4,.262),(.74,.262)])+s([(-1.76,.262),(-1.55,.262)])+arc(FC,RF_,186,144)[:]+s([(-1.40,.503),(-1.60,.503)])+fr_([(FA,.503)])+n([(.74,.503),(.4,.503),(0,.503)])
RIM['apron']=panel(B,CN,low3(*ap),holes=[low3(*n(mouth)),low3(*n(brake))],hflange=.04)
# панель над решёткой и рамка фар
head=n([(0,.690),(.4,.690),(.66,.690),(.735,.690)])+fr_([(FA,.690)])+t([(HX,nosey(HX)+.026),(HX-.022,nosey(HX)),(.66,nosey(.66)-.004),(.5,nosey(.5)-.004),(.25,nosey(.25)-.004),(0,nosey(0)-.004)])
panel(B,CN,low3(*head))
strip=n([(0,.507),(.4,.507),(.74,.507)])+fr_([(FA,.507),(FA,.527)])+n([(.74,.527),(.4,.527),(0,.527)]); panel(B,CN,low3(*strip),mat='Yellow')
lampF=fillet([(.500,.542),(.735,.542),(.728,.676),(.500,.676)],.014)
grille=n([(0,.531),(.4,.531),(.74,.531)])+fr_([(FA,.531),(FA,.686)])+n([(.735,.686),(.4,.686),(0,.686)]); gr=fillet([(.02,.545),(.478,.545),(.478,.673),(.02,.673)],.008)
RIM['grille']=panel(B,CN,low3(*grille),holes=[low3(*n(lampF)),low3(*n(gr))],mat='Black',hflange=.03)
# чёрная подложка под щелями
for pan,ch in((low3(*(t([(0,-1.70),(.70,-1.70)])+s([(-1.66,.70),(-1.62,.56),(-1.36,.56)])+arc(FC,.375,140,20)+s([(-.62,.33),(.76,.33)])+arc(RC,.375,170,10)+s([(1.80,.40),(1.88,.75)])+t([(.70,1.86),(0,1.88),(0,1.60),(.70,1.60),(.70,-.58),(0,-.60)]))),CL),):
    panel(B,ch,pan,mat='Black',off=-.010,flange=0,gap=0,grid_=.16,tol=.004,rounds=3)

# ---------- кабина ----------
wy=lambda x,b:b+.075*(x/.7)**2
fr=t([(0,wy(0,-.035)),(.2,wy(.2,-.035)),(.4,wy(.4,-.035)),(.510,wy(.51,-.030)),(.545,wy(.545,-.055))])+[('t',.62,-.262),('t',.676,-.447)]+t([(.69,-.52)])+s([(-.56,.846),(-.3,.846),(0,.846),(.5,.846),(1.0,.846),(1.55,.846),(1.74,.846)])+t([(.70,1.74),(.655,1.68),(.63,1.60),(.575,1.35),(.520,1.155),(.49,1.118),(.3,1.108),(0,1.104)])
wd=[('s',y,z) for y,z in fillet([(-.315,.905),(.080,1.205),(.425,1.218),(.450,.905)],.030)]; wr=[('s',y,z) for y,z in fillet([(.530,.905),(.518,1.218),(.850,1.206),(1.270,1.020),(1.340,.905)],.030)]
def cab(p):                                      # косые полосы на задней стойке
    q=p[1]+.5*(p[2]-.9)
    return 'Paint' if q<1.46 or p[2]>1.21 or p[0]<.5 else 'Red' if q<1.53 else 'Grey' if q<1.61 else 'Black'
panel(G,CG,high3(*fr),holes=[high3(*wd),high3(*wr)],hflange=.022,grid_=.08,paint=cab,cuts=[] if _c.get('key')==KEY else [G.pin([('s',q-.5*(z-.9),z) for z in np.linspace(.835,1.20,16)],IG) for q in(1.46,1.53,1.61)])
ws=t([(0,wy(0,-.560)),(.2,wy(.2,-.560)),(.4,wy(.4,-.560)),(.58,wy(.58,-.560)),(.632,wy(.632,-.552))])+[('t',.646,-.440),('t',.600,-.262),('t',.538,-.060)]+t([(.505,wy(.505,-.040)),(.4,wy(.4,-.045)),(.2,wy(.2,-.045)),(0,wy(0,-.045))])
rw=t([(0,1.112),(.3,1.116),(.485,1.126),(.512,1.158),(.567,1.35),(.622,1.60),(.640,1.665),(.60,1.70),(.3,1.725),(0,1.730)])
for nm,c in(('ws',high3(*ws)),('rw',high3(*rw)),('wd',high3(*wd)),('wr',high3(*wr))):
    rim=panel(G,Long(.10,.62) if nm in('ws','rw') else CG,c,mat='GlassLight' if nm=='ws' else 'Glass',obj='Glass',off=-.004,gap=.0,flange=0,grid_=.12,tol=.0008); SEAL.append((nm,)+rim[0]) if rim[0] else None
# нижняя кромка кабины: фартук лобового
cow=t([(0,-.70),(.70,-.65),(.775,-.625)])+s([(-.57,.835)]); 

if _c.get('key')!=KEY: pickle.dump(dict(key=KEY,out=list(OUT),rim=RIM,seal=SEAL),open(CACHE,'wb'))
else: low3,high3=_low,_high
RIM.update(_c.get('rim',{})) if _c.get('key')==KEY else None
