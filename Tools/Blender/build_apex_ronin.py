"""Apex Ronin. Standalone Blender 5 build. Metres, +X left, -Y forward."""
import bpy, bmesh
from math import pi, sin, cos, radians
from mathutils import Vector as V, Matrix
from pathlib import Path

root=Path(__file__).resolve().parent
out=root
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC'
M={}
def material(name,color,met=0,rough=.35,coat=0,trans=0,emit=0):
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    M[name]=m
    m.diffuse_color=(*color,1)
    p=m.node_tree.nodes.get('Principled BSDF')
    for k,v in [('Base Color',(*color,1)),('Roughness',rough),('Metallic',met),('Coat Weight',coat),
                ('Coat Roughness',.115),('Transmission Weight',trans),('Emission Strength',emit),
                ('Emission Color',(*color,1)),('IOR',1.47)]:
        p.inputs[k].default_value=v
    if name in ['Glass','GlassLight']:p.inputs['IOR'].default_value=1.36
    return m
material('Paint',(.091,.109,.126),.73,.233,.45)
material('Glass',(.69,.78,.825),.01,.038,.03,.993)
material('GlassLight',(.665,.76,.83),0,.037,.04,.995)
material('GlassRed',(.43,.007,.012),.25,.18,.4,.26)
material('Light',(.72,.91,1),.05,.17,.1,0,6)
material('Taillight',(1,.012,.003),.1,.19,.12,0,4)
material('Tire',(.013,.014,.016),0,.51)
material('Rim',(.38,.4,.43),.91,.22,.2)
material('RimDark',(.052,.059,.067),.84,.32)
material('Disc',(.25,.25,.24),.83,.39)
material('Caliper',(.88,.145,.016),.43,.28,.3)
material('Black',(.008,.01,.013),.27,.345,.09)
material('Chrome',(.63,.68,.73),.98,.14)
material('Leather',(.071,.041,.032),0,.51)
material('Mirror',(.8,.87,.94),1,.038)
def seq(a,b,n): return [a+(b-a)*i/n for i in range(n+1)]
def mix(a,b,t): return a+(b-a)*t
def clamp(x): return min(1,max(0,x))
def ease(t):
    t=clamp(t)
    return t*t*(3-2*t)
def smooth(table,x):
    if x<=table[0][0]:return table[0][1]
    if x>=table[-1][0]:return table[-1][1]
    for i,((a,u),(b,v)) in enumerate(zip(table,table[1:])):
        if a<=x<=b:
            p,l=table[max(i-1,0)]
            q,h=table[min(i+2,len(table)-1)]
            t=(x-a)/(b-a)
            return mix(u,v,ease(t))+(b-a)*t*(1-t)*((1-t)*(v-l)/(b-p)-t*(h-u)/(q-a))
def spline(points,n=4):
    pts=list(map(V,points))
    result=[]
    for i,(p,q) in enumerate(zip(pts,pts[1:])):
        a,b=pts[max(0,i-1)],pts[min(i+2,len(pts)-1)]
        for t in seq(0,1,n)[:-1]:
            result.append(mix(p,q,ease(t))+.5*t*(1-t)*((q-a)*(1-t)-(b-p)*t))
    return result+[pts[-1]]
def fix(me):
    bm=bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(me)
    bm.free()
    me.update()
def mesh(name,verts,faces,mat='Paint',mirror=False,sub=0,thick=0,bevel=0,flat=False,crease=0):
    me=bpy.data.meshes.new(name)
    me.from_pydata(verts,[],faces)
    me.materials.append(M[mat])
    fix(me)
    ob=bpy.data.objects.new(name,me)
    sc.collection.objects.link(ob)
    if not flat: me.polygons.foreach_set('use_smooth',[True]*len(me.polygons))
    if crease:
        a=me.attributes.new('crease_edge','FLOAT','EDGE')
        counts={}
        for f in me.polygons:
            for e in f.edge_keys:counts[e]=counts.get(e,0)+1
        for e in me.edges:
            if counts[e.key]==1 and not (mirror and all(abs(me.vertices[j].co.x)<1e-6 for j in e.vertices)):
                a.data[e.index].value=crease
    if mirror:
        m=ob.modifiers.new('Bilateral tooling','MIRROR')
        m.merge_threshold=.00005
    if sub:
        m=ob.modifiers.new('Class A smoothing','SUBSURF')
        m.levels=m.render_levels=sub
    if thick:
        m=ob.modifiers.new('Panel gauge','SOLIDIFY')
        m.thickness=thick
        m.offset=0
    if bevel:
        m=ob.modifiers.new('Edge radius','BEVEL')
        m.width=bevel
        m.segments=2 if bevel>=.008 else 1
        m.limit_method='ANGLE'
        m.angle_limit=.46
        m.harden_normals=True
        ob.modifiers.new('Face normals','WEIGHTED_NORMAL')
    return ob
def grid(name,rows,mat='Paint',loop=False,**kw):
    n=len(rows[0])
    f=[]
    for i in range(len(rows)-1):
        for j in range(n if loop else n-1):
            a,b=i*n+j,i*n+(j+1)%n
            f.append((a,b,b+n,a+n))
    return mesh(name,[p for row in rows for p in row],f,mat,**kw)
def solid(name,rows,mat='Black',**kw):
    n=len(rows[0])
    f=[list(range(n-1,-1,-1)),list(range((len(rows)-1)*n,len(rows)*n))]
    for i in range(len(rows)-1):
        for j in range(n):
            a,b=i*n+j,i*n+(j+1)%n
            f.append((a,b,b+n,a+n))
    return mesh(name,[p for row in rows for p in row],f,mat,**kw)
def box(name,c,size,mat='Black',r=.004,mirror=False,rot=None):
    tr=rot or Matrix.Identity(3)
    return solid(name,[[V(c)+tr@V((i*size[0]/2,j*size[1]/2,k*size[2]/2)) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]] for k in (-1,1)],mat,bevel=r,mirror=mirror,flat=not r)
def tube(name,path,r,mat='Black',mirror=False,n=8,closed=False):
    path=list(map(V,path))
    rows=[]
    a=None
    for i,p in enumerate(path):
        d=(path[(i+1)%len(path) if closed else min(i+1,len(path)-1)]-path[i-1 if i or closed else 0]).normalized()
        if a is None:a=d.orthogonal().normalized()
        b=d.cross(a).normalized()
        a=b.cross(d).normalized()
        rows.append([p+r*(cos(t)*a+sin(t)*b) for t in seq(0,2*pi,n)[:-1]])
    if closed:
        return mesh(name,sum(rows,[]),[(i*n+j,i*n+(j+1)%n,(i+1)%len(rows)*n+(j+1)%n,(i+1)%len(rows)*n+j) for i in range(len(rows)) for j in range(n)],mat,mirror=mirror)
    return solid(name,rows,mat,mirror=mirror)
