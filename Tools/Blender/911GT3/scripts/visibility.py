# Check for enclosed green components on the culled, unglazed diagnostic.
# Green connected to the outside of the frame includes real exterior space.
def green_checks():
    from collections import defaultdict
    for key in ['low','aft','face','side','hub','rearhub','back','arch','quarter','nose']+lamps:
        im=readpic(('clear_' if quick and key in lamps else 'green_')+prefix+key)
        mask=(im[:,:,1]>.65)&(im[:,:,0]<.16)&(im[:,:,2]<.16)
        p=[0];runs=[];last=[]
        def root(x):
            while p[x]!=x:x=p[x]
            return x
        for y,line in enumerate(mask):
            row=[]
            for a,b in np.flatnonzero(np.diff(np.r_[False,line,False])).reshape(-1,2):
                k=len(p)
                p.append(k if a and b<1280 and 0<y<719 else 0)
                for c,d,j in last:
                    if b>c and a<d:
                        r,s=root(k),root(j)
                        p[max(r,s)]=min(r,s)
                row.append((a,b,k));runs.append((a,b,y,k))
            last=row
        holes=defaultdict(list)
        for a,b,y,k in runs:
            if root(k):holes[root(k)].append((a,b,y))
        boxes=[(sum(b-a for a,b,y in run),min(a for a,b,y in run),max(b for a,b,y in run),run[0][2],run[-1][2]) for run in holes.values()]
        if key in lamps+['hub','rearhub']:assert not boxes,(key,boxes)
        print('GREEN',key,len(boxes),[list(map(int,b)) for b in sorted(boxes,reverse=True) if b[3]>(320 if key!='low' else 280)],flush=True)
green_checks()
