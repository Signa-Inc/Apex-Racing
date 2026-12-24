"""Apex Sable: наша машина, построена с нуля. Метры, нос смотрит в -Y, верх +Z, лево машины +X.
blender -b --factory-startup -P build_apex_sable.py -- [папка для снимков] [steps=N] [save]
Кузов: продольные линии заданы по точкам, между ними гладкая поверхность. Стёкла, фары, щели и арки вырезаны по формулам прямо на ней.
"""
import bpy, bmesh, sys, os, math, time
from math import pi, sin, cos, hypot, radians, exp
from mathutils import Vector as V, Matrix
import numpy as np

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SHOTS = ARGS[0] if ARGS else None
OPT = dict(a.split("=") for a in ARGS if "=" in a)
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
FRONT, REAR, TRACK_F, TRACK_R, WHEEL = -1.35, 1.35, 0.815, 0.825, 0.345       # оси, полуколея, радиус колеса

# --- Материалы: имена те же, что понимает convert_car.py ---
def material(name, color, metal=0, rough=.4, coat=0, alpha=1, emit=0, trans=0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*color, 1); p.inputs["Metallic"].default_value = metal; p.inputs["Roughness"].default_value = rough
    p.inputs["Coat Weight"].default_value = coat; p.inputs["Coat Roughness"].default_value = .03
    p.inputs["Transmission Weight"].default_value = trans
    if emit: p.inputs["Emission Color"].default_value = (*color, 1); p.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = (*color, 1)
    return m
MAT = dict(
    Paint=material("Paint", (.34, .075, .012), .55, .30, 1), Glass=material("Glass", (.32, .36, .37), 0, .02, trans=1), GlassLight=material("GlassLight", (.95, .97, 1), 0, .02, trans=1),
    GlassRed=material("GlassRed", (.5, .01, .01), 0, .08, trans=.8), Light=material("Light", (.95, .97, 1), 0, .3, emit=4), Taillight=material("Taillight", (.9, .02, .01), 0, .3, emit=3),
    Tire=material("Tire", (.018, .018, .019), 0, .82), Rim=material("Rim", (.42, .43, .45), .9, .28), RimDark=material("RimDark", (.03, .03, .033), .6, .4), Disc=material("Disc", (.35, .35, .36), 1, .35),
    Caliper=material("Caliper", (.75, .42, .02), .1, .35, 1), Black=material("Black", (.012, .012, .013), .0, .5), Chrome=material("Chrome", (.75, .75, .76), 1, .12),
    Leather=material("Leather", (.055, .04, .034), 0, .65), Mirror=material("Mirror", (.8, .82, .84), 1, .02))

def obj(name, mesh, mats, smooth=35):
    if isinstance(mesh, bmesh.types.BMesh):
        bm = mesh; mesh = bpy.data.meshes.new(name); bm.to_mesh(mesh); bm.free()
    for m in mats: mesh.materials.append(MAT[m])
    o = bpy.data.objects.new(name, mesh); scene.collection.objects.link(o)
    if smooth:
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons)); mesh.set_sharp_from_angle(angle=radians(smooth))
    return o

def smooth(a, b, x):
    t = min(1, max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t)

# Монотонная кривая через точки: без волн между ними.
def curve(*points):
    xs = np.array([p[0] for p in points], float); ys = np.array([p[1] for p in points], float)
    h = np.diff(xs); d = np.diff(ys) / h; m = np.zeros(len(xs)); m[0], m[-1] = d[0], d[-1]
    for i in range(1, len(xs) - 1):
        if d[i - 1] * d[i] > 0:
            a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; m[i] = (a + b) / (a / d[i - 1] + b / d[i])
    def at(x):
        i = int(np.clip(np.searchsorted(xs, x) - 1, 0, len(xs) - 2)); t = min(1, max(0, (x - xs[i]) / h[i]))
        return float((1 + 2 * t) * (1 - t) ** 2 * ys[i] + t * (1 - t) ** 2 * h[i] * m[i] + t * t * (3 - 2 * t) * ys[i + 1] + t * t * (t - 1) * h[i] * m[i + 1])
    return at

# --- Линии кузова: (y, x, z). От порога к середине крыши. ---
def line(*points): return curve(*[(p[0], p[1]) for p in points]), curve(*[(p[0], p[2]) for p in points])
LINES = [   # снизу вверх
    line((-2.10, .80, .150), (-1.8, .895, .145), (-1.35, .925, .14), (-.7, .905, .135), (.6, .915, .135), (1.35, .945, .15), (1.8, .925, .215), (2.12, .85, .315)),         # низ порога
    line((-2.10, .82, .235), (-1.8, .925, .24), (-1.35, .955, .25), (-.7, .925, .25), (.6, .935, .25), (1.35, .975, .27), (1.8, .95, .325), (2.12, .865, .40)),            # верх порога
    line((-2.10, .815, .34), (-1.8, .925, .37), (-1.35, .96, .39), (-.7, .905, .40), (.0, .895, .41), (.6, .915, .42), (1.35, .985, .43), (1.8, .955, .46), (2.12, .868, .51)),
    line((-2.10, .80, .445), (-1.8, .915, .49), (-1.35, .96, .52), (-.7, .918, .545), (.0, .91, .56), (.6, .93, .575), (1.35, .99, .59), (1.8, .955, .60), (2.12, .865, .615)),
    line((-2.10, .775, .535), (-1.8, .895, .60), (-1.35, .945, .655), (-.7, .925, .69), (.0, .92, .71), (.6, .94, .735), (1.35, .985, .765), (1.8, .945, .765), (2.12, .855, .715)),   # плечо
    line((-2.10, .735, .585), (-1.8, .835, .675), (-1.35, .875, .765), (-.7, .865, .80), (.0, .86, .82), (.6, .87, .845), (1.35, .905, .90), (1.8, .875, .875), (2.12, .805, .80)),
    line((-2.10, .665, .603), (-1.8, .735, .708), (-1.35, .755, .812), (-.7, .765, .845), (.0, .775, .862), (.6, .785, .885), (1.35, .80, .945), (1.8, .78, .925), (2.12, .73, .872)),   # гребень крыла
    line((-2.10, .54, .612), (-1.8, .575, .712), (-1.35, .585, .792), (-.72, .655, .865), (-.4, .69, .888), (.0, .702, .895), (.6, .695, .912), (1.15, .67, .945), (1.6, .64, .952), (2.12, .61, .905)),   # подоконник
    line((-2.10, .38, .62), (-1.8, .40, .722), (-1.35, .42, .80), (-.72, .60, .878), (-.5, .60, .935), (.0, .555, 1.122), (.2, .535, 1.168), (.45, .525, 1.182), (.8, .515, 1.158), (1.2, .495, 1.085), (1.65, .475, .985), (1.9, .46, .952), (2.12, .45, .918)),   # край крыши
    line((-2.10, .20, .626), (-1.8, .21, .732), (-1.35, .22, .815), (-.72, .32, .893), (-.5, .32, .958), (.0, .295, 1.155), (.2, .285, 1.202), (.45, .28, 1.217), (.8, .275, 1.193), (1.2, .265, 1.117), (1.65, .25, 1.01), (1.9, .24, .965), (2.12, .235, .928)),
    line((-2.10, .0, .628), (-1.8, 0, .735), (-1.35, 0, .82), (-.72, 0, .898), (-.5, 0, .966), (.0, 0, 1.167), (.2, 0, 1.214), (.45, 0, 1.229), (.8, 0, 1.205), (1.2, 0, 1.128), (1.65, 0, 1.018), (1.9, 0, .97), (2.12, 0, .932)),
]
# Насколько середина сечения выдвинута вперёд: нос и лобовое стекло в плане закруглены.
BOW = curve((-2.10, .24), (-1.8, .16), (-1.35, .08), (-.72, .15), (-.5, .15), (.2, .07), (.5, 0), (1.2, -.03), (1.65, -.07), (1.9, -.09), (2.12, -.13))
FLOOR = curve((-2.10, .115), (-1.7, .11), (1.55, .11), (2.12, .29))
STATIONS = [-2.10, -2.04, -1.93, -1.78, -1.6, -1.42, -1.25, -1.05, -.85, -.72, -.6, -.45, -.25, -.05, .12, .28, .45, .65, .9, 1.12, 1.35, 1.55, 1.72, 1.88, 2.0, 2.08, 2.12]
COLUMNS = 6                                  # столько же линий пола, сколько верхних: на них натянуты нос и корма

