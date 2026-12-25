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
cushion((362,202,329),(251,287,68))
cushion((362,475,682),(236,75,361),bk,K,18,92)
cushion((362,418,665),(146,52,284),tilt=84)
cushion((362,520,1017),(132,64,118),tilt=20)
for s in [-1,1]:
    cushion((362+192*s,375,649),(62,103,278),n=10,tilt=89)
    cushion((362+196*s,161,395),(53,222,72),n=10)
    cushion((362+82*s,420,866),(54,31,26),bk,K,10)
    tube(K,[(362+82*s,420,870),(362+80*s,368,805),(362+65*s,325,639),(362+116*s,266,417)],17,6,bk)
# Dashboard, curved top pad, console, instrument binnacle and air vents.
grid(A,[[(x,y+115*(x/730)**2,z-30*(x/730)**2) for y,z in [(-945,530),(-901,765),(-808,832),(-662,851),(-527,836),(-469,803),(-461,777),(-465,712),(-501,692),(-553,519)]] for x in [0,130,245,368,470,545,613,675,729]],True,le)
box(K,(0,-591,630),(1350,290,233),bk,False,rad=22)
box(A,(0,34,385),(238,1047,236),le,False,rad=27)
box(K,(0,-101,515),(180,518,37),bk,False,rad=13)
box(K,(0,-465,745),(340,34,130),bk,False,rad=11)
box(A,(0,-160,562),(66,101,93),le,False,rad=18)
box(K,(0,1130,600),(1350,786,359),bk,False,rad=31)
box(K,(0,25,180),(1460,2010,70),bk,False)
for y in [-374,354]:
    box(A,(727,y,578),(122,712,510),le,rad=40)
    box(K,(657,y,723),(39,557,62),bk,rad=11)
box(K,(0,-215,1091),(282,77,79),bk,False,rad=13)
box(K,(0,-190,1138),(44,46,114),bk,False)
for x in [240,350,460]:
    lathe(K,(x,-464,795),(0,1,.08),[(-113,66),(0,62),(4,53),(-2,0)],18,bk,False)
for i in range(4):
    box(K,(591,-382,727+i*12),(129,59,6),bk)
# Left-hand drive. Steering pivot at the hub.
origins[sw]=(362,-241,727)
tube(A,[(362+171*cos(t),-241-39*sin(t),727+163*sin(t)) for t in (tau*i/36 for i in range(36))],19,8,sw,False,True)
lathe(K,origins[sw],(0,1,.22),[(-230,52),(-35,48),(-21,73),(22,74),(30,62),(34,0)],24,sw,False)
for a in [0,pi,-pi/2]:
    tube(A,[(362+j*cos(a),-241-.22*j*sin(a),727+j*sin(a)) for j in [51,100,159]],[32,20,16],8,sw,False)


# Rear X brace visible between the seats.
tube(K,[(561,708,475),(513,764,1083),(448,765,1140),(355,765,1155),(0,765,1155)],23,8,bk)
tube(K,[(495,780,1083),(0,843,815),(-485,894,547)],18,8,bk)
