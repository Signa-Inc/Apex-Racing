# Driver instruments on a curved binnacle. The orange-red needles are
# opaque caliper enamel, so no instruments share the headlamp shader.
inst='Interior_Cluster'
for i in range(-2,3):
    radius=[60,48,38][abs(i)]
    x=340+[-201,-111,0,111,201][i+2]
    base=Vector((x,-356+abs(i)*12,824-abs(i)*12))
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
    box(K,(340+s*104,-189,776),(46,23,48),sw,False,rad=7)
    for j in [-1,1]:
        box(M,(340+s*105,-175,776+10*j),(26,8,11),sw,False,rad=2)
    box(M,(340+s*126,-247,797),(23,11,101),sw,False,rad=4)
    for j in range(4):
        box(M,(s*66,-202+j*37,538),(22,28,8),inst,False)
# Dashboard bridge, carpeted firewall and sill liners.
box(K,(0,-659,481),(1495,262,570),bk,False)
box(K,(0,-741,803),(1340,183,76),bk,False,rad=19)
box(K,(0,685,389),(1445,149,385),bk,False)
box(K,(704,15,357),(91,1354,318),bk)
# Inner headliner and pillar faces follow the glass rails.
def line_roof():
    # Offset only the structural roof faces. Do not duplicate details.
    central,flank=inner_glazing
    def lining(patch):
        grid(K,[[(x*.991,y,z-8) for x,y,z in row] for row in patch],True,bk)
    lining([row[12:] for row in central])
    lining([r[:5] for r in flank])
    lining([[r[11],r[15]] for r in flank])
    for a,b in zip(flank,flank[1:]):
        if a[0][1]<-508 or b[0][1]>1140 or a[0][1]==484:lining([a[4:12],b[4:12]])
    for j in [0,central.index(next(r for r in central if r[-1][1]==-162))-1,next(j for j,r in enumerate(central) if r[-1][1]>=890),len(central)-2]:
        lining([central[j][:13],central[j+1][:13]])

line_roof()



grid(K,[[(x,y,zh-.00019*x*x) for x in (0,240,395,509)] for y,zh in [(-177,1239),(-90,1261),(0,1276),(130,1288),(375,1286),(590,1264),(800,1234),(970,1198)]],True,bk)
# Cowl underside follows the curved windscreen foot.
grid(K,[[(x,rail(x)+dy,912-.00005*x*x+dz) for x in range(0,721,60)] for dy,dz in [(-37,-6),(0,-5),(30,-10),(76,-43),(114,-105)]],False,bk)

# Moulded overhang and lip above the dial cluster.
rows=[]
for j in range(19):
    a=pi*j/18
    x=340+259*cos(a)
    z=810+105*sin(a)**.67
    rows.append([(x,y+39*abs(cos(a)),z+h) for y,h in [(-542,-44),(-458,-10),(-348,3),(-326,0),(-323,-7),(-341,-12),(-445,-29)]])
grid(A,rows,False,le,False)
# A plain raised escutcheon at the wheel and on the bonnet.
def crest(p,w,down,normal,m,part):
    outline=[(-1,-.97),(0,-1.12),(1,-.97),(.85,.33),(.55,.88),(0,1.26),(-.55,.88),(-.85,.33)]
    def row(k,h):
        return [Vector(p)+Vector((u*w*k,0,0))+Vector(down)*v*w*k+Vector(normal)*h for u,v in outline]
    grid(m,[row(1,0),row(.95,2),row(0,3)],part!=sw,part,False,True)
crest((340,-176,781),16,(0,.22,-1),(0,1,.22),M,sw)
crest((0,-2070,hit(0,-2070)+1),28,(0,-.88,-.47),(0,-.47,.88),M,'Body_Rim')
lathe(A,(340,-212,774),(0,1,.22),[(30,56),(34,55),(36,52),(34,49)],24,sw,False)
lathe(K,(0,-134,558),(0,0,1),[(-26,45),(-15,36),(18,15),(61,15),(71,26),(94,31),(104,24),(106,0)],12,bk,False)
lathe(M,(0,-134,558),(0,0,1),[(21,16),(55,16),(62,17)],10,inst,False)
lathe(K,(0,-613,906),(0,1,0),[(-72,31),(-12,39),(22,38),(23,33),(21,0)],16,bk,False)
lathe(M,(0,-613,906),(0,1,0),[(23,34),(25,33),(25,31)],16,inst,False)
# Close the trim at each corner of the cowl.
grid(K,[[(x,y,z) for x,y,z in [(572,-718,859),(694,-591,856),(732,-476,857)]],[(x,y,z) for x,y,z in [(567,-607,809),(700,-455,779),(707,-360,782)]]],part=bk)

# Windscreen lower corner seal and trim below the outer dials.
box(K,(691,-476,816),(69,214,78),bk,rad=12)
box(K,(340,-411,782),(492,101,93),bk,False,rad=22)

# Cowl corner gussets, padded dash band and centre console rails.
grid(K,[[(x,y,z) for x,y,z in [(532,-769,891),(679,-631,886),(738,-531,890),(733,-343,888)]],[(x,y,z) for x,y,z in [(531,-570,789),(659,-439,793),(689,-357,785),(679,-290,793)]]],part=bk)
box(K,(681,-462,839),(92,241,86),bk,rad=12)
box(A,(0,-398,690),(1284,130,48),le,False,rad=9)
box(M,(0,-330,700),(1224,8,7),inst,False)
box(K,(103,-117,531),(31,406,26),bk,rad=7)
box(M,(98,-117,546),(8,412,6),inst)
tube(K,[(0,-583,906),(11,-583,921)],2,5,inst,False)