def ring(y):
    side = [(x(y), z(y)) for x, z in LINES]
    top = side[-COLUMNS:]                    # от гребня крыла к середине
    low = [(top[i][0] / top[0][0] * side[0][0] * .97, FLOOR(y)) for i in range(COLUMNS)]
    return low[::-1] + side                  # середина пола → край пола → порог → … → середина крыши
def place(p, y): return V((p[0], y - BOW(y) * (1 - (p[0] / .95) ** 2), p[1]))

def shell():
    bm = bmesh.new(); rings = []
    for y in STATIONS: rings.append([bm.verts.new(place(p, y)) for p in ring(y)])
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n - 1): bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
    rows = n - 2 * COLUMNS                   # линии борта между полом и верхом
    for r, end in ((rings[0], -1), (rings[-1], 1)):
        grid = [r[:COLUMNS]] + [[None] * COLUMNS for _ in range(rows)] + [r[-COLUMNS:][::-1]]
        for j in range(1, rows + 1):
            t = j / (rows + 1)
            for i in range(COLUMNS - 1):
                part = i / (COLUMNS - 1); lowp, highp, edge = grid[0][i].co, grid[-1][i].co, r[COLUMNS - 1 + j].co
                z = lowp.z + (highp.z - lowp.z) * ((edge.z - r[COLUMNS - 1].co.z) / (r[COLUMNS + rows].co.z - r[COLUMNS - 1].co.z))
                x = (lowp.x * (1 - t) + highp.x * t) * (1 + .06 * sin(pi * t) * part)
                y = lowp.y * (1 - t) + highp.y * t
                y += (-.045 if end < 0 else .035) * sin(pi * t)          # нос и корма чуть выпуклые
                grid[j][i] = bm.verts.new((x, y, z))
            grid[j][COLUMNS - 1] = r[COLUMNS - 1 + j]
        for j in range(rows + 1):
            for i in range(COLUMNS - 1):
                q = (grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i])
                bm.faces.new(q if end < 0 else q[::-1])
    crease = bm.edges.layers.float.new("crease_edge")
    sharp = {COLUMNS - 1: .8, COLUMNS: .5, COLUMNS + 4: .35, COLUMNS + 6: .15, COLUMNS + 7: .55, COLUMNS + 8: .45}
    for r0, r1 in zip(rings, rings[1:]):
        for i, power in sharp.items(): bm.edges.get((r0[i], r1[i]))[crease] = power
    for r, power in ((rings[0], .35), (rings[-1], .72)):
        for i in range(COLUMNS - 1, n - 1): bm.edges.get((r[i], r[i + 1]))[crease] = power if i > COLUMNS + 3 or r is rings[-1] else .2
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if sum(f.normal.z for f in bm.faces if f.calc_center_median().z > 1) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("cage"); bm.to_mesh(mesh); bm.free()
    o = bpy.data.objects.new("cage", mesh); scene.collection.objects.link(o)
    mod = o.modifiers.new("s", "SUBSURF"); mod.levels = mod.render_levels = int(OPT.get("level", 3)); mod.boundary_smooth = "PRESERVE_CORNERS"
    done = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(o)
    for v in done.vertices:                  # шов посередине — ровно в нуле
        if abs(v.co.x) < 1e-4: v.co.x = 0
    return done

# Формы поверх гладкого кузова: раздутые арки, горб капота, выштамповка на двери.
def shape(p):
    side = smooth(.60, .84, p.x)
    for axle, r, out, wide in ((FRONT, .40, .022, .085), (REAR, .405, .030, .10)):
        d = hypot(p.y - axle, p.z - WHEEL)
        p.x += out * side * exp(-((d - r) / wide) ** 2) * (1 if p.z > .2 else .6)
    if -1.95 < p.y < -.62 and p.z > .55: # капот: два ребра и приподнятая середина
        along = smooth(-1.98, -1.55, p.y) * (1 - smooth(-.95, -.62, p.y))
        edge = .30 + .10 * smooth(-1.8, -.8, p.y)
        p.z += .020 * along * (1 - smooth(edge - .05, edge + .015, p.x))
    if -.75 < p.y < .85: # дверь: свет ловит вогнутая полоса снизу
        p.x -= .026 * exp(-((p.z - (.37 + .06 * smooth(-.6, .8, p.y))) / .075) ** 2) * smooth(-.78, -.45, p.y) * (1 - smooth(.55, .86, p.y)) * side

