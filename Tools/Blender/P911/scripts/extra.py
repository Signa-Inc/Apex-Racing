exec(open('measure.py').read().split('for i in [0,1')[0])
for c in [-1220,1220]:
 for angle in range(0,181,10):
    v=np.deg2rad(angle)
    vals=[]
    for r in range(300,440):
        y=c-r*np.cos(v);z=328+r*np.sin(v)
        x=mm(side(y*.001,z*.001,paint))
        if x>780:vals.append((r,x))
    print(c,angle,vals[:1])
for i in [17,28,26,23]:
 a=arr[i]*1000;a=a[a[:,0]>0]
 if i==17:
    for y in range(-1850,-1499,20):
        b=a[abs(a[:,1]-y)<11]
        w=b[:,0]+.68*(800-b[:,2])
        if len(b):print('L',y,round(w.min()),round(w.max()),b[w.argmin()].round(),b[w.argmax()].round())
 if i==28:
    for y in range(-480,1150,50):
        b=a[abs(a[:,1]-y)<27]
        if len(b):print('WIN',y,b[b[:,2].argmin()].round(),b[b[:,2].argmax()].round())
 if i==26:
    a=a[a[:,2]>620]
    for x in range(0,810,25):
        b=a[abs(a[:,0]-x)<14]
        if len(b):print('TAIL',x,b[b[:,2].argmin()].round(),b[b[:,2].argmax()].round(),b[b[:,1].argmax()].round())
for i in (39,41):
 a=arr[i]*1000
 a=a[(a[:,0]>300)&(a[:,1]<-1700)&(a[:,2]<415)]
 for z in range(175,421,15):
    b=a[abs(a[:,2]-z)<6]
    print('DUCT',i,z,sorted(set((b[:,0]/10).round().astype(int).tolist())))
