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
def groove(keys,mode=0,r=2.65):
    rows=[]
    pts=trace(keys,27 if mode else 22)
    for i,(a,b) in enumerate(pts):
        d=(Vector(pts[min(i+1,len(pts)-1)])-Vector(pts[max(0,i-1)])).normalized()
        row=[]
        for width,h in [(-1,.6),(0,2.55),(1,.6)]:
            x=a-width*d.y*r;y=b+width*d.x*r
            row.append((out(x,y)+h,x,y) if mode else (x,y,hit(x,y)+h))
        rows.append(row)
    grid(K,rows,True)
groove([(-585,846),(-635,784),(-661,720),(-674,653),(-674,533),(-655,370),(-645,275),(-638,236),(-405,241),(50,252),(224,260),(309,271),(383,293),(443,332),(486,381),(538,466),(583,574),(607,658),(608,738),(597,794),(571,846),(548,879)],1,2.4)
groove([(0,-2114),(130,-2110),(265,-2093),(354,-2076),(379,-2066),(390,-2039),(427,-1924),(479,-1750),(533,-1549),(588,-1320),(633,-1120),(677,-892),(701,-698)])
groove([(378,-2066),(459,-2031),(558,-1981),(656,-1927),(736,-1876),(795,-1821),(845,-1736),(865,-1693)])
groove([(484,1595),(485,1755),(497,1851),(532,1875),(599,1860),(678,1882),(702,1911)])
# The dark inlet throat sits in a rolled surround with a thin leading vane.
def inlet():
    rows=[]
    for j in range(32):
        a=tau*j/32
        u=copysign(abs(cos(a))**.35,cos(a));v=copysign(abs(sin(a))**.35,sin(a))
        row=[]
        for r,z in [(1.05,-2),(1,3),(.95,5),(.88,3),(.68,4),(.38,5),(0,5)]:
            x=236+130*r*u+6*v*r
            y=-2013+43*r*v+.00028*(x*x-236**2)
            row.append((x,y,hit(x,y)+z))
        rows.append(row)
    grid(lambda i,j:P if i<2 else K,rows+rows[:1],True)
    tube(M,[(x,y,hit(x,y)+7) for x in range(119,363,20) for y in [-2040+.00028*(x*x-236**2)]],3,5)
inlet()
# Door handle recess and slim pull.
for m,r0,offset in [(K,1,1.8),(P,.88,5.2)]:
    rows=[]
    for t in rng(14):
        y=427+(t-.5)*223*r0
        h=23*sqrt(max(0,1-(2*t-1)**6))*r0
        rows.append([(out(y,z)+offset+dz,y,z) for z,dz in [(691-h,-1),(691-h*.7,1),(691+h*.65,2),(691+h,-1)]])
    grid(m,rows,True)
# Front lighting blades and intake lip
for m,h in [(K,17),(M,10),(L,3)]:
    grid(m,[[(x,ip(x,[(470,-2140),(515,-2113),(590,-2060),(663,-2017),(706,-1994)])-dz,393+17*t+z*h*(.5+.5*sin(pi*t))) for z,dz in [(-1,0),(-.67,4),(1,3)]] for t in rng(10) for x in [474+t*227]],True)
for z in [201,231,261,291]:
    tube(K,[(x,-ip(x,[(0,2161),(230,2148),(350,2123),(430,2094),(464,2080)])-(z-240)*.12,z) for x in [0,135,245,342,409,450]],3.1,4)
tube(K,[(0,-2223,320),(212,-2209,320),(391,-2178,320),(452,-2158,319),(474,-2145,311),(490,-2137,291),(506,-2132,211),(508,-2130,189),(495,-2140,178),(359,-2181,169),(0,-2204,167)],9,7)
# Wiper arms, cowl and windscreen blades
screentree=target(['Body_Paint','Glass_Glass','Body_Black'])
for s in [-1,1]:
    def wpt(x,y,z):return (s*x,y,hit(s*x,y,screentree)+z)
    tube(K,[wpt(x,-785+.00052*x*x,10) for x in range(30,610,35)],5,5,both=False)
    tube(K,[wpt(62,-835,6),wpt(192,-789,17),wpt(363,-741,18)],8,6,both=False)
