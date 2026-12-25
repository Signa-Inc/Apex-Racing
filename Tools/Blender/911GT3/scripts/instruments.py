# Driver instruments on a curved binnacle. The orange-red needles are
# opaque caliper enamel, so no instruments share the headlamp shader.
inst='Interior_Cluster'
for i in range(-2,3):
    radius=[67,51,43][abs(i)]
    x=362+[-207,-117,0,117,207][i+2]
    base=Vector((x,-356+abs(i)*12,808-abs(i)*12))
    axis=Vector((0,1,.20)).normalized()
    up=Vector((0,-.20,1)).normalized()
    right=Vector((1,0,0))
    def dial(m,pr,n=20):
        lathe(m,base,axis,[(d,r*radius) for d,r in pr],n,inst,False)
    dial(K,[(-136,1.14),(-12,1.1),(5,1.06),(6,.95),(0,0)])
    dial(M,[(4,1.05),(8,1.01),(8,.95),(4,.93)])
    def polar(t,r,d):
        return base+radius*r*(right*sin(t)+up*cos(t))+d*axis
    for j in range(25 if i==0 else 13):
        t=-2.37+4.74*j/(24 if i==0 else 12)
        grid(X,[[polar(t+a,r,8.5) for a in [-.024,.024]] for r in [.74 if j%2==0 else .83,.90]],True,inst,False,flat=True)
    t=[-1.6,.41,-.89,1.15,-.63][i+2]
    grid(C,[[polar(t+a,r,10) for a in [-q,q]] for r,q in [(.02,.84),(.78,.024)]],True,inst,False,flat=True)
    dial(M,[(8,.11),(11,.095),(11,0)],10)
# Small display, toggle bank, finned centre outlet, console and thumb pads.
box(K,(0,-363,743),(325,27,148),bk,False,rad=9)
box(A,(0,-348,747),(292,5,111),le,False)
for j in range(4):
    box(K,(0,-338,604+j*12),(273,86,6),bk,False)
for j in range(-3,4):
    box(M,(34*j,-332,675),(27,27,14),inst,False,rad=3)
    box(X,(34*j,-317,675),(14,2,2),inst,False)
for s in [-1,1]:
    lathe(M,(s*155,-341,670),(0,1,0),[(-21,17),(7,17),(9,14),(9,0)],12,inst,False)
    box(K,(362+s*104,-219,729),(46,23,48),sw,False,rad=7)
    for j in [-1,1]:
        box(M,(362+s*105,-205,729+10*j),(26,8,11),sw,False,rad=2)
    box(M,(362+s*126,-277,750),(23,11,101),sw,False,rad=4)
    for j in range(4):
        box(M,(s*66,-202+j*37,538),(22,28,8),inst,False)
# Dashboard bridge, carpeted firewall and sill liners.
box(K,(0,-659,481),(1495,262,570),bk,False)
box(K,(0,-741,803),(1340,183,76),bk,False,rad=19)
box(K,(0,685,389),(1445,149,385),bk,False)
box(K,(704,15,357),(91,1354,318),bk)
# Inner headliner and pillar faces follow the glass rails.
def line_roof():
    for m,f,flat in data['Body_Paint']+data['Body_Black']:
        if min(z for x,y,z in f)<838 or min(y for x,y,z in f)<-880 or max(y for x,y,z in f)>1590:continue
        if max(abs(x) for x,y,z in f)>765:continue
        if max(abs(x) for x,y,z in f)<532 and min(z for x,y,z in f)>1100:continue
        if m==K and min(abs(x) for x,y,z in f)>616 and len(f)==4 and math.dist(f[0],f[1])<10:continue
        data[bk].append((K,tuple((x*.993,y,z-6) for x,y,z in reversed(f)),flat))
line_roof()


grid(K,[[(x,y,zh-.000156*x*x) for x in (0,240,395,548)] for y,zh in [(-242,1160),(-128,1215),(0,1249),(230,1270),(470,1266),(670,1242),(945,1191),(1030,1165)]],True,bk)
# Cowl underside follows the curved windscreen foot.
grid(K,[[(x,rail(x)+dy,881-.00005*x*x+dz) for x in range(0,721,60)] for dy,dz in [(-37,-6),(0,-5),(30,-10),(76,-43),(114,-105)]],False,bk)

# Moulded overhang and lip above the dial cluster.
rows=[]
for j in range(19):
    a=pi*j/18
    x=362+259*cos(a)
    z=781+112*sin(a)**.67
    rows.append([(x,y+39*abs(cos(a)),z+h) for y,h in [(-542,-44),(-458,-10),(-348,3),(-326,0),(-323,-7),(-341,-12),(-445,-29)]])
grid(A,rows,False,le,False)
# A plain raised escutcheon at the wheel and on the bonnet.
def crest(p,w,down,normal,m,part):
    outline=[(-1,-.97),(0,-1.12),(1,-.97),(.85,.33),(.55,.88),(0,1.26),(-.55,.88),(-.85,.33)]
    def row(k,h):
        return [Vector(p)+Vector((u*w*k,0,0))+Vector(down)*v*w*k+Vector(normal)*h for u,v in outline]
    grid(m,[row(1,0),row(.95,2),row(0,3)],part!=sw,part,False,True)
crest((362,-206,734),16,(0,.22,-1),(0,1,.22),M,sw)
crest((0,-2013,hit(0,-2013)+1),21,(0,-.88,-.47),(0,-.47,.88),M,'Body_Rim')
lathe(A,(362,-241,727),(0,1,.22),[(30,56),(34,55),(36,52),(34,49)],24,sw,False)
lathe(K,(0,-134,558),(0,0,1),[(-26,45),(-15,36),(18,15),(61,15),(71,26),(94,31),(104,24),(106,0)],12,bk,False)
lathe(M,(0,-134,558),(0,0,1),[(21,16),(55,16),(62,17)],10,inst,False)
lathe(K,(0,-613,866),(0,1,0),[(-72,31),(-12,39),(22,38),(23,33),(21,0)],16,bk,False)
lathe(M,(0,-613,866),(0,1,0),[(23,34),(25,33),(25,31)],16,inst,False)
# Close the trim at each corner of the cowl.
grid(K,[[(x,y,z) for x,y,z in [(572,-718,859),(694,-591,856),(732,-476,857)]],[(x,y,z) for x,y,z in [(567,-607,809),(700,-455,779),(707,-360,782)]]],part=bk)

# Windscreen lower corner seal and trim below the outer dials.
box(K,(691,-476,816),(69,214,78),bk,rad=12)
box(K,(362,-411,782),(492,101,93),bk,False,rad=22)
