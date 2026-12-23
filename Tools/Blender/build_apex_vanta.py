"""Apex Vanta | all dimensions in metres. Blender 5, no external assets.
Run blender -b --factory-startup -P build.py
Optional environment variables:
VANTA_PASS names the working subfolder for a preview (paint and clay).
SAMPLES sets the Cycles sample cap. CLAY=1 adds four override views.
DETAILS=1 adds four diagnostic closeups. BUILD_ONLY=1 skips the studio.
TEST_EXPORT=1 also exports a GLB in a preview directory.
Vehicle left is +X when looking down -Y. GLB uses glTF's standard
Y-up coordinates and restores Z-up when imported into Blender.
"""
import bpy, bmesh, os, sys
from math import pi, sin, cos, sqrt, exp, radians
from mathutils import Vector as V, Matrix
from pathlib import Path

root=Path(__file__).resolve().parent
run=os.getenv('VANTA_PASS','')
out=root/run
out.mkdir(parents=True,exist_ok=True)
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
        m.segments=3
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
def panel(name,rows,mat='Paint',g=.004,l=2,mirror=True):
    if name in {'Fascia backing','Vent shadow','Wheel tub','Duct inner cheek','Air scoop wall','Belt fairing','Cheek return'}:
        l=0
    if name not in {'Front quarter','Fascia','Door','Arch skin','Fender crowns','Bonnet','Engine cover','Rear haunch blade','Canopy roof','Windshield','Quarter and drop glass','Rear screen'}:
        l=min(l,1)
    return grid(name,rows,mat,mirror=mirror,sub=l,thick=g,crease=1)

# Station data measured at the outer shut line. Centreline overhang is
# introduced progressively so the front and rear elevations bow in plan.
def width(y):
    return smooth([(-2.04,.89),(-1.83,.95),(-1.36,.98),(-.98,.961),(-.62,.923),(.09,.907),(.56,.952),(1.26,1.005),(1.68,1.002),(2.14,.953)],y)
def crown(y):
    return smooth([(-2.04,.482),(-1.78,.553),(-1.3,.615),(-.81,.68),(-.5,.709),(.3,.732),(.9,.755),(1.46,.756),(1.91,.762),(2.14,.795)],y)
def shoulder(y):
    return smooth([(-2.04,.495),(-1.86,.612),(-1.63,.713),(-1.34,.777),(-1.07,.75),(-.74,.695),(-.23,.675),(.27,.699),(.8,.775),(1.34,.83),(1.76,.81),(2.14,.77)],y)
def warp(y,u):
    return y-.235*ease((-1.36-y)/.68)*(1-u**2.5)+.113*ease((y-1.6)/.54)*(1-u**3)
def seam(y):
    return smooth([(-2.04,.445),(-1.77,.47),(-1.35,.49),(-.75,.65),(.3,.71),(1,.65),(2.14,.551)],y)
def deck(y,u):
    w=width(y)
    b=seam(y)
    h=shoulder(y)
    k=crown(y)
    s=k-.026+.24*(h-k)
    z=smooth([(0,k),(.23,k-.004),(b-.055,s-.004),(b,s),(b+.06,s+.013),(.755,h+.011),(.855,h+.031),(.938,h+.037),(.983,h+.022),(1,h)],u)
    return V((w*u,warp(y,u),z))
def deck_section(y,part,gap):
    b=seam(y)
    us=[0,.18,b-.135,b-.045,b-.014,b-gap] if not part else [b+gap,b+.014,b+.04,(b+.82)/2,.835,.925,.966,.992,1]
    return [deck(y,u) for u in us]
stations=[-2.04,-1.97,-1.9,-1.78,-1.64,-1.51,-1.35,-1.19,-1.06,-.95,-.85,-.74,-.59,-.34,0,.26,.5,.7,.87,1.04,1.22,1.4,1.6,1.76,1.93,2.035,2.14]
for a,b,title in [(-2.04,-1.9,'Nose header'),(-1.9,-.85,'Bonnet'),(-.85,1.04,'Cowl'),(1.04,2.035,'Engine cover'),(2.035,2.14,'Tail kick')]:
    ys=[a+(.002 if a>-2.04 else 0)]+[v for v in stations if a<v<b]+[b-(.002 if b<2.14 else 0)]
    if title!='Cowl':
        panel(title,[deck_section(y,0,.002) for y in ys])
panel('Fender crowns',[deck_section(y,1,.002) for y in stations])
tube('Recessed longitudinal joint',[deck(y,seam(y))-V((0,0,.004)) for y in seq(-2.04,2.14,76)],.004,'Black',True,6)
for y in [-1.9,-.85,1.04,2.035]:
    tube('Closure gasket',[deck(y,u)-V((0,0,.004)) for u in seq(0,seam(y),30)],.0035,'Black',True,6)
def side_x(y,z):
    t=clamp((shoulder(y)-z)/(shoulder(y)-.142))
    sculpt=exp(-((y+.03)/.74)**4)
    return width(y)-.051*t**1.65-(.024+.07*sculpt)*sin(t*pi)**2+.009*sin(2*pi*t)
def flank(y,z):return V((side_x(y,z),y,z))
def sidecol(y,bottom=.142):
    return [flank(y,mix(shoulder(y),bottom,t)) for t in [0,.058,.222,.51,.81,1]]
for i,(y0,R) in enumerate([(-1.35,.345),(1.35,.355)]):
    a=R+.032
    curve=[(y0-a,.142),(y0-a,.247)]+[(y0-a*cos(t),R+a*sin(t)) for t in seq(0,pi,18)]+[(y0+a,.247),(y0+a,.142)]
    arch=[]
    for y,z in curve:
        col=sidecol(y,z)
        for j,p in enumerate(col):
            p.x=mix(p.x,width(y)-.006,(j/(len(col)-1))**3)
        arch.append(col)
    # At the two vertical tangents the body continues into the bumper.
    panel('Arch skin',arch[2:-2])
    lip=[]
    for y,z in curve:
        x=width(y)-.006
        lip.append([(x+.001,y,z+.001),(x-.007,y,z),(x-.022,y,z),(x-.043,y,z)])
    panel('Rolled arch return',lip,g=.003,l=2)
    panel('Wheel tub',[[(width(y)-.04,y,z+.002),(.736,y,z+.002),(.668 if not i else .59,y,z-.013)] for y,z in curve],'Black',.009,2)
