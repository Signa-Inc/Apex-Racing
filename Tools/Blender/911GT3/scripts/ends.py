# Cross sections in millimetres. Each aperture has its own moving rails.
def curve(keys,xs):
    a,b=map(np.array,zip(*keys))
    return spline(a,b,np.clip(xs,a[0],a[-1]))
def frontbumper():
    rows=[]
    # Front wall, duct throat, side reveal and painted corner share one loop.
    for j,(z,depth,cut,inner,recess) in enumerate([
        (117,2237,774,481,0),(122,2245,774,481,0),(135,2245,774,481,0),
        (141,2239,774,481,0),(153,2206,773,481,0),(166,2204,771,483,0),
        (175,2200,769,491,0),(184,2150,767,498,1),(200,2148,764,498,1),
        (270,2155,748,483,1),(300,2161,740,472,1),(312,2164,737,460,1),
        (319,2212,735,446,0),(329,2217,732,445,0),(345,2209,727,445,0),
        (351,2212,725,445,0),(374,2221,718,445,0),(404,2228,705,445,0),
        (416,2230,696,445,0),(422,2231,682,445,0),(438,2232,676,445,0),
        (453,2227,676,445,0),(480,2201,676,445,0),(515,2154,676,445,0)]):
        rim=edgeX(front,max(z,180))
        if z<180:rim=mix(911,edgeX(front,180),smooth((z-135)/30))
        u=smooth((z-410)/110)
        v=smooth((z-145)/125)
        # Central grille perimeter, rolled inner corner, side duct and reveal.
        xs=[0,104,210,310,382,inner-31,inner-14,inner-6,inner,inner+6,inner+12,inner+23]
        xs+=[mix(inner+23,cut-17,t) for t in [.15,.34,.52,.67,.81,.92,1]]+[cut-8,cut-3,cut]
        xs+=[mix(cut,rim,t) for t in [.022,.05,.13,.25,.39,.53,.66,.77,.86,.92,.968]]
        # Fixed final rail follows the wheel cut.
        xs[-1]=rim
        if z>=480:
            xs=[mix(x,p[0],smooth((z-455)/81)) for x,p in zip(xs,frows[0]+[fouter(t) for t in us[1:]])]
        keys=[(0,2232),(180,2224),(310,2205),(425,2178),(530,2118),(650,2043),(740,1981),(810,1918),(840,1870),(870,1795),(890,1722),(910,1640)]
        vals=curve(keys,xs)
        row=[]
        for i,(x,d) in enumerate(zip(xs,vals)):
            w=smooth((x-420)/322)
            d+=mix(depth-2232,-22*(1-v)-90*u,w)
            if j<4:
                d=curve([(0,2245),(210,2232),(400,2192),(550,2137),(700,2052),(780,1985),(835,1914),(875,1826),(898,1742),(912,1640)],[x])[0]+(depth-2245)
            elif j<=14:
                if i<=8:
                    d=depth-.00030*x*x+recess*ip(i,[(0,0),(5,0),(7,3),(8,15)])
                elif i<=21:
                    a=(x-inner)/(cut-inner)
                    sideD=1981-(cut-740)*.88-22*(1-v)
                    d=mix(2202-.00030*inner**2+min(15,(z-180)*.09),sideD,a)
                    d-=ip(i,[(9,3),(10,0),(11,3),(14,12),(17,22),(18,23),(19,19),(20,9),(21,0)])*smooth((z-150)/46)*(1-smooth((z-303)/42))
                else:d-=7*(1-v)
            if j>=12 and j<=15:
                a=smooth((x-393)/183)
                d=mix(d,vals[i]-ip(j,[(12,29),(13,22),(14,14),(15,10)]),a*(1-smooth((x-617)/143)))
                if i>=21:d=mix(d,vals[i],smooth((x-672)/45)*(1-smooth((x-755)/82)))
            if j>=16 and j<20:
                d-=ip(j,[(16,9),(17,10),(18,6),(19,0)])*smooth((x-438)/36)*(1-smooth((x-cut+22)/22))
            if i>=24 and j>=4:d=mix(d,1640+(rim-x)*(3.1+.25*v),smooth((x-(rim-42))/42))
            zz=z
            if 12<=j<=19:
                zz+=(ip(j,[(12,5),(14,19),(15,19),(16,14),(17,10),(18,6),(19,3)])*smooth((x-343)/315))*(1-smooth((x-675)/180))
            if 14<=j<=18 and i>=18:
                zz+=ip(j,[(14,0),(15,3),(16,5),(17,3),(18,1)])*smooth((i-18)/3)*(1-smooth((i-21)/5))
            row.append((x,-d,zz))
        row[-1]=(rim,front,z)
        rows.append(row)
    rows.append(frows[0]+[fouter(u) for u in us[1:]])
    def shader(i,j):
        if j<4:return K
        if j<14:return K if i<21 else P
        return P
    grid(shader,rows)
    # Continuous turn into the arch, including the dark underside.
    lip=[r[-1] for r in rows[:7]]+[(edgeX(front,180),front,180)]
    ends=[]
    for y in [-1640,-1620,-1604,-1594]:
        x=shoulder(y,180)[-1][0]
        ends.append(lip if y==-1640 else [(mix(912,x,smooth((z-135)/30)),y,z) for _,_,z in lip])
    grid(lambda i,j:K if i<4 else P,ends,True)
    base=rows[0]+[r[0] for r in ends[1:]]
    grid(K,[base,[(x*.85,mix(y,-1594,.7),119) for x,y,z in base],[(x*.82,-1594,119) for x,y,z in base]],True)
    grid(K,[ends[-1],[(570,-1594,z) for x,y,z in ends[-1]]],True)
    return rows