def lathe(name,c,axis,profile,mat,segments=64,mirror=False):
    d=V(axis).normalized()
    u=d.orthogonal().normalized()
    v=d.cross(u)
    rows=[[V(c)+d*x+r*(u*cos(t)+v*sin(t)) for x,r in profile] for t in seq(0,2*pi,segments)[:-1]]
    n=len(profile)
    return mesh(name,sum(rows,[]),[(i*n+j,i*n+(j+1)%n,(i+1)%segments*n+(j+1)%n,(i+1)%segments*n+j) for i in range(segments) for j in range(n)],mat,mirror=mirror)
def axis_cyl(name,c,axis,r,length,mat,segments=32,mirror=False,bevel=0):
    d=V(axis).normalized()
    u=d.orthogonal().normalized()
    v=d.cross(u)
    return solid(name,[[V(c)+d*x+r*(u*cos(t)+v*sin(t)) for t in seq(0,2*pi,segments)[:-1]] for x in (-length/2,length/2)],mat,mirror=mirror,bevel=bevel,flat=not bevel)

# Body tooling. Stations are developed in a straight coordinate system.
# Roll the ends around the corners together after fitting the lighting.
F,B=-2.134,2.139
def belt(y):
    return smooth([(F,.697),(-1.7,.74),(-.86,.797),(.4,.83),(1.4,.852),(B,.857)],y)
def plan(y):
    return smooth([(F,.851),(-1.37,.884),(-.65,.855),(.12,.852),(1.28,.892),(1.8,.884),(B,.86)],y)
def sx(y,z):
    d=belt(y)-z
    return plan(y)+smooth([(-.03,-.073),(0,-.045),(.021,-.023),(.083,-.001),(.093,.001),(.103,-.003),(.135,-.017),(.315,-.022),(.428,-.03),(.51,-.05),(.71,-.07)],d)
def side(y,z,dx=0):return V((sx(y,z)+dx,y,z))
def skin(name,rows,mat='Paint',m=True,g=.004,loop=False):
    return grid(name,rows,mat,mirror=m,thick=g,loop=loop)
def deck(y,u):
    # Outer shoulder and two taut power creases beside the hood.
    d=smooth([(0,.027),(.36,.024),(.63,.017),(.734,.011),(.75,.011),(.82,.017),(.849,.018),(.92,.013),(.98,.005),(1,0)],abs(u))
    return V(((plan(y)-.045)*u,y,belt(y)+d))
def seam(name,path,r=.003,mat='Black',m=True):
    if m and abs(path[0][0])<1e-6:
        path=[(-x,y,z) for x,y,z in path[:0:-1]]+path
        m=False
    return tube(name,path,r,mat,m,8)
# The outer sheet stops at the actual wheel opening. Paired polygons
# define its inner rolled lip and the outer edge of the riveted flare.
def arch(c,rear):
    dz=.019 if rear else 0
    a=[(.38,.124),(.373,.284),(.362,.418),(.296,.560),(.215,.642),(.145,.664),(0,.669)]
    b=[(.459,.124),(.452,.296),(.435,.444),(.358,.6),(.254,.697),(.16,.717),(0,.722)]
    def path(p):
        pts=[(x,z+dz*ease((z-.3)/.3)) for x,z in p]
        pts=[(-x,z) for x,z in pts[:-1]]+pts[::-1]
        q=[V(v) for v in pts]
        result=[q[0]]
        for x,y,z in zip(q,q[1:],q[2:]):
            l,r=mix(y,x,.23),mix(y,z,.23)
            result += [mix(mix(l,y,t),mix(y,r,t),t) for t in seq(0,1,3)]
        return result+[q[-1]]
    inner,outer=path(a),path(b)
    rows=[]; liner=[]; seals=[]; rim=[]
    for i,(p,q) in enumerate(zip(inner,outer)):
        y,z=p; y+=c
        u,v=q; u+=c
        w=.948+rear*.004-.017*ease((.256-z)/.138)
        def lip(t,x):return (x,mix(y,u,t),mix(z,v,t))
        rows.append([lip(0,w-.026),lip(0,w-.007),lip(.024,w-.002),lip(.08,w),lip(.39,w),lip(.47,w-.002),lip(.54,w-.006),lip(.9,sx(u,v)+.014),lip(.97,sx(u,v)+.007),lip(1,sx(u,v)-.003)])
        liner.append([(.461 if not rear else .597,y,z),(w-.019,y,z)])
        seals.append(side(u,v,.001))
        rim.append(lip(.025,w-.004))
        if i in (0,5,9,13,17,22,28,32,36,40,45):
            h=V(lip(.259,w+.0005))
            if i==0 or i==len(inner)-1:h.z+=.032; h.x+=.004
            axis_cyl('Countersink',h,(1,0,0),.01,.007,'Black',12,True)
            axis_cyl('Cap screw',h+V((.004,0,0)),(1,0,0),.006,.004,'Rim',6,True)
    skin('Overfender',rows)
    skin('Wheel vault',liner,'Black')
    seam('Arch gasket',seals,.0032)
    seam('Rolled edge',rim,.003)
    x0=liner[0][0][0]
    solid('Blind wheelhouse',[[(x,c+y,z) for y,z in inner] for x in (x0-.012,x0+.002)],mirror=True)
    return [(c+p.x,p.y) for p in inner]
front=arch(-1.28,False)
rear=arch(1.28,True)
# Use an identical number of sections in each loft, with denser sampling at the shoulder.
def flank(base):
    rows=[]
    for y,z in base:
        d=belt(y)-z
        cuts=[0,.011,.024,.053,.077,.087,.093,.099,.108,.133,.16]
        cuts=[v*min(1,d/.165) for v in cuts]
        rows.append([side(y,belt(y)-v) for v in cuts+seq(cuts[-1],d,9)[1:]])
    skin('Flank',rows)
def run(a,b,n):return [(y,.124) for y in seq(a,b,n)]
flank(run(F,front[0][0],12)[:-1]+front+run(front[-1][0],-.688,6)[1:])
flank(run(-.683,.663,22))
flank(run(.668,rear[0][0],6)[:-1]+rear+run(rear[-1][0],B,12)[1:])
for y in (-.6855,.6655):
    seam('Door reveal',[side(y,z,-.0025) for z in seq(.128,belt(y),50)],.004)
seam('Rocker reveal',[side(y,.19) for y in seq(-.684,.665,36)],.0026)
for a,b,lo,hi in [(F,-2.012,0,1),(-2.007,-.925,.745,1),(-.92,-.76,0,1),(-.76,1.41,.917,1),(1.41,1.66,0,1),(1.665,2.06,0,.78),(1.665,2.06,.786,1),(2.065,B,0,1)]:
    skin('Upper body',[[deck(y,u) for u in seq(lo,hi,max(9,int((hi-lo)*23)))] for y in seq(a,b,max(3,int((b-a)*14)))])
for y in (-2.0095,-.9225,1.6625,2.0625):
    seam('Cross reveal',[deck(y,u)-V((0,0,.0007)) for u in seq(0,1,20)],.0037)
