# Раскладывает скачанную модель на части, удобные игре: кузов, стёкла, крыло, руль, колесо, суппорты.
# Рядом пишет car.json: размеры колёс и описание материалов, по нему CarBuilder собирает материалы Unity.
# blender -b --factory-startup --python Tools/Blender/convert_car.py -- R34 [--view файл.blend]
import bpy, bmesh, json, math, os, re, sys
from collections import defaultdict
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import turning
import car_details

# kinds: какой материал чем станет, первое совпадение главнее. Остальное описывается цветом и картинкой.
# tire: материал шины, по нему находятся центры колёс. drop: моторы и всё, что под капотом.
CARS = {
    "R34": dict(file="nissan_r34.glb", wheelbase=2.665, tire=r"Wheel1A.*\.003$", wheel=r"Wheel1A|^material$|riminside|brack", caliper=r"Callip|cal_m",
        drop=r"EngineA", seat_side=-1, steering=None, steering_box=((-.56, -.38, .68), (-.17, -.2, 1.03)),
        kinds=[(r"Paint_Material1", "Paint"), (r"Window_Material1$", "Glass"), (r"Window_Material1\.001", "Glass"), (r"red_glass", "GlassRed"),
               (r"ambar_glass", "GlassOrange"), (r"LightA_Material1\.001|lightpao", "Light"), (r"LightA_", "LIGHTS"), (r"CalliperGloss", "Caliper"), (r"cal_m|CalliperBadge", "Black"),
               (r"\.003$|\.005$", "Tire"), (r"\.012$|brack", "Disc"), (r"riminside|\.004$|\.007$|\.002$", "RimDark"), (r"Wheel1A|^material$", "Rim"),
               (r"Base_|Grille1A|TillingA|InteriorA_Material1\.001|seat", "Black")]),
    "Supra": dict(file="toyota_supra.glb", wheelbase=2.55, tire=r"^Scene_-_Root", wheel=r"^Scene_-_Root|^\.002|chargespeed|1disk|tormoz1", caliper=r"tormoz2|\.023|glossBlack\.001",
        drop=r"coupe_engine|backface\.001|pipe_clamp|interior\.002|rubber\.002|seats\.002|boot\.002|dials\.002|mats\.002|mirror\.002|taillight\.001|RRpbrGloss", seat_side=1,
        steering=r"esta80_steer", wing=r"esta80_wing",
        kinds=[(r"^esta80$", "Paint"), (r"esta80_glass$", "Glass"), (r"glass_clear", "GlassLight"), (r"glass_dark", "Black"), (r"running\.002|esta80_brake|chmsl|reverse", "Taillight"),
               (r"^material$|esta80_running$|light2|\.025", "Light"), (r"blinker", "GlassOrange"), (r"^Scene", "Tire"), (r"chargespeed", "RimDark"), (r"^\.002", "Rim"), (r"1disk", "RimDark"),
               (r"tormoz1", "Disc"), (r"tormoz2|\.023", "Caliper"), (r"\.027|\.026", "Chrome"), (r"MatteBlack|black2|plastic|rubber|headlight_matte|glossBlack|coupe|backface|taillight|mesh|nobumper|RRpbrChrome", "Black"),
               (r"mirror", "Mirror"), (r"chrome", "Chrome"), (r"leather|boot|seats", "Leather")]),
    "M5E34": dict(file="bmw_m5_e34.glb", wheelbase=2.761, tire=r"^TIRE", wheel=r"^TIRE|RIM_|ext_rim|DiscoFreni|WHEELS_STYLE", caliper=r"PinzaFreni",
        no_wing=True, solid=True,
        drop=r"Matte__(?!FFFF0000)|UNDERHOOD|undercarriage__spec|grey_plast|INTE_GLASS|DEFROST|Matte__FF9", seat_side=1, steering=r"gmt\.05[0-9]_(intplastic|emblem22|Material)|Material #0",
        kinds=[(r"E34_CAR_PAINT", "Paint"), (r"WCWINDOW", "Glass"), (r"GLASS_OFF|sidelight|newheadlights", "LIGHTGLASS"), (r"FARI_ZAD_T1\.001|zadLights", "TAILTEX"),
               (r"123__spec|Matte__FFFF0000", "Taillight"), (r"FARI_ZAD_T1$", "Light"), (r"^TIRE", "Tire"), (r"DiscoFreni", "Disc"), (r"PinzaFreni", "Caliper"), (r"WHEELS_STYLE", "RimDark"), (r"RIM_CHROME|ext_rim_metal", "Rim"),
               (r"MIRRORS", "Mirror"), (r"M5_CHROME|EXHAUSTCHROME|METALIC", "Chrome"), (r"INT_SEAT|INT_DOOR|INT_DASH", "Leather"),
               (r"BLACK|trimblack|rubber|FRAME|plastic|Material_|cloth|solid|misc|metal$|badge$|CARPET|stitch|shift|emissive|needle|digital|boord|bump|chrome$|TRANSL|LicensePlateFrame|headliner", "Black"),
               (r"GUBA", "Grey")]),
    "P911": dict(file="porsche_911.glb", wheelbase=2.45, tire=r"^rubber", wheel=r"^rubber|^silver|^plastic", caliper=r"Material\.001", rear_wheel=True,
        drop=r"^coat|^Material$", drop_objects=r"Plane\.00[23]_0|Plane\.004", seat_side=1, steering=None, thin=0.5,
        kinds=[(r"^paint", "Paint"), (r"^window", "Glass"), (r"^glass", "GlassLight"), (r"^lights", "Light"), (r"tex_shiny", "TAILTEX"), (r"^rubber", "Tire"), (r"Material\.001", "Caliper"),
               (r"^silver", "Rim"), (r"plastic|full_black", "Black")]),
    # Гиперкары. turn — на сколько градусов повернуть, чтобы нос смотрел в -Y.
    "Chiron": dict(file="bugatti_chiron.glb", wheelbase=2.711, turn=-90, tire=r"^Tire", wheel=r"^Tire|^Rims|Brake_rotor", caliper=r"^Caliper", no_wing=True, drop=r"Interior-light|Buttons|Turning_lights", seat_side=1, steering=None, steering_box=((.17, -.74, .54), (.6, -.56, .92)),
        kinds=[(r"^Body", "Paint"), (r"Darker_Parts", "Black"), (r"^Glass|Windshield", "Glass"), (r"Headlight_glass", "GlassLight"), (r"Tail-light-glass", "GlassRed"), (r"Headlights-light|Headlights-Lights|Headlight-1", "Light"),
               (r"Brake-lights|Tail-light-LIGHT|Tail-light-insides|Reverse", "Taillight"), (r"^Tire", "Tire"), (r"^Rims", "Rim"), (r"Brake_rotor", "Disc"), (r"^Caliper", "Caliper"), (r"Silver|Steel|exhaust|Logo", "Chrome"),
               (r"^Mirror", "Mirror"), (r"seats|Interior_1$|Interior_3", "Leather"), (r"Carbon|Plastic|Headlights|Vents|Tail-light_holder|Interior|Speedo", "Black")]),
    "LaFerrari": dict(file="ferrari_laferrari.glb", wheelbase=2.65, tire=r"Wheel1A", wheel=r"Wheel1A|^RIMM", caliper=r"CLAIP|CalliperGloss", no_wing=True, drop=r"Details_Engine", seat_side=1, steering=None, steering_box=((.14, -.66, .53), (.51, -.45, .86)),
        kinds=[(r"Carpaint_Red", "Paint"), (r"MAT_Glass", "Glass"), (r"MAT_Light", "LIGHTS"), (r"Wheel1A", "TEX"), (r"^RIMM", "Rim"), (r"CLAIP|Calliper", "Caliper"), (r"Carbon|Paint_Black|Grid|Chassis", "Black"), (r"Details_INT", "Leather")]),
    "Revuelto": dict(file="lamborghini_revuelto.glb", wheelbase=2.779, tire=r"^Tire", wheel=r"^Tire|^material$|Brake_rotor", caliper=r"^Caliper", no_wing=True, drop=r"Turning_light|Start_button|Taillight_rear", seat_side=1, steering=None, steering_box=((.25, -.7, .57), (.6, -.54, .875)),
        kinds=[(r"^Body", "Paint"), (r"^Windows", "Glass"), (r"Headlight_glass", "GlassLight"), (r"Taillight_glass", "GlassRed"), (r"Headlight_li|^Light$|^Sphere", "Light"), (r"Tail_light", "Taillight"), (r"^Tire", "Tire"),
               (r"^material$", "Rim"), (r"Brake_rotor", "Disc"), (r"^Caliper", "Caliper"), (r"Exhaust|Metal|Logo", "Chrome"), (r"mirror", "Mirror"), (r"Interior_color", "Leather"),
               (r"Plastic|Carbon|Interior|Steering|Headlight|Engine|Vents|Cluster", "Black")]),
    "Gemera": dict(file="koenigsegg_gemera.glb", wheelbase=3.0, turn=180, tire=r"^Tires", wheel=r"^Tires|^disk|^Carbon", caliper=r"^Yellow", no_wing=True, drop=r"transparent_logo|^Engine_Lines", seat_side=1, steering=None, steering_box=((.225, -.82, .61), (.55, -.65, .88)),
        kinds=[(r"^Main_Body", "Paint"), (r"^Windows", "Glass"), (r"^Tires", "Tire"), (r"^disk_circles", "Chrome"), (r"^disk", "Disc"), (r"Yellow", "Leather"), (r"Koenigsegg_Logo|Exhaust|engine_Metals|light_metal", "Chrome"),
               (r"^Material$", "Light"), (r"Material\.001", "GlassLight"), (r"Material\.002", "Taillight"), (r"Carbon|Black|Engine|engine|Back|Vents|light_Plastic|Material", "Black")]),
    "P1": dict(file="mclaren_p1.glb", wheelbase=2.67, tire=r"^Tyre", wheel=r"^Tyre|^material$|Brake_Disk", caliper=r"Brake_Caliper", no_wing=True, thin=0.45,
        drop=r"INT_Cuciture|INT_Decals|Speakers|IN_Cinture|INT_Carpet|INT_METAL", drop_objects=r"polymsh_extracted.*Windows", seat_side=1, steering=None, steering_box=((.13, -.7, .53), (.505, -.49, .89)),
        kinds=[(r"^Carpaint$", "Paint"), (r"^Windows", "Glass"), (r"Clear_Glass", "GlassLight"), (r"^Headlights", "Light"), (r"^Taillights", "Taillight"), (r"^Tyre", "Tire"), (r"^material$", "Rim"), (r"Brake_Disk", "Disc"),
               (r"Brake_Caliper", "Caliper"), (r"^Chrome", "Chrome"), (r"^Mirror", "Mirror"), (r"INT_Skin|INT_Velvet", "Leather"), (r"INT|[Cc]arbon|Black|Plastics|Mechanicals|Details|Grid", "Black")]),
    "Zonda": dict(file="pagani_zonda.glb", wheelbase=2.73, tire=r"Wheel1A", wheel=r"Wheel1A", caliper=r"CalliperBadge", no_wing=True, thin=0.6, drop=r"emiss", drop_box=((.45, -.65, .76), (.92, .1, 1.02)), seat_side=1, steering=None, steering_box=((.1, -.74, .51), (.47, -.57, .83)),
        kinds=[(r"LightA_", "LIGHTS"), (r"Grille", "Black"), (r"red_Interior", "Leather"), (r"Carbon1M", "Paint"), (r"Material00[456]", "Glass"), (r"Material001|Material002", "Chrome"), (r"Material003", "Black")]),
    # Раллийная легенда. Детали в исходной модели заранее названы. finishes — краски ливреи: цвет, гладкость, металл.
    "S1": dict(file="audi_s1.glb", wheelbase=2.204, tire=r"^Tyre", wheel=r"^Tyre|^Rim", caliper=r"^$", no_wing=True, drop=r"^$", seat_side=1, steering=None,
        kinds=[(r"^Paint", "Paint"), (r"^Tyre", "Tire"), (r"^Rim", "Rim"), (r"^Lamp", "Light"), (r"^Tail", "Taillight"), (r"^Coal", "Coal"), (r"^WindowDark", "WindowDark"), (r"^Metal", "Metal"), (r"^Yellow", "Yellow"),
               *[(f"^Decal{n}", f"Decal{n}") for n in ("White", "Red", "Maroon", "Gold", "Bright", "Orange", "Grey", "Blue")]],
        finishes=dict(Coal=((18, 18, 19), .45, 0), WindowDark=((9, 13, 17), .95, 0), Metal=((150, 150, 152), .6, .6), Yellow=((238, 176, 12), .75, 0), DecalWhite=((235, 235, 235), .7, 0), DecalRed=((184, 22, 16), .7, 0),
                      DecalMaroon=((120, 10, 8), .7, 0), DecalGold=((176, 130, 34), .7, 0), DecalBright=((214, 14, 12), .7, 0), DecalOrange=((222, 52, 30), .75, 0), DecalGrey=((186, 174, 158), .75, 0), DecalBlue=((18, 72, 132), .7, 0))),
    # Шестой круг: восемь машин. plain — краска одним цветом, без картинки модели: цвет выбирает игрок.
    "M5F90": dict(file="bmw_m5_f90.glb", wheelbase=2.982, turn=-90, plain=True, thin=0.62, tire=r"^EXT_Tyre", wheel=r"^EXT_Tyre|^M_Rim_Main|^Rim_Blurred_0|^Brake_Disk", caliper=r"^Brake_Caliper", no_wing=True,
        drop=r"Merged_materials|^ENGINE|^M_Engine|undercarriage|steel_embossed|^sticker|badgeext|frontbadhget|reargfs|INT_Decals", seat_side=1, steering=None, steering_box=((.15, -.52, .7), (.603, -.12, 1.12)),
        kinds=[(r"^Carpaint", "Paint"), (r"EXt_GLASS", "Glass"), (r"^redg", "GlassRed"), (r"rearligh|reartail|rearred", "Taillight"), (r"LightEmissive", "Light"), (r"blinkerfront", "GlassOrange"), (r"^EXT_Tyre", "Tire"), (r"^M_Rim_Main|Rim_Blurred_0", "Rim"),
               (r"Brake_Disk", "Disc"), (r"Brake_Caliper", "Caliper"), (r"mirror_001", "Mirror"), (r"bmwlogo|logo_bmw|material_55|0rewrew|hpdisplay|2__Default$|actext|speakers", "TEX"), (r"LEATHER|int_seat|Rim_Blurred$", "Leather"),
               (r"CHROMEY|INT_ALC|INT_CHRO|INT_metal|chrome|paiqi|CHROME", "Chrome"), (r".", "Black")]),
    "R35": dict(file="nissan_r35.glb", wheelbase=2.78, plain=True, tire=r"^tire$", wheel=r"^tire$|^material$|^disk$", caliper=r"^calipers$", no_wing=True, drop=r"^plate$", seat_side=1, steering=None, steering_box=((.17, -.46, .72), (.57, -.12, 1.09)),
        kinds=[(r"^CarPaint", "Paint"), (r"^window", "Glass"), (r"^light_glass", "GlassLight"), (r"^red_glass", "GlassRed"), (r"^tire", "Tire"), (r"^material$", "Rim"), (r"^disk", "Disc"), (r"^calipers", "Caliper"), (r"^mirrors", "Mirror"),
               (r"^phong5", "LIGHTS"), (r"^chrome", "Chrome"), (r"^badges|^internal|^metal", "TEX"), (r".", "Black")]),
    "F40": dict(file="ferrari_f40.glb", wheelbase=2.45, plain=True, tire=r"Wheel1A", wheel=r"Wheel1A", caliper=r"CalliperGloss", no_wing=True, drop=r"ManufacturerPlate", seat_side=1, steering=None, steering_box=((.13, -.6, .54), (.51, -.36, .88)),
        kinds=[(r"Paint_", "Paint"), (r"Window_", "Glass"), (r"red_glass", "GlassRed"), (r"orange_glass", "GlassOrange"), (r"LightA_", "LIGHTS"), (r"CalliperGloss", "Caliper"), (r"Grille|Kevlar|Carbon|Base_", "Black"), (r"InteriorTilling", "Leather")]),
    "GT3": dict(file="porsche_gt3.glb", wheelbase=2.457, plain=True, thin=0.6, tire=r"Wheel1A", wheel=r"Wheel1A", caliper=r"CalliperA", no_wing=True, drop=r"ManufacturerPlate|Grille4A", seat_side=1, steering=None, steering_box=((.14, -.37, .58), (.55, -.14, .97)),
        kinds=[(r"Paint_Material\.001", "Paint"), (r"Paint_Material$", "GlassLight"), (r"Window_", "Glass"), (r"RED_GLASS", "GlassRed"), (r"LightA_", "LIGHTS"), (r"CalliperA", "Caliper"), (r"Grille|Carbon|Base_", "Black"), (r"InteriorTilling", "Leather")]),
    "AE86": dict(file="toyota_ae86.glb", wheelbase=2.4, plain=True, thin=0.8, tire=r"^TireMaterial", wheel=r"^TireMaterial|^RimMaterial|Brake_Disc", caliper=r"BrakeCaliper", no_wing=True, drop=r"^Shadow|LicensePlate", seat_side=-1, steering=r"^SteeringWheel",
        kinds=[(r"^Primary", "Paint"), (r"^Secondary|^Trim1|TailightFrame", "Black"), (r"^Windows", "Glass"), (r"^TireMaterial", "Tire"), (r"^RimMaterial", "Rim"), (r"Brake_Disc", "Disc"), (r"BrakeCaliper", "Caliper"), (r"^Mirror", "Mirror"), (r"^Trueno", "Chrome"), (r"^Reflector", "LIGHTS"), (r"^LampCovers", "LAMPTEX"), (r"Seatbelt", "Black")]),
    "GT500": dict(file="ford_gt500.glb", wheelbase=2.72, plain=True, thin=0.4, tire=r"^tire", wheel=r"^tire|^lambert1", caliper=r"^brake", no_wing=True, drop=r"^white_gloss", drop_objects=r"GT500\.(Diff|Steeringbox|Engine|Susp)", seat_side=1, steering=r"^GT500\.Steer_",
        kinds=[(r"^carpaint", "Paint"), (r"tinted_glass", "Glass"), (r"^rearlight", "Taillight"), (r"^light", "Light"), (r"^orange", "GlassOrange"), (r"^tire", "Tire"), (r"^lambert1", "RimDark"), (r"^brake", "Caliper"), (r"^mirror", "Mirror"), (r"leather|seat", "Leather"), (r".", "Black")]),
    "VAZ": dict(file="vaz_2107.glb", wheelbase=2.424, turn=-90, tire=r"^KAMA", wheel=r"^KAMA|^Disc|^Lock$", caliper=r"^Brakes", no_wing=True, drop=r"^$", seat_side=1, steering=r"^Object_36$",
        kinds=[(r"^Body$", "Paint"), (r"^Glass$", "Glass"), (r"^F_Glass", "GlassLight"), (r"Rear_Glass", "TAILTEX"), (r"F_Turn|Rep_Signal", "GlassOrange"), (r"F_Lights", "Light"), (r"Rear_Ligts", "Taillight"), (r"KAMA_2", "Rim"), (r"^KAMA", "Tire"), (r"^Disc", "Rim"), (r"^Lock$|Brakes", "Disc"),
               (r"Glass_2", "Mirror"), (r"Reflector|Grill|Bumper_1", "Chrome"), (r"Black_Mat|Bottom|Plastic|Bumper_2|Mirror|Body2", "Black")]),
    "RX7": dict(file="mazda_rx7.glb", wheelbase=2.425, plain=True, thin=0.6, tire=r"Wheel1A", wheel=r"Wheel1A", caliper=r"Calliper", no_wing=True, drop=r"ManufacturerPlate|EngineA|swatch", seat_side=-1, steering=None, steering_box=((-.6, -.25, .56), (-.18, -.04, .93)),
        kinds=[(r"Paint_", "Paint"), (r"WindowA_|dark_glass", "Glass"), (r"light_glass", "GlassLight"), (r"red_glass", "GlassRed"), (r"orange_glass", "GlassOrange"), (r"LightA_", "LIGHTS"), (r"Calliper", "Caliper"), (r"glass_surr|Grille|Carbon|Base_|TexturedA", "Black")]),
    "TurboS": dict(file="porsche_turbo_s.glb", wheelbase=2.45, turn=-90, tire=r"^tires$", wheel=r"^tires$|^rim_|^Discs$", caliper=r"^brakes$", no_wing=True, solid=True, seat_side=1, steering=None,
        # Дверь водителя у модели распахнута: вместо неё ставим отражение закрытой.
        drop_objects=r"door_2|body_all_Ext_3|^mirror_cover", low_only=(r"^monitors_seconds", .9), mirror=r"door_1", drop=r"^LOGO1$|^invisible_all|^windows_dots", steering_box=((.13, -.285, .57), (.57, -.08, .99)),
        slim=[(r"^bl_pl_M_int|^rug|^belts", 0.3), (r"^pl_leather|^leather|^chrom_int|^black_metal|^reisin|^upholstery", 0.4), (r"^bl_pl_M_ext|^bl_pl__GL|^Discs|^brakes|^rim_", 0.55)],
        kinds=[(r"^body_main", "Paint"), (r"^windows$", "Glass"), (r"^lights$|^headlights_pattern", "GlassLight"), (r"^red_light", "Taillight"), (r"^reflectors", "LIGHTS"), (r"^tires", "Tire"), (r"^rim_black", "RimDark"), (r"^rim_chrome", "Rim"),
               (r"^Discs", "Disc"), (r"^brakes", "Caliper"), (r"^Mirror", "Mirror"), (r"^chrom_int|^pipes", "Chrome"), (r"^leather|^pl_leather", "Leather"), (r"^number_plate", "TEX"), (r".", "Black")]),
    # Машины городского потока: за руль не сесть, поэтому салон не нужен.
    "G63": dict(file="mercedes_g63.glb", wheelbase=2.89, tire=r"Wheel1A", wheel=r"Wheel1A|Tire_Hub|Tire_Disk", caliper=r"Tire_Brake", no_wing=True, drop=r"Details_INT", seat_side=1, steering=None,
        kinds=[(r"CarPaint", "Paint"), (r"Glass1", "Glass"), (r"Lights1", "LIGHTS"), (r"Tire_Hub", "Rim"), (r"Tire_Disk", "Disc"), (r"Wheel1A", "Tire"), (r"Tire_Brake", "Caliper"), (r"Carbon|Details_MAT|Grid", "Black")]),
    "M2": dict(file="bmw_m2.glb", wheelbase=2.747, tire=r"Wheel1A", wheel=r"Wheel1A", caliper=r"Callipers", no_wing=True, drop=r"Interior|Engine|LightEmissive|CalliperBadg", seat_side=1, steering=None,
        kinds=[(r"Paint_", "Paint"), (r"Window_", "Glass"), (r"red_glass", "GlassRed"), (r"LightA_", "LIGHTS"), (r"Callipers", "Caliper"), (r"Grille|Carbon", "Black")]),
}
name = sys.argv[sys.argv.index("--") + 1]
CAR = CARS[name]
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(os.environ.get("APEX_CARS") or os.path.join(ROOT, "Assets", "Art", "Cars"), name)
os.makedirs(os.path.join(OUT, "Textures"), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "Tools", "Cars", CAR["file"]))
scene = bpy.context.scene

