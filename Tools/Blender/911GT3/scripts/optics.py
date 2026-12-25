# A rolled aperture, compressible gasket, smoked edge and a convex outer lens.
def optics():
    centre=Vector((696,-1686,681))
    normal=Vector((.25,-.54,.80)).normalized()
    def ring(r,d):
        row=[]
        for i,p in enumerate(lipring):
            a=tau*i/lampN
            plane=Vector((696+119*cos(a)+45*sin(a),-1686+166*sin(a),681-37*cos(a)+110*sin(a)))
            row.append(centre.lerp(plane.lerp(Vector(p),smooth((r-.45)/.53)),r)+normal*d)
        return row
    def shellpart(m,prof,flip=False):
        grid(m,[ring(r,d) for r,d in prof],flip,loop=True)
    shellpart(P,[(1,0),(.991,-1),(.982,-5)])
    shellpart(K,[(.982,-5),(.975,-1),(.958,-1),(.949,-4),(.93,-14),(.89,-45),(.74,-93),(.51,-123),(0,-129)])
    shellpart(M,[(.957,-2),(.952,0),(.941,-1),(.937,-5)])
    shellpart(H,[(.95,0),(.83,18),(.65,34),(.43,46),(.21,52),(0,54)])
    shellpart(M,[(.93,-13),(.906,-23),(.892,-25)])
    shellpart(P,[(.905,-22),(.889,-22)])
    # Rear wall closes the housing from the wheel well too.
    shellpart(K,[(.982,-5),(.918,-87),(.58,-137),(0,-139)],True)
    # Forward-facing projector inside the raked nacelle.
    axis=Vector((.11,-.945,.31)).normalized()
    p=Vector((707,-1676,695))
    def turn(m,prof,n=28):
        lathe(m,p,axis,prof,n)
    turn(K,[(-105,58),(-21,62),(-8,61),(0,56),(1,47),(-12,39),(-16,0)])
    turn(M,[(-38,62),(-17,63),(-12,61),(-8,57)])
    turn(X,[(-6,58),(0,55),(2,51),(2,48),(-5,45),(-15,36)])
    turn(K,[(-10,43),(-3,41),(0,38),(0,32)])
    turn(F,[(-2,36),(5,32),(11,24),(15,14),(16,0)])
    turn(H,[(0,38),(8,32),(14,24),(18,13),(19,0)])
    # Stepped annular reflector and milled lower fan, tucked under the lens.
    turn(M,[(-51,61),(-49,64),(-47,64),(-45,61)],24)
    for j in range(16):
        a=pi+(.12+j*.0475)*pi
        def facet(t,r,d):
            return centre+normal*d+Vector((119*cos(t)+45*sin(t),166*sin(t),-37*cos(t)+110*sin(t)))*r
        grid(M if j%2 else X,[[facet(t,r,d) for t in (a,a+.046*pi)] for r,d in [(.87,-22),(.81,-26),(.64,-47)]],flat=True)
    # The four guide blades have individual stepped reflectors and an optic strip.
    for sign in (-1,1):
        for level in (-1,1):
            o=Vector((704+sign*51+level*7,-1666+level*48+sign*6,690+level*46-sign*4))
            def blade(m,prof):
                rows=[]
                for t in [-1,-.82,-.5,0,.5,.82,1]:
                    k=sqrt(max(.02,1-max(0,(abs(t)-.77)/.23)**2))
                    rows.append([o+Vector((sign*22*t,9*t*t+sign*4*t-d+.28*h*k,h*k-3*t*level-1.6*sign*t)) for d,h in prof])
                grid(m,rows,sign>0,loop=True)
                for j in (0,-1):
                    grid(m,[rows[j],[o+Vector((sign*(24 if j else -24),9,0))]*len(prof)],(j==0)==(sign>0),loop=True)
            blade(K,[(-86,-11),(0,-13),(5,-9),(5,9),(-2,13),(-86,11)])
            blade(X,[(4,-9),(8,-8),(9,-5),(9,5),(7,8),(4,9)])
            blade(L,[(8,-4),(11,-4),(13,-2),(13,3),(10,4),(8,4)])
optics()