# Black rear valance return and licence recess
box(K,(0,2284,492),(300,27,146),both=False,rad=5)
grid(K,[[(x,ip(x,[(0,2332),(250,2322),(440,2297),(560,2272),(630,2229),(700,2133),(770,1994)])+dy,z) for x in [0,95,170,245,320,405,490,560,610,640,675,710,741,770]] for dy,z in [(-24,333),(0,348),(0,355),(-20,372)]],True)
tube(K,[(0,2314,348),(115,2312,346),(153,2311,340),(173,2305,321),(478,2266,316),(545,2244,302),(599,2192,222)],12,6)
for x,y in [(309,2277),(605,2190)]:
    lathe(K,(x,y,495),(.25,1,0),[(0,12),(3,11),(3,9)],12)
for x in [188,287,389,490]:
    y=2270-.00043*x*x
    tube(K,[(x,y,287),(x,y-30,235),(x,y-90,181),(x,y-175,151)],5,4)


# Side marker, splitter returns, spoiler slot and side inlet vanes.
for m,dz,dx in [(K,17,4),(M,8,6)]:
    rows=[]
    for t in rng(11):
        y=-1692+t*163
        z=569+16*t
        h=dz*(.25+.75*min(1,t*5))
        rows.append([(max(out(y,z+h*u),ip(y,[(-1692,861),(-1640,883),(-1590,901),(-1529,913)]))+dx,y,z+h*u) for u in [-1,0,1]])
    grid(m,rows,True)
grid(K,[[(x,2196-.00026*x*x+d,z-.00006*x*x-(max(x-320,0)/51)**2*max(0,z-807)*.92) for x in [0,90,175,250,316,350,365,376]] for d,z in [(-9,845),(2,840),(11,813),(5,807)]],True)
for i in range(2):
    y=-2071+i*14
    grid(K,[[(x,y+1.01*(x-567)+d,193+i*49+dz) for x in [509,568,631,689,724]] for d,dz in [(-3,0),(1,8),(20,10)]])
grid(K,[[(x+dx,y,z) for x,y in [(854,-1822),(885,-1736),(899,-1640),(906,-1594)]] for z,dx in [(120,-6),(125,0),(140,2),(149,0),(156,-4)]],True)
grid(P,[[(x+dx,y,z) for x,y in [(854,-1822),(885,-1736),(899,-1640),(906,-1594)]] for z,dx in [(149,-2),(161,1),(182,1),(201,-4)]],True)

# Moulded rear corner splitters and the recessed lower panel.
grid(K,[[(x,y+dy,z+dz) for x,y,z in [(579,2184,211),(633,2156,202),(719,2068,192),(798,1960,181),(851,1850,170),(878,1700,166)]] for dy,dz in [(-10,78),(5,47),(6,28),(-13,10),(-80,0)]],True)
grid(K,[[(x,y-.00038*x*x,z) for x in [0,83,150,240,330,430,515,585]] for y,z in [(2040,139),(2140,166),(2230,217),(2270,246),(2280,296)]],True)
for x in [155,285,425,542]:
    y=2314-.00035*x*x
    grid(K,[[(x+dx,y+dy,z) for dy,z in [(0,292),(-41,226),(-114,181),(-225,136),(-340,122)]] for dx in [-6,6]],flat=True)
    for dx in [-6,6]:
        grid(K,[[(x+dx,y+dy,z) for dy,z in [(0,292),(-41,226),(-114,181),(-225,136),(-340,122)]],[(x+dx,y+dy,300) for dy in [0,-41,-114,-225,-340]]],flat=True)

# Seal the lip returns at the lower wheel-well corners.
for s in [-1,1]:
    ys=[-1640,-1610,-1594] if s<0 else [1657,1670,1700]
    grid(K,[[(x,y,z) for x,z in ([(905,194),(905,149),(898,124),(785,116)] if s<0 else [(897,239),(896,206),(869,165),(792,152)])] for y in ys])

# Blend the outer fins into the belly pan at the rear suspension.
grid(K,[[(x,y,z) for x,z in [(0,120),(535,120),(720,134),(805,158)]] for y in [1680,1830,1950]])
def ramp(p):
    x,y,z=p
    if y>1600 and z<305:
        onset=ip(abs(x),[(0,2040),(255,1990),(525,1935),(720,1760),(890,1660)])
        rz=120+max(0,y-onset)*.23
        z+=max(0,rz-z)*smooth((305-z)/95)
    return (x,y,z)
data['Body_Black']=[(m,tuple(ramp(p) for p in f),flat) for m,f,flat in data['Body_Black']]