for a,b,u in [(-2.01,-.922,.742),(1.66,2.065,.783)]:
    seam('Panel reveal',[deck(y,u)-V((0,0,.0007)) for y in seq(a,b,33)],.0037)
for y in (-.6855,.6655):
    seam('Belt cut',[deck(y,u) for u in seq(.94,1,8)],.0027)
# Rocker, undertray and sealed bulkheads
box('Floor',(0,0,.147),(.926,4.114,.065),'Black',.02)
box('Keel',(0,0,.151),(1.61,1.79,.068),'Black',.012)
for sign in [-1,1]:
    box('Crash rail',(0,sign*1.854,.31),(1.49,.353,.36),'Black',.024)
    box('Bulkhead',(0,sign*.804,.459),(1.58,.114,.52),'Black',.021)
for m,p in [('Paint',[(.775,.114),(.905,.109),(.903,.14),(.828,.198),(.772,.19)]),('Black',[(.76,.089),(.926,.08),(.926,.104),(.882,.122),(.76,.114)])]:
    solid('Sill blade',[[(x+.016*(y/.89)**2,y,z+.013*(y/.89)**2) for x,z in p] for y in seq(-.902,.902,20)],m,mirror=True,bevel=.006)


# A shared cant rail closes the glass and the side panels to the same curve.
def rail(y,t):
    return V((.764-.154*t+.017*sin(pi*t)-.012*((y-.35)/1.35)**2,y,mix(belt(y)+.007,1.228+.009*(1-((y-.28)/.56)**2),t)))
def ends(t,back):
    return mix(1.59,.739,t)+.024*sin(pi*t) if back else mix(-.834,-.151,t)-.033*sin(pi*t)
def screen(u,t,back=False):
    y=ends(t,back)
    p=rail(y,t)
    p.x*=u
    p.y+=(1-u*u)*mix(.088,.045,t)*(1 if back else -1)
    p.z+=(1-u*u)*(.022+.012*sin(pi*t))
    return p
def canopy(y,t):
    return rail(y,t)
def sash(u,t,k):
    cut=[ends(t,False),ends(t,False)+.058,.602-.031*t,.671-.018*t,ends(t,True)]
    return rail(mix(cut[k],cut[k+1],u),t)
for back in (False,True):
    for a,b,lo,hi,mat in [(0,1,0,.065,'Black'),(0,1,.953,1,'Black'),(0,.944,.065,.953,'Glass'),(.944,1,.065,.953,'Black')]:
        skin('Glazing',[[screen(u,t,back) for u in seq(a,b,18 if a==0 else 3)] for t in seq(lo,hi,15 if hi-lo>.2 else 3)],mat)
    seam('Drip moulding',[screen(1,t,back) for t in seq(0,1,24)],.009,'Paint')
    seam('Window rubber',[screen(u,0,back) for u in seq(0,1,24)],.011)
    seam('Header',[screen(u,1,back) for u in seq(0,1,24)],.012,'Paint')
def roof(u,v):
    a=screen(u,1);b=screen(u,1,True)
    p=mix(a,b,v)
    p.z+=.02*4*v*(1-v)+.006*(1-u*u)
    return p
skin('Roof',[[roof(u,v) for u in seq(0,1,16)] for v in seq(0,1,13)])
seam('Cant rail',[roof(1,t) for t in seq(0,1,32)],.012,'Paint')
for k,m in enumerate(['Paint','Glass','Black','Paint']):
    for a,b,mat in ([(0,.054,'Black'),(.054,.957,m),(.957,1,'Black')] if k==1 else [(0,1,m)]):
        skin('Window frame',[[sash(u,t,k) for u in seq(0,1,15 if k in (1,3) else 3)] for t in seq(a,b,14 if b-a>.1 else 2)],mat)
    seam('Waist seal',[sash(u,0,k) for u in seq(0,1,24)],.009,'Black' if k<3 else 'Paint')
    seam('Roof edge',[sash(u,1,k) for u in seq(0,1,24)],.01,'Paint')
for u in (0,1):seam('Glass channel',[sash(u,t,1) for t in seq(0,1,24)],.008)
def ventpt(u,t,x=0):
    return rail(mix(.734-.028*t,ends(t,True)-.122,u),t)+V((x,0,0))
skin('Quarter inset',[[ventpt(u,t,.006) for u in seq(0,1,12)] for t in seq(.106,.806,16)],'Black')
for t in seq(.153,.758,6):
    skin('Quarter shutter',[[ventpt(u,t+dt,dx) for dt,dx in [(-.041,.033),(-.025,.032),(.033,.011),(.038,0)]] for u in seq(.019,.972,12)],'RimDark')
# Behind the glass, a parcel shelf and a dark inner frame hide the body cavities.
box('Rear shelf',(0,1.145,.796),(1.497,.91,.068),'Black',.02)
box('Dash pad',(0,-.674,.742),(1.49,.427,.094),'Black',.028)
box('Inner sill',(.751,0,.512),(.074,1.652,.538),'Black',.029,True)
# Scuttle trim follows the inside contour of the windscreen.
skin('Scuttle',[[screen(u,.009)+V((0,dy,dz)) for u in seq(0,1,25)] for dy,dz in [(.001,-.002),(.09,.006),(.188,.007),(.226,-.038),(.245,-.065)]],'Black')
for a in (-.88,-.015):
    def wipe(u,t,h):return screen(u,t)+V((0,-.6*h,.8*h))
    tube('Wiper blade',[wipe(a+u,.089+.011*sin(u*4),.007) for u in seq(0,.765,18)],.006,'Black')
    tube('Wiper arm',[wipe(a+.38,.095,.011),wipe(a+.487,.075,.016),wipe(a+.68,.018,.016),wipe(a+.68,.017,-.008)],.005,'RimDark')
# Mirrors
tube('Stalk',[(.758,-.554,.849),(.849,-.538,.901),(.928,-.527,.921)],.017,'Black',True,12)
box('Foot',(.751,-.552,.854),(.044,.124,.065),'Black',.019,True)
box('Mirror shell',(.948,-.538,.946),(.209,.112,.12),'Paint',.033,True)
box('Mirror gasket',(.948,-.487,.946),(.19,.022,.103),'Black',.01,True)
box('Mirror lens',(.948,-.475,.946),(.171,.009,.087),'Mirror',.004,True)
# Release handle, extractor, amber marker
def detail(name,pts,dx,mat,rad=.002):
    return solid(name,[[side(y,z,d) for y,z in pts] for d in (-.009,dx)],mat,mirror=True,bevel=rad)
detail('Handle cup',[(.371,.587),(.554,.594),(.562,.633),(.378,.627)],.005,'Black',.005)
detail('Pull',[(.386,.604),(.541,.61),(.544,.626),(.389,.62)],.009,'RimDark')
detail('Front fender vent',[(-.815,.256),(-.751,.287),(-.715,.601),(-.818,.59)],.015,'Black',.004)
for i in range(6):
    z=.308+i*.045
    detail('Extractor slat',[(-.818,z),(-.755+.005*i,z+.009),(-.754+.005*i,z+.018),(-.818,z+.009)],.02,'RimDark')
