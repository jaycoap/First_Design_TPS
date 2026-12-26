"""상황별 효과음을 합성해 Assets/Resources/Sounds/Sfx 에 WAV로 굽는다.

    python -X utf8 make_sfx.py            전부 다시 만든다
    python -X utf8 make_sfx.py Step Door  이름에 Step이나 Door가 든 것만

외부 음원을 쓰지 않는다. 파일 이름은 enum Sfx 의 이름과 같고, 뒤의 _1, _2 …는 번갈아 나는 변주다.
마음에 드는 실제 음원을 구하면 같은 이름의 파일로 덮어쓰면 된다. 필요한 것: numpy, scipy
"""
import os, sys, zlib
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, fftconvolve, stft, istft

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Resources', 'Sounds', 'Sfx')
SOUNDS = {}
R = np.random.default_rng(0)


def sound(n=1, level=-16.0):
    """n: 변주 수, level: 가장 큰 50ms의 세기(dB). 자주 나는 소리일수록 작게 둔다."""
    def deco(f):
        SOUNDS[f.__name__] = (f, n, level)
        return f
    return deco


# ---------- 재료 ----------

def N(d): return max(1, int(d * SR))
def T(d): return np.arange(N(d)) / SR
def u(a, b): return R.uniform(a, b)


def curve(d, *pts):
    """(시각 0~1, 값)을 잇는 선."""
    p = np.array(pts, float)
    return np.interp(np.linspace(0, 1, N(d)), p[:, 0], p[:, 1])


def decay(d, rate, attack=0.002):
    t = T(d)
    return np.exp(-t * rate) * np.clip(t / attack, 0, 1)


def hump(d, at=0.5, a=1.5, b=1.5):
    """부풀었다 꺼지는 모양."""
    x = np.linspace(0, 1, N(d))
    return np.where(x < at, (x / at) ** a, (np.clip(1 - x, 0, 1) / (1 - at)) ** b)


def lp(x, f, o=2): return sosfilt(butter(o, min(f, SR * 0.45), 'low', fs=SR, output='sos'), x)
def hp(x, f, o=2): return sosfilt(butter(o, f, 'high', fs=SR, output='sos'), x)


def tf(x, gain):
    """시간에 따라 바뀌는 필터. gain(주파수, 시각 0~1) → 배율."""
    n = len(x)
    f, t, Z = stft(np.pad(x, (0, 1024)), SR, nperseg=1024, noverlap=768)
    G = gain(np.maximum(f, 20)[:, None], np.clip(t / (n / SR), 0, 1)[None, :])
    return istft(Z * G, SR, nperseg=1024, noverlap=768)[1][:n]


def air(d, *pts, width=0.8):
    """띠 모양 잡음. pts는 (시각, 가운데 주파수), width는 옥타브."""
    p = np.array(pts, float)
    x = tf(R.standard_normal(N(d)), lambda f, t: np.exp(-(np.log2(f / np.exp(np.interp(t, p[:, 0], np.log(p[:, 1]))))) ** 2 / (2 * width ** 2)))
    return x / (np.std(x) + 1e-9) * 0.3


def tone(d, *pts, shape='sin', vib=0.0, rate=6.0, detune=0.0):
    p = np.array(pts, float)
    f = np.exp(np.interp(np.linspace(0, 1, N(d)), p[:, 0], np.log(p[:, 1])))
    if vib: f = f * (1 + vib * np.sin(2 * np.pi * rate * T(d) + u(0, 6)))
    out = 0
    for k in ((1.0,) if not detune else (1 - detune, 1 + detune)):
        ph = np.cumsum(f * k) / SR + u(0, 1)
        if shape == 'sin': w = np.sin(2 * np.pi * ph)
        elif shape == 'tri': w = 2 * np.abs(2 * (ph % 1) - 1) - 1
        else: w = sum(np.sin(2 * np.pi * ph * h) / h * (f * h < 15000) for h in range(1, 14)) * 0.6
        out = out + w
    return out * (0.6 if detune else 1)


def modal(d, base, ratios, rate, spread=0.35, tilt=0.8):
    """두드려 울리는 물체. 배음마다 사라지는 빠르기가 다르다."""
    t, x = T(d), 0
    for i, r in enumerate(ratios):
        f = base * r * u(0.99, 1.01)
        if f > 17000: continue
        x = x + np.sin(2 * np.pi * f * t + u(0, 6)) * np.exp(-t * rate * (1 + spread * i)) * tilt ** i
    return x * np.clip(t / 0.0008, 0, 1) * 0.5


METAL = (1, 1.51, 2.26, 2.93, 3.76, 4.77, 6.1)
PLATE = (1, 1.34, 1.83, 2.41, 3.17, 4.2, 5.3, 6.9)
GLASS = (1, 2.32, 4.25, 6.63, 9.38)
BELL = (1, 2.0, 2.76, 4.07, 5.4)


def thud(d, f0, f1, rate):
    """묵직한 저음 타격."""
    return tone(d, (0, f0), (0.25, f1), (1, f1 * 0.8)) * decay(d, rate)


def click(d=0.02, f=3000, rate=350): return hp(R.standard_normal(N(d)), f * 0.5) * decay(d, rate, 0.0002) * 0.6


def voice(d, f0, formants, rough=0.4, breath=0.3, drive=2.5):
    """목청에서 나는 소리. f0와 formants는 (시각, 주파수…)의 목록."""
    f0 = np.array(f0, float)
    f = np.interp(np.linspace(0, 1, N(d)), f0[:, 0], f0[:, 1])
    wob = lp(R.standard_normal(N(d)), 30)
    f = f * (1 + rough * 0.12 * wob / (np.std(wob) + 1e-9))
    ph = np.cumsum(f) / SR
    src = (1 - (ph % 1)) ** 3 - 0.25
    src = src * (1 - rough * 0.6 * (0.5 + 0.5 * np.sin(np.pi * ph)))        # 반 박자마다 거칠어진다
    src = src + breath * R.standard_normal(N(d)) * (0.4 + 0.6 * (1 - ph % 1))
    fm = np.array(formants, float)

    def g(fr, t):
        out = 0.03
        for i in range(1, fm.shape[1]):
            c = np.interp(t, fm[:, 0], fm[:, i])
            out = out + np.exp(-((fr - c) / (90 + c * 0.13)) ** 2) / i ** 0.7
        return out
    x = tf(src, g)
    x = x / (np.max(np.abs(x)) + 1e-9)
    return np.tanh(x * drive) / np.tanh(drive)


def grains(d, count, make, dens=None):
    """잔 조각이 흩어지는 소리. dens는 시각을 고르는 함수(0~1)."""
    out = np.zeros(N(d))
    for _ in range(count):
        g = make()
        at = int((dens() if dens else R.random()) * max(1, len(out) - len(g)))
        g = g[:len(out) - at]
        out[at:at + len(g)] += g
    return out


def pebble(f=(600, 3000), rate=90):
    k = u(*f)
    return (modal(0.06, k, (1, 1.7, 2.6), rate) + click(0.06, k, 200) * 0.6) * u(0.15, 1) ** 1.5


def mix(*parts):
    """(소리, 시작 초, 크기)를 겹친다."""
    n = max(N(at) + len(x) for x, at, g in parts)
    out = np.zeros(n)
    for x, at, g in parts:
        i = int(at * SR)
        out[i:i + len(x)] += x * g
    return out


