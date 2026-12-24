# Голоса моторов из записей настоящих машин: BMW M1 Procar (рядная шестёрка), Ferrari 458 (V8), BAC Mono (четвёрка).
# python Tools/Audio/make_engines.py <папка слоёв EngineLab> Assets/Art/Audio
# Запись переводится в «фазу мотора»: дрожание оборотов убирается, петля состоит из целого числа циклов.
# Дальше её можно проиграть на любых оборотах, а окраску трубы вернуть на место, чтобы голос не становился «мультяшным».
# V12 — это две шестёрки со сдвигом, W16 — две восьмёрки, как у настоящих моторов. Синтез остаётся подложкой на низких оборотах.
import glob, os, re, sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfiltfilt, hilbert, sosfilt

LAB, OUT = sys.argv[1], sys.argv[2]
HERE = os.path.dirname(os.path.abspath(__file__))
RATE = 44100
CYL = dict(i4=4, i6=6, v8=8)

def load(path):
    rate, x = wavfile.read(path)
    x = x.astype(float)
    if x.ndim > 1: x = x.mean(1)
    if rate != RATE:
        t = np.arange(0, len(x) - 1, rate / RATE); x = np.interp(t, np.arange(len(x)), x)
    return x / np.sqrt(np.mean(x ** 2))

STEPS = 4096                                             # отсчётов на один цикл мотора (два оборота)
class Take:
    """Запись на постоянных оборотах, разложенная по фазе мотора."""
    def __init__(self, path):
        kind, load_, rpm = os.path.basename(path)[:-4].split("_")
        self.kind, self.load, self.rpm, x = kind, load_, float(rpm), load(path)
        fire = self.rpm / 120 * CYL[kind]                # Гц, частота вспышек
        band = sosfiltfilt(butter(3, [fire * .93, fire * 1.07], "band", fs=RATE, output="sos"), x)
        phase = np.unwrap(np.angle(hilbert(band))) / (2 * np.pi) / CYL[kind]     # в циклах
        edge = RATE // 12
        phase, x = phase[edge:-edge], x[edge:-edge]
        phase = np.maximum.accumulate(phase); phase -= phase[0]
        self.cycles = int(phase[-1])
        steps = int(RATE * 120 / self.rpm * 1.6)
        self.steps = steps
        self.wave = np.interp(np.arange(self.cycles * steps) / steps, phase + np.arange(len(phase)) * 1e-12, x)
        self.true = self.cycles / (len(x) / RATE) * 120
        # Окраска: сглаженный спектр в настоящих герцах.
        self.colour = envelope(x, RATE)

