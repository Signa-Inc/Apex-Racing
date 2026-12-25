def wheel(ax,y,w,r,b,rr):
    part='Wheel_'+ax+'@';cal='Caliper_'+ax+'@'
    for s,a in [(1,'L'),(-1,'R')]:
        origins[part.replace('@',a)]=(s*w,y,r)
        origins[cal.replace('@',a)]=(s*w,y,r)
    def spin(mat,profile,n=48,flat=False):
        lathe(mat,(w,y,r),(1,0,0),profile,n,part,flat=flat)
    # Continuous tyre cross section, two V grooves and rounded shoulders.
    spin(U,[(-b+15,rr-12),(-b,rr+21),(-b+1,r-29),(-b+12,r-9),(-b+32,r-1),(-44,r),(-39,r-8),(-34,r),(34,r),(39,r-8),(44,r),(b-32,r-1),(b-14,r-8),(b-3,r-23),(b,r-43),(b-6,rr+6),(b-13,rr-3)])
    d=b-10
    spin(M,[(-b+10,rr+3),(d-4,rr+3),(d+2,rr),(d+2,rr-6),(d-3,rr-11),(d-50,rr-15),(-b+10,rr-16),(-b+10,rr+3)])
    spin(D,[(d-84,58),(d-84,203),(d-55,203),(d-55,94),(d-42,86),(d-42,35)],36)
    spin(M,[(d-38,60),(d-13,65),(d-6,59),(d-6,49),(d-13,45)],30)
    spin(K,[(d-14,49),(d+3,45),(d+3,32),(d,0)],18,True)
    spin(M,[(d+4,32),(d+6,30),(d+6,0)],18)
    def pt(x,rho,angle,lateral=0):
        return (w+x,y+rho*cos(angle)-lateral*sin(angle),r+rho*sin(angle)+lateral*cos(angle))
    for j in range(5):
        a=tau*j/5-pi/2
        for sign in [-1,1]:
            rows=[]
            for rho,ang,xx,h in [(46,.13,d-12,13),(99,.145,d-6,12),(119,.17,d-4,10),(rr-21,.315,d-7,7),(rr-6,.322,d-10,13)]:
                rows.append([pt(xx+dx,rho,a+sign*ang,u*h) for dx,u in [(0,-.8),(0,.8),(-4,1),(-31,.9),(-31,-.9),(-4,-1)]])
            grid(M,rows,part=part,loop=True)
        a0=[pt(d-14,58,a,-5),pt(d-12,104,a,-4),pt(d-14,58,a,5),pt(d-12,104,a,4)]
        grid(K,[a0[:2],a0[2:]],part=part)
    # Machined lock collar and a pair of rows of drilled rotor recesses.
    spin(M,[(d+4,45),(d+6,43),(d+6,38),(d+4,36)],18,True)
    for j in range(28):
        for rho,delta in [(189,0),(169,.072)]:
            a=tau*j/28+delta
            grid(K,[[pt(d-54,rho+q,a,l) for l in [-3.6,3.6]] for q in [-3.6,3.6]],part=part)
    for j in range(12):
        a=tau*j/12
        grid(K,[[pt(d+6.6,rho,a,l) for l in [-3,3]] for rho in [37,45]],part=part)
    # Cast caliper stays fixed while wheel and rotor spin.
    angle= -.33 if ax=='F' else pi+.31
    rows=[]
    for t in rng(10):
        a=angle+(t-.5)*1.24
        l=9*(abs(t-.5)*2)**6
        rows.append([pt(d+dx,rho,a) for dx,rho in [(-114,155+l),(-42,148+l),(-36,158+l),(-36,197-l),(-43,213-l),(-108,213-l),(-114,202-l)]])
    grid(C,rows,part=cal,loop=True)
    for row in [rows[0],rows[-1]]:
        grid(C,[row,[np.mean(row,axis=0)]*len(row)],part=cal,loop=True)
    for t in [-.27,0,.27]:
        lathe(C,pt(d-37,176,angle+t),(1,0,0),[(0,24),(5,21),(5,0)],10,cal)
wheel('F',-1199,789,346,139,269)
wheel('R',1258,775,364,169,282)

