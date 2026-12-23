# Раскладывает модель Silvia S15 (Ddiaz Design, CC BY-NC-SA 4.0) на части, удобные игре.
# blender -b --factory-startup --python Tools/Blender/convert_s15.py
import bpy, bmesh, os, sys
from collections import defaultdict
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import turning

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Art", "Cars", "S15")
TEXTURES = os.path.join(OUT, "Textures")
os.makedirs(TEXTURES, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "Tools", "Cars", "silvia_s15.glb"))
scene = bpy.context.scene

# Короткие имена материалов вместо имён из исходного файла.
NAMES = {"Coloured": "Coloured", "Window": "Glass", "orange_glass": "GlassOrange", "red_glass": "GlassRed", "InteriorA": "Interior",
         "Base": "Under", "BadgeA": "Badge", "Grille1A": "Grille1", "Grille3A": "Grille3", "Grille5A": "Grille5", "Grille2A": "Grille2",
         "Grille4A": "Grille4", "Grille6A": "Grille6", "ManufacturerPlateA": "Plate", "TexturedA": "Banner", "InteriorTillingA": "Fabric",
         "LightA": "Light", "Carbon1": "Carbon", "EngineA": "Engine", "Paint": "Paint", "Wheel1A_3D_3DWheel1A": "Wheel",
         "CallipersCalliperBadgeA": "CaliperBadge", "phong3": "Pads", "CallipersCalliperGloss": "Caliper"}
for material in list(bpy.data.materials):
    short = material.name.replace("SilviaNissan_SilviaS15F3_1999", "").replace("_Material1", "").strip("_")
    material.name = NAMES[short]
    for node in material.node_tree.nodes:
        if node.type != "TEX_IMAGE" or node.image is None: continue
        is_normal = any(link.to_node.type == "NORMAL_MAP" for output in node.outputs for link in output.links)
        node.image.filepath_raw = os.path.join(TEXTURES, f"{material.name}_{'nor' if is_normal else 'diff'}.png")
        node.image.file_format = "PNG"
        node.image.save()

# Всё в метрах и без вложенных поворотов. Середина между осями — в нуле.
wheel_center = {}
parts = []
for item in [o for o in scene.objects if o.type == "MESH"]:
    matrix = Matrix.Translation((0, -0.014, 0)) @ Matrix.Scale(100, 4) @ item.matrix_world
    name = item.data.materials[0].name
    mesh = item.data.copy()
    mesh.transform(matrix)
    if matrix.determinant() < 0: mesh.flip_normals()
    center = matrix.translation.copy()
    parts.append((name, mesh, center))
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete()

def add(name, mesh):
    item = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(item)
    return item

def join(name, meshes):
    items = [add(name, m) for m in meshes]
    bpy.ops.object.select_all(action="DESELECT")
    for item in items: item.select_set(True)
    bpy.context.view_layer.objects.active = items[0]
    if len(items) > 1: bpy.ops.object.join()
    result = bpy.context.view_layer.objects.active
    result.name = result.data.name = name
    return result

def slot(mesh, name):
    material = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    if name not in mesh.materials: mesh.materials.append(material)
    return list(mesh.materials.keys()).index(name)

def islands(bm):
    """Отдельные куски сетки. Швы развёртки разрезают вершины, поэтому сравниваем по месту."""
    owner = {}
    def find(a):
        while owner[a] != a: owner[a] = owner[owner[a]]; a = owner[a]
        return a
    keys = {v: tuple(round(c, 4) for c in v.co) for v in bm.verts}
    for k in keys.values(): owner.setdefault(k, k)
    for face in bm.faces:
        first = find(keys[face.verts[0]])
        for v in face.verts[1:]: owner[find(keys[v])] = first
    groups = defaultdict(list)
    for face in bm.faces: groups[find(keys[face.verts[0]])].append(face)
    for faces in groups.values():
        points = [v.co for f in faces for v in f.verts]
        yield faces, Vector(map(min, zip(*points))), Vector(map(max, zip(*points)))

def take(mesh, choose):
    """Переносит куски, для которых choose вернул True, в новую сетку."""
    other = mesh.copy()
    for target, keep in ((mesh, False), (other, True)):
        bm = bmesh.new(); bm.from_mesh(target)
        gone = [f for faces, low, high in islands(bm) if choose(low, high) != keep for f in faces]
        bmesh.ops.delete(bm, geom=gone, context="FACES")
        bm.to_mesh(target); bm.free()
    return other