def plain_flank(a,b,n,name):
    rows=[sidecol(y) for y in seq(a,b,n)]
    for row in [rows[0],rows[-1]]:
        y=row[0].y
        if min(abs(abs(y-c)-r) for c,r in [(-1.35,.377),(1.35,.387)])<.001:
            for j,p in enumerate(row):
                p.x=mix(p.x,width(y)-.006,clamp((shoulder(y)-p.z)/(shoulder(y)-(.345 if y<0 else .355)))**3)
    panel(name,rows)
plain_flank(-2.04,-1.727,5,'Front cheek')

plain_flank(1.737,2.14,6,'Rear quarter')
def door_edge(t):
    return smooth([(0,.717),(.17,.697),(.38,.586),(.72,.338),(.9,.274),(1,.206)],t)
def doorpoint(t,u):
    y=mix(-.868,door_edge(t)-.002,u)
    z=mix(shoulder(y),.176,t)
    crease=.028*exp(-((t-.32-.17*(1-u))/.085)**2)*sin(pi*u)**.7
    return V((side_x(y,z)+.035*u**4*sin(t*pi)+crease,y,z))
ts=[0,.035,.105,.18,.282,.346,.421,.49,.66,.8,.925,1]
def quarter_point(t,u):
    y=mix(-.973,-.872,u)
    z=mix(shoulder(y),.176,t)
    x=mix(side_x(y,z),width(y)-.006,(1-u)**2*clamp((shoulder(y)-z)/(shoulder(y)-.345))**3)
    return (x,y,z)
panel('Front quarter',[[quarter_point(t,u) for u in [0,.5,1]] for t in ts],l=2)
panel('Door',[ [doorpoint(t,u) for u in [0,.035,.155,.31,.51,.69,.83,.94,.985,1]] for t in ts])
for u in [0,1]:
    tube('Door seal',[doorpoint(t,u)-V((.003,.002 if not u else 0,0)) for t in seq(0,1,44)],.0035,'Black',True,6)
panel('Induction recess',[[mix(doorpoint(t,1),flank(.963,mix(shoulder(.963),.176,t)),u)-V((.009+.065*sin(pi*u)*sin(t*pi),0,0)) for u in seq(0,1,7)] for t in ts],'Black')
def intake(t,u):
    y=mix(door_edge(t)+.002+(.312*sin(pi*t)**.85),.963,u)
    z=mix(shoulder(y),.176,t)
    x=side_x(y,z)+.035*(1-u)**2*sin(pi*t)
    x=mix(x,width(y)-.006,u**4*clamp((shoulder(y)-z)/(shoulder(y)-.355))**3)
    return V((x,y,z))
panel('Rear haunch blade',[[intake(t,u) for u in [0,.041,.14,.38,.72,.92,1]] for t in ts])
panel('Air scoop wall',[[intake(t,0)-V((d,0,0)) for d in [0,.009,.065,.148]] for t in ts],'Black')
panel('Duct inner cheek',[[doorpoint(t,1)-V((d,0,0)) for d in [0,.02,.09]] for t in ts],'Black')
for i in range(4):
    t=.28+i*.135
    tube('Intake louvre',[mix(doorpoint(t,1),intake(t,0),u)-V((.012+.043*sin(u*pi),0,0)) for u in seq(0,1,7)],.007,'RimDark',True,6)
panel('Rocker',[[ (side_x(y,.176)+dx,y,z) for dx,z in [(-.02,.173),(.012,.17),(.051,.152),(.062,.12),(.04,.107),(-.13,.112)]] for y in seq(-.97,.96,10)])
panel('Sill aero',[[ (side_x(y,.15)+dx,y,z) for dx,z in [(-.13,.109),(.062,.109),(.069,.099),(.066,.082),(-.19,.082)]] for y in seq(-.96,.955,10)],'Black')
box('Undertray',(0,0,.12),(1.4,4.14,.079),'Black',.029)

# The greenhouse has corresponding rings at the belt and cant rail.
# Each tuple is a sill point and its partner on the roof.
rails=[
((0,-1.065,.651),(0,-.339,1.119)),
((.213,-1.032,.655),(.19,-.325,1.117)),
((.435,-.953,.663),(.367,-.288,1.103)),
((.602,-.842,.676),(.493,-.232,1.076)),
((.709,-.738,.703),(.549,-.18,1.052)),
((.747,-.679,.707),(.572,-.138,1.047)),
((.775,-.603,.709),(.587,-.071,1.05)),
((.789,-.411,.705),(.597,.065,1.059)),
((.796,-.112,.703),(.6,.254,1.059)),
((.784,.277,.727),(.589,.435,1.047)),
((.735,.644,.759),(.566,.584,1.025)),
((.687,.895,.782),(.534,.671,1.008)),
((.594,1.155,.791),(.463,.741,1.005)),
((.49,1.347,.78),(.386,.786,1.017)),
((.307,1.506,.766),(.264,.834,1.034)),
((0,1.573,.756),(0,.86,1.041))]
def canopy(i,t):
    a,b=map(V,rails[i])
    p=mix(a,b,t)
    p.x+=.025*sin(t*pi)*min(1,a.x*2)
    p.z+=.025*sin(t*pi)
    return p
def canrows(i,j,t0,t1):
    return [[canopy(k,t) for t in seq(t0,t1,5)] for k in range(i,j+1)]
for i,j,n,m in [(0,4,'Windshield','Glass'),(4,5,'A pillars','Paint'),(5,11,'Quarter and drop glass','Glass'),(11,13,'Sail pillars','Paint'),(13,15,'Rear screen','Glass')]:
    panel(n,canrows(i,j,0,1),m,.0045)
    if m=='Glass':
        for t in [0,1]:
            tube('Screen surround',spline([canopy(k,t) for k in range(i,j+1)]),.011,'Black',True)
        for k in [i,j]:
            if k not in [0,15]:tube('Flush trim',[canopy(k,t) for t in seq(0,1,16)],.009,'Black',True)
