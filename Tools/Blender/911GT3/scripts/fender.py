# Loft the entire wing in a slanted coordinate so its steep outboard
# tangent is single valued. Stations are design curves in millimetres.
from mathutils.geometry import delaunay_2d_cdt
def sweep(x,z):return x+.68*(800-z)
def spline(t,v,q):
    # Natural cubic, evaluated on a common fine parameter lattice.
    h=np.diff(t)
    a=np.diag(2*(h[1:]+h[:-1]))+np.diag(h[1:-1],1)+np.diag(h[1:-1],-1)
    m=np.zeros_like(v,dtype=float)
    m[1:-1]=np.linalg.solve(a,6*np.diff(np.diff(v)/h))
    i=np.clip(np.searchsorted(t,q)-1,0,len(h)-1)
    r=(q-t[i])/h[i];l=1-r
    return l*v[i]+r*v[i+1]+((l**3-l)*m[i]+(r**3-r)*m[i+1])*h[i]**2/6
sections=[
(-2070,[530,512,489,457,410,343,251],720),
(-1970,[591,578,555,525,477,402,292],784),
(-1870,[635,631,620,592,554,501,423],842),
(-1820,[660,656,651,632,594,526,450],861),
(-1770,[682,678,682,671,631,581,524],878),
(-1720,[701,698,709,704,670,604,552],890),
(-1670,[719,716,730,737,702,640,610],902),
(-1620,[736,732,747,763,736,691,657],910),
(-1570,[751,747,761,786,774,730,693],916),
(-1520,[766,761,772,796,802,763,718],918),
(-1470,[779,774,782,805,811,773,736],919),
(-1400,[797,791,796,814,820,786,755],920),
(-1300,[819,813,812,824,829,800,776],921),
(-1200,[838,831,827,833,837,809,787],921),
(-1100,[854,847,840,840,843,813,786],921),
(-1000,[867,860,852,847,847,814,778],920),
(-900,[879,871,862,854,851,814,769],917),
(-800,[889,881,867,860,853,815,763],905),
(-710,[892,884,871,859,855,817,760],882),
(-620,[892,885,872,859,855,819,761],878),
(-515,[895,886,874,860,855,820,764],876)]
def make_loft():
    w=np.arange(340,1421,4)
    curves=[]
    for y,zs,xmax in sections:
        # Roll continuously from the hood through the crown into the arch.
        low=ip(y,[(-2070,210),(-1870,345),(-1770,406),(-1670,475),(-1570,536),(-1470,625),(-1370,691),(-1200,737),(-1050,705),(-950,650),(-800,466),(-600,554)])
        pts=list(zip([400,480,560,640,720,800,840],zs))
        if y<-1770:pts=pts[:5] if y<-1870 else pts[:6]
        if y>=-1770:
            za=ip(y,[(-1770,467),(-1720,499),(-1670,524),(-1620,570),(-1570,619),(-1520,659),(-1470,691),(-1400,722),(-1300,751),(-1200,763),(-1100,758),(-1000,739),(-900,713),(-800,681),(-700,640),(-600,600)])
            if xmax>884:pts.append((880,za))
            elif y>=-750:pts.append((869,654))
        pts.extend([(xmax,low),(xmax-2,max(low-97,190)),(xmax-13,130),(xmax-19,80)])
        ww,vv=zip(*[(sweep(x,z),z) for x,z in pts])
        assert min(np.diff(ww))>0,(y,pts)
        curves.append(spline(np.array(ww),np.array(vv),w))
    levels=np.arange(-2100,-479,4)
    return np.array([spline(np.array([s[0] for s in sections]),col,levels) for col in np.array(curves).T])
loft=make_loft()
# Fair adjacent curvature changes with a separable Gaussian. Extend the
# station tangents at each end to preserve the fall of the nose.
for axis,sigma in [(0,9),(1,15)]:
    distance=np.arange(-3*sigma,3*sigma+1)
    kernel=np.exp(-.5*(distance/sigma)**2)
    def fair_section(a):
        l=3*sigma
        pad=np.pad(a,l,mode='reflect',reflect_type='odd')
        return np.convolve(pad,kernel/kernel.sum(),mode='valid')
    loft=np.apply_along_axis(fair_section,axis,loft)