def mirror_object(o):
    m = o.modifiers.new("m", "MIRROR"); m.use_clip = True; m.merge_threshold = .0004
    return o

body = shell()
for v in body.vertices: shape(v.co)
print("полукузов", len(body.polygons))

# --- Вырезание по формуле: f < 0 внутри. Рёбра режутся точно по нулю. ---
def cut(bm, f):
    value = {v: f(v.co) for v in bm.verts}
    for v, d in value.items():
        if abs(d) < 2e-5: value[v] = 0
    fresh = [v for v, d in value.items() if d == 0]
    for e in [e for e in bm.edges if value[e.verts[0]] * value[e.verts[1]] < 0]:
        a, b = e.verts; t = value[a] / (value[a] - value[b])
        _, n = bmesh.utils.edge_split(e, a, t); value[n] = 0; fresh.append(n)
    bmesh.ops.connect_verts(bm, verts=fresh)
    return {face for face in bm.faces if sum(value[v] for v in face.verts) < 0}

def take(bm, f):                              # вырезанный кусок уходит в свою сетку
    inside = cut(bm, f); other = bm.copy()
    index = {face.index for face in inside} if not bm.faces.index_update() else None
    bm.faces.ensure_lookup_table(); other.faces.ensure_lookup_table()
    bmesh.ops.delete(other, geom=[other.faces[i] for i in range(len(other.faces)) if i not in index], context="FACES")
    bmesh.ops.delete(bm, geom=list(inside), context="FACES")
    return other

def polygon(points, r=0):                     # расстояние до многоугольника со скруглением r
    pts = [np.array(p, float) for p in points]; n = len(pts)
    def d(x, y):
        best, inside = 1e9, False
        for i in range(n):
            ax, ay = pts[i]; bx, by = pts[(i + 1) % n]; ex, ey = bx - ax, by - ay
            t = min(1, max(0, ((x - ax) * ex + (y - ay) * ey) / (ex * ex + ey * ey))); best = min(best, (x - ax - ex * t) ** 2 + (y - ay - ey * t) ** 2)
            if (ay > y) != (by > y) and x < ex * (y - ay) / ey + ax: inside = not inside
        return (-1 if inside else 1) * math.sqrt(best) - r
    return d

def straight(p):                              # номер сечения, на котором лежит точка: снимаем выгиб в плане
    y = p.y
    for _ in range(4): y = p.y + BOW(y) * (1 - (p.x / .95) ** 2)
    return y
SILL, RAIL = LINES[7], LINES[8]
far = lambda p, ok, d: d if ok else 9

bm = bmesh.new(); bm.from_mesh(body)
# Арки колёс.
arch = lambda p: far(p, p.x > .45 and p.z < .85, min(hypot(p.y - FRONT, p.z - WHEEL) - .383, hypot(p.y - REAR, p.z - WHEEL) - .388))
bmesh.ops.delete(bm, geom=list(cut(bm, arch)), context="FACES")

# Стёкла.
def windshield(p):
    if p.z < .8 or p.y > .4: return 9
    y = straight(p); return max(-.665 - y, y - .165, p.x - (RAIL[0](y) - .030))
def backlight(p):
    if p.z < .8 or p.y < .5: return 9
    y = straight(p); return max(.90 - y, y - 1.60, p.x - (RAIL[0](y) - .032))
low = [place((SILL[0](y), SILL[1](y) + .026), y) for y in np.linspace(-.36, 1.13, 24)]
high = [place((RAIL[0](y), RAIL[1](y) - .040), y) for y in np.linspace(1.02, -.12, 24)]
glasshouse = polygon([(p.y, p.z) for p in low] + [(p.y, p.z) for p in high], .008)
side_window = lambda p: far(p, p.x > .4 and p.z > .8, glasshouse(p.y, p.z))
glass = dict(front=take(bm, windshield), rear=take(bm, backlight), side=take(bm, side_window))

# Воронки: фары, решётка, боковые заборники, фонарь, номер, прорези капота.
face = lambda d, end: lambda p: far(p, p.y * end > 1.70 and p.x < .93, d(p.x, p.z))
lamp = polygon([(.43, .487), (.76, .478), (.845, .515), (.835, .548), (.76, .543), (.43, .517)], .008)
mouth = polygon([(-.1, .205), (.47, .205), (.545, .30), (.47, .405), (-.1, .415)], .02)
gill = polygon([(.655, .205), (.765, .215), (.775, .385), (.70, .405)], .015)
bar = polygon([(-.1, .688), (.72, .674), (.86, .69), (.86, .72), (.72, .724), (-.1, .732)], .006)
plate = polygon([(-.1, .50), (.27, .50), (.25, .615), (-.1, .615)], .008)
vent = polygon([(.27, -1.29), (.40, -1.20), (.41, -1.13), (.30, -1.21)], .010)
scoop = polygon([(-.80, .335), (-.735, .335), (-.665, .60), (-.70, .60)], .008)
HOLES = dict(lamp=take(bm, face(lamp, -1)), mouth=take(bm, face(mouth, -1)), gill=take(bm, face(gill, -1)), bar=take(bm, face(bar, 1)), plate=take(bm, face(plate, 1)),
             pipe=take(bm, lambda p: far(p, p.y > 1.7 and p.z < .5, min(hypot(p.x - .555, p.z - .372), hypot(p.x - .655, p.z - .372)) - .0395)),
             vent=take(bm, lambda p: far(p, p.z > .7 and p.y < -.9, vent(p.x, p.y))), scoop=take(bm, lambda p: far(p, p.x > .8 and p.y < -.5 and p.y > -.9, scoop(p.y, p.z))))