def verb(x, time=0.5, wet=0.25, bright=4000, pre=0.012):
    d = time * 1.3
    ir = lp(R.standard_normal(N(d)), bright) * np.exp(-T(d) * 6.9 / time)
    ir = np.concatenate([np.zeros(N(pre)), ir])
    w = fftconvolve(x, ir)
    w *= np.sqrt(np.sum(x ** 2) / (np.sum(w ** 2) + 1e-12))
    return np.concatenate([x, np.zeros(len(w) - len(x))]) + w * wet


def drive(x, k): return np.tanh(x / (np.max(np.abs(x)) + 1e-9) * k)


# ---------- 플레이어 ----------

@sound(4, -27)
def StepMetal():
    return mix((modal(0.16, u(190, 230), PLATE, 34), 0, 0.5), (thud(0.1, 130, 70, 45), 0, 0.9), (click(0.03, 2500, 220), 0, 0.35), (air(0.07, (0, 1800), (1, 900)) * decay(0.07, 60), 0.035, 0.4))


@sound(4, -27)
def StepGrass():
    return mix((air(0.16, (0, 2600), (0.4, 4200), (1, 1800), width=1.0) * hump(0.16, 0.25), 0, 0.9), (thud(0.1, 95, 55, 45), 0, 0.7),
               (grains(0.15, 9, lambda: click(0.01, u(3000, 6000), 500) * u(0.2, 1)), 0, 0.5))


@sound(4, -27)
def StepRock():
    return mix((thud(0.09, 120, 62, 50), 0, 0.9), (air(0.12, (0, 1500), (1, 2600), width=0.9) * decay(0.12, 38), 0, 0.7), (grains(0.18, 8, lambda: pebble((900, 3500), 140)), 0.02, 0.5))


@sound(4, -27)
def StepIce():
    return mix((grains(0.14, 26, lambda: click(0.012, u(2500, 7500), 480) * u(0.2, 1)), 0, 0.9), (thud(0.09, 110, 60, 48), 0, 0.7), (modal(0.12, u(1500, 2100), GLASS, 60), 0.01, 0.12))


@sound(2, -21)
def Roll():
    d = 0.5
    return mix((air(d, (0, 500), (0.35, 1500), (1, 420), width=0.9) * hump(d, 0.35), 0, 1), (thud(0.16, 100, 52, 26), 0.16, 1.1), (grains(0.34, 16, lambda: click(0.02, u(900, 2600), 260) * u(0.1, 0.7)), 0.1, 0.8),
               (thud(0.1, 120, 70, 40), 0.36, 0.6))


@sound(1, -20)
def Dodge():
    d = 0.42
    return verb(mix((air(d, (0, 900), (0.4, 5200), (1, 1500), width=0.6) * hump(d, 0.4), 0, 1), (tone(d, (0, 700), (1, 1900), detune=0.006) * hump(d, 0.5), 0, 0.22)), 0.6, 0.35, 7000)


@sound(2, -26)
def Jump():
    return mix((air(0.18, (0, 700), (1, 1700)) * hump(0.18, 0.3), 0, 0.8), (thud(0.09, 140, 80, 45), 0, 0.7), (click(0.03, 1800, 200), 0, 0.3))


@sound(2, -20)
def Land():
    return mix((thud(0.2, 115, 46, 24), 0, 1.2), (modal(0.2, 170, PLATE, 32), 0, 0.3), (air(0.16, (0, 1700), (1, 600)) * decay(0.16, 30), 0, 0.7), (click(0.04, 1500, 150), 0.045, 0.35))


@sound(2, -15)
def PlayerHurt():
    return mix((thud(0.24, 170, 58, 18), 0, 1.2), (air(0.14, (0, 2400), (1, 500), width=1) * decay(0.14, 34), 0, 1), (voice(0.22, [(0, u(165, 180)), (1, 105)], [(0, 700, 1150, 2500), (1, 480, 950, 2300)], 0.25, 0.35, 1.6) * hump(0.22, 0.15), 0.03, 0.5))


@sound(1, -20)
def Reload():
    # 탄창을 빼고, 새것을 밀어 넣는다
    return mix((click(0.04, 2600, 150), 0, 0.8), (modal(0.12, 520, METAL, 55), 0, 0.35), (air(0.16, (0, 1200), (1, 2800)) * hump(0.16, 0.6), 0.05, 0.3),
               (thud(0.08, 210, 120, 60), 0.3, 0.7), (modal(0.14, 380, METAL, 45), 0.3, 0.5), (click(0.04, 1900, 130), 0.3, 1))


@sound(1, -17)
def ReloadPerfect():
    # 노리쇠가 맞물리며 전지가 차오른다
    return mix((click(0.04, 2200, 130), 0, 1), (modal(0.16, 460, METAL, 40), 0, 0.6), (thud(0.08, 240, 130, 50), 0, 0.7), (modal(0.4, 1175, BELL, 11), 0.05, 0.35), (modal(0.45, 1760, BELL, 10), 0.11, 0.35),
               (tone(0.3, (0, 400), (1, 1800)) * hump(0.3, 0.7), 0.02, 0.16))


@sound(1, -19)
def ReloadFail():
    return mix((modal(0.12, 250, METAL, 50), 0, 0.7), (click(0.05, 1100, 110), 0, 0.9), (click(0.05, 1000, 110), 0.09, 0.7), (drive(tone(0.18, (0, 150), (1, 110), shape='saw'), 2) * decay(0.18, 14), 0.06, 0.3))


# ---------- 탄착과 몸 ----------

@sound(3, -22)
def HitMetal():
    return mix((modal(0.16, u(620, 800), METAL, 40), 0, 0.6), (click(0.03, 3500, 220), 0, 1), (thud(0.07, 260, 130, 55), 0, 0.5))


@sound(3, -22)
def HitFlesh():
    return mix((thud(0.1, 190, 75, 42), 0, 1), (air(0.09, (0, 1300), (1, 450), width=0.7) * decay(0.09, 48), 0, 1), (grains(0.1, 7, lambda: air(0.03, (0, u(500, 1100)), (1, 300), width=0.4) * hump(0.03, 0.3)), 0.01, 0.6))


@sound(3, -22)
def HitCrystal():
    return mix((modal(0.2, u(1500, 1900), GLASS, 30), 0, 0.5), (click(0.03, 5000, 260), 0, 0.8), (grains(0.16, 6, lambda: pebble((2600, 6000), 120)), 0.02, 0.4), (thud(0.06, 300, 160, 60), 0, 0.4))


@sound(3, -22)
def HitStone():
    return mix((thud(0.09, 200, 85, 48), 0, 0.9), (click(0.04, 1500, 130), 0, 1), (grains(0.18, 8, lambda: pebble((700, 2600), 110)), 0.015, 0.6))


# ---------- 화면과 안내 ----------

@sound(1, -26)
def CueIn(): return verb(mix((modal(0.25, 880, (1, 2, 3.01), 18), 0, 0.5), (modal(0.25, 1320, (1, 2), 16), 0.07, 0.4)), 0.4, 0.2)


@sound(1, -22)
def CueDone(): return verb(mix(*[(modal(0.4, f, (1, 2, 3.01), 12), 0.065 * i, 0.45) for i, f in enumerate((784, 1047, 1568))]), 0.5, 0.25)


