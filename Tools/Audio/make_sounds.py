# Синтез всех звуков игры. python Tools/Audio/make_sounds.py Assets/Art/Audio
# Моторы и отстрелы делает отдельная программа: Tools/Audio/EngineLab.
import os, sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

RATE = 44100
OUT = sys.argv[1]
rng = np.random.default_rng(20)

def save(name, x, peak=0.85):
    x = x - x.mean()
    x = x / np.abs(x).max() * peak
    path = os.path.join(OUT, name + ".wav")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    wavfile.write(path, RATE, (x * 32767).astype(np.int16))

def freqs(n): return np.fft.rfftfreq(n, 1 / RATE)

def circular(x, response):            # свёртка по кругу: у петли не бывает щелчка на стыке
    return np.fft.irfft(np.fft.rfft(x) * response, len(x))

def resonance(f, center, width, gain):
    return gain / (1 + 1j * (f - center) / width)

def noise(n, low, high, slope=0.0):   # шум в полосе, тоже замкнутый
    f = freqs(n)
    shape = 1 / (1 + (low / np.maximum(f, 1)) ** 4) / (1 + (f / high) ** 4) * np.maximum(f, 20) ** slope
    x = circular(rng.standard_normal(n), shape)
    return x / x.std()

# --- Шины ---
def squeal():                                       # визг: резина цепляется и срывается сотни раз в секунду
    n = RATE * 4
    t = np.arange(n) / RATE
    drift = noise(n, .4, 5) * 16 + noise(n, 6, 25) * 9
    x = np.zeros(n)
    for base, gain, spread in [(742, 1, 1.0), (811, .7, 1.3), (1010, .45, .8), (1290, .25, 1.5)]:
        whole = round(base * 4) / 4                 # целое число периодов на петлю
        phase = 2 * np.pi * (whole * t + np.cumsum(drift * spread - (drift * spread).mean()) / RATE)
        strength = np.clip(.65 + .35 * noise(n, .5, 9), 0, 2)
        x += gain * strength * (np.sin(phase) + .4 * np.sin(2 * phase + .5) + .2 * np.sin(3 * phase + 1.3))
    return np.tanh(x * .7) + noise(n, 500, 3200) * .22

def scrub():                                        # грубое скольжение и пробуксовка
    n = RATE * 4
    rough = np.clip(1 + .45 * noise(n, 18, 70), 0, 3)
    return noise(n, 180, 1500) * rough + noise(n, 700, 1100) * .7 + noise(n, 2000, 6000) * .15

def grass():
    n = RATE * 3
    return noise(n, 60, 420) * np.clip(1 + .7 * noise(n, 8, 40), 0, 4) + noise(n, 1500, 7000) * .3 * np.clip(noise(n, 10, 60), 0, 4)

def roll(): return noise(RATE * 4, 40, 260) + noise(RATE * 4, 300, 1300) * .22
def wind(): return noise(RATE * 5, 90, 700, -.4) * np.clip(1 + .25 * noise(RATE * 5, .3, 2), .3, 2)

# --- Турбина и азот ---
def turbo():
    n = RATE * 2
    t = np.arange(n) / RATE
    wobble = np.cumsum(noise(n, 2, 14) * 12) / RATE
    wobble -= np.linspace(0, wobble[-1], n)
    return sum(a * np.sin(2 * np.pi * (f * t + wobble * f / 5200)) for f, a in [(5200, 1), (5260, .4), (7800, .22), (10400, .1)]) + noise(n, 3500, 9000) * .5

def fade(n, attack, decay):
    t = np.arange(n) / RATE
    return np.clip(t / attack, 0, 1) * np.exp(-t / decay)

def end(x, tail=.03):
    k = int(tail * RATE); x = x.copy(); x[-k:] *= np.linspace(1, 0, k); return x

def blowoff():
    n = int(RATE * .75); t = np.arange(n) / RATE
    flutter = 1 + .55 * np.sin(2 * np.pi * (34 * t - 14 * t ** 2)) * np.exp(-t / .25)
    return end(noise(n, 1400, 6500) * fade(n, .008, .19) * flutter + .3 * np.sin(2 * np.pi * (2600 * t - 1500 * t ** 2)) * fade(n, .01, .12))

