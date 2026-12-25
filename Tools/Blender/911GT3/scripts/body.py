# All layout curves and cross sections use millimetres.
def zref(x,y):
    # Recover small gaps at seams by sampling either side of the panel.
    z=top(x/1000,y/1000)
    if z!=None and z>.51:return 1000*z
    zz=[top((x+i)/1000,(y+j)/1000) for i,j in [(6,0),(-6,0),(0,7),(0,-7)]]
    return np.mean([q*1000 for q in zz if q and q>.49] or [840])
def bonnet(x,y):
    # Continuous crown, with the two pressed air outlets recessed below it.
    base=ip(y,[(-2120,535),(-2100,547),(-2000,602),(-1900,650),(-1800,692),(-1700,728),(-1600,761),(-1500,788),(-1400,810),(-1300,830),(-1200,846),(-1100,861),(-1000,875),(-850,889),(-680,863)])
    a=base-.000098*x*x
    val=tz(x,y,a,t=paint)
    if y<-1460 and x<390:val=a+min(1,x/380)*4
    if y<-1450 and x>=390 and y<-2000:val=mix(a,val,smooth((x-390)/60))
    return val
def lampUV(x,y):
    v=(y+1686)/165
    u=(x-696-43*v)/118
    return u*u+v*v
def deck(x,y):
    if 735<=x<=745 and -800<y<1070:
        return ip(y,[(-800,851),(-500,854),(-100,869),(350,883),(630,879),(850,872),(1050,878)])
    if y<-700 and x<530:
        z=bonnet(x,y)
        f=smooth((y-seam(-1,x)-8)/65)*(1-smooth((y+1950)/870))
        z-=f*12*smooth((x-99)/23)*(1-smooth((x-335)/46))
        return z
    z=zref(x,y)
    if -1970<y<-1400 and x>=740:
        k=(x-740)/140
        guess=ip(y,[(-1970,480),(-1870,547),(-1800,593),(-1700,716),(-1640,757),(-1600,777),(-1500,802),(-1400,817)])-k*(172+55*k)
        if abs(z-guess)>44 or z>814:z=guess
    if y>1600 and x>=740:
        guess=ip(y,[(1600,855),(1700,832),(1800,801),(1855,771)])-(x-740)*(.52+.003*(x-740))
        if abs(z-guess)>25:z=guess
    if -1640<=y<-1400 and x>=740 and x<746:
        z=ip(y,[(-1640,755),(-1590,781),(-1550,791),(-1500,802),(-1400,817)])
    if y<-1400 and 530<x<=740:
        r=lampUV(x,y)
        if r<1.38:
            v=(y+1686)/165
            z=mix(684+112*v-19*((x-696-43*v)/118)-20*(1-r),z,smooth((r-.62)/.54))
    return z
# The lateral cut of each end panel is shared with the wheel-arch patch.
front=-1640;rear=1700
def seam(s,x):
    if s<0:return ip(x,[(0,-2118),(100,-2115),(200,-2106),(300,-2090),(380,-2070),(440,-2045),(500,-2015),(560,-1982),(620,-1952),(680,-1912),(740,-1870)])
    return ip(x,[(0,2190),(150,2184),(300,2168),(450,2134),(530,2090),(600,2039),(650,1990),(700,1920),(740,1855)])
def edgez(s,x):
    return (536+11*(x/740)**2) if s<0 else (795-24*(x/740)**3)
def edgeX(y,z):
    x=side(y*.001,z*.001)
    if x and x>.72:return x*1000
    return ip(z,[(130,890),(350,906),(530,895),(580,871),(650,845),(700,818),(770,775)])
def yzpoint(s,x,z):
    y=end(x/1000,z/1000,s,paint)
    return y*1000 if y and y*s>1.45 else None
def XZ(s,t,z):
    y=front if s<0 else rear
    x=mix(740,edgeX(y,z),t)
    return x
