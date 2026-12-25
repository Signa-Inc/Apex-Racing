# Fit the last shoulder rings to the tilted lamp plane.
def recess(p):
    x,y,z=p
    if x<0:
        a,b,c=recess((-x,y,z))
        return (-a,b,c)
    if y>-1420 or x<480 or z<495:return p
    v=(y+1686)/169
    u=(x-696-40*v)/122
    d=(z-687-113*v+20*u)/1.23
    v=(y+1686+.54*d)/169
    u=(x-696-.13*d-40*v)/122
    r=sqrt(u*u+v*v)
    if r>1.55:return p
    q=1-smooth((r-1.0)/.48)
    h=mix(d,-16+21*(r-1),q)
    return (x+.13*(h-d),y-.54*(h-d),z+.83*(h-d))
data['Body_Paint']=[(m,tuple(recess(p) for p in f),flat) for m,f,flat in data['Body_Paint']]
# Fair the new wing transitions without moving the headlamp or arch edges.
def fair():
    faces=data['Body_Paint']
    adj=defaultdict(set)
    edges=Counter()
    for _,f,_ in faces:
        for a,b in zip(f,f[1:]+f[:1]):
            adj[a].add(b);adj[b].add(a);edges[frozenset((a,b))]+=1
    fixed={p for e,n in edges.items() if n==1 for p in e}
    positions={p:Vector(p) for p in adj}
    core=[p for p in adj if p not in fixed and ((-1830<p[1]<-1425 and abs(p[0])>753 and p[2]>470) or (p[1]>1650 and abs(p[0])>720 and p[2]>420))]
    for j in range(5):
        mod={}
        for p in core:
            v=positions[p]
            mean=sum((positions[q] for q in adj[p]),Vector())/len(adj[p])
            mod[p]=v.lerp(mean,.43)
        positions.update(mod)
    data['Body_Paint']=[(m,tuple(tuple(positions[p]) for p in f),flat) for m,f,flat in faces]
fair()
# Headlight nacelles built from ovals in the tilted fender plane.
def headlamp():
    def pt(u,v,d):
        return (696+122*u+40*v+0.13*d,-1686+169*v-.54*d,687+113*v-20*u+.83*d)
    def ring(r,d,n=32):
        return [pt(r*cos(tau*j/n),r*sin(tau*j/n),d) for j in range(n)]
    grid(P,[ring(1.11,-25),ring(1.054,-2),ring(1.025,5),ring(.99,4)],loop=True)
    grid(K,[ring(1,4),ring(.955,2),ring(.9,0),ring(.77,-5),ring(0,-14)],loop=True)
    grid(H,[ring(.984,5),ring(.81,21),ring(.53,33),ring(.25,38),ring(0,39)],loop=True)
    axis=(.14,-.56,.82)
    for u,v in [(-.42,-.34),(.42,-.34),(-.42,.34),(.42,.34)]:
        lathe(M,pt(u,v,-10),axis,[(0,32),(12,32),(15,23),(11,19)],12)
        lathe(L,pt(u,v,1),axis,[(0,20),(3,17),(5,0)],12)
    for sign in [-1,1]:
        tube(M,[pt(u,sign*v,1) for u,v in [(-.68,.22),(-.64,.42),(-.48,.65),(-.22,.69),(.18,.69),(.48,.65),(.64,.42),(.68,.22)]],5,5)
    lathe(X,pt(0,0,-12),axis,[(0,38),(11,36),(11,32)],20)
    lathe(M,pt(0,0,-4),axis,[(0,32),(7,26),(11,0)],20)
headlamp()
# Wing section, end fences and paired swan-neck pylons.
def wing():
    rows=[]
    for x in [0,100,200,300,390,465,520,570,620,655,685,702]:
        k=(x/702)**2
        rows.append([(x,1958-151*k+t*(286-12*k),1107-35*k+z+14*k*t) for t,z in [(0,-9),(.018,-2),(.07,1),(.26,0),(.52,-4),(.77,-3),(.98,6),(1,4),(.98,0),(.76,-14),(.48,-24),(.2,-25),(.04,-18)]])
    rows[-1]=[(700+.15*(1055-z)+.07*(1860-y),y,z) for x,y,z in rows[-1]]
    grid(P,rows,part='Wing',loop=True,flip=True)
    def plate(poly,x,width,m):
        a,b=[[(x+s*width+.15*(1055-z)+.07*(1860-y),y,z) for y,z in poly] for s in [-.5,.5]]
        grid(m,[a,b],part='Wing',loop=True,flat=True)
        for q in (a,b):
            grid(m,[q,[np.mean(q,axis=0)]*len(q)],q is b,part='Wing',loop=True,flat=True)
    plate([(1724,987),(1745,1027),(1830,1106),(1860,1117),(2061,1118),(2089,1108),(2092,1082),(2077,1040),(2030,1023),(1895,986)],701,12,K)
    for path2 in [[(1613,934),(1687,1032),(1772,1118),(1813,1138),(1870,1141),(2067,1140),(2100,1115)],[(1774,896),(1764,975),(1781,1057),(1820,1114),(1870,1140)]]:
        rows=[]
        for i,(y,z) in enumerate(path2):
            v=Vector(path2[min(i+1,len(path2)-1)])-Vector(path2[max(0,i-1)])
            v.normalize()
            rows.append([(470+dx,y-v.y*dy,z+v.x*dy) for dx,dy in [(-10,-19),(10,-19),(14,-14),(14,14),(10,19),(-10,19),(-14,14),(-14,-14)]])
        grid(K,rows,part='Wing',loop=True)
    box(K,(470,2020,1112),(52,129,33),'Wing',rad=4)
