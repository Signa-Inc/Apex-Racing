# Front apron. Columns 0:7 and 12:23 bound the two intake throats.
def frontbumper():
    rows=[]
    prof=[(144,2188),(155,2214),(164,2213),(180,2191),(197,2186),(209,2176),(218,2169),(224,2165),(231,2164),(244,2163),(266,2165),(300,2170),(334,2175),(354,2178),(371,2180),(387,2181),(401,2182),(409,2183),(422,2183),(438,2179),(454,2171),(476,2150),(500,2122)]
    keys=[(0,2183),(150,2178),(275,2167),(330,2158),(380,2147),(460,2125),(510,2107),(560,2083),(610,2054),(660,2019),(700,1987),(740,1945),(780,1888),(815,1822),(845,1753),(870,1676),(890,1601),(900,1559)]
    for j,(z,d) in enumerate(prof):
        if z==500:rows.append(fedge);continue
        xc=ip(z,[(144,289),(224,281),(231,293),(244,295),(266,290),(300,274),(334,251),(354,231),(371,203),(409,203)])
        a=ip(z,[(144,440),(224,453),(231,428),(244,401),(266,385),(300,369),(354,363),(387,376),(401,397),(409,427)])
        b=ip(z,[(144,589),(224,542),(231,589),(244,632),(266,663),(300,690),(354,714),(387,726),(401,721),(409,700)])
        rim=at(front,z=z)[0]
        xs=[xc*t for t in (0,.23,.47,.68,.83,.925,.975,1)]+[mix(xc,a,t) for t in [.09,.32,.61,.89,1]]+[mix(a,b,t) for t in [.052,.135,.25,.38,.52,.65,.76,.85,.93,.975,1]]+[mix(b,rim,t) for t in [.035,.1,.2,.34,.49,.63,.75,.86,.94,1]]
        xs=[mix(x,u,smooth((z-409)/91)) for x,u in zip(xs,fx)]
        ds=spline(*zip(*keys),np.array(xs))
        row=[]
        for i,(x,v) in enumerate(zip(xs,ds)):
            depth=v+(d-2183)*(1-.73*smooth((x-280)/450))
            depth-=smooth((x-460)/175)*(1-smooth((z-248)/170))*ip(z,[(144,-2),(180,11),(218,33),(250,39),(334,17),(409,0)])
            depth=mix(depth,1588+(rim-x)*3.9,smooth((x-805)/(rim-805)))
            if z>=438:depth=mix(depth,-fedge[i][1],smooth((z-438)/62))
            zz=z
            if z<=197:zz+=max(0,178-z)*(1-smooth((x-450)/217))*.80-max(0,170-z)*.45*smooth((x-540)/250)
            row.append((x,-depth,zz))
        row[-1]=at(front,z=zz)
        rows.append(row)
    def gap(i,j):return (i<7 and 7<=j<14) or (12<=i<23 and 7<=j<17)
    grid(lambda i,j:K if j<2 and i<19 else P,rows,skip=gap)
    for l,r,bot,up in [(0,7,7,14),(12,23,7,17)]:
        loop=rows[bot][l:r+1]+[rows[j][r] for j in range(bot+1,up)]+rows[up][l:r+1][::-1]
        if l:loop+=[rows[j][l] for j in range(up-1,bot,-1)]
        def scaled(k,d):
            return [(mix(523 if l else 0,x,k),mix(y,-1940 if l else -2080,smooth(d/111))+d,mix(312,z,k)) for x,y,z in loop]
        grid(P,[loop,scaled(.983,3),scaled(.95,14)],loop=bool(l))
        grid(K,[scaled(.95,14),scaled(.90,49),scaled(.81,104),scaled(0,104)],loop=bool(l))
    for z,a,b in [(282,345,676),(345,325,711)]:
        rows2=[]
        for x in np.linspace(a,b,13):
            d=ip(x,keys)-14-25*smooth((x-430)/255)-9*(z==282)
            rows2.append([(x,-d+dd,z+h) for dd,h in [(74,-8),(3,-5),(-3,-2),(-3,3),(4,6),(73,8)]])
        grid(K,rows2,True,loop=True)
        for i in [0,-1]:grid(K,[rows2[i],[np.mean(rows2[i],axis=0)]*6],i==0,loop=True)
    box(K,(0,-2156,374),(505,59,119),both=False,rad=4)
    box(M,(0,-2187,374),(493,6,111),both=False,rad=2)
    return rows
fb=frontbumper()
# Horizontal lamp shoulder, rolled deck edge and painted retractable lid.
def tailtop(x):
    y=ip(x,[(0,2061),(125,2057),(250,2046),(325,2034),(400,2016),(470,1993),(550,1956),(620,1914),(680,1870),(725,1820),(770,1759),(800,1710),(830,1649),(865,1567)])
    z=757-.000084*x*x-14*(x/800)**6
    return x,y,z
# Keep both tessellations of the wheel cut on a common polyline.
rear_knots=sidecol(rear,328)[6:]+lower(rear)[1:]
def match_arch(z):
    return ip(z,[(v[2],v[0]) for v in reversed(rear_knots)]),rear,z