cols=[0,55,98,108,119,164,218,276,330,358,382,409,443,478,510,540,568,596,625,652,678,702,722,740]
us=[0,.12,.24,.36,.48,.6,.71,.81,.9,1]
def crown(s,x,t):
    y=mix(seam(s,x),front if s<0 else rear,t)
    if s<0:
        z=deck(x,y)
        if t<.05:z=mix(edgez(s,x),z,t/.05)
        if t==1:z=deck(x,y)
        return x,y,z
    # Folded section with a narrow underside reveal and a rounded trailing edge.
    prof=[(0,0,795),(.025,4,802),(.05,3,814),(.11,-13,816),(.18,-13,851),
          (.31,21,866),(.39,31,884),(.43,30,896),(.47,22,902),(.55,0,901),
          (.61,-64,887),(.7,-135,884),(.76,-219,903),(.9,-365,938),(1,-490,995)]
    dz=ip(t,[(a,h) for a,d,h in prof])
    dy=ip(t,[(a,d) for a,d,h in prof])
    k=1-smooth((x-420)/195)
    z0=edgez(s,x)
    zend=deck(x,1700)
    if x<479:zend=983-.000155*x*x
    v=ip(t,[(0,0),(.11,.085),(.31,.24),(.47,.37),(.61,.49),(.76,.64),(.9,.84),(1,1)])
    blend=mix(z0,zend,v)+sin(pi*v)*max(0,24-(x-540)*.09)
    y=mix(mix(seam(s,x),1700,v),seam(s,x)+dy*(seam(s,x)-1700)/490,k)
    z=mix(blend,z0+(dz-795)*(1-.14*(x/545)**2),k)
    if .025<=t<=.39:
        # Fade out the undercut before the outer wing.
        f=smooth((x-351)/55)
        y=mix(y,seam(s,x)+k*ip(t,[(.025,4),(.05,5),(.11,7),(.18,10),(.31,17),(.39,23)])-(1-k)*v*(seam(s,x)-1700),f)
    z=mix(z,zend,smooth((t-.86)/.14))
    if t>=.76 and x<460:z=min(z,1000-.34*(y-1640)-.000153*x*x)
    return x,y,z
def endcap(s):
    y=front if s<0 else rear
    tr=[0,.025,.05,.11,.18,.31,.47,.61,.76,.9,1]
    if s>0:tr=[0,.025,.05,.11,.18,.31,.39,.43,.47,.55,.61,.7,.76,.9,1]
    rows=[[crown(s,x,t) for x in cols] for t in tr]
    if s>0:
        for j,x in [(2,382),(3,377),(4,358),(5,346)]:
            rows[j][10]=crown(1,x,tr[j])
            if j in (4,5):rows[j][9]=crown(1,338,tr[j])
            xx,yy,zz=rows[j][10]
            rows[j][10]=(xx,seam(1,xx)+[0,0,3,4,10,19][j],zz)
        grid(lambda i,j:K if 2<=j<=4 and i<10 else P,rows,True)
    else:
        # The opening shares its perimeter vertices with the surrounding bonnet.
        panel=[row[:13] for row in rows]
        for j,row in enumerate(panel):
            for i,(x,y,z) in enumerate(row):
                if not 1<=j<=7 or i>=12:continue
                q=1-smooth((x-362)/81)
                y=mix(y,seam(-1,x)+[0,12,25,38,47,105,117,185][j],q)
                if i in (3,9) and j in (4,5):y+=6 if j==4 else -6
                if i==3:x+=5
                if i==9:x+=3
                row[i]=(x,y,deck(x,y))
        grid(P,panel,skip=lambda i,j:j==4 and 3<=i<9)
        loop=panel[4][3:10]+panel[5][3:10][::-1]
        def inset(d,dz):
            return [(mix(x,236,d/126),mix(y,seam(-1,x)+76,d/29),z+dz) for x,y,z in loop]
        grid(K,[loop,inset(2,-2),inset(4,-11)],loop=True)
        floor=[(x,y,512+.32*(y+2024)) for x,y,z in inset(5,-29)]
        grid(K,[inset(4,-11),floor,[(236,-2024,512)]*len(loop)],loop=True,flat=True)

    # Shoulder wraps down toward the outer bumper corner.
    def outer(u):
        z=edgez(s,740)
        x=XZ(s,u,z)
        yy=mix(seam(s,740),y,u*(.55+.45*u))
        if s<0:yy=ip(x,[(740,-1870),(780,-1835),(815,-1786),(845,-1731),(edgeX(front,z),front)])
        if yy==None or (yy-y)*s<0:yy=mix(seam(s,740),y,u)
        return (x,yy if u and u<1 else (y if u else seam(s,740)),z)
    def flank(t,u):
        if not u:return crown(s,740,t)
        x,y0,z0=outer(u)
        yy=mix(y0,y,t)
        z=mix(crown(s,740,t)[2],z0,.41*u+.59*u*u)
        if s<0:
            z+=40*sin(pi*u)*sin(pi*t)
        return (x,yy,z)
    if s>0:grid(P,[[flank(t,u) for u in us] for t in tr],s>0)
    return rows,outer