detail('Marker',[(-1.987,.516),(-1.838,.527),(-1.836,.548),(-1.986,.537)],.006,'Caliper')
# Open the bonnet around the off-centre extraction duct.
def hood(a,b,low,high,n):
    skin('Bonnet',[[deck(y,u) for u in seq(low(y),high(y),n)] for y in seq(a,b,max(4,round(16*(b-a))))],m=False)
def edge(y,sign):
    return .379+sign*(.128+.056*(y+1.674)/.402)
for a,b in [(-2.007,-1.674),(-1.272,-.925)]:
    hood(a,b,lambda y:-.739,lambda y:.739,42)
hood(-1.674,-1.272,lambda y:-.739,lambda y:edge(y,-1),26)
hood(-1.674,-1.272,lambda y:edge(y,1),lambda y:.739,9)
def duct(u,t,d):
    y=mix(-1.674,-1.272,t)
    p=deck(y,edge(y,u))
    p.z+=d
    return p
skin('Hood inset',[[duct(u,t,-.036) for u in seq(-1.07,1.07,12)] for t in seq(-.012,1.012,9)],'Black',False)
for i in [-1,1]:
    skin('Duct side',[[duct(i,t,k) for k in (-.039,0)] for t in seq(0,1,7)],'Black',False)
    skin('Duct end',[[duct(u,(i+1)/2,k) for k in (-.039,0)] for u in seq(-1,1,9)],'Black',False)
for t in seq(.128,.96,5):
    skin('Duct vane',[[duct(u,t+dt,k) for dt,k in [(-.079,-.027),(-.035,-.002),(-.022,.001),(.027,.001)]] for u in seq(-1.013,1.013,8)],'RimDark',False)
# Kick-up on the trailing panel
solid('Ducktail',[[((plan(B)-.049)*u,y,belt(B)+z+.025*(1-u*u)) for y,z in [(1.983,-.014),(2.024,.012),(2.125,.064),(2.153,.063),(2.139,-.016)]] for u in seq(-1,1,42)],'Paint',bevel=.008)


# The fascias have actual returns into the lamp shelf and the cooling slot.
def face(y,z0,z1,offset=0,mat='Paint',limits=(0,1),n=10):
    skin('Valance',[[ (u*sx(y,z),y+offset,z) for u in seq(*limits,18)] for z in seq(z0,z1,n)],mat)
def band(y,profile,m='Paint'):
    skin('Fascia',[[ (u*sx(y,z),y+offset,z) for u in seq(0,1,20)] for z,offset in profile],m)
for aft in [False,True]:
    y=B if aft else F
    d=-1 if aft else 1
    lo,hi=(.546,.763) if aft else (.467,.634)
    skin('Brow',[[mix(V((u*sx(y,hi),y,hi)),deck(y,u),t)+V((0,-d*.007*sin(t*pi),0)) for u in seq(0,1,20)] for t in seq(0,1,6)])
    band(y,[(hi+.001,0),(hi-.005,.005*d),(hi-.009,.014*d),(hi-.009,.069*d)])
    band(y,[(lo,0),(lo+.006,.004*d),(lo+.009,.012*d),(lo+.009,.07*d)])
    face(y,lo+.004,hi-.005,d*.059,'Black')
    skin('End closure',[[(sx(y,z)-a,y+b*d,z) for a,b in [(0,0),(.016,0),(.022,.006),(.022,.065)]] for z in seq(lo,hi,12)],'Black')
    # Turn the end panels into the flanks, with a dark return along the reveal.
    for a,b in [(.124,lo),(hi,belt(y))]:
        skin('Corner',[[side(y+d*dy,z,off) for dy,off in [(.068,-.008),(.004,-.001),(-.003,-.003),(-.004,-.01),(.011,-.023),(.077,-.026)]] for z in seq(a,b,18)])
    if not aft:
        band(F,[(lo,0),(.447,-.007),(.426,-.011),(.385,-.01),(.375,-.006),(.367,.005),(.36,.043)])
        face(F,.19,.365,.039,'Black')
        band(F,[(.124,0),(.142,-.009),(.165,-.012),(.181,-.007),(.19,.001),(.196,.043)])
        for p in [[(.537,.365),(.597,.365),(.533,.188),(.47,.188)],[(.753,.365),(.829,.368),(.794,.18),(.723,.183)]]:
            solid('Splitter pier',[[(x,F+a,z) for x,z in p] for a in [-.005,.06]],'Paint',mirror=True,bevel=.007)
        for z in seq(.219,.339,4):
            half=.473+.378*(z-.188)
            solid('Grille spline',[[(x,F+d,z+h) for d,h in [(.012,-.003),(.012,.002),(.016,.004),(.043,.004),(.043,-.004)]] for x in seq(-half,half,18)],'RimDark')
        for x in seq(-.464,.464,22):
            box('Grille web',(x,F+.029,.277),(.006,.019,.168),'Black',.001)
        for z in (.229,.277,.325):
            box('Side vane',(.651+(z-.277)*.263,F+.023,z),(.185-.185*(z-.277),.037,.011),'Black',.0025,True)
        for xw,yt,bot,top,mat in [(.859,F-.032,.099,.135,'Black'),(.889,F-.062,.077,.102,'RimDark')]:
            solid('Splitter', [[(x,y,z) for y,z in [(yt,bot),(yt,top),(-1.699,top),(-1.699,bot)]] for x in seq(-xw,xw,40)],mat,bevel=.006)
    else:
        band(B,[(lo,0),(.522,.009),(.472,.012),(.426,.009),(.39,0),(.347,-.016),(.304,-.049),(.273,-.062)])
        face(B,.125,.298,-.083,'Black')
        band(B,[(.127,-.1),(.12,-.054),(.104,-.041),(.093,-.061),(.107,-.187)],'RimDark')
        for x in (.141,.309,.458):
            solid('Diffuser vane',[[(x+k,y,z) for y,z in [(1.835,.13),(2.101,.261),(2.116,.127),(1.881,.081)]] for k in (-.008,.008)],'RimDark',mirror=True,bevel=.004)
        box('Diffuser',(0,1.969,.153),(1.053,.327,.072),'Black',.018)
        solid('Rear cheeks',[[(x,B+a,z) for x,z in [(.717,.149),(.788,.126),(.791,.312),(.722,.326)]] for a in (-.117,-.048)],'Paint',mirror=True,bevel=.007)
        band(B,[(.444,.008),(.448,.016),(.458,.016),(.462,.008)],'Black')
# Side walls capture the face of each cover inside its painted return.
for y,sign,w,lo,hi in [(F,1,.817,.473,.628),(B,-1,.8,.553,.755)]:
    skin('Outer bezel',[[ (x,y+sign*d,z) for x,d in [(w-.004,.061),(w-.004,.007),(w,.001),(sx(y,z)-.009,.001),(sx(y,z)-.007,.036)]] for z in seq(lo,hi,13)],'Black')
