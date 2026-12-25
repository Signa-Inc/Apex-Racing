exec(open('inspect_ref.py').read().split('for i,(o,a)')[0])
arr=[np.stack([-a[:,1],-a[:,0] - 2.270,a[:,2]+.16],axis=1) for a in arr]
exec(open('survey.py').read().split('paint=')[0])
paint=tree(7,11,53)
shell=tree(7,11,53,1,18,28,2,3,54,55,0,45,16)
exec('def ray'+open('survey.py').read().split('def ray')[1])
def mm(v):return round((v or 0)*1000)

for c in [-1232,1220]:
 for angle in range(0,181,15):
    v=np.deg2rad(angle)
    vals=[]
    for r in range(300,440):
        y=c-r*np.cos(v);z=346+r*np.sin(v)
        x=mm(side(y*.001,z*.001,paint))
        if x>780:vals.append((r,x))
    print(c,angle,vals[:1])
for i,j in [(75,54),(60,43)]:
 u=arr[i][:,:2];v=arr[j][:,:2]*[-1,1]
 a,b=np.linalg.svd((u-u.mean(0)).T@(v-v.mean(0)))[::2]
 rot=a@b
 print('DOOR',rot,v.mean(0)-u.mean(0)@rot, np.linalg.norm((u-u.mean(0))@rot-(v-v.mean(0)),axis=1).mean())
for i in [42,39,19,31]:
 a=arr[i]*1000;b=a[a[:,1]>1850]
 if len(b):print('REAR',i,b.min(0),b.max(0))
for i in [28,1]:
 a=arr[i]*1000
 for y in range(-1890,-1530,20):
    b=a[(abs(a[:,1]-y)<11)&(a[:,2]>605)&(a[:,0]>545)&(a[:,0]<840)]
    if len(b):
        w=b[:,0]+.68*(800-b[:,2])
        print('L',i,y,round(w.min()),round(w.max()),b[w.argmin()].round(),b[w.argmax()].round())
