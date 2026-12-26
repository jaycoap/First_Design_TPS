"""상황별 효과음을 합성해 Assets/Resources/Sounds/Sfx 에 WAV로 굽는다.

    python -X utf8 make_sfx.py            전부 다시 만든다
    python -X utf8 make_sfx.py Step Door  이름에 Step이나 Door가 든 것만

적의 공격음은 Tools/src 의 녹음을 재료로 쓰고, 나머지는 모두 합성한다. 파일 이름은 enum Sfx 의 이름과 같고, 뒤의 _1, _2 …는 번갈아 나는 변주다.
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


# ---------- 녹음 재료 ----------
# Tools/src 의 WAV는 Resources/Sounds 에 있는 실제 음원(괴물 울음·휘두르는 바람·폭음)을 옮긴 것이다.
# 적의 공격음은 맑은 전자음 대신 이 녹음을 늦추고 찢어 뼈대로 쓴다.

_REAL = {}


def real(name, speed=1.0, start=0.0, dur=None):
    """녹음을 speed배로 재생한 것. speed는 숫자나 (시각 0~1, 배속)의 목록이고, dur는 결과의 길이(초)."""
    if name not in _REAL:
        sr, x = wavfile.read(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'src', name + '.wav'))
        assert sr == SR
        _REAL[name] = x / 32768.0
    x = _REAL[name]
    s = np.full(N(dur or (len(x) / SR - start) / speed), speed, float) if np.isscalar(speed) else curve(dur, *speed)
    at = start * SR + np.cumsum(s) - s[0]
    y = np.interp(at, np.arange(len(x)), x, right=0.0)
    k = min(N(0.004), len(y))
    y[:k] *= np.linspace(0, 1, k)
    return y / (np.max(np.abs(y)) + 1e-9)


def rasp(d, rate, depth=0.7):
    """목이 갈리는 떨림 — 고르지 않은 빠르기로 여닫힌다."""
    w = lp(R.standard_normal(N(d)), 18)
    ph = np.cumsum(rate * (1 + 0.35 * w / (np.std(w) + 1e-9))) / SR
    return 1 - depth * (0.5 + 0.5 * np.sin(2 * np.pi * ph)) ** 2


def snarl(d, speed, start=0.3, rough=30, k=4.0, low=0.6, spit=0.25, bright=5200):
    """짐승의 으르렁거림: 늦춘 울음 + 한 옥타브 아래 + 갈리는 떨림 + 침 튀는 숨."""
    pts = [(0, speed), (1, speed)] if np.isscalar(speed) else speed
    a = real('alien', pts, start, d)
    b = real('alien', [(t, s * 0.52) for t, s in pts], start + 0.05, d)
    x = a * rasp(d, rough) + b * low * rasp(d, rough * 0.6, 0.5)
    env = np.sqrt(lp(x ** 2, 25).clip(0))
    x = x + air(d, (0, 2600), (1, 1700), width=0.9) * env / (env.max() + 1e-9) * spit * 3
    return lp(hp(drive(x, k), 55), bright)


def swipe(d, speed=1.0, name='whoosh1', start=0.18, k=2.2):
    """무거운 것을 휘두르는 바람."""
    return drive(real(name, speed, start, d) * hump(d, 0.35, 0.8, 1.2), k)


def crack(k=3.0, d=0.05): return lp(drive(hp(R.standard_normal(N(d)), 500) * decay(d, 95, 0.0003), k), 6500)


def slam(d=0.7, weight=1.0, start=0.09, k=2.6):
    """바닥을 때리는 충격: 갈라지는 첫 소리 → 폭음 → 짓눌린 잡음."""
    return mix((crack(4), 0, 0.9), (drive(real('boom', 0.95 / weight, start, d), k) * decay(d, 5.5, 0.002), 0, 1.0), (thud(min(d, 0.5), 125 / weight, 34 / weight, 9), 0, 1.3),
               (drive(lp(R.standard_normal(N(0.25)), 1900), 3) * decay(0.25, 17), 0, 0.55))


def shred(d, count=16, f=(900, 4200)):
    """살이나 줄기가 찢기는 소리."""
    return grains(d, count, lambda: drive(air(u(0.012, 0.035), (0, u(*f)), (1, u(*f)), width=0.7), 4) * u(0.25, 1), lambda: R.random() ** 1.3)


def arc(d, dens=70, bright=2200):
    """전기가 물어뜯듯 튀는 소리."""
    z = grains(d, int(dens * d), lambda: hp(R.standard_normal(N(u(0.004, 0.02))), bright) * u(0.2, 1) ** 1.5)
    hum = np.sign(np.sin(2 * np.pi * 57 * T(d))) * lp(R.standard_normal(N(d)), 900)
    return drive(z + hum * 0.8, 3)


def burn(d, *pts, k=3.5, width=0.9):
    """찢어지는 불꽃·광선의 몸통 — 음정이 없는 거친 띠잡음."""
    return drive(air(d, *pts, width=width) * rasp(d, 47, 0.55), k)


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


@sound(2, -21)
def DroneCharge():
    # 톱니처럼 갈리며 차오른다 — 쏘기 직전이 가장 시끄럽다
    d = 0.95
    rate = np.cumsum(curve(d, (0, 9), (1, 52))) / SR
    gate = 0.35 + 0.65 * (np.sin(2 * np.pi * rate) > 0)
    return mix((drive(air(d, (0, 420), (1, 1900), width=0.5) * gate, 4) * hump(d, 0.95, 1.4, 1), 0, 0.8), (arc(d, 55) * hump(d, 0.95, 2.2, 1), 0, 0.6), (lp(tone(d, (0, 46), (1, 92), shape='saw', detune=0.03), 900) * hump(d, 0.93, 1, 1), 0, 0.5))


@sound(3, -16)
def DroneShot():
    return mix((crack(5, 0.04), 0, 1.1), (burn(0.24, (0, 3400), (0.25, 1300), (1, 420)) * decay(0.24, 15), 0, 1), (thud(0.2, 190, 52, 17), 0, 1.3), (arc(0.2, 90) * decay(0.2, 16), 0.015, 0.6), (real('boom', 1.7, 0.1, 0.2) * decay(0.2, 15), 0, 0.7))


@sound(2, -16)
def DroneDeath():
    # 전기가 튀고, 회전이 꺼지며 떨어져 터진다
    z = grains(0.5, 18, lambda: hp(R.standard_normal(N(0.02)), 3000) * decay(0.02, 180) * u(0.2, 0.8))
    return verb(mix((z, 0, 0.7), (tone(0.62, (0, 900), (1, 90), shape='saw', vib=0.05, rate=23) * hump(0.62, 0.05, 1, 0.7), 0, 0.35), (thud(0.4, 130, 38, 10), 0.6, 1.4), (air(0.4, (0, 2600), (1, 260), width=1.1) * decay(0.4, 9), 0.6, 1.1), (modal(0.5, 340, METAL, 11), 0.62, 0.4), (grains(0.5, 12, lambda: pebble((900, 3600), 60)), 0.66, 0.5)), 0.5, 0.2)


@sound(3, -17)
def LurkerGrowl():
    s = u(0.62, 0.74)
    d = u(0.6, 0.72)
    return snarl(d, [(0, s * 0.8), (0.35, s * 1.12), (1, s * 0.75)], 0.32, 34, 5) * hump(d, 0.3, 0.7, 1.1)


@sound(3, -15)
def LurkerSwing():
    # 덤벼들며 짖고, 갈퀴가 공기를 찢는다
    return mix((snarl(0.34, [(0, u(1.0, 1.15)), (1, 0.7)], 0.38, 42, 6) * hump(0.34, 0.16, 0.7, 1.2), 0, 0.75), (swipe(0.3, u(1.25, 1.45)), 0.02, 1.0), (shred(0.16, 12), 0.09, 0.55), (thud(0.14, 130, 55, 24), 0.1, 0.8))


@sound(3, -16)
def LurkerDeath():
    d = u(0.8, 1.0)
    return verb(mix((voice(d, [(0, u(150, 180)), (0.25, u(190, 215)), (1, 58)], [(0, 700, 1300, 2700), (0.4, 600, 1100, 2500), (1, 330, 750, 2200)], 0.9, 0.6, 2.6) * hump(d, 0.15, 1, 1.2), 0, 0.8), (thud(0.22, 105, 48, 18), 0.62, 1), (air(0.2, (0, 900), (1, 350)) * decay(0.2, 20), 0.62, 0.6)), 0.5, 0.2)


@sound(2, -18)
def CrawlerHiss():
    d = 0.62
    return mix((snarl(d, [(0, 1.0), (1, 1.5)], 0.3, 60, 5, 0.35, 0.6, 9000) * hump(d, 0.72, 0.9, 1), 0, 0.8), (drive(air(d, (0, 2600), (0.7, 5200), (1, 3600), width=0.6) * rasp(d, 38), 3) * hump(d, 0.72), 0, 0.5), (grains(d, 30, lambda: crack(4, 0.012) * u(0.2, 1), lambda: R.random() ** 0.7), 0, 0.5))


@sound(2, -15)
def CrawlerLeap():
    return mix((snarl(0.42, [(0, 1.25), (0.3, 1.7), (1, 1.1)], 0.36, 55, 6, 0.5, 0.5, 8000) * hump(0.42, 0.18, 0.7, 1.1), 0, 0.9), (swipe(0.36, 1.2, 'whoosh2', 0.12), 0.02, 0.9), (shred(0.08, 6), 0, 0.5))


@sound(2, -15)
def CrawlerLand(): return mix((slam(0.4, 0.85), 0, 1), (shred(0.16, 9, (1400, 4800)), 0.01, 0.5), (grains(0.3, 14, lambda: pebble((700, 2600), 100), lambda: R.random() ** 1.6), 0.02, 0.6))


@sound(2, -16)
def CrawlerDeath():
    d = 0.55
    return verb(mix((voice(d, [(0, 420), (0.3, 520), (1, 150)], [(0, 1300, 2600, 3900), (1, 800, 1700, 3000)], 0.9, 0.6, 2.4) * hump(d, 0.15), 0, 0.6), (grains(0.6, 30, lambda: pebble((1600, 6000), 60), lambda: R.random() ** 1.6), 0.4, 0.9), (modal(0.7, 1400, GLASS, 9), 0.4, 0.4), (thud(0.2, 140, 55, 18), 0.4, 0.8)), 0.6, 0.25)


@sound(3, -31)
def Skitter(): return mix((modal(0.03, u(1500, 2300), (1, 1.6, 2.7), 160), 0, 0.6), (click(0.02, u(2200, 3400), 350), 0, 0.6))


@sound(2, -16)
def WardenRaise():
    d = 0.95
    return mix((snarl(d, [(0, 0.34), (1, 0.52)], 0.3, 21, 5, 0.8, 0.15, 2600) * hump(d, 0.8, 0.9, 1), 0, 1), (grains(d, 30, lambda: pebble((260, 1300), 80), lambda: R.random() ** 0.7), 0, 0.7), (drive(lp(R.standard_normal(N(d)), 240), 2) * hump(d, 0.85), 0, 0.5))


@sound(2, -12)
def WardenSlam(): return verb(mix((slam(1.0, 1.35), 0, 1.2), (grains(0.8, 34, lambda: pebble((300, 2200), 65), lambda: R.random() ** 1.8), 0.02, 0.9), (snarl(0.5, 0.5, 0.4, 24, 5) * decay(0.5, 6), 0, 0.35)), 0.7, 0.22, 2200)


@sound(2, -15)
def WardenShot(): return mix((crack(5), 0, 1), (burn(0.42, (0, 2600), (0.3, 900), (1, 260), width=1.1) * decay(0.42, 9), 0, 1), (drive(real('boom', 1.2, 0.1, 0.4), 2.5) * decay(0.4, 8), 0, 0.9), (snarl(0.3, [(0, 0.8), (1, 0.5)], 0.4, 30, 5) * decay(0.3, 9), 0, 0.4))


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


@sound(3, -17)
def BlastGround(): return mix((slam(0.55, 1.0, u(0.09, 0.3)), 0, 1), (grains(0.5, 20, lambda: pebble((350, 2300), 80), lambda: R.random() ** 1.6), 0.02, 0.8))


@sound(2, -13)
def Explosion(): return verb(mix((slam(1.1, 1.3), 0, 1.3), (burn(0.9, (0, 1900), (0.2, 700), (1, 120), k=4, width=1.4) * decay(0.9, 4.5), 0, 1), (grains(0.9, 28, lambda: pebble((350, 2600), 55), lambda: R.random() ** 1.3), 0.06, 0.6)), 0.9, 0.3, 2200)


# ---------- 루브라: 드릴과 바위 ----------

@sound(1, -16)
def DrillRev():
    # 헛돌던 날이 물리며 비명을 지른다
    d = 1.0
    ph = np.cumsum(curve(d, (0, 24), (0.7, 118), (1, 108))) / SR
    teeth = 0.25 + 0.75 * (ph % 1 < 0.45)
    return mix((drive(air(d, (0, 700), (0.7, 2300), (1, 2000), width=0.6) * teeth, 5) * hump(d, 0.7, 0.6, 1), 0, 0.9), (drive(lp(tone(d, (0, 48), (0.7, 118), (1, 108), shape='saw', detune=0.02), 1500), 4) * hump(d, 0.7, 0.6, 1), 0, 0.6), (grains(d, 26, lambda: modal(0.05, u(700, 2600), METAL, 80) * u(0.2, 1)), 0, 0.5))


@sound(2, -13)
def DrillBurst(): return verb(mix((slam(0.8, 1.2), 0, 1.2), (drive(air(0.5, (0, 1700), (1, 800), width=0.6) * (0.3 + 0.7 * (T(0.5) * 85 % 1 < 0.5)), 5) * decay(0.5, 6), 0, 0.6), (grains(0.8, 40, lambda: pebble((300, 2600), 65), lambda: R.random() ** 1.5), 0, 1)), 0.6, 0.2, 2600)


@sound(2, -14)
def DrillThrust(): return mix((swipe(0.42, 0.95), 0, 1.1), (drive(air(0.4, (0, 900), (0.35, 2200), (1, 900), width=0.6) * (0.3 + 0.7 * (T(0.4) * 105 % 1 < 0.5)), 5) * hump(0.4, 0.3), 0, 0.7), (slam(0.35, 0.95), 0.08, 0.6))


@sound(2, -13)
def RockCrash(): return verb(mix((slam(0.8, 1.25, 0.6), 0, 1.2), (grains(1.0, 54, lambda: pebble((240, 1900), 55), lambda: R.random() ** 1.7), 0, 1.2), (drive(lp(R.standard_normal(N(0.6)), 520), 3) * decay(0.6, 8), 0, 0.6)), 0.7, 0.2, 2200)


@sound(2, -20)
def RockLift(): return mix((lp(R.standard_normal(N(0.8)), 200) * hump(0.8, 0.5) * 1.4, 0, 1), (grains(0.8, 22, lambda: pebble((350, 1900), 80)), 0, 0.8), (tone(0.8, (0, 52), (1, 84), detune=0.02) * hump(0.8, 0.6), 0, 0.5))


@sound(2, -13)
def BeastRoar():
    d = 1.5
    s = u(0.52, 0.58)
    return verb(mix((snarl(d, [(0, s * 0.8), (0.25, s * 1.15), (1, s * 0.7)], 0.3, 26, 6, 0.9, 0.2, 4200) * hump(d, 0.22, 0.6, 1), 0, 1), (drive(lp(R.standard_normal(N(d)), 190), 2) * hump(d, 0.25), 0, 0.35)), 0.8, 0.25, 3000)


@sound(3, -14)
def ClawRip(): return mix((swipe(0.32, u(1.15, 1.35)), 0, 1.1), (shred(0.2, 20, (700, 3600)), 0.07, 0.9), *[(drive(air(0.11, (0, 3300), (1, 1300), width=0.35), 4) * hump(0.11, 0.2), 0.06 + 0.032 * i, 0.5) for i in range(3)], (thud(0.18, 140, 50, 20), 0.08, 0.9))


# ---------- 이그니스: 쇳물과 망치 ----------

@sound(1, -16)
def ForgeWind():
    d = 0.8
    return mix((snarl(d, [(0, 0.34), (1, 0.5)], 0.32, 19, 6, 0.9, 0.15, 2400) * hump(d, 0.85), 0, 0.9), (burn(d, (0, 300), (1, 1500), k=3) * hump(d, 0.9, 1.6, 1), 0, 0.6), (modal(0.6, 88, PLATE, 7), 0, 0.3))


@sound(2, -13)
def ForgePunch(): return mix((swipe(0.42, 0.8, 'whoosh2', 0.1), 0, 1.1), (slam(0.6, 1.2), 0.11, 1.2), (drive(modal(0.35, 146, PLATE, 16), 3), 0.11, 0.35), (burn(0.3, (0, 2600), (1, 900)) * decay(0.3, 12), 0.11, 0.35))


@sound(2, -13)
def LavaErupt():
    bub = grains(0.9, 26, lambda: drive(lp(R.standard_normal(N(0.07)), u(200, 600)), 3) * hump(0.07, 0.3) * u(0.3, 1))
    return verb(mix((slam(0.8, 1.25), 0, 1.2), (burn(1.0, (0, 500), (0.15, 1500), (1, 420), width=1.1) * hump(1.0, 0.1, 0.8, 1.4), 0, 0.9), (bub, 0.05, 0.7), (grains(0.8, 40, lambda: click(0.015, u(1800, 5000), 380) * u(0.1, 0.8)), 0.1, 0.4)), 0.5, 0.18, 2600)


@sound(2, -16)
def LavaLob(): return mix((drive(real('boom', 1.35, 0.1, 0.35), 2.5) * decay(0.35, 9), 0, 1), (burn(0.5, (0, 1300), (1, 300)) * decay(0.5, 6), 0, 0.9), (crack(3), 0, 0.5))


@sound(2, -13)
def ForgeRoar():
    d = 1.6
    s = u(0.37, 0.41)
    return verb(mix((snarl(d, [(0, s * 0.8), (0.25, s * 1.15), (1, s * 0.75)], 0.32, 18, 7, 1.0, 0.12, 2800) * hump(d, 0.22, 0.6, 1), 0, 1), (burn(d, (0, 500), (0.3, 1500), (1, 400)) * hump(d, 0.28), 0, 0.35), (modal(1.0, 82, PLATE, 4.5), 0, 0.2)), 0.8, 0.25, 2600)


# ---------- 글라시아: 얼음 ----------

@sound(1, -17)
def IceCharge():
    # 얼음이 조여들며 금이 간다
    d = 1.7
    return mix((burn(d, (0, 600), (1, 3000), k=3, width=0.6) * hump(d, 0.95, 1.8, 1), 0, 0.8), (grains(d, 70, lambda: (crack(5, 0.014) + 0.4 * modal(0.014, u(1800, 5200), (1, 2.3), 120)) * u(0.15, 1), lambda: R.random() ** 0.55) * curve(d, (0, 0.3), (0.9, 1), (1, 0.6)), 0, 0.45), (snarl(d, [(0, 0.45), (1, 0.8)], 0.3, 44, 4, 0.7, 0.3, 3600) * hump(d, 0.93, 1.6, 1), 0, 0.9), (drive(lp(R.standard_normal(N(d)), 160), 2) * hump(d, 0.93), 0, 0.5))


@sound(1, -13)
def IceBeam():
    d = 1.3
    return mix((crack(6, 0.07), 0, 1.2), (slam(0.6, 1.0), 0, 0.9), (burn(d, (0, 6500), (0.15, 3200), (1, 2400), k=5, width=0.8) * hump(d, 0.05, 1, 0.8), 0, 0.9), (snarl(d, [(0, 1.0), (1, 0.7)], 0.32, 66, 6, 0.6, 0.3, 6000) * hump(d, 0.08, 1, 0.9), 0, 0.5), (grains(d, 50, lambda: crack(5, 0.012) * u(0.1, 1)), 0, 0.5))


@sound(1, -18)
def IceBlink(): return verb(mix((grains(0.4, 26, lambda: modal(0.06, u(2200, 7000), (1, 2.3), 80) * u(0.1, 1), lambda: R.random() ** 1.5), 0, 0.8), (air(0.45, (0, 6500), (1, 900), width=0.5) * hump(0.45, 0.2), 0, 0.8), (tone(0.4, (0, 1568), (1, 392)) * hump(0.4, 0.15), 0, 0.2)), 0.8, 0.4, 8000)


@sound(3, -16)
def IceShatter(): return mix((crack(6, 0.06), 0, 1.2), (slam(0.35, 0.8), 0, 0.8), (grains(0.5, 34, lambda: mix((modal(0.05, u(1500, 6200), (1, 2.32, 4.2), 90), 0, 1), (crack(4, 0.012), 0, 1)) * u(0.1, 1), lambda: R.random() ** 2), 0, 1))


@sound(1, -15)
def IceSing():
    # 노래가 아니라 얼음 속에서 새어 나오는 비명
    d = 1.6
    return verb(mix((snarl(d, [(0, 0.75), (0.3, 1.15), (1, 0.6)], 0.28, 52, 4, 0.7, 0.5, 7000) * hump(d, 0.3, 0.8, 1), 0, 0.9), (snarl(d, [(0, 0.8), (0.3, 1.24), (1, 0.63)], 0.33, 38, 4, 0.2, 0.3, 7000) * hump(d, 0.35, 0.8, 1), 0.03, 0.5), (grains(d, 30, lambda: crack(4, 0.014) * u(0.1, 0.8)), 0, 0.4)), 1.2, 0.4, 5000)


@sound(1, -17)
def Frost(): return mix((burn(0.9, (0, 4200), (1, 1300), k=3) * hump(0.9, 0.12, 0.8, 1.3), 0, 0.8), (grains(0.9, 60, lambda: crack(4, 0.012) * u(0.1, 1), lambda: R.random() ** 1.2), 0, 0.8), (thud(0.4, 110, 40, 10), 0, 0.9))


# ---------- 염동력 ----------

@sound(1, -16)
def PsyLift():
    d = 0.95
    return mix((real('alien', [(0, -0.5), (1, -0.8)], 1.05, d) * rasp(d, 28) * hump(d, 0.75), 0, 0.7), (drive(lp(tone(d, (0, 41), (1, 66), shape='saw', detune=0.05), 700), 4) * hump(d, 0.75), 0, 0.6), (grains(d, 22, lambda: pebble((260, 1500), 70), lambda: R.random() ** 0.7), 0, 0.6), (burn(d, (0, 240), (1, 900)) * hump(d, 0.8), 0, 0.4))


@sound(2, -14)
def PsyThrow(): return mix((swipe(0.5, 0.75, 'whoosh2', 0.1), 0, 1.2), (snarl(0.35, [(0, 0.9), (1, 0.5)], 0.38, 33, 6) * decay(0.35, 7), 0, 0.5), (slam(0.35, 1.0), 0, 0.6))


@sound(1, -18)
def SpearHum():
    d = 0.8
    return mix((drive(modal(d, 610, METAL, 3) * rasp(d, 31), 3) * hump(d, 0.8), 0, 0.5), (grains(d, 26, lambda: modal(0.04, u(1200, 3600), METAL, 90) * u(0.2, 1), lambda: R.random() ** 0.6), 0, 0.6), (burn(d, (0, 700), (1, 3000), width=0.6) * hump(d, 0.9, 1.6, 1), 0, 0.6))


@sound(3, -15)
def SpearThrow(): return mix((swipe(0.28, u(1.6, 1.9)), 0, 1.1), (crack(4, 0.03), 0.02, 0.6), (drive(modal(0.2, u(900, 1200), METAL, 30), 3), 0.03, 0.25), (thud(0.14, 150, 60, 25), 0.02, 0.8))


@sound(1, -14)
def PsyGrip():
    d = 1.2
    return mix((slam(0.45, 1.1), 0.02, 0.9), (snarl(d, [(0, 0.7), (0.2, 0.5), (1, 0.42)], 0.32, 23, 7, 0.9, 0.2, 3600) * hump(d, 0.15, 0.8, 0.8), 0, 0.8), (drive(lp(tone(d, (0, 50), (1, 43), shape='saw', detune=0.05), 600), 4) * hump(d, 0.2, 1, 0.8), 0, 0.5), (arc(d, 26, 1500) * hump(d, 0.25), 0, 0.3))


@sound(1, -14)
def GripBreak(): return verb(mix((modal(0.8, 932, GLASS, 8), 0, 0.5), (click(0.06, 2500, 90), 0, 1), (thud(0.35, 180, 50, 13), 0, 1.1), (tone(0.5, (0, 1500), (1, 200), detune=0.012) * decay(0.5, 8), 0, 0.4), (grains(0.4, 16, lambda: pebble((1500, 5000), 80)), 0.02, 0.5)), 0.7, 0.35)


# ---------- 베르디아: 덩굴 ----------

@sound(2, -16)
def ThornHiss():
    d = 0.6
    return mix((snarl(d, [(0, 0.8), (1, 1.25)], 0.3, 50, 5, 0.5, 0.7, 7500) * hump(d, 0.55, 0.8, 1), 0, 0.8), (shred(d, 26, (700, 3000)), 0, 0.7), (drive(air(d, (0, 2200), (0.7, 4200), (1, 2600), width=0.6) * rasp(d, 33), 3) * hump(d, 0.6), 0, 0.4))


@sound(3, -14)
def VineSlash(): return mix((swipe(0.34, u(1.3, 1.5)), 0, 1.1), (crack(5, 0.035), 0.09, 0.9), (shred(0.18, 14, (900, 4200)), 0.08, 0.7), (thud(0.16, 150, 55, 22), 0.09, 0.9))


@sound(2, -13)
def VineCrack(): return mix((swipe(0.36, 1.1, 'whoosh2', 0.1), 0, 0.8), (crack(8, 0.06), 0.24, 1.8), (slam(0.3, 0.8), 0.24, 0.9), (shred(0.14, 10), 0.25, 0.5))


@sound(2, -16)
def ThornGrow():
    # 흙을 가르고 뿌리가 뒤틀리며 솟는다
    creak = drive(lp(hp(tone(0.4, (0, u(70, 90)), (1, u(130, 160)), shape='saw', vib=0.12, rate=23), 200), 1600) * rasp(0.4, 26, 0.9), 4)
    return mix((slam(0.4, 1.0, 0.3), 0, 1), (creak * hump(0.4, 0.4), 0, 0.4), (shred(0.4, 18, (500, 2600)), 0.02, 0.8), (grains(0.45, 24, lambda: pebble((350, 1900), 95)), 0, 0.7))


@sound(2, -13)
def MatriarchCry():
    d = 1.4
    return verb(mix((snarl(d, [(0, 0.85), (0.25, 1.3), (1, 0.7)], 0.3, 46, 5, 0.8, 0.5, 7000) * hump(d, 0.22, 0.7, 1), 0, 0.9), (snarl(d, [(0, 0.9), (0.25, 1.42), (1, 0.72)], 0.36, 31, 5, 0.3, 0.3, 7000) * hump(d, 0.28, 0.7, 1), 0.02, 0.5), (shred(0.7, 14, (600, 2400)), 0, 0.3)), 1.0, 0.35, 4500)


# ---------- 디스트로이어 ----------

@sound(1, -15)
def BossCharge():
    d = 1.05
    return mix((snarl(d, [(0, 0.38), (1, 0.72)], 0.3, 29, 6, 0.9, 0.2, 4000) * hump(d, 0.95, 1.2, 1), 0, 0.9), (burn(d, (0, 400), (1, 3600), k=4, width=0.7) * hump(d, 0.96, 1.8, 1), 0, 0.8), (arc(d, 60) * hump(d, 0.96, 2.2, 1), 0, 0.5), (drive(lp(tone(d, (0, 38), (1, 76), shape='saw', detune=0.04), 700), 4) * hump(d, 0.95), 0, 0.5))


@sound(3, -12)
def BossSwing(): return mix((swipe(0.48, u(0.8, 0.95)), 0, 1.2), (snarl(0.4, [(0, 0.72), (1, 0.46)], 0.38, 30, 7) * hump(0.4, 0.2, 0.7, 1.1), 0, 0.6), (shred(0.2, 18, (700, 3600)), 0.12, 0.7), (thud(0.25, 120, 42, 15), 0.13, 1.1))


@sound(2, -11)
def MeteorImpact(): return verb(mix((slam(1.2, 1.5, 0.6), 0, 1.5), (burn(0.8, (0, 1600), (1, 130), k=4, width=1.3) * decay(0.8, 5), 0, 0.9), (grains(1.0, 40, lambda: pebble((260, 2300), 55), lambda: R.random() ** 1.5), 0.03, 0.9)), 0.8, 0.25, 2200)


@sound(3, -17)
def BossBullets(): return mix((crack(4, 0.03), 0, 0.8), (burn(0.22, (0, 2400), (1, 500)) * decay(0.22, 17), 0, 1), (thud(0.16, 170, 55, 20), 0, 1.1), (snarl(0.2, [(0, 1.2), (1, 0.7)], 0.4, 50, 6) * decay(0.2, 13), 0, 0.35))


@sound(1, -16)
def BossVanish(): return verb(mix((real('alien', [(0, -0.6), (1, -1.3)], 1.0, 0.5) * hump(0.5, 0.85, 1.6, 1), 0, 0.7), (burn(0.5, (0, 400), (1, 3200)) * hump(0.5, 0.88, 2, 1), 0, 0.8), (slam(0.25, 1.0), 0.42, 0.8)), 0.5, 0.25)


@sound(1, -13)
def BossAppear(): return verb(mix((slam(0.7, 1.3), 0.08, 1.2), (snarl(0.7, [(0, 0.8), (1, 0.42)], 0.36, 27, 6, 0.9) * hump(0.7, 0.15, 0.8, 1.1), 0.04, 0.7), (burn(0.4, (0, 3000), (1, 300)) * hump(0.4, 0.2), 0, 0.6)), 0.6, 0.25, 3000)


@sound(2, -14)
def BossPain():
    d = 0.9
    return verb(snarl(d, [(0, 0.8), (0.12, u(1.0, 1.1)), (1, 0.45)], 0.36, 36, 6, 0.9, 0.3) * hump(d, 0.12, 0.7, 1.1), 0.7, 0.25)


@sound(1, -12)
def BossDeath():
    d = 2.4
    return verb(mix((snarl(d, [(0, 0.7), (0.12, 0.95), (0.5, 0.55), (1, 0.22)], 0.32, 27, 7, 1.0, 0.25, 4500) * hump(d, 0.1, 0.7, 1), 0, 1), (slam(1.1, 1.4), 1.7, 1.1), (grains(1.2, 40, lambda: pebble((300, 3200), 60), lambda: R.random() ** 1.6), 1.7, 0.6)), 1.2, 0.3, 3000)


@sound(3, -15)
def OrbBurst(): return mix((slam(0.45, 0.95), 0, 1), (burn(0.36, (0, 2800), (1, 350)) * decay(0.36, 11), 0, 0.9), (arc(0.25, 70) * decay(0.25, 12), 0.01, 0.4))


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
