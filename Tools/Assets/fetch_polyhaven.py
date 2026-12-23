# Скачивает бесплатные (CC0) небеса, текстуры и модели с Poly Haven. python Tools/Assets/fetch_polyhaven.py
import hashlib, json, os, sys, urllib.request
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "..", "Assets", "Art")
RAW = os.path.join(HERE, "raw")   # исходники моделей; для игры их готовит prepare_props.py
SKIES = {"kloofendal_48d_partly_cloudy_puresky": "4k", "qwantani_night_puresky": "4k", "autoshop_01": "2k"}
TEXTURES = ["garage_floor", "painted_concrete", "corrugated_iron", "bark_brown_02"]
MODELS = ["metal_tool_chest", "tool_cart", "rollershutter_door", "mounted_fluorescent_lights", "steel_frame_shelves_01", "old_tyre",
          "metal_toolbox", "korean_fire_extinguisher_01", "plastic_crate_01", "concrete_road_barrier", "small_lpg_tank",
          # улицы города
          "fire_hydrant", "metal_trash_can", "painted_wooden_bench", "utility_box_01",
          "outdoor_table_chair_set_01", "planter_box_01", "planter_box_02", "WetFloorSign_01", "trashbag", "standing_chalkboard_01", "wooden_crate_01",
          "wooden_picnic_table", "Barrel_01", "barrel_03", "plastic_monobloc_chair_01", "CoffeeCart_01", "utility_box_02",
          # ралли
          "tree_stump_01", "dead_tree_trunk"]

def read(url):
    request = urllib.request.Request(url, headers={"User-Agent": "game-asset-fetcher/1.0"})
    with urllib.request.urlopen(request, timeout=120) as answer:
        return answer.read()

def files(name): return json.loads(read(f"https://api.polyhaven.com/files/{name}"))

def save(info, *place):
    path = os.path.join(ART, *place)
    if os.path.exists(path): return 0
    data = read(info["url"])
    assert hashlib.md5(data).hexdigest() == info["md5"], path
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f: f.write(data)
    return len(data)

def sky(name): return save(files(name)["hdri"][SKIES[name]]["hdr"], "Sky", f"{name}_{SKIES[name]}.hdr")

def texture(name):
    data = files(name)
    return sum(save(data[kind]["2k"]["jpg"], "Textures", f"{name}_{short}_2k.jpg")
               for kind, short in [("Diffuse", "diff"), ("nor_gl", "nor_gl"), ("arm", "arm")])

def model(name):
    data = files(name)
    size = save(data["fbx"]["1k"]["fbx"], RAW, name, name + ".fbx")
    for kind, maps in data.items():
        # У огнетушителя три материала, их карты названы body_diff, glass_arm и так далее.
        kind = {"Diffuse": "diff", "Emission": "emission"}.get(kind, kind)
        if kind.split("_", 1)[-1] in ("diff", "arm", "emission", "opacity") or kind.endswith("nor_gl"):
            size += save(maps["1k"]["jpg"], RAW, name, f"{name}_{kind}.jpg")
    return size

sys.stdout.reconfigure(encoding="utf-8")
with ThreadPoolExecutor(6) as pool:
    jobs = [(n, pool.submit(f, n)) for f, names in [(sky, SKIES), (texture, TEXTURES), (model, MODELS)] for n in names]
    for name, job in jobs: print(name, f"{job.result() / 1e6:.1f} МБ")