# Щели между панелями.
door = polygon([(-.47, .235), (.52, .235), (.66, .42), (.715, .70), (.70, 1.0), (-.40, 1.0), (-.565, .80), (-.60, .55), (-.56, .30)], .02)
hood = polygon([(-.1, -2.02), (.50, -1.965), (.575, -1.80), (.60, -1.3), (.655, -.80), (.60, -.60), (-.1, -.60)], .015)
boot = polygon([(-.1, 1.50), (.52, 1.52), (.60, 1.72), (.645, 2.4), (-.1, 2.4)], .02)
flap = lambda p: far(p, p.x > .6 and p.z > .7 and p.y > .8, abs(hypot(p.y - 1.02, p.z - .845) - .062) - .0018)
# (где, линия, полширины). Сначала режем по самой линии, потом отступаем от неё в обе стороны: иначе узкая щель пройдёт между точками сетки.
GAPS = [(lambda p: p.x > .6 and p.z < SILL[1](p.y) + .02 and -.72 < p.y < .85, lambda p: door(p.y, p.z), .0024),
        (lambda p: p.z > .56 and p.y < -.55, lambda p: hood(p.x, p.y), .0024),
        (lambda p: p.z > .74 and p.y > 1.45, lambda p: boot(p.x, p.y), .0024),
        (lambda p: p.x > .6 and p.z > .7 and .8 < p.y < 1.25, lambda p: hypot(p.y - 1.02, p.z - .845) - .062, .0018),
        (lambda p: p.x > .7 and p.y < -1.6 and p.z < .487, lambda p: p.y + 1.80 + (p.z - .5) * .25, .0018),
        (lambda p: p.x > .7 and p.y > 1.7 and .30 < p.z < .69, lambda p: p.y - 1.86 - (p.z - .5) * .12, .0018)]
for ok, path, half in GAPS:
    cut(bm, lambda p: far(p, ok(p), path(p)))
    bmesh.ops.delete(bm, geom=list(cut(bm, lambda p: far(p, ok(p), abs(path(p)) - half))), context="FACES")

# Нижний чёрный пояс: губа, пороги, диффузор.
def belt(p):
    lip = .168 if p.y < -1.72 else .172 + .015 * smooth(-.9, .7, p.y)
    if p.y > 1.7: lip = .315 + .125 * (1 - smooth(.70, .78, p.x)) * smooth(1.8, 1.95, p.y)
    return p.z - lip
dark = cut(bm, belt)
for f in bm.faces: f.material_index = 1 if f in dark else 0

def thicken(bm, depth):                       # кромки загибаются внутрь: у панелей появляется толщина
    bm.normal_update(); normal = {v: v.normal.copy() for v in bm.verts}
    edges = [e for e in bm.edges if e.is_boundary and not all(abs(v.co.x) < 1e-4 for v in e.verts)]
    made = bmesh.ops.extrude_edge_only(bm, edges=edges)["geom"]
    kd = {tuple(round(c, 6) for c in v.co): n for v, n in normal.items() if v.is_valid}
    for v in [g for g in made if isinstance(g, bmesh.types.BMVert)]: v.co -= kd[tuple(round(c, 6) for c in v.co)] * depth
    for f in [g for g in made if isinstance(g, bmesh.types.BMFace)]: f.smooth = False
def inner(source, offset, name, mat):         # тёмная оболочка позади щелей
    b = bmesh.new(); b.from_mesh(source); b.normal_update()
    bmesh.ops.delete(b, geom=list(cut(b, arch)), context="FACES")
    for test in (windshield, backlight, side_window, face(lamp, -1), face(mouth, -1), face(gill, -1), face(bar, 1), face(plate, 1), lambda p: far(p, p.y > 1.7 and p.z < .5, min(hypot(p.x - .555, p.z - .372), hypot(p.x - .655, p.z - .372)) - .0395)): bmesh.ops.delete(b, geom=list(cut(b, test)), context="FACES")
    b.normal_update()
    for v, n in [(v, v.normal.copy()) for v in b.verts]:
        v.co -= n * offset
        if abs(v.co.x) < offset: v.co.x = 0
    return mirror_object(obj(name, b, [mat]))
thicken(bm, .011)
mirror_object(obj("Body", bm, ["Paint", "Black"], 40))
inner(body, .010, "Inner shell", "Black")

def bucket(bm, name, depth, push, mat="Black", tilt=1):   # углубление: стенки и дно
    bm.normal_update(); floor = bm.copy()
    mid = sum((v.co for v in floor.verts), V()) / len(floor.verts)
    for v in floor.verts:
        v.co = v.co + V(push) * depth
        v.co.x = v.co.x if abs(v.co.x) < 1e-4 else mid.x + (v.co.x - mid.x) * tilt
    walls = bm.copy(); inside = [e for e in walls.edges if e.is_boundary and not all(abs(v.co.x) < 1e-4 for v in e.verts)]
    pairs = [(e.verts[0].co.copy(), e.verts[1].co.copy()) for e in inside]
    walls.free()
    for a, b in pairs:
        def deep(p): return V((p.x if abs(p.x) < 1e-4 else mid.x + (p.x - mid.x) * tilt, p.y, p.z)) + V(push) * depth
        q = [floor.verts.new(c) for c in (a, b, deep(b), deep(a))]; floor.faces.new(q)
    bmesh.ops.remove_doubles(floor, verts=floor.verts, dist=.0002); bmesh.ops.recalc_face_normals(floor, faces=floor.faces)
    bmesh.ops.reverse_faces(floor, faces=floor.faces) if sum((f.normal.dot(V(push)) * f.calc_area() for f in floor.faces)) > 0 else None
    return mirror_object(obj(name, floor, [mat], 40))
bucket(HOLES["lamp"], "Lamp bucket", .055, (0, 1, -.1)); bucket(HOLES["mouth"], "Mouth", .16, (0, 1, 0), tilt=.95); bucket(HOLES["gill"], "Gill", .12, (0, 1, 0), tilt=.95)
bucket(HOLES["bar"], "Bar bucket", .035, (0, -1, 0)); bucket(HOLES["plate"], "Plate recess", .03, (0, -1, 0), "Paint"); bucket(HOLES["vent"], "Hood vent", .05, (0, .3, -1)); bucket(HOLES["scoop"], "Side vent", .05, (-1, .3, 0))

def pane(bm, name, mat, sink, thick=0):
    bm.normal_update()
    for v, n in [(v, v.normal.copy()) for v in bm.verts]:
        v.co -= n * sink
        if abs(v.co.x) < .004: v.co.x = 0
    return mirror_object(obj(name, bm, [mat], 60))
pane(glass["front"], "Windshield", "Glass", .003); pane(glass["rear"], "Backlight", "Glass", .003); pane(glass["side"], "Side glass", "Glass", .004)
pane(HOLES["lamp"], "Lamp cover", "GlassLight", .002); pane(HOLES["bar"], "Bar cover", "GlassRed", .002)

