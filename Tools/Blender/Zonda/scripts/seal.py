import numpy as np
from kit import add,grid
def seal(P,N,out,inn,up=.0022,half=False,mat='Black'):      # резиновая лента с округлым верхом вдоль края стекла
    T=np.roll(P,-1,0)-np.roll(P,1,0); T/=np.linalg.norm(T,axis=1)[:,None]+1e-12; O=np.cross(T,N); O/=np.linalg.norm(O,axis=1)[:,None]+1e-12
    if ((P-P.mean(0)-(P.mean(0)*0))*O).sum()<0: O=-O
    if half: s=P[:,0]<1e-3; O[s,0]=0; O[s]/=np.linalg.norm(O[s],axis=1)[:,None]+1e-9
    R=[P+O*a+N*b for a,b in((out,-.004),(out-.001,up*.6),(out*.5,up),(-inn*.4,up),(-inn+.001,up*.5),(-inn,-.004))]; n=len(P); V=[tuple(p) for r in R for p in r]; F=[]
    for r in range(len(R)-1):
        for i in range(n):
            j=(i+1)%n
            if half and P[i,0]<1e-3 and P[j,0]<1e-3: continue
            f=(r*n+i,r*n+j,r*n+n+j,r*n+n+i); A=np.array([V[q] for q in f]); m=np.cross(A[2]-A[0],A[3]-A[1]); F.append(f if m@(N[i]+(O[i] if r==0 else -O[i] if r==4 else 0))>0 else f[::-1])
    add('Body',mat,V,F,50)
