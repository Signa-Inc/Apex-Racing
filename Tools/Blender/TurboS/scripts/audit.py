# Test the projector, guide modules and face of the reflector for contact
# with the clear outer cover. Only the newly authored geometry is used.
def contact():
    def bvh(faces):
        vs=[];fs=[]
        for f in faces:
            n=len(vs);vs.extend(f);fs.append(tuple(range(n,n+len(f))))
        return BVHTree.FromPolygons(vs,fs)
    cover=bvh([f for _,f,_ in data['Glass_GlassLight'] if min(v[0] for v in f)>500 and min(v[1] for v in f)>-1900 and max(v[1] for v in f)<-1460][:lampN*5])
    result={}
    for name in ('Body_Light','Body_Mirror','Body_Rim','Body_Chrome','Body_Black'):
        fs=[f for _,f,_ in data[name] if min(v[0] for v in f)>500 and min(v[1] for v in f)>-1900 and max(v[1] for v in f)<-1400 and min(v[2] for v in f)>490]
        if fs:
            hits=cover.overlap(bvh(fs))
            result[name]=len(hits)
            if hits:print('FIRST INTERSECTION',name,fs[hits[0][1]],flush=True)
    print('Lamp contact',result,flush=True)
    return result
contacts=contact()