# ================= Детали =================
def loft(rings, close=True, caps=True):       # трубка через кольца точек
    b = bmesh.new(); made = [[b.verts.new(p) for p in ring] for ring in rings]; n = len(rings[0])
    for r0, r1 in zip(made, made[1:]):
        for i in range(n if close else n - 1): b.faces.new((r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]))
    if caps and close: b.faces.new(made[0][::-1]); b.faces.new(made[-1])
    bmesh.ops.recalc_face_normals(b, faces=b.faces); return b
def box(size, at, turn=(0, 0, 0), bevel=.004, seg=2):
    b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
    bmesh.ops.scale(b, vec=size, verts=b.verts)
    if bevel: bmesh.ops.bevel(b, geom=b.edges[:], offset=bevel, segments=seg, profile=.5, affect="EDGES")
    b.transform(Matrix.Translation(at) @ (Matrix.Rotation(turn[2], 4, "Z") @ Matrix.Rotation(turn[1], 4, "Y") @ Matrix.Rotation(turn[0], 4, "X"))); return b
def join(parts):
    whole = bpy.data.meshes.new("t"); out = bmesh.new()
    for b in parts: b.to_mesh(whole); out.from_mesh(whole); b.free()
    return out
def turned(profile, steps=64, axis="X"):      # тело вращения: (радиус, вдоль оси)
    rings = [[(x, r * cos(a), r * sin(a)) for a in np.linspace(0, 2 * pi, steps, endpoint=False)] for r, x in profile]
    return loft(rings, caps=False)
def tube(points, r, steps=12, up=None):
    pts = [V(p) for p in points]; rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); u = d.cross(V(up) if up else V((0, 0, 1)) if abs(d.z) < .9 else V((1, 0, 0))).normalized(); w = d.cross(u)
        rings.append([p + (u * cos(a) + w * sin(a)) * r for a in np.linspace(0, 2 * pi, steps, endpoint=False)])
    return loft(rings)
def both(b, name, mats, angle=35): return mirror_object(obj(name, b, mats, angle))

# --- Свет: нить дневных огней, две линзы, сзади сплошная полоса ---
def on_nose(x, z, back=0):                    # точка на лице машины: луч спереди
    hit = NOSE.ray_cast(V((x, -4, z)), V((0, 1, 0)))[0]; return V((x, hit.y + back, z))
def on_tail(x, z, back=0):
    hit = NOSE.ray_cast(V((x, 4, z)), V((0, -1, 0)))[0]; return V((x, hit.y - back, z))
from mathutils.bvhtree import BVHTree
_b = bmesh.new(); _b.from_mesh(body); NOSE = BVHTree.FromBMesh(_b); _b.free()
drl = [on_nose(x, .4895 + .004 * (x - .43) + (.026 * smooth(.76, .84, x)), .014) for x in np.linspace(.442, .835, 26)]
both(tube(drl, .0042, 8), "DRL", ["Light"])
lenses = []
for x in (.535, .615, .695):
    c = on_nose(x, .5165, .030); lens = turned([(.0005, -.012), (.007, -.0105), (.0115, -.006), (.0128, 0), (.0150, .001), (.0150, .02)], 24); lens.transform(Matrix.Translation(c) @ Matrix.Rotation(pi / 2, 4, "Z")); lenses.append(lens)
both(join(lenses), "Lenses", ["Light"])
both(join([box((.062, .03, .031), on_nose(x, .5165, .045), bevel=.006) for x in (.535, .615, .695)]), "Lens holders", ["Chrome"])
glow = [on_tail(x, .7095 - .012 * smooth(.3, .75, x) + .010 * smooth(.74, .85, x), .013) for x in np.linspace(0, .835, 40)]
strip = []
for dz in (-.0105, .0105): strip.append(tube([p + V((0, 0, dz)) for p in glow], .0036, 8))
both(join(strip), "Rear strips", ["Taillight"])

# --- Решётка: горизонтальные рёбра и рамка, в боковых заборниках ламели ---
bars = []
for i in range(5):
    z = .238 + i * .036; edge = .455 + .075 * (1 - abs(z - .30) / .11)
    bars.append(loft([[on_nose(x, z, .045) + V((0, dy, dz)) for dy, dz in ((-.012, .001), (0, .005), (.014, .003), (.014, -.003), (0, -.005))] for x in np.linspace(0, edge, 14)]))
both(join(bars), "Grille", ["Black"])
both(join([box((.10, .02, .004), on_nose(.715, z, .04), (.5, 0, 0), .001, 1) for z in np.linspace(.235, .375, 5)]), "Gill slats", ["Black"])
# --- Губа, пороги, диффузор ---
lip = [[on_nose(min(x, .80), .20, 0) * 1.0 + V((0, dy, dz - .20 + .128)) for dy, dz in ((-.050, 0), (-.052, .006), (-.02, .012), (.10, .012), (.10, 0))] for x in np.linspace(0, .80, 24)]
both(loft(lip), "Splitter", ["Black"])
both(loft([[(x0 + dx, y, z) for dx, z in ((-.06, .118), (.030, .116), (.034, .124), (-.06, .15))] for y, x0 in [(y, LINES[0][0](y)) for y in np.linspace(-.93, .93, 16)]]), "Side blade", ["Black"])
both(join([box((.008, .56, .075), (x, 2.00, .222), (.306, 0, 0), .002, 1) for x in (.0, .16, .32, .48)]), "Diffuser fins", ["Black"])
pipes, inner_pipes = [], []
for x in (.555, .655):
    m = Matrix.Translation(on_tail(x, .372, 0) + V((0, .010, 0))) @ Matrix.Rotation(pi / 2, 4, "Z")
    ring_ = turned([(.040, -.10), (.040, 0), (.0385, .003), (.036, .003), (.035, 0), (.034, -.10)], 32); ring_.transform(m); pipes.append(ring_)
    d = turned([(.034, -.07), (.0005, -.07)], 32); d.transform(m); inner_pipes.append(d)
