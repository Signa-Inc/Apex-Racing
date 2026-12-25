# края стёкол эталона: замкнутые линии с нормалями
import sys,os,pickle; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from ref import *
R=Ref(only=('Window',)); key,inv=np.unique(np.round(R.V,4),axis=0,return_inverse=True); inv=inv.ravel(); W=inv[R.F]; out=[]
for k in np.unique(R.i[:-1]):
    f=W[R.i[:-1]==k]; v=key[np.unique(f)]; lo,hi=v.min(0),v.max(0)
    if hi[0]<.02 or np.linalg.norm(hi-lo)<.25: continue
    cnt={}
    for t in f:
        for a,b in((t[0],t[1]),(t[1],t[2]),(t[2],t[0])): cnt[(a,b)]=cnt.get((a,b),0)+1
    nx={a:b for (a,b) in cnt if (b,a) not in cnt}; L=[]; used=set()
    for s in list(nx):
        if s in used: continue
        l=[s]; used.add(s)
        while nx.get(l[-1]) is not None and nx[l[-1]] not in used: l.append(nx[l[-1]]); used.add(l[-1])
        L.append(l)
    l=max(L,key=lambda l:np.linalg.norm(np.diff(key[l],axis=0),axis=1).sum()); 
    fn=np.cross(key[f[:,1]]-key[f[:,0]],key[f[:,2]]-key[f[:,0]]); nv=np.zeros((len(key),3))
    for q in range(3): np.add.at(nv,f[:,q],fn)
    n=nv[l]; n/=np.linalg.norm(n,axis=1)[:,None]+1e-12; print(k,len(f),lo.round(2),hi.round(2),'loop',len(l),'из',[len(x) for x in L][:6]); out.append((key[l],n))
pickle.dump(out,open('rim3.pkl','wb'))
