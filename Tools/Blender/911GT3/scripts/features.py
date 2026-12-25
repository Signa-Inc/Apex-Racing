run('optics.py')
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
        grid(m,[a,b],True,part='Wing',loop=True,flat=True)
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
# Lamp section terminates inside the rear shoulder, sharing its upper rail.
def tail():
    toprail=rrows[0]+[router(t) for t in us[1:]]
    low=rb[-1]
    xs=[0,80,155,230,305,375,430,449,455,465,480,500,530,560,590,620,650,675,695,710,719,725,730,734,740]+[p[0] for p in toprail[24:]]
    def xyz(x,d,z):
        y=ip(x,[(a,b) for a,b,c in toprail])
        h=ip(x,[(a,c) for a,b,c in toprail])
        k=1-smooth((x-762)/(xs[-1]-762))
        return x,y+d*k,h+(z-795)*k
    lower=[]
    for x in xs:
        f=smooth((x-449)/24)*(1-smooth((x-740)/(xs[-1]-740)))
        lower.append(xyz(x,65+13*f,734-27*f))
    # Fill the lower fascia by interpolating along a common row parameter.
    # Match the exact corner stations by joining rails with a triangle strip.
    def bridge(a,b):
        i=j=0
        while i<len(a)-1 or j<len(b)-1:
            if j==len(b)-1 or (i<len(a)-1 and a[i+1][0]<=b[j+1][0]):
                grid(P,[[a[i],a[i+1]],[b[j],b[j]]],True)
                i+=1
            else:
                grid(P,[[a[i],a[i]],[b[j],b[j+1]]],True)
                j+=1
    bridge(low,lower)
    # Backing strip with a curved smoked pocket at each outer tip.
    rows=[]
    for x,p in zip(xs,lower):
        rows.append([xyz(x,0,795),xyz(x,6,791),xyz(x,18,779),xyz(x,30,750),p])
    grid(lambda i,j:K if j<len(xs)-3 else P,rows,True)
    for m,pr in [(T,[(9,786),(21,782),(34,768),(38,757),(31,752)]),
                 (R,[(7,789),(24,784),(38,770),(41,757),(37,750),(28,749)])]:
        rails=[]
        for x in xs[:24]:
            k=sqrt(max(0,1-max(0,(x-715)/19)**2))
            rails.append([xyz(x,mix(22,d,k),mix(774,z,k)-4*(x/730)**2) for d,z in pr])
        grid(m,rails,True)
    for inset in (0,1):
        rail=[]
        for x in xs[8:-2]:
            f=smooth((x-455)/37)*(1-smooth((x-736)/55))
            rail.append([xyz(x,35+(d-35)*f,750+(z-750)*f) for d,z in ([(31,752),(53,729),(70,713),(76,707)] if not inset else [(40,748),(47,744),(50,741)])])
        grid(K,rail,True)
tail()
def decklid():
    def pt(x,t,z):
        y=mix(1640-.00031*x*x,1960-.00032*x*x,t)
        return (x,y,1019-.341*(y-1640)-.000153*x*x+z)
    xs=[0,95,170,218,237,270,337,404,445,459]
    grid(K,[[pt(x,t,z) for x in xs] for t,z in [(0,-16),(0,1),(.025,4),(.4,3),(.95,2),(1,0),(1,-48)]])
    grid(K,[[pt(459,t,z) for z in [3,-46]] for t in rng(4)],True)
    for x in [257,325,393]:
        rows=[]
        for t in [.27,.30,.39,.66,.91,.98]:
            k=smooth((t-.25)/.15)*(1-smooth((t-.90)/.10))
            rows.append([pt(x+u,t,2+z*k) for u,z in [(-9,-5),(-7,12),(-3,19),(3,19),(8,12),(9,-5)]])
        grid(K,rows)
    grid(K,[[pt(x,t,z) for x in [0,90,175,205,214]] for t,z in [(.22,1),(.235,12),(.32,14),(.34,2)]])
    grid(T,[[pt(x,t,z) for x in [0,90,175,202]] for t,z in [(.318,14),(.343,7)]])
    # Each tailpipe rolls into a blind bore. A formed shroud surrounds the pair.
    for m,pr in [(K,[(-118,52),(-12,52),(0,47),(0,39),(-68,38),(-69,0)]),(M,[(-36,53),(-4,53),(2,49),(2,43),(-6,41)])]:
        lathe(m,(60,2321,272),(0,1,0),pr,24)
    outline=[(0,341),(91,341),(111,338),(125,326),(132,309),(130,269),(121,231),(109,219),(91,215),(0,215)]
    grid(K,[[(x*k,y,277+(z-277)*k) for x,z in outline] for k,y in [(1.13,2235),(1.095,2304),(1.05,2311),(1,2313),(.965,2296),(.92,2220),(0,2218)]])
    # Curved, solid strakes joining the central ramp. Three per side.
    for x in [157,292,438]:
        rows=[]
        for y,z,h,t in [(1710,119,124,0),(1860,116,146,.24),(1990,117,185,.56),(2095,130,220,.78),(2160,152,250,.92),(2205,183,281,.98),(2240,215,298,1),(2271,296,300,1)]:
            xx=x*(.72+.28*t)
            rows.append([(xx+dx,y-.00031*xx*xx+dy,zz) for dx,dy,zz in [(-6,0,h),(-6,0,z+4),(-3,2,z),(3,2,z),(6,0,z+4),(6,0,h)]])
        grid(K,rows,True,loop=True)
        for j in [0,-1]:grid(K,[rows[j],[np.mean(rows[j],axis=0)]*6],j==0,loop=True)
decklid()
# Streamlined mirror housings.
def mirrors():
    tube(K,[(792,-418,775),(812,-390,823),(856,-336,882)], [36,29,25],10)
    def ring(y,w,h,z):
        return [(912+w*copysign(abs(cos(a))**.67,cos(a)),y+w*.115*copysign(abs(cos(a))**.67,cos(a)),z+h*(1-.18*cos(a))*copysign(abs(sin(a))**.66,sin(a))-4*cos(a)) for a in [tau*i/20 for i in range(20)]]
    rows=[ring(*q) for q in [(-424,0,0,910),(-408,43,29,914),(-355,81,53,919),(-288,101,66,915),(-242,102,65,913),(-223,96,60,913),(-229,87,51,913)]]
    # Keep one smooth normal field across the two-tone mirror shell.
    grid(lambda i,j:P if (i<10 or j==5) else K,rows,True,part='Body_Mirrors',loop=True)
    grid(F,[rows[-1],[(912,-229,913)]*20],True,loop=True)
mirrors()

