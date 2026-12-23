# Облегчает уличные модели Poly Haven: на улице их десятки, а в кадре они мелкие. Кладёт рядом <имя>_lite.fbx.
# blender -b --factory-startup --python Tools/Blender/thin_prop.py
import bpy, os, re, sys
folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Art", "Props")
# Имя: сколько треугольников оставить и какие части файла взять (в нём бывает по два варианта сразу).
PROPS = {"concrete_road_barrier": (900, r"LOD2$"), "fire_hydrant": (1800, r"^(?!.*aged)"), "metal_trash_can": (1100, r"^(?!.*(rust|lid))"),
         "painted_wooden_bench": (700, r""), "utility_box_01": (900, r""),
         "outdoor_table_chair_set_01": (2600, r""), "planter_box_01": (1500, r""), "planter_box_02": (1700, r""), "WetFloorSign_01": (228, r""), "trashbag": (700, r""),
         "standing_chalkboard_01": (700, r""), "wooden_crate_01": (900, r""), "wooden_picnic_table": (1500, r""), "Barrel_01": (700, r""), "barrel_03": (800, r""),
         "plastic_monobloc_chair_01": (900, r""), "CoffeeCart_01": (4500, r""), "utility_box_02": (1000, r""), "tree_stump_01": (1200, r""), "dead_tree_trunk": (1400, r"")}
if "--" in sys.argv: PROPS = {k: v for k, v in PROPS.items() if k in sys.argv[sys.argv.index("--") + 1:]}
for name, (target, wanted) in PROPS.items():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.abspath(os.path.join(folder, name, name + ".fbx")))
    for item in list(bpy.data.objects):
        if item.type == "MESH" and not re.search(wanted, item.name): bpy.data.objects.remove(item)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    total = sum(len(p.vertices) - 2 for o in meshes for p in o.data.polygons)
    for item in meshes:
        bpy.context.view_layer.objects.active = item
        change = item.modifiers.new("Thin", "DECIMATE"); change.ratio = min(1, target / total)
        bpy.ops.object.modifier_apply(modifier=change.name)
    print("[THIN]", name, len(meshes), total, "->", sum(len(p.vertices) - 2 for o in meshes for p in o.data.polygons), [round(x, 2) for x in meshes[0].dimensions])
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=os.path.abspath(os.path.join(folder, name, name + "_lite.fbx")), use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF", bake_anim=False, path_mode="STRIP")
