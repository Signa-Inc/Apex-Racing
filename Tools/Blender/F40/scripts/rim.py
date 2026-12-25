# обвод заднего стекла по эталону: полярный луч от центра, первая краска сверху
import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from ref import *
R=Ref(skip=('Badge','orange','Plate')); f=R.F[np.nonzero(R.c[:len(R.F)]==0)[0]]; t=BVHTree.FromPolygons([tuple(v) for v in R.V],[tuple(map(int,q)) for q in f])
o=[]
for a in np.linspace(-np.pi/2,np.pi/2,181):
    c,s=np.cos(a),np.sin(a)
    for r in np.arange(.2,.75,.0008):
        h=t.ray_cast((r*c,1.25+r*s,1.5),(0,0,-1))
        if h[0] and h[0][2]>.79: o.append((r*c,1.25+r*s,h[0][2])); break
o=np.array(o); np.save(os.path.dirname(os.path.abspath(__file__))+'/rim.npy',o); print(len(o)); print(o[::6].round(3).tolist())