panel('Belt fairing',[[canopy(i,0)+V((0,0,.001)),canopy(i,0)+V((.004 if i not in (0,15) else 0,0,-.012)),canopy(i,0)-V((0,0,.059))] for i in range(16)],'Black',.005)
roof=[]
for i in range(5,12):
    e=canopy(i,1)
    roof.append([V((u*e.x,e.y+mix(-.19,.171,(i-5)/6)*(1-u**2),e.z+(.091-.011*((i-8)/3)**2)*(1-u**2.5))) for u in [0,.28,.59,.79,.92,.975,1]])
roof.insert(0,[canopy(i,1) for i in [0,1,2,3,4]]+[mix(canopy(4,1),canopy(5,1),.43),canopy(5,1)])
roof[-1]=[canopy(i,1) for i in [15,14,13,12]]+[mix(canopy(12,1),canopy(11,1),t) for t in [.36,.77,1]]
panel('Canopy roof',roof,'Paint',.009)
tube('Cant rail',spline([canopy(j,1) for j in range(4,14)]),.014,'Paint',True)
def facepos(rear,u,z,offset=0):
    y=2.14 if rear else -2.04
    sign=1 if rear else -1
    a=ease((abs(u)-.76)/.24)
    return V((u*(width(y)+a*(side_x(y,z)-width(y))),warp(y,abs(u))+sign*offset*(1-a),z))
def facegrid(name,rear,us,fn,mat='Paint',g=.007,l=2):
    panel(name,[[facepos(rear,u,z,d) for z,d in fn(u)] for u in us],mat,g,l)
for rear in (False,True):
    y=2.14 if rear else -2.04
    us=seq(0,1,18)
    # Return flange under the leading panel edge, visible only in shut lines.
    panel('Fascia backing',[[deck(y,u)+V((0,off*(-1 if rear else 1),dz)) for off,dz in [(.034,-.012),(.007,-.009),(.006,-.035)]] for u in seq(0,1,16)],'Paint',.01,1)
    def brow(u):
        z=deck(y,u).z
        h=(.591+.016*u if rear else .357+.05*u-.043*exp(-((u-.61)/.1)**2))
        return [(z,0),(z-.012,.009),(mix(z,h,.61),.012),(h,.002),(h-.009,-.058)]
    cap_us=[p.x/width(y) for p in deck_section(y,0,.002)+deck_section(y,1,.002)]
    cap_us[0],cap_us[-1]=0,1
    facegrid('Fascia',rear,cap_us,brow,g=.005,l=2)
    facegrid('Vent shadow',rear,seq(0,.928,15),lambda u:[(.672 if rear else .434,-.067),(.31,-.081),(.127,-.047)],'Black')
    facegrid('Bumper return',rear,[.878,.898,.933,.98,1],lambda u:[(brow(u)[-2][0]+.013,0),(.332,.006),(.23,.015),(.142,.009)])
    facegrid('Valance',rear,us,lambda u:[(.196 if rear else .173,-.045),(.191 if rear else .158,.003),(.16 if rear else .124,.021),(.114,.008),(.111,-.1)])
    facegrid('Ground effect blade',rear,us,lambda u:[(.116,-.16),(.107,.046),(.099,.057),(.077,.061),(.07,-.19)],'Black',.009)
    if not rear:
        panel('Bumper spear',[[facepos(False,u,z,d) for u,d in [(a-.063,-.059),(a-.047,.005),(a-.017,.018),(a+.039,.011),(a+.062,-.069)]] for a,z in [(.6,.36),(.586,.321),(.546,.235),(.497,.161),(.474,.132)]])
    else:
        facegrid('Rear garnish',True,us,lambda u:[(.745,.021),(.707,.031),(.629,.026),(.61,.013)],'Black')
        facegrid('Stop lamp',True,us,lambda u:[(.712,.044),(.705,.046),(.697,.044)],'Taillight',.005)