GRID = np.geomspace(40, 16000, 220)
def envelope(x, rate):
    size = 16384; total = 0; count = 0
    if len(x) < size: x = np.tile(x, size // len(x) + 2)
    for start in range(0, len(x) - size + 1, size // 2):
        total = total + np.abs(np.fft.rfft(x[start:start + size] * np.hanning(size))) ** 2; count += 1
    power, f = total / count, np.fft.rfftfreq(size, 1 / rate)
    log = np.array([np.log(np.mean(power[(f > g / 1.35) & (f < g * 1.35)]) + 1e-9) / 2 for g in GRID])
    return log - log.mean()

def loop(take, cycles, n, rng):
    """Ровно cycles циклов на n отсчётах, концы сходятся."""
    # Много разных циклов — петля не «стучит» повтором; не хватает записи — берём сколько есть и повторяем.
    have = take.cycles - 1
    blend = max(2, min(have // 4, cycles // 3))
    use = min(cycles, have - blend)
    start = rng.integers(0, max(1, have - use - blend + 1))
    steps = take.steps
    part = take.wave[start * steps:(start + use + blend) * steps].copy()
    ramp = np.linspace(0, 1, blend * steps)
    body = part[:use * steps].copy()
    body[:blend * steps] = body[:blend * steps] * np.sin(ramp * np.pi / 2) ** 2 + part[use * steps:] * np.cos(ramp * np.pi / 2) ** 2
    repeat = int(np.ceil(cycles / use))
    body = np.tile(body, repeat)[:cycles * steps]
    if use * repeat != cycles:                           # последний повтор обрезан: шов прячем ещё одним переходом
        tail = blend * steps
        body[-tail:] = body[-tail:] * np.cos(ramp * np.pi / 2) ** 2 + np.roll(body, tail)[:tail] * 0 + np.tile(part[:use * steps], 2)[use * steps - tail:use * steps] * np.sin(ramp * np.pi / 2) ** 2
    spectrum = np.fft.rfft(body)                         # точная передискретизация по кругу
    size = n // 2 + 1
    fitted = np.zeros(size, complex); m = min(size, len(spectrum)); fitted[:m] = spectrum[:m]
    return np.fft.irfft(fitted, n)

def recolour(x, wanted, amount):
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    now = envelope(x, RATE)
    gain = np.clip((wanted - now) * amount, -2.3, 2.3)
    return np.fft.irfft(np.fft.rfft(x) * np.exp(np.interp(f, GRID, gain)), len(x))

def shelf(x, low, high, body=0.):
    """Характер трубы: бас ниже 160 Гц, верх выше 2,6 кГц, «грудь» около 320 Гц. В децибелах."""
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    db = low / (1 + (f / 160) ** 2) + high * (f / 2600) ** 2 / (1 + (f / 2600) ** 2) + body * np.exp(-(np.log(np.maximum(f, 1) / 320) / .5) ** 2)
    keep = (f / 32) ** 2 / (1 + (f / 32) ** 2)
    return np.fft.irfft(np.fft.rfft(x) * 10 ** (db / 20) * keep, len(x))

takes = [Take(p) for p in sorted(glob.glob(os.path.join(HERE, "Recordings", "*.wav")))]
for t in takes: print(t.kind, t.load, t.rpm, "настоящие", round(t.true), "циклов", t.cycles)

# parts: (вид записи, цилиндров в нём на самом деле, сдвиг второй половины или 0). Дальше тембр: бас, верх, грудь, сколько синтеза, насыщение.
CARS = {
    "s15":       dict(use=("i4", "i6"), cyl=4, twin=0, low=2, high=-1, body=2, lab=.35, drive=1.25),
    "r34":       dict(use=("i6",), cyl=6, twin=0, low=1, high=0, body=1, lab=.3, drive=1.2),
    "supra":     dict(use=("i6",), cyl=6, twin=0, low=5, high=-4, body=3, lab=.35, drive=1.3),
    "m5e34":     dict(use=("i6",), cyl=6, twin=0, low=0, high=1, body=0, lab=.15, drive=1.0),
    "p911":      dict(use=("i6",), cyl=6, twin=0, low=-2, high=3, body=-2, lab=.3, drive=1.1),
    "s1":        dict(use=("i6", "i4"), cyl=5, twin=0, low=1, high=1, body=3, lab=.4, drive=1.35),
    "ae86":      dict(use=("i4",), cyl=4, twin=0, low=-1, high=3, body=-1, lab=.3, drive=1.15),
    "rx7":       dict(use=("i4",), cyl=4, twin=0, low=1, high=4, body=1, lab=.55, drive=1.6),
    "r35":       dict(use=("i6",), cyl=6, twin=0, low=4, high=-1, body=3, lab=.35, drive=1.35),
    "m5f90":     dict(use=("v8",), cyl=8, twin=0, low=4, high=-2, body=3, lab=.35, drive=1.25),
    "vaz2107":   dict(use=("i4",), cyl=4, twin=0, low=3, high=0, body=4, lab=.45, drive=1.5),
    "gt500":     dict(use=("v8",), cyl=8, twin=0, low=6, high=-1, body=4, lab=.4, drive=1.4),
    "gt3":       dict(use=("i6",), cyl=6, twin=0, low=-2, high=4, body=-2, lab=.3, drive=1.1),
    "f40":       dict(use=("v8",), cyl=8, twin=0, low=1, high=2, body=1, lab=.3, drive=1.4),
    "vanta":     dict(use=("i6",), cyl=5, twin=1 / 10, low=0, high=2, body=1, lab=.2, drive=1.2),
    "ronin":     dict(use=("i6",), cyl=6, twin=0, low=3, high=2, body=2, lab=.45, drive=1.5),
    "chiron":    dict(use=("v8",), cyl=8, twin=1 / 16, low=6, high=-4, body=3, lab=.3, drive=1.3),
    "laferrari": dict(use=("i6",), cyl=6, twin=1 / 12, low=-1, high=3, body=-1, lab=.15, drive=1.05),
    "revuelto":  dict(use=("i6",), cyl=6, twin=1 / 12, low=2, high=1, body=2, lab=.25, drive=1.45),
    "gemera":    dict(use=("v8",), cyl=8, twin=0, low=4, high=-2, body=2, lab=.25, drive=1.25),
    "p1":        dict(use=("v8",), cyl=8, twin=0, low=0, high=1, body=1, lab=.25, drive=1.2),
    "zonda":     dict(use=("i6",), cyl=6, twin=1 / 12, low=0, high=2, body=0, lab=.15, drive=1.15),
}

def real(car, rpm, on, cycles, n, rng):
    """Смесь двух ближайших записей на этих оборотах."""
    found = []
    for kind in car["use"]:
        same = [t for t in takes if t.kind == kind and t.load == ("on" if on else "off")]
        for t in same:
            pace = rpm * car["cyl"] / CYL[kind]           # на каких оборотах у записи та же частота вспышек
            found.append((abs(np.log(pace / t.rpm)) + (0 if kind == car["use"][0] else .12), t))
    found.sort(key=lambda p: p[0])
    near = found[:2] if len(found) > 1 else found
    total = np.zeros(n); weight = [1.0] if len(near) == 1 else [near[1][0] / (near[0][0] + near[1][0] + 1e-9), near[0][0] / (near[0][0] + near[1][0] + 1e-9)]
    for (_, t), w in zip(near, weight):
        if w < .06: continue
        fires = cycles * car["cyl"]                       # столько вспышек должно войти в петлю
        own = max(1, round(fires / CYL[t.kind]))
        x = loop(t, own, n, rng) if fires % CYL[t.kind] == 0 else loop_fires(t, fires, n, rng)
        x = recolour(x, t.colour, .75)
        total += x / np.sqrt(np.mean(x ** 2)) * np.sqrt(w)
    return total

def loop_fires(take, fires, n, rng):
    """Число вспышек не делится на цилиндры записи: режем по вспышкам, а не по циклам."""
    per = take.steps / CYL[take.kind]
    have = int((take.cycles - 1) * CYL[take.kind])
    blend = max(4, min(have // 4, fires // 3)); use = min(fires, have - blend)
    a = take.wave[:int(use * per)]; b = take.wave[int(use * per):int((use + blend) * per)]
    ramp = np.linspace(0, 1, len(b)); body = a.copy()
    body[:len(b)] = body[:len(b)] * np.sin(ramp * np.pi / 2) ** 2 + b * np.cos(ramp * np.pi / 2) ** 2
    repeat = max(1, round(fires / use)); body = np.tile(body, repeat)
    # Если повторы не дали точного числа вспышек, растягиваем на долю процента: на слух не заметно.
    spectrum = np.fft.rfft(body); fitted = np.zeros(n // 2 + 1, complex); m = min(len(fitted), len(spectrum)); fitted[:m] = spectrum[:m]
    return np.fft.irfft(fitted, n)

for name, car in CARS.items():
    if len(sys.argv) > 3 and name not in sys.argv[3:]: continue
    folder = os.path.join(OUT, "Engine_" + name); os.makedirs(folder, exist_ok=True)
    files = sorted(glob.glob(os.path.join(LAB, "Engine_" + name, "engine_*.wav")))
    top = max(int(re.findall(r"engine_(\d+)", f)[0]) for f in files)
    for path in files:
        rpm, cycles, state = re.match(r"engine_(\d+)_(\d+)_(on|off)", os.path.basename(path)).groups()
        rpm, cycles, on = float(rpm), int(cycles), state == "on"
        rng = np.random.default_rng(int(rpm) + on)
        lab = load(path); n = len(lab)
        x = real(car, rpm, on, cycles, n, rng)
        if car["twin"]:
            # Второй ряд цилиндров вспыхивает между вспышками первого. Он чуть тише и взят из другого места: ряды никогда не звучат одинаково.
            other = np.roll(real(car, rpm, on, cycles, n, np.random.default_rng(int(rpm) + 77)), int(round(n / cycles * car["twin"])))
            x = x + other * .86
        x /= np.sqrt(np.mean(x ** 2))
        # Внизу запись растянута сильно, там больше синтеза; наверху почти одна запись.
        slow = 1 - np.clip((rpm / top - .12) / .4, 0, 1)
        share = car["lab"] + (.8 - car["lab"]) * slow
        x = x * np.sqrt(1 - share ** 2) + lab * share
        x = shelf(x, car["low"], car["high"] - (0 if on else 4), car["body"])
        x /= np.sqrt(np.mean(x ** 2))
        push = car["drive"] * (.8 + .4 * rpm / top) if on else .5
        x = np.tanh(x * push * .42 + .05 * push); x -= x.mean()
        x *= .2 / np.sqrt(np.mean(x ** 2)); peak = np.abs(x).max()
        if peak > .97: x *= .97 / peak
        wavfile.write(os.path.join(folder, os.path.basename(path)), RATE, (x * 32767).astype(np.int16))
    print(name, "готов", len(files))