@sound(1, -18)
def Danger():
    # 시간이 끈적해지며 심장이 한 번 뛴다
    d = 0.9
    return mix((tone(d, (0, 420), (1, 62), detune=0.01) * decay(d, 3.4), 0, 0.6), (air(d, (0, 3000), (1, 200)) * decay(d, 4), 0, 0.5), (thud(0.22, 85, 42, 16), 0.18, 1.2), (thud(0.22, 78, 40, 16), 0.42, 1))


@sound(4, -31)
def TextTick(): return mix((tone(0.035, (0, u(640, 720)), (1, 520)) * decay(0.035, 110), 0, 0.5), (click(0.01, u(2400, 3000), 420), 0, 0.35))


@sound(1, -25)
def UiMove(): return mix((modal(0.05, 1500, (1, 2), 90), 0, 0.4), (click(0.012, 4000, 500), 0, 0.3))


@sound(1, -20)
def UpgradeOpen():
    return verb(mix(*[(tone(1.1, (0, f * 0.985), (0.3, f), (1, f)) * hump(1.1, 0.35, 1.2, 1.6), 0.05 * i, 0.22) for i, f in enumerate((262, 392, 523, 784))], (air(0.9, (0, 700), (1, 5500), width=0.6) * hump(0.9, 0.6), 0, 0.25)), 1.0, 0.4)


@sound(1, -17)
def UpgradePick():
    return verb(mix((thud(0.2, 160, 70, 20), 0, 0.7), *[(modal(0.8, f, BELL, 7), 0.045 * i, 0.35) for i, f in enumerate((523, 659, 784, 1175))], (air(0.6, (0, 1200), (1, 7000), width=0.7) * hump(0.6, 0.3), 0, 0.3)), 0.9, 0.35)


@sound(1, -20)
def ScreenOn(): return mix((click(0.03, 1800, 160), 0, 0.7), (tone(0.35, (0, 180), (0.2, 900), (1, 1100), detune=0.004) * hump(0.35, 0.2), 0.03, 0.3), (modal(0.2, 1319, (1, 2), 18), 0.16, 0.35), (modal(0.25, 1760, (1, 2), 16), 0.24, 0.35), (air(0.3, (0, 6000), (1, 3500), width=0.4) * hump(0.3, 0.1), 0.02, 0.15))


@sound(1, -21)
def LogPlay():
    # 낡은 기록이 지직거리며 살아난다
    st = grains(0.6, 40, lambda: click(0.012, u(1500, 6000), 500) * u(0.1, 1), lambda: R.random() ** 1.7)
    return mix((click(0.04, 1500, 130), 0, 0.8), (st, 0.04, 0.7), (hp(tone(0.5, (0, 90), (0.4, 620), (1, 600), vib=0.02, rate=9), 200) * hump(0.5, 0.3), 0.06, 0.3))


@sound(1, -21)
def Beacon(): return verb(mix((modal(0.7, 988, (1, 2.0, 3.0), 7), 0, 0.5), (tone(0.5, (0, 494), (1, 988)) * hump(0.5, 0.8), 0, 0.15)), 0.9, 0.5)


@sound(1, -18)
def Heal(): return verb(mix(*[(tone(0.9, (0, f), (1, f * 1.01), vib=0.004) * hump(0.9, 0.3), 0.08 * i, 0.25) for i, f in enumerate((440, 554, 659, 880))], (air(0.8, (0, 1500), (1, 6000), width=0.5) * hump(0.8, 0.5), 0, 0.2)), 0.8, 0.35)


# ---------- 문과 장치 ----------

@sound(1, -19)
def DoorOpen():
    d = 0.62
    return mix((air(0.3, (0, 6500), (1, 2600), width=0.6) * decay(0.3, 11), 0, 0.7), (drive(tone(d, (0, 62), (0.3, 96), (1, 74), shape='saw', detune=0.01), 1.5) * hump(d, 0.4, 0.7), 0.04, 0.5), (air(d, (0, 420), (1, 700), width=0.6) * hump(d, 0.4), 0.04, 0.6), (thud(0.16, 120, 55, 26), d, 1), (modal(0.25, 210, PLATE, 22), d, 0.35))


@sound(1, -17)
def DoorClose():
    d = 0.4
    return mix((drive(tone(d, (0, 98), (1, 66), shape='saw', detune=0.01), 1.5) * hump(d, 0.4, 0.7), 0, 0.5), (air(d, (0, 700), (1, 420), width=0.6) * hump(d, 0.5), 0, 0.6), (thud(0.3, 110, 42, 15), d, 1.4), (modal(0.45, 165, PLATE, 13), d, 0.5), (click(0.05, 1300, 100), d, 0.6), (click(0.03, 2300, 160), d + 0.16, 0.5))


@sound(1, -17)
def Alarm():
    a = lambda f: drive(tone(0.32, (0, f), (0.12, f * 1.04), (1, f), shape='saw', detune=0.005), 1.3) * hump(0.32, 0.1, 1, 0.6)
    return verb(lp(mix((a(392), 0, 0.5), (a(311), 0.36, 0.5), (a(392), 0.72, 0.5), (a(311), 1.08, 0.5)), 3200), 0.7, 0.3)


@sound(1, -19)
def Unlock(): return verb(mix((click(0.04, 1700, 130), 0, 0.8), (thud(0.12, 170, 80, 32), 0, 0.7), (modal(0.5, 659, BELL, 9), 0.09, 0.4), (modal(0.6, 988, BELL, 8), 0.19, 0.4)), 0.6, 0.3)


@sound(1, -19)
def PuzzleTone(): return verb(mix((modal(0.7, 523, BELL, 7), 0, 0.6), (tone(0.5, (0, 523), (1, 523)) * decay(0.5, 6), 0, 0.3)), 0.6, 0.3)


@sound(1, -18)
def PuzzleGood(): return verb(mix((modal(0.7, 659, BELL, 7), 0, 0.6), (modal(0.5, 1318, (1, 2), 9), 0.04, 0.35), (click(0.02, 4000, 300), 0, 0.3)), 0.6, 0.3)


@sound(1, -18)
def PuzzleWrong():
    b = lambda f: lp(drive(tone(0.24, (0, f), (1, f * 0.96), shape='saw', detune=0.018), 1.6), 1500) * hump(0.24, 0.08, 1, 0.8)
    return mix((b(147), 0, 0.6), (b(110), 0.2, 0.7), (thud(0.2, 100, 48, 18), 0.2, 0.7))


@sound(1, -16)
def PuzzleSolved():
    n = [(modal(1.1, f, BELL, 5), 0.09 * i, 0.4) for i, f in enumerate((523, 659, 784, 1047, 1319))]
    return verb(mix(*n, (tone(1.0, (0, 131), (1, 131), detune=0.003) * hump(1.0, 0.3), 0.1, 0.25), (air(0.9, (0, 1000), (1, 7500), width=0.6) * hump(0.9, 0.5), 0, 0.2)), 1.1, 0.4)


@sound(2, -20)
def PrismTurn(): return mix((grains(0.2, 6, lambda: click(0.02, 1700, 260)), 0, 0.7), (tone(0.22, (0, 260), (1, 340), shape='tri') * hump(0.22, 0.4), 0, 0.2), (modal(0.4, u(2050, 2150), GLASS, 14), 0.18, 0.4), (thud(0.06, 220, 130, 60), 0.18, 0.6))


