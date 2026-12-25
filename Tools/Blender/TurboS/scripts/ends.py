# Front lower air dam. The two holes on each side share the same rolled perimeter construction.
def frontbumper():
    rows=[]
    prof=[(145,2158),(171,2226),(186,2241),(198,2244),(221,2228),(252,2221),(265,2220),(272,2221),(282,2223),(301,2227),(348,2231),(382,2237),(404,2239),(424,2239),(444,2239),(465,2241),(482,2244),(496,2246),(509,2243),(527,2230),(550,2201)]
    keys=[(0,2239),(150,2233),(275,2219),(330,2210),(380,2197),(420,2183),(460,2164),(510,2136),(610,2073),(700,2010),(780,1961),(815,1932),(845,1885),(870,1819),(890,1744),(910,1645),(920,1589)]
    for j,(z,d) in enumerate(prof):
        if z==550:rows.append(fedge);continue
        xc=ip(z,[(144,304),(265,301),(272,314),(282,321),(382,333),(404,317),(424,293)])
        a=ip(z,[(144,457),(265,443),(272,422),(282,398),(301,386),(404,366),(424,379),(444,405),(465,449),(482,489),(496,534)])
        b=ip(z,[(144,808),(265,795),(272,819),(282,831),(424,829),(444,820),(465,808),(482,788),(496,748)])
        rim=at(front,z=z)[0]
        xs=[xc*t for t in (0,.23,.47,.68,.83,.925,.975,1)]+[mix(xc,a,t) for t in [.09,.32,.61,.89,1]]+[mix(a,b,t) for t in [.052,.135,.25,.38,.52,.65,.76,.85,.93,.975,1]]+[mix(b,rim,t) for t in [.06,.15,.25,.37,.49,.63,.75,.86,.94,1]]
        xs=[mix(x,u,smooth((z-496)/54)) for x,u in zip(xs,fx)]
        ds=spline(*zip(*keys),np.array(xs))
        row=[]
        for i,(x,v) in enumerate(zip(xs,ds)):
            depth=v+(d-2239)*(1-.69*smooth((x-280)/450))
            depth-=smooth((x-322)/120)*(1-smooth((x-765)/66))*ip(z,[(145,3),(198,9),(265,21),(385,15),(450,0),(500,20),(550,0)])
            depth=mix(depth,1618+(rim-x)*5,smooth((x-842)/(rim-842)))
            if z>=509:depth=mix(depth,-fedge[i][1],smooth((z-509)/41))
            zz=z+max(0,211-z)*.42*(1-smooth((x-380)/368))
            row.append((x,-depth,zz))
        row[-1]=at(front,z=zz)
        rows.append(row)
    def gap(i,j):return (i<7 and 7<=j<12) or (12<=i<23 and 7<=j<17)
    grid(lambda i,j:K if j<1 else P,rows,skip=gap)
    for l,r,bot,up in [(0,7,7,12),(12,23,7,17)]:
        loop=rows[bot][l:r+1]+[rows[j][r] for j in range(bot+1,up)]+rows[up][l:r+1][::-1]
        if l:loop+=[rows[j][l] for j in range(up-1,bot,-1)]
        def scaled(k,d):
            return [(mix(600 if l else 0,x,k),y+d,mix(370 if l else 341,z,k)) for x,y,z in loop]
        grid(P,[loop,scaled(.983,3),scaled(.95,14)],loop=bool(l))
        grid(K,[scaled(.95,14),scaled(.90,55),scaled(.83,142),[(594 if l else 0,-1880 if l else -2040,355)]*len(loop)],loop=bool(l))
    for z,a,b in [(310,387,794),(348,381,793),(386,370,791),(425,380,792)]:
        blades=[]
        for x in np.linspace(a,b,10):
            d=ip(x,keys)-35
            blades.append([(x,-d+dd,z+h) for dd,h in [(74,-5),(3,-3),(-2,0),(4,3),(73,5)]])
        grid(K,blades,True,loop=True,flat=True)
        for i in [0,-1]:grid(K,[blades[i],[np.mean(blades[i],axis=0)]*5],i==0,loop=True)
    for x in [289,309]:box(K,(x,-2154,343),(9,119,130))
    box(K,(0,-2182,338),(530,40,107),both=False,rad=4)
    box(M,(0,-2204,338),(513,6,98),both=False,rad=2)
    return rows