fb=frontbumper()
def rearbumper():
    rows=[]
    # Shared plate return. The inner rail turns into the rising channel.
    for j,(z,cut,depth) in enumerate([
        (145,814,2050),(174,813,2145),(212,811,2210),(243,809,2250),
        (270,805,2273),(309,798,2291),(334,791,2318),(351,787,2328),
        (363,784,2327),(373,781,2316),(401,775,2301),(435,765,2289),
        (503,743,2275),(534,729,2270),(550,718,2268),(562,701,2266),
        (570,677,2265),(575,663,2270),(581,657,2309),(590,653,2321),
        (613,650,2327),(640,650,2325),(662,650,2318),(684,650,2301)]):
        rim=edgeX(rear,215 if j<=3 else z)
        if z<215:rim-=9*(215-z)/70
        xs=[0,57,104,121,135,150,175,225,300,378,445,501,533,554]
        xs+=[mix(554,cut,t) for t in [.18,.37,.57,.74,.87,.94,.98,1]]
        xs+=[mix(cut,rim,t) for t in [.024,.062,.15,.29,.45,.6,.73,.84,.92,.975,1]]
        dvals=curve([(0,2326),(250,2313),(425,2285),(530,2252),(600,2215),(650,2174),(700,2114),(740,2048),(780,1961),(810,1878),(840,1790),(875,1700),(910,1600)],xs)
        row=[]
        for i,(x,d) in enumerate(zip(xs,dvals)):
            # Variable depth transition across the quarter, eased into the side panel.
            z0=z
            q=smooth((x-540)/250)
            if j<9:
                dz=ip(x,[(0,0),(400,-2),(600,-6),(730,-13),(790,-22)])
                z0=mix(z+dz,ip(j,[(0,147),(1,163),(2,191),(3,215),(4,252),(5,299),(7,351),(8,363)]),smooth((i-21)/9))
                if j==3:z0+=24*smooth((x-580)/216)*(1-smooth((i-21)/10))
                if j<7:
                    # Raised arch around the twin outlets and curved diffuser shoulders.
                    z0+=ip(j,[(0,0),(2,-9),(3,-15),(4,-4),(5,17),(6,9)])*(1-smooth((x-107)/40))
                    z0-=ip(j,[(0,0),(3,28),(5,76),(6,84)])*smooth((x-541)/121)*(1-smooth((x-662)/115))
            if 10<=j<=20:
                z0-=ip(j,[(10,0),(13,4),(14,7),(15,10),(16,12),(17,12),(18,12),(19,10),(20,4)])*smooth((x-470)/240)*(1-smooth((x-752)/145))
            flank=d+ip(z,[(140,-102),(215,-67),(320,-31),(420,-9),(520,-3),(630,0),(684,-57)])*smooth((x-584)/180)
            flank=mix(flank,1700+(rim-x)*ip(z,[(210,3.8),(500,3.3),(685,2.55)]),smooth((x-rim+79)/79))
            # The channel is modelled as a recess in a smooth convex wrap.
            # Both walls now share the same longitudinal derivative.
            w=1-smooth((x-585)/220)
            if j<9:
                ramp=depth-.00029*x*x
                if j<=6:ramp-=ip(j,[(0,0),(2,36),(3,60),(5,60),(6,24)])*(1-smooth((x-113)/34))
                if j<7:ramp-=max(0,x-560)*.12
                d=mix(ramp,flank,1-w)
                if x<=585:d=ramp
                if j<6:d-=max(0,5-j)*12*smooth((x-560)/153)*(1-smooth((x-754)/114))
                if j<4:z0+=max(0,3-j)*7*smooth((x-540)/185)*(1-smooth((x-780)/120))
                if j==3:z0=mix(z0,215+24*(1-smooth((x-798)/97)),smooth((x-702)/96))
                if j==4:z0=max(z0,254)
                if j==5:z0=max(z0,269)
                if j==6:z0=max(z0,282)
            else:
                recess=ip(j,[(9,3),(10,22),(11,34),(12,48),(14,55),(16,59),(17,60),(18,14),(19,4),(20,0),(21,0),(22,0),(23,0)])
                d=flank+(min(0,depth-2326) if j>=20 else 0)*(1+.5*q)*(1-smooth((x-680)/160))
                d-=recess*(1-smooth((i-16)/6))
                if j<=17:
                    d+=min(41,.000129*x*x)*(1-smooth((x-425)/260))*(1-smooth((i-17)/4))*smooth((j-9)/2)
                    d-=3*smooth((j-9)/4)*max(0,1-abs(i-20))
            if j in [17,18,19]:
                d=mix(d,flank,smooth((i-14)/8)*.58)
            if i>=23:d=mix(d,1700+(rim-x)*3.25,smooth((x-rim+30)/30))
            row.append((x,d,z0))
        row[-1]=(rim,1700,z0 if j!=3 else 215)
        rows.append(row)
    def shader(i,j):
        if j<3 or (j<8 and i<21):return K
        if 8<=j<18 and i==21:return K
        if j==17 and i<22:return K
        return P
    # The upper valance edge is a continuous rolled reveal.
    grid(shader,rows,True)
    # Continuous four millimetre reveal on the exterior corner of the return.
    channel=rows[18][:23]+[r[22] for r in rows[17:7:-1]]
    ribbon=[]
    for i,p in enumerate(channel):
        t=(Vector(channel[min(i+1,len(channel)-1)])-Vector(channel[max(0,i-1)])).normalized()
        n=Vector((smooth((p[0]-450)/320),1-.57*smooth((p[0]-450)/320),0)).normalized()
        v=n.cross(t).normalized()*2
        ribbon.append([Vector(p)+n*2-v,Vector(p)+n*2+v])
    grid(K,ribbon,True)
    perimeter=[]
    for i in range(22):
        x,y,z=rows[6][i]
        z=ip(x,[(0,346),(105,346),(122,343),(137,329),(150,320),(490,318),(535,315),(554,310),(590,278),(628,222),(655,211),(720,205),(790,194)])
        y=ip(x,[(0,2302),(150,2300),(300,2287),(490,2248),(550,2225),(600,2192),(650,2141),(700,2080),(750,1990),(800,1898)])
        if x>652:y-=(x-652)*1.12
        perimeter.append((x,y,z))
    grid(K,[[(x,y+dy,z+dz) for x,y,z in perimeter] for dy,dz in [(-18,-16),(10,-8),(14,0),(12,7),(-8,14)]],True)
    # A swept winglet grows out of each lower corner.
    rails=[]
    for x,y,z,r in [(679,2086,264,0),(699,2082,262,12),(740,2034,256,17),(795,1939,242,19),(842,1838,228,15),(868,1750,215,7),(878,1718,212,0)]:
        rails.append([(x+a*r,y+a*r*.7,z+b*r) for a,b in [(-2,1),(.2,1),(.92,.44),(1,-.28),(.2,-.92),(-2,-1)]])
    grid(K,rails,True,loop=True)
    # The outer sill and its return end at the actual rear wheel cut.
    end=[r[-1] for r in rows[:4]]
    rims=[[(shoulder(y,215)[-1][0]-(215-z)*.12,y,z) for x,_,z in end] for y in (1657,1670,1685)]+[end]
    grid(K,rims,True)
    grid(K,[rims[0],[(565,1657,z) for x,y,z in rims[0]]])
    base=rows[0]+[r[0] for r in rims[-2::-1]]
    grid(K,[base,[(x*.86,mix(y,1657,.67),132) for x,y,z in base],[(x*.79,1657,123) for x,y,z in base]])
    return rows
