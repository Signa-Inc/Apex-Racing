"""Turbo S section book. Coordinates in mm. The slant axis allows vertical
returns, nearly horizontal crowns and the lights to share one smooth patch."""
from mathutils.geometry import delaunay_2d_cdt
def sweep(x,z):return x+.68*(800-z)
def spline(t,v,q):
    t=np.array(t);v=np.array(v)
    h=np.diff(t)
    a=np.diag(2*(h[1:]+h[:-1]))+np.diag(h[1:-1],1)+np.diag(h[1:-1],-1)
    m=np.zeros_like(v,dtype=float)
    m[1:-1]=np.linalg.solve(a,6*np.diff(np.diff(v)/h))
    i=np.clip(np.searchsorted(t,q)-1,0,len(h)-1)
    u=(q-t[i])/h[i];l=1-u
    return l*v[i]+u*v[i+1]+((l**3-l)*m[i]+(u**3-u)*m[i+1])*h[i]**2/6
# Hand-faired transverse waterlines from the closed side of the 992.
# Y, crown samples, tangent height, half breadth. Hidden crowns under
# the lamps and glass are interpolated fairings, not surface projections.
sections=[
(-2310,[462,448,426],335,468),
(-2200,[550,538,516],391,534),
(-2100,[611,601,583,554,531],414,654),
(-2050,[637,628,609,587,569,549],424,714),
(-2000,[662,653,636,617,603,585,564,538],430,778),
(-1950,[685,676,662,646,635,620,601,578,557,524],432,815),
(-1900,[707,698,684,673,666,648,628,608,591,563,513],430,841),
(-1850,[727,718,706,698,696,682,665,647,625,597,554,495],414,862),
(-1800,[745,737,726,722,724,718,708,695,671,638,598,545],414,878),
(-1750,[761,754,744,742,749,752,749,736,718,686,643,588,510],412,891),
(-1700,[777,770,762,757,769,781,782,773,756,731,690,632,564],421,902),
(-1650,[792,785,778,775,786,802,811,806,792,770,734,677,614,552],440,911),
(-1600,[805,799,793,790,799,816,830,832,821,804,765,715,659,616],501,916),
(-1550,[818,812,807,803,810,826,841,846,836,820,783,743,700,666],575,919),
(-1500,[830,824,820,815,821,834,848,853,847,829,796,765,731,704],626,920),
(-1400,[851,846,844,837,839,848,859,864,860,843,817,795,772,755],693,920),
(-1300,[870,865,864,856,855,858,868,872,869,853,831,814,795,781],736,920),
(-1200,[887,882,881,872,869,870,875,878,875,860,837,820,801,787],747,920),
(-1100,[901,896,896,886,882,879,880,882,879,864,836,814,791,773],712,920),
(-1000,[913,908,907,898,893,888,885,886,882,867,833,801,770,743],641,919),
(-900,[919,914,913,907,901,896,891,888,885,869,827,788,741,688],552,918),
(-840,[920,915,914,907,904,900,894,889,886,870,826,782,719],485,907),
(-780,[919,915,912,906,903,900,896,890,887,871,826,779,697],550,893),
(-700,[918,914,910,905,903,900,896,891,888,872,827,775],612,881),
(-530,[914,911,909,906,904,903,902,900,897,875,828,779],635,876),
(-300,[913,911,910,909,907,906,905,903,897,876,828,777],633,874),
(0,[919,916,915,913,912,910,908,907,903,876,825,769],627,868),
(300,[925,921,919,917,916,914,913,912,909,870,814,743],627,859),
(500,[931,925,923,921,919,916,914,911,905,863,802,725],600,853),
(620,[933,929,927,924,921,918,916,912,901,857,797,695],478,863),
(710,[937,933,930,926,922,919,916,911,897,858,798,725,598],452,899),
(800,[941,936,933,928,925,922,919,915,897,870,834,781,703,655,548],452,942),
(900,[945,940,937,933,930,927,923,917,900,885,867,837,791,751,688],599,950),
(1000,[950,947,942,939,936,933,930,922,910,899,886,871,845,819,769],688,950),
(1100,[957,953,949,945,941,937,932,926,917,909,899,886,862,841,801],734,951),
(1200,[961,957,950,946,942,938,933,928,921,915,904,889,866,847,815],752,951),
(1300,[959,955,950,946,941,937,933,927,921,913,900,882,858,838,807],746,951),
(1400,[953,949,945,941,937,932,927,921,915,904,887,864,836,814,780],706,950),
(1500,[946,941,937,932,928,924,919,910,902,888,860,830,794,767,724],633,949),
(1550,[941,936,933,928,924,919,913,903,894,875,842,806,763,733,685],575,948),
(1600,[937,932,929,924,918,912,906,895,882,860,816,773,725,691,630],502,945),
(1650,[931,927,922,916,911,905,897,885,869,838,786,735,680,638,531],441,936),
(1710,[920,915,912,906,900,894,884,870,849,808,734,686,617,541],426,915)]
def make_loft():
    w=np.arange(-280,1541,4)
    curves=[]
    for y,zs,h,b in sections:
        pts=list(zip([0,250,400,500,550,600,650,700,740,780,820,850,880,900,930],zs))
        pts=[(-x,z) for x,z in pts[2:0:-1]]+pts
        pts.append((b,h))
        if -840<=y<=800:
            recess=ip(y,[(-840,10),(-770,12),(-680,20),(-380,24),(200,41),(450,36),(650,16),(800,14)])
            pts.extend([(b-recess*.29,391),(b-recess,309),(b-recess*.77,261),(b-recess*.66,226),(b-recess*.93,171),(b-recess-18,112)])
        else:
            pts.extend([(b-5,h-84),(b-16,218),(b-36,117)] if h>=348 else [(b-16,170),(b-31,99)])
        ws,z=zip(*[(sweep(x,z),z) for x,z in pts])
        assert min(np.diff(ws))>0,(y,pts)
        a=spline(ws,z,np.clip(w,ws[0],ws[-1]))
        a[w>ws[-1]]=z[-1]-1.9*(w[w>ws[-1]]-ws[-1])
        curves.append(a)
    levels=np.arange(-2310,1700,4)
    a=np.array([spline([s[0] for s in sections],col,levels) for col in np.array(curves).T])
    for axis,sigma in [(0,9),(1,16)]:
        l=int(3*sigma)
        k=np.exp(-.5*(np.arange(-l,l+1)/sigma)**2)
        a=np.apply_along_axis(lambda v:np.convolve(np.pad(v,l,mode='reflect',reflect_type='odd'),k/k.sum(),'valid'),axis,a)
    # Fair the crown and outer tangent over a longer distance than
    # the longitudinal bonnet lines. Keep the lamp seat on the same skin.
    for axis,sigma in [(0,13),(1,26)]:
        k=np.exp(-.5*(np.arange(-3*sigma,3*sigma+1)/sigma)**2)
        b=np.apply_along_axis(lambda v:np.convolve(np.pad(v,3*sigma,mode='edge'),k/k.sum(),'valid'),axis,a)
        f=np.clip((w[:,None]-680)/241,0,1)*np.clip((-levels[None,:]-615)/190,0,1)*np.clip((levels[None,:]+2100)/300,0,1)
        a+=(b-a)*f*f*(3-2*f)
    # Preserve the measured width above the tyre after convolution.
    return a