fb=frontbumper()
# Engine deck rolls into the brow just above the full width optic.
def tailtop(x):
    y=ip(x,[(0,2183),(150,2177),(275,2162),(400,2138),(460,2112),(510,2084),(560,2052),(610,2012),(660,1956),(700,1892),(740,1815),(780,1732),(815,1647),(850,1565),(895,1430)])
    z=803-.000029*x*x-5*(x/800)**6
    return x,y,z
rear_knots=sidecol(rear,346)[6:]+lower(rear)[1:]
def match_arch(z):
    return ip(z,[(v[2],v[0]) for v in reversed(rear_knots)]),rear,z
def aft():
    sx0,sy,sz=rearstart[-1]
    xs=[0,69,137,198,238,260,280,304,327,351,382,422,459,495,530,552,570,590,612,639,663,686,707,727,746,766,787,806,823,838,sx0]
    def brow(x):
        _,y,z=tailtop(x)
        t=smooth((x-710)/(sx0-710))
        return x,mix(y,sy+(sx0-x)*2.25,t),mix(z,sz+(sx0-x)*.42,t)
    edge=[brow(x) for x in xs]

    rows=[]
    for t in [0,.15,.29,.45,.59,.70,.82,.92,1]:
        row=[]
        for x,y0,z0 in rearstart:
            _,ye,ze=brow(x)
            y=mix(y0,ye,t)
            z=mix(z0,ze,t)+sin(pi*t)*ip(x,[(0,-8),(450,-10),(635,9),(740,9),(sx0,0)])
            row.append((x,y,z))
        rows.append(row)
    grid(lambda i,j:K if i<14 and j<4 else P,rows[:-1])
    # Match the lamp edge to the finer tessellation of the quarter panel.
    a=rows[-2];b=edge
    i=j=0
    while i<len(a)-1 or j<len(b)-1:
        if j==len(b)-1 or (i<len(a)-1 and a[i+1][0]<b[j+1][0]):
            grid(P,[[a[i],a[i+1]],[b[j],b[j]]]);i+=1
        else:
            grid(P,[[a[i],a[i]],[b[j],b[j+1]]]);j+=1
    # Each horizontal station is an independent bumper depth measurement.
    xp=[0,150,275,330,380,420,460,510,560,610,660,700,740,780,815,845,870,890,910,930]
    depth={
    178:[2150,2146,2141,2137,2131,2123,2116,2103,2084,2051,2017,1988,1954,1914,1860,1810,1754,1711,1665,1600],
    250:[2209,2206,2206,2219,2211,2203,2195,2182,2168,2112,2093,2064,2024,1964,1885,1803,1756,1725,1655,1600],
    380:[2264,2258,2245,2237,2228,2220,2212,2201,2184,2163,2135,2100,2055,1995,1928,1860,1815,1770,1714,1668],
    450:[2256,2252,2242,2235,2228,2222,2214,2201,2187,2167,2140,2112,2070,2014,1951,1885,1823,1771,1717,1669],
    550:[2236,2234,2228,2224,2220,2217,2213,2203,2186,2159,2121,2080,2026,1954,1882,1814,1760,1719,1680,1643],
    610:[2232,2230,2225,2222,2219,2217,2214,2207,2189,2162,2123,2081,2025,1952,1876,1804,1743,1698,1656,1619],
    650:[2287,2281,2267,2258,2248,2238,2226,2209,2187,2157,2117,2071,2008,1930,1845,1767,1704,1660,1619,1583],
    700:[2256,2250,2235,2226,2215,2205,2192,2173,2147,2113,2065,2014,1947,1863,1775,1703,1649,1609,1571,1532]}
    apr=[]
    for z in [148,177,200,222,247,264,292,333,360,374,385,402,426,450,476,533,597,616,629,641,650,663,680,700]:
        rim=match_arch(z)[0]
        xx=[x+(rim-sx0)*(x/sx0)**3 for x in xs]
        row=[]
        ds=[ip(z,list(zip(depth,col))) for col in zip(*depth.values())]
        for x,v in zip(xx,spline(xp,ds,np.array(xx))):
            y=v-37*smooth((x-546)/70)*(1-smooth((x-825)/64))*(1-smooth((z-325)/80))
            y=mix(y,1618+2.42*(rim-x),smooth((x-853)/(rim-853)))
            zz=z+max(0,249-z)*(.62-.58*smooth((x-500)/310))
            row.append((x,y,zz))
        row[-1]=match_arch(zz)
        apr.append(row)
    grid(lambda i,j:K if j<2 or (j<9 and i<16) else P,apr,True,skip=lambda i,j:17<=i<26 and 4<=j<11)
    duct=apr[4][17:27]+[r[26] for r in apr[5:11]]+apr[11][17:27][::-1]+[r[17] for r in apr[10:4:-1]]
    def mouth(k,d):
        a=[]
        for x,y,z in duct:
            u=(x-722)/119
            v=(z-324)/78
            r=(abs(u)**6+abs(v)**6)**(1/6)
            dx=109*k*u/r
            dz=74*k*v/r
            xx=718+dx-.29*dz
            y0=ip(xx,list(zip(xp,depth[380])))
            a.append((xx,y0-d-(1-v/r)*24,325+dz))
        return a
    grid(P,[duct,mouth(.94,14),mouth(.89,19)],True,loop=True)
    grid(K,[mouth(.89,19),mouth(.81,29),mouth(.67,98),[(718,1920,325)]*len(duct)],True,loop=True)
    lo=apr[-1]
    # The outer lens is built into the band. Its upper gasket shares
    # every vertex with the deck, including the swept outboard corners.
    band=[]
    for q in range(10):
        row=[]
        for (x,y,z),(u,v,w) in zip(lo,edge):
            width=ip(u,[(0,54),(422,53),(459,79),(495,81),(746,74),(766,71),(787,60),(806,41),(823,5)])
            width=min(width,(w-z)*.93)
            dz=[w-z,width,width*.89,width*.77,width*.65,min(width*.51,30),min(width*.44,26),min(width*.29,17),min(width*.08,5),0][q]
            t=1-dz/(w-z)
            dy=[0,0,-1,-1,0,1,6,9,6,0][q] if u<=806 else 0
            row.append((mix(x,u,t),mix(y,v,t)-sin(t*pi)*10*(1-smooth((x-650)/164))+dy,mix(z,w,t)))
        row[-1]=match_arch(row[-1][2])
        band.append(row)
    def shade(i,j):
        x=xs[i]
        if j==0 or x>=806:return P
        if 5<=j<=7 and x<727:return T
        if j==2 and 459<=x<766:return M
        return K
    grid(shade,band,True)
    grid(R,[[(x,y+d,z) for x,y,z in band[j][:24]] for j,d in [(5,1),(6,2),(7,3),(8,1)]],True)
    for j in [3,4]:
        grid(K,[[(x,y+d,z+h) for x,y,z in band[j][12:28]] for d,h in [(0,0),(6,3),(5,5)]],True)
    return apr+band[1:]
