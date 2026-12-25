# Group disconnected reference surfaces for selective ray measurement only.
def survey():
    groups={}
    for i in [20,7,16,17]:
        a=arr[i]
        p={}
        def root(j):
            while j!=p[j]:j=p[j]
            return j
        keys={}
        for j,v in enumerate(a.round(5)):p[j]=keys.setdefault(tuple(v),j)
        for e in obs[i].data.edges:
            l,r=map(root,e.vertices)
            if r!=l:p[r]=l
        g={}
        for j in range(len(a)):g.setdefault(root(j),[]).append(j)
        idx={v:k for k,b in enumerate(sorted(g.values(),key=len,reverse=True)) for v in b}
        for f in obs[i].data.polygons:
            groups.setdefault((i,idx[f.vertices[0]]),[]).append(tuple(f.vertices))
    def tree(*ids):
        vs=[];fs=[]
        for i in set(i if type(i)==int else i[0] for i in ids):
            n=len(vs)
            vs.extend(arr[i].tolist())
            for key,faces in groups.items():
                if key[0]==i and (key in ids or i in ids):
                    fs.extend([tuple(n+x for x in f) for f in faces])
        return BVHTree.FromPolygons(vs,fs,all_triangles=True)
    return tree
tree=survey()
shell=tree((20,0),(20,1),(20,8),(20,11),(20,5),(16,1),(16,2),(16,3),(16,10),(16,13),(7,0),(7,3),(7,5),(7,30),(7,4),(17,0),(16,4))
paint=tree((20,0),(20,1),(20,8),(20,11),(20,5))
glass=tree((16,2),(16,3),(16,10),(16,13))
def ray(t,p,d,axis):
    h=t.ray_cast(p,d)[0]
    return None if h is None else h[axis]
def top(x,y,t=shell):return ray(t,(x,y,2),(0,0,-1),2)
def side(y,z,t=shell):return ray(t,(1.6,y,z),(-1,0,0),0)
def end(x,z,s,t=shell):return ray(t,(x,s*3,z),(0,-s,0),1)
