import numpy as np, math
# Развёртка кузова: сверху лучи вниз, на плече веером, сбоку горизонтально.
class Wrap:
    def __init__(self,x0,z0,r,dy=0.,L=1.2): self.x0,self.z0,self.r,self.dy,self.L=x0,z0,r,dy,L
    def ray(self,s,y):
        z0=self.z0(y); q=self.r*math.pi/2; L=self.L
        if s<=self.x0: return (s,y,z0+L),(0,0,-1)
        if s<=self.x0+q:
            a=(s-self.x0)/self.r; e=(math.sin(a),0,math.cos(a)); return (self.x0+e[0]*L,y,z0+e[2]*L),(-e[0],0,-e[2])
        return (self.x0+L,y,z0-(s-self.x0-q)),(-1,0,0)
# Нос и корма: вид сверху — лучи вдоль машины, на углу веером, дальше сбоку. g=-1 нос, +1 корма. (s, z)
class Round:
    def __init__(self,x0,y0,r,g,L=1.0): self.x0,self.y0,self.r,self.g,self.L=x0,y0,r,g,L
    def ray(self,s,z):
        q=self.r*math.pi/2; L=self.L; g=self.g
        if s<=self.x0: return (s,self.y0+g*L,z),(0,-g,0)
        if s<=self.x0+q:
            a=(s-self.x0)/self.r; e=(math.sin(a),g*math.cos(a)); return (self.x0+e[0]*L,self.y0+e[1]*L,z),(-e[0],-e[1],0)
        return (self.x0+L,self.y0-g*(s-self.x0-q),z),(-1,0,0)
def top_front(y): return float(np.interp(y,[-2.3,-2.1,-1.8,-1.5,-1.2,-.8,-.6],[.12,.17,.31,.42,.48,.50,.50]))
FRONT=Wrap(.70,top_front,.22)
CABIN=Wrap(.35,lambda y:.55,.35)
REAR=Wrap(.86,lambda y:.70,.09)
NOSE=Round(.62,-1.75,.30,-1)
TAIL=Round(.78,1.86,.16,1)
CH={'front':(FRONT,(0,1.55),(-2.3,-.7)),'cabin':(CABIN,(0,1.42),(-1.2,1.05)),'rear':(REAR,(0,1.45),(.6,2.12)),'nose':(NOSE,(0,1.35),(.06,.62)),'tail':(TAIL,(0,1.55),(.06,1.1))}