@sound(1, -19)
def Switch(): return mix((click(0.04, 1500, 140), 0, 1), (thud(0.08, 230, 120, 50), 0, 0.8), (tone(0.3, (0, 240), (0.3, 480), (1, 490), detune=0.004) * hump(0.3, 0.25), 0.05, 0.3), (modal(0.25, 980, (1, 2), 16), 0.12, 0.3))


@sound(1, -19)
def PickUp(): return mix((modal(0.15, 430, METAL, 40), 0, 0.5), (click(0.03, 2300, 180), 0, 0.6), (tone(0.4, (0, 330), (1, 990), detune=0.005) * hump(0.4, 0.5), 0.04, 0.3), (modal(0.3, 1320, BELL, 13), 0.22, 0.3))


@sound(1, -16)
def Socket(): return verb(mix((thud(0.18, 180, 62, 24), 0, 1.1), (modal(0.3, 260, METAL, 20), 0, 0.5), (click(0.05, 1500, 110), 0, 0.8), (tone(0.9, (0, 70), (0.5, 210), (1, 220), shape='saw', detune=0.006) * hump(0.9, 0.5), 0.12, 0.35), (modal(0.5, 880, BELL, 9), 0.55, 0.3)), 0.6, 0.25)


@sound(2, -19)
def Crumble(): return mix((grains(0.7, 34, lambda: pebble((350, 2200), 80), lambda: R.random() ** 1.4), 0, 0.9), (lp(R.standard_normal(N(0.7)), 260) * hump(0.7, 0.2) * 0.9, 0, 1), (thud(0.2, 90, 45, 18), 0, 0.7))


@sound(1, -19)
def FallBack(): return verb(mix((air(0.5, (0, 4500), (1, 500), width=0.6) * hump(0.5, 0.75), 0, 0.8), (tone(0.5, (0, 900), (1, 180), detune=0.008) * hump(0.5, 0.7), 0, 0.4), (thud(0.14, 130, 60, 26), 0.45, 0.7)), 0.5, 0.3)


@sound(1, -24)
def LaserHazard(): return mix((drive(tone(0.4, (0, 60), (0.1, 118), (1, 120), shape='saw', detune=0.008), 1.6) * hump(0.4, 0.08, 1, 1), 0, 0.5), (air(0.3, (0, 7000), (1, 4200), width=0.35) * decay(0.3, 9), 0, 0.5), (click(0.03, 3200, 170), 0, 0.5))


# ---------- 일반 적 ----------

@sound(1, -20)
def EnemySpawn():
    d = 0.7
    return verb(mix((air(d, (0, 300), (0.7, 2600), (1, 900), width=0.7) * hump(d, 0.7), 0, 0.8), (tone(d, (0, 70), (0.7, 260), (1, 90), detune=0.02) * hump(d, 0.7), 0, 0.5), (thud(0.2, 130, 50, 18), 0.48, 0.8)), 0.6, 0.35)


@sound(2, -20)
def DroneCharge():
    d = 0.95
    wob = 1 - 0.45 * (0.5 + 0.5 * np.sin(2 * np.pi * np.cumsum(curve(d, (0, 7), (1, 34))) / SR))
    return mix((tone(d, (0, 340), (1, 1250), shape='tri', detune=0.006) * wob * hump(d, 0.93, 1.3, 1), 0, 0.5), (tone(d, (0, 85), (1, 170), shape='saw') * hump(d, 0.93, 1, 1), 0, 0.2), (click(0.03, 2400, 160), 0, 0.4), (modal(0.1, 1750, (1, 2), 50), 0.0, 0.3))


@sound(2, -17)
def DroneShot(): return mix((tone(0.3, (0, 1500), (0.3, 420), (1, 170), detune=0.01) * decay(0.3, 13), 0, 0.7), (air(0.2, (0, 4500), (1, 700)) * decay(0.2, 20), 0, 0.7), (thud(0.14, 220, 80, 26), 0, 0.8))


@sound(2, -16)
def DroneDeath():
    # 전기가 튀고, 회전이 꺼지며 떨어져 터진다
    z = grains(0.5, 18, lambda: hp(R.standard_normal(N(0.02)), 3000) * decay(0.02, 180) * u(0.2, 0.8))
    return verb(mix((z, 0, 0.7), (tone(0.62, (0, 900), (1, 90), shape='saw', vib=0.05, rate=23) * hump(0.62, 0.05, 1, 0.7), 0, 0.35), (thud(0.4, 130, 38, 10), 0.6, 1.4), (air(0.4, (0, 2600), (1, 260), width=1.1) * decay(0.4, 9), 0.6, 1.1), (modal(0.5, 340, METAL, 11), 0.62, 0.4), (grains(0.5, 12, lambda: pebble((900, 3600), 60)), 0.66, 0.5)), 0.5, 0.2)


@sound(3, -19)
def LurkerGrowl():
    d = u(0.55, 0.7)
    return voice(d, [(0, u(78, 92)), (0.4, u(115, 135)), (1, 70)], [(0, 380, 900, 2300), (0.45, 640, 1250, 2700), (1, 420, 850, 2300)], 0.9, 0.5, 3) * hump(d, 0.4, 1, 1.1)


@sound(2, -18)
def LurkerSwing(): return mix((air(0.26, (0, 700), (0.45, 2900), (1, 700), width=0.5) * hump(0.26, 0.45), 0, 1), (voice(0.24, [(0, 150), (1, 95)], [(0, 680, 1300, 2700), (1, 500, 1000, 2400)], 0.8, 0.6, 3) * hump(0.24, 0.25), 0.02, 0.35))


@sound(3, -16)
def LurkerDeath():
    d = u(0.8, 1.0)
    return verb(mix((voice(d, [(0, u(150, 180)), (0.25, u(190, 215)), (1, 58)], [(0, 700, 1300, 2700), (0.4, 600, 1100, 2500), (1, 330, 750, 2200)], 0.9, 0.6, 2.6) * hump(d, 0.15, 1, 1.2), 0, 0.8), (thud(0.22, 105, 48, 18), 0.62, 1), (air(0.2, (0, 900), (1, 350)) * decay(0.2, 20), 0.62, 0.6)), 0.5, 0.2)


@sound(2, -20)
def CrawlerHiss():
    d = 0.62
    cl = grains(d, 24, lambda: modal(0.02, u(1900, 3200), (1, 1.6), 230), lambda: R.random() ** 0.8)
    return mix((air(d, (0, 3800), (0.7, 6200), (1, 4600), width=0.45) * hump(d, 0.7), 0, 0.8), (cl, 0, 0.8), (voice(d, [(0, 60), (1, 120)], [(0, 900, 2000, 3400), (1, 1200, 2500, 3800)], 1, 0.6, 2) * hump(d, 0.8), 0, 0.3))


@sound(1, -19)
def CrawlerLeap(): return mix((voice(0.34, [(0, 260), (0.4, 420), (1, 240)], [(0, 1100, 2300, 3600), (1, 900, 1900, 3200)], 0.7, 0.7, 2.4) * hump(0.34, 0.3), 0, 0.6), (air(0.34, (0, 800), (0.5, 2600), (1, 900), width=0.6) * hump(0.34, 0.5), 0, 0.8), (grains(0.08, 6, lambda: click(0.015, u(1800, 3500), 300)), 0, 0.7))