def match(pattern, text): return pattern is not None and re.search(pattern, text) is not None

# --- Материалы ---
def base(material, slot):
    node = next((n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    return node.inputs[slot] if node else None

def picture(socket, depth=0):
    if socket is None or not socket.is_linked or depth > 4: return None
    node = socket.links[0].from_node
    if node.type == "TEX_IMAGE": return node.image
    for item in node.inputs:
        found = picture(item, depth + 1)
        if found: return found
    return None

def average(image):
    data = list(image.pixels[:4 * 4096]); count = max(1, len(data) // 4)
    return [sum(data[i::4]) / count for i in range(3)]

descriptions, renamed = {}, {}
def describe(material):
    """Возвращает короткое имя материала и запоминает, как его собрать в Unity."""
    if material.name in renamed: return renamed[material.name]
    kind = next((k for pattern, k in CAR["kinds"] if match(pattern, material.name)), None)
    if kind == "TEX": kind = None                                # нужен рисунок самой модели
    color_socket = base(material, "Base Color")
    image = picture(color_socket)
    if kind == "Paint" and CAR.get("plain"): image = None
    color = list(color_socket.default_value[:3]) if color_socket else [.5, .5, .5]
    metal = base(material, "Metallic"); metal = 0 if metal is None or metal.is_linked else metal.default_value
    if kind in CAR.get("finishes", {}):
        shade, smooth, metallic = CAR["finishes"][kind]
        descriptions[kind] = dict(name=kind, color=[c / 255 / .8 for c in shade], metallic=metallic, smoothness=smooth, texture="", cut=False)
    elif kind is None and (image is None or image.size[0] <= 128):  # без рисунка: похожие цвета сливаются в один материал
        if image is not None: color = average(image)
        color = [round(c * 8) / 8 for c in color]
        kind = "Flat" + "".join(str(int(c * 8)) for c in color)
        descriptions.setdefault(kind, dict(name=kind, color=color, metallic=0.0, smoothness=0.35, texture="", cut=False))
    elif kind is None or kind in ("TAILTEX", "LAMPTEX", "LIGHTGLASS") or kind == "Paint" and image is not None:
        short = kind or "Tex" + re.sub(r"\W", "", material.name.replace("rNissan_SkylineGTRR34F2_1999", "").replace("_Material1", ""))[-24:]
        file = ""
        if image is not None:
            file = short + "_diff"
            image.filepath_raw = os.path.join(OUT, "Textures", file + ".png"); image.file_format = "PNG"; image.save()
        alpha = base(material, "Alpha")
        descriptions[short] = dict(name=short, color=[1, 1, 1], metallic=0.0, smoothness=0.6 if kind else 0.4, texture=file,
                                   cut=bool(alpha and alpha.is_linked) and not CAR.get("solid"))
        kind = short
    renamed[material.name] = kind
    return kind

# --- Сетки: всё в мировых координатах, по кускам одного материала ---
pieces = []      # (объект, материал, сетка)
for item in [o for o in scene.objects if o.type == "MESH"]:
    if match(CAR.get("drop_objects"), item.name): continue
    mesh = item.data.copy(); mesh.transform(item.matrix_world)
    if item.matrix_world.determinant() < 0: mesh.flip_normals()
    names = [m.name if m else "" for m in mesh.materials] or [""]
    for index, material in enumerate(names):
        if match(CAR["drop"], material) or not material: continue
        part = mesh if len(names) == 1 else mesh.copy()
        if len(names) > 1:
            bm = bmesh.new(); bm.from_mesh(part)
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != index], context="FACES")
            bm.to_mesh(part); bm.free()
        if len(part.polygons): pieces.append((item.name, bpy.data.materials[material], part))

for item, material, mesh in pieces:                            # у модели одним куском идут экраны и стекло на зеркале: стекло убираем
    if not match(CAR.get("low_only", ("",))[0] or None, item): continue
    bm = bmesh.new(); bm.from_mesh(mesh)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > CAR["low_only"][1]], context="FACES")
    bm.to_mesh(mesh); bm.free()
