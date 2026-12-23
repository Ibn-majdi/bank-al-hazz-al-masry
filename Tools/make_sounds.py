"""All game sounds, computed from scratch: no recordings, nobody else's rights.

    python3 Tools/make_sounds.py     -> Assets/Resources/Audio/*.wav
"""
import os
import wave
import numpy as np
from scipy.signal import butter, sosfilt

OUT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))) + "/Assets/Resources/Audio/"
SR = 44100
rng = np.random.default_rng(7)


def time(seconds): return np.arange(int(seconds * SR)) / SR
def clear(x): return x + 2.5 * sosfilt(butter(1, 500, "high", fs=SR, output="sos"), np.tile(x, 2))[len(x):]  # phone speakers have no bass
def noise(seconds): return rng.standard_normal(int(seconds * SR))
def band(x, low, high): return sosfilt(butter(2, [low, high], "band", fs=SR, output="sos"), x)


def ring(seconds, partials, attack=.001):
    """Something struck: partials are (frequency, loudness, how fast it dies)."""
    t = time(seconds)
    return sum(a * np.sin(2 * np.pi * f * t) * np.exp(-d * t) for f, a, d in partials) * np.minimum(1, t / attack)


def mix(seconds, *parts):
    out = np.zeros(int(seconds * SR))
    for at, sound in parts:
        i = int(at * SR); n = min(len(sound), len(out) - i)
        out[i:i + n] += sound[:n]
    return out