def wingpoint(w,y):
    i,j=(w-340)/4,(y+2100)/4
    a,b=floor(i),floor(j)
    z=mix(mix(loft[a,b],loft[a+1,b],i-a),mix(loft[a,b+1],loft[a+1,b+1],i-a),j-b)
    return (w-.68*(800-z),y,z)
def lip(a,r=1):
    return wingpoint(777+r*(144*cos(a)-29*sin(a)), -1686+166*r*sin(a))
lampN=48
lipring=[lip(tau*i/lampN) for i in range(lampN)]
wing_normals={}
def build_wing():
    i=cols.index(443)
    border=frows[0][i:]+[fouter(u) for u in us[1:]]
    border+=[(edgeX(front,z),front,z) for z in [515,480,452,440,426,411,372,350,328,315,304,279,194,180]]
    border+=[shoulder(y,180)[-1] for y in (-1620,-1604,-1594)]
    border+=[shoulder(-1594,180)[-2],shoulder(-1594,180)[-3]]
    border+=[shoulder(y,h)[-1] for y,h in fa]
    border+=shoulder(-804,180)[-3:]
    border+=[shoulder(y,180)[-1] for y in (-785,-750,-710,-674,-625)]
    border+=joinrow[::-1]+hoodrows[-1][i:][::-1]+[row[i] for row in hoodrows[-2::-1]]+[row[i] for row in frows[-2:0:-1]]
    pts=border+lipring
    uv=[(sweep(x,z),y) for x,y,z in pts]
    edges=[]
    for first,n in [(0,len(border)),(len(border),lampN)]:
        edges.extend([(first+k,first+(k+1)%n) for k in range(n)])
    # Keep a concentric support loop at the aperture, then use a staggered
    # sampling lattice that does not inherit any source mesh connectivity.
    for j in range(lampN):
        x,y,z=lip(tau*j/lampN,1.083)
        uv.append((sweep(x,z),y));pts.append((x,y,z))
    for j,y in enumerate(range(-2050,-549,36)):
        for w in range(390+15*(j%2),1360,39):
            v=(y+1686)/166;u=(w-777+29*v)/144
            if u*u+v*v<1.20**2:continue
            if min((w-a)**2+(y-b)**2 for a,b in uv[:len(border)])<16**2:continue
            uv.append((w,y));pts.append(wingpoint(w,y))
    vs,es,fs,orig,_,_=delaunay_2d_cdt(uv,edges,[],0,.0001)
    assert all(orig), 'crossed wing boundary'
    def inside(w,y,poly):
        return sum((a>y)!=(b>y) and w<x+(xx-x)*(y-a)/(b-a) for (x,a),(xx,b) in zip(poly,poly[1:]+poly[:1]))%2
    for face in fs:
        w,y=(sum(vs[k][i] for k in face)/len(face) for i in [0,1])
        if not inside(w,y,uv[:len(border)]) or inside(w,y,uv[len(border):len(border)+lampN]):continue
        f=tuple(pts[orig[idx][0]] for idx in face)
        for s in (1,-1):
            ff=tuple((round(s*x,4),round(y,4),round(z,4)) for x,y,z in (f if s==1 else f[::-1]))
            data['Body_Paint'].append((P,ff,False))
            for p in ff:
                x,y,z=p;w=sweep(abs(x),z)
                if p in wing_normals:continue
                dx=Vector(wingpoint(w+2,y))-Vector(wingpoint(w-2,y))
                dy=Vector(wingpoint(w,y+2))-Vector(wingpoint(w,y-2))
                n=dx.cross(dy).normalized()
                wing_normals[p]=(s*n.x,n.y,n.z)
build_wing()