rb=rearbumper()
# Curved inner returns behind the vertical cuts. Keep the seams opaque
# even where different station spacing is used above and below the wheel.
for wrap,sgn,y1 in [(fb,-1,-1594),(rb,1,1657)]:
    boundary=[row[-1] for row in wrap]
    grid(K,[[(x-32,y+sgn*31,z) for x,y,z in boundary],[(x-26,y-sgn*34,z) for x,y,z in boundary]],sgn<0)
    grid(K,[[(x-7,y,z) for x,y,z in boundary],[(x-52,y-sgn*28,z) for x,y,z in boundary]],sgn<0)
    grid(K,[[(x,y1+sgn*dy,z) for x,z in [(554,129),(782,142),(861,163),(873,201),(565,223)]] for dy in [-4,22]],sgn<0,loop=True)
    for dy in [-4,22]:
        row=[(x,y1+sgn*dy,z) for x,z in [(554,129),(782,142),(861,163),(873,201),(565,223)]]
        grid(K,[row,[(721,y1+sgn*dy,162)]*len(row)],(dy>0)==(sgn>0),loop=True)
    grid(K,[[(x,y1+sgn*dy,z) for dy in [-27,18]] for x,z in [(594,119),(614,155),(635,230)]],sgn<0)
    grid(K,[[(x,y1+sgn*dy,z) for dy in [-31,24]] for x,z in [(621,122),(648,188),(653,230)]],sgn<0)
# Undertray stops inside the wheel tubs.
box(K,(0,29,136),(1170,3300,35),both=False)
box(K,(0,24,139),(1570,1610,33),both=False)
# Rocker panels and lower floor
for k in [0]:
    rows=[]
    for y,h in intervals[2]:
        x=shoulder(y,h)[-1][0]
        flare=max(x+4,ip(y,[(-804,889),(-635,852),(-435,858),(0,874),(345,891),(568,900),(655,897),(744,883),(859,910)]))
        rows.append([(x,y,180),(x+5,y,173),(flare-6,y,155),(flare,y,144),(flare-3,y,124),(flare-22,y,117),(590,y,117)])
    grid(lambda i,j:P if i<2 else K,rows)