def save(name, x, peak, loop=False):
    if not loop:
        n = int(.012 * SR); x = x.copy(); x[-n:] *= np.linspace(1, 0, n)
    x = np.tanh(x / np.abs(x).max() * 1.2) / np.tanh(1.2) * peak
    with wave.open(OUT + name + ".wav", "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(SR)
        f.writeframes((x * 32767).astype("<i2").tobytes())


def marimba(f, seconds=.6): return ring(seconds, [(f, 1, 9), (f * 2, .12, 14), (f * 3.93, .35, 32), (f * 9.2, .1, 70)], .002)
def bell(f, seconds=1.2): return ring(seconds, [(f, 1, 4), (f * 2.01, .5, 6), (f * 2.76, .45, 8), (f * 5.4, .25, 14), (f * 8.1, .1, 25)])
def jingle(f): return ring(.35, [(f, 1, 16), (f * 1.52, .7, 20), (f * 2.27, .5, 26), (f * 3.1, .3, 38)])


def knock(size=1.0):
    n = band(noise(.09), 1400, 5200) * np.exp(-time(.09) * 85)
    return n * .5 + ring(.09, [(2150 / size, .5, 85), (3300 / size, .35, 110), (330, .5, 60)])


save("tap", ring(.12, [(680, 1, 48), (1370, .5, 75), (2600, .2, 130)], .002), .5)
save("tick", marimba(784, .3), .5)

# two dice: hard hits that come faster and softer, then settle
hits, at = [], 0.0
for k, gap in enumerate([.15, .13, .12, .1, .09, .08, .06, .05, .04, .03]):
    for die in range(2):
        hits.append((at + die * rng.uniform(.018, .05), knock(rng.uniform(.85, 1.2)) * (1 - k * .075)))
    at += gap
save("dice", mix(1.05, *hits), .75)

save("coin", mix(.75, *[(k * .055 + rng.uniform(0, .02), jingle(rng.uniform(2300, 3300)) * (1 - k * .1)) for k in range(6)]), .55)
save("buy", mix(1.3, (0, knock(1.4)), (.07, knock(1.1)), (.13, bell(2093) * .9), (.15, bell(2637) * .6),
                *[(.32 + k * .06, jingle(rng.uniform(2400, 3400)) * .3) for k in range(5)]), .65)
t = time(.34)
save("card", band(noise(.34), 900, 6500) * np.sin(np.pi * np.minimum(1, t / .34)) ** 2 + mix(.34, (.27, knock(1.3) * 1.6)), .45)
save("turn", mix(.9, (0, marimba(783.99, .8)), (.13, marimba(1046.5, .75))), .6)
save("sad", mix(1.1, (0, marimba(466.16, .8)), (.17, marimba(392, .8)), (.36, marimba(311.13, .7))), .6)
save("jail", mix(1.5, (0, ring(1.4, [(f, a, d) for f, a, d in [(196, 1, 5), (431, .8, 6), (733, .7, 7), (1174, .6, 9), (1810, .4, 12), (2590, .3, 16)]])),
                 (.16, ring(1.2, [(233, .7, 6), (512, .6, 7), (890, .5, 9), (1490, .4, 13)]) * .7), (0, knock(1.6) * 2)), .7)

notes = [(0, 523.25), (.13, 659.26), (.26, 783.99), (.39, 1046.5), (.65, 783.99), (.78, 1046.5)]
last = [(.78, f) for f in (523.25, 659.26, 1318.5)]
save("win", mix(2.6, *[(a, marimba(f, 1.4) + bell(f * 2, 1.4) * .18) for a, f in notes], *[(a, marimba(f, 1.7) * .7) for a, f in last],
                *[(.9 + k * .07, jingle(rng.uniform(2300, 3600)) * .16) for k in range(14)]), .75)

# ---- vehicles: how each one starts, how it sounds on the road, how it stops ----
trill = (np.sin(2 * np.pi * 21 * time(.55)) > -.2) * np.exp(-time(.55) * 3.5)
save("start_bicycle", mix(.8, (0, bell(2350, .55) * trill + bell(2960, .55) * trill * .6)), .4)
t = time(.5); sweep = 2 * np.pi * np.cumsum(260 + 700 * (t / .5) ** 1.5) / SR
save("start_scooter", (np.sin(sweep) + .4 * np.sin(2 * sweep) + .2 * np.sin(3 * sweep)) * np.sin(np.pi * t / .5) ** .7, .28)
t = time(.3); gate = np.clip(np.minimum(t, .3 - t) / .012, 0, 1) * ((t < .11) | (t > .16))
horn = sum(np.sin(2 * np.pi * f * k * t) / k for f in (587, 740) for k in (1, 2, 3, 4, 5))
save("start_tuktuk", horn * gate, .33)
t = time(.7); rev = 2 * np.pi * np.cumsum(55 + 75 * np.sin(np.pi * t / .7)) / SR
save("start_car", clear(sum(np.sin(rev * k + k) / k ** .6 for k in range(1, 18))) * np.sin(np.pi * t / .7) ** .6, .42)
t = time(.26)
save("brake", band(noise(.26), 1500, 3400) * (1 - t / .26) ** 1.5 + .5 * np.sin(2 * np.pi * (1500 - 1100 * t) * t) * (1 - t / .26) ** 2, .22)


def engine(per_second, resonances, rough, seconds=1.0):
    """A loop of small explosions. Each one rings past the end into the start."""
    n = int(seconds * SR); out = np.zeros(n)
    for k in range(int(per_second * seconds)):
        shot = ring(.12, [(f, a, d) for f, a, d in resonances]) * (1 + rough * (rng.random() - .5) + rough * .4 * (k % 2))
        shot = shot + band(noise(.12), 500, 2500) * np.exp(-time(.12) * 70) * rough * .5
        i = (int(k * SR / per_second) + np.arange(len(shot))) % n
        np.add.at(out, i, shot)
    return out


wind = np.fft.irfft(np.fft.rfft(noise(1)) * np.exp(-((np.arange(SR // 2 + 1) - 900) / 500.0) ** 2), SR)  # already a loop
clicks = engine(14, [(3100, .8, 160), (4700, .5, 200)], .2)
save("ride_bicycle", clicks / np.abs(clicks).max() + wind / np.abs(wind).max() * .22, .3, True)
t = time(1)
hum = sum(a * np.sin(2 * np.pi * f * t + .25 * np.sin(2 * np.pi * 6 * t)) for f, a in ((240, .6), (480, 1), (960, .45), (1440, .3), (2160, .12)))
save("ride_scooter", hum + wind / np.abs(wind).max() * .8, .22, True)
save("ride_tuktuk", clear(engine(24, [(165, 1, 38), (430, .9, 60), (910, .7, 90)], .8)), .4, True)
save("ride_car", clear(engine(62, [(124, 1, 40), (310, .9, 60), (620, .7, 80)], .25)), .33, True)
t = time(.9); rev = 2 * np.pi * np.cumsum(48 + 40 * np.sin(np.pi * t / .9)) / SR
save("start_limousine", clear(sum(np.sin(rev * k + k) / k ** .9 for k in range(1, 14))) * np.sin(np.pi * t / .9) ** .8, .36)
t = time(1.1); up = 2 * np.pi * np.cumsum(500 + 1500 * (t / 1.1) ** 1.4) / SR
save("start_private_jet", (.5 * np.sin(up) + .2 * np.sin(2.01 * up) + band(noise(1.1), 500, 3200) * .9 * t / 1.1) * np.sin(np.pi * t / 1.1) ** .7, .3)
save("ride_limousine", clear(engine(48, [(96, 1, 34), (240, .7, 50), (480, .4, 80)], .12)), .27, True)
t = time(1); air = np.fft.irfft(np.fft.rfft(noise(1)) * np.exp(-((np.arange(SR // 2 + 1) - 1300) / 900.0) ** 2), SR)
save("ride_private_jet", air / np.abs(air).max() + .16 * np.sin(2 * np.pi * 1980 * t) + .1 * np.sin(2 * np.pi * 2640 * t), .26, True)
t = time(.9); lift = np.minimum(1, t / .05) * np.exp(-t * 3)
save("power", sum(np.sin(2 * np.pi * f * np.maximum(0, t - d)) * (t > d) * np.exp(-np.maximum(0, t - d) * 6) for d, f in ((0, 659), (.08, 880), (.16, 1319), (.24, 1760))) + band(noise(.9), 3000, 9000) * lift * .3, .5)

# ---- moments of the match ---------------------------------------------------------
save("build", mix(1.1, (0, knock(1.5) * 1.3), (.16, knock(1.35) * 1.3), (.32, knock(1.2) * 1.5), (.46, marimba(783.99, .6)), (.54, marimba(1046.5, .55)), (.46, jingle(3000) * .25)), .6)
save("gavel", mix(.8, *[(at, (ring(.3, [(410, 1, 30), (890, .7, 42), (1530, .45, 60), (2700, .25, 90)]) + np.pad(knock(1.7), (0, int(.3 * SR) - len(knock(1.7)))) * .8) * v) for at, v in ((0, 1), (.24, .8))]), .7)
save("bid", mix(.4, (0, marimba(1174.7, .3)), (.07, marimba(1568, .3) * .8)), .42)
save("key", mix(.9, *[(.05 * k, jingle(rng.uniform(3000, 4200)) * .5) for k in range(4)], (.3, knock(1.2) * 1.4), (.42, marimba(880, .4)), (.52, marimba(1318.5, .38))), .55)
save("salary", mix(1.2, *[(k * .07, jingle(2200 + k * 170) * .8) for k in range(6)], (.05, bell(1318.5) * .4), (.2, bell(1760) * .4), (.35, bell(2637, .8) * .35)), .55)