frows,fouter=endcap(-1)
rrows,router=endcap(1)
# Front lid to roof and rear deck. The outermost rail is the belt line.
def arch(c,r,h):
    return [(c-r*cos(pi*t),h+r*sin(pi*t)) for t in rng(24)]
fa=arch(-1199,395,341);ra=arch(1258,399,376)
mid=[(-1640,180),(-1620,180),(-1604,180),(-1594,180)]+fa+[(-804,180),(-785,180),(-750,180),(-710,180),(-674,180),(-625,180),(-550,180),(-465,180),(-410,180),(-360,180),(-285,180),(-205,180),(-130,180),(-60,180),(10,180),(85,180),(155,180),(230,180),(300,180),(370,180),(440,180),(500,180),(542,180),(585,180),(610,180),(650,180),(700,180),(740,180),(780,180),(820,180),(845,180),(859,180)]+ra+[(1657,215),(1670,215),(1685,215),(1700,215)]
def belt(y):return (740,y,deck(740,y))
def shoulder(y,h):
    x0,_,z0=belt(y)
    guess=ip(y,[(-1640,905),(-1594,913),(-1199,920),(-804,904),(-700,865),(-570,846),(0,844),(540,846),(650,860),(750,880),(859,920),(1258,925),(1657,904),(1700,887)])
    a=side(y/1000,(h+6)/1000)
    xe=1000*a if a and a>.795 else guess
    if h>215:xe=ip(y,[(-1594,912),(-1450,918),(-1199,920),(-970,919),(-804,905),(859,918),(1000,925),(1258,925),(1500,924),(1657,908)])
    row=[]
    for t in [0,.054,.113,.18,.25,.325,.4,.476,.55,.62,.68,.735,.79,.84,.88,.915,.945,.966,.985,1]:
        z=mix(z0,h,t**1.48)
        x=side(y/1000,z/1000)
        x=1000*x if x and x>.715 else xe
        if -1610<=y<-1430 and z>525:
            # Side marker cut in the source ends inside the fender.
            x=ip(z,[(525,918),(578,901),(630,879),(690,843),(730,807),(770,765),(800,740)])+(.13*(y+1594))
            x=min(918,x)
            if z>z0-55:x=mix(740,x,smooth((z0-z)/55))
        if y<-1610 and 532<z<628:
            x=mix(edgeX(y,530),edgeX(y,630), (z-530)/100)
        if -750<y<-470 and 760<z<836:
            x=ip(z,[(760,841),(780,829),(800,816),(820,798),(836,781)])
        if z>z0-1:x=740
        elif x<740:x=740+min(18,(z0-z)*1.25)
        if -750<y<650 and 250<z<760:
            xx=side((y-28)*.001,z*.001);xx2=side((y+28)*.001,z*.001)
            if xx and xx2 and x<(xx+xx2)*500-6:x=(xx+xx2)*500
            if x<812:x=842
        if -1595<=y<-1510 and z>520:
            x=mix(740,xe,sin(pi*.5*min(1,(z0-z)/(z0-460)))**.87)
        if h>215 and z-h<26:x=mix(xe,x,smooth((z-h)/26))
        if h>215 and z-h<12:x-=min(3,3*(1-(z-h)/12))
        row.append((x,y,z))
    if h<=215 and (y<-1593 or y>1656):
        s=-1 if y<0 else 1
        z1=edgez(s,740)
        z2=deck(740,y)
        xb=edgeX(y,z1)
        if y<0 and y!=front:xb=ip(y,[(-1640,edgeX(front,z1)),(-1594,903)])
        row=[(mix(740,xb,u),y, mix(z2,z1,.41*u+.59*u*u)) for u in us]
        row += [(edgeX(y,z),y,z) for z in [mix(z1,h,t) for t in [.14,.27,.39,.5,.6,.71,.8,.88,.95,1]]]
    if y in (-1594,1657,-804,859) and h<=215:
        endh=341 if y<0 else 376
        guide=shoulder(y,endh)
        # Match both sides of the arch at the tangent.
        row=guide+[(mix(guide[-1][0],xe,t),y,mix(endh,h,t)) for t in [.3,.64,1]]
    return row