both(join(pipes), "Exhaust", ["Chrome"]); both(join(inner_pipes), "Exhaust depth", ["Black"])
# --- Хвостик на багажнике ---
duck = []
for x in np.linspace(0, .715, 20):
    y = 2.118 + .13 * (1 - (x / .95) ** 2) - .004; z = LINES[10][1](2.12) if x < .235 else np.interp(x, [.235, .45, .61, .73], [.928, .918, .905, .872])
    k = 1 - smooth(.52, .70, x) * .93
    duck.append([(x, y - .15, z + .014), (x, y - .06, z + .006 + .016 * k), (x, y + .010, z + .004 + .036 * k), (x, y + .014, z + .036 * k), (x, y + .002, z - .012), (x, y - .07, z - .010)])
both(loft(duck), "Ducktail", ["Paint"], 50)
# --- Зеркала ---
shell_, glass_ = [], []
for t in np.linspace(0, 1, 9):
    r = math.sqrt(max(.02, 1 - (t * .97) ** 3.2)); shell_.append([(.955 + .098 * r * (abs(cos(a)) ** .75) * (1 if cos(a) > 0 else -1), -.36 - .10 * t, .985 + .058 * r * (abs(sin(a)) ** .75) * (1 if sin(a) > 0 else -1) - .006 * t) for a in np.linspace(0, 2 * pi, 28, endpoint=False)])
both(loft(shell_), "Mirrors", ["Paint"], 50)
both(loft([[(.955 + (p[0] - .985) * .9, y, .985 + (p[2] - .985) * .87) for p in shell_[0]] for y in (-.362, -.3575)]), "Mirror glass", ["Mirror"])
both(loft([[(x, -.385 + dy * w, z + dz) for dy, dz in ((-.030, 0), (-.012, .009), (.020, .006), (.030, 0), (.020, -.006), (-.012, -.009))] for x, z, w in ((.74, .915, 1.3), (.80, .928, 1.0), (.87, .945, .85), (.93, .955, .9))]), "Mirror arms", ["Black"])
# --- Ручки, дворники, рамка стёкол ---
def on_side(y, z, out=0):
    hit = NOSE.ray_cast(V((3, y, z)), V((-1, 0, 0)))[0]; return V((hit.x + out, y, z))
both(loft([[on_side(y, .782 + dz, dx) for dx, dz in ((-.004, .010), (.005, .008), (.006, -.006), (-.004, -.010))] for y in np.linspace(.40, .60, 10)]), "Handles", ["Paint"])
wipe = []
for x0, x1, y1 in ((-.10, -.50, .0), (.46, .02, .0)):
    a = NOSE.ray_cast(V((abs(x0), -.86 - .02, 3)), V((0, 0, -1)))[0]; pts = []
    for t in np.linspace(0, 1, 8):
        x = x0 + (x1 - x0) * t; y = -.845 + .115 * (x / .6) ** 2 + .075 * t; h = NOSE.ray_cast(V((abs(x), y, 3)), V((0, 0, -1)))[0]; pts.append((x, y, h.z + .012))
    wipe.append(tube(pts, .005, 6))
obj("Wipers", join(wipe), ["Black"])

# --- Колёса: десять сдвоенных спиц, шина с дорожками ---
def wheel():
    w, r = .125, WHEEL
    tread = [(.274, -w * .86), (.292, -w), (.318, -w * 1.02), (.336, -w * .95), (r - .002, -w * .84)]
    for g in (-.055, -.018, .018, .055): tread += [(r, g - .005), (r - .007, g - .004), (r - .007, g + .004), (r, g + .005)]
    tread += [(r - .002, w * .84), (.336, w * .95), (.318, w * 1.02), (.292, w), (.274, w * .86)]
    parts = [("Tire", turned(tread, 72))]
    lipr = .274; parts.append(("Rim", turned([(lipr, w * .86), (lipr + .003, w * .93), (lipr - .006, w * .93), (lipr - .012, w * .84), (lipr - .020, w * .5), (lipr - .030, -.01), (lipr - .024, -w * .86), (lipr, -w * .86)], 72)))
    spokes = []
    for k in range(7):
        a = 2 * pi * k / 7
        for side in (-1, 1):
            rows = []
            for t in np.linspace(0, 1, 7):
                rad = .040 + (.264 - .040) * t; spread = side * (.012 + .050 * t ** 1.25); half = .0165 - .0035 * t; front = w * .52 + .030 * (1 - t) ** 2 + .030 * t ** 2.5; deep = .040 - .012 * t
                rows.append([(front - .004, rad, spread - half), (front, rad, spread - half * .5), (front, rad, spread + half * .5), (front - .004, rad, spread + half), (front - deep, rad, spread + half * .8), (front - deep, rad, spread - half * .8)])
            s_ = loft(rows); s_.transform(Matrix.Rotation(a, 4, "X")); spokes.append(s_)
    parts.append(("Rim", join(spokes)))
    parts.append(("Rim", turned([(.0005, w * .52 + .034), (.026, w * .52 + .034), (.029, w * .52 + .030), (.060, w * .52 + .022), (.066, w * .52 + .008), (.066, .02)], 40)))
    nuts = []
    for k in range(5):
        b = turned([(.0005, w * .52 + .030), (.007, w * .52 + .030), (.008, w * .52 + .010)], 10); b.transform(Matrix.Rotation(2 * pi * k / 5, 4, "X") @ Matrix.Translation((0, .044, 0))); nuts.append(b)
    parts.append(("RimDark", join(nuts)))
    parts.append(("Disc", turned([(.075, .030), (.205, .030), (.205, .002), (.075, .002), (.075, .030)], 64)))
    return parts
WHEELS = {}
for y, t, tag in ((FRONT, TRACK_F, "Front"), (REAR, TRACK_R, "Rear")):
    for s, name in ((1, "Left"), (-1, "Right")):
        for i, (mat, b) in enumerate(wheel()):
            m = Matrix.Translation((s * t, y, WHEEL)) @ (Matrix.Identity(4) if s > 0 else Matrix.Rotation(pi, 4, "Z")); b.transform(m); obj(f"Wheel_{tag}{name}_{i}", b, [mat], 30)
        back = -1 if y < 0 else 1                       # суппорт за осью спереди и перед осью сзади
        rows = []
        for a in np.linspace(-.52, .52, 9):
            r0, r1, h = .130, .222, .034 - .010 * abs(a) / .52
            rows.append([(x, r * cos(a), r * sin(a)) for r, x in ((r0, -h + .016), (r1, -h + .016), (r1 + .006, 0 + .016), (r1, h + .016), (r0, h + .016))])
        c = loft(rows); c.transform(Matrix.Translation((s * t, y, WHEEL)) @ Matrix.Rotation(0 if -back * 1 > 0 else pi, 4, "X") @ Matrix.Rotation(.25 * -back, 4, "X")); c.transform(Matrix.Identity(4))
        obj(f"Fixed caliper {tag}{name}", c, ["Caliper"], 40)
