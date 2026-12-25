from mathutils.bvhtree import BVHTree
def tree(*ids):
    vs=[];fs=[]
    for i in ids:
        n=len(vs);vs.extend(arr[i].tolist())
        fs.extend([tuple(n+x for x in f.vertices) for f in obs[i].data.polygons])
    return BVHTree.FromPolygons(vs,fs,all_triangles=True)
paint=tree(24,25,33,39)
shell=tree(24,25,33,39,0,1,2,28,34,35,17,26,27,23)
def ray(t,p,d,axis):
    h=t.ray_cast(p,d)[0]
    return None if h is None else h[axis]
def top(x,y,t=shell):return ray(t,(x,y,2),(0,0,-1),2)
def side(y,z,t=shell):return ray(t,(1.6,y,z),(-1,0,0),0)
def end(x,z,s,t=shell):return ray(t,(x,s*3,z),(0,-s,0),1)