# The tyre, turned barrel, machined spokes and rotor are a single
# multi-material local mesh per corner. The calipers stay on the chassis.
def wheel(front,sgn):
    x,y,R,w=(.82,-1.35,.345,.255) if front else (.80,1.35,.355,.335)
    center=V((sgn*x,y,R))
    h=w/2
    vs=[]; fs=[]; ids=[]
    mats=['Tire','RimDark','Rim','Black','Disc','Chrome','Caliper']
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
    prof=[(-h+.015,.25),(-h,.27),(-h,R-.044),(-h+.007,R-.019),(-h+.018,R-.005),(-h+.03,R-.001)]
    for j in [-.54,-.185,.185,.54]:
        a=h*j
        prof.extend([(a-.004,R),(a-.003,R-.006),(a+.003,R-.006),(a+.004,R)])
    prof.extend([(h-.03,R-.001),(h-.019,R-.004),(h-.009,R-.012),(h-.003,R-.023),(h,R-.042),(h-.001,.28),(h-.004,.267),(h-.009,.251)])
    ring(prof,'Tire',88)
    for r in [.282,R-.041]:
        ring([(h-.002,r-.0015),(h,r),(h-.002,r+.0015)],'Tire',72)
    # Raised sidewall indicators, interrupted bands and rim-protection ribs.
    for i in range(40):
        t=i*pi/20
        def stamp(a,r,offset):
            return (a,r*cos(t+offset),r*sin(t+offset))
        if i%10<7 and abs(cos(t))>.39:
            points([[stamp(a,r,d) for r,d in [(.287,-.021),(.297,.004),(.297,.024),(.287,-.001)]] for a in [h-.002,h]],'Tire')
    # Moulded text is built from shallow solid strokes, curved onto each
    # sidewall. It shares the rubber material and the rotating wheel pivot.
    glyph={
       'A':[[(-.5,0),(0,1),(.5,0)],[(-.27,.4),(.27,.4)]],
       'P':[[(-.4,0),(-.4,1),(.31,1),(.46,.79),(.36,.51),(-.36,.51)]],
       'E':[[(-.42,0),(-.42,1)],[(-.4,0),(.46,0)],[(-.4,.51),(.36,.51)],[(-.4,1),(.46,1)]],
       'X':[[(-.48,0),(.48,1)],[(-.48,1),(.48,0)]],
       'V':[[(-.5,1),(0,0),(.5,1)]],
       'N':[[(-.4,0),(-.4,1),(.4,0),(.4,1)]],
       'T':[[(0,1),(0,0)],[(-.49,1),(.49,1)]]}
    for word,angle in [('APEX',pi/2),('VANTA',1.5*pi)]:
        for i,char in enumerate(word):
            for path in glyph[char]:
                for j,(a,b) in enumerate(zip(path,path[1:])):
                    vec=(V(b)-V(a)).normalized()
                    perp=V((-vec.y,vec.x))*.087
                    def emb(pt,d):
                        theta=angle-sgn*((i-(len(word)-1)*.5)*.084+pt.x*.055)
                        rr=.285+.016*pt.y
                        return (d,rr*cos(theta),rr*sin(theta))
                    points([[emb(p,d) for p in (V(a)-perp,V(a)+perp,V(b)+perp,V(b)-perp)] for d in [h-.0016,h-.00002*j]],'Tire')
    for k in range(44):
        t=k*pi/22
        for sign in [-1,1]:
            points([[(u*sign,rr*cos(t+dt+e),rr*sin(t+dt+e)) for e,rr in [(-.005,r-.003),(-.005,min(R,r+.0003)),(.005,min(R,r+.0003)),(.005,r-.003)]] for u,dt,r in [(h*.56,0,R),(h-.03,.041,R-.0008),(h-.017,.067,R-.005)]],'Black')
    ring([(-h+.016,.253),(h-.005,.255),(h-.002,.245),(h-.014,.239),(-h+.015,.238)],'RimDark')
    ring([(h-.01,.256),(h-.002,.258),(h,.256),(h,.25),(h-.006,.247)],'Rim')
    ring([(h-.026,.24),(h-.03,.239),(h-.028,.236),(h-.023,.236)],'Chrome')
    ring([(h-.079,.094),(h-.079,.201),(h-.047,.201),(h-.047,.094)],'Disc')
    ring([(h-.046,.195),(h-.046,.2),(h-.044,.2),(h-.044,.195)],'RimDark')
    disk(h-.039,0,0,.103,.044,'RimDark',48)
    ring([(h-.041,.099),(h-.036,.1),(h-.036,.104),(h-.04,.104)],'Disc',56)
    ring([(h-.0467,.109),(h-.0462,.11),(h-.0467,.112)],'RimDark',44)
    for k in range(10):
        t=k*pi/5
        disk(h-.035,.087*cos(t),.087*sin(t),.0052,.007,'Disc',8)
    for r in [.12,.19]:
        ring([(h-.0471,r-.0005),(h-.0468,r),(h-.0471,r+.0005)],'RimDark',44)
    for j in range(24):
        for k,r in enumerate([.133,.158,.182]):
            t=(j+.2*k)*pi/12
            disk(h-.0465,r*cos(t),r*sin(t),.004,.003,'Black',7)
    for j in range(5):
        t=j*2*pi/5+pi/2
        for sign in [-1,1]:
            def section(a,r,b,d,depth):
                return [(a+da,r*cos(t)-(b+db)*sin(t),r*sin(t)+(b+db)*cos(t)) for da,db in [(-depth,-d),(-.002,-d),(0,-d+.002),(0,d-.002),(-.002,d),(-depth,d)]]
            points([section(h+a,r,b*sign+shift,d,.016) for a,r,b,shift,d in [(-.032+.0006*sign,.048+.001*sign,.009,0,.015),(-.025,.095,.017,.007,.014),(-.009,.177,.045,.02,.01),(-.005,.233,.073,.02,.012)]],'RimDark')
            points([section(h+a+.0011,r,b*sign+shift,d,.004) for a,r,b,shift,d in [(-.032+.0006*sign,.053+.0006*sign,.009,0,.01),(-.025,.095,.017,.007,.009),(-.009,.177,.045,.02,.006),(-.005,.232,.073,.02,.007)]],'Rim')
        b,c=.043*cos(t+.58),.043*sin(t+.58)
        disk(h-.024,b,c,.011,.02,'Black')
        disk(h-.02,b,c,.007,.02,'Chrome',6)
    disk(h-.029,0,0,.064,.043,'RimDark',36)
    ring([(h-.034,.064),(h-.027,.064),(h-.027,.06),(h-.034,.061)],'RimDark',36)
    disk(h-.023,0,0,.03,.019,'Chrome',36)
    disk(h-.021,0,0,.026,.004,'Black',36)
    points([[(a,b,c) for b,c in [(-.016,-.009),(0,.017),(.016,-.009),(0,.004)]] for a in [h-.0215,h-.02]],'Rim')
    name='Wheel_'+('F' if front else 'R')+('L' if sgn>0 else 'R')
    o=mesh(name,vs,fs,'Tire')
    for m in mats[1:]:o.data.materials.append(M[m])
    o.data.polygons.foreach_set('material_index',ids)
    o.location=center
    o.data.set_sharp_from_angle(angle=radians(36))
    rel=1 if front else -1
    box('Fixed caliper',center+V((sgn*(h-.077),.166*rel,0)),(.077,.082,.211),'Caliper',.024)
    box('Ceramic pad',center+V((sgn*(h-.036),.162*rel,0)),(.005,.019,.106),'Black',.002)
    for z in [-.028,-.014,0,.014,.028]:
        box('Caliper rib',center+V((sgn*(h-.0325),.162*rel,z)),(.002,.011,.003),'Disc',0)
    for z in (-.069,.069):
        axis_cyl('Pad pin',center+V((sgn*(h-.035),.163*rel,z)),(1,0,0),.008,.005,'Chrome',12)
for side in [-1,1]:
    wheel(True,side)
    wheel(False,side)

# Swept, layered lamp cassettes on the fender crowns.
def lamp(s,t,height=0):
    u=.515+s*.417
    y=-2.013+.113*s+.039*s**3+t*(.043+.185*sin(s*pi*.74))
    p=deck(y,u)
    p.z+=height
    return p
ls=[0,.04,.14,.29,.45,.6,.73,.85,.94,1]
panel('Lamp bed',[[lamp(s,t,.001) for t in [0,.16,.46,.78,1]] for s in ls],'Black',.014,1)
panel('Clear fairing',[[lamp(s,t,.013+.032*sin(pi*t)**.65*sin(pi*s)**.7) for t in [0,.18,.5,.82,1]] for s in ls],'GlassLight',.002,1)
for t in [0,1]:
    tube('Headlamp gasket',[lamp(s,t,.012) for s in seq(0,1,25)],.005,'Black',True,6)
