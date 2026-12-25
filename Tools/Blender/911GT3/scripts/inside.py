# Two-piece upholstered bucket seats, separate bolsters and harness slots.
le='Interior_Leather';bk='Interior_Black';sw='SteeringWheel'
def cushion(p,d,part=le,m=A,n=14,tilt=0):
    x,y,z=p;a,b,c=d
    rows=[]
    for h,k in [(-1,0),(-.98,.75),(-.81,.96),(-.45,1),(.48,1),(.84,.95),(.98,.73),(1,0)]:
        row=[]
        for i in range(n):
            t=tau*i/n
            row.append((x+a*k*copysign(abs(cos(t))**.61,cos(t)),y+b*k*copysign(abs(sin(t))**.61,sin(t))+h*tilt,z+c*h))
        rows.append(row)
    grid(m,rows,part=part,loop=True)
# Continuous bucket shell. Matched cutouts through both skins and rolled returns.
def bucket():
    stations=[(316,183,89),(424,224,132),(536,210,120),(668,197,93),
              (743,234,103),(784,247,95),(818,231,69),(845,204,49),
              (861,191,42),(932,157,30),(951,151,27),(990,140,21),
              (1064,117,14),(1100,99,10),(1116,76,6),(1122,45,3)]
    def shape(j,u,back=False):
        z,w,b=stations[j]
        a=abs(u)
        h=ip(a,[(0,0),(.27,.025),(.52,.12),(.72,.32),(.89,.82),(.97,1),(1,.89)])
        if j in (7,8,9,10):z+=(a-.44)*55
        if j==15:z-=6*a*a
        y=407+.275*(z-680)-b*h
        if back:y+=58-39*a**3
        elif z>969:y-=18*(1-a*a)
        return (362+w*u,y,z)
    us2=[-1,-.97,-.89,-.76,-.68,-.34,-.26,0,.26,.34,.68,.76,.89,.97,1]
    faces=[]
    for back in [False,True]:
        rows=[[shape(j,u,back) for u in us2] for j in range(len(stations))]
        faces.append(rows)
        grid(K if back else lambda i,j:K if 4<=j<=10 or i in (0,13) else A,rows,back,bk if back else le,skip=lambda i,j:7<=j<10 and (3<=i<6 or 8<=i<11))
    for i in [0,-1]:
        grid(K,[[r[i] for r in rows] for rows in faces],i==0,bk)
        grid(K,[rows[i] for rows in faces],i!=0,bk)
    for i in [3,8]:
        loop=[(7,i+1),(7,i+2),(8,i+3),(9,i+3),(10,i+2),(10,i+1),(9,i),(8,i)]
        # Bridge the four chamfered corners to the original opening.
        for back,rows in enumerate(faces):
            for a,b,c in [(1,2,(7,i+3)),(3,4,(10,i+3)),(5,6,(10,i)),(7,0,(7,i))]:
                p,q,v=[rows[j][k] for j,k in (loop[a],loop[b],c)]
                grid(K,[[p,v],[q,q]],back,bk)
        a,b=[[Vector(rows[j][k]) for j,k in loop] for rows in faces]
        centre=sum(a,Vector())/8
        rim=[centre+(p-centre)*.88-Vector((0,5,0)) for p in a]
        grid(K,[a,rim,[p+Vector((0,17,0)) for p in rim],b],loop=True,part=bk)
        # Webbing guide across the belt passage, inclined with the shoulders.
        p=rim[7].lerp(rim[6],.47)
        q=rim[2].lerp(rim[3],.47)
        v=(q-p).normalized()
        tube(K,[p-v*12,p.lerp(q,.5)-Vector((0,4,0)),q+v*12],7,8,bk)
    cushion((362,202,329),(251,287,68),n=10)
    cushion((362,351,557),(132,39,204),n=10,tilt=54)
    for s in [-1,1]:
        cushion((362+196*s,161,395),(53,222,72),n=8)
bucket()
# Dashboard, curved top pad, console, instrument binnacle and air vents.
grid(A,[[(x,y+115*(x/730)**2,z-30*(x/730)**2) for y,z in [(-866,530),(-901,765),(-808,832),(-662,851),(-527,836),(-469,803),(-461,777),(-465,712),(-501,692),(-553,519)]] for x in [0,130,245,368,470,545,613,675,729]],True,le)
box(K,(0,-591,630),(1350,290,233),bk,False,rad=22)
box(A,(0,34,385),(238,1047,236),le,False,rad=27)
box(K,(0,-101,515),(180,518,37),bk,False,rad=13)
box(K,(0,-465,745),(340,34,130),bk,False,rad=11)
box(A,(0,-149,539),(85,112,18),le,False,rad=6)
box(K,(0,1130,600),(1350,786,359),bk,False,rad=31)
box(K,(0,25,180),(1460,2010,70),bk,False)
for y in [-374,354]:
    box(A,(727,y,578),(122,712,510),le,rad=40)
    box(K,(657,y,723),(39,557,62),bk,rad=11)
box(K,(0,-215,1091),(282,77,79),bk,False,rad=13)
box(K,(0,-190,1138),(44,46,114),bk,False)
for i in range(4):
    box(K,(591,-382,727+i*12),(129,59,6),bk)
# Left-hand drive. Steering pivot at the hub.
origins[sw]=(362,-241,727)
tube(A,[(362+171*cos(t),-241-39*sin(t),727+163*sin(t)) for t in (tau*i/36 for i in range(36))],19,8,sw,False,True)
lathe(K,origins[sw],(0,1,.22),[(-230,52),(-35,48),(-21,73),(22,74),(30,62),(34,0)],24,sw,False)
for a in [0,pi,-pi/2]:
    tube(A,[(362+j*cos(a),-241-.22*j*sin(a),727+j*sin(a)) for j in [51,100,159]],[32,20,16],8,sw,False)


# Rear X brace visible between the seats.
tube(K,[(621,705,374),(611,731,831),(546,742,1072),(520,747,1124),(475,751,1156),(414,752,1165),(0,752,1165)],23,10,bk)
tube(K,[(488,737,1151),(0,711,904),(-609,719,595)],21,10,bk)
tube(K,[(516,750,1117),(586,1173,778),(585,1290,664)],21,8,bk)
tube(K,[(602,719,756),(0,709,746)],17,8,bk)
tube(K,[(487,753,1151),(487,730,1151)],24,8,bk)
tube(K,[(584,740,607),(584,699,607)],24,8,bk)
run('instruments.py')