@sound(2, -17)
def CrawlerLand(): return mix((thud(0.24, 125, 48, 17), 0, 1.2), (grains(0.12, 9, lambda: pebble((900, 3000), 120)), 0, 0.8), (modal(0.25, 1250, GLASS, 26), 0, 0.25), (air(0.2, (0, 1600), (1, 400)) * decay(0.2, 22), 0, 0.7))


@sound(2, -16)
def CrawlerDeath():
    d = 0.55
    return verb(mix((voice(d, [(0, 420), (0.3, 520), (1, 150)], [(0, 1300, 2600, 3900), (1, 800, 1700, 3000)], 0.9, 0.6, 2.4) * hump(d, 0.15), 0, 0.6), (grains(0.6, 30, lambda: pebble((1600, 6000), 60), lambda: R.random() ** 1.6), 0.4, 0.9), (modal(0.7, 1400, GLASS, 9), 0.4, 0.4), (thud(0.2, 140, 55, 18), 0.4, 0.8)), 0.6, 0.25)


@sound(3, -31)
def Skitter(): return mix((modal(0.03, u(1500, 2300), (1, 1.6, 2.7), 160), 0, 0.6), (click(0.02, u(2200, 3400), 350), 0, 0.6))


@sound(1, -17)
def WardenRaise():
    d = 0.95
    return verb(mix((tone(d, (0, 55), (1, 88), shape='saw', detune=0.012) * hump(d, 0.85, 1, 1), 0, 0.6), (air(d, (0, 220), (1, 900), width=0.7) * hump(d, 0.85), 0, 0.6), (grains(d, 18, lambda: pebble((400, 1600), 90)), 0, 0.4), (tone(d, (0, 220), (1, 330), vib=0.01) * hump(d, 0.8), 0, 0.18)), 0.6, 0.3)


@sound(1, -13)
def WardenSlam(): return verb(mix((thud(0.6, 100, 30, 7.5), 0, 1.6), (air(0.35, (0, 1900), (1, 180), width=1.1) * decay(0.35, 13), 0, 1.1), (grains(0.7, 26, lambda: pebble((400, 2400), 70), lambda: R.random() ** 1.8), 0.03, 0.8), (modal(0.5, 720, GLASS, 13), 0, 0.2)), 0.8, 0.3, 2500)


@sound(1, -16)
def WardenShot(): return verb(mix(*[(tone(0.34, (0, f * 2.4), (1, f)) * decay(0.34, 11), 0.018 * i, 0.4) for i, f in enumerate((196, 247, 294, 370, 440))], (thud(0.2, 170, 60, 19), 0, 1), (air(0.25, (0, 5000), (1, 900)) * decay(0.25, 16), 0, 0.6)), 0.6, 0.3)


@sound(1, -14)
def WardenDeath():
    return verb(mix((voice(1.0, [(0, 105), (0.3, 120), (1, 45)], [(0, 420, 900, 2100), (1, 260, 600, 1800)], 0.7, 0.4, 2.5) * hump(1.0, 0.2), 0, 0.6), (modal(1.1, 520, GLASS, 5), 0.7, 0.35), (grains(0.9, 44, lambda: pebble((700, 5200), 55), lambda: R.random() ** 1.7), 0.7, 1), (thud(0.6, 95, 34, 8), 0.7, 1.3)), 0.9, 0.3)


# ---------- 하수인 공통 ----------

@sound(3, -23)
def HeavyStep(): return mix((thud(0.32, 78, 34, 13), 0, 1.4), (air(0.18, (0, 700), (1, 200)) * decay(0.18, 24), 0, 0.7), (grains(0.22, 7, lambda: pebble((400, 1500), 110)), 0.03, 0.4))


@sound(3, -22)
def HeavyStepMetal(): return mix((thud(0.32, 84, 36, 13), 0, 1.4), (modal(0.4, u(120, 140), PLATE, 15), 0, 0.5), (click(0.05, 900, 100), 0, 0.5), (air(0.24, (0, 3500), (1, 1800), width=0.5) * hump(0.24, 0.3), 0.12, 0.16))


@sound(1, -13)
def BossStagger():
    return verb(mix((thud(0.7, 120, 30, 6), 0, 1.4), (tone(0.9, (0, 700), (1, 60), detune=0.015) * decay(0.9, 4), 0, 0.5), (modal(0.9, 310, BELL, 6), 0, 0.4), (air(0.6, (0, 4000), (1, 250), width=1) * decay(0.6, 7), 0, 0.8), (grains(0.8, 20, lambda: pebble((500, 3000), 70), lambda: R.random() ** 1.5), 0.05, 0.5)), 0.9, 0.35)


@sound(2, -18)
def BlastGround(): return mix((thud(0.42, 115, 38, 10), 0, 1.4), (air(0.3, (0, 1500), (1, 220), width=1.1) * decay(0.3, 14), 0, 1), (grains(0.45, 15, lambda: pebble((450, 2400), 85), lambda: R.random() ** 1.6), 0.03, 0.7))


@sound(1, -13)
def Explosion(): return verb(mix((thud(0.9, 110, 26, 5), 0, 1.7), (drive(air(0.8, (0, 2400), (0.2, 900), (1, 130), width=1.4), 2) * decay(0.8, 5.5), 0, 1), (grains(0.9, 24, lambda: pebble((400, 2600), 55), lambda: R.random() ** 1.3), 0.08, 0.6)), 1.0, 0.35, 2200)


# ---------- 루브라: 드릴과 바위 ----------

@sound(1, -17)
def DrillRev():
    d = 1.0
    r = curve(d, (0, 40), (0.7, 165), (1, 150))
    am = 0.55 + 0.45 * np.sign(np.sin(2 * np.pi * np.cumsum(r * 0.5) / SR))
    return mix((drive(tone(d, (0, 80), (0.7, 330), (1, 300), shape='saw', detune=0.012), 2.2) * am * hump(d, 0.7, 0.7, 1), 0, 0.5), (air(d, (0, 900), (0.7, 3200), (1, 2600), width=0.5) * am * hump(d, 0.7, 0.8, 1), 0, 0.5), (modal(0.3, 310, METAL, 20), 0, 0.2))


@sound(1, -14)
def DrillBurst(): return verb(mix((thud(0.5, 120, 34, 8.5), 0, 1.5), (drive(tone(0.5, (0, 360), (1, 190), shape='saw', detune=0.014), 2) * decay(0.5, 5), 0, 0.35), (grains(0.8, 36, lambda: pebble((350, 2600), 70), lambda: R.random() ** 1.5), 0, 1), (air(0.4, (0, 1500), (1, 250), width=1.1) * decay(0.4, 9), 0, 0.9)), 0.6, 0.25, 2600)


@sound(1, -15)
def DrillThrust(): return mix((air(0.36, (0, 500), (0.4, 2400), (1, 600), width=0.7) * hump(0.36, 0.35), 0, 1), (drive(tone(0.4, (0, 260), (0.4, 420), (1, 210), shape='saw', detune=0.014), 2) * hump(0.4, 0.3), 0, 0.45), (thud(0.25, 130, 50, 15), 0.06, 0.8))


@sound(1, -14)
def RockCrash(): return verb(mix((thud(0.6, 105, 32, 8), 0, 1.6), (grains(1.0, 48, lambda: pebble((280, 2000), 60), lambda: R.random() ** 1.7), 0, 1.1), (lp(R.standard_normal(N(0.6)), 420) * decay(0.6, 8), 0, 0.8)), 0.7, 0.25, 2200)


