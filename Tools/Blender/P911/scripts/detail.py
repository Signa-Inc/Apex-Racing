# Contour-mounted components. Measure depth against our newly built skin.
def frontat(x,z):
    return skin.ray_cast((x,-2600,z),(0,1,0))[0].y
def backat(x,z):
    return skin.ray_cast((x,2600,z),(0,-1,0))[0].y
def lamps_front():
    guide=[(440,410,413),(456,408,427),(490,409,445),(540,410,462),(595,410,471),(642,410,474),(690,410,473),(724,404,468),(753,399,460),(771,405,449),(777,417,437)]
    for m,pr in [(K,[(0,1),(.2,3),(.91,3),(1,1)]),(M,[(.14,4),(.45,6),(.88,5)]),(L,[(.38,8),(.66,8)]),(H,[(0,2),(.26,11),(.7,12),(1,3)])]:
        rows=[]
        for x,z0,z1 in guide:
            if m==L and x<490:continue
            y=frontat(x,423)
            rows.append([(x,y-d-1,mix(z0,z1,t)) for t,d in pr])
        grid(m,rows,True)
    # Short separator facets at the measured light guide positions.
    for i in range(12):
        x=510+i*20.8
        lo=ip(x,[(u,v) for u,v,w in guide])
        hi=ip(x,[(u,w) for u,v,w in guide])
        grid(M,[[(xx,frontat(xx,423)-10.6,mix(lo,hi,t)) for t in (.26,.77)] for xx in (x-2.8,x+2.8)],True,flat=True)
    for m,h,d in [(K,17,1.9),(M,13,3.8)]:
        rows=[]
        for t in rng(12):
            y=-1636+t*142;z=564+9*t
            k=.03+.97*sqrt(max(0,1-(2*t-1)**4))
            rows.append([(out(y,z+h*k*u)+d+.4*(1-u*u),y,z+h*k*u) for u in (-1,-.5,0,.5,1)])
        grid(m,rows,True)
        for i in (0,-1):
            edge=[row[i] for row in rows]
            grid(m,[edge,[(x-5,y,z) for x,y,z in edge]],i!=0)
lamps_front()
def rear_lights():
    guide=[(0,736,755),(90,735,754),(170,734,753),(245,732,751),(326,728,748),(378,726,745),(397,725,742),(402,693,741),(408,672,740),(419,657,739),(435,649,738),(460,644,737),(490,641,735),(525,640,733),(560,641,730),(595,642,727),(630,643,723),(664,645,718),(695,647,714),(723,650,709),(747,654,704),(766,658,700),(781,664,696),(791,674,693),(798,688,690)]
    for m,pr in [(K,[(0,1),(.19,3),(.81,3),(1,1)]),(T,[(.05,4),(.2,6),(.55,7),(.94,5)]),(R,[(.02,2),(.19,8),(.55,11),(.9,9),(.98,2)]),(K,[(.29,8),(.5,9),(.74,7.5)]),(M,[(.41,10),(.51,10)])]:
        rows=[]
        for x,lo,hi in guide:
            if pr[0][0]>.25 and (x<419 or x>766):continue
            row=[]
            for t,d in pr:
                z=mix(lo,hi,t)
                row.append((x,backat(x,z)+d,z))
            rows.append(row)
        grid(m,rows)
    for m,h in [(K,15),(T,11)]:
        rows=[]
        for t in rng(9):
            x=410+171*t;z=383-3*t;h=(15 if m==K else 11)*(.55+.45*min(1,(1-t)*5,t*12))
            rows.append([(x-6*u,backat(x-6*u,z+u*h)+3+(m==T)*3,z+u*h) for u in [-1,1]])
        grid(m,rows)
rear_lights()
# Louver openings and three raised painted blades follow the slope of the deck.
for j in range(3):
    rows=[]
    for x in [0,70,139,203,255,299,325,338,345]:
        y=1747+76*j-.00018*x*x
        h=1-smooth((x-286)/59)
        rows.append([(x,y+dy,hit(x,y+dy)+h*dz+1) for dy,dz in [(-24,-2),(-7,12),(10,20),(17,19),(18,14),(19,3),(44,3)]])
    grid(lambda i,j:P if i<4 else K,rows,True)
# Mirror foot, painted cap, black base and recessed reflective insert.
def mirrors():
    tube(K,[(780,-379,800),(803,-357,826),(844,-292,863)],[37,28,25],9)
    n=26
    def ring(y,w,h,z):
        row=[]
        for i in range(n):
            a=tau*i/n
            u=copysign(abs(cos(a))**.72,cos(a))
            v=copysign(abs(sin(a))**.73,sin(a))
            row.append((889+w*u,y+w*(.487*u+.032*u*u),z+h*(v*(1-.18*u)-.20*u-.105*u*u)))
        return row
    rows=[ring(*q) for q in [(-356,0,0,881),(-344,45,29,885),(-309,77,51,891),(-263,96,60,893),(-222,99,62,893),(-204,94,58,893),(-211,87,52,893)]]
    grid(lambda i,j:P if (i<13 or j>=4) else K,rows,True,part='Body_Mirrors',loop=True)
    grid(F,[rows[-1],[(889,-210,893)]*n],True,loop=True)
mirrors()
groove([[(-492,845),(-550,789),(-591,709),(-607,588),(-601,426),(-596,276),(-593,261)], [(-593,261),(-245,266),(130,278),(306,292),(407,324),(492,417),(580,565),(631,709),(613,796),(555,861)]],1)
groove([[(0,-2043),(178,-2038),(284,-2029),(358,-2010),(393,-1981),(426,-1927),(493,-1785),(555,-1597),(603,-1400),(644,-1185),(678,-953),(702,-586)]])
groove([[(462,1550),(467,1650),(481,1740),(470,1806),(435,1871),(400,1930),(396,2015)]])
groove([[(0,1941),(115,1937),(241,1928),(329,1912),(416,1902)]],r=1.8)
for m,r0,offset in [(K,1,2.1),(P,.87,5.6)]:
    rows=[]
    for t in rng(14):
        y=461+(t-.5)*204*r0
        h=40*sqrt(max(0,1-(2*t-1)**2))*r0
        rows.append([(out(y,z)+offset+dz,y,z) for z,dz in [(690-h,-1),(690-h*.55,3),(690+h*.55,4),(690+h,-1)]])
    grid(m,rows,True)
tube(P,[(out(y,692)+d,y,692) for y,d in [(372,4),(397,16),(456,21),(509,17),(543,6)]],12,8)
screentree=target(['Body_Paint','Glass_Glass','Body_Black'])
for s in [-1,1]:
    def wpt(x,y,z):return (s*x,y,hit(s*x,y,screentree)+z)
    tube(K,[wpt(x,-791+.00057*x*x,9) for x in range(30,610,44)],5,5,both=False)
    tube(K,[wpt(62,-835,6),wpt(192,-772,17),wpt(363,-700,18)],7,5,both=False)


# Fuel filler on the right wing only.
edge=[]
for j in range(33):
    a=tau*j/32
    row=[]
    for r in (74,77):
        y=-898+r*sin(a)
        w=798+r*cos(a)
        p=Vector(point(w,y))
        normal=(Vector(point(w+1,y))-p).cross(Vector(point(w,y+1))-p).normalized()
        x,y,z=p+normal*1.9
        row.append((-x,y,z))
    edge.append(row)
grid(K,edge,True,both=False)
