# Curved window perimeter and the shoulder meet along the 740 mm rail.
def roof():
    central=[];flank=[];active=[]
    beltrows=midrows[middle.index(join):]+[sidecol(y,z) for _,y,z in ra[1:]]
    ys=[r[0][1] for r in beltrows]
    ys=ys[:ys.index(852)+1]+ys[ys.index(852)+3:-2:2]+[1588]
    ys=sorted(set(ys+[-185,-198,961,1120,1140,1165,1520]))
    def roofz(y):
        return ip(y,[(-210,1206),(-166,1224),(-90,1239),(0,1251),(100,1255),(200,1255),(300,1252),(400,1247),(500,1238),(600,1228),(700,1214),(800,1196),(900,1172),(961,1153),(1100,1113),(1300,1054),(1500,992),(1650,942)])
    def sideframe(y):
        lo=ip(y,[(-507,858),(-166,856),(0,858),(200,863),(450,870),(650,879),(900,895),(1080,910),(1120,918),(1140,926)])
        hi=ip(y,[(-507,861),(-456,882),(-402,906),(-350,940),(-300,969),(-237,1013),(-166,1060),(-90,1101),(0,1137),(85,1154),(172,1157),(255,1155),(387,1147),(495,1136),(638,1112),(780,1083),(940,1040),(1050,1001),(1100,973),(1120,958),(1140,930)])
        xl=ip(y,[(-507,739),(-300,734),(0,729),(450,719),(650,708),(900,682),(1050,659),(1120,639),(1140,619)])
        xh=ip(y,[(-507,737),(-456,724),(-402,713),(-350,700),(-300,688),(-237,663),(-166,643),(-90,623),(0,604),(85,592),(172,583),(387,571),(638,562),(800,560),(940,563),(1050,573),(1100,587),(1120,599),(1140,615)])
        return lo,hi,xl,xh
    for j,y in enumerate(ys):
        w=ip(y,[(join,740),(-507,689),(-456,677),(-350,655),(-237,615),(-166,581),(-90,564),(0,556),(172,546),(450,527),(650,515),(961,507),(1200,509),(1500,489),(1588,478)])
        row=[]
        for i,u in enumerate(windcols):
            x=w*u
            if j==0:p=cowl[i]
            elif y<=-166:
                t=(y-join)/(-166-join)
                yy=mix(rail(740*u),-209+43*u*u,t)
                z=mix(cowl[i][2],1205-53*u*u-8*u**6,t)+12*sin(pi*t)
                p=x,yy,z
            else:
                yy=y-43*(1-u*u)*(1-smooth((y+166)/166))
                yy+=56*(1-u*u)*smooth((y-1300)/288)
                z=roofz(yy)-(.000154+.000033*smooth((y-300)/600))*x*x-14*u**9
                p=x,yy,z
            row.append(p)
        central.append(row)
        e=row[-1];z1=e[2];base=sill(y)
        sidepath=[e]
        if -507<=y<=1140:
            lo,hi,xl,xh=sideframe(y)
            for t in [.36,.72,.92]:
                sidepath.append((mix(w,xh,t),y,mix(z1,hi,t)+sin(pi*t)*min(9,(z1-hi)*.17)))
            for t in [0,.032,.18,.41,.65,.84,.97,1]:
                sidepath.append((mix(xh,xl,t)+3*sin(pi*t),y,mix(hi,lo,t)))
            sidepath.extend([(mix(xl,740,t),y,mix(lo,base[2],t)-3*sin(pi*t)) for t in [.18,.51,.78,1]])
            active.append(j)
        else:
            for t in rng(15)[1:]:
                x=mix(w,740,t)
                z=mix(z1,base[2],t)-min(1,(z1-base[2])/110)*sin(pi*t)*ip(y,[(1100,37),(1270,26),(1450,13),(1588,1)])
                sidepath.append((x,y,z))
        flank.append(sidepath)
    def center(i,j):
        if j<ys.index(-166):
            if i>=13:return P
            if i>=12 or j==0 or j==ys.index(-166)-1 or (j==1 and i>10):return K
            return G
        if j>=ys.index(961):
            if i>=13:return P
            if i==12 or j in (ys.index(961),len(ys)-2) or (i==11 and j in (ys.index(961)+1,len(ys)-3)):return K
            return G
        return P
    def lights(i,j):
        if j in active and j+1 in active and 4<=i<11:
            if i in (4,10) or j==active[0] or j==active[-1]-1 or ys[j]==446:return K
            return G
        return P
    grid(center,central)
    grid(lights,flank)
    seal=[flank[j][4] for j in active]+[flank[j][11] for j in active[::-1]]
    tube(M,seal,4.7,5,closed=True)
    # Bridge the different station spacing on the outer haunch with a return.
    for j in range(len(ys)-1):
        a,b=ys[j:j+2]
        edge=[sill(v) for v in [a]+[r[0][1] for r in beltrows if a<r[0][1]<b]+[b]]
        grid(P,[edge,[(x-7,y,z-8) for x,y,z in edge]],True)
    return central[-1]+flank[-1][1:]+sidecol(1588,328)[1:7]
rearstart=roof()

