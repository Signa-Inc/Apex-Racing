# Отделка готовых машин после сборки деталей. Можно повторить на исходном FBX без GLB:
# blender -b --factory-startup --python car_details.py -- исходный.fbx результат.fbx
import bpy
import math
import sys
from collections import defaultdict
from pathlib import Path


def islands(mesh, material):
    """Связные части одного материала. Координаты в метрах: поперёк, вверх, вперёд."""
    slot = mesh.materials.find(material)
    if slot < 0:
        return
    parent = list(range(len(mesh.vertices)))

    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    faces = [f for f in mesh.polygons if f.material_index == slot]
    for face in faces:
        start = root(face.vertices[0])
        for i in face.vertices:
            parent[root(i)] = start
    parts = defaultdict(list)
    for face in faces:
        parts[root(face.vertices[0])].append(face)
    for part in parts.values():
        points = [mesh.vertices[i].co for i in {v for f in part for v in f.vertices}]
        x, y, z = zip(*points)
        yield part, (min(x), max(x), min(z), max(z), -max(y), -min(y))


def paint(mesh, faces, kind):
    slot = mesh.materials.find(kind)
    if slot < 0:
        slot = len(mesh.materials)
        mesh.materials.append(bpy.data.materials.get(kind) or bpy.data.materials.new(kind))
    for face in faces:
        face.material_index = slot


def grille(name, body):
    # Берём только широкие плоские вставки. Кромки, поперечины и эмблемы остаются на месте.
    for faces, (x, right, bottom, top, back, front) in islands(body, "Black"):
        width = right - x
        if name == "R35":
            take = back > 2.09 and .77 < width < .785 and .045 < top - bottom < .15
        elif name == "R34":
            take = back > 2.16 and .62 < width < .64 and .06 < top - bottom < .075
        else:
            take = back > 2.15 and .36 < width < .38 and .40 < top - bottom < .42
        if not take:
            continue
        paint(body, faces, "Grille1")
        uv = body.uv_layers.active.data
        for face in faces:
            for index in face.loop_indices:
                p = body.vertices[body.loops[index].vertex_index].co
                uv[index].uv = (p.x / .032, p.z / .032)
        print(name, "grille", len(faces), round(width, 3), round(top - bottom, 3))


def backing(item, panels):
    """Подложки входят в существующую деталь и движутся вместе с ней."""
    if not panels:
        return
    vertices, faces = [], []
    for panel in panels:
        faces.append(list(range(len(vertices), len(vertices) + len(panel))))
        vertices.extend((x, -front, height) for x, height, front in panel)
    mesh = bpy.data.meshes.new("Backing")
    mesh.from_pydata(vertices, [], faces)
    mesh.uv_layers.new(name="UV")
    paint(mesh, mesh.polygons, "Under")
    extra = bpy.data.objects.new("Backing", mesh)
    bpy.context.scene.collection.objects.link(extra)
    bpy.ops.object.select_all(action="DESELECT")
    item.select_set(True)
    extra.select_set(True)
    bpy.context.view_layer.objects.active = item
    bpy.ops.object.join()


def gt500_arches(body, panels):
    import bmesh

    # В Body исходного FBX остались неподвижные копии дисков и детали
    # подвески. Освобождаем нишу, сохраняя наружную кромку крыла.
    bm = bmesh.new()
    bm.from_mesh(body)
    dark = body.materials.find("Under")
    remove = []
    for face in bm.faces:
        x, y, h = face.calc_center_median()
        offset = abs(y) - 1.36
        if abs(x) < .2 or abs(offset) > .8 or h > .9:
            continue
        kind = body.materials[face.material_index].name
        radius = math.hypot(offset, h - .351)
        if kind == "Black" and abs(x) > .63 and radius < .30:
            remove.append(face)
        elif kind in ("Black", "Paint") and .38 < abs(x) < .79 and math.hypot(offset, max(0, h - .45)) < .39:
            remove.append(face)
        # Длинные грани пола и обивки заходят в нишу только одним углом.
        elif kind in ("Black", "Paint", "Leather") and abs(x) < .85 and any(
                .37 < abs(v.co.x) < .84 and math.hypot(abs(v.co.y) - 1.36, max(0, v.co.z - .46)) < .415
                for v in face.verts):
            face.material_index = dark
        elif kind == "Paint" and -.42 < offset < -.32 and y < 0 and abs(x) < .92 and .3 < h < .55:
            face.material_index = dark
        elif kind == "Paint" and radius < .44 and abs(face.normal.x) < .55:
            face.material_index = dark
    bmesh.ops.delete(bm, geom=remove, context="FACES")
    bm.to_mesh(body)
    bm.free()

    # Профиль охватывает весь ход ступицы. Радиус колеса с учётом
    # ширины при любом вывороте меньше 0.37 м, верх ступицы до 0.452 м.
    radius = .399
    arc = [(radius * math.cos(i * math.pi / 16), .46 + radius * math.sin(i * math.pi / 16))
           for i in range(16, -1, -1)]
    def profile(floor):
        return [(-radius, floor), *arc, (radius, floor)]

    for axle, sill in ((-1.36, .195), (1.36, .17)):
        for side in (-1, 1):
            inner = [(.39 * side, h, axle + d) for d, h in profile(.135)]
            outer = [(side * (.89 - .1 * max(0, h - .70)), h, axle + d) for d, h in profile(sill)]
            panels.append(inner[::side])
            for i in range(len(inner) - 1):
                panels.append([inner[i], outer[i], outer[i + 1], inner[i + 1]][::side])


