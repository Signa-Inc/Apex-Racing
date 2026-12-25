# Replace the quad patch with a constrained patch around the intake aperture.
def sculpt_inlet():
    patch=[r[:17] for r in midrows[middle.index(560):]]+[sidecol(y,z) for _,y,z in ra[1:12]]
    border=patch[0]+[r[-1] for r in patch[1:-1]]+patch[-1][::-1]+[r[0] for r in patch[-2:0:-1]]
    poly=[(710,574),(732,578),(767,599),(807,646),(853,710),(906,776),(923,804),(920,825),(899,836),(861,835),(822,826),(794,808),(771,777),(743,721),(715,655),(697,601),(698,581)]
    poly=[(mix(a,c,t),mix(b,d,t)) for (a,b),(c,d) in zip(poly,poly[1:]+poly[:1]) for t in (.2,.8)]
    def ring(r,d):
        a=[]
        for yy,zz in poly:
            y=mix(804,yy,r);z=mix(712,zz,r)
            a.append((at(y,z=z)[0]-d,y+d*.42,z))
        return a
    lip=ring(1,0)
    pts=border+lip+ring(1.12,-1)
    uv=[(sweep(x,z),y) for x,y,z in pts]
    edges=[]
    for start,n in [(0,len(border)),(len(border),len(lip))]:
        edges.extend([(start+k,start+(k+1)%n) for k in range(n)])
    for row in patch[1:-1]:
        for x,y,z in row[1:-1]:
            if 663<y<956 and 532<z<862:continue
            pts.append((x,y,z));uv.append((sweep(x,z),y))
    vs,es,fs,orig,_,_=delaunay_2d_cdt(uv,edges,[],0,.0001)
    assert all(orig)
    def inside(w,y,poly):
        return sum((a>y)!=(b>y) and w<x+(xx-x)*(y-a)/(b-a) for (x,a),(xx,b) in zip(poly,poly[1:]+poly[:1]))%2
    for face in fs:
        w,y=(sum(vs[k][i] for k in face)/len(face) for i in [0,1])
        if not inside(w,y,uv[:len(border)]) or inside(w,y,uv[len(border):len(border)+len(lip)]):continue
        a,b,c=[pts[orig[idx][0]] for idx in face]
        grid(P,[[a,b],[c,c]])
    grid(P,[lip,ring(.97,3),ring(.95,9)],loop=True)
    grid(K,[ring(.95,9),ring(.88,23),ring(.79,63),ring(.65,103),ring(0,104)],loop=True)
sculpt_inlet()
