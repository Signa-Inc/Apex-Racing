# A rolled aperture, compressible gasket, smoked edge and a convex outer lens.
def optics():
    centre=Vector((694,-1711,723))
    normal=Vector((.31,-.63,.713)).normalized()
    def ring(r,d):
        row=[]
        for i,p in enumerate(lipring):
            a=tau*i/lampN
            plane=Vector((694+119*cos(a)+44*sin(a),-1711+171*sin(a),723-47*cos(a)+110*sin(a)))
            row.append(centre.lerp(plane.lerp(Vector(p),smooth((r-.45)/.53)),r)+normal*d)
        return row
    def shellpart(m,prof,flip=False):
        grid(m,[ring(r,d) for r,d in prof],flip,loop=True)
    shellpart(P,[(1,0),(.991,-1),(.982,-5)])
    shellpart(K,[(.982,-5),(.969,-1),(.949,-4),(.92,-18),(.85,-51),(.64,-109),(0,-134)])
    shellpart(M,[(.957,-2),(.952,0),(.941,-1),(.937,-5)])
    shellpart(H,[(.95,0),(.83,20),(.65,37),(.43,49),(.21,55),(0,57)])
    shellpart(M,[(.923,-13),(.912,-15),(.902,-18)])
    
    # Rear wall closes the housing from the wheel well too.
    shellpart(K,[(.982,-5),(.918,-87),(.58,-137),(0,-139)],True)
    # Forward-facing projector inside the raked nacelle.
    axis=Vector((.035,-.987,.15)).normalized()
    p=Vector((696,-1674,728))
    def turn(m,prof,n=24):
        lathe(m,p,axis,prof,n)
    turn(K,[(-105,72),(-21,65),(-8,61),(0,56),(1,47),(-12,39),(-16,0)])
    turn(M,[(-38,62),(-17,63),(-12,61),(-8,57)])
    turn(X,[(-6,58),(0,55),(2,51),(2,48),(-5,45),(-15,36)])
    turn(K,[(-10,43),(-3,41),(0,38),(0,32)])
    turn(F,[(-2,36),(5,32),(11,24),(15,14),(16,0)])
    turn(K,[(-93,83),(-44,84),(-31,81),(-25,68),(-27,48)],20)
    turn(H,[(0,38),(8,32),(14,24),(18,13),(19,0)])
    # Four faceted collimators in independent black sockets.
    for side in (-1,1):
        for level in (-1,1):
            o=Vector((696+side*59,-1672+level*12+side*9,727+level*34+side*1.0))
            def pod(mat,prof):
                rows=[]
                for d,k in prof:
                    row=[]
                    for u,v in [(-1,-.48),(-.78,-1),(.72,-1),(1,-.7),(1,.63),(.7,1),(-.78,1),(-1,.58)]:
                        row.append(o+axis*d+Vector((19*u,4*level*v,9*v+side*level*5*u))*k)
                    rows.append(row)
                grid(mat,rows,loop=True)
            pod(K,[(-53,1.26),(-12,1.35),(1,1.31),(3,1.05),(-3,0)])
            pod(X,[(0,1.16),(4,1.1),(5,.94),(2,.86)])
            pod(L,[(2,.92),(6,.88),(9,0)])
optics()
