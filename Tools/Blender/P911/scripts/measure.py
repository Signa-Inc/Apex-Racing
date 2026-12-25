import bpy, numpy as np,os
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.abspath('ref/original.glb'))
obs=[o for o in bpy.context.scene.objects if o.type=='MESH']
def coords(o):
    a=np.empty(3*len(o.data.vertices),'f')
    o.data.vertices.foreach_get('co',a)
    m=np.array(o.matrix_world)
    return (a.reshape(-1,3)@m[:3,:3].T+m[:3,3])
arr=[coords(o) for o in obs]

arr=[a+[.01528,.05335,.6325] for a in arr]
exec(open('survey.py').read())
def mm(x):return round((x or 0)*1000)
for i in [0,1,2,8,10,11,14,15,17,18,19,21,23,26,27,28,29,31,34,36,37,38,44]:
 a=arr[i]*1000;a=a[a[:,0]>=0]
 print('OBJ',i,a.min(0).round(),a.max(0).round())
 if i in (0,1,2,17,23,26,28,15,19,21,27):
    axis=1 if i in (17,28,15,27) else 0
    for v in np.linspace(a[:,axis].min(),a[:,axis].max(),12):
        b=a[abs(a[:,axis]-v)<(np.ptp(a[:,axis])/22+3)]
        if len(b):print(*np.round(np.r_[b.min(0),b.max(0)]).astype(int))
for y in [-2140,-2100,-2050,-2000,-1950,-1900,-1850,-1800,-1750,-1700,-1650,-1600,-1550,-1500,-1450,-1400,-1300,-1200,-1100,-1000,-900,-800,-700,-600,-500,-400,-300,-200,-100,0,100,200,300,400,500,600,700,800,900,1000,1100,1200,1300,1400,1500,1600,1650,1700,1750,1800,1850,1900,1950,2000,2050,2100,2150]:
 print('Y',y,*[mm(top(x/1000,y/1000)) for x in [0,250,400,500,550,600,650,700,740,780,820,850,880,895]],'S',*[mm(side(y/1000,z/1000)) for z in [160,225,330,450,535,600,650,700,750,800,850,900,1000,1100,1150]])
for s in [-1,1]:
 for z in range(125,951,25):
    print('END',s,z,*[mm(end(x/1000,z/1000,s)) for x in [0,150,275,330,380,420,460,510,560,610,660,700,740,780,815,845,870,890]])
for i in [25,39,24,40,41,26,15]:
 a=arr[i]*1000
 if i==39:a=a[(a[:,0]>750)&(a[:,2]>800)&(a[:,1]>-700)&(a[:,1]<0)]
 p={}
 def root(j):
    while j!=p[j]:j=p[j]
    return j
 if i!=39:
    keys={}
    for j,v in enumerate(a.round(2)):p[j]=keys.setdefault(tuple(v),j)
    for e in obs[i].data.edges:
        l,r=map(root,e.vertices)
        if r!=l:p[r]=l
    g={}
    for j in range(len(a)):g.setdefault(root(j),[]).append(j)
    for k,b in enumerate(sorted(g.values(),key=len,reverse=True)[:26]):
        q=a[b]
        if q[:,0].max()>0:print('PART',i,k,len(b),*np.round(np.r_[q.min(0),q.max(0)]).astype(int))
 else: print('MIRROR',a.min(0),a.max(0))
