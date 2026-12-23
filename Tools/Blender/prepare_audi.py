# Модель Audi S1 раскрашена простыми цветами, без имён. Раздаём материалам имена по месту и цвету, чтобы convert_car.py понял, где что.
# blender -b --factory-startup -P Tools/Blender/prepare_audi.py [-- --view картинка]
import bpy, bmesh, math, os, sys
from collections import defaultdict, Counter
from mathutils import Vector
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "Tools", "Cars", "audi_s1_source.glb"))
parts = defaultdict(list)
for o in [o for o in bpy.context.scene.objects if o.type == "MESH"]:
    m = o.data.copy(); m.transform(o.matrix_world); parts[m.materials[0].name].append(m)
color = lambda n: tuple(round(float(x) * 255) for x in n.split("_")[:3])
tire = [n for n in parts if color(n) == (41, 40, 40)][0]
corner = defaultdict(list)
for m in parts[tire]:
    for v in m.vertices: corner[(v.co.x > 0, v.co.y > 0)].append(v.co.copy())
wheels = {}
for k, p in corner.items():
    lo = [min(c[i] for c in p) for i in range(3)]; hi = [max(c[i] for c in p) for i in range(3)]
    wheels[k] = (Vector([(a + b) / 2 for a, b in zip(lo, hi)]), (hi[2] - lo[2]) / 2, lo[0], hi[0])
base = (wheels[(True, True)][0].y + wheels[(False, True)][0].y - wheels[(True, False)][0].y - wheels[(False, False)][0].y) / 2
S = 2.204 / base
ground = min(w[0].z - w[1] for w in wheels.values()) * S
print("BASE", base, "S", S, {k: [round(x * S, 3) for x in w[0]] + [round(w[1] * S, 3), round((w[3] - w[2]) * S, 3)] for k, w in wheels.items()})

def lin(c): return tuple((x / 255 / 12.92 if x / 255 <= .04045 else ((x / 255 + .055) / 1.055) ** 2.4) for x in c)
def kind(c, wheel, lo, hi):
    """Чем станет кусок этого цвета в этом месте."""
    size = max(hi[i] - lo[i] for i in range(3))
    if wheel: return "Tyre" if c == (41, 40, 40) else "Rim"
    if c == (230, 230, 230): return "DecalWhite" if size < .3 and (lo[2] > 1.18 and hi[1] < 0 or size < .12) else "Paint"
    if c == (1, 15, 26): return "WindowDark"
    if c == (179, 174, 159): return "Lamp"
    if c == (255, 0, 0) and lo[1] > 1.7 and .4 < lo[2] < .9: return "Tail"
    if c in ((23, 22, 22), (0, 0, 0), (77, 77, 77)): return "Coal"
    return {(159, 24, 20): "DecalRed", (112, 8, 6): "DecalMaroon", (155, 115, 27): "DecalGold", (229, 180, 2): "Yellow", (255, 0, 0): "DecalBright", (224, 56, 39): "DecalOrange",
            (178, 168, 169): "DecalGrey", (16, 68, 125): "DecalBlue"}.get(c, "Metal")
COLORS = dict(Paint=(230,230,230), DecalWhite=(235,235,235), WindowDark=(6,9,12), Lamp=(215,205,170), Tail=(200,8,6), Coal=(14,14,14), DecalRed=(170,20,16), DecalMaroon=(112,8,6), DecalGold=(170,125,30),
              Yellow=(236,178,8), DecalBright=(215,10,10), DecalOrange=(214,44,28), DecalGrey=(178,168,155), DecalBlue=(16,68,125), Metal=(150,150,150), Tyre=(20,20,20), Rim=(230,230,230))
move = lambda v: Vector((v.x * S, v.y * S, v.z * S - ground))
made = defaultdict(list)
for name, meshes in parts.items():
    for m in meshes:
        bm = bmesh.new(); bm.from_mesh(m); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-7)
        seen = set(); jobs = defaultdict(list)
        for v0 in list(bm.verts):
            if v0 in seen: continue
            stack = [v0]; seen.add(v0); vs = []
            while stack:
                v = stack.pop(); vs.append(v)
                for e in v.link_edges:
                    w = e.other_vert(v)
                    if w not in seen: seen.add(w); stack.append(w)
            fs = {f for v in vs for f in v.link_faces}
            if not fs: continue
            wheel = any(max(math.hypot(v.co.y - w[0].y, v.co.z - w[0].z) for v in vs) < w[1] * 1.02 and min(abs(v.co.x) for v in vs) > .5 / S for w in wheels.values())
            points = [move(v.co) for v in vs]
            lo = [min(p[i] for p in points) for i in range(3)]; hi = [max(p[i] for p in points) for i in range(3)]
            jobs[id(fs)] = (fs, kind(color(name), wheel, lo, hi), wheel, max(hi[i] - lo[i] for i in range(3)))
        for fs, k, wheel, size in jobs.values():
            index = {}; verts = []; faces = []
            for f in fs:
                row = []
                for v in f.verts:
                    if v not in index: index[v] = len(verts); verts.append(move(v.co))
                    row.append(index[v])
                faces.append(row)
            me = bpy.data.meshes.new("p"); me.from_pydata(verts, [], faces)
            n = sum(len(f) - 2 for f in faces)
            b2 = bmesh.new(); b2.from_mesh(me)
            if n > 60: bmesh.ops.dissolve_limit(b2, angle_limit=math.radians(1.2 if not wheel else 3), verts=b2.verts, edges=b2.edges)
            bmesh.ops.triangulate(b2, faces=b2.faces); b2.to_mesh(me); b2.free()
            made[(k, wheel)].append((me, size))
        bm.free()
for o in list(bpy.context.scene.objects): bpy.data.objects.remove(o)
total = 0
for (k, wheel), items in made.items():
    mat = bpy.data.materials.new(k); mat.use_nodes = True
    node = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); node.inputs["Base Color"].default_value = (*lin(COLORS[k]), 1); node.inputs["Metallic"].default_value = 0
    keep = []
    for me, size in items:
        n = len(me.polygons); limit = 2600 if wheel else 110 if size < .04 else 240 if size < .1 else 420 if size < .25 else 900 if size < .5 else 3500
        me.materials.clear(); me.materials.append(mat)
        o = bpy.data.objects.new(k, me); bpy.context.scene.collection.objects.link(o)
        if n > limit:
            mod = o.modifiers.new("d", "DECIMATE"); mod.ratio = limit / n
            bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="d")
        keep.append(o); total += len(o.data.polygons)
    bpy.ops.object.select_all(action="DESELECT")
    for o in keep: o.select_set(True)
    bpy.context.view_layer.objects.active = keep[0]
    if len(keep) > 1: bpy.ops.object.join()
    print("MADE", k, wheel, len(bpy.context.view_layer.objects.active.data.polygons))
print("TOTAL", total)
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.gltf(filepath=os.path.join(ROOT, "Tools", "Cars", "audi_s1.glb"), use_selection=True)
