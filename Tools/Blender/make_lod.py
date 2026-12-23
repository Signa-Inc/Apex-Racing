# Упрощённая копия машины для дальнего плана: соперники вдали не должны грузить видеокарту.
# blender -b --factory-startup --python Tools/Blender/make_lod.py -- S15
import bpy, os, sys

name = sys.argv[sys.argv.index("--") + 1]
folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Art", "Cars", name)
RATIO = {"Body": 0.16, "Windows": 0.4, "Wing": 0.12, "Steering": 0.1, "Wheel": 0.12}
TARGET = {"Body": 16000, "Wheel": 1100}             # тяжёлые модели сводим к одному размеру

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.abspath(os.path.join(folder, name + ".fbx")))
for item in list(bpy.data.objects):
    if item.type != "MESH": continue
    if item.name.startswith("Caliper"):
        bpy.data.objects.remove(item); continue
    before = sum(len(p.vertices) - 2 for p in item.data.polygons)
    bpy.context.view_layer.objects.active = item
    change = item.modifiers.new("Decimate", "DECIMATE")
    change.ratio = min(1, TARGET[item.name] / before) if item.name in TARGET else RATIO.get(item.name, 0.15)
    bpy.ops.object.modifier_apply(modifier=change.name)
    after = sum(len(p.vertices) - 2 for p in item.data.polygons)
    print("[LOD]", item.name, before, "->", after)
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
bpy.ops.export_scene.fbx(filepath=os.path.abspath(os.path.join(folder, name + "_far.fbx")), use_selection=True, apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF", bake_anim=False, path_mode="STRIP")