@sound(2, -20)
def RockLift(): return mix((lp(R.standard_normal(N(0.8)), 200) * hump(0.8, 0.5) * 1.4, 0, 1), (grains(0.8, 22, lambda: pebble((350, 1900), 80)), 0, 0.8), (tone(0.8, (0, 52), (1, 84), detune=0.02) * hump(0.8, 0.6), 0, 0.5))


@sound(1, -14)
def BeastRoar():
    d = 1.25
    f = [(0, 340, 800, 2100), (0.3, 620, 1150, 2500), (1, 330, 720, 2000)]
    return verb(mix((voice(d, [(0, 62), (0.3, 98), (1, 48)], f, 0.95, 0.45, 3.4) * hump(d, 0.3, 0.8, 1), 0, 0.8), (voice(d, [(0, 93), (0.3, 141), (1, 70)], f, 0.9, 0.3, 3) * hump(d, 0.35, 0.9, 1), 0, 0.35)), 0.9, 0.3, 3000)


@sound(2, -16)
def ClawRip(): return mix(*[(air(0.24, (0, 1000), (0.4, 3600), (1, 1100), width=0.4) * hump(0.24, 0.4), 0.028 * i, 0.7) for i in range(3)], (modal(0.2, 1900, METAL, 30), 0.09, 0.15), (thud(0.14, 150, 70, 28), 0.08, 0.5))


# ---------- 이그니스: 쇳물과 망치 ----------

@sound(1, -17)
def ForgeWind():
    d = 0.75
    return mix((modal(0.7, 92, PLATE, 5), 0, 0.35), (tone(d, (0, 64), (1, 128), shape='saw', detune=0.01) * hump(d, 0.85), 0, 0.45), (air(d, (0, 500), (1, 2400), width=0.7) * hump(d, 0.88), 0, 0.7), (grains(d, 10, lambda: modal(0.08, u(240, 420), METAL, 60)), 0, 0.35))


@sound(2, -15)
def ForgePunch(): return mix((air(0.34, (0, 260), (0.4, 1200), (1, 300), width=0.7) * hump(0.34, 0.4), 0, 1.2), (modal(0.4, 150, PLATE, 12), 0.1, 0.4), (thud(0.3, 110, 42, 13), 0.1, 1.1), (air(0.3, (0, 4200), (1, 2000), width=0.5) * decay(0.3, 12), 0.1, 0.35))


@sound(1, -14)
def LavaErupt():
    bub = grains(0.9, 22, lambda: tone(0.09, (0, u(90, 190)), (1, u(260, 480))) * hump(0.09, 0.4) * u(0.3, 1))
    return verb(mix((thud(0.6, 95, 32, 8), 0, 1.3), (air(1.0, (0, 600), (0.2, 2200), (1, 700), width=1) * hump(1.0, 0.12, 1, 1.4), 0, 1), (bub, 0.05, 0.5), (grains(0.8, 40, lambda: click(0.015, u(2200, 6000), 380) * u(0.1, 0.8)), 0.1, 0.5)), 0.6, 0.2)


@sound(2, -18)
def LavaLob(): return mix((thud(0.25, 190, 70, 17), 0, 1.1), (air(0.45, (0, 1400), (1, 420), width=0.7) * decay(0.45, 7), 0, 0.9), (grains(0.35, 14, lambda: click(0.015, u(2200, 5000), 380) * u(0.1, 0.8)), 0.03, 0.5))


@sound(1, -13)
def ForgeRoar():
    d = 1.3
    return verb(mix((voice(d, [(0, 46), (0.3, 68), (1, 38)], [(0, 260, 640, 1700), (0.35, 420, 880, 2100), (1, 240, 560, 1600)], 0.8, 0.35, 4) * hump(d, 0.3, 0.8, 1), 0, 0.8), (modal(1.2, 98, PLATE, 3.4), 0, 0.4), (air(d, (0, 900), (0.3, 3000), (1, 900), width=0.7) * hump(d, 0.3), 0, 0.4)), 0.9, 0.3, 2800)


# ---------- 글라시아: 얼음 ----------

@sound(1, -17)
def IceCharge():
    d = 1.7
    return verb(mix((tone(d, (0, 392), (1, 784), vib=0.006, detune=0.004) * hump(d, 0.9), 0, 0.35), (tone(d, (0, 587), (1, 1175), vib=0.008) * hump(d, 0.93), 0, 0.2), (air(d, (0, 2500), (1, 8000), width=0.4) * hump(d, 0.92), 0, 0.5), (grains(d, 40, lambda: modal(0.05, u(2500, 6500), (1, 2.3), 90) * u(0.1, 0.7), lambda: R.random() ** 0.6), 0, 0.5)), 0.9, 0.4, 8000)


@sound(1, -14)
def IceBeam():
    d = 1.3
    return verb(mix((drive(tone(d, (0, 1100), (0.1, 520), (1, 480), shape='saw', detune=0.007), 1.4) * hump(d, 0.05, 1, 0.8), 0, 0.35), (air(d, (0, 7500), (1, 4500), width=0.5) * hump(d, 0.05, 1, 0.9), 0, 0.8), (thud(0.4, 140, 45, 10), 0, 1), (modal(0.9, 1568, GLASS, 6), 0, 0.3)), 0.9, 0.3, 8000)


@sound(1, -18)
def IceBlink(): return verb(mix((grains(0.4, 26, lambda: modal(0.06, u(2200, 7000), (1, 2.3), 80) * u(0.1, 1), lambda: R.random() ** 1.5), 0, 0.8), (air(0.45, (0, 6500), (1, 900), width=0.5) * hump(0.45, 0.2), 0, 0.8), (tone(0.4, (0, 1568), (1, 392)) * hump(0.4, 0.15), 0, 0.2)), 0.8, 0.4, 8000)


@sound(3, -17)
def IceShatter(): return mix((grains(0.5, 30, lambda: modal(0.08, u(1700, 7500), (1, 2.32, 4.2), 60) * u(0.1, 1), lambda: R.random() ** 2), 0, 1), (click(0.05, 3500, 110), 0, 1), (thud(0.14, 200, 80, 28), 0, 0.8), (modal(0.4, u(1300, 1600), GLASS, 14), 0, 0.3))


@sound(1, -17)
def IceSing():
    d = 1.6
    return verb(mix(*[(tone(d, (0, f), (0.5, f * 1.02), (1, f), vib=0.008, rate=5) * hump(d, 0.4), 0.05 * i, 0.25) for i, f in enumerate((466, 698, 932, 1397))], (air(d, (0, 3000), (1, 6000), width=0.4) * hump(d, 0.5), 0, 0.3)), 1.4, 0.6, 7000)


@sound(1, -19)
def Frost(): return mix((air(0.9, (0, 5500), (1, 2600), width=0.6) * hump(0.9, 0.2), 0, 0.7), (grains(0.9, 60, lambda: click(0.012, u(3000, 9000), 480) * u(0.1, 1), lambda: R.random() ** 1.2), 0, 0.9), (tone(0.8, (0, 620), (1, 310), vib=0.01) * hump(0.8, 0.2), 0, 0.15))


# ---------- 염동력 ----------

@sound(1, -18)
def PsyLift():
    d = 0.95
    return verb(mix((tone(d, (0, 98), (1, 233), detune=0.02) * hump(d, 0.6), 0, 0.5), (tone(d, (0, 294), (1, 466), vib=0.03, rate=8, detune=0.012) * hump(d, 0.6), 0, 0.25), (air(d, (0, 260), (1, 1100), width=0.6) * hump(d, 0.6), 0, 0.6)), 0.7, 0.4)


