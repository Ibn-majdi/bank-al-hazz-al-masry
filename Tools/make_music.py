"""The game's two pieces of music, composed and computed here: no recordings, nobody
else's rights and no cost. Each is a loop: what rings past its end is laid over its start.

    python3 Tools/make_music.py     -> Assets/Resources/Audio/music_menu.wav, music_match.wav
"""
import wave
import numpy as np
from scipy.signal import butter, lfilter, sosfilt

SR = 32000
rng = np.random.default_rng(11)
SCALE = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}


def hz(note):
    """A4, Eb3, F#4 ..."""
    k = SCALE[note[0]] + (note[1] == '#') - (note[1] == 'b')
    return 440 * 2 ** ((k + 12 * (int(note[-1]) - 4) - 9) / 12)


def filt(x, kind, f, order=2): return sosfilt(butter(order, f, kind, fs=SR, output='sos'), x)


def string(f, seconds, bright=.5, decay=.996):
    """A plucked string: noise that runs round a loop and loses its edge."""
    n = max(2, int(SR / f - .5)); true = SR / (n + .5) # in tune only for whole lengths, so play it back a little faster or slower
    m = int(seconds * SR * f / true) + 4
    x = np.zeros(m); burst = filt(rng.uniform(-1, 1, n + 200), 'low', min(14000, 1500 + 9000 * bright))[-n:]
    burst -= np.roll(burst, int(n * .17)) * .7  # where the string is plucked
    x[:n] = burst - burst.mean()
    a = np.zeros(n + 2); a[0] = 1; a[n] = a[n + 1] = -.5 * decay
    y = lfilter([1], a, x)
    t = np.arange(int(seconds * SR)) * f / true
    y = np.interp(t, np.arange(m), y)
    fade = min(len(y), int(.03 * SR)); y[-fade:] *= np.linspace(1, 0, fade)
    return y / (np.abs(y).max() + 1e-9)


def oud(f, seconds, v=1.0):
    y = string(f, max(seconds, .5) + .7, .33, .9945) + .5 * string(f * 1.0035, max(seconds, .5) + .7, .3, .9945) # two strings, almost the same
    body = filt(y, 'band', [180, 420]) * .7 + filt(y, 'low', 3800)
    return body * v


def qanun(f, seconds, v=1.0):
    y = string(f, seconds + 1.0, .85, .9975) + .7 * string(f * 1.002, seconds + 1.0, .8, .9975)
    return filt(y, 'high', 300) * v


def bass(f, seconds, v=1.0):
    t = np.arange(int((seconds + .15) * SR)) / SR
    y = sum(np.sin(2 * np.pi * f * k * t) * np.exp(-t * (1.8 + k * 1.6)) / k ** .8 for k in range(1, 6))
    return y * np.minimum(1, t / .006) * np.clip((t[-1] - t) / .1, 0, 1) * v


def pad(fs, seconds):
    t = np.arange(int((seconds + 1.0) * SR)) / SR; y = 0
    for f in fs:
        for d in (-.0035, 0, .004): y = y + sum(np.sin(2 * np.pi * f * (1 + d) * k * t + k * d * 900) / k ** 1.9 for k in (1, 2, 3, 4))
    return y * np.clip(t / .5, 0, 1) * np.clip((t[-1] - t) / 1.0, 0, 1) / len(fs) / 3


def flute(f, seconds, v=1.0):
    """A soft breathy pipe for the long notes."""
    t = np.arange(int((seconds + .12) * SR)) / SR
    p = 2 * np.pi * f * t + .035 * f / 5.2 * np.clip(t - .25, 0, .4) * np.sin(2 * np.pi * 5.2 * t)
    y = np.sin(p) + .28 * np.sin(2 * p) + .12 * np.sin(3 * p) + filt(rng.standard_normal(len(t)), 'band', [f * .9, min(f * 3, 12000)]) * .10
    return y * np.clip(t / .06, 0, 1) * np.clip((t[-1] - t) / .1, 0, 1) * v


def env(d, seconds): return np.exp(-np.arange(int(seconds * SR)) / SR * d)


def dum(v=1.0):
    t = np.arange(int(.4 * SR)) / SR
    return (np.sin(2 * np.pi * (88 * t + 3.2 * (1 - np.exp(-t * 32)))) * np.exp(-t * 11) + .35 * np.sin(2 * np.pi * 212 * t) * np.exp(-t * 26)
            + filt(rng.standard_normal(len(t)), 'low', 1500) * np.exp(-t * 120) * .5) * v


def tak(v=1.0):
    n = rng.standard_normal(int(.16 * SR)); t = np.arange(len(n)) / SR
    return (filt(n, 'band', [1500, 6500]) * np.exp(-t * 60) * .9 + np.sin(2 * np.pi * 690 * t) * np.exp(-t * 48) * .5 + np.sin(2 * np.pi * 1130 * t) * np.exp(-t * 60) * .3) * v