for item, material, mesh in list(pieces):                      # отражённая копия через середину машины
    if not match(CAR.get("mirror"), item): continue
    twin = mesh.copy(); twin.transform(Matrix.Scale(-1, 4, (0, 1, 0))); twin.flip_normals()
    pieces.append((item, material, twin))
for index, (item, material, mesh) in enumerate(pieces):        # салон и мелочи облегчаем отдельно, кузов остаётся целым
    ratio = next((r for pattern, r in CAR.get("slim", []) if match(pattern, material.name)), None)
    if ratio is None: continue
    thing = bpy.data.objects.new("slim", mesh); scene.collection.objects.link(thing)
    thing.modifiers.new("Thin", "DECIMATE").ratio = ratio
    pieces[index] = (item, material, bpy.data.meshes.new_from_object(thing.evaluated_get(bpy.context.evaluated_depsgraph_get())))
    bpy.data.objects.remove(thing)

if CAR.get("turn"):
    around = Matrix.Rotation(math.radians(CAR["turn"]), 4, "Z")
    for _, _, mesh in pieces: mesh.transform(around)

# --- Колёса: центры, радиус и масштаб по шинам ---
corner_points = defaultdict(list)
everything = [v.co.y for _, _, m in pieces for v in m.vertices]
middle = (min(everything) + max(everything)) / 2
everything = [v.co.y for _, _, m in pieces for v in m.vertices]; middle = (min(everything) + max(everything)) / 2
for _, material, mesh in pieces:
    if match(CAR["tire"], material.name):
        for v in mesh.vertices: corner_points[(1 if v.co.x > 0 else -1, 1 if v.co.y > middle else -1)].append(v.co)