rb=aft()
for rows,s in [(fb,-1),(rb,1)]:
    boundary=[row[-1] for row in rows]
    grid(K,[boundary,[(x-24,y-6*s,z) for x,y,z in boundary]],s>0)
    grid(K,[[(x-16,y-20*s,z) for x,y,z in boundary],[(x-16,y+25*s,z) for x,y,z in boundary]],s>0)
    base=rows[0]
    grid(K,[base,[(x*.93,s*1618,130) for x,y,z in base],[(x*.62,s*1560,120) for x,y,z in base]],s<0)
# Trapezoidal outlets with rolled lips and dark closed bores.
for x,y in [(354,2270),(472,2253)]:
    def tip(m,prof):
        rows=[]
        for d,r in prof:
            row=[]
            for i in range(20):
                a=tau*i/20
                u=copysign(abs(cos(a))**.45,cos(a))
                v=-copysign(abs(sin(a))**.45,sin(a))
                row.append((x+r*(57*u-11*v),y+d-10*r*u,314+45*r*v))
            rows.append(row)
        grid(m,rows,loop=True)
    tip(X,[(-116,1),(-6,1),(1,.96),(3,.88),(-2,.80),(-10,.78)])
    tip(K,[(-9,.79),(-64,.72),(-66,0)])
box(K,(0,2226,552),(529,32,109),both=False,rad=5)
box(M,(0,2244,552),(516,6,99),both=False,rad=2)