def riqq(v=1.0, d=34):
    t = np.arange(int(.22 * SR)) / SR
    return (sum(np.sin(2 * np.pi * f * t + f) for f in (5230, 6420, 7610, 8890)) * .2 + filt(rng.standard_normal(len(t)), 'high', 6000) * .6) * np.exp(-t * d) * v


class Piece:
    def __init__(self, bpm, bars, beats=4):
        self.beat = 60 / bpm; self.n = int(round(bars * beats * self.beat * SR)); self.parts = {}
    def add(self, part, at, sound):
        i = (int(at * self.beat * SR) + np.arange(len(sound))) % self.n
        np.add.at(self.parts.setdefault(part, np.zeros(self.n)), i, sound)
    def tune(self, part, play, start, text, v=1.0):
        """Notes as 'G4:1 A4:.5 -:.5'; a ~ before a note adds a quick turn on the note above."""
        at = start
        for word in text.split():
            note, beats = word.split(':'); beats = float(beats)
            if note != '-':
                soft = v * (1 if at % 1 == 0 else .82) * rng.uniform(.93, 1.05); late = rng.uniform(0, .012)
                if note[0] == '~':
                    note = note[1:]; f = hz(note); above = f * 2 ** ((1 if note[0] in 'EB' or note[1] == '#' else 2) / 12)
                    self.add(part, at + late, play(f, .1, soft * .7)); self.add(part, at + .12 + late, play(above, .1, soft * .55)); self.add(part, at + .24 + late, play(f, (beats - .24) * self.beat, soft))
                else: self.add(part, at + late, play(hz(note), beats * self.beat, soft))
            at += beats
        return at
    def room(self, x, wet):
        """A small room, going round the loop."""
        t = np.arange(int(.9 * SR)); tail = filt(rng.standard_normal(len(t)), 'band', [350, 5200]) * np.exp(-t / SR * 6.5); tail[:int(.012 * SR)] = 0
        y = np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(np.pad(tail / np.sqrt((tail ** 2).sum()), (0, self.n - len(tail)))), self.n)
        return x + y * wet
    def save(self, name, levels, wet, loud):
        out = 0
        for part, level in levels.items():
            x = self.parts[part]; out = out + self.room(x / np.sqrt((x ** 2).mean()), wet.get(part, .3)) * level
        out = np.fft.irfft(np.fft.rfft(out) * (np.fft.rfftfreq(self.n, 1 / SR) > 45), self.n)
        out = np.tanh(out / np.sqrt((out ** 2).mean()) * loud); out *= .89 / np.abs(out).max()
        with wave.open(f'Assets/Resources/Audio/{name}.wav', 'wb') as f:
            f.setnchannels(1); f.setsampwidth(2); f.setframerate(SR); f.writeframes((out * 32767).astype('<i2').tobytes())
        print(name, round(self.n / SR, 1), 's, loudness', round(float(20 * np.log10(np.sqrt((out ** 2).mean()))), 1), 'dB, seam', round(float(abs(out[0] - out[-1])), 3))


CHORDS = {'Am': 'A3 C4 E4', 'Dm': 'A3 D4 F4', 'G': 'B3 D4 G4', 'C': 'G3 C4 E4', 'F': 'A3 C4 F4', 'E': 'G#3 B3 E4', 'Em': 'G3 B3 E4'}
ROOT = {'Am': 'A2', 'Dm': 'D2', 'G': 'G2', 'C': 'C3', 'F': 'F2', 'E': 'E2', 'Em': 'E2'}