body, glass, wing, wheel, steering = [], [], [], None, []
STEER_LOW, STEER_HIGH = Vector((-0.56, -0.30, 0.59)), Vector((-0.165, -0.13, 0.95))   # где стоит руль
for name, mesh, center in parts:
    if name == "Engine": continue                              # капот не открывается, мотора не видно
    if name == "Wheel":
        if center.x < 0 and center.y < 0:
            mesh.transform(Matrix.Translation(-center)); wheel = mesh
            print("[S15] wheel center", [round(c, 4) for c in center])
        continue
    if name in ("Pads", "Caliper", "CaliperBadge"): continue
    if name in ("Paint", "Coloured", "Carbon", "Badge"):
        part = take(mesh, lambda low, high: low.y > 1.62 and low.z > 0.88 and high.z > 0.99)
        if len(part.polygons): wing.append(part); print("[S15] wing", name, len(part.polygons))
    if name == "Coloured":                                     # стёкла зеркал: смотрят назад и стоят на своих местах
        mirror = slot(mesh, "Mirror")
        for face in mesh.polygons:
            c = face.center
            inside = abs(c.x) < 0.2 and 1.08 < c.z < 1.2 and -0.25 < c.y < -0.1
            outside = 0.7 < abs(c.x) < 0.97 and 0.84 < c.z < 0.94 and -0.42 < c.y < -0.33
            if face.normal.y > 0.75 and (inside or outside): face.material_index = mirror
    if name == "Light":
        rear = slot(mesh, "Taillight"); mesh.materials[0] = bpy.data.materials["Light"]
        for face in mesh.polygons:
            if face.center.y > 0: face.material_index = rear
    if name.startswith("Glass"):
        if name == "Glass":
            lens = slot(mesh, "GlassLight")
            for face in mesh.polygons:
                if abs(face.center.y) > 1.72: face.material_index = lens
        glass.append(mesh)
    else: body.append(mesh)
    if name == "Coloured":
        bm = bmesh.new(); bm.from_mesh(mesh)
        for faces, low, high in islands(bm):
            if high.y > 2.12 and high.z < 0.45: print("[S15] exhaust?", [round(c, 3) for c in low], [round(c, 3) for c in high], len(faces))
        bm.free()
    if name in ("Interior", "Coloured"):
        part = take(mesh, lambda low, high: all(low[i] > STEER_LOW[i] and high[i] < STEER_HIGH[i] for i in range(3)))
        if len(part.polygons): steering.append(part)

join("Body", body); join("Windows", glass); join("Wing", wing)
steer = join("Steering", steering)
import numpy as np
points = np.array([v.co[:] for v in steer.data.vertices])
middle, spread, _ = turning.ring(points, np.linalg.eigh(np.cov((points - points.mean(0)).T))[1][:, 0])
if spread[1] < 0: spread = -spread                             # ось смотрит на водителя
steer.data.transform(Matrix.Translation(-Vector(middle)))
print("[S15] steering for CarBuilder: center", [round(float(c), 4) for c in (-middle[0], middle[2], -middle[1])], "axis", [round(float(c), 4) for c in (-spread[0], spread[2], -spread[1])])

# Колесо: шина, диск, тормозной диск и мелкие надписи — разные материалы.
image = bpy.data.images.load(os.path.join(TEXTURES, "Wheel_diff.png"))
width, height = image.size
pixels = list(image.pixels)
tire, rim, disc = slot(wheel, "Tire"), slot(wheel, "Rim"), slot(wheel, "Disc")
uvs = wheel.uv_layers.active.data
count = defaultdict(int)
for face in wheel.polygons:
    u = sum(uvs[i].uv.x for i in face.loop_indices) / face.loop_total % 1
    v = sum(uvs[i].uv.y for i in face.loop_indices) / face.loop_total % 1
    radius = [Vector((0, wheel.vertices[i].co.y, wheel.vertices[i].co.z)).length for i in face.vertices]
    p = (int(v * height) * width + int(u * width)) * 4
    shade = sum(pixels[p:p + 3]) / 3
    spot = ((u - .42) ** 2 + (v - .5) ** 2) ** .5
    kind = tire if max(radius) > .234 and min(radius) > .205 and shade < .16 else disc if spot < .24 and max(radius) < .2 else rim if u > .9 and .5 < v < .75 else 0
    face.material_index = kind
    count[wheel.materials[kind].name] += 1
print("[S15] wheel", dict(count))
rubber = wheel.copy()
bm = bmesh.new(); bm.from_mesh(rubber)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != tire], context="FACES")
bm.to_mesh(rubber); bm.free()
print("[S15] wheel lean removed", round(turning.straighten([wheel, rubber], [rubber]), 2))
bpy.data.meshes.remove(rubber)
add("Wheel", wheel)

for title, sign_x, sign_y in (("Caliper Front Left", 1, -1), ("Caliper Front Right", -1, -1), ("Caliper Rear Left", 1, 1), ("Caliper Rear Right", -1, 1)):
    meshes = []
    for name, mesh, center in parts:
        if name in ("Pads", "Caliper", "CaliperBadge") and center.x * sign_x > 0 and center.y * sign_y > 0:
            mesh.transform(Matrix.Translation(-center)); meshes.append(mesh)
    join(title, meshes)

for item in scene.objects:
    print("[S15]", item.name, len(item.data.polygons), [round(c, 2) for c in item.dimensions], [m.name for m in item.data.materials])
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "S15.fbx"), use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF", bake_anim=False, path_mode="STRIP")
if "--view" in sys.argv:
    bpy.ops.wm.save_as_mainfile(filepath=sys.argv[sys.argv.index("--view") + 1])