def box(points): return Vector(map(min, zip(*points))), Vector(map(max, zip(*points)))
corners = {}
for key, points in corner_points.items():
    low, high = box(points); corners[key] = ((low + high) / 2, (high.z - low.z) / 2, high.x - low.x)
front_y = (corners[(1, -1)][0].y + corners[(-1, -1)][0].y) / 2; rear_y = (corners[(1, 1)][0].y + corners[(-1, 1)][0].y) / 2
scale = CAR["wheelbase"] / (rear_y - front_y)
ground = min(c[0].z - c[1] for c in corners.values())
center_x = sum(c[0].x for c in corners.values()) / 4
place = Matrix.Scale(scale, 4) @ Matrix.Translation((-center_x, -(front_y + rear_y) / 2, -ground))
for _, _, mesh in pieces: mesh.transform(place)
corners = {k: (place @ c, r * scale, w * scale) for k, (c, r, w) in corners.items()}
print(f"[{name}] scale", round(scale, 4), {k: ([round(x, 3) for x in c], round(r, 3), round(w, 3)) for k, (c, r, w) in corners.items()})

def split(mesh, choose):
    """Грани, для которых choose(центр) вернул True, уходят в новую сетку."""
    marks = [choose(f.center) for f in mesh.polygons]
    if not any(marks): return None
    if all(marks): 
        other = mesh.copy(); mesh.clear_geometry(); return other
    other = mesh.copy()
    for target, keep in ((mesh, False), (other, True)):
        bm = bmesh.new(); bm.from_mesh(target); bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i, m in enumerate(marks) if m != keep], context="FACES")
        bm.to_mesh(target); bm.free()
    return other

