# На скорости спицы сливаются в полупрозрачный круг. Здесь для каждого радиуса колеса считаем, какую долю круга
# занимают спицы и насколько далеко они выступают наружу. По этому CarBuilder строит смазанный диск.
# blender -b --factory-startup --python Tools/Blender/spin_profile.py -- Supra P1 ...
import bpy, json, math, os, sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Art", "Cars"))
for name in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, name, name + ".fbx"))
    wheel = bpy.data.objects["Wheel"]; mesh = wheel.data; mesh.transform(wheel.matrix_world)
    points = [v.co for v in mesh.vertices]
    radius = max(math.hypot(p.y, p.z) for p in points); outer = min(p.x for p in points)
    names = [m.name for m in mesh.materials]
    tree = BVHTree.FromPolygons(points, [tuple(p.vertices) for p in mesh.polygons])
    def kind(face):
        title = names[mesh.polygons[face].material_index]
        return "dark" if title.startswith("RimDark") else "rim" if title.startswith("Rim") else "tire" if title.startswith("Tire") else "disc" if title.startswith("Disc") else "other"
    rings, plain = [], not any(n.startswith("Rim") for n in names)
    for step in range(33):
        r = radius * 0.8 * step / 32
        hits = []
        for turn in range(180):
            a = (turn + .5) * math.pi / 90
            place, normal, face, _ = tree.ray_cast(Vector((outer - .1, math.cos(a) * r, math.sin(a) * r)), Vector((1, 0, 0)))
            if face is not None: hits.append((place.x, kind(face)))
        # У кого всё одним материалом, спицы узнаём по глубине.
        near = min((h[0] for h in hits), default=0)
        spokes = [h for h in hits if (h[0] < near + .045 if plain else h[1] in ("rim", "dark", "other"))]
        tire = sum(h[1] == "tire" for h in hits) > 90
        rings.append(dict(r=round(r, 4), x=round(sorted(h[0] for h in spokes)[len(spokes) // 4], 4) if spokes else round(near, 4), cover=0 if tire else round(len(spokes) / 180, 3),
                          dark=round(sum(h[1] == "dark" for h in spokes) / max(1, len(spokes)), 2)))
    json.dump(dict(rings=rings), open(os.path.join(ROOT, name, "spin.json"), "w"), indent=0)
    print("[SPIN]", name, " ".join(f"{q['cover']:.2f}" for q in rings))
