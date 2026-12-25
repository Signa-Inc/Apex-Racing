# Curved window perimeter and the shoulder meet along the 740 mm rail.
def roof():
    central=[];flank=[];active=[]
    beltrows=midrows[middle.index(join):]+[sidecol(y,z) for _,y,z in ra[1:]]
    ys=[r[0][1] for r in beltrows]
    ys[-1]=1618
    # All shoulder samples are shared with the side mesh, including the C pillar.
    def roofz(y):
        return ip(y,[(-197,1248),(-162,1263),(-90,1281),(0,1296),(100,1306),(200,1310),(300,1310),(400,1305),(500,1297),(600,1286),(700,1272),(800,1255),(900,1235),(1000,1211),(1100,1185),(1200,1158),(1300,1130),(1400,1099),(1500,1068),(1600,1034),(1700,998)])
    def sideframe(y):
        lo=ip(y,[(-548,896),(-292,895),(0,901),(200,905),(450,911),(650,921),(900,935),(1100,950),(1170,966),(1210,986)])
        hi=ip(y,[(-548,899),(-508,913),(-448,937),(-399,965),(-345,1002),(-292,1038),(-228,1079),(-162,1116),(-90,1153),(0,1186),(85,1204),(172,1210),(255,1211),(387,1204),(520,1189),(606,1175),(726,1148),(900,1104),(1050,1054),(1140,1017),(1185,990),(1210,986)])
        xl=ip(y,[(-548,739),(-300,741),(0,737),(450,722),(650,700),(900,670),(1090,641),(1185,609)])
        xh=ip(y,[(-548,738),(-448,717),(-345,691),(-228,660),(-162,641),(-90,622),(0,603),(85,591),(172,584),(387,578),(638,581),(800,583),(940,589),(1050,596),(1185,605)])
        return lo,hi,xl,xh
    for j,y in enumerate(ys):
        w=ip(y,[(join,740),(-583,720),(-508,695),(-345,647),(-228,611),(-162,587),(-90,570),(0,558),(172,541),(450,526),(650,516),(900,514),(1200,514),(1500,499),(1618,483)])
        row=[]
        for i,u in enumerate(windcols):
            x=w*u
            if j==0:p=cowl[i]
            elif y<=-162:
                t=(y-join)/(-162-join)
                yy=mix(rail(740*u),-197+35*u*u,t)
                z=mix(cowl[i][2],1248-54*u*u-12*u**6,t)+12*sin(pi*t)
                p=x,yy,z
            else:
                yy=y-35*(1-u*u)*(1-smooth((y+166)/162))
                yy+=26*(1-u*u)*smooth((y-1300)/318)
                z=roofz(yy)-(.000136+.000051*smooth((y-300)/600))*x*x-10*u**9
                p=x,yy,z
            row.append(p)
        central.append(row)
        e=row[-1];z1=e[2];base=sill(y)
        sidepath=[e]
        if -548<=y<=1190:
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
                z=mix(z1,base[2],t)-min(1,(z1-base[2])/110)*sin(pi*t)*ip(y,[(1100,37),(1270,26),(1450,13),(1618,1)])
                sidepath.append((x,y,z))
        flank.append(sidepath)
    def center(i,j):
        if j<ys.index(-162):
            if i>=13:return P
            if i>=12 or j==0 or j==ys.index(-162)-1 or (j==1 and i>10):return K
            return G
        if j>=next(i for i,v in enumerate(ys) if v>=890):
            if i>=13:return P
            if i==12 or j in (next(i for i,v in enumerate(ys) if v>=890),len(ys)-2) or (i==11 and j in (next(i for i,v in enumerate(ys) if v>=890)+1,len(ys)-3)):return K
            return G
        return P
    def lights(i,j):
        if j in active and j+1 in active and 4<=i<11:
            if i in (4,10) or j==active[0] or j==active[-1]-1 or ys[j]==484:return K
            return G
        return P
    grid(center,central)
    grid(lights,flank)
    seal=[flank[j][4] for j in active]+[flank[j][11] for j in active[::-1]]
    tube(K,seal,5,4,closed=True)
    # Interior-facing panes use a second lighter grid under the seals.
    def inner(rows):
        grid(G,[[(x*.996,y,z-3) for x,y,z in r] for r in rows],True)
    inner([r[:13:2] for r in central[1:ys.index(-162)]])
    inner([r[:13:2] for r in central[next(i for i,v in enumerate(ys) if v>=890)+1:-2:2]+[central[-2]]])
    inner([[flank[j][i] for i in [5,7,9,10]] for j in active[1:-1]])
    global inner_glazing
    inner_glazing=(central,flank)
    return central[-1]+flank[-1][1:]+sidecol(1618,346)[1:7]
rearstart=roof()

