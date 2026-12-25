# Short fascia seams terminate against the rubber lens seals.
groove([[(432,-1912),(478,-1898),(527,-1885),(564,-1864),(592,-1830)]],r=2)
def corner_seam():
    a=lipring[40]
    b=at(-1634,z=565)
    w0,w1=sweep(a[0],a[2]),sweep(b[0],b[2])
    rows=[]
    for t in rng(15):
        w=mix(w0,w1,t)+20*sin(pi*t)
        y=mix(a[1],b[1],t)
        p=Vector(point(w,y))
        du=Vector(point(w+1,y))-Vector(point(w-1,y))
        dv=Vector(point(w,y+1))-Vector(point(w,y-1))
        n=du.cross(dv).normalized()
        d=du*(w1-w0+20*pi*cos(pi*t))+dv*(b[1]-a[1])
        v=n.cross(d).normalized()*1.86
        rows.append([p+n*1.35+v-d.normalized()*(3 if t==0 else 0),p+n*1.35-v-d.normalized()*(3 if t==0 else 0)])
    grid(K,rows)
corner_seam()
groove([[(1375,646),(1420,666),(1490,675),(1588,681),(1664,687),(1728,691)]],1,2.1)
# Trim along the rocker fold.
rows=[]
for y in [-852,-809,-748,-650,-525,-395,-260,-130,0,150,300,455,574,662,727,785,828,852]:
    z=245+.000009*(y+680)**2+smooth((y-608)/244)*90
    rows.append([(out(y,z+h)+d,y,z+h) for h,d in [(12,-5),(3,1),(0,4),(-10,5),(-57,-6)]])
grid(P,rows)
reartrim=target(["Body_Black","Body_Paint"])
# Raised surround to the lower rear valance.
rows=[]
for x,z in [(0,229),(153,229),(270,229),(300,236),(312,252),(319,277),(337,294),(386,300),(464,302),(533,304),(556,301),(568,288),(573,268),(576,244),(578,219)]:
    rows.append([(x,reartrim.ray_cast((x,2600,z),(0,-1,0))[0].y+d,z+h) for d,h in [(-9,6),(3,7),(9,2),(8,-5),(-13,-10)]])
grid(K,rows,True)