skin('Parcel trim',[[deck(y,u)+V((0,0,.005)) for u in seq(0,.914,18)] for y in seq(1.405,1.58,4)],'Black')
# Lamp units. A dark lens mask, stepped reflector, and luminous square iris.
for x in (.571,.716):
    for z in (.515,.586):
        for a,w,h,d,m,r in [(.042,.142,.07,.042,'RimDark',.009),(.021,.126,.064,.013,'Black',.005),(.016,.073,.061,.012,'Chrome',.005),(.01,.062,.054,.009,'Light',.004),(.006,.048,.041,.008,'Rim',.003),(.002,.035,.034,.007,'Light',.003)]:
            box('Projector',(x,F+a+.009,z),(w,d,h),m,r,True)
        for i in [-1,1]:
            box('Reflector', (x+i*.047,F+.025,z),(.009,.013,.046),'Disc',.003,True)
skin('Optical shield',[[(x,F+.001,z) for x in seq(0,.82,35)] for z in (.474,.55,.626)],'GlassLight')
for i,(l,r) in enumerate([(.018,.18),(.194,.368),(.383,.465)]):
    box('Signature base',((l+r)*.5,F+.034,.553),(r-l,.054,.035),'RimDark',.006,True)
    box('Daylight',((l+r)*.5,F+.008,.554),(r-l-.004,.008,.012),'Light',.003,True)
for z in (.476,.625):seam('Lamp retainer',[(x,F+.004,z) for x in seq(0,.82,28)],.004)
for i in range(12):
    x=.218+i*.05
    for j in range(3):
        z=.597+.057*j
        box('Pixel lens',(x,B-.036,z),(.046,.053,.045),'GlassRed',.006,True)
        box('LED',(x,B-.012,z),(.032,.011,.022 if j!=1 else .012),'Taillight',.004,True)
skin('Light cover',[[(x,B-.001,z) for x in seq(.185,.802,26)] for z in (.556,.659,.753)],'GlassLight')
for z in (.556,.753):seam('Lens channel',[(x,B-.004,z) for x in seq(.18,.805,24)],.004)
for z in [.597,.654,.711]:
    box('Link',(0,B-.041,z),(.391,.042,.007),'RimDark',.003)
# Single right-side tailpipe with a rolled metal rim and black bore.
tip=V((-.619,2.173,.206))
lathe('Exhaust',tip,(0,1,0),[(-.24,.056),(-.109,.064),(-.024,.071),(-.004,.071),(0,.068),(0,.062),(-.007,.06),(-.23,.053)],'Chrome',48)
lathe('Carbon lining',tip,(0,1,0),[(-.22,.058),(-.006,.061),(-.006,.057),(-.22,.05)],'Black',48)
axis_cyl('Baffle',tip-V((0,.121,0)),(0,1,0),.057,.012,'Black',40)

# The tyre, turned barrel, machined spokes and rotor are a single
# multi-material local mesh per corner. The calipers stay on the chassis.
def wheel(front,sgn):
    x,y,R,w=(.79,-1.28,.322,.255) if front else (.785,1.28,.332,.285)
    center=V((sgn*x,y,R))
    h=w/2
    vs=[]; fs=[]; ids=[]
    mats=['Tire','RimDark','Rim','Black','Disc','Chrome']
    def points(rows,mat,wrap=False):
        base=len(vs);N=len(rows[0]);K=len(rows)
        vs.extend((sgn*a,b,c) for row in rows for a,b,c in row)
        def face(*args):
            fs.append([base+j for j in args])
            ids.append(mats.index(mat))
        for i in range(K if wrap else K-1):
            for j in range(N):
                n=(j+1)%N
                t=(i+1)%K
                face(i*N+j,i*N+n,t*N+n,t*N+j)
        if not wrap:
            face(*range(N))
            face(*range((K-1)*N,K*N))
    def ring(prof,mat,n=72):
        points([[(a,r*cos(t),r*sin(t)) for a,r in prof] for t in seq(0,2*pi,n)[:-1]],mat,True)
    def disk(a,b,c,r,d,mat,n=12):
        points([[(u,b+r*cos(t),c+r*sin(t)) for t in seq(0,2*pi,n)[:-1]] for u in [a-d,a]],mat)

    prof=[(-h+.011,.228),(-h,.263),(-h,R-.041),(-h+.007,R-.021),(-h+.019,R-.01),(-h+.029,R-.006),(h-.029,R-.006),(h-.016,R-.011),(h-.006,R-.022),(h-.002,R-.041),(h-.002,.265),(h-.006,.239),(h-.014,.228)]
    ring(prof,'Tire',96)
    for r in (.249,.256,.282):
        ring([(h-.005,r-.0015),(h-.001,r),(h-.005,r+.0015)],'Tire',80)
    for k in range(56):
        t=k*pi/28
        for sign in (-1,1):
            for cells in [[(.004,0,R),(.307*h,.023,R)],[(.354*h,.025,R),(.645*h,.043,R)],[(.695*h,.045,R),(h-.025,.064,R-.001),(h-.012,.079,R-.011),(h-.006,.088,R-.02)]]:
                points([[(sign*u,r*cos(t+dt+e),r*sin(t+dt+e)) for e,r in [(-.047,rr-.009),(-.047,rr),(.047,rr),(.047,rr-.009)]] for u,dt,rr in cells],'Tire')
    ring([(-.002,R-.012),(-.002,R),(.002,R),(.002,R-.012)],'Tire',112)
    # Raised sidewall indicators, interrupted bands and rim-protection ribs.
    for i in range(40):
        t=i*pi/20
        def stamp(a,r,offset):
            return (a,r*cos(t+offset),r*sin(t+offset))
        if i%10<7 and abs(cos(t))>.39:
            points([[stamp(a,r,d) for r,d in [(.263,-.021),(.277,.004),(.277,.024),(.263,-.001)]] for a in [h-.002,h]],'Tire')
    # Moulded text is built from shallow solid strokes, curved onto each
    # sidewall. It shares the rubber material and the rotating wheel pivot.
    glyph={
       'A':[[(-.5,0),(0,1),(.5,0)],[(-.27,.4),(.27,.4)]],
       'P':[[(-.4,0),(-.4,1),(.31,1),(.46,.79),(.36,.51),(-.36,.51)]],
       'E':[[(-.42,0),(-.42,1)],[(-.4,0),(.46,0)],[(-.4,.51),(.36,.51)],[(-.4,1),(.46,1)]],
       'X':[[(-.48,0),(.48,1)],[(-.48,1),(.48,0)]]}
    for word,angle in [('APEX',pi/2),('APEX',1.5*pi)]:
        for i,char in enumerate(word):
            for path in glyph[char]:
                for j,(a,b) in enumerate(zip(path,path[1:])):
                    vec=(V(b)-V(a)).normalized()
                    perp=V((-vec.y,vec.x))*.087
                    def emb(pt,d):
                        theta=angle-sgn*((i-(len(word)-1)*.5)*.091+pt.x*.066)
                        rr=.259+.021*pt.y
                        return (d,rr*cos(theta),rr*sin(theta))
                    points([[emb(p,d) for p in (V(a)-perp,V(a)+perp,V(b)+perp,V(b)-perp)] for d in [h-.004,h-.00002*j]],'Tire')

    ring([(-h+.013,.232),(h-.014,.234),(h-.013,.221),(-h+.013,.212)],'RimDark',88)
    ring([(h-.017,.233),(h-.009,.239),(h-.004,.238),(h-.003,.23),(h-.007,.225),(h-.024,.224),(h-.03,.219),(h-.049,.217),(h-.054,.212),(h-.055,.199),(h-.067,.199),(h-.067,.225)],'Rim',96)
    ring([(h-.01,.238),(h-.006,.24),(h-.003,.239),(h-.003,.234),(h-.011,.232)],'Chrome',96)
    for j in range(30):
        t=j*pi/15
        disk(h-.051,.207*cos(t),.207*sin(t),.0058,.007,'Black',10)
        disk(h-.048,.207*cos(t),.207*sin(t),.004,.006,'Chrome',6)
    h-=.068
    ring([(h-.079,.094),(h-.079,.19),(h-.047,.19),(h-.047,.094)],'Disc')
    ring([(h-.046,.186),(h-.046,.189),(h-.044,.189),(h-.044,.186)],'RimDark')
    disk(h-.039,0,0,.103,.044,'RimDark',48)
    ring([(h-.041,.099),(h-.036,.1),(h-.036,.104),(h-.04,.104)],'Disc',56)
    ring([(h-.0467,.109),(h-.0462,.11),(h-.0467,.112)],'RimDark',44)
    for k in range(10):
        t=k*pi/5
        disk(h-.035,.087*cos(t),.087*sin(t),.0052,.007,'Disc',8)
    for r in [.12,.18]:
        ring([(h-.0471,r-.0005),(h-.0468,r),(h-.0471,r+.0005)],'RimDark',44)
    for j in range(24):
        for k,r in enumerate([.133,.158,.175]):
            t=(j+.2*k)*pi/12
            disk(h-.0465,r*cos(t),r*sin(t),.004,.003,'Black',7)
    for j in range(5):
        t=j*2*pi/5+pi/2
        def section(a,r,d):
            return [(a+da,r*cos(t)-db*sin(t),r*sin(t)+db*cos(t)) for da,db in [(-.023,-d),(-.006,-d),(-.001,-d+.006),(.001,0),(-.001,d-.006),(-.006,d),(-.023,d)]]
        points([section(h+a,r,d) for a,r,d in [(-.009,.041,.039),(-.004,.076,.031),(.013,.146,.021),(.015,.183,.022),(.009,.205,.031)]],'RimDark')
        b,c=.043*cos(t+.58),.043*sin(t+.58)
        disk(h+.007,b,c,.011,.02,'Black')
        disk(h+.011,b,c,.007,.02,'Chrome',6)
    disk(h+.003,0,0,.064,.043,'RimDark',36)
    ring([(h-.003,.064),(h+.007,.064),(h+.007,.06),(h-.003,.061)],'RimDark',36)
    disk(h+.011,0,0,.03,.019,'Chrome',36)
    disk(h+.013,0,0,.026,.004,'Black',36)
    name='Wheel_'+('F' if front else 'R')+('L' if sgn>0 else 'R')
    o=mesh(name,vs,fs,'Tire')
    for m in mats[1:]:o.data.materials.append(M[m])
    o.data.polygons.foreach_set('material_index',ids)
    o.location=center
    o.data.set_sharp_from_angle(angle=radians(40))
    rel=1 if front else -1
    box('Fixed caliper',center+V((sgn*(h-.077),.151*rel,0)),(.077,.069,.177),'Caliper',.024)
