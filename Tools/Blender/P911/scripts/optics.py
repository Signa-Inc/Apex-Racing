# A rolled aperture, compressible gasket, smoked edge and a convex outer lens.
def optics():
    centre=Vector((683,-1683,673))
    normal=Vector((.34,-.6,.737)).normalized()
    def ring(r,d):
        row=[]
        for i,p in enumerate(lipring):
            a=tau*i/lampN
            plane=Vector((683+111*cos(a)+46*sin(a),-1683+175*sin(a),673-51*cos(a)+116*sin(a)))
            row.append(centre.lerp(plane.lerp(Vector(p),smooth((r-.45)/.53)),r)+normal*d)
        return row
    def shellpart(m,prof,flip=False):
        grid(m,[ring(r,d) for r,d in prof],flip,loop=True)
    shellpart(P,[(1,0),(.991,-1),(.982,-5)])
    shellpart(K,[(.982,-5),(.975,-1),(.958,-1),(.949,-4),(.93,-14),(.89,-45),(.74,-93),(.51,-123),(0,-129)])
    shellpart(M,[(.957,-2),(.952,0),(.941,-1),(.937,-5)])
    shellpart(H,[(.95,0),(.83,17),(.65,32),(.43,44),(.21,49),(0,51)])
    shellpart(M,[(.93,-13),(.906,-23),(.892,-25)])
    shellpart(P,[(.905,-22),(.889,-22)])
    # Rear wall closes the housing from the wheel well too.
    shellpart(K,[(.982,-5),(.918,-87),(.58,-137),(0,-139)],True)
    # Forward-facing projector inside the raked nacelle.
    axis=Vector((.11,-.945,.31)).normalized()
    p=Vector((682,-1657,687))
    def turn(m,prof,n=24):
        lathe(m,p,axis,prof,n)
    turn(K,[(-105,58),(-21,62),(-8,61),(0,56),(1,47),(-12,39),(-16,0)])
    turn(M,[(-38,62),(-17,63),(-12,61),(-8,57)])
    turn(X,[(-6,58),(0,55),(2,51),(2,48),(-5,45),(-15,36)])
    turn(K,[(-10,43),(-3,41),(0,38),(0,32)])
    turn(F,[(-2,36),(5,32),(11,24),(15,14),(16,0)])
    turn(H,[(0,38),(8,32),(14,24),(18,13),(19,0)])
    # Stepped annular reflector and milled lower fan, tucked under the lens.
    # Reflector bridge between the lower guides.
    rows=[]
    for t in [-1,-.82,-.67,-.44,0,.44,.67,.82,1]:
        rows.append([(671+78*t,-1725+27*t+20*t*t+d,614-12*t+18*t*t+h) for d,h in [(-9,0),(-7,6),(28,8),(54,0),(31,-6),(-6,-5)]])
    grid(M,rows,True,loop=True)
    for j in range(16):
        a=pi+(.12+j*.0475)*pi
        def facet(t,r,d):
            return centre+normal*d+Vector((111*cos(t)+46*sin(t),175*sin(t),-51*cos(t)+116*sin(t)))*r
        grid(M if j%2 else X,[[facet(t,r,d) for t in (a,a+.046*pi)] for r,d in [(.87,-22),(.81,-26),(.64,-47)]],flat=True)

    # Four small recessed collimators flank the main beam.
    for side in (-1,1):
        for level in (-1,1):
            o=Vector((681+side*57+level*10,-1670+level*57+side*24,679+level*46-side*10))
            lathe(K,o,axis,[(-78,24),(-20,19),(-6,16),(2,14),(3,0)],12)
            lathe(X,o,axis,[(0,14),(5,13),(6,10),(2,8)],12)
            lathe(L,o,axis,[(2,10),(7,10),(10,0)],12)
optics()