def menu():
    """Bright and lively: a maqsum beat under an oud tune, 16 bars."""
    p = Piece(102, 16)
    chords = 'C G Am F C G F C Am F G C F C G C'.split()
    for b, c in enumerate(chords):
        at = b * 4
        p.add('pad', at, pad([hz(n) for n in CHORDS[c].split()], 4 * p.beat))
        r = hz(ROOT[c])
        for s, l, k in ((0, 1.3, 1), (1.5, .4, 1.5), (2, 1, 1), (3, .5, 1), (3.5, .5, 1.5)): p.add('bass', at + s, bass(r * k, l * p.beat, 1 if s in (0, 2) else .7))
        for s, h in ((0, 'd'), (.5, 't'), (1.5, 't'), (2, 'd'), (3, 't')): p.add('drum', at + s, dum() if h == 'd' else tak())
        for s in ((.75, 2.5, 3.5, 3.75) if b % 4 != 3 else (.75, 1, 2.5, 2.75, 3.25, 3.5, 3.75)): p.add('drum', at + s, tak(.38))
        for s in range(8): p.add('riqq', at + s / 2, riqq(1 if s % 2 else .45, 24 if s == 5 else 42))
        up = CHORDS[c].split() # a light ripple of the chord between the tune's notes
        for k, s in enumerate((.5, 1, 2.5, 3)): p.add('qanun', at + s, qanun(hz(up[(k + b) % 3]) * 2, .25, .8))
    a = 'G4:1 E4:.5 G4:.5 ~C5:1 B4:.5 A4:.5  B4:.5 G4:.5 D4:.5 G4:.5 ~B4:1.5 -:.5 '
    p.tune('oud', oud, 0, a + 'A4:.5 C5:.5 B4:.5 A4:.5 E4:1 A4:1  G4:.5 F4:.5 A4:.5 G4:.5 F4:1 -:1 '
           + a + 'A4:.5 G4:.5 F4:.5 A4:.5 G4:.5 F4:.5 E4:.5 D4:.5  E4:.5 D4:.5 C4:2 -:1')
    b = 'C5:1.5 B4:.5 A4:1 E4:1  F4:.5 A4:.5 C5:1 ~A4:1 F4:1  G4:.5 A4:.5 B4:.5 C5:.5 D5:1 B4:1  C5:1 G4:.5 E4:.5 G4:1 -:1 '
    p.tune('oud', oud, 32, b + 'A4:.5 C5:.5 F5:1 E5:.5 D5:.5 C5:1  E5:.5 D5:.5 C5:.5 G4:.5 E4:1 G4:1  ~B4:1 A4:.5 G4:.5 D5:.5 B4:.5 G4:.5 B4:.5  C5:1 -:.5 G4:.5 C5:1 -:1', .95)
    p.tune('flute', flute, 32, 'E5:3 -:1 F5:2 E5:1 C5:1 D5:3 -:1 E5:2 G5:1 -:1 A5:3 G5:1 G5:2 E5:1 -:1 D5:2 G5:2 E5:3 -:1')
    p.save('music_menu', {'pad': .30, 'bass': .62, 'drum': .55, 'riqq': .13, 'qanun': .22, 'oud': .95, 'flute': .22}, {'oud': .35, 'qanun': .6, 'flute': .7, 'drum': .15, 'bass': 0, 'riqq': .2}, .42)


def match():
    """Calmer, to play under a whole match: 20 bars, long rests, no loud drum."""
    p = Piece(84, 20)
    chords = 'Am F G Am Dm Am E Am F G C Am Dm G C F Dm Am E Am'.split()
    for b, c in enumerate(chords):
        at = b * 4; tones = [hz(n) for n in CHORDS[c].split()]
        p.add('pad', at, pad(tones, 4 * p.beat)); r = hz(ROOT[c])
        for s, l, k in ((0, 2, 1), (2.5, .5, 1.5), (3, 1, 1)): p.add('bass', at + s, bass(r * k, l * p.beat, 1 if s == 0 else .6))
        for s, h, v in ((0, 'd', .9), (1, 't', .4), (1.5, 't', .6), (2, 'd', .6), (3, 't', .6)): p.add('drum', at + s, dum(v) if h == 'd' else tak(v))
        for s in range(4): p.add('riqq', at + s + .5, riqq(.7, 40))
        order = (0, 1, 2, 1, 2, 1) if b % 2 else (0, 2, 1, 2, 1, 0)
        for k, s in enumerate((0, .5, 1, 2, 2.5, 3)): p.add('qanun', at + s, qanun(tones[order[k]] * 2, .3, .9 if k == 0 else .6))
    p.tune('oud', oud, 0, 'E4:1 A4:1 B4:.5 C5:.5 B4:1  ~A4:2 -:2  B4:.5 A4:.5 G4:1 D4:1 G4:1  A4:2.5 -:1.5')
    p.tune('oud', oud, 16, 'D5:1 C5:.5 B4:.5 A4:1 F4:1  ~E4:1.5 -:2.5  G#4:.5 A4:.5 B4:1 ~D5:1 B4:1  C5:.5 B4:.5 A4:2 -:1')
    p.tune('flute', flute, 32, 'C5:3 A4:1 B4:2 D5:1 -:1 E5:3 D5:.5 C5:.5 A4:2 -:2')
    p.tune('oud', oud, 48, '-:2 D4:.5 F4:.5 A4:1  B4:1 A4:.5 G4:.5 ~D5:1 -:1  E5:1 D5:.5 C5:.5 G4:1 -:1  A4:.5 C5:.5 A4:1 F4:1 -:1')
    p.tune('oud', oud, 64, 'F4:1 A4:.5 D5:.5 C5:1 A4:1  ~B4:1 A4:1 E4:1 -:1  G#4:.5 B4:.5 D5:.5 C5:.5 B4:1 G#4:1  A4:2.5 -:1.5')
    p.save('music_match', {'pad': .42, 'bass': .5, 'drum': .28, 'riqq': .06, 'qanun': .3, 'oud': .8, 'flute': .3}, {'oud': .5, 'qanun': .8, 'flute': .8, 'drum': .25, 'bass': 0, 'riqq': .3}, .36)


if __name__ == '__main__':
    menu(); match()