loft=make_loft()
def point(w,y):
    i,j=(w+280)/4,(y+2310)/4
    a,b=floor(i),floor(j)
    z=float(mix(mix(loft[a,b],loft[a+1,b],i-a),mix(loft[a,b+1],loft[a+1,b+1],i-a),j-b))
    f=exp(-((y+1220)/377)**4)*exp(-((w-985)/170)**2)
    z+=11*f
    return w-.68*(800-z),y,z
def at(y,x=None,z=None):
    lo,hi=-175,1500
    for i in range(23):
        w=(lo+hi)*.5
        a,_,b=point(w,y)
        if (a<x if x!=None else b>z):lo=w
        else:hi=w
    return (x,y,b) if x!=None else (a,y,z)
def rail(x):return -966+.000608*x*x
def sill(y):return at(y,x=740)
def arch(c):
    r=386 if c<0 else 398
    return [at(c-r*cos(pi*t),z=346+(386 if c<0 else 406)*sin(pi*t)) for t in rng(32)]
fa=arch(-1232);ra=arch(1220)
front=-1618;rear=1618
def sidecol(y,h):
    start=sill(y)
    stop=at(y,z=h)
    a,b=[sweep(x,z) for x,_,z in (start,stop)]
    return [start]+[point(mix(a,b,t),y) for t in [.055,.119,.19,.27,.36,.46,.56,.67,.76,.83,.88,.92,.956,.984]]+[stop]
join=rail(740)
middle=[-846,-819,-777,-726,-681,join,-583,-548,-508,-448,-399,-345,-292,-228,-162,-90,0,85,172,255,325,387,446,484,520,560,606,651,692,726,760,791,822]
def lower(y):
    return [at(y,z=h) for h in [346,277,256,239,213,181,155,144]]
