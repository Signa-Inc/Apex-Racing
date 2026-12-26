# Готовит для игры машины, сделанные заново в Blender: складывает части так же, как convert_car.py.
# blender -b --factory-startup --python Tools/Blender/convert_new.py -- F40New
import bmesh, bpy, json, math, os, sys
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import turning

name = sys.argv[sys.argv.index("--") + 1]
# Папка в игре: папка в Tools/Blender, база и колея из CarLibrary (колёса в игре стоят по ним), правый руль.
CARS = {
    "S15": ("S15", 2.525, 1.470, True), "AE86": ("AE86", 2.4, 1.432, True), "RX7": ("RX7", 2.425, 1.526, True), "R34": ("R34", 2.665, 1.480, True),
    "Supra": ("Supra", 2.55, 1.520, False), "R35": ("R35", 2.78, 1.594, False), "M5E34": ("M5E34", 2.761, 1.474, False), "M5F90": ("M5F90", 2.982, 1.615, False),
    "VAZ": ("VAZ2107", 2.424, 1.390, False), "GT500": ("GT500", 2.72, 1.661, False), "P911": ("P911", 2.45, 1.538, False), "GT3": ("911GT3", 2.457, 1.580, False),
    "TurboS": ("TurboS", 2.45, 1.583, False), "F40": ("F40", 2.45, 1.588, False), "S1": ("AudiS1", 2.204, 1.465, False), "Chiron": ("Chiron", 2.711, 1.723, False),
    "LaFerrari": ("LaFerrari", 2.65, 1.711, False), "Revuelto": ("Revuelto", 2.779, 1.790, False), "Gemera": ("Gemera", 3.0, 1.708, False),
    "P1": ("P1", 2.67, 1.653, False), "Zonda": ("Zonda", 2.73, 1.684, False),
}
file, WHEELBASE, TRACK, RIGHT_HAND = CARS[name]
RENAME = {"F40": {"Steering": {"Leather": "Black"}}, "GT3": {"Body": {"Rim": "Chrome"}, "Wheel": {"Black": "RimDark"}}}.get(name, {})
# Эти материалы игра знает сама: краску, резину и диски красит игрок. Остальные берём из файла модели.
KNOWN = {"Paint", "Black", "Glass", "GlassLight", "GlassRed", "GlassOrange", "Light", "Taillight", "Rim", "RimDark", "Tire", "Disc", "Caliper", "Chrome", "Leather", "Mirror"}
OUT = os.path.join(HERE, "..", "..", "Assets", "Art", "Cars", name); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, file, "car.blend"))
meshes = [o for o in bpy.data.objects if o.type == "MESH"]