def unturn():
    """У некоторых моделей передние колёса повёрнуты. Находим угол, при котором шина у́же всего, и выпрямляем колесо вместе с суппортом."""
    for side in (1, -1):
        c, r, w = corners[(side, -1)]
        tire = [v.co - c for _, m, mesh in pieces if match(CAR["tire"], m.name) for v in mesh.vertices if (v.co - c).length < r * 1.4]
        width = lambda a: max(p.x * math.cos(a) - p.y * math.sin(a) for p in tire) - min(p.x * math.cos(a) - p.y * math.sin(a) for p in tire)
        angle = min((math.radians(a / 2) for a in range(-80, 81)), key=width)
        turn = Matrix.Translation(c) @ Matrix.Rotation(angle, 4, "Z") @ Matrix.Translation(-c)
        for _, m, mesh in pieces:
            if match(CAR["wheel"], m.name) or match(CAR["caliper"], m.name):
                for v in mesh.vertices:
                    if (v.co - c).length < r * 1.4: v.co = turn @ v.co
        corners[(side, -1)] = (c, r, width(angle))
        print(f"[{name}] front wheel turned back {math.degrees(angle):.1f}, width {width(angle):.3f}")
if CAR.get("front_turn"): unturn()

def near(corner, point, reach=1.03):
    c, r, w = corners[corner]
    return abs(point.x - c.x) < w * 0.5 + 0.1 and math.hypot(point.y - c.y, point.z - c.z) < r * reach