@sound(2, -16)
def PsyThrow(): return mix((air(0.42, (0, 350), (0.35, 1500), (1, 400), width=0.7) * hump(0.42, 0.3), 0, 1.2), (tone(0.35, (0, 420), (1, 110), detune=0.018) * decay(0.35, 9), 0, 0.5), (thud(0.2, 150, 62, 20), 0, 0.8))


@sound(1, -20)
def SpearHum():
    d = 0.8
    return verb(mix((modal(0.8, 1244, METAL, 6), 0, 0.3), (tone(d, (0, 622), (1, 932), vib=0.012, detune=0.005) * hump(d, 0.7), 0, 0.3), (air(d, (0, 2200), (1, 5000), width=0.4) * hump(d, 0.75), 0, 0.4)), 0.7, 0.4)


@sound(3, -18)
def SpearThrow(): return mix((air(0.22, (0, 2200), (0.35, 5600), (1, 1600), width=0.4) * hump(0.22, 0.3), 0, 1), (modal(0.25, u(1500, 1800), METAL, 22), 0.02, 0.25), (tone(0.2, (0, 1400), (1, 500)) * decay(0.2, 16), 0, 0.2))


@sound(1, -15)
def PsyGrip():
    d = 1.2
    return verb(mix((tone(d, (0, 60), (0.2, 92), (1, 80), shape='saw', detune=0.03) * hump(d, 0.25, 1, 0.8), 0, 0.5), (tone(d, (0, 700), (0.2, 311), (1, 330), vib=0.04, rate=11, detune=0.02) * hump(d, 0.2, 1, 0.8), 0, 0.3), (air(d, (0, 2000), (0.2, 500), (1, 800), width=0.6) * hump(d, 0.2), 0, 0.6), (thud(0.25, 130, 45, 15), 0.05, 1)), 0.6, 0.3)


@sound(1, -14)
def GripBreak(): return verb(mix((modal(0.8, 932, GLASS, 8), 0, 0.5), (click(0.06, 2500, 90), 0, 1), (thud(0.35, 180, 50, 13), 0, 1.1), (tone(0.5, (0, 1500), (1, 200), detune=0.012) * decay(0.5, 8), 0, 0.4), (grains(0.4, 16, lambda: pebble((1500, 5000), 80)), 0.02, 0.5)), 0.7, 0.35)


# ---------- 베르디아: 덩굴 ----------

@sound(1, -18)
def ThornHiss():
    d = 0.6
    return mix((air(d, (0, 2800), (0.7, 5200), (1, 3500), width=0.5) * hump(d, 0.6), 0, 0.8), (grains(d, 26, lambda: click(0.018, u(900, 2600), 260) * u(0.2, 1)), 0, 0.7), (tone(d, (0, 180), (1, 300), shape='tri', vib=0.03, rate=17) * hump(d, 0.7), 0, 0.25))


@sound(2, -15)
def VineSlash(): return mix((air(0.26, (0, 900), (0.4, 4200), (1, 1200), width=0.5) * hump(0.26, 0.4), 0, 1.1), (grains(0.2, 14, lambda: click(0.012, u(2500, 6000), 420) * u(0.2, 1)), 0.06, 0.6), (modal(0.16, 640, (1, 1.8, 2.9), 40), 0.1, 0.25))


@sound(2, -15)
def VineCrack(): return mix((air(0.3, (0, 500), (0.8, 3800), (1, 2500), width=0.5) * hump(0.3, 0.85, 2, 1), 0, 0.8), (click(0.05, 3800, 130), 0.25, 1.6), (thud(0.12, 260, 90, 32), 0.25, 0.7), (air(0.2, (0, 3000), (1, 900)) * decay(0.2, 22), 0.25, 0.7))


@sound(2, -19)
def ThornGrow():
    # 흙을 가르고 줄기가 삐걱이며 솟는다
    creak = tone(0.4, (0, u(120, 160)), (1, u(260, 330)), shape='saw', vib=0.06, rate=27)
    return mix((lp(hp(creak, 300), 2200) * hump(0.4, 0.5), 0, 0.3), (grains(0.45, 22, lambda: pebble((500, 2200), 110)), 0, 0.8), (thud(0.16, 130, 60, 24), 0, 0.8), (air(0.35, (0, 1500), (1, 3500), width=0.6) * hump(0.35, 0.5), 0.03, 0.5))


@sound(1, -15)
def MatriarchCry():
    d = 1.1
    f = [(0, 620, 1500, 3000), (0.35, 850, 1800, 3300), (1, 520, 1200, 2700)]
    return verb(mix((voice(d, [(0, 310), (0.3, 540), (1, 240)], f, 0.45, 0.4, 2.2) * hump(d, 0.3), 0, 0.6), (voice(d, [(0, 208), (0.3, 361), (1, 160)], f, 0.7, 0.3, 2) * hump(d, 0.35), 0, 0.4)), 1.1, 0.45, 5000)


# ---------- 디스트로이어 ----------

@sound(1, -15)
def BossCharge():
    d = 1.05
    return verb(mix((tone(d, (0, 58), (1, 232), shape='saw', detune=0.012) * hump(d, 0.93), 0, 0.4), (tone(d, (0, 240), (1, 1480), detune=0.008) * hump(d, 0.95, 2), 0, 0.3), (air(d, (0, 500), (1, 5200), width=0.6) * hump(d, 0.95, 1.6), 0, 0.7)), 0.4, 0.2)


@sound(2, -15)
def BossSwing(): return mix((air(0.36, (0, 420), (0.42, 2100), (1, 420), width=0.7) * hump(0.36, 0.42), 0, 1.2), *[(air(0.2, (0, 1800), (0.4, 4300), (1, 1600), width=0.3) * hump(0.2, 0.4), 0.06 + 0.02 * i, 0.4) for i in range(3)], (thud(0.18, 120, 55, 22), 0.13, 0.5))


@sound(2, -12)
def MeteorImpact(): return verb(mix((thud(0.9, 105, 27, 5.5), 0, 1.7), (drive(air(0.5, (0, 1900), (1, 160), width=1.2), 1.6) * decay(0.5, 8), 0, 1), (grains(1.0, 36, lambda: pebble((300, 2300), 60), lambda: R.random() ** 1.5), 0.04, 0.9)), 0.9, 0.3, 2200)


@sound(2, -20)
def BossBullets(): return mix((tone(0.22, (0, 880), (1, 240), detune=0.014) * decay(0.22, 16), 0, 0.6), (tone(0.22, (0, 1320), (1, 330)) * decay(0.22, 20), 0.012, 0.3), (air(0.16, (0, 3800), (1, 900), width=0.7) * decay(0.16, 24), 0, 0.5), (thud(0.1, 200, 90, 36), 0, 0.5))


@sound(1, -16)
def BossVanish(): return verb(mix((air(0.5, (0, 500), (1, 6000), width=0.6) * hump(0.5, 0.85, 2, 1), 0, 0.9), (tone(0.5, (0, 130), (1, 1040), detune=0.015) * hump(0.5, 0.85, 2, 1), 0, 0.4), (thud(0.14, 90, 50, 28), 0.42, 0.8)), 0.6, 0.35)