for side in [-1,1]:
    wheel(True,side)
    wheel(False,side)


# Passenger cell, floating instrument cowl and two composite sport seats.
box('Cabin pan',(0,.008,.204),(1.426,1.66,.102),'Black',.034)
box('Door card',(.713,-.015,.454),(.079,1.38,.447),'Leather',.032,True)
box('Door armrest',(.648,-.044,.443),(.093,.621,.071),'Black',.028,True)
box('Tunnel',(0,.005,.35),(.219,1.23,.219),'Black',.042)
box('Console lid',(0,.22,.472),(.21,.41,.054),'Leather',.023)
box('Switch pack',(0,-.139,.466),(.182,.231,.031),'RimDark',.012)
for i in [-1,0,1]:
    box('Gear selector',(i*.047,-.175,.491),(.035,.059,.022),'Chrome',.004)
axis_cyl('Drive mode',(0,-.091,.494),(0,0,1),.033,.036,'Caliper',18,False,.002)
box('IP carrier',(0,-.546,.548),(1.354,.245,.21),'Black',.037)
box('Center display',(0,-.411,.555),(.263,.028,.16),'RimDark',.012)
box('Display glass',(0,-.394,.555),(.249,.009,.148),'Black',.004)
for x in [.563,.217]:
    box('HVAC bezel',(x,-.422,.58),(.129,.017,.065),'RimDark',.008,True)
    for z in [.563,.579,.595]:
        box('HVAC vane',(x,-.408,z),(.11,.014,.006),'Black',0,True)
box('Digital binnacle',(.359,-.496,.66),(.356,.195,.118),'Black',.04)
box('Instrument screen',(.359,-.393,.653),(.311,.014,.102),'RimDark',.006)
tube('Contrast dashboard piping',spline([(-.658,-.447,.633),(-.28,-.427,.638),(0,-.423,.639),(.23,-.425,.639),(.61,-.441,.631)]),.0025,'Caliper',False,6)
def seatrow(z,y,w,d):
    return [(.361+u*w,y+v*d,z) for u,v in [(-.98,-1),(-.86,-1.12),(-.655,-.51),(-.36,-.35),(.36,-.35),(.655,-.51),(.86,-1.12),(.98,-1),(1,.11),(.77,.54),(0,.7),(-.77,.54),(-1,.11)]]
solid('Bucket shell',[seatrow(*data) for data in [(.275,.226,.221,.115),(.374,.251,.225,.124),(.548,.309,.207,.118),(.696,.36,.25,.134),(.756,.382,.252,.117),(.821,.405,.165,.091),(.878,.435,.148,.085),(.984,.461,.13,.078),(1.009,.466,.122,.068)]],'Black',sub=1,mirror=True)
solid('Seat insert',[seatrow(*data) for data in [(.301,.192,.189,.115),(.407,.22,.194,.126),(.53,.261,.175,.1),(.67,.309,.203,.113),(.746,.33,.213,.107),(.78,.357,.169,.103)]],'Leather',sub=1,mirror=True)
box('Head cushion',(.361,.389,.893),(.23,.115,.194),'Leather',.047,True,Matrix.Rotation(-.19,3,'X'))
box('Seat base',(.361,.061,.302),(.433,.536,.129),'Leather',.049,True)
for sgn in [-1,1]:
    box('Thigh bolster',(.361+.18*sgn,.04,.363),(.092,.478,.144),'Leather',.043,True)
    tube('Seat piping',spline([(.361+.173*sgn,-.161,.427),(.361+.18*sgn,.119,.441),(.361+.17*sgn,.167,.568),(.361+.207*sgn,.227,.729),(.361+.11*sgn,.322,.837),(.361+.094*sgn,.371,.971)]),.0035,'Caliper',True,6)
    box('Harness slot',(.361+.085*sgn,.303,.75),(.091,.018,.039),'RimDark',.008,True)
    box('Harness aperture',(.361+.085*sgn,.292,.75),(.071,.012,.026),'Black',.005,True)