# --- Ниши колёс ---
wells = []
for axle, r in ((FRONT, .392), (REAR, .398)):
    rows = [[(x, axle + r * cos(a), WHEEL + r * sin(a)) for a in np.linspace(-.42, pi + .42, 26)] for x in (.56, .915)]; b = loft(rows, close=False)
    b.faces.new([b.verts.new(p) for p in rows[0]]); wells.append(b)
both(join(wells), "Wheel wells", ["Black"])

# ================= Салон =================
def cabin():
    leather, black, chrome, seams = [], [], [], []
    # Пол, перегородки, потолок и двери изнутри.
    black.append(box((1.36, 1.62, .02), (0, .12, .215), bevel=0)); black.append(box((1.30, .02, .52), (0, -.72, .46), (-.25, 0, 0), 0)); leather.append(box((1.24, .03, .60), (0, .98, .56), (-.32, 0, 0), .01))
    black.append(box((1.15, .70, .02), (0, 1.32, .80), (.05, 0, 0), .004))
    # Панель приборов: длинная волна через всю кабину.
    dash = []
    for x in np.linspace(-.655, .655, 25):
        hood_ = .030 * exp(-((x - .355) / .19) ** 4); y = -.60 + .10 * (x / .72) ** 2
        dash.append([(x, y - .10, .822), (x, y + .02, .850 + hood_ * .4), (x, y + .16, .852 + hood_), (x, y + .215, .825 + hood_), (x, y + .20, .79), (x, y + .15, .74), (x, y + .12, .62), (x, y + .02, .52), (x, y - .12, .52)])
    leather.append(loft(dash))
    chrome.append(tube([(x, -.60 + .10 * (x / .72) ** 2 + .203, .783) for x in np.linspace(-.66, .66, 20)], .0035, 6))
    for x in (-.60, -.10, .10, .60): black.append(box((.12, .012, .035), (x, -.60 + .10 * (x / .72) ** 2 + .206, .757), (.1, 0, 0), .004))
    # Щиток приборов и экран.
    black.append(box((.30, .012, .105), (.355, -.362, .838), (-.25, 0, 0), .008)); black.append(box((.25, .012, .13), (0, -.39, .815), (-.25, 0, 0), .008))
    # Тоннель, рычаг, ручник.
    tunnel = [[(sx * (w + .0), y, z) for sx, w, z in ((-1, .16, .22), (-1, .135, h), (-1, .10, h + .02), (1, .10, h + .02), (1, .135, h), (1, .16, .22))] for y, h in ((-.52, .60), (-.40, .60), (-.25, .47), (.0, .445), (.30, .46), (.55, .47), (.90, .44))]
    leather.append(loft(tunnel)); black.append(box((.17, .30, .012), (0, -.12, .482), (.03, 0, 0), .006)); black.append(box((.12, .20, .06), (0, .38, .50), bevel=.02))
    chrome.append(tube([(0, -.13, .48), (0, -.125, .575)], .008, 10)); chrome.append(turned([(.0005, -.024), (.016, -.020), (.022, -.004), (.020, .012), (.010, .021), (.0005, .023)], 20)); chrome[-1].transform(Matrix.Translation((0, -.124, .592)) @ Matrix.Rotation(pi / 2, 4, "Y"))
    black.append(tube([(.075, .14, .49), (.075, .02, .535), (.075, -.05, .55)], .013, 10))
    # Обивка дверей с подлокотником.
    for s in (1, -1):
        leather.append(loft([[(s * (.80 - d), y, z) for d, z in ((.0, .24), (.035, .30), (.035, .50), (.085, .56), (.090, .60), (.050, .625), (.075, .80), (.135, .868), (.10, .872))] for y in np.linspace(-.52, .66, 10)]))
        chrome.append(tube([(s * .735, -.25, .70), (s * .728, -.18, .705), (s * .735, -.11, .70)], .006, 8)); black.append(turned([(.0005, .004), (.072, .002), (.078, 0), (.078, -.01)], 28)); black[-1].transform(Matrix.Translation((s * .762, -.33, .40)) @ (Matrix.Identity(4) if s < 0 else Matrix.Rotation(pi, 4, "Z")))
    # Сиденья: подушка, спинка с боковинами, подголовник.
    for x in (.36, -.36):
        def section(rows, width, along):           # вдоль: (позиция, полуширина, высота боковины)
            out = []
            for place_, half_, wing in rows:
                pts = [(-half_ - .045, .00), (-half_ - .045, wing * .7), (-half_ - .025, wing), (-half_, wing * .85), (-half_ + .05, .035), (0, .025), (half_ - .05, .035), (half_, wing * .85), (half_ + .025, wing), (half_ + .045, wing * .7), (half_ + .045, 0), (half_ * .6, -.05), (-half_ * .6, -.05)]
                out.append([along(place_, u, v) for u, v in pts])
            return loft(out)
        leather.append(section([(-.27, .17, .035), (-.25, .185, .055), (-.10, .19, .075), (.08, .185, .085), (.22, .175, .075)], .4, lambda t, u, v: (x + u, .10 + t, .345 - t * .16 + v)))
        cushion = leather.pop()
        def back_(t, u, v): return (x + u, .335 + t * .36 - v * .95, .34 + t * .93 + v * .30)
        spine = (section([(0, .17, .07), (.12, .185, .095), (.30, .195, .105), (.46, .20, .09), (.56, .175, .055), (.62, .12, .035)], .4, back_))
        head_ = (loft([[(x + u * w, .335 + .70 * .36 - d, .34 + .745 * .93 + h_) for u, d in ((-.11, -.02), (-.12, .02), (-.09, .055), (.09, .055), (.12, .02), (.11, -.02), (.08, -.045), (-.08, -.045))] for h_, w in ((-.055, .85), (-.035, 1), (.035, 1), (.06, .8))]))
        seat_ = obj('Seat', join([cushion, spine, head_]), ['Leather'], 60); m = seat_.modifiers.new('s', 'SUBSURF'); m.levels = m.render_levels = 1
        black.append(box((.36, .44, .05), (x, .10, .265), bevel=.015))
        for u in (-.095, .095): seams.append(tube([V(back_(t, u, .034)) for t in np.linspace(.06, .54, 10)], .0022, 5)); seams.append(tube([(x + u, .10 + t, .345 - t * .16 + .036) for t in np.linspace(-.24, .18, 8)], .0022, 5))
    # Зеркало в салоне и козырьки.
    black.append(box((.23, .02, .062), (0, -.17, 1.095), (.15, 0, 0), .012))
    obj("Cabin leather", join(leather), ["Leather"], 40); obj("Cabin black", join(black), ["Black"], 35); obj("Cabin metal", join(chrome), ["Chrome"], 40); obj("Seams", join(seams), ["Caliper"], 40)
    obj("Inside mirror", box((.205, .003, .048), (0, -.1585, 1.0935), (.15, 0, 0), .001, 1), ["Mirror"], 0)
    # Изнутри крыша и стойки обшиты: тонкая оболочка под кузовом.
    b = bmesh.new(); b.from_mesh(body)
    bmesh.ops.delete(b, geom=[f for f in b.faces if f.calc_center_median().z < .90 or f.calc_center_median().y < -.75 or f.calc_center_median().y > 1.75], context="FACES")
    for test in (windshield, backlight, side_window): bmesh.ops.delete(b, geom=list(cut(b, test)), context="FACES")
    b.normal_update()
    for v, n in [(v, v.normal.copy()) for v in b.verts]:
        v.co -= n * .022
        if abs(v.co.x) < .022: v.co.x = 0
    bmesh.ops.reverse_faces(b, faces=b.faces); both(b, "Headliner", ["Black"], 50)
    # Руль: обод, три спицы, лепестки.
    axis = Matrix.Translation((.355, -.185, .735)) @ Matrix.Rotation(radians(-24), 4, "X")
    rim_ = tube([(.182 * cos(a), 0, .182 * sin(a) * (1 if sin(a) > -.75 else .75 / abs(sin(a)) * .98)) for a in np.linspace(-pi / 2 - .02, 1.5 * pi + .02, 57)], .0155, 12, (0, 1, 0))
    hub = turned([(.0005, .030), (.045, .026), (.056, .012), (.056, -.02), (.0005, -.02)], 28); hub.transform(Matrix.Rotation(pi / 2, 4, "Z"))
    spokes_ = [box((.13, .012, .030), (sx * .105, .004, -.004), (0, sx * .06, 0), .005) for sx in (1, -1)] + [box((.030, .012, .12), (0, .004, -.095), bevel=.005)]
    whole = join([rim_, hub] + spokes_); whole.transform(axis); obj("SteeringWheel", whole, ["Black"], 40)
    paddles = join([box((.018, .004, .075), (sx * .118, -.020, .035), (0, sx * .15, 0), .002, 1) for sx in (1, -1)]); paddles.transform(axis); obj("SteeringWheel paddles", paddles, ["Chrome"], 30)
    # Приборы: дуга оборотов, деления и число передачи; на среднем экране карта из линий.
    face = Matrix.Translation((.355, -.3545, .838)) @ Matrix.Rotation(-.25, 4, "X")
    marks = [tube([(.040 * cos(a), 0, .040 * sin(a)) for a in np.linspace(radians(-35), radians(215), 26)], .0016, 5)]
    for k in range(9):
        a = radians(215 - 250 * k / 8); marks.append(tube([(.030 * cos(a), 0, .030 * sin(a)), (.036 * cos(a), 0, .036 * sin(a))], .0010, 4))
    marks += [box((.045, .001, .003), (sx * .095, 0, z), bevel=0) for sx in (1, -1) for z in (-.022, -.008, .006, .020)]
    lit = join(marks); lit.transform(face); obj("Gauges", lit, ["Light"], 0)
    place_ = Matrix.Translation((0, -.3825, .815)) @ Matrix.Rotation(-.25, 4, "X")
    way = join([tube([(-.10, 0, -.045), (-.06, 0, -.01), (-.02, 0, -.018), (.02, 0, .02), (.055, 0, .012), (.10, 0, .045)], .0018, 5), box((.012, .001, .012), (.02, 0, .02), (0, .78, 0), 0), box((.22, .001, .0016), (0, 0, -.054), bevel=0)]); way.transform(place_); obj("Screen", way, ["Light"], 0)
    col = tube([(.355, -.45, .62), (.355, -.21, .725)], .030, 14); obj("Column", col, ["Black"], 40)