ys=list(dict.fromkeys(y for y,h in mid))
# Split a quarter panel into runs to avoid pulling full-height loops over an arch.
intervals=[mid[:4],fa,[(y,h) for y,h in mid if -804<=y<=859 and h==180],ra,mid[-4:]]
for patch in intervals:
    rows=[shoulder(y,h) for y,h in patch]
    if len(patch)!=25:
        for i,row in enumerate(rows):
            if len(row)==20:
                rows[i]=row[:16]+[tuple(mix(a,b,t) for a,b in zip(row[15],row[16])) for t in [.25,.5,.75]]+row[16:]
    # Preserve the cut edges while spacing the intermediate shoulder loops.
    rows=[[p for i,p in enumerate(row) if i not in (2,6,12,16)] for row in rows]
    if patch is intervals[2]:
        idx=patch.index((-550,180))
        joinrow=rows[idx]
        grid(P,rows[idx:])
    elif patch is intervals[-1] or patch is ra:grid(P,rows)
    # A short return closes each end of the fender onto the bumper.
    if patch is intervals[-1]:
        edge=rows[0 if patch is intervals[0] else -1]
        s=-1 if patch is intervals[0] else 1
        grid(P,[edge,[(x-12,y+10*s,z-3) for x,y,z in edge]],True)
        grid(K,[[(x-39,1649,z) for x,y,z in edge],[(x-31,1724,z) for x,y,z in edge]])
for c,r,h in [(-1199,395,341),(1258,399,376)]:
    path1=[shoulder(y,z)[-1] for y,z in arch(c,r,h)]
    for j in [0,-1]:
        y=path1[j][1]
        lower=shoulder(y,215 if y>1600 else 180)
        extra=[p for p in lower if p[2]<h]
        if not j:path1=extra[::-1]+path1
        else:path1+=extra
    def liner(p,d):
        x,y,z=p
        return (x-d,c+(y-c)*.973,z-.027*max(0,z-h))
    grid(K,[path1,[liner(p,8) for p in path1]],True)
    # Downturned lip and the two lower flaps bridge the liner to the floor.
    for index in (0,-1):
        x,y,z=liner(path1[index],8)
        grid(K,[[(b,y,a) for b in [564,x-13]] for a in [118,z+10]],index==0)
        grid(K,[[(570,y,a),(570,c,a)] for a in [117,z+5]],index!=0)
    grid(K,[[liner(p,8) for p in path1],[(570,y,z) for _,y,z in map(lambda p:liner(p,8),path1)]],True)
    grid(K,[[(570,y,z) for _,y,z in map(lambda p:liner(p,8),path1)],[(570,c,119)]*len(path1)],True)
# Upper centre band with curved boundaries for the front and back glass.
def surface(x,y):
    z=deck(x,y)
    if y>=rearbase(x) and x<480:z=min(z,1000-.34*(y-1640)-.000153*x*x)
    if -990<y<-565 and x<720:
        q=y+864-.00051*x*x
        if q<0:z=ip(y+.00051*x*x,[(-1030,871),(-995,876),(-900,875),(-864,882)])-.000052*x*x
        else:z=tz(x,y,887+.563*q-.000050*x*x)
    if -250<y<970 and x<550:
        zz=ip(y,[(-250,1186),(-200,1208),(-155,1228),(-100,1245),(0,1265),(100,1278),(200,1284),(300,1285),(400,1282),(500,1276),(600,1267),(700,1254),(800,1238),(900,1221),(970,1204)])-.00012*x*x-.00000000024*x**4
        if abs(zz-z)>11:z=zz
    return (x,y,z)