tube('Harness',[(.599,.41,.864),(.621,.166,.333)],.019,'Black',True,6)
# Steering parts are joined after bevel evaluation in wheel-local space.
hub=V((.359,-.162,.668))
column=V((0,.93,.367)).normalized()
ex=V((1,0,0))
ez=ex.cross(column)
def steer(x,y,z):return hub+ex*x+column*y+ez*z
axis_cyl('Column',hub-.151*column,column,.039,.322,'Black',24)
parts=[]
parts.append(tube('Grip',[steer(.166*cos(a),0,max(-.131,.162*sin(a))) for a in seq(0,2*pi,56)[:-1]],.0175,'Leather',n=10,closed=True))
parts.append(axis_cyl('Airbag',hub,column,.065,.061,'Black',32,bevel=.009))
parts.append(axis_cyl('Boss',hub+.031*column,column,.033,.005,'Chrome',24))
parts.append(axis_cyl('Boss inset',hub+.034*column,column,.029,.005,'Black',24))
for sgn in [-1,1]:
    parts.append(solid('Spoke',[[steer(x*sgn,d,z) for x,z in [(.041,.032),(.163,.029),(.152,-.019),(.046,-.032)]] for d in [-.016,.008]],'RimDark',bevel=.004))
    parts.append(tube('Spoke lower',[steer(sgn*x,0,z) for x,z in [(.025,-.038),(.051,-.127)]],.012,'RimDark'))
    parts.append(tube('Paddle',[steer(sgn*.116,-.042,z) for z in [-.051,.059]],.011,'Chrome'))
    for i in [0,1]:
        parts.append(axis_cyl('Thumb switch',steer(sgn*(.091+i*.022),.011,.008),column,.007,.008,'Caliper' if i else 'Black',10))
parts.append(tube('Top center',[steer(x,0,.162) for x in [-.007,.007]],.0184,'Caliper',n=12))
# An illuminated tachometer, gear indicator and compact telemetry display.
# Geometry rather than bitmaps keeps UI crisp at short viewing distances.
def dial(x,z,r,a,b,material,y=-.3848):
    tube('Instrument arc',[(x+r*cos(t),y,z+r*sin(t)) for t in seq(a,b,24)],.00083,material,n=5)
dial(.359,.65,.041,-.38,pi*1.12,'Light')
dial(.359,.65,.037,-.38,.35,'Taillight')
for i in range(17):
    a=mix(-.38,pi*1.12,i/16)
    tube('RPM ticks',[(.359+r*cos(a),-.3846,.65+r*sin(a)) for r in [.032 if i%2==0 else .035,.038]],.00075,'Taillight' if i<4 else 'Light',n=5)
def display_line(name,path,y,mat='Light',r=.0008):
    tube(name,[(x,y,z) for x,z in path],r,mat,n=5)
display_line('Gear N',[(.368,.64),(.368,.662),(.35,.64),(.35,.662)],-.3846,'Light',.00135)
for sign in [-1,1]:
    for j in range(7):
        x=.359+(.071+j*.009)*sign
        box('Status bars',(x,-.3848,.653),(.005,.001,.005+j*.0015),'Light' if j<4 else 'Disc',0)
    display_line('Cluster baseline',[(.359+.065*sign,.635),(.359+.132*sign,.635)],-.3846,'Rim')
for i in range(3):
    axis_cyl('Climate control',((i-1)*.063,-.385,.455),(0,1,0),.019,.021,'RimDark',20,bevel=.002)

# Lateral acceleration crosshair and power/temperature gauges.
for i in range(2):
    dial(.05,.559,.034-i*.011,0,pi*1.97,'Disc',-.3889)
display_line('Crosshair',[(.05,.518),(.05,.601)],-.3888,'Rim')
display_line('Crosshair',[(.008,.559),(.091,.559)],-.3888,'Rim')
axis_cyl('G meter',(.05,-.388,.559),(0,1,0),.003,.001,'Taillight',10)
for j in range(4):
    z=.531+j*.018
    box('Readout track',(-.057,-.3888,z),(.089,.001,.0035),'RimDark',0)
    w=[.052,.023,.069,.041][j]
    box('Readout',(-.012-w/2,-.3879,z),(w,.001,.0019),'Light' if j!=2 else 'Taillight',0)
display_line('Touch strip',[(.103,.503),(-.103,.503)],-.388,'Disc')
for x in [.096,.081,.066,-.086,-.071]:
    box('Status indicators',(x,-.388,.614),(.008,.001,.002),'Light',0)
tube('Door pull',spline([(.669,-.328,.543),(.639,-.302,.548),(.629,-.131,.536),(.664,-.096,.519)]),.012,'RimDark',True,8)
tube('Door insert',spline([(.668,-.431,.61),(.665,-.221,.595),(.666,.044,.602),(.677,.339,.628)]),.0025,'Caliper',True,6)
box('Console fascia',(0,-.418,.46),(.208,.055,.092),'Black',.013)
box('Shift boot',(0,-.086,.495),(.095,.112,.038),'Leather',.015)
tube('Gearstick',[(0,-.086,.5),(0,-.11,.608)],.011,'Chrome',n=12)
axis_cyl('Gear knob',(0,-.113,.62),(0,-.2,1),.027,.058,'RimDark',20,bevel=.012)
# Main hoop and rear diagonal braces
tube('Harness hoop',spline([(-.647,.614,.242),(-.635,.616,.837),(-.55,.624,1.117),(-.471,.628,1.159),(0,.631,1.161),(.471,.628,1.159),(.55,.624,1.117),(.635,.616,.837),(.647,.614,.242)]),.024,'RimDark',n=12)
tube('Crossbar',[(-.63,.619,.753),(.63,.619,.753)],.022,'RimDark',n=12)
tube('Rear legs',[(.501,.624,1.144),(.564,1.314,.802)],.022,'RimDark',True,12)
tube('Diagonal',[(-.528,.628,1.136),(.605,.622,.435)],.02,'RimDark',n=12)
tube('Handbrake',[(.097,.064,.412),(.097,.024,.547),(.097,-.02,.779)],.012,'Chrome',n=12)
tube('E-brake grip',[(.097,.001,.664),(.097,-.021,.783)],.019,'Black',n=16)
axis_cyl('Red button',(.097,-.022,.785),(0,-.18,1),.01,.012,'Caliper',16)