def loose(mesh, wanted):
    """Номера граней отдельных кусков, для которых wanted(низ, верх) — правда."""
    bm = bmesh.new(); bm.from_mesh(mesh); bm.faces.ensure_lookup_table()
    owner = {}
    def find(a):
        while owner[a] != a: owner[a] = owner[owner[a]]; a = owner[a]
        return a
    keys = {v: tuple(round(c, 3) for c in v.co) for v in bm.verts}
    for k in keys.values(): owner.setdefault(k, k)
    for f in bm.faces:
        first = find(keys[f.verts[0]])
        for v in f.verts[1:]: owner[find(keys[v])] = first
    islands = defaultdict(list)
    for f in bm.faces: islands[find(keys[f.verts[0]])].append(f)
    marks = set()
    for faces in islands.values():
        low, high = box([v.co for f in faces for v in f.verts])
        if wanted(low, high): marks.update(f.index for f in faces)
    bm.free()
    return marks
def part_of(mesh, marks):
    order = iter(range(len(mesh.polygons)))
    return split(mesh, lambda p: next(order) in marks) if marks else None

groups = defaultdict(list)    # имя части → [(имя материала, сетка)]
TITLES = {(1, -1): "Caliper Front Left", (-1, -1): "Caliper Front Right", (1, 1): "Caliper Rear Left", (-1, 1): "Caliper Rear Right"}
source = (-1, 1 if CAR.get("rear_wheel") else -1)          # с какого угла берём колесо
for owner, material, mesh in pieces:
    kind = describe(material)
    if kind == "LAMPTEX":                                   # стёкла с рисунком: сзади картинка фонаря, спереди чистое стекло
        front = split(mesh, lambda p: p.y < 0)
        if front: groups["Windows"].append(("GlassLight", front))
    if match(CAR["caliper"], material.name) or match(CAR.get("caliper_objects"), owner):
        for corner, title in TITLES.items():
            part = split(mesh, lambda p: near(corner, p))
            if part: part.transform(Matrix.Translation(-corners[corner][0])); groups[title].append(("Caliper" if kind == "Leather" else kind, part))
    elif match(CAR["wheel"], material.name) or match(CAR.get("wheel_objects"), owner):
        # С колесом крутятся только куски, которые целиком помещаются внутри шины. Арка из того же материала остаётся на кузове.
        def outside(low, high):
            c, r, w = corners[min(corners, key=lambda k: (corners[k][0] - (low + high) / 2).length)]
            return max(abs(low.y - c.y), abs(high.y - c.y), abs(low.z - c.z), abs(high.z - c.z)) > r * 1.05 or max(abs(low.x - c.x), abs(high.x - c.x)) > w * 0.5 + 0.2
        still = part_of(mesh, loose(mesh, outside))
        if still: print("not wheel:", material.name, len(still.polygons)); groups["Body"].append((kind, still))
        kept = split(mesh, lambda p: near(source, p))
        if kept: 
            kept.transform(Matrix.Translation(-corners[source][0]))
            groups["Wheel"].append(("RimDark" if kind == "Black" else kind, kept))
        for corner in corners: 
            if corner != source: split(mesh, lambda p: near(corner, p))
    if not len(mesh.polygons): continue
    if kind in ("LIGHTS", "LIGHTGLASS"):                    # один материал на передние и задние фонари
        rear = split(mesh, lambda p: p.y > 0)
        if rear: groups["Body" if kind == "LIGHTS" else "Windows"].append(("Taillight" if kind == "LIGHTS" else "GlassRed", rear))
        if len(mesh.polygons): groups["Body" if kind == "LIGHTS" else "Windows"].append(("Light" if kind == "LIGHTS" else "GlassLight", mesh))
        continue
    if kind == "Glass":                                     # то же стекло на фарах
        front = split(mesh, lambda p: p.y < -1.5)
        if front: groups["Windows"].append(("GlassLight", front))
        rear = split(mesh, lambda p: p.y > 1.9 and p.z < 0.95)   # и на задних фонарях
        if rear: groups["Windows"].append(("GlassRed", rear))
    elif kind == "GlassLight":
        rear = split(mesh, lambda p: p.y > 1.3)
        if rear: groups["Windows"].append(("GlassRed", rear))
    if not len(mesh.polygons): continue
    if match(CAR["steering"], owner): groups["Steering"].append((kind, mesh)); continue
    if match(CAR.get("wing"), owner): groups["Wing"].append((kind, mesh)); continue
    groups["Windows" if kind.startswith("Glass") else "Body"].append((kind, mesh))

