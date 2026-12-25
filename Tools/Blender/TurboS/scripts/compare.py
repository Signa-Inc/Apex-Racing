import zlib,struct
def readpic(name):
    im=bpy.data.images.load(os.path.abspath('work/'+name+'.png'),check_existing=False)
    buf=np.empty(1280*720*4,np.float32)
    im.pixels.foreach_get(buf)
    bpy.data.images.remove(im)
    return buf.reshape(720,1280,4)[::-1,:,:3].copy()
def png(path,im):
    rgb=np.round(255*im).clip(0,255).astype('uint8')
    def chunk(tag,body):
        return struct.pack('>I',len(body))+tag+body+struct.pack('>I',zlib.crc32(tag+body))
    with open(path,'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n')
        f.write(chunk(b'IHDR',struct.pack('>IIBBBBB',rgb.shape[1],rgb.shape[0],8,2,0,0,0)))
        f.write(chunk(b'IDAT',zlib.compress(b''.join(b'\x00'+row.tobytes() for row in rgb),3)))
        f.write(chunk(b'IEND',b''))
def envelope(image,all_edges=False):
    mask=np.max(abs(image-image[0,0]),2)>.033
    if all_edges:
        return np.argwhere(mask & ~(np.roll(mask,1,0)&np.roll(mask,-1,0)&np.roll(mask,1,1)&np.roll(mask,-1,1))).astype(np.float32)
    edge=np.zeros_like(mask)
    for a,b in [(mask,edge),(mask.T,edge.T)]:
        sel=np.where(a.any(0))[0]
        b[np.argmax(a[:,sel],0),sel]=True
        b[len(a)-1-np.argmax(a[::-1,sel],0),sel]=True
    return np.argwhere(edge).astype(np.float32)
def dist(a,b):
    # Nearest projected external contour in either direction, in pixels.
    def nearest(u,v):
        res=[]
        for i in range(0,len(u),96):
            d=(u[i:i+96,0,None]-v[:,0])**2+(u[i:i+96,1,None]-v[:,1])**2
            res.extend(np.sqrt(d.min(1)))
        return res
    return np.array(nearest(a[0],b[1])+nearest(b[0],a[1]))
metrics={}
def compare(group,names):
    rows=[]
    for name in names:
        pair=[];outlines=[]
        for pref in ['ref_',prefix]:
            if name=='fender':
                pair.append(readpic('stripe_'+pref+name))
                continue
            opaque=readpic(pref+name)
            if name in mainviews[:6]:outlines.append((envelope(opaque),envelope(opaque,True)))
            clear=readpic('clear_'+pref+name)
            weight=.81 if name in lamps else .67 if name in ['front','face','cabin','top'] else .5
            pair.append(opaque*(1-weight)+clear*weight)
        if outlines:
            delta=dist(*outlines)*views[name][2]*1000/1280
            metrics[name]=np.percentile(delta,[50,90,95,100])
            print('Contour mm',name,metrics[name],flush=True)
        rows.append(np.concatenate(pair,axis=1))
    png('compare_'+group+'.png',np.concatenate(rows,axis=0))

compare('front',['front','face'])
compare('rear',['rear','back'])
compare('side',['side','top'])
compare('detail',lamps[:3]+['fender','nose','quarter','blade','vents','wheel','mirrorL','duct','seat','cabin'])
pairs=[('low','aft'),('face','side'),('lensL','lensR'),('flankL','flankR'),('highL','highR'),('skimL','skimR'),('hub','rearhub'),('back','arch'),('quarter','nose')]
png('culling.png',np.vstack([tile(['green_'+prefix+k for k in row],1) for row in pairs]))