@sound(1, -14)
def BossAppear(): return verb(mix((thud(0.5, 150, 36, 9), 0.1, 1.4), (air(0.5, (0, 5000), (1, 350), width=0.7) * hump(0.5, 0.2), 0, 0.9), (tone(0.5, (0, 900), (1, 70), detune=0.015) * hump(0.5, 0.18), 0, 0.5)), 0.7, 0.35)


@sound(2, -14)
def BossPain():
    d = 0.8
    return verb(voice(d, [(0, 110), (0.2, 190), (1, 62)], [(0, 520, 1100, 2500), (0.25, 820, 1500, 2900), (1, 380, 800, 2100)], 0.9, 0.5, 3.2) * hump(d, 0.18, 0.8, 1.1), 0.8, 0.35)


@sound(1, -12)
def BossDeath():
    d = 2.4
    f = [(0, 480, 1050, 2500), (0.2, 780, 1450, 2900), (0.6, 520, 1000, 2400), (1, 260, 620, 1800)]
    return verb(mix((voice(d, [(0, 120), (0.15, 205), (0.5, 120), (1, 34)], f, 0.95, 0.5, 3.4) * hump(d, 0.14, 0.8, 1), 0, 0.8), (tone(d, (0, 520), (1, 34), detune=0.02) * hump(d, 0.1), 0, 0.35), (thud(1.0, 90, 26, 4.5), 1.7, 1.3), (grains(1.2, 40, lambda: pebble((400, 4200), 60), lambda: R.random() ** 1.6), 1.7, 0.6)), 1.5, 0.4, 3500)


@sound(2, -17)
def OrbBurst(): return mix((thud(0.3, 170, 48, 14), 0, 1.1), (tone(0.34, (0, 1100), (1, 180), detune=0.02) * decay(0.34, 11), 0, 0.5), (air(0.26, (0, 4200), (1, 500), width=0.9) * decay(0.26, 16), 0, 0.8))


# ---------- 시간 ----------

@sound(1, -17)
def TimeSupport():
    # 거꾸로 감기는 바람 끝에 시계가 한 번 맞물린다
    d = 0.6
    return verb(mix((air(d, (0, 500), (1, 4800), width=0.5) * hump(d, 0.93, 2.4, 1), 0, 0.8), (tone(d, (0, 150), (1, 600), detune=0.012) * hump(d, 0.93, 2, 1), 0, 0.35), (click(0.03, 2600, 180), d - 0.03, 0.9), (modal(0.6, 1047, BELL, 9), d - 0.03, 0.4), (thud(0.16, 150, 65, 24), d - 0.03, 0.7)), 0.7, 0.35)


@sound(2, -23)
def GhostFire(): return verb(mix((tone(0.16, (0, 1700), (1, 360), detune=0.012) * decay(0.16, 24), 0, 0.6), (air(0.14, (0, 5200), (1, 1500), width=0.6) * decay(0.14, 28), 0, 0.6)), 0.35, 0.45, 7000)


@sound(1, -18)
def ShardVolley(): return verb(mix(*[(modal(0.35, f, GLASS, 13), 0.03 * i, 0.3) for i, f in enumerate((880, 1109, 1397, 1760, 2217))], (air(0.35, (0, 1800), (1, 6500), width=0.5) * hump(0.35, 0.6), 0, 0.6)), 0.6, 0.35, 8000)


@sound(3, -20)
def ShardHit(): return mix((modal(0.35, u(1700, 2300), GLASS, 16), 0, 0.6), (click(0.03, 4500, 220), 0, 0.8), (thud(0.07, 260, 130, 50), 0, 0.5))


@sound(1, -15)
def CrystalBreak(): return verb(mix((click(0.06, 3000, 90), 0, 1.2), (modal(0.9, 1175, GLASS, 7), 0, 0.5), (grains(0.8, 44, lambda: modal(0.09, u(1500, 7000), (1, 2.3, 4.2), 50) * u(0.1, 1), lambda: R.random() ** 1.9), 0, 1), (thud(0.3, 170, 50, 14), 0, 1)), 0.8, 0.3, 8000)


@sound(1, -19)
def CrystalGrow():
    d = 0.9
    return verb(mix((grains(d, 34, lambda: modal(0.07, u(1400, 5200), (1, 2.3), 60) * u(0.1, 0.8), lambda: R.random() ** 0.6), 0, 0.7), (tone(d, (0, 294), (1, 587), detune=0.006) * hump(d, 0.85), 0, 0.35), (modal(0.6, 1175, GLASS, 9), d - 0.1, 0.35)), 0.7, 0.35, 7000)


# ---------- 항해 ----------

@sound(1, -14)
def EngineBoost():
    d = 2.0
    return verb(mix((lp(R.standard_normal(N(d)), 320) * hump(d, 0.35, 1.5, 1), 0, 1.6), (tone(d, (0, 38), (0.4, 92), (1, 72), shape='saw', detune=0.012) * hump(d, 0.4), 0, 0.5), (air(d, (0, 500), (0.4, 2600), (1, 800), width=0.8) * hump(d, 0.38), 0, 0.6)), 0.8, 0.25, 2500)


@sound(1, -16)
def DriveCharge():
    d = 1.8
    return mix((tone(d, (0, 60), (1, 480), shape='saw', detune=0.01) * hump(d, 0.96, 1.5, 1), 0, 0.35), (tone(d, (0, 240), (1, 1920), detune=0.007) * hump(d, 0.96, 2, 1), 0, 0.25), (air(d, (0, 400), (1, 7000), width=0.6) * hump(d, 0.96, 2, 1), 0, 0.7))


@sound(1, -12)
def JumpDrive(): return verb(mix((thud(1.2, 130, 24, 4), 0, 1.6), (air(1.3, (0, 7000), (0.3, 1600), (1, 220), width=1) * decay(1.3, 3.2), 0, 1.1), (tone(1.2, (0, 2400), (0.4, 300), (1, 48), detune=0.02) * decay(1.2, 3.5), 0, 0.5)), 1.4, 0.4, 5000)


# ---------- 굽기 ----------

def loud(x):
    w = N(0.05)
    p = np.convolve(hp(x, 60) ** 2, np.ones(w) / w, 'same')
    return 10 * np.log10(p.max() + 1e-12)


def main():
    global R
    os.makedirs(OUT, exist_ok=True)
    want = sys.argv[1:]
    total = 0
    for name, (f, n, level) in SOUNDS.items():
        if want and not any(w.lower() in name.lower() for w in want): continue
        for i in range(n):
            R = np.random.default_rng(zlib.crc32(f'{name}{i}'.encode()))
            x = f()
            x = x - np.mean(x)
            x = x * 10 ** ((level - loud(x)) / 20)
            # 드문 뾰족한 끝은 눌러 담는다
            x = np.where(np.abs(x) > 0.7, np.sign(x) * (0.7 + 0.28 * np.tanh((np.abs(x) - 0.7) / 0.28)), x)
            end = np.nonzero(np.abs(x) > 6e-4)[0]
            x = x[:end[-1] + 1] if len(end) else x
            k = min(len(x), N(0.02))
            x[-k:] *= np.linspace(1, 0, k)
            assert np.all(np.isfinite(x)), name
            wavfile.write(os.path.join(OUT, f'{name}_{i + 1}.wav'), SR, (x * 32767).astype(np.int16))
            total += 1
    print(total, 'files')


if __name__ == '__main__':
    main()