# --- Крыло без своего имени: куски выше багажника и позади стекла ---
def take(title, wanted):
    for kind, mesh in list(groups["Body"]):
        marks = loose(mesh, wanted)
        if not marks: continue
        order = iter(range(len(mesh.polygons)))
        part = split(mesh, lambda p: next(order) in marks)
        groups[title].append((kind, part))
    groups["Body"] = [(k, m) for k, m in groups["Body"] if len(m.polygons)]

if not groups["Wing"] and not CAR.get("no_wing"): take("Wing", lambda low, high: low.y > 1.62 and low.z > 0.9 and high.z > 1.0)
if "steering_box" in CAR:
    a, b = CAR["steering_box"]
    take("Steering", lambda low, high: all(a[i] < low[i] and high[i] < b[i] for i in range(3)))

if "drop_box" in CAR:                                          # мелочь, которая висела бы в воздухе: слева и справа
    a, b = CAR["drop_box"]
    take("Trash", lambda low, high: all(a[i] < min(abs(low[i]), abs(high[i])) and max(abs(low[i]), abs(high[i])) < b[i] if i == 0 else a[i] < low[i] and high[i] < b[i] for i in range(3)))
    print("trash", [(k, len(m.polygons)) for k, m in groups.pop("Trash", [])])

# --- Собираем части ---
bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.delete()
flat = {}
def slot(kind):
    if kind not in flat: flat[kind] = bpy.data.materials.get("~" + kind) or bpy.data.materials.new("~" + kind)
    return flat[kind]