def finish(name, made):
    body = made["Body"].data
    panels = []

    def screen(left, right, low, high, depth, rear=False):
        face = [(left, low, depth), (right, low, depth), (right, high, depth), (left, high, depth)]
        panels.append(face[::-1] if rear else face)

    if name in ("TurboS", "Supra"):
        # Внутренние стенки стоят за полным ходом колеса, включая поворот и развал.
        axle = 1.225 if name == "TurboS" else 1.275
        for center in (-axle, axle):
            for side in (-1, 1):
                x = .26 * side
                a, b = center - .49 * side, center + .49 * side
                panels.append([(x, .16, a), (x, .76, a), (x, .76, b), (x, .16, b)])
        # Подложка огибает бампер за боковыми жабрами.
        points = [(.0, 1.99), (.46, 1.99), (.82, 1.75)] if name == "TurboS" else [(.0, 2.06), (.50, 2.06), (.80, 1.82)]
        for side in (-1, 1):
            for (x, a), (y, b) in zip(points, points[1:]):
                low, high = (.185, .46) if name == "TurboS" else (.17, .50)
                face = [(x * side, low, a), (y * side, low, b), (y * side, high, b), (x * side, high, a)]
                panels.append(face[::side])
    if name in ("TurboS", "M5F90"):
        for side in (-1, 1):
            left, right, depth = (.25, .575, -2.13) if name == "TurboS" else (.395, .69, -2.43)
            screen(*sorted((left * side, right * side)), .245, .405, depth, True)

    if name in ("TurboS", "AE86"):
        glass = made["Windows"].data
        for faces, (x, right, bottom, top, back, front) in islands(glass, "GlassLight"):
            # У Turbo S светятся проектор и четыре модуля под общим прозрачным колпаком.
            # У AE86 отражатель смотрит внутрь. Свет даёт лицевая поверхность штатной линзы.
            if name == "TurboS":
                lens = .66 < bottom and top < .79 and 1.58 < back and 1.68 < front < 1.70 and right - x < .09
            else:
                lens = bottom > .62 and back > 1.91 and front > 1.955
            if lens:
                paint(glass, faces, "Light")
        if name == "AE86":
            screen(-.66, .66, .24, .60, 1.89)

    if name == "VAZ":
        wheel = made["Wheel"].data
        for faces, (_, _, low, high, _, _) in islands(wheel, "Rim"):
            if high - low > .47:
                paint(wheel, faces, "Tire")
        for faces, (x, right, low, high, back, front) in islands(body, "Chrome"):
            if .21 < right - x < .23 and .59 < low < .60 and 1.68 < back < 1.70 and front < 1.757:
                paint(body, faces, "Light")
        # Маленькие лампы в секциях поворотников к ближнему свету не относятся.
        for faces, (x, right, *_) in islands(body, "Light"):
            if abs(x + right) > 1.18:
                paint(body, faces, "Chrome")

    if name in ("R34", "R35", "Chiron"):
        grille(name, body)
        width, low, high, depth = {
            "R34": (.33, .56, .66, 2.15),
            "R35": (.42, .27, .69, 2.08), "Chiron": (.20, .21, .64, 2.14)
        }[name]
        screen(-width, width, low, high, depth)
    if name == "GT500":
        # Штатные вставки без сетки и альфа-теста. Сохраняем эмблему и рамку.
        inserts = []
        for faces, (x, right, bottom, top, back, _) in islands(body, "Black"):
            if back > 2.08 and .9 < right - x < 1.05 and .11 < top - bottom < .17:
                inserts.extend(faces)
        paint(body, inserts, "Under")
        screen(-.54, .54, .23, .72, 2.07)
        gt500_arches(body, panels)
        # Тёмная подложка за спицами вращается вместе с диском, глубже суппорта.
        ring = [(.104, .245 * math.cos(i * math.pi / 24), -.245 * math.sin(i * math.pi / 24)) for i in range(48)]
        backing(made["Wheel"], [ring])
    backing(made["Body"], panels)


if __name__ == "__main__":
    source, target = map(Path, sys.argv[sys.argv.index("--") + 1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(source), bake_space_transform=True)
    finish(source.stem, {obj.name: obj for obj in bpy.context.scene.objects})
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=str(target), use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF", bake_anim=False, path_mode="STRIP")

