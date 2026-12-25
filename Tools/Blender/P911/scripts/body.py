"""Carrera section book. Coordinates in mm. The slant axis allows vertical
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
# Heights at 0,250,400,500,550,600,650,700,740,780,820,850,880.
# Last two values specify the height and width at the outer tangent.
sections=[
(-2200,[435,422,390],260,485),
(-2120,[502,491,461,433],300,575),
(-2050,[553,541,521,501,489,466],355,657),
(-2000,[581,569,554,537,526,507,477],369,705),
(-1950,[606,597,585,571,560,543,518,483],378,755),
(-1900,[629,621,612,605,596,577,550,527,495],395,780),
(-1850,[652,644,637,636,627,606,579,552,527,486],413,805),
(-1800,[673,665,659,664,659,641,614,584,561,529],418,828),
(-1750,[692,685,679,686,690,677,655,623,596,562,513],420,849),
(-1700,[710,703,697,704,714,716,695,667,639,603,557,497],422,866),
(-1650,[726,719,714,717,735,746,736,712,684,647,601,551],425,879),
(-1600,[741,735,728,732,749,773,774,752,728,692,643,599,522],420,891),
(-1550,[755,749,742,746,759,782,794,785,768,739,701,650],491,899),
(-1500,[768,762,755,758,767,791,806,807,795,772,732,684],561,905),
(-1450,[779,774,767,769,773,799,814,816,808,788,753,712],609,908),
(-1400,[791,785,778,780,784,807,823,826,819,802,771,734],646,910),
(-1300,[810,805,798,798,801,815,835,840,835,822,796,765],685,909),
(-1200,[827,822,815,813,815,820,842,850,846,834,810,780],693,908),
(-1100,[843,837,830,826,826,829,845,855,853,841,818,785],668,907),
(-1000,[859,852,843,836,836,836,846,858,855,844,817,778,714],604,905),
(-900,[873,868,858,847,844,843,846,857,855,842,810,760,659],492,902),
(-835,[876,871,856,851,849,847,846,855,853,839,802,735],449,886),
(-770,[877,872,858,854,853,849,846,853,851,835,792],501,867),
(-680,[878,874,860,855,853,849,847,850,847,828,779],541,858),
(-560,[877,874,860,855,853,850,848,847,844,822,767],552,855),
(-380,[874,872,858,855,854,853,852,850,844,822,763],558,853),
(-100,[874,872,859,857,855,853,852,851,846,825,764],568,852),
(200,[880,878,864,862,860,858,856,855,850,829,771],583,854),
(450,[887,885,879,869,866,865,863,862,858,832,778],595,858),
(650,[896,894,889,884,881,878,873,871,864,836,784],582,866),
(795,[916,914,909,904,900,896,889,880,869,841,796,745],556,879),
(870,[924,922,915,906,903,898,892,885,871,844,803,758],482,894),
(940,[930,928,919,911,906,903,896,887,872,847,811,770],544,901),
(1050,[942,940,927,916,912,906,898,890,874,852,821,787],637,902),
(1200,[960,956,945,932,920,913,904,888,872,852,826,798],688,903),
(1300,[971,962,951,941,929,914,897,879,863,844,817,787],678,903),
(1400,[974,966,956,947,928,901,883,865,848,827,798,767],640,903),
(1500,[972,963,954,935,902,881,864,846,828,805,772,735],547,897),
(1590,[962,949,931,903,876,858,842,824,805,779,740,683],462,882),
(1650,[947,933,913,880,857,841,825,807,787,758,704,600],448,862)]
def make_loft():
    w=np.arange(-280,1541,4)
    curves=[]
    for y,zs,h,b in sections:
        pts=list(zip([0,250,400,500,550,600,650,700,740,780,820,850,880],zs))
        pts=[(-x,z) for x,z in pts[2:0:-1]]+pts
        pts.append((b,h))
        if -835<=y<=870:
            recess=ip(y,[(-835,5),(-770,12),(-680,20),(-380,24),(200,41),(450,36),(650,26),(870,7)])
            pts.extend([(b-recess*.29,430),(b-recess,309),(b-recess*.77,261),(b-recess*.66,226),(b-recess*.93,171),(b-recess-18,112)])
        else:
            pts.extend([(b-5,h-84),(b-16,218),(b-36,117)] if h>=348 else [(b-16,170),(b-31,99)])
        ws,z=zip(*[(sweep(x,z),z) for x,z in pts])
        assert min(np.diff(ws))>0,(y,pts)
        a=spline(ws,z,np.clip(w,ws[0],ws[-1]))
        a[w>ws[-1]]=z[-1]-1.9*(w[w>ws[-1]]-ws[-1])
        curves.append(a)
    levels=np.arange(-2200,1645,4)
    a=np.array([spline([s[0] for s in sections],col,levels) for col in np.array(curves).T])
    for axis,sigma in [(0,14),(1,25)]:
        l=int(3*sigma)
        k=np.exp(-.5*(np.arange(-l,l+1)/sigma)**2)
        a=np.apply_along_axis(lambda v:np.convolve(np.pad(v,l,mode='reflect',reflect_type='odd'),k/k.sum(),'valid'),axis,a)
    return a
loft=make_loft()
def point(w,y):
    i,j=(w+280)/4,(y+2200)/4
    a,b=floor(i),floor(j)
    z=float(mix(mix(loft[a,b],loft[a+1,b],i-a),mix(loft[a,b+1],loft[a+1,b+1],i-a),j-b))
    return w-.68*(800-z),y,z
def at(y,x=None,z=None):
    lo,hi=-180,1480
    for i in range(23):
        w=(lo+hi)*.5
        a,_,b=point(w,y)
        if (a<x if x!=None else b>z):lo=w
        else:hi=w
    return (x,y,b) if x!=None else (a,y,z)
def rail(x):return -865+.000578*x*x
def sill(y):return at(y,x=740)
def arch(c):
    r=368
    return [at(c-r*cos(pi*t),z=328+(354 if c<0 else 351)*sin(pi*t)) for t in rng(32)]
fa=arch(-1220);ra=arch(1220)
front=-1588;rear=1588
def sidecol(y,h):
    start=sill(y)
    stop=at(y,z=h)
    a,b=[sweep(x,z) for x,_,z in (start,stop)]
    return [start]+[point(mix(a,b,t),y) for t in [.055,.119,.19,.27,.36,.46,.56,.67,.76,.83,.88,.92,.956,.984]]+[stop]
join=rail(740)
middle=[-852,-830,-795,-750,-704,-660,-615,join,-507,-456,-402,-350,-300,-237,-166,-90,0,85,172,255,325,387,446,495,538,585,638,690,738,780,813,838,852]
def lower(y):
    return [at(y,z=h) for h in [328,277,256,239,213,181,155,144]]
for path1 in [ra,fa]:
    arc=[sidecol(y,z) for _,y,z in path1]
    if path1 is ra:grid(P,arc)
    well=lower(path1[0][1])[:0:-1]+path1+lower(path1[-1][1])[1:]
    c=path1[16][1]
    def inset(p,d):
        x,y,z=p
        return x-d,c+(y-c)*.985,z-.015*max(0,z-328)
    inner=[inset(p,12) for p in well]
    inner2=[(540,y,z) for x,y,z in inner]
    grid(P,[well,inner],True)
    grid(K,[inner,inner2],True)
    grid(K,[inner2,[(540,c,118)]*len(well)],True)
    for j in [0,-1]:
        x,y,z=inner[j]
        grid(K,[[(b,y,a) for b in [533,x]] for a in [116,z+3]],j==0)
    for endpt in [well[0],well[-1]]:
        x,y,z=endpt
        box(K,(x-99,y,146),(193,32,28))
    # Arch edge rolls inward onto the black liner.
    
midrows=[sidecol(y,328)+lower(y)[1:] for y in middle]
grid(P,midrows[middle.index(join):])
grid(P,[[r[-1],(r[-1][0]-16,r[-1][1],134),(558,r[-1][1],134)] for r in midrows])
box(K,(0,0,134),(1130,3220,32),both=False)
box(K,(0,0,145),(1540,1706,26),both=False)
# Nose blends into the bumper at the 500 mm waterline.
fx=[0,68,132,188,234,265,280,294,310,327,344,360,382,408,440,478,519,561,603,641,675,701,720,736,750,767,786,805,821,837,852,866,877]
def edgefront(x):
    lo,hi=-2190,front
    for _ in range(24):
        y=(lo+hi)*.5
        if point(sweep(x,500),y)[2]<500:lo=y
        else:hi=y
    return x,y,500
fedge=[edgefront(x) for x in fx]+[at(front,z=500)]
fx.append(fedge[-1][0])
windcols=[0,.12,.24,.36,.48,.59,.69,.78,.85,.89,.92,.945,.966,.985,1]
cowl=[at(rail(740*u),x=740*u) for u in windcols]
lampN=44
def lip(a,r=1):
    return point(768+r*(149*cos(a)-28*sin(a)),-1683+175*r*sin(a))
lipring=[lip(i*tau/lampN) for i in range(lampN)]
wing_normals={}
def wing():
    border=fedge+[at(front,z=z) for z in [476,451,423,401,375,350]]+fa+lower(-852)[1:]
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
    for j,y in enumerate(range(-2100,-559,41)):
        for w in range(-50+17*(j%2),1390,43):
            v=(y+1683)/175;u=(w-768+28*v)/149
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



