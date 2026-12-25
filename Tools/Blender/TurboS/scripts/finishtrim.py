# Door perimeter and flush handle.
groove([[(-582,892),(-663,787),(-707,677),(-716,536),(-707,380),(-693,270)],[(-693,270),(-360,276),(24,286),(220,302),(320,333),(410,416),(502,572),(574,751),(561,831),(501,908)]],1)
groove([[(0,-2148),(172,-2141),(292,-2124),(355,-2107),(387,-2086),(423,-1987),(489,-1806),(561,-1574),(620,-1350),(666,-1119),(700,-722)]])
for mat,k,d in [(K,1,2.4),(P,.92,6)]:
    rows=[]
    for t in [0,.014,.033,.08,.14,.23,.36,.53,.74,.9,.962,.987,1]:
        y=402+(t-.5)*223*k
        h=21*sqrt(max(0,1-(2*t-1)**6))*k
        rows.append([(out(y,z)+d+v,y,z) for z,v in [(723-h,0),(723,3),(723+h,0)]])
    grid(mat,rows,True)
rows=[]
for y in [-846,-810,-748,-650,-525,-395,-260,-130,0,150,300,455,574,662,727,785,822]:
    z=225+.000004*(y+680)**2+smooth((y-450)/372)*49
    rows.append([(out(y,z+h)+d,y,z+h) for h,d in [(12,-6),(-2,3),(-32,13),(-58,17),(-69,-9)]])
grid(lambda i,j:K if i==3 else P,rows)
screentree=target(['Body_Paint','Glass_Glass','Body_Black'])
for s in [-1,1]:
    def wpt(x,y,z):return (s*x,y,hit(s*x,y,screentree)+z)
    tube(K,[wpt(x,rail(x)+91,9) for x in range(30,610,44)],5,5,both=False)
    tube(K,[wpt(62,-922,6),wpt(192,-851,17),wpt(363,-775,18)],7,5,both=False)

# Fascia seam follows the curved nose beneath the lamp.
rows=[]
for x,z in [(389,581),(424,580),(469,579),(521,579),(572,580),(614,581),(655,582),(690,583),(723,584),(753,586),(779,588),(800,591),(820,594),(837,597),(851,600),(863,602)]:
    rows.append([(x,frontat(x,z+h)-2.5,z+h) for h in [-1.6,1.6]])
grid(K,rows,True)
# Circular fuel hatch on the right wing.
edge=[]
for j in range(33):
    a=tau*j/32
    row=[]
    for r in (78,81.5):
        y=-912+r*sin(a)
        w=797+r*cos(a)
        p=Vector(point(w,y))
        normal=(Vector(point(w+1,y))-p).cross(Vector(point(w,y+1))-p).normalized()
        x,y,z=p+normal*2
        row.append((-x,y,z))
    edge.append(row)
grid(K,edge,True,both=False)