for s in [0,1]:
    tube('End cap',[lamp(s,t,.011) for t in seq(0,1,10)],.005,'Black',True,6)
tube('Ice blade',[lamp(s,.132,.016) for s in seq(.033,.93,32)]+[lamp(.94,t,.016) for t in seq(.18,.75,9)],.006,'Light',True,8)
for s in [.37,.567,.759]:
    c=lamp(s,.545,.014)
    d=V((.15,-.68,.74)).normalized()
    axis_cyl('LED optic',c,d,.027,.014,'RimDark',20,True,.002)
    lathe('Lens bezel',c,d,[(.006,.026),(.008,.024),(.009,.019),(.006,.018)],'Chrome',24,True)
    axis_cyl('Projector',c+d*.009,d,.017,.005,'GlassLight',24,True,.002)
    axis_cyl('Matrix chip',c+d*.007,d,.011,.002,'Light',16,True)
    tube('Pixel marker',[lamp(s+q,.84,.017) for q in [-.058,.01,.058]],.004,'Light',True,6)
# Wing mirror with a knife-section arm and recessed reflector.
tube('Stalk',spline([(.772,-.55,.694),(.84,-.532,.716),(.92,-.503,.785),(.989,-.475,.797)]),.018,'Black',True,10)
def pod(t,v):
    return (1.001+.127*cos(t)*v,-.405+.034*cos(t),.824+.051*sin(t)*v+.01*cos(t))
rings=[]
for scale,yoff in [(.15,-.134),(.59,-.121),(.91,-.085),(1,-.038),(.97,-.006),(.92,0)]:
    rings.append([V(pod(t,scale))+V((0,yoff,0)) for t in seq(0,2*pi,20)[:-1]])
solid('Mirror housing',rings,'Paint',mirror=True,sub=1)
solid('Mirror glass',[[V(pod(t,.86))+V((0,d,0)) for t in seq(0,2*pi,24)[:-1]] for d in [.002,.006]],'Mirror',mirror=True)
tube('Mirror seal',[pod(t,.91) for t in seq(0,2*pi,32)[:-1]],.005,'Black',True,6,True)
tube('Turn repeater',spline([(.995,-.537,.819),(1.054,-.51,.825),(1.101,-.469,.831),(1.119,-.42,.833)]),.004,'GlassLight',True)
# Front and rear arch closures, hidden inboard of the rotating assembly.
for cy,rad in [(-1.35,.345),(1.35,.355)]:
    axis_cyl('Wheelhouse liner',(.581,cy,rad-.005),(1,0,0),rad-.093,.034,'Black',56,True)
    box('Inner wheel well',(.57,cy,.283),(.043,2*rad+.086,.397),'Black',.015,True)
    for sign in [-1,1]:
        box('Splash shield',(.752,cy+sign*(rad+.048),.245),(.303,.016,.234),'Black',.007,True)
box('Rear bulkhead',(0,.776,.461),(1.28,.115,.569),'Black',.033)
box('Dash pad',(0,-.655,.595),(1.39,.449,.14),'Leather',.048)

# Hexagonal matrix. Every cell is a closed thin-walled prism. The
# backplate behind it is set deeper into the duct to give real parallax.
def grille(rear):
    r=.022 if rear else .020
    verts=[];faces=[]
    for j in range(7 if rear else 6):
        z=(.387 if rear else .181)+1.5*r*j
        for i in range(-24,25):
            x=(i+.5*(j%2))*r*sqrt(3)
            u=x/(.953 if rear else .89)
            if abs(u)>.875:continue
            if not rear and z>.342+.05*abs(u)-.046*exp(-((abs(u)-.61)/.1)**2):continue
            if rear and z>.581:continue
            if rear and abs(abs(x)-.626)<.146 and z<.438:continue
            base=len(verts)
            for radius,depth in [(.992,-.045),(.992,-.031),(.872,-.031),(.872,-.045)]:
                for t in seq(pi/6,pi*2+pi/6,6)[:-1]:
                    vx=x+radius*r*cos(t)
                    verts.append(facepos(rear,vx/(.953 if rear else .89),z+radius*r*sin(t),depth))
            for a in range(4):
                b=(a+1)%4
                for c in range(6):
                    d=(c+1)%6
                    faces.append([base+q for q in (a*6+c,a*6+d,b*6+d,b*6+c)])
    mesh('Honeycomb core',verts,faces,'RimDark',flat=True)
grille(False)
grille(True)
# Separate front dive planes and brake ducts.
for z in [.208,.27,.325]:
    panel('Brake duct vane',[[facepos(False,u,z+.017*(u-.6)+dz,d) for d,dz in [(-.059,.018),(-.003,0),(.002,-.006)]] for u in [.62,.71,.83,.899]],'RimDark',.006,1)
panel('Lower intake lip',[[facepos(False,u,z,d) for z,d in [(.171,-.051),(.164,.006),(.144,.026),(.117,.041)]] for u in [0,.16,.35,.45,.48]],'Black',.006,1)
for u in [.16,.34]:
    panel('Grille brace',[[facepos(False,u*(1+.11*t),.153+.216*t,d) for d in [-.05,-.012]] for t in [0,.4,1]],'Black',.009,1)
# The rear apron wraps up past the exhaust and steps down at the centre.
def apron(u):
    h=.371-.101*ease((u-.39)/.23)+.102*ease((u-.76)/.15)
    return [(h+.014,-.056),(h,.002),(h-.034,.013),(h-.079,.004),(h-.084,-.014)]
facegrid('Floating transverse spar',True,seq(0,.921,21),apron,'Paint',.009,1)
facegrid('Venturi throat',True,seq(0,.901,18),lambda u:[(apron(u)[-1][0],-.018),(.224,.018),(.146,.041),(.111,.032),(.089,-.238)],'Black',.012,1)
for u in [.124,.285,.46,.786]:
    yy=warp(2.14,u)
    solid('Diffuser fences',[[(u*.953+dx,yy+y,z) for y,z in [(-.362,.086),(-.234,.169),(.013,.249 if u<.48 else .204),(.066,.177),(.074,.073),(-.193,.067)]] for dx in [-.007,.007]],'RimDark',mirror=True,bevel=.004)