finishes = {}
for material in bpy.data.materials:
    kind = material.name.split(".")[0]
    if kind in KNOWN or kind in finishes or not material.use_nodes: continue
    node = next((n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if node: finishes[kind] = (tuple(node.inputs["Base Color"].default_value)[:3], node.inputs["Metallic"].default_value, 1 - node.inputs["Roughness"].default_value)

# Центры и размеры колёс: по шинам.
corners = {}
for item in meshes:
    if not item.name.startswith("Wheel_"): continue
    tire = {v for p in item.data.polygons if item.data.materials[p.material_index].name.startswith("Tire") for v in p.vertices}
    points = np.array([item.matrix_world @ item.data.vertices[v].co for v in tire]); low, high = points.min(0), points.max(0)
    corners[item.name[-2:]] = ((low + high) / 2, (high[2] - low[2]) / 2, high[0] - low[0])
front = (corners["FL"][0][1] + corners["FR"][0][1]) / 2; rear = (corners["RL"][0][1] + corners["RR"][0][1]) / 2
ground = min(c[2] - r for c, r, _ in corners.values())
place = Matrix.Translation((0, -(front + rear) / 2, -ground))

# Подгонка под физику: кузов растягивается между арками (сами арки и свесы не меняются) и по ширине колеи.
half, radius = float(rear - front) / 2, float(corners["FL"][1])
stretch = (WHEELBASE / 2 - half)
inner = half - radius * 1.25
wide = TRACK / float(corners["FL"][0][0] - corners["FR"][0][0])
if abs(wide) < .5: wide = TRACK / abs(float(corners["FL"][0][0] - corners["FR"][0][0]))
wide = min(max(abs(wide), .97), 1.08)
def along(y): return y + stretch * max(-1.0, min(1.0, y / inner))
def fit(mesh, mirror):
    for v in mesh.vertices: v.co.y = along(v.co.y); v.co.x *= -wide if mirror else wide
    if mirror: mesh.flip_normals()
center = {}
for k, (c, _, _) in corners.items():
    c = place @ Vector(c); center[k] = Vector((c.x * wide, along(c.y), c.z))
print("[FIT]", name, "база", round(half * 2, 3), "->", WHEELBASE, "ширина x", round(wide, 3))

SIDES = {"FL": "Front Left", "FR": "Front Right", "RL": "Rear Left", "RR": "Rear Right"}
groups = {}
for item in meshes:
    kind, corner = item.name.split("_")[0], item.name[-2:]
    if kind == "Wheel" and corner != "FR": continue                                  # колесо в игре одно на все углы
    title = {"Wheel": "Wheel", "Caliper": "Caliper " + SIDES.get(corner, ""), "Glass": "Windows", "SteeringWheel": "Steering"}.get(kind, "Body")
    bpy.context.view_layer.objects.active = item
    mesh = bpy.data.meshes.new_from_object(item.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    mesh.transform(place @ item.matrix_world)
    if kind not in ("Wheel", "Caliper"): fit(mesh, RIGHT_HAND and kind in ("Interior", "SteeringWheel"))
    if kind in ("Wheel", "Caliper"): mesh.transform(Matrix.Translation(-(place @ Vector(corners[corner][0]))))
    groups.setdefault(title, []).append(mesh)

for item in list(bpy.data.objects): bpy.data.objects.remove(item)
made, used = {}, {}
for title, items in groups.items():
    objects = []
    for mesh in items:
        for i, material in enumerate(mesh.materials):
            kind = material.name.split(".")[0]; kind = RENAME.get(title, {}).get(kind, kind)
            if kind not in used: used[kind] = bpy.data.materials.new("~" + kind)
            mesh.materials[i] = used[kind]
        while len(mesh.uv_layers) > 1: mesh.uv_layers.remove(mesh.uv_layers[-1])
        if mesh.uv_layers: mesh.uv_layers[0].name = "UV"
        else: mesh.uv_layers.new(name="UV")
        while mesh.color_attributes: mesh.color_attributes.remove(mesh.color_attributes[0])
        item = bpy.data.objects.new(title, mesh); bpy.context.scene.collection.objects.link(item); objects.append(item)
    bpy.ops.object.select_all(action="DESELECT")
    for item in objects: item.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1: bpy.ops.object.join()
    made[title] = bpy.context.view_layer.objects.active; made[title].name = made[title].data.name = title

# --- Лицевая сторона граней ---
# Blender рисует обе стороны, игра — только лицевую. Для каждой грани смотрим, с какой стороны её видно снаружи.
RAYS = [Vector((math.cos(i * 2.39996) * math.sqrt(1 - z * z), math.sin(i * 2.39996) * math.sqrt(1 - z * z), z)) for i, z in ((i, 1 - (i + .5) / 40) for i in range(40))]

EYES = [Vector((x, y, z)) for x in (-.34, .34) for y in (-.05, .25) for z in (.9, 1.0)]

def tree_of(items):
    points, faces = [], []
    for item in items:
        base = len(points); points += [v.co.copy() for v in item.data.vertices]
        clear = [m.name.startswith("~Glass") for m in item.data.materials]
        faces += [[base + v for v in p.vertices] for p in item.data.polygons if not clear[p.material_index]]
    return BVHTree.FromPolygons(points, faces) if faces else None

def seen(tree, point, normal, whole):
    turn = normal.to_track_quat("Z", "Y").to_matrix(); start = point + normal * .0015; free = 0
    for ray in RAYS:
        way = turn @ ray
        if not whole and point.z + way.z * 1.5 < 0: continue                         # из-под дороги никто не смотрит
        if tree is None or tree.ray_cast(start, way, 12)[0] is None: free += ray.z
    if not whole:
        for eye in EYES:                                                              # глаза в салоне
            way = eye - start; far = way.length
            if way.dot(normal) > 0 and tree.ray_cast(start, way / far, far)[0] is None: free += 2
    return free / sum(r.z for r in RAYS)

def face_out(item, others, whole=False, back=None):
    mesh = item.data; tree = tree_of(others); custom = mesh.has_custom_normals
    old = [Vector(n.vector) for n in mesh.corner_normals] if custom else None
    bm = bmesh.new(); bm.from_mesh(mesh)
    corner = bm.loops.layers.int.new("corner"); k = 0
    for face in bm.faces:
        for loop in face.loops: loop[corner] = k; k += 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.normal_update(); bm.faces.ensure_lookup_table()
    look = {}
    for face in bm.faces:
        middle = face.calc_center_median()                                            # середину может закрывать соседняя деталь: смотрим и у углов
        spots = [middle] + ([middle.lerp(v.co, .85) for v in face.verts] if face.calc_area() > 2e-5 else [])
        look[face] = tuple(sum(seen(tree, p, n, whole) for p in spots) / len(spots) for n in (face.normal, -face.normal)) if face.calc_area() > 1e-9 else (0, 0)
    turned, left = 0, set(bm.faces)
    while left:                                                                       # связный кусок разворачиваем целиком
        first = left.pop(); island, queue = [first], [first]
        while queue:
            for edge in queue.pop().edges:
                if not edge.is_manifold or not edge.is_contiguous: continue
                for near in edge.link_faces:
                    if near in left: left.discard(near); island.append(near); queue.append(near)
        if sum(f.calc_area() * (look[f][0] - look[f][1]) for f in island) >= 0: continue
        for f in island: f.normal_flip(); look[f] = look[f][::-1]
        turned += len(island)
    doubles = []
    for face in bm.faces:
        if look[face][1] > 0 and not mesh.materials[face.material_index].name.startswith("~Glass"): doubles.append(face)
    bm.normal_update()
    count = len(bm.faces)
    if doubles:
        made = bmesh.ops.duplicate(bm, geom=doubles)["geom"]
        for face in [g for g in made if isinstance(g, bmesh.types.BMFace)]:
            face.normal_flip()
            if back is not None and mesh.materials[face.material_index].name == "~Paint": face.material_index = back
    bm.normal_update()
    order = [(loop[corner], face.normal.copy()) for face in bm.faces for loop in face.loops] if custom else None
    bm.loops.layers.int.remove(corner)
    bm.to_mesh(mesh); bm.free()
    if custom: mesh.normals_split_custom_set([old[i] if old[i].dot(n) >= 0 else -old[i] for i, n in order])
    print("[FACES]", item.name, "граней", count, "развёрнуто", turned, "с изнанкой", len(doubles), "свои нормали", custom)

# Стёкла разворачиваем лицом от середины салона, каждое целиком. Изнутри их не рисуют.
def outward(item):
    bm = bmesh.new(); bm.from_mesh(item.data); left, turned, total = set(bm.faces), 0, len(bm.faces)
    while left:
        first = left.pop(); island, queue = [first], [first]
        while queue:
            for edge in queue.pop().edges:
                if not edge.is_contiguous: continue
                for near in edge.link_faces:
                    if near in left: left.discard(near); island.append(near); queue.append(near)
        bm.normal_update()
        if sum(f.calc_area() * f.normal.dot(f.calc_center_median() - Vector((0, f.calc_center_median().y * .6, .7))) for f in island) >= 0: continue
        for f in island: f.normal_flip()
        turned += len(island)
    bm.to_mesh(item.data); bm.free(); print("[GLASS] развёрнуто", turned, "из", total)

if name == "F40":                                                                  # за панелью фонарей сквозной просвет: ставим тёмную стенку
    mesh = made["Body"].data; names = [m.name for m in mesh.materials]
    lamp = np.array([mesh.vertices[v].co[:] for p in mesh.polygons if names[p.material_index] == "~Taillight" for v in p.vertices]); lamp = lamp[lamp[:, 1] > 1.5]
    y, z0, z1 = float(lamp[:, 1].min()) - .06, float(lamp[:, 2].min()) - .07, float(lamp[:, 2].max()) + .07
    for p in mesh.polygons:                                                           # сзади белых ламп нет, иначе ночью серединки фонарей белые
        if names[p.material_index] == "~Light" and p.center.y > 1.5: p.material_index = names.index("~Taillight")
    bm = bmesh.new(); bm.from_mesh(mesh)
    for a, b in ((-.87, -.78), (.78, .87)):
        wall = bm.faces.new([bm.verts.new(p) for p in ((a, y, z0), (a, y, z1), (b, y, z1), (b, y, z0))]); wall.material_index = names.index("~Black")
    bm.to_mesh(mesh); bm.free(); print("[NEW] стенка", y, z0, z1)

# Тёмное днище внутри кузова: в щели между панелями видно темноту, а не дорогу насквозь.
mesh = made["Body"].data; names = [m.name for m in mesh.materials]
if "~Black" not in names: mesh.materials.append(used["Black"]); names.append("~Black")
points = np.array([v.co[:] for v in mesh.vertices]); low, high = points.min(0), points.max(0)
bm = bmesh.new(); bm.from_mesh(mesh)
axle, z, side = WHEELBASE / 2, .2, min(high[0] * .82, TRACK / 2 + .05)
for y0, y1, wide_ in ((low[1] + .35, -axle - .05, TRACK / 2 - .24), (-axle - .05, -axle + radius + .08, TRACK / 2 - .24),
                      (-axle + radius + .08, axle - radius - .08, side), (axle - radius - .08, axle + .05, TRACK / 2 - .24), (axle + .05, high[1] - .35, TRACK / 2 - .24)):
    if y1 <= y0: continue
    at = [(-wide_, y0, z), (wide_, y0, z), (wide_, y1, z), (-wide_, y1, z)]
    for order in (at, at[::-1]):
        face = bm.faces.new([bm.verts.new(p) for p in order]); face.material_index = names.index("~Black")
bm.to_mesh(mesh); bm.free()

car = [made[k] for k in made if k in ("Body", "Windows", "Wing", "Steering")]
for title, item in made.items():
    if title == "Windows": outward(item); continue
    if title in ("Wheel", "Steering") or title.startswith("Caliper"): face_out(item, [item], True)
    else: face_out(item, car, False, [m.name for m in item.data.materials].index("~Black") if title == "Body" else None)

points = np.array([v.co[:] for v in made["Steering"].data.vertices])
hub, axis, _ = turning.ring(points, np.linalg.eigh(np.cov((points - points.mean(0)).T))[1][:, 0])
if axis[1] < 0: axis = -axis                                                          # ось смотрит на водителя
made["Steering"].data.transform(Matrix.Translation(-Vector(hub)))
body = np.array([v.co[:] for v in made["Body"].data.vertices]); low, high = body.min(0), body.max(0)
unity = lambda p: dict(x=-float(p[0]), y=float(p[2]), z=-float(p[1]))
info = dict(id=name, wheelRadius=float(corners["FR"][1]), tireWidth=float(corners["FR"][2]), wheelbase=WHEELBASE,
            frontTrack=float(corners["FL"][0][0] - corners["FR"][0][0]), rearTrack=float(corners["RL"][0][0] - corners["RR"][0][0]),
            steering=unity(hub), steeringAxis=unity(axis), low=dict(x=-float(high[0]), y=float(low[2]), z=-float(high[1])), high=dict(x=-float(low[0]), y=float(high[2]), z=-float(low[1])),
            seatSide=1 if RIGHT_HAND else -1,
            materials=[dict(name=k, color=list(c), metallic=m, smoothness=s, texture="", cut=False) for k, (c, m, s) in finishes.items() if k in used])
# Где фара (правая) и срез трубы: по материалам модели, в осях игры.
def spots(kind, keep):
    found = []
    for item in made.values():
        if item.name in ("Wheel", "Steering") or item.name.startswith("Caliper"): continue
        names = [m.name for m in item.data.materials]
        found += [item.data.vertices[v].co[:] for p in item.data.polygons if names[p.material_index] == "~" + kind for v in p.vertices]
    found = np.array([v for v in found if keep(v)])
    return found if len(found) else None
lamp = spots("Light", lambda v: v[1] < -1.2 and v[0] < -.25)
if lamp is not None: info["lamp"] = unity((np.median(lamp[:, 0]), lamp[:, 1].min(), np.median(lamp[:, 2])))
pipe = spots("Pipe", lambda v: v[1] > 1.4 and v[0] > -.1)
if pipe is not None:
    tip = pipe[pipe[:, 1] > pipe[:, 1].max() - .04]
    info["exhaust"] = unity((np.median(tip[:, 0]), pipe[:, 1].max(), np.median(tip[:, 2])))
json.dump(info, open(os.path.join(OUT, "car.json"), "w"), indent=1)

for material in list(bpy.data.materials):
    if material not in used.values(): material.name = "source " + material.name
for kind, material in used.items(): material.name = kind
for item in bpy.context.scene.objects:
    print("[NEW]", item.name, sum(len(p.vertices) - 2 for p in item.data.polygons), [round(c, 2) for c in item.dimensions], [m.name for m in item.data.materials])
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF", bake_anim=False, path_mode="STRIP")
