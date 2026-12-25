# Резиновые уплотнители по краю стёкол: ровная лента с округлым верхом поверх стыка стекла и краски.
import numpy as np, os, pickle
from parts import add,grid
H=os.path.dirname(os.path.abspath(__file__)); L=pickle.load(open(H+'/rim3.pkl','rb'))
def pick(lo,hi): return next((p,n) for p,n in L if np.abs(p.min(0)-lo).max()<.03 and np.abs(p.max(0)-hi).max()<.03)
def seal(P,N,out,inn,up=.0022,step=.030,corner=38):
    d=np.roll(P,-1,0)-P; l=np.linalg.norm(d,axis=1); keep=l>1e-4; P,N=P[keep],N[keep]; d=np.roll(P,-1,0)-P; l=np.linalg.norm(d,axis=1); u=d/l[:,None]; turn=np.degrees(np.arccos(np.clip((u*np.roll(u,1,0)).sum(1),-1,1)))
    Q=[];M=[];C=[]
    for i in range(len(P)):
        k=max(1,int(round(l[i]/step)))
        for j in range(k): f=j/k; Q.append(P[i]*(1-f)+P[(i+1)%len(P)]*f); M.append(N[i]*(1-f)+N[(i+1)%len(P)]*f); C.append(j==0 and turn[i]>corner)
    Q=np.array(Q);M=np.array(M);C=np.array(C)
    for _ in range(6):
        S=.25*np.roll(Q,1,0)+.5*Q+.25*np.roll(Q,-1,0); w=np.where(C,.25,1.)[:,None]; Q=Q*(1-w)+S*w; M=.25*np.roll(M,1,0)+.5*M+.25*np.roll(M,-1,0)
    M/=np.linalg.norm(M,axis=1)[:,None]; T=np.roll(Q,-1,0)-np.roll(Q,1,0); T/=np.linalg.norm(T,axis=1)[:,None]; O=np.cross(T,M); O/=np.linalg.norm(O,axis=1)[:,None]; c=Q.mean(0)
    if ((Q-c)*O).sum()<0: O=-O
    R=[Q+O*a+M*b for a,b in((out,-.006),(out-.001,up*.6),(out*.6,up),(-inn*.3,up),(-inn+.001,up*.55),(-inn,-.003))]
    if P[:,0].min()<-.1:                    # лобовое: берём половину, вторую отразим
        s=[i for i in range(len(Q)) if Q[i,0]>=-.004]; j=next(i for i in range(len(s)) if (s[i]-s[i-1])%len(Q)!=1); s=s[j:]+s[:j]; R=[r[s] for r in R]
        for r in R: r[0,0]=r[-1,0]=0
        V,F=grid([[tuple(p) for p in r] for r in R])
    else: V,F=grid([[tuple(p) for p in r] for r in R],True)
    A=np.array(V); f=F[len(R[0])*2+3]; add('Body','Black',V,F,50,flip=np.cross(A[f[1]]-A[f[0]],A[f[2]]-A[f[0]])@M[3]<0)
for lo,hi,o,i in(((.50,-.34,.72),(.72,.40,1.04),.012,.006),((.53,-.67,.72),(.72,-.21,1.),.012,.006),((.54,.39,.78),(.70,.75,1.01),.013,.006),((-.66,-1.,.75),(.66,-.28,1.06),.020,.007)): seal(*pick(lo,hi),o,i)