for x in [.557,.709]:
    y=warp(2.14,x/.953)
    c=(x,y,.357)
    lathe('Exhaust sleeve',c,(0,1,0),[(-.137,.065),(.019,.069),(.039,.071),(.05,.068),(.05,.059),(.04,.056),(-.137,.055)],'RimDark',40,True)
    lathe('Titanium rim',c,(0,1,0),[(.038,.0715),(.05,.07),(.053,.068),(.053,.06),(.049,.059),(.046,.065)],'Chrome',40,True)
    lathe('Exhaust throat',c,(0,1,0),[(-.076,.054),(.043,.056),(.043,.054),(-.076,.051)],'Black',36,True)
    axis_cyl('Baffle',(x,y-.025,.357),(0,1,0),.057,.01,'Black',32,True)
facegrid('Red light guide',True,seq(0,.986,17),lambda u:[(.726,.032),(.717,.038),(.677,.037),(.671,.025)],'GlassRed',.004,1)
for i in range(10):
    u=.606+i*.032
    tube('Segmented stop lamp',[facepos(True,u,.686,.043),facepos(True,u+.021,.686,.043)],.0035,'Taillight',True,6)
tube('Retroreflector',[facepos(True,u,.47,.008) for u in [.899,.929,.964]],.009,'GlassRed',True)
# Bespoke badge and spaced tail script in diamond-cut metal.
def badge():
    path=[(-.046,-2.16,.518),(0,-2.216,.504),(.046,-2.16,.518),(0,-2.185,.512)]
    solid('Peak insignia',[[V(p)+V((0,0,d)) for p in path] for d in [-.003,.003]],'Chrome',bevel=.001)
badge()
letters={'A':[[(0,0),(.5,1),(1,0)],[(.26,.39),(.73,.39)]],'P':[[(0,0),(0,1),(.85,1),(1,.81),(1,.61),(.81,.49),(0,.49)]],'E':[[(1,0),(0,0),(0,1),(1,1)],[(.05,.48),(.75,.48)]],'X':[[(0,0),(1,1)],[(0,1),(1,0)]]}
for i,char in enumerate('APEX'):
    for path in letters[char]:
        tube('Apex lettering',[facepos(True,(1.5-i)*.084+(.5-x)*.044,.627+z*.035,.039) for x,z in path],.0032,'Chrome',False,6)
# Deck heat extractors and the sliding trailing-edge air brake.
def vent(rear,t,s,z):
    if rear:
        y=1.366+.568*t+.231*(1-s)*(1-t)
        u=.085+.443*s-.019*t
    else:
        y=-1.674+.321*t+.042*s
        u=.228+.116*t+(.172-.061*t)*s
    return deck(y,u)+V((0,0,z))
for rear in [True,False]:
    panel('Extractor well',[[vent(rear,t,s,.006) for s in seq(0,1,5)] for t in seq(0,1,6)],'Black',.011,1)
    for t in seq(.055,.91,6 if rear else 3):
        panel('Extractor foil',[[vent(rear,t+dt,s,z) for dt,z in [(0,.011),(.038,.017),(.078,.019),(.087,.014)]] for s in seq(.015,.988,6)],'RimDark',.006,1)
    for s in [0,1]:
        tube('Vent edging',[vent(rear,t,s,.01) for t in seq(0,1,18)],.004,'Black',True,6)
panel('Active spoiler',[[deck(y,u)+V((0,d,z*(1-.5*u))) for y,d,z in [(2.026,0,.005),(2.07,.008,.016),(2.14,.017,.041),(2.14,.033,.036),(2.14,.024,.016),(2.08,.005,.006)]] for u in seq(0,.88,17)],'Paint',.006,1)
# Bumper corner returns blend into full-width underfloor blades.
for y0,y1 in [(-2.04,-1.73),(1.74,2.14)]:
    panel('Spat',[[ (side_x(y,.15)+dx,y,z) for dx,z in [(-.06,.147),(.001,.144),(.004,.112),(-.03,.099),(-.231,.099)]] for y in seq(y0,y1,6)],'Paint',.009,1)
    panel('Spat lip',[[ (side_x(y,.15)+dx,y,z) for dx,z in [(-.125,.105),(.016,.109),(.028,.089),(.022,.078),(-.19,.078)]] for y in seq(y0,y1,6)],'Black',.008,1)
# Flush pop-out door releases.
for dz,mat,r in [(0,'Black',.012),(.001,'RimDark',.007)]:
    tube('Door release',[flank(y,.636+.082*(y-.398)+dz)+V((.004+dz*6,0,0)) for y in seq(.334,.479,7)],r,mat,True,8)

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
hub=V((.359,-.262,.638))
column=V((0,.93,.367)).normalized()
ex=V((1,0,0))
ez=ex.cross(column)
def steer(x,y,z):return hub+ex*x+column*y+ez*z
axis_cyl('Column',hub-.119*column,column,.039,.249,'Black',24)
parts=[]
parts.append(tube('Grip',[steer(.166*cos(a),0,max(-.131,.162*sin(a))) for a in seq(0,2*pi,56)[:-1]],.0175,'Leather',n=10,closed=True))
parts.append(axis_cyl('Airbag',hub,column,.065,.061,'Black',32,bevel=.009))
parts.append(axis_cyl('Boss',hub+.031*column,column,.033,.005,'Chrome',24))
parts.append(axis_cyl('Emblem',hub+.034*column,column,.029,.005,'Black',24))
for sgn in [-1,1]:
    parts.append(solid('Spoke',[[steer(x*sgn,d,z) for x,z in [(.041,.032),(.163,.029),(.152,-.019),(.046,-.032)]] for d in [-.016,.008]],'RimDark',bevel=.004))
    parts.append(tube('Spoke lower',[steer(sgn*x,0,z) for x,z in [(.025,-.038),(.051,-.127)]],.012,'RimDark'))
    parts.append(tube('Paddle',[steer(sgn*.116,-.042,z) for z in [-.051,.059]],.011,'Chrome'))
    for i in [0,1]:
        parts.append(axis_cyl('Thumb switch',steer(sgn*(.091+i*.022),.011,.008),column,.007,.008,'Caliper' if i else 'Black',10))
