# Project narrow channels and trim onto the new skin, including both bevel walls.
def target(names):
    vs=[];fs=[]
    for name in names:
        for _,f,_ in data[name]:
            n=len(vs);vs.extend(f);fs.append(tuple(range(n,n+len(f))))
    return BVHTree.FromPolygons(vs,fs)
skin=target(['Body_Paint'])
def hit(x,y,t=skin):
    p=t.ray_cast((x,y,1500),(0,0,-1))[0]
    return p.z if p else deck(x,y)
def out(y,z):
    p=skin.ray_cast((1200,y,z),(-1,0,0))[0]
    return p.x if p else 840
def trace(keys,step=34):
    return [tuple(mix(u,v,t) for u,v in zip(a,b)) for a,b in zip(keys,keys[1:]) for t in rng(max(1,ceil(math.dist(a,b)/step)))[:-1]]+[keys[-1]]
def groove(keys,mode=0,r=2):
    # Arc-length interpolation then projection of both edges. A narrow, flat
    # ribbon avoids the bright specular line of a round bead.
    points=[]
    for part in keys:
        d=np.cumsum([0]+[math.dist(a,b) for a,b in zip(part,part[1:])])
        coords=np.array(part)
        p=np.linspace(0,d[-1],ceil(d[-1]/10)+1)
        points.extend(list(zip(*(spline(d,v,p) for v in coords.T)))[int(bool(points)):])
    rows=[]
    for i,(a,b) in enumerate(points):
        d=(Vector(points[min(i+1,len(points)-1)])-Vector(points[max(i-1,0)])).normalized()
        def project(w):
            x=a-w*d.y;y=b+w*d.x
            return Vector((out(x,y),x,y) if mode else (x,y,hit(x,y)))
        p,q=project(-r),project(r)
        u=(q-p).normalized()*r
        c=(p+q)*.5+(Vector((2.2+3.3*(1-smooth(abs(a+550)/28)),0,0)) if mode else Vector((0,0,2.45)))
        rows.append([c-u,c+u])
    grid(K,rows,True)
groove([[(-557,855),(-619,796),(-657,715),(-674,622),(-674,533),(-655,370),(-645,275),(-638,243),(-631,236)],
        [(-631,236),(-405,241),(50,252),(224,260),(309,271),(383,293),(443,332),(486,381),(538,466),(583,574),(607,658),(608,738),(597,794),(571,846),(548,879)]],1)
groove([[(0,-2118),(130,-2112),(265,-2096),(354,-2077),(370,-2072),(379,-2066),(390,-2039),(427,-1924),(479,-1750),(533,-1549),(588,-1320),(633,-1120),(677,-892),(701,-698)]])
# Actual fascia boundary shared by both lofts. Offset in the local normal.
edge=[(371,-2071,542)]+fb[-1][10:]
def joinline(edge):
    rows=[]
    for i,p in enumerate(map(Vector,edge)):
        t=(Vector(edge[min(len(edge)-1,i+1)])-Vector(edge[max(0,i-1)])).normalized()
        n=t.cross(Vector((0,0,1))).normalized()
        if p.y>0:n=-n
        normal=(n+Vector((0,0,1.35))).normalized()
        u=normal.cross(t).normalized()*2
        rows.append([p+normal*2.15-u,p+normal*2.15+u])
    grid(K,rows,True)
joinline(edge)
groove([[(482,1610),(486,1720),(496,1821),(514,1868),(570,1891),(628,1912),(677,1925),(697,1922)]])
# Door handle recess and slim pull.
for m,r0,offset in [(K,1,1.8),(P,.88,5.2)]:
    rows=[]
    for t in rng(14):
        y=427+(t-.5)*223*r0
        h=23*sqrt(max(0,1-(2*t-1)**6))*r0
        rows.append([(out(y,z)+offset+dz,y,z) for z,dz in [(691-h,-1),(691-h*.7,1),(691+h*.65,2),(691+h,-1)]])
    grid(m,rows,True)
# Thin front lamps follow the swept fascia.
for m,h,depth in [(K,19,0),(M,11,3),(L,2.1,5)]:
    rows=[]
    for t in rng(13):
        x=466+238*t
        d=ip(x,[(466,2154),(530,2118),(650,2043),(704,2005)])-6
        k=.25+.75*min(1,t*9,(1-t)*9)
        rows.append([(x,dz-d-depth,389+16*t+u*h*k) for u,dz in [(-1,1),(-.78,-3),(.77,-3),(1,1)]])
    grid(m,rows,True)
# Wiper arms, cowl and windscreen blades
screentree=target(['Body_Paint','Glass_Glass','Body_Black'])
for s in [-1,1]:
    def wpt(x,y,z):return (s*x,y,hit(s*x,y,screentree)+z)
    tube(K,[wpt(x,-785+.00052*x*x,10) for x in range(30,610,35)],5,5,both=False)
    tube(K,[wpt(62,-835,6),wpt(192,-789,17),wpt(363,-741,18)],8,6,both=False)
# Plain plate, camera and inner reflectors.
box(K,(0,2284,492),(300,27,132),both=False,rad=5)
box(K,(0,2291,568),(33,51,22),both=False,rad=4)
for m,h,depth in [(K,24,0),(T,19,5)]:
    rows=[]
    for t in rng(12):
        x=563+198*t
        y=skin.ray_cast((x,2500,416-18*t*t),(0,-1,0))[0].y+7
        k=.28+.72*min(1,t*10,(1-t)*7)
        rows.append([(x,y+depth+d,419-20*t*t+u*h*k) for u,d in [(1,-4),(.85,3),(-.8,5),(-1,0)]])
    grid(m,rows,True)
for x,y in [(309,2277),(605,2190)]:
    lathe(K,(x,y,495),(.25,1,0),[(0,12),(3,11),(3,9)],12)
# Side marker, splitter returns, spoiler slot and side inlet vanes.
for m,dz,dx in [(K,16,1.35),(M,7,2.2)]:
    rows=[]
    for t in rng(11):
        y=-1692+t*151
        z=569+16*t
        h=dz*(.15+.85*min(1,t*5,(1-t)*8))
        rows.append([(out(y,z+h*u)+dx,y,z+h*u) for u in [-1,0,1]])
    grid(m,rows,True)