cabin()
for name, share in (("Inner shell", .10), ("Headliner", .5)):
    m = bpy.data.objects[name].modifiers.new("thin", "DECIMATE"); m.ratio = share
# --- Надпись и номер ---
def letters(text, size, at, turn, mat, name, deep=.003):
    c = bpy.data.curves.new(name, "FONT"); c.body = text; c.size = size; c.extrude = deep; c.align_x = "CENTER"; c.align_y = "CENTER"; c.space_character = 1.35; c.resolution_u = 3
    o = bpy.data.objects.new(name, c); scene.collection.objects.link(o); o.matrix_world = Matrix.Translation(at) @ turn
    mesh = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); mesh.transform(o.matrix_world); bpy.data.objects.remove(o)
    return obj(name, mesh, [mat], 0)
BACK = Matrix.Rotation(pi, 4, "Z") @ Matrix.Rotation(pi / 2, 4, "X")
letters("SABLE", .042, on_tail(0, .785, -.002), BACK, "Chrome", "Badge")
obj("Plate", box((.46, .006, .098), on_tail(0, .557, .018), bevel=.002), ["Rim"], 30); letters("APEX 01", .062, on_tail(0, .556, .0145), BACK, "Black", "Plate text", .001)
nose_mark = turned([(.0005, .004), (.020, .004), (.022, .002), (.022, -.004)], 32); nose_mark.transform(Matrix.Translation(on_nose(0, .55, .001)) @ Matrix.Rotation(-pi / 2, 4, "Z")); obj("Nose badge", nose_mark, ["Chrome"], 30)
if "save" in ARGS:
    out = os.path.join(ROOT, "Tools", "Cars", "apex_sable.glb"); bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_apply=True, export_yup=True); print("сохранено", out)