def band(a,b,n,mat=P):
    rows=[]
    for t in rng(n):
        row=[]
        for x in cols:
            y=mix(a(x),b(x),t)
            row.append(surface(x,y))
        rows.append(row)
    grid(mat,[row[:13] for row in rows])
    return rows
# Glass patches are bounded by parametric rails, independent of reference tessellation.
def rail(x):return -866+.00051*x*x
def roof(x):return -174+.00019*x*x
def rearwin(x):return 933+.000025*x*x
def rearbase(x):return 1660-.00031*x*x
hoodrows=band(lambda x:front,rail,11)
run('fender.py')
def greenhouse():
    # Outer A pillar, cant rail and quarter light share a lateral surface.
    central=[];flank=[];beltline=[]
    opts=[(rail,roof,12,1),(roof,rearwin,18,2),(rearwin,rearbase,11,3),(rearbase,lambda x:rear,4,4)]
    for a,b,n,typ in opts:
        for j,t in enumerate(rng(n)):
            if not j and central:continue
            w={1:mix(700,577,t),2:mix(577,537,t),3:mix(537,530,t),4:mix(530,740,t)}[typ]
            points=[]
            for u in [0,.12,.24,.36,.48,.59,.69,.78,.85,.89,.92,.945,.966,.985,1]:
                x=w*u
                y=mix(a(x),b(x),t)
                points.append(surface(x,y))
            if typ==1:
                for ii,(xx,yy,zz) in enumerate(points):
                    zz2=883-xx**2*.000050+t*(368-.000110*xx**2)-28*t*t
                    points[ii]=(xx,yy,zz2)
            central.append(points)
            x1,y1,z1=points[-1]
            row=[points[-1]]
            # Sweep from roof rail through the seal and side light to the belt.
            y=y1
            base=deck(740,y)
            lo=ip(y,[(-500,850),(-300,861),(30,870),(400,881),(560,888),(750,898),(940,910),(1110,928),(1200,945),(1300,960)])
            hi=ip(y,[(-500,850),(-405,897),(-300,966),(-200,1032),(-100,1097),(0,1145),(90,1174),(180,1188),(290,1190),(410,1182),(555,1158),(700,1127),(850,1089),(980,1048),(1100,1004),(1160,973),(1190,950),(1300,960)])
            active=-500<y<1190 and hi-lo>24
            if active:
                def wx(z):return 735-.435*(z-866)-.000115*(z-925)**2-.000038*(y+50)**2
                xl=max(wx(lo),w+10)
                xh=max(w+4,wx(hi))
                xl=min(739,xl);xh=min(xl-3,xh)
                for u in [.38,.74]:
                    x=mix(w,xh,u)
                    zz=deck(x,y)
                    row.append((x,y,mix(z1,hi,u) if y<-220 else min(z1,max(hi,zz))))
                for t in [0,.035,.15,.37,.59,.79,.96,1]:
                    z=mix(hi,lo,t)
                    x=mix(xh,xl,t)+2.4*sin(pi*t)
                    row.append((x,y,z))
                row.extend([((xl+740)*.5,y,mix(lo,base,.56)),(740,y,base)])
            else:
                for u in [.1,.2,.3,.4,.5,.6,.7,.8,.86,.92,.97,1]:
                    x=mix(w,740,u)
                    row.append((x,y,mix(z1,base,u) if y<-400 else deck(x,y)))
            flank.append(row)
            beltline.append((y,active))
    def lights(i,j):
        y,a=beltline[j];yn,b=beltline[j+1]
        if a and b and 3<=i<=9:
            if i in (3,9) or 550<(y+yn)/2<640 or not beltline[j-1][1] or not beltline[j+2][1]:return K
            return G
        return P

    def glazing(i,j):
        if j<12:
            if j in (0,11) or i>=12:return K if i<13 else P
            return G
        if 30<=j<41:
            if i>=11:return P
            if j in (30,40) or i==10 or (j in (31,39) and i==9):return K
            return G
        return P
    grid(glazing,central)
    grid(lights,flank)
    frame=[q for i,q in enumerate(flank) if beltline[i][1]]
    seal=[v[3] for v in frame]+[v[10] for v in frame[::-1]]
    tube(K,seal,4.2,4,closed=True)

greenhouse()