def aft():
    sx0,sy,sz=rearstart[-1]
    xs=[0,55,110,165,220,255,277,293,308,325,345,365,385,397,407,422,441,461,485,511,538,564,590,616,640,664,686,706,725,742,756,769,780,790,798,810,822,834,846,sx0]
    edge=[tailtop(x) for x in xs]
    edge=[(x,mix(y,sy+(sx0-x)*2.55,smooth((x-774)/(sx0-774))),mix(z,sz+(sx0-x)*.52,smooth((x-770)/(sx0-770)))) for x,y,z in edge]
    edge[-1]=rearstart[-1]
    rows=[]
    for t in [0,.08,.17,.27,.39,.51,.63,.74,.83,.9,.946,.978,1]:
        row=[]
        for x0,y0,z0 in rearstart:
            x=x0
            _,ye,ze=tailtop(x)
            h=1-smooth((x-305)/242)
            ye=mix(ye,sy+(sx0-x)*2.55,smooth((x-774)/(sx0-774)))
            ze=mix(ze,sz+(sx0-x)*.52,smooth((x-770)/(sx0-770)))
            y=mix(y0,ye,t)
            z=mix(z0,ze,t)+sin(pi*t)*ip(x,[(0,7),(400,4),(570,8),(740,10),(sx0,0)])
            z+=h*ip(t,[(0,0),(.27,2),(.63,-12),(.74,-15),(.83,-4),(.9,9),(.946,13),(.978,9),(1,0)])
            y+=h*ip(t,[(0,0),(.9,0),(.946,10),(.978,9),(1,0)])
            row.append((x,y,z))
        rows.append(row)
    grid(P,rows[:-1])
    # Match the lamp edge to the finer tessellation of the quarter panel.
    a=rows[-2];b=edge
    i=j=0
    while i<len(a)-1 or j<len(b)-1:
        if j==len(b)-1 or (i<len(a)-1 and a[i+1][0]<b[j+1][0]):
            grid(P,[[a[i],a[i+1]],[b[j],b[j]]]);i+=1
        else:
            grid(P,[[a[i],a[i]],[b[j],b[j+1]]]);j+=1
    sections=[(144,2042),(175,2079),(202,2107),(219,2121),(246,2134),(277,2147),(296,2157),(309,2164),(319,2166),(332,2163),(348,2156),(367,2145),(389,2142),(415,2144),(449,2151),(493,2156),(514,2157),(525,2158),(546,2157),(574,2154),(600,2150),(624,2144),(637,2138)]
    keys=[(0,2157),(150,2152),(275,2142),(330,2133),(420,2112),(510,2077),(610,2020),(700,1939),(740,1887),(780,1821),(815,1751),(845,1682),(870,1616),(895,1529)]
    apr=[]
    for z,d in sections:
        rim=match_arch(z)[0]
        xx=[x+(rim-sx0)*(x/sx0)**3 for x in xs]
        row=[]
        for i,(x,v) in enumerate(zip(xx,spline(*zip(*keys),np.array(xx)))):
            y=v+(d-2157)*(1-.62*smooth((x-480)/335))
            y-=smooth((x-525)/137)*(1-smooth((z-220)/89))*74
            if 367<=z<=514:y-=(32-.055*(514-z))*(1-smooth((x-251)/95))
            y=mix(y,1588+2.91*(rim-x),smooth((x-790)/(rim-790)))
            zz=z+(211-z)*(.96-.56*smooth((x-486)/303)) if z<211 else z
            row.append((x,y,zz))
        row[-1]=match_arch(zz)
        apr.append(row)
    grid(lambda i,j:K if j<7 and i<22 else P,apr,True)
    lo=apr[-1]
    # The upper valance curves back inward under the rear light bar.
    band=[]
    for t in [0,.09,.22,.46,.7,.88,1]:
        band.append([(mix(x,u,t),mix(y,v,t)+sin(t*pi)*(12+7*(1-smooth((x-300)/150)))*(1-smooth((x-690)/138)),mix(z,w,t)) for (x,y,z),(u,v,w) in zip(lo,edge)])
    for j,row in enumerate(band):
        row[-1]=match_arch(row[-1][2])
        if not j or j==len(band)-1:continue
        for i in range(-6,-1):
            x,y,z=row[i]
            row[i]=(x,mix(y,1588+(row[-1][0]-x)*2.55,smooth((x-785)/60)),z)
    # Match the rolled valance back to the exact side section.
    grid(P,band,True)
    rim=[r[-1] for r in apr+band[1:]]
    grid(K,[rim,[(x-24,y-12,z) for x,y,z in rim]],True)
    # A continuous inward flange bridges the independently sampled
    # bumper and rear arch right up to the shoulder.
    grid(K,[[(x-9,y+dy,z) for x,y,z in rim] for dy in [-27,28]],True)
    return apr
rb=aft()
for rows,s in [(fb,-1),(rb,1)]:
    boundary=[row[-1] for row in rows]
    grid(K,[boundary,[(x-24,y-6*s,z) for x,y,z in boundary]],s>0)
    grid(K,[[(x-16,y-20*s,z) for x,y,z in boundary],[(x-16,y+25*s,z) for x,y,z in boundary]],s>0)
    base=rows[0]
    grid(K,[base,[(x*.93,s*1588,130) for x,y,z in base],[(x*.62,s*1560,120) for x,y,z in base]],s<0)
# Four stainless rolled tips and closed sooted bores.
for x,y in [(416,2142),(503,2116)]:
    def tip(m,prof):
        grid(m,[[(x+43*r*cos(a),y+d-10*r*cos(a),251-39*r*sin(a)) for a in [tau*i/20 for i in range(20)]] for d,r in prof],loop=True)
    tip(X,[(-120,1),(-6,1),(1,.96),(3,.88),(-2,.80),(-10,.78)])
    tip(K,[(-9,.79),(-64,.72),(-66,0)])
box(K,(0,2116,458),(502,55,122),both=False,rad=5)
box(M,(0,2145,458),(490,6,111),both=False,rad=2)

