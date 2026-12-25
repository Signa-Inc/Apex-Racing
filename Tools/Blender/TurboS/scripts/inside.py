# Two-piece upholstered bucket seats, separate bolsters and headrests.
le='Interior_Leather';bk='Interior_Black';sw='SteeringWheel'
def cushion(p,d,part=le,m=A,n=12,tilt=0):
    x,y,z=p;a,b,c=d
    rows=[]
    for h,k in [(-1,0),(-.98,.75),(-.81,.96),(-.45,1),(.48,1),(.84,.95),(.98,.73),(1,0)]:
        row=[]
        for i in range(n):
            t=tau*i/n
            row.append((x+a*k*copysign(abs(cos(t))**.61,cos(t)),y+b*k*copysign(abs(sin(t))**.61,sin(t))+h*tilt,z+c*h))
        rows.append(row)
    grid(m,rows,part=part,loop=True)

# Bolstered road seats with stitched centre cushions and separate headrests.
def seat():
    cushion((340,105,340),(238,263,76),n=12)
    cushion((340,351,667),(214,74,291),bk,K,12,68)
    cushion((340,290,674),(151,40,246),n=12,tilt=63)
    for s in [-1,1]:
        cushion((340+s*180,86,402),(59,217,72),n=8)
        cushion((340+s*169,266,677),(54,84,252),n=8,tilt=70)
        lathe(M,(340+s*68,399,914),(0,.12,1),[(0,9),(80,9)],8,le)
        tube(K,[(340+s*130,192,468),(340+s*134,238,667),(340+s*123,310,887)],3,5,le)
    cushion((340,397,1000),(143,77,122),n=12,tilt=11)
    for z in [542,631,720,803]:
        tube(K,[(340+x,246+.26*(z-674)+abs(x)*.06,z) for x in (-123,0,123)],2,4,le)
seat()
# Dashboard, curved top pad, console, instrument binnacle and air vents.
grid(A,[[(x,y+115*(x/730)**2,z-30*(x/730)**2) for y,z in [(-866,530),(-901,765),(-808,859),(-662,873),(-527,851),(-469,817),(-461,777),(-465,712),(-501,692),(-553,519)]] for x in [0,130,245,368,470,545,613,675,729]],True,le)
box(K,(0,-591,630),(1350,290,233),bk,False,rad=22)
box(A,(0,34,385),(238,1047,236),le,False,rad=27)
box(K,(0,-101,515),(180,518,37),bk,False,rad=13)
box(K,(0,-465,745),(340,34,130),bk,False,rad=11)
box(A,(0,-149,539),(85,112,18),le,False,rad=6)
box(K,(0,1130,600),(1350,786,359),bk,False,rad=31)
box(K,(0,25,180),(1460,2010,70),bk,False)
for y in [-374,340]:
    box(A,(712,y,565),(108,712,494),le,rad=38)
    box(K,(657,y,723),(39,557,62),bk,rad=11)
box(K,(0,-276,1141),(282,77,79),bk,False,rad=13)
box(K,(0,-242,1180),(36,37,84),bk,False)
for i in range(4):
    box(K,(591,-382,774+i*12),(129,59,6),bk)
# Left-hand drive. Steering pivot at the hub.
origins[sw]=(340,-212,774)
tube(A,[(340+171*cos(t),-212-39*sin(t),774+163*sin(t)) for t in (tau*i/36 for i in range(36))],19,8,sw,False,True)
lathe(K,origins[sw],(0,1,.22),[(-230,52),(-35,48),(-21,73),(22,74),(30,62),(34,0)],24,sw,False)
for a in [0,pi,-pi/2]:
    tube(A,[(340+j*cos(a),-212-.22*j*sin(a),774+j*sin(a)) for j in [51,100,159]],[32,20,16],8,sw,False)



# Parcel shelf, trimmed rear seatbacks and the central mirror.
box(A,(0,1154,808),(1210,806,131),le,False,rad=26)
cushion((329,970,864),(192,91,88),n=8)
box(F,(0,-236,1141),(261,5,61),bk,False,rad=2)
run('instruments.py')

# Return from the interior door panel to the base of the side glass.
pad=[]
for y,x,z in [(-592,738,893),(-508,738,895),(-325,741,895),(0,737,901),(300,730,908),(580,709,918),(775,687,927),(935,663,938),(1110,635,949)]:
    pad.append([(x-65,y,703),(x-65,y,z-22),(x-55,y,z-12),(x-15,y,z-8),(x+3,y,z)])
grid(K,pad,True,part=bk)
