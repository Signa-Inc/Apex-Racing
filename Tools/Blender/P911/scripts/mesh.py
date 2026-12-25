from collections import defaultdict, Counter
P='Paint'; K='Black'; G='Glass'; H='GlassLight'; R='GlassRed'; L='Light'; T='Taillight'; M='Rim'; U='Tire'; D='Disc'; C='Caliper'; X='Chrome'; A='Leather'; F='Mirror'
palette={
P:(.065,.31,.64,.48,.225),K:(.013,.018,.024,.18,.36),G:(.038,.079,.102,.2,.13,.48),H:(.21,.31,.38,.16,.12,.17),
R:(.58,.004,.009,.19,.15,.46),L:(.83,.93,1,.28,.18),T:(.68,.006,.009,.24,.22),
M:(.47,.51,.56,.59,.31),U:(.022,.023,.026,0,.62),D:(.205,.205,.205,.64,.46),C:(.78,.036,.009,.3,.28),
X:(.52,.56,.63,.87,.19),A:(.053,.06,.073,0,.55),F:(.46,.57,.67,1,.075)}
mats={}
for k,(r,g,b,m,q,*a) in palette.items():
    mat=mats[k]=bpy.data.materials.new(k)
    mat.use_nodes=True
    v=mat.node_tree.nodes.get('Principled BSDF').inputs
    mat.diffuse_color=v['Base Color'].default_value=(r,g,b,1)
    mat.metallic=v['Metallic'].default_value=m
    mat.roughness=v['Roughness'].default_value=q
    if a:
        v['Alpha'].default_value=a[0]
        mat.surface_render_method='BLENDED'
    mat.use_backface_culling=True
data=defaultdict(list)
origins={}
def path(k):
    if k in (G,H,R):return 'Glass_'+k
    return 'Body_'+k
def mix(a,b,t):return a+(b-a)*t
def ip(x,keys):return float(np.interp(x,*zip(*keys)))
def smooth(x):x=max(0,min(1,x));return x*x*(3-2*x)
def rng(n):return [i/n for i in range(n+1)]
def grid(mat,rows,flip=False,part=None,both=True,loop=False,flat=False,skip=None):
    rows=[[tuple(p) for p in row] for row in rows]
    for j,(a,b) in enumerate(zip(rows,rows[1:])):
        assert len(a)==len(b)
        for i in range(len(a) if loop else len(a)-1):
            if skip and skip(i,j):continue
            k=(i+1)%len(a)
            f=[a[i],a[k],b[k],b[i]]
            if flip:f=f[::-1]
            m=mat(i,j) if callable(mat) else mat
            for s in ([1,-1] if both else [1]):
                name=part or path(m)
                if '@' in name:name=name.replace('@','L' if s==1 else 'R')
                face=tuple(dict.fromkeys((round(x*s,4),round(y,4),round(z,4)) for x,y,z in (f if s==1 else f[::-1])))
                if len(face)>2:data[name].append((m,face,flat))
def tube(m,pts,r=2,n=6,part=None,both=True,closed=False,axis=None):
    pts=list(map(Vector,pts))
    rows=[]
    for i,p in enumerate(pts):
        d=(pts[(i+1)%len(pts) if closed else min(i+1,len(pts)-1)]-pts[i-1 if closed else max(i-1,0)]).normalized()
        if not i:u=Vector(axis) if axis else d.orthogonal()
        u=(u-d*u.dot(d)).normalized();v=d.cross(u)
        rows.append([p+(u*cos(t*tau/n)+v*sin(t*tau/n))*(r[i] if isinstance(r,list) else r) for t in range(n)])
    grid(m,rows+rows[:int(closed)],part=part,both=both,loop=True)
def box(m,p,size,part=None,both=True,rot=None,rad=0):
    a,b,c=[s/2 for s in size]
    def pt(x,y,z):
        v=Vector((x,y,z))
        return Vector(p)+(rot@v if rot else v)
    outlines=[]
    for z,o in ([(-c,rad),(-c+rad,0),(c-rad,0),(c,rad)] if rad else [(-c,0),(c,0)]):
        outlines.append([pt(x*(a-o),y*(b-o),z) for x,y in [(-1,-1),(1,-1),(1,1),(-1,1)]])
    grid(m,outlines,loop=True,part=part,both=both,flat=True)
    for j in [0,-1]:
        a1,b1,c1,d1=outlines[j]
        grid(m,[[a1,b1],[d1,c1]],j==0,part,both,flat=True)
def lathe(m,p,axis,profile,n=32,part=None,both=True,flip=False,flat=False):
    d=Vector(axis).normalized();u=d.orthogonal().normalized();v=d.cross(u)
    grid(m,[[Vector(p)+d*z+(u*cos(t*tau/n)+v*sin(t*tau/n))*r for t in range(n)] for z,r in profile],flip,part,both,True,flat)
def finish():
    counts={}
    # Opaque panel highlights are independent of triangle diagonals across
    # the tight change of plan curvature at the tail corners.
    for name,faces in data.items():
        vs={};fs=[];mi=[];mt=[];smooths=[];seen=set()
        for m,f,flat in faces:
            key=frozenset(f)
            if key in seen:continue
            seen.add(key)
            fs.append([vs.setdefault(v,len(vs)) for v in f])
            if m not in mt:mt.append(m)
            mi.append(mt.index(m)); smooths.append(not flat)
        me=bpy.data.meshes.new(name)
        center=Vector(origins.get(name,(0,0,0)))
        me.from_pydata([(Vector(v)-center)*.001 for v in vs],[],fs)
        me.update()
        for m in mt:me.materials.append(mats[m])
        me.polygons.foreach_set('material_index',np.array(mi,dtype='i'))
        me.polygons.foreach_set('use_smooth',np.array(smooths,dtype=bool))
        ob=bpy.data.objects.new(name,me)
        sc.collection.objects.link(ob)
        ob.location=center*.001
        me.set_sharp_from_angle(angle=radians(47))
        me.update()
        normals=[n.vector[:] for n in me.corner_normals]
        if name=='Body_Paint':
            keys=list(vs)
            for loop in me.loops:
                p=keys[loop.vertex_index]
                if p in wing_normals:normals[loop.index]=wing_normals[p]
            from mathutils.kdtree import KDTree
            pts=[(i,p) for i,p in enumerate(keys) if p[1]>1320 and abs(p[0])>635 and p[2]>360]
            tree=KDTree(len(pts))
            for i,p in pts:tree.insert(p,i)
            tree.balance()
            fair={}
            for i,p in pts:
                x,y,z=p
                strength=smooth((abs(x)-718)/82)*smooth((y-1410)/130)*(1-smooth((y-1700)/108))*smooth((z-405)/105)
                if strength<.005:continue
                samples=tree.find_range(p,123)
                ns=np.array([me.vertices[k].normal[:] for _,k,d in samples])
                weights=np.array([exp(-.5*(d/56)**2) for _,k,d in samples])
                norm=Vector(np.average(ns,axis=0,weights=weights)).normalized()
                fair[i]=(strength,norm)
            for loop in me.loops:
                if loop.vertex_index not in fair:continue
                k,n=fair[loop.vertex_index]
                v=Vector(normals[loop.index])
                if v.dot(n)>.4:normals[loop.index]=v.lerp(n,k).normalized()[:]
        me.normals_split_custom_set(normals)
        counts[name]=sum(len(f)-2 for f in fs)
    print('TRIS',counts,sum(counts.values()),flush=True)
    return counts