parts.append(tube('Top center',[steer(x,0,.162) for x in [-.007,.007]],.0184,'Caliper',n=12))
# Tandem wipers follow the curvature of the lower windscreen.
from mathutils.bvhtree import BVHTree
windshield=BVHTree.FromObject(bpy.data.objects['Windshield'],bpy.context.evaluated_depsgraph_get())
def on_screen(u,t):
    f=abs(u)*4
    k=min(3,int(f))
    knots=[canopy(i,t) for i in range(5)]
    knots.insert(0,V((-knots[1].x,knots[1].y,knots[1].z)))
    knots.append(knots[-1]*2-knots[-2])
    def curve(i):return (knots[i]+4*knots[i+1]+knots[i+2])/6
    p=mix(curve(k),curve(k+1),f-k)
    p.x*=1 if u>=0 else -1
    loc,norm,face,dist=windshield.find_nearest(p)
    if norm.z<0:norm=-norm
    return loc+norm*.011
for a,b in [(-.86,-.014),(-.035,.854)]:
    path=[on_screen(u,.069+.058*(u-a)) for u in seq(a,b,24)]
    tube('Wiper blade',path,.0065,'Black',n=6)
    tube('Wiper arm',[on_screen(b-.028,.014),on_screen(b-.192,.046)+V((0,-.012,.013)),on_screen((a+b)*.5,.098)+V((0,-.004,.008))],.007,'RimDark',n=6)
    axis_cyl('Wiper pivot',on_screen(b-.028,.014),(0,-.52,.86),.014,.019,'Black',12)
box('Camera module',(0,-.356,1.032),(.136,.079,.065),'Black',.025)
tube('Rear view mount',[(0,-.363,1.049),(0,-.305,.969)],.012)
box('Interior mirror',(0,-.301,.969),(.237,.04,.065),'Black',.018)
box('Interior glass',(0,-.279,.969),(.224,.006,.054),'Mirror',.0014)
# V engine shoulders under the backlight.
box('Plenum',(0,1.007,.653),(.63,.441,.168),'RimDark',.035)
box('Cam cover',(.226,1.021,.739),(.165,.405,.053),'Black',.022,True)
for y in seq(.88,1.14,5):
    box('Cam ribs',(.226,y,.77),(.137,.012,.013),'Rim',.004,True)

# Lamp returns, quarter air outlets and black border for the raised side glass.
def marker(y,z,dx):
    return flank(y,z)+V((dx,0,0))
for z0,z1,mat,d in [(.623,.741,'Black',.003),(.674,.725,'GlassRed',.0045),(.69,.707,'Taillight',.007)]:
    panel('Tail wrap',[[marker(y,mix(.705,mix(z0,z1,t),k),d*(.66+.34*k)) for t in [0,.5,1]] for y,k in [(1.875,.055),(1.927,.205),(2.035,.584),(2.112,.87),(2.14,1)]],mat,.004,1)
for mat,d,h in [('Black',.003,.009),('Caliper',.0056,.005)]:
    panel('Side marker',[[marker(y,.415+.23*(y+1.98)+h*t*k,d) for t in [-1,0,1]] for y,k in [(-2.019,.12),(-2.008,.89),(-1.983,1),(-1.911,.9),(-1.898,.14)]],mat,.003,1)
quarter=BVHTree.FromObject(bpy.data.objects['Rear quarter'],bpy.context.evaluated_depsgraph_get())
def qvent(y,t):
    z=.493-.195*t+.07*(y-1.855)
    hit,normal,face,distance=quarter.ray_cast(V((1.21,y,z)),V((-1,0,0)))
    return (hit+V((.004,0,0))) if hit is not None else marker(y,z,.008)
panel('Rear brake outlet',[[qvent(1.799+.058*t+.141*u*(1-.41*t),t) for u in [0,.16,.54,.88,1]] for t in seq(0,1,7)],'Black',.008,1)
for i in range(3):
    t=.2+.262*i
    tube('Brake outlet fin',[qvent(1.799+.058*t+.141*u*(1-.41*t),t)+V((.004,0,.014*u)) for u in seq(.055,.945,5)],.0045,'RimDark',True,6)
# Lower sweep is the edge of the opening, with a colour-matched top crease.
tube('Window gutter',spline([canopy(j,0) for j in range(5,12)],5),.008,'Black',True,8)
tube('Division bar',[mix(canopy(9,t),canopy(10,t),.79-.38*t) for t in seq(0,1,14)],.01,'Black',True,8)
# Black vinyl edge under each rocker.
tube('Sill gasket',[V((side_x(y,.173),y,.173)) for y in seq(-.866,.205,32)],.004,'Black',True,6)
# Back the bumper junction with a formed inner return.
for y,sign in [(-2.04,1),(2.14,-1)]:
    panel('Cheek return',[[flank(y,z)+V((dx,dy*sign,0)) for dx,dy in [(-.044,.003),(-.014,.003),(-.007,.006),(-.015,.026)]] for z in seq(.124,shoulder(y)-.003,12)],'Paint',.006,1)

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
    lathe('Control ring',((i-1)*.063,-.375,.455),(0,1,0),[(-.005,.019),(.001,.019),(.001,.017),(-.005,.017)],'Chrome',20)
    box('Selector mark',((i-1)*.063,-.373,.467),(.0016,.001,.006),'Light',0)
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
parts.append(solid('Wheel mark',[[steer(x,d,z) for x,z in [(-.019,-.009),(0,.015),(.019,-.009),(0,.003)]] for d in [.036,.038]],'Chrome'))
tube('Door pull',spline([(.669,-.328,.543),(.639,-.302,.548),(.629,-.131,.536),(.664,-.096,.519)]),.012,'RimDark',True,8)
tube('Door insert',spline([(.668,-.431,.61),(.665,-.221,.595),(.666,.044,.602),(.677,.339,.628)]),.0025,'Caliper',True,6)
box('Mode insert',(0,-.091,.512),(.036,.012,.002),'Black',.0008)

