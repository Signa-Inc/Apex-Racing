# Independent optical bands and the vertical air blade on the bumper flank.
def frontat(x,z):
    return skin.ray_cast((x,-2600,z),(0,1,0))[0].y
def backat(x,z):
    return skin.ray_cast((x,2600,z),(0,-1,0))[0].y
def frontguide():
    keys=[(0,-2240),(155,-2234),(275,-2221),(330,-2211),(380,-2197),(452,-2168),(510,-2139),(610,-2078),(700,-2015),(782,-1955),(820,-1920)]
    for m,pr,start in [(K,[(394,-21),(408,4),(432,6),(441,1),(444,-22)],0),(K,[(418,-10),(422,6),(471,7),(476,-17)],490),(L,[(427,8),(434,9)],506),(L,[(453,9),(461,8)],519),(H,[(418,5),(436,13),(457,13),(472,5)],498)]:
        rows=[]
        for x in np.linspace(start,787,18 if not start else 11):
            rows.append([(x,ip(x,keys)-d,z+6*smooth((x-500)/275)) for z,d in pr])
        grid(m,rows,True)
    rows=[]
    for z,b in [(260,794),(271,799),(301,796),(403,789),(440,785),(463,774),(479,753)]:
        rows.append([(b+x,ip(b+x,keys)+y,z) for x,y in [(-14,62),(-16,4),(-10,-5),(17,-9),(30,-2),(37,42)]])
    grid(K,rows,loop=True)
    for s in [0,-1]:grid(K,[rows[s],[np.mean(rows[s],axis=0)]*6],s==0,loop=True)
    for m,h,d in [(K,17,2.4),(M,5,4.6)]:
        rows=[]
        for t in rng(10):
            y=-1707+t*210;z=614+10*t
            k=.08+.92*sqrt(max(0,1-(2*t-1)**6))
            rows.append([(out(y,z+h*k*u)+dd,y,z+h*k*u) for u,dd in [(-1,-3),(-.83,d),(0,d),(.83,d),(1,-3)]])
        grid(m,rows,True)
frontguide()
# Wrap the reflector strip across the upper lip.
for m,d in [(K,5),(T,12)]:
    rows=[]
    for x,z,h in [(589,419,3),(599,412,11),(620,408,16),(657,407,17),(707,405,17),(755,401,17),(790,398,16),(818,393,14),(832,386,10),(839,381,2)]:
        y=ip(x,[(589,2176),(620,2160),(660,2135),(700,2104),(740,2061),(780,2000),(815,1932),(845,1865)])
        rows.append([(x,y+d+u+5,z+t*(h+(m==K)*3)) for t,u in [(-1,-3),(0,1),(1,-1)]])
    grid(m,rows)
# Demarcate the diffuser, including the exhaust surrounds.
rows=[]
for x,z in [(0,374),(125,374),(256,374),(385,373),(492,372),(536,370),(555,363),(572,346),(585,316),(609,241),(616,222)]:
    rows.append([(x,2266-.000231*x*x+d,z+h) for d,h in [(-53,9),(1,8),(7,1),(3,-7),(-62,-8)]])
grid(K,rows,True)
for x in [188,246]:box(K,(x,2176,268),(14,139,92),rad=4)
# 992 vertical engine cover vanes.
deck=target(['Body_Paint','Body_Black'])
for j in range(10):
    x=42+j*44
    rows=[]
    for t in [0,.46,1]:
        y=1748-.00019*x*x+t*(184-.00016*x*x)
        z=hit(x,y,deck)
        rows.append([(x+u,y,z+h) for u,h in [(-7,-12),(-6,15),(6,15),(7,-12)]])
    grid(K,rows,loop=True)
    for i in [0,-1]:grid(K,[rows[i][:2],rows[i][3:1:-1]],i==0)
# Painted wing base with a narrow neck and a separately rolled top blade.
def spoiler():
    for upper in [False,True]:
        rows=[]
        for t in [0,.16,.31,.46,.58,.67,.75,.81,.87,.92,.962,.985,1]:
            x=(681 if upper else 497)*t
            a=(1946 if upper else 1922)-87*t*t
            b=(2169 if upper else 2144)-98*t*t-(142 if upper else 60)*t**6
            h=(970 if upper else 944)-23*t*t
            if not upper:h+=13-21*t**8
            if upper:
                profile=[(0,-27),(.06,-20),(.29,-14),(.62,-8),(.91,-1),(1,0),(.99,-7),(.86,-14),(.58,-27),(.19,-36),(.03,-32)]
            else:profile=[(.01,-100),(.08,-52),(.42,-14),(.91,6),(1,-6),(.98,-28),(.91,-57),(.94,-96),(1,-148),(.01,-124)]
            rows.append([(x,mix(a,b,u),h+v) for u,v in profile])
        grid(P,rows,True,'Wing',loop=True)
        end=rows[-1]
        grid(P,[end,[np.mean(end,axis=0)]*len(end)],True,'Wing',loop=True)
    grid(T,[[(x,2170-.000214*x*x,z) for z in [958,969]] for x in [0,78,157,221]],part='Wing')
spoiler()
# Housing, gasket and angled stalk.
def mirrors():
    tube(K,[(787,-421,840),(805,-406,881),(845,-337,926)],[39,31,26],10)
    n=28
    def ring(y,w,h,z):
        row=[]
        for i in range(n):
            a=tau*i/n
            u=copysign(abs(cos(a))**.72,cos(a))
            v=copysign(abs(sin(a))**.73,sin(a))
            row.append((911+w*u,y+w*(.367*u+.025*u*u),z+h*(v*(1-.12*u)+.13*u-.105*u*u)))
        return row
    rows=[ring(*q) for q in [(-441,0,0,940),(-428,45,29,944),(-393,77,51,946),(-340,96,63,943),(-298,102,69,942),(-262,98,63,942),(-269,88,54,942)]]
    grid(lambda i,j:P if (i<14 and j<5) else K,rows,True,part='Body_Mirrors',loop=True)
    grid(F,[rows[-1],[(911,-268,942)]*n],True,loop=True)
mirrors()