def build(title, items):
    objects = []
    for kind, mesh in items:
        if CAR.get("slim"):                                    # точки без граней сбивают размеры деталей
            bm = bmesh.new(); bm.from_mesh(mesh)
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
            bm.to_mesh(mesh); bm.free()
        mesh.materials.clear(); mesh.materials.append(slot(kind))
        for f in mesh.polygons: f.material_index = 0
        item = bpy.data.objects.new(title, mesh); scene.collection.objects.link(item); objects.append(item)
        while len(mesh.uv_layers) > 1: mesh.uv_layers.remove(mesh.uv_layers[-1])
        if mesh.uv_layers: mesh.uv_layers[0].name = "UV"
        else: mesh.uv_layers.new(name="UV")
        while mesh.color_attributes: mesh.color_attributes.remove(mesh.color_attributes[0])
    bpy.ops.object.select_all(action="DESELECT")
    for item in objects: item.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1: bpy.ops.object.join()
    result = bpy.context.view_layer.objects.active
    result.name = result.data.name = title
    if CAR.get("thin") and title in ("Body", "Wheel", "Windows"):
        change = result.modifiers.new("Thin", "DECIMATE"); change.ratio = CAR["thin"]
        bpy.ops.object.modifier_apply(modifier=change.name)
    return result

lean = turning.straighten([m for _, m in groups["Wheel"]], [m for k, m in groups["Wheel"] if k == "Tire"] or [m for _, m in groups["Wheel"]])
print(f"[{name}] wheel lean removed {lean:.2f}")
info = dict(id=name, wheelRadius=corners[source][1], tireWidth=corners[source][2], wheelbase=CAR["wheelbase"],
            frontTrack=corners[(1, -1)][0].x - corners[(-1, -1)][0].x, rearTrack=corners[(1, 1)][0].x - corners[(-1, 1)][0].x)
made = {title: build(title, items) for title, items in groups.items() if items}
if "Steering" in made:
    import numpy as np
    item = made["Steering"]; points = np.array([v.co[:] for v in item.data.vertices])
    center, axis, _ = turning.ring(points, np.linalg.eigh(np.cov((points - points.mean(0)).T))[1][:, 0])
    if axis[1] < 0: axis = -axis                           # ось смотрит на водителя
    item.data.transform(Matrix.Translation(-Vector(center)))
    info["steering"] = dict(x=-float(center[0]), y=float(center[2]), z=-float(center[1])); info["steeringAxis"] = dict(x=-float(axis[0]), y=float(axis[2]), z=-float(axis[1]))
low, high = box([v.co for v in made["Body"].data.vertices])
info["low"] = dict(x=-high.x, y=low.z, z=-high.y); info["high"] = dict(x=-low.x, y=high.z, z=-low.y)
info["seatSide"] = -CAR["seat_side"]
info["materials"] = [descriptions[k] for k in flat if k in descriptions]
json.dump(info, open(os.path.join(OUT, "car.json"), "w"), indent=1)

for material in list(bpy.data.materials):
    if material not in flat.values(): material.name = "source " + material.name    # иначе новое имя получит хвост .001
for kind, material in flat.items(): material.name = kind
car_details.finish(name, made)
for item in list(scene.objects):
    if item.name not in made: bpy.data.objects.remove(item)   # служебные фигуры загрузчика
for item in scene.objects:
    print(f"[{name}]", item.name, sum(len(p.vertices) - 2 for p in item.data.polygons), [round(c, 2) for c in item.dimensions], [m.name for m in item.data.materials])
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF", bake_anim=False, path_mode="STRIP")
if "--view" in sys.argv: bpy.ops.wm.save_as_mainfile(filepath=sys.argv[sys.argv.index("--view") + 1])
