# Project narrow channels and trim onto the new skin, including both bevel walls.
def target(names):
    vs=[];fs=[]
    for name in names:
        for _,f,_ in data[name]:
            n=len(vs);vs.extend(f);fs.append(tuple(range(n,n+len(f))))
    return BVHTree.FromPolygons(vs,fs)
skin=target(['Body_Paint'])
def hit(x,y,t=skin):
    p=t.ray_cast((x,y,1500),(0,0,-1))[0]
    return p.z if p else 840
def out(y,z):
    p=skin.ray_cast((1200,y,z),(-1,0,0))[0]
    return p.x if p else 840
def trace(keys,step=34):
    return [tuple(mix(u,v,t) for u,v in zip(a,b)) for a,b in zip(keys,keys[1:]) for t in rng(max(1,ceil(math.dist(a,b)/step)))[:-1]]+[keys[-1]]
def groove(keys,mode=0,r=2.32):
    # Arc-length interpolation then projection of both edges. A narrow, flat
    # ribbon avoids the bright specular line of a round bead.
    points=[]
    for part in keys:
        d=np.cumsum([0]+[math.dist(a,b) for a,b in zip(part,part[1:])])
        coords=np.array(part)
        p=np.linspace(0,d[-1],ceil(d[-1]/(15 if d[-1]>750 else 14))+1)
        points.extend(list(zip(*(spline(d,v,p) for v in coords.T)))[int(bool(points)):])
    rows=[]
    for i,(a,b) in enumerate(points):
        d=(Vector(points[min(i+1,len(points)-1)])-Vector(points[max(i-1,0)])).normalized()
        def project(w):
            x=a-w*d.y;y=b+w*d.x
            return Vector((out(x,y),x,y) if mode else (x,y,hit(x,y)))
        p,q=project(-r),project(r)
        u=(q-p).normalized()*r
        c=(p+q)*.5+(Vector((2.35,0,0)) if mode else Vector((0,0,1.8)))
        rows.append([c-u,c+u])
    grid(K,rows,True)
    if not mode and keys[0][0][1]<0:
        for i in [0,-1]:
            boundary=[r[i] for r in rows]
            grid(K,[boundary,[(x,y,z-4) for x,y,z in boundary]],i==0)
run('detail.py')
run('finishtrim.py')