wing()
# Rear lamp carrier, smoked lower lenses, return strip and the red light guide.
def tailY(x):return ip(x,[(0,2214),(150,2210),(250,2198),(360,2180),(450,2157),(500,2135),(550,2108),(600,2069),(650,2020),(680,1980),(710,1925),(740,1876),(780,1794),(810,1717)])
def tail():
    xs=[0,80,155,230,305,375,430,460,490,520,550,575,600,625,650,675,695,710,723,733,744,758,775,792,809]
    def layer(m,xs,profile):
        grid(m,[[(x,tailY(x)+d,z-16*(x/740)**3) for d,z in profile] for x in xs],True)
    layer(K,xs,[(-28,795),(4,792),(11,782),(18,747),(36,730),(28,723)])
    layer(T,xs[:20],[(7,784),(16,781),(23,765),(21,754),(17,751)])
    layer(R,xs[:20],[(6,789),(19,784),(26,772),(27,760),(21,750),(6,749)])
    layer(M,xs[7:20],[(22,743),(31,739),(33,735)])
    layer(K,xs[7:],[(18,746),(33,729),(39,719),(33,708)])
    layer(M,xs[7:21],[(34,738),(39,735),(40,731)])
    layer(K,xs[7:],[(42,728),(46,721),(43,710),(33,704)])
    for x in [738,749,760,771,782,793]:
        tube(M,[(x,tailY(x)+34,708),(x+4,tailY(x+4)+24,746)],2.8,4)
    for i in [0,1]:
        grid(K if not i else T,[[(x,ip(x,[(555,2226),(590,2203),(650,2152),(710,2080),(740,2030),(776,1975)])+i*4+dy,426-14*t+dz*(.6+.4*sin(pi*t))*(.8 if i else 1.25)) for dy,dz in [(0,11),(6,6),(11,-19),(7,-23)]] for t in rng(9) for x in [554+5*i+t*(222-10*i)]],True)
tail()
# Rear engine cooling slats, high-mounted stop lamp and exhaust.
def decklid():
    def pt(x,t,z):
        y=mix(1645-.00021*x*x,1970-.00034*x*x,t)
        return (x,y,1021-.337*(y-1645)-.00015*x*x+z)
    grid(K,[[pt(x,t,3) for x in range(0,481,40)] for t in rng(5)])
    for x in range(225,460,35):
        grid(K,[[pt(x+u,t,z) for u,z in [(-7,1),(-5,12),(3,14),(7,1)]] for t in rng(5)])
    grid(T,[[pt(x,t,11) for x in range(0,221,22)] for t in [.285,.35]])
    for m,pr in [(K,[(-238,53),(-20,53),(0,49),(0,38),(-55,37),(-57,0)]),(X,[(-35,52),(-3,52),(1,48),(1,44),(-6,43)])]:
        lathe(m,(60,2321,272),(0,1,0),pr,28)
    grid(K,[[(x,y-.00038*x*x,z) for x in [0,110,220,340,480,610,720]] for y,z in [(1450,118),(1980,120),(2140,146),(2230,198),(2270,238)]])
decklid()
# Streamlined mirror housings.
def mirrors():
    tube(K,[(787,-391,778),(816,-371,827),(863,-330,880)], [36,29,25],10)
    def ring(y,w,h,z):
        return [(916+w*copysign(abs(cos(a))**.67,cos(a)),y+min(41,w*.42)*cos(a),z+h*copysign(abs(sin(a))**.72,sin(a))-9*cos(a)) for a in [tau*i/20 for i in range(20)]]
    rows=[ring(*q) for q in [(-415,0,0,918),(-381,38,25,920),(-334,73,46,918),(-277,98,63,911),(-239,97,62,911),(-225,90,56,911),(-229,82,49,911)]]
    grid(lambda i,j:P if (i<10 and j<5) else K,rows,True,loop=True)
    grid(F,[rows[-1],[(916+(x-916)*.46,-225+(y+229)*.46,911+(z-911)*.46) for x,y,z in rows[-1]],[(916,-223,911)]*20],True,loop=True)
mirrors()