# END VEHICLE
def batch_static():
    # Keep moving and removable panels addressable. Consolidate small fixed
    # parts into material batches instead of hundreds of separate draw calls.
    groups={}
    keep={'Door','Bonnet','Engine cover','SteeringWheel','Canopy roof',
          'Bucket shell','Seat insert','Active spoiler','Windshield',
          'Rear screen','Quarter and drop glass','Mirror glass','Mirror housing'}
    for ob in list(sc.objects):
        if ob.name in keep or ob.name.startswith(('Wheel_', 'Fixed caliper')):continue
        if ob.name.startswith(('Stalk','Mirror seal','Turn repeater')):key='Mirror trim'
        else:key='Vanta '+ob.data.materials[0].name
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
                a=ease((abs(x)-.694)/.272)
                if y>1.76:
                    k=ease((y-1.76)/.405)
                    q=ease((.68-z)/.51)
                    v.co.y-=k*(.066*a+.105*q*(.72+.28*a))
                    v.co.x*=1-k*(.026+.034*q)*a
                if y< -1.757:
                    k=ease((-y-1.757)/.382)
                    v.co.y+=k*(.061*a+.031*ease((.42-z)/.245))
                    v.co.x*=1-k*.018*a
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
    assert 150000<=total<=350000, 'Triangle budget exceeded'
    assert len(M)==15
    for axle,track,cy,radius,width_m in [('F',.82,-1.35,.345,.255),('R',.80,1.35,.355,.335)]:
        for side,sign in [('L',1),('R',-1)]:
            obj=sc.objects['Wheel_'+axle+side]
            assert (obj.location-V((track*sign,cy,radius))).length<1e-5
            assert (obj.dimensions-V((width_m,radius*2,radius*2))).length<1e-5
    corners=[o.matrix_world@V(v) for o in sc.objects if o.type=='MESH' for v in o.bound_box]
    print('BOUNDS',[(min(p[i] for p in corners),max(p[i] for p in corners)) for i in range(3)],flush=True)
    for o in sc.objects:
        me=o.data
        bm=bmesh.new()
        bm.from_mesh(me)
        bad=sum(not e.is_manifold or not e.is_contiguous for e in bm.edges)
        tiny=sum(f.calc_area()<1e-11 for f in bm.faces)
        if bad or tiny or bm.calc_volume(signed=True)<=0:
            raise ValueError((o.name,bad,tiny,bm.calc_volume(signed=True)))
        bm.free()
bake()
if not run or os.getenv('TEST_EXPORT'):
    result=bpy.ops.export_scene.gltf(filepath=str(out/'apex_vanta.glb'),export_format='GLB',export_apply=True,export_yup=True,export_cameras=False,export_lights=False)
    assert 'FINISHED' in result
if os.getenv('BUILD_ONLY'):
    sys.exit(0)
def aim(o,target):
    o.rotation_euler=(V(target)-o.location).to_track_quat('-Z','Y').to_euler()
def light(name,loc,target,w,h,power,col=(1,1,1)):
    la=bpy.data.lights.new(name,'AREA')
    la.shape='RECTANGLE'
    la.size=w
    la.size_y=h
    la.energy=power
    la.color=col
    ob=bpy.data.objects.new(name,la)
    sc.collection.objects.link(ob)
    ob.location=loc
    aim(ob,target)
material('Floor',(.048,.054,.064),.02,.58)
box('Ground',(0,0,-.057),(1600,1600,.11),'Floor',0)
light('Ceiling',(-2.01,1.69,5),(0,0,.4),1.22,5.16,325)
light('Ribbon',(3,1,3.8),(0,0,.5),.72,5.6,330,(.86,.93,1))
light('Softbox',(-3.2,-1.7,2.58),(0,-.1,.5),3.8,.43,215,(1,.92,.82))
light('Rear rim',(-.5,4,2.9),(0,1,.6),4,.64,370,(.78,.86,1))
light('Nose',(.3,-4,1.52),(0,-1,.45),2.6,.48,108)
light('Shoulder wash',(4.1,-.28,1.98),(0,0,.45),.53,2.95,62,(.91,.96,1))
world=bpy.data.worlds.new('Studio')
world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.17,.19,.22,1)
world.node_tree.nodes['Background'].inputs[1].default_value=.45
sc.world=world
cam=bpy.data.cameras.new('Camera')
ob=bpy.data.objects.new('Camera',cam)
sc.collection.objects.link(ob)
sc.camera=ob
sc.render.engine='CYCLES'
sc.cycles.samples=int(os.getenv('SAMPLES','3' if run else '32'))
sc.cycles.max_bounces=7
sc.cycles.diffuse_bounces=1
sc.cycles.glossy_bounces=3
sc.cycles.transmission_bounces=7
sc.cycles.use_denoising=True
sc.cycles.use_adaptive_sampling=True
sc.cycles.adaptive_threshold=.027
sc.cycles.adaptive_min_samples=4
sc.render.resolution_x=1280
sc.render.resolution_y=720
sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG'
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
clay=material('Plaster',(.272,.265,.252),0,.61)
for override in range(1+int(os.getenv('CLAY','1' if run else '0'))):
    if override:
        for o in sc.objects:
            if o.type=='MESH' and o.name!='Ground':
                for slot in o.material_slots:slot.material=clay
    views=[('front',(5.36,-6.94,2.43),62,(0,-.16,.52)),('side',(27,0,2.1),0,(0,0,.54)),('rear',(-5.52,6.94,2.31),62,(0,.13,.51)),('top',(0,0,8),0,(0,0,0))]
    if os.getenv('DETAILS') and not override:
        views.extend([('lamp',(1.38,-3.3,1.22),57,(.64,-1.972,.514)),('wheel',(2.53,-1.95,.676),48,(.897,-1.346,.365)),('cockpit',(-.374,.335,.923),22,(.221,-.462,.578)),('tail',(-1.3,3.98,1.114),53,(-.31,2.02,.458))])
    if os.getenv('CLOSE_ONLY') and not override:views=views[4:]
    for name,loc,lens,tar in views:
        ob.location=loc
        aim(ob,tar)
        if name=='top':ob.rotation_euler=(0,0,pi/2)
        cam.clip_start=.025
        cam.clip_end=1700
        cam.type='PERSP' if lens else 'ORTHO'
        if lens:cam.lens=lens
        else:cam.ortho_scale=5.37
        sc.render.filepath=str(out/(('clay_' if override else '')+name+'.png'))
        print('RENDER',sc.render.filepath,flush=True)
        bpy.ops.render.render(write_still=True)


print('Known limitations: exterior-focused cockpit, simplified hidden mechanical parts, '
      'modelled vent inserts and simulated brake drillings. No game-specific LODs or rig.')
