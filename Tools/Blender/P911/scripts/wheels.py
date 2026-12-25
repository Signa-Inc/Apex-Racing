def wheel(ax,y,w,r,b,rr):
    part='Wheel_'+ax+'@';cal='Caliper_'+ax+'@'
    for s,a in [(1,'L'),(-1,'R')]:
        origins[part.replace('@',a)]=(s*w,y,r)
        origins[cal.replace('@',a)]=(s*w,y,r)
    def spin(mat,profile,n=48,flat=False):
        lathe(mat,(w,y,r),(1,0,0),profile,n,part,flat=flat)
    # Continuous tyre cross section, a centre groove and rounded shoulders.
    spin(U,[(-b+15,rr-12),(-b,rr+21),(-b+1,r-29),(-b+12,r-9),(-b+32,r-1),(-5,r),(0,r-7),(5,r),(b-32,r-1),(b-14,r-8),(b-3,r-23),(b,r-43),(b-6,rr+6),(b-13,rr-3)])
    d=b-10
    spin(M,[(-b+10,rr+3),(d-4,rr+3),(d+2,rr),(d+2,rr-6),(d-3,rr-11),(d-50,rr-15),(-b+10,rr-16),(-b+10,rr+3)],40)
    spin(D,[(d-84,58),(d-84,180),(d-55,180),(d-55,94),(d-42,86),(d-42,35)],28)
    spin(M,[(d-38,60),(d-13,65),(d-6,59),(d-6,49),(d-13,45)],24)
    spin(K,[(d-14,49),(d+3,45),(d+3,32),(d,0)],18,True)
    spin(M,[(d+4,32),(d+6,30),(d+6,0)],18)
    def pt(x,rho,angle,lateral=0):
        return (w+x,y+rho*cos(angle)-lateral*sin(angle),r+rho*sin(angle)+lateral*cos(angle))

    # Ten bifurcated blades. The necks merge into the cast hub.
    for j in range(10):
        a=tau*j/10+pi/2
        for sign in [-1,1]:
            rows=[]
            for rho,ang,xx,h in [(46,.048,d-14,8),(108,.062,d-6,7),(rr-22,.105,d-1,5.8),(rr-5,.10,d-6,9)]:
                rows.append([pt(xx+dx,rho,a+sign*ang,u*h) for dx,u in [(0,-.8),(0,.8),(-4,1),(-26,.95),(-26,-.95),(-4,-1)]])
            grid(M,rows,flip=True,part=part,loop=True)
            for k in (0,-1):
                grid(M,[rows[k],[np.mean(rows[k],axis=0)]*6],k!=0,part,loop=True,flat=True)
    # Sealed inner barrel, continuous even when seen from behind.
    spin(M,[(d+4,45),(d+6,43),(d+6,38),(d+4,36)],16,True)
    spin(K,[(-b+14,0),(-b+14,rr-8),(-b+20,rr-8),(-b+20,0)],28)
    for j in range(5):
        a=tau*j/5
        lathe(K,pt(d+6.6,40,a),(1,0,0),[(-2,6),(1,6),(1,0)],6,part)
    # Cast caliper stays fixed while wheel and rotor spin.
    angle= -.33 if ax=='F' else pi+.31
    rows=[]
    for t in rng(8):
        a=angle+(t-.5)*1.24
        l=9*(abs(t-.5)*2)**6
        rows.append([pt(d+dx,rho,a) for dx,rho in [(-114,136+l),(-42,135+l),(-36,145+l),(-36,182-l),(-43,194-l),(-108,194-l),(-114,189-l)]])
    grid(C,rows,part=cal,loop=True)
    for row in [rows[0],rows[-1]]:
        grid(C,[row,[np.mean(row,axis=0)]*len(row)],row is rows[0],part=cal,loop=True)
    for t in [-.27,0,.27]:
        lathe(C,pt(d-37,166,angle+t),(1,0,0),[(0,24),(5,21),(5,0)],10,cal)
wheel('F',-1220,779,328.25,117,262)
wheel('R',1220,751,328.25,141,262)
