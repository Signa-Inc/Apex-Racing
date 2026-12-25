exec(open('inspect_ref.py').read().split('for i,(o,a)')[0])
arr=[np.stack([-a[:,1],-a[:,0] - 2.270,a[:,2]+.16],axis=1) for a in arr]
exec(open('survey.py').read().split('paint=')[0])
paint=tree(7,11,53)
shell=tree(7,11,53,1,18,28,2,3,54,55,0,45,16)
exec('def ray'+open('survey.py').read().split('def ray')[1])
def mm(v):return round((v or 0)*1000)
for i in [30,21,10,28,23,34,16,24,2,54,53,43,7,8,1,18,36,38,25,5,13,15,33,11]:
 a=arr[i]*1000;a=a[a[:,0]>=-1]
 for y1,y2 in [(-3000,0),(0,3000)]:
    b=a[(a[:,1]>y1)&(a[:,1]<y2)]
    if len(b):print('B',i,len(b),*np.round(np.r_[b.min(0),b.max(0)]).astype(int))
for y in range(-2250,2300,50):
 print('Y',y,*[mm(top(x/1000,y/1000)) for x in [0,250,400,500,550,600,650,700,740,780,820,850,880,900,930]],'S',*[mm(side(y/1000,z/1000,paint)) for z in [160,225,330,450,535,600,650,700,750,800,850,900,1000,1100,1150]])
for s in [-1,1]:
 for z in range(125,951,25):
    print('END',s,z,*[mm(end(x/1000,z/1000,s)) for x in [0,150,275,330,380,420,460,510,560,610,660,700,740,780,815,845,870,890,910,930]])
for i in (28,2,54,16,1,7,18,15,8,23,24,11,53):
 a=arr[i]*1000;a=a[a[:,0]>=-2]
 if i==28:
    for y in range(-2100,-1350,20):
        b=a[(abs(a[:,1]-y)<11)&(a[:,2]>575)]
        if len(b):
            w=b[:,0]+.68*(800-b[:,2])
            print('L',y,round(w.min()),round(w.max()),b[w.argmin()].round(),b[w.argmax()].round())
 if i in (2,54):
    for y in range(-1000,1800,50):
        b=a[abs(a[:,1]-y)<27]
        if len(b):print('WIN',i,y,b[b[:,2].argmin()].round(),b[b[:,2].argmax()].round())
 if i==16:
    for x in range(0,810,25):
        b=a[abs(a[:,0]-x)<14]
        if len(b):print('TAIL',x,b[b[:,2].argmin()].round(),b[b[:,2].argmax()].round(),b[b[:,1].argmax()].round())
 a=arr[i]*1000
 p={}
 def root(j):
    while j!=p[j]:j=p[j]
    return j
 keys={}
 for j,v in enumerate(a.round(2)):p[j]=keys.setdefault(tuple(v),j)
 for e in obs[i].data.edges:
    l,r=map(root,e.vertices)
    if r!=l:p[r]=l
 g={}
 for j in range(len(a)):g.setdefault(root(j),[]).append(j)
 for k,b in enumerate(sorted(g.values(),key=len,reverse=True)[:55]):
    q=a[b]
    if q[:,0].max()>0:print('PART',i,k,len(b),*np.round(np.r_[q.min(0),q.max(0)]).astype(int))