for path1 in [ra,fa]:
    arc=[sidecol(y,z) for _,y,z in path1]
    if path1 is ra:grid(P,arc[11:])
    well=lower(path1[0][1])[:0:-1]+path1+lower(path1[-1][1])[1:]
    c=path1[16][1]
    def inset(p,d):
        x,y,z=p
        return x-d,c+(y-c)*.985,z-.015*max(0,z-346)
    inner=[inset(p,12) for p in well]
    inner2=[(540,y,z) for x,y,z in inner]
    grid(P,[well,inner],True)
    grid(K,[inner,inner2],True)
    grid(K,[[(x,y,z+4) for x,y,z in row] for row in (inner,inner2)])
    grid(K,[inner2,[(540,c,118)]*len(well)],True)
    print("arch breadth",c,[round(p[0]) for p in path1[::4]])
    for j in [0,-1]:
        x,y,z=inner[j]
        grid(K,[[(b,y,a) for b in [533,x]] for a in [116,z+3]],j==0)
    for endpt in [well[0],well[-1]]:
        x,y,z=endpt
        box(K,(x-99,y,146),(193,32,28))
    # Arch edge rolls inward onto the black liner.
    
midrows=[sidecol(y,346)+lower(y)[1:] for y in middle]
grid(P,midrows[middle.index(join):middle.index(560)+1])
grid(P,[r[16:] for r in midrows[middle.index(560):]])
run("inlet.py")
grid(P,[[r[-1],(r[-1][0]-16,r[-1][1],134),(558,r[-1][1],134)] for r in midrows])
box(K,(0,0,134),(1130,3220,32),both=False)
box(K,(0,0,145),(1540,1706,26),both=False)
# Nose blends into the bumper at the 550 mm waterline.
fx=[0,68,132,188,234,265,280,294,310,327,344,360,382,408,440,478,519,561,603,641,675,701,720,736,750,767,786,805,821,837,855,876,896]
def edgefront(x):
    lo,hi=-2290,front
    for _ in range(24):
        y=(lo+hi)*.5
        if point(sweep(x,550),y)[2]<550:lo=y
        else:hi=y
    return x,y,550
fedge=[edgefront(x) for x in fx]+[at(front,z=550)]
fx.append(fedge[-1][0])
windcols=[0,.12,.24,.36,.48,.59,.69,.78,.85,.89,.92,.945,.966,.985,1]
cowl=[at(rail(740*u),x=740*u) for u in windcols]
lampN=44
def lip(a,r=1):
    return point(756+r*(148*cos(a)-34*sin(a))-6*r*r*cos(2*a),-1711+171*r*sin(a))
lipring=[lip(i*tau/lampN) for i in range(lampN)]
wing_normals={}
def wing():
    border=fedge+[at(front,z=z) for z in [527,509,496,482,465,444,424,404,382,348]]+fa+lower(-846)[1:]
    border+=[r[-1] for r in midrows[1:middle.index(join)]]
    border+=midrows[middle.index(join)][::-1]+cowl[-2::-1]
    border+=[at(y,x=0) for y in np.linspace(rail(0),fedge[0][1],29)[1:-1]]
    pts=border+lipring
    uv=[(sweep(x,z),y) for x,y,z in pts]
    edges=[]
    for start,n in [(0,len(border)),(len(border),lampN)]:
        edges.extend([(start+k,start+(k+1)%n) for k in range(n)])
    for j in range(lampN):
        x,y,z=lip(tau*j/lampN,1.08)
        uv.append((sweep(x,z),y));pts.append((x,y,z))
    for j,y in enumerate(range(-2180,-621,40)):
        for w in range(-50+17*(j%2),1390,40):
            v=(y+1711)/171;u=(w-756+34*v)/148
            if u*u+v*v<1.18**2:continue
            if min((w-a)**2+(y-b)**2 for a,b in uv[:len(border)])<15**2:continue
            uv.append((w,y));pts.append(point(w,y))
    vs,es,fs,orig,_,_=delaunay_2d_cdt(uv,edges,[],0,.0001)
    assert all(orig),'section crossing'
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
                assert w<1500,(p,w,f,uv[:5])
                dx=Vector(point(w+2,y))-Vector(point(w-2,y))
                dy=Vector(point(w,y+2))-Vector(point(w,y-2))
                n=dx.cross(dy).normalized()
                wing_normals[p]=(s*n.x if x else 0,n.y,n.z)
wing()
run('roof.py')