def nitro(): return noise(RATE * 2, 2200, 11000) + noise(RATE * 2, 250, 700) * .45

def sos(x, low, high): return sosfilt(butter(2, [low, high], "band", fs=RATE, output="sos"), x)

def shift():
    n = int(RATE * .22)
    return end(sos(rng.standard_normal(n), 120, 900) * fade(n, .001, .025) * 3 + sos(rng.standard_normal(n), 1500, 4200) * fade(n, .001, .012)
               + np.roll(sos(rng.standard_normal(n), 300, 1800) * fade(n, .001, .015), int(RATE * .05)))

def crash(size):
    n = int(RATE * (.5 + .8 * size)); t = np.arange(n) / RATE
    x = sos(rng.standard_normal(n), 50, 500) * fade(n, .001, .07 + .05 * size) * 5
    x += np.sin(2 * np.pi * 68 * t) * fade(n, .002, .09) * 1.2
    for _ in range(int(10 + 16 * size)):            # лист металла звенит на своих частотах
        x += rng.uniform(.05, .25) * np.sin(2 * np.pi * rng.uniform(350, 3800) * t + rng.uniform(0, 6)) * fade(n, .001, rng.uniform(.03, .1 + .2 * size))
    for _ in range(int(14 * size)):                 # осколки пластика
        s = int(rng.uniform(.04, .45) * RATE); k = min(n - s, 1800)
        x[s:s + k] += sos(rng.standard_normal(k), 1500, 7000) * fade(k, .0005, .008) * rng.uniform(.3, 1.2)
    return end(np.tanh(x), .08)

def horn():                                       # два тона, как у обычной легковой
    n = int(RATE * .55); t = np.arange(n) / RATE
    x = sum(np.tanh(3 * np.sin(2 * np.pi * f * t)) + .4 * np.sin(4 * np.pi * f * t) for f in (415, 520))
    return end(sos(x, 300, 3200) * np.clip(t / .015, 0, 1), .06)

def horn_loop():                                  # сигнал игрока: ровно секунда целых колебаний, шва не слышно
    n = RATE; t = np.arange(n * 3) / RATE
    x = sum(np.tanh(3 * np.sin(2 * np.pi * f * t)) + .4 * np.sin(4 * np.pi * f * t) for f in (415, 520))
    return sos(x, 300, 3200)[n:2 * n]

def scrape():
    n = RATE * 2
    return noise(n, 700, 5200) * np.clip(1 + .6 * noise(n, 15, 90), 0, 3) + noise(n, 1900, 2300) * .8

# --- Сигналы очков ---
def notes(items, length):
    n = int(RATE * length); t = np.arange(n) / RATE; x = np.zeros(n)
    for start, f, a in items:
        d = np.maximum(0, t - start)
        x += a * (t >= start) * np.clip(d / .004, 0, 1) * np.exp(-d / .13) * (np.sin(2 * np.pi * f * d) + .25 * np.sin(4 * np.pi * f * d))
    return end(x)

for name, x in dict(squeal=squeal(), scrub=scrub(), grass=grass(), roll=roll(), wind=wind(), turbo=turbo(), nitro=nitro(), scrape=scrape()).items():
    save("Loops/" + name, x, .8)
for name, x in dict(blowoff=blowoff(), shift=shift(), crash_small=crash(.2), crash_big=crash(1.0), horn=horn(),
                    clip=notes([(0, 1318, 1), (.07, 1760, 1)], .45), bank=notes([(0, 784, 1), (.09, 988, 1), (.18, 1318, 1)], .7),
                    lost=notes([(0, 294, 1), (.13, 220, 1)], .6), countdown=notes([(0, 880, 1)], .3), go=notes([(0, 1320, 1), (0, 660, .5)], .7)).items():
    save("Shots/" + name, x, .85)
save("Loops/horn", horn_loop(), .8)
print("sounds ready")