def batch_static():
    groups={}
    keep={'SteeringWheel'}
    for ob in list(sc.objects):
        if ob.name in keep or ob.name.startswith(('Wheel_', 'Fixed caliper')):continue
        key='Ronin '+ob.data.materials[0].name
        groups.setdefault(key,[]).append(ob)
    for name,group in groups.items():
        bpy.ops.object.select_all(action='DESELECT')
        for ob in group:ob.select_set(True)
        bpy.context.view_layer.objects.active=group[0]
        if len(group)>1:bpy.ops.object.join()
        group[0].name=name
    bpy.ops.object.select_all(action='DESELECT')
    for ob in sc.objects:ob.data.name=ob.name+' geometry'

def bake():
    dg=bpy.context.evaluated_depsgraph_get()
    total=0
    for o in list(sc.objects):
        if o.type!='MESH':continue
        if o.modifiers:
            data=bpy.data.meshes.new_from_object(o.evaluated_get(dg),depsgraph=dg)
            o.modifiers.clear()
            o.data=data
            fix(data)
        if not o.name.startswith('Wheel_'):
            # Corners tuck under the lamps while the wheel hard points stay fixed.
            for v in o.data.vertices:
                x,y,z=v.co

                k=ease((abs(y)-1.784)/.338)
                tuck=.046*(x/.88)**2+.061*ease((abs(x)-.707)/.175)
                v.co.y+=(-1 if y>0 else 1)*k*tuck
            o.data.update()
            o.data.set_sharp_from_angle(angle=radians(42))
        total+=sum(len(p.vertices)-2 for p in o.data.polygons)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:o.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    bpy.ops.object.join()
    steering=parts[0]
    steering.name='SteeringWheel'
    steering.data.transform(Matrix.Translation(-hub))
    steering.location=hub
    batch_static()
    bpy.context.view_layer.update()
    print('TRIANGLES',total,flush=True)
    assert 120000<=total<=260000, 'Triangle budget exceeded'
    assert len(M)==len(bpy.data.materials)==15
    assert all(not o.modifiers for o in sc.objects)
    assert all([m.name for m in o.data.materials]==['Caliper'] for o in sc.objects if o.name.startswith('Fixed caliper'))
    for axle,track,cy,radius,width_m in [('F',.79,-1.28,.322,.255),('R',.785,1.28,.332,.285)]:
        for side,sign in [('L',1),('R',-1)]:
            obj=sc.objects['Wheel_'+axle+side]
            assert obj.rotation_euler.to_matrix().is_identity
            assert (obj.location-V((track*sign,cy,radius))).length<1e-5
            assert (obj.dimensions-V((width_m,radius*2,radius*2))).length<1e-5
    corners=[o.matrix_world@V(v) for o in sc.objects if o.type=='MESH' for v in o.bound_box]
    body_width=2*max(abs(v.co.x) for v in sc.objects['Ronin Paint'].data.vertices if v.co.z<.79)
    print('ARCH WIDTH',body_width)
    assert 1.89<body_width<1.92
    assert 4.33<max(p.y for p in corners)-min(p.y for p in corners)<4.38
    assert 1.25<max(p.z for p in corners)<1.29 and abs(min(p.z for p in corners))<1e-6
    assert abs(max(p.x for p in corners)+min(p.x for p in corners))<1e-5
    assert len([ob for ob in sc.objects if ob.name.startswith('Fixed caliper')])==4
    assert (sc.objects['SteeringWheel'].location-hub).length<1e-6
    print('BOUNDS',[(min(p[i] for p in corners),max(p[i] for p in corners)) for i in range(3)],flush=True)
    for o in sc.objects:
        me=o.data
        bm=bmesh.new()
        bm.from_mesh(me)
        # Confirm closed orientation on every disconnected solid, including
        # individual tread blocks, fasteners and letter strokes.
        assert all(v.link_faces for v in bm.verts)
        for f in bm.faces:f.tag=False
        for first in bm.faces:
            if first.tag:continue
            first.tag=True
            stack=[first]; island=[]
            while stack:
                f=stack.pop()
                island.append(f)
                for e in f.edges:
                    for other in e.link_faces:
                        if not other.tag:
                            other.tag=True
                            stack.append(other)
            origin=first.verts[0].co
            volume=0.
            for f in island:
                pts=[v.co-origin for v in f.verts]
                volume+=sum(pts[0].dot(p.cross(q)) for p,q in zip(pts[1:],pts[2:]))
            if volume<0:
                print('REVERSE',o.name,volume)
                bmesh.ops.reverse_faces(bm,faces=island)
            assert abs(volume)>1e-14,(o.name,'empty component')
        bm.normal_update()
        bm.to_mesh(me)
        me.update()
        me.set_sharp_from_angle(angle=radians(40))
        bad=sum(not e.is_manifold or not e.is_contiguous for e in bm.edges)
        tiny=sum(f.calc_area()<1e-11 for f in bm.faces)
        if bad or tiny or bm.calc_volume(signed=True)<=0:
            raise ValueError((o.name,bad,tiny,bm.calc_volume(signed=True)))
        bm.free()
        assert all(t.area>1e-11 for t in me.loop_triangles),o.name
bake()
def check_tyres():
    # The conservative cylinder envelops the entire wheel, including shoulders.
    # An extra 4 mm allows for angular steps of one degree (3.1 mm at most).
    from mathutils.bvhtree import BVHTree
    vv=[]; ff=[]
    for o in sc.objects:
        if not o.name.startswith('Ronin '):continue
        n=len(vv)
        vv.extend(v.co.copy() for v in o.data.vertices)
        ff.extend([n+i for i in p.vertices] for p in o.data.polygons)
    body=BVHTree.FromPolygons(vv,ff)
    for axle in ('F','R'):
        for side in ('L','R'):
            wheel=sc.objects['Wheel_'+axle+side]
            half=wheel.dimensions.x/2+.004
            radius=wheel.dimensions.z/2+.004
            seg=96
            vs=[V((x,radius*cos(t),radius*sin(t))) for x in (-half,half) for t in seq(0,2*pi,seg)[:-1]]
            fs=[(j,(j+1)%seg,seg+(j+1)%seg,seg+j) for j in range(seg)]
            fs.extend([list(range(seg)),list(range(seg,2*seg))])
            for angle in (range(-40,41) if axle=='F' else [0]):
                rot=Matrix.Rotation(radians(angle),3,'Z')
                tyre=BVHTree.FromPolygons([wheel.location+rot@v for v in vs],fs)
                hits=tyre.overlap(body)
                if hits:
                    print('HIT',wheel.name,angle,len(hits),[tuple(round(k,3) for k in vv[j]) for j in ff[hits[0][1]]])
                    raise AssertionError('Wheel clearance')
            else:print('CLEAR',wheel.name)
check_tyres()
result=bpy.ops.export_scene.gltf(filepath=str(out/'apex_ronin.glb'),export_format='GLB',export_apply=True,export_yup=True,export_cameras=False,export_lights=False)
assert 'FINISHED' in result
