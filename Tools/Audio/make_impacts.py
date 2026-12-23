# Удары по разным материалам: python Tools/Audio/make_impacts.py Assets/Art/Audio
# Записи: Kenney Impact Sounds (CC0) и удары машин из Stunt Rally (CC BY, CryHam и freesound). Каждый удар — слои: сам материал, глухой удар кузова, осколки.
import glob, os, sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

OUT, RATE = sys.argv[1], 44100
RAW = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Impacts", "raw")
rng = np.random.default_rng(11)

def takes(name):
    found = sorted(glob.glob(os.path.join(RAW, name + "*.wav")))
    assert found, name
    return found

def layer(name, pitch=1., gain=1., low=None, high=None):
    rate, x = wavfile.read(takes(name)[rng.integers(len(takes(name)))])
    x = x / 32768.; x = x / (np.abs(x).max() + 1e-9)
    t = np.arange(0, len(x) - 1, pitch * rng.uniform(.95, 1.05)); x = np.interp(t, np.arange(len(x)), x)
    if low: x = sosfilt(butter(2, low, "high", fs=RATE, output="sos"), x)
    if high: x = sosfilt(butter(2, high, "low", fs=RATE, output="sos"), x)
    return x * gain

def thump(f, length, gain):                        # глухой удар: тяжёлый кузов остановился
    t = np.arange(int(RATE * length * 5)) / RATE
    return gain * np.sin(2 * np.pi * (f * t + 1.2 * (1 - np.exp(-t / .02)))) * np.exp(-t / length) * np.minimum(1, t / .001)

def bits(name, count, spread, gain, pitch=1.):     # осколки сыплются следом
    out = np.zeros(int(RATE * (spread + 1.2)))
    for _ in range(count):
        x = layer(name, pitch * rng.uniform(.8, 1.4), gain * rng.uniform(.25, 1)); s = int(RATE * spread * rng.random() ** 1.5)
        k = min(len(x), len(out) - s); out[s:s + k] += x[:k] * (1 - s / len(out))
    return out

def mix(*parts):
    x = np.zeros(max(len(p) for p in parts))
    for p in parts: x[:len(p)] += p
    x = np.tanh(x * .9)
    loud = np.abs(x) > .004 * np.abs(x).max(); x = x[:len(x) - np.argmax(loud[::-1])]
    k = min(len(x), int(RATE * .03)); x[-k:] *= np.linspace(1, 0, k)
    return x / np.abs(x).max() * .9

SMALL = {
    "stone": lambda: mix(layer("impact_mining", .8), layer("impact_punch_medium", .8, .7), thump(90, .04, .4)),
    "metal": lambda: mix(layer("impact_metal_medium", .85), layer("impact_plate_light", .9, .4), thump(95, .04, .35)),
    "wood": lambda: mix(layer("impact_wood_medium", .85), layer("impact_plank_medium", 1, .5), thump(100, .035, .35)),
    "plastic": lambda: mix(layer("impact_generic_light", .7), layer("impact_plank_medium", 1.5, .35, low=300), layer("impact_soft_medium", 1.2, .5)),
    "tin": lambda: mix(layer("impact_tin_medium", .8), layer("impact_metal_light", .8, .5)),
    "glass": lambda: mix(layer("impact_glass_medium"), layer("impact_glass_light", 1.1, .6)),
    "car": lambda: mix(layer("car_0"), layer("impact_plate_medium", .8, .5), thump(85, .05, .4)),
    "soft": lambda: mix(layer("impact_soft_medium", .8), layer("impact_punch_medium", .7, .6, high=1500)),
}
BIG = {
    "stone": lambda: mix(layer("impact_mining", .55), layer("impact_punch_heavy", .65, .9), layer("car_0", .8, .8), thump(55, .11, .9), bits("impact_mining", 8, .5, .22, 1.5), bits("impact_glass_light", 3, .4, .12)),
    "metal": lambda: mix(layer("impact_metal_heavy", .7), layer("impact_plate_heavy", .75, .7), layer("car_1", .85, .7), thump(60, .1, .8), bits("impact_metal_light", 5, .45, .2)),
    "wood": lambda: mix(layer("impact_wood_heavy", .7), layer("impact_plank_medium", .7, .9), layer("impact_punch_heavy", .8, .6), thump(65, .09, .8), bits("impact_plank_medium", 9, .45, .35, 1.5)),
    "plastic": lambda: mix(layer("impact_generic_light", .5), layer("impact_plank_medium", 1.2, .5, low=250), layer("impact_punch_medium", .9, .7), thump(85, .05, .4), bits("impact_generic_light", 6, .35, .3, 1.3)),
    "tin": lambda: mix(layer("impact_tin_medium", .6), layer("impact_plate_medium", .8, .7), layer("impact_punch_medium", .8, .5), thump(80, .06, .5), bits("impact_tin_medium", 6, .6, .3, 1.2)),
    "glass": lambda: mix(layer("impact_glass_heavy", .85), layer("impact_punch_medium", .8, .5), bits("impact_glass_light", 14, .6, .45, 1.2), bits("impact_glass_medium", 5, .3, .35)),
    "car": lambda: mix(layer("car_1", .85), layer("car_0", .75, .8), layer("impact_plate_heavy", .65, .8), thump(52, .12, .9), bits("impact_glass_light", 9, .5, .28, 1.2), bits("impact_generic_light", 5, .5, .2)),
    "soft": lambda: mix(layer("impact_soft_heavy", .65), layer("impact_punch_heavy", .6, .8, high=1200), thump(60, .09, .8)),
}
folder = os.path.join(OUT, "Hits"); os.makedirs(folder, exist_ok=True)
for size, table in (("small", SMALL), ("big", BIG)):
    for matter, make in table.items():
        for k in range(4):
            wavfile.write(os.path.join(folder, f"{matter}_{size}_{k}.wav"), RATE, (make() * 32767).astype(np.int16))
print("удары готовы", len(os.listdir(folder)))
