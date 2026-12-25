import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from ref import *
R=Ref(skip=('Badge','orange','Plate')); f=R.F[np.nonzero(R.c[:len(R.F)]==0)[0]]; t=BVHTree.FromPolygons([tuple(v) for v in R.V],[tuple(map(int,q)) for q in f])
def y(x,z):
    h=t.ray_cast((x,2.6,z),(0,-1,0)); return h[0][1] if h[0] and h[0][1]>1.90 else None
def march(x,z,dx,dz):
    for k in range(400):
        a,b=x+dx*k*.0005,z+dz*k*.0005; q=y(a,b)
        if q is not None: return a,b
o=[]
for x in np.arange(0,.74,.02): o.append(march(x,.64,0,-1))
for a in np.linspace(-80,80,41): o.append(march(.74,.64+.0*a,np.cos(np.radians(a)),np.sin(np.radians(a))))
for x in np.arange(.74,-.001,-.02): o.append(march(max(x,0),.64,0,1))
o=[p for p in o if p]; print(len(o)); r=[]
for p in o: print(np.round(p,4).tolist(),end=' ')
print()
o=np.array(o); T=np.gradient(o,axis=0); T/=np.linalg.norm(T,axis=1)[:,None]; N=np.stack([T[:,1],-T[:,0]],1)
for p,n in zip(o,N): r.append([p[0],p[1]]+[ (y(max(0,p[0]+n[0]*e),p[1]+n[1]*e) or np.nan) for e in(.003,.008,.014,.020)])
r=np.array(r); np.save('rim2.npy',r); print(r[::6].round(3).tolist())
