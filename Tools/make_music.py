"""The game's music, all of it our own. The notes are written here and played
by the FluidR3 orchestra samples (Frank Wen, MIT licence),
so nobody else's tune is in it and it costs nothing.

    apt-get install fluidsynth fluid-soundfont-gm ffmpeg; pip install mido numpy scipy
    python3 Tools/make_music.py [folder for wav copies [menu|match]]
        -> Assets/Resources/Audio/music_menu.ogg, music_match.ogg

music_menu   a heroic theme in D major: horns, then strings, then everybody
music_match  two more tunes, one noble and one of today's Egypt, soft enough for a whole match
Each is a loop: it is played three times and the middle one is kept.
"""
import os
import subprocess
import sys
import tempfile
import warnings
from multiprocessing import Pool
import mido
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

warnings.filterwarnings('ignore', category=wavfile.WavFileWarning)
SR, TICKS = 44100, 480
FONT = '/usr/share/sounds/sf2/FluidR3_GM.sf2'
SCALE = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}
HORN, STRINGS, PIZZ, HARP, CELLO, BASS, CHOIR, TRUMPET, FLUTE, BELLS, TIMPANI, GUITAR, TAIKO = 60, 48, 45, 46, 42, 43, 52, 56, 73, 9, 47, 24, 116
DRUMS = -1


def key(note): return SCALE[note[0]] + (note[1] == '#') - (note[1] == 'b') + 12 * (int(note[-1]) + 1)


# chord: bass note, then the notes above it
CHORDS = {'D': 'D2 A3 D4 F#4', 'A/C#': 'C#2 A3 C#4 E4', 'Bm': 'B1 B3 D4 F#4', 'G': 'G1 B3 D4 G4', 'D/F#': 'F#2 A3 D4 F#4', 'Em': 'E2 B3 E4 G4',
          'A': 'A1 A3 C#4 E4', 'F#m': 'F#2 A3 C#4 F#4', 'Asus': 'A1 A3 D4 E4', 'G/B': 'B1 B3 D4 G4',
          'C': 'C2 G3 C4 E4', 'Am': 'A1 A3 C4 E4', 'F': 'F1 A3 C4 F4', 'Dm': 'D2 A3 D4 F4', 'E': 'E2 G#3 B3 E4'}
THEME = 'D4:1 F#4:.5 G4:.5 A4:2 C#5:1.5 B4:.5 A4:1 E4:1 B4:1 C#5:.5 D5:.5 F#5:2 E5:1 D5:1 B4:2 A4:1 D5:.5 E5:.5 F#5:2 G5:1 F#5:.5 E5:.5 D5:1 B4:1 '
OPEN = THEME + 'E5:1 D5:.5 B4:.5 G4:1 B4:1 A4:3 -:1'      # ends asking
CLOSED = THEME + 'E5:1 F#5:.5 E5:.5 C#5:1 E5:1 D5:3 -:1'  # ends at home
LIFT = 'F#5:3 E5:.5 D5:.5 C#5:2 A4:2 B4:1 D5:1 G5:1.5 F#5:.5 F#5:2 D5:1 -:1 E5:1 G5:1 B5:1.5 A5:.5 F#5:3 -:1 G5:1 F#5:.5 E5:.5 D5:1 E5:1 C#5:2 E5:2'
OPEN_CHORDS = 'D A/C# Bm G D/F# G Em A'.split()
CLOSED_CHORDS = 'D A/C# Bm G D/F# G A D'.split()
LIFT_CHORDS = 'Bm F#m G D Em Bm G A'.split()


class Piece:
    def __init__(self, bpm, bars):
        self.bpm, self.beats, self.parts, self.rng = bpm, bars * 4, {}, np.random.default_rng(7)

    def note(self, part, at, k, beats, v):
        late = self.rng.uniform(0, .012) * self.bpm / 60
        self.parts.setdefault(part, []).append((at + late, k, beats, int(np.clip(v + self.rng.uniform(-4, 4), 1, 127))))

    def tune(self, part, at, text, v, up=0, joined=1.03):
        """'G4:1 -:.5': longer and higher notes are a little stronger, as a player would do."""
        for word in text.split():
            name, beats = word.split(':'); beats = float(beats)
            if name != '-': self.note(part, at, key(name) + up, beats * joined, v + (5 if at % 4 == 0 else 0) + min(6, beats * 2) + (key(name) - 74) * .5)
            at += beats

    def chord(self, part, at, name, beats, v, up=0, which=(1, 2, 3)):
        for i in which: self.note(part, at, key(CHORDS[name].split()[i]) + up, beats, v)

    def render(self, job):
        """One part, alone, three times round; the middle one."""
        part, program = job
        drum = program == DRUMS
        m = mido.MidiFile(ticks_per_beat=TICKS); t = mido.MidiTrack(); m.tracks.append(t)
        t.append(mido.MetaMessage('set_tempo', tempo=mido.bpm2tempo(self.bpm)))
        ch = 9 if drum else 0
        t.append(mido.Message('program_change', channel=ch, program=48 if drum else program))
        events = []
        for turn in range(3):
            for at, k, beats, v in self.parts[part]:
                a = (at + turn * self.beats) * TICKS
                events += [(int(a), 1, k, v), (int(a + beats * TICKS), 0, k, 0)]
        now = 0
        for at, on, k, v in sorted(events):
            t.append(mido.Message('note_on' if on else 'note_off', channel=ch, note=k, velocity=v, time=at - now)); now = at
        n = int(round(self.beats * 60 / self.bpm * SR))
        with tempfile.TemporaryDirectory() as d:
            m.save(d + '/a.mid')
            subprocess.run(['fluidsynth', '-niq', '-R', '0', '-C', '0', '-g', '.5', '-r', str(SR), '-O', 'float', '-T', 'wav', '-F', d + '/a.wav', FONT, d + '/a.mid'], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            x = wavfile.read(d + '/a.wav')[1].astype(float)
        x = np.pad(x, ((0, max(0, 2 * n - len(x))), (0, 0)))
        out, f = x[n:2 * n].copy(), 2000  # the last moments run into the first ones
        w = np.linspace(0, 1, f)[:, None]
        out[-f:] = out[-f:] * (1 - w) + x[n - f:n] * w
        return part, out


def hall(n, seconds, rng):
    t = np.arange(int(seconds * 1.4 * SR)) / SR
    tail = sosfilt(butter(2, [250, 4800], 'band', fs=SR, output='sos'), rng.standard_normal((len(t), 2)), axis=0) * np.exp(-t * 6.9 / seconds)[:, None]
    tail[:int(.022 * SR)] = 0
    return np.pad(tail / np.sqrt((tail ** 2).sum(0)), ((0, n - len(t)), (0, 0)))


def mix(name, piece, parts, loud, soften, copy):
    """parts: name -> (instrument, level in dB, left -1 .. right 1, share of the hall)"""
    with Pool(4) as pool: stems = dict(pool.map(piece.render, [(p, v[0]) for p, v in parts.items()]))
    dry = wet = 0
    for part, (_, level, side, far) in parts.items():
        x = stems[part].mean(1)
        active = np.abs(x) > np.abs(x).max() * .02
        x = x / np.sqrt((x[active] ** 2).mean()) * 10 ** (level / 20)  # as loud as asked while it plays
        a = (side + 1) * np.pi / 4
        lr = np.stack([x * np.cos(a), x * np.sin(a)], 1) * 1.2
        dry = dry + lr * (1 - far * .4); wet = wet + lr * far
    n = len(dry)
    room = np.fft.irfft(np.fft.rfft(wet, axis=0) * np.fft.rfft(hall(n, 2.0, np.random.default_rng(3)), axis=0), n, axis=0)
    out = np.fft.rfft(dry + room, axis=0)
    f = np.fft.rfftfreq(n, 1 / SR)[:, None]
    shape = 1 / (1 + (38 / np.maximum(f, 1)) ** 4)                         # nothing a phone cannot play
    shape = shape * 10 ** (-soften * np.exp(-(np.log2(np.maximum(f, 1) / 2600) / 1.1) ** 2) / 20)  # room for dice, coins and voices
    shape = shape * 10 ** (7 / (1 + (4500 / np.maximum(f, 1)) ** 3) / 20)       # air: the samples are a little dull
    out = np.fft.irfft(out * shape, n, axis=0)
    out *= 10 ** (loud / 20) / np.sqrt((out ** 2).mean())
    out = np.where(np.abs(out) > .6, np.sign(out) * (.6 + .32 * np.tanh((np.abs(out) - .6) / .32)), out)
    path = (copy or tempfile.gettempdir()) + '/' + name + '.wav'
    wavfile.write(path, SR, (out * 32767).astype(np.int16))
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', path, '-c:a', 'libvorbis', '-q:a', '6', '-map_metadata', '-1', f'Assets/Resources/Audio/{name}.ogg'], check=True)
    if not copy: os.remove(path)
    print(name, round(n / SR, 1), 's, peak', round(float(np.abs(out).max()), 2), 'seam', np.round(np.abs(out[0] - out[-1]).max(), 4))


def menu(copy):
    p = Piece(98, 32)
    chords = OPEN_CHORDS + CLOSED_CHORDS + LIFT_CHORDS + CLOSED_CHORDS
    full = lambda b: b >= 24
    for b, c in enumerate(chords):
        at, tones = b * 4, CHORDS[c].split(); low = key(tones[0]) + 12
        lively = 1 if b < 8 else 2 if b < 16 else 0 if b < 20 else 1 if b < 24 else 3
        p.chord('strings', at, c, 4.05, 58 + lively * 5)
        if 16 <= b: p.chord('choir', at, c, 4.05, 60 + 8 * full(b))
        # the walk of the low strings gives the pace, without a drum kit
        for s, k, v in ((0, 0, 84), (1.5, 0, 62), (2, 7 if c not in ('A/C#', 'D/F#', 'G/B') else 0, 74), (3, 0, 66), (3.5, 0, 58)): p.note('bass', at + s, low + k, .45 if s else .9, v)
        for s in range(8):
            if lively == 0 and s % 2: continue
            p.note('pizz', at + s / 2, key(tones[(1, 3, 2, 3)[s % 4]]) + 12, .4, (74 if s % 4 == 0 else 56) + lively * 3)
        if lively >= 2:
            for s in (0, .5, 1, 2, 2.5, 3): p.note('cello', at + s, key(tones[1]) - 12, .3, 82 if s in (0, 2) else 60)
        p.note('timpani', at, low, 1, 70 + lively * 8)
        if lively >= 2: p.note('timpani', at + 3, low, .5, 52); p.note('timpani', at + 3.5, low, .5, 60)
        if b % 8 == 7:
            for i in range(8): p.note('timpani', at + 2 + i / 4, low, .25, 44 + i * 6)
        if lively:
            for s in (1, 3): p.note('shake', at + s, 54, .2, 62 + lively * 6)
            for s in (.5, 1.5, 2.5, 3.5): p.note('shake', at + s, 54, .2, 36 + lively * 4)
        if b in (16, 24): p.note('swell', at, 49, 4, 72 if b == 16 else 92)
        for i, k in enumerate((1, 2, 3, 1, 2, 3)):
            if 16 <= b < 24: p.note('harp', at + i / 2, key(tones[k]) + 12 * (i // 3), 1.5, 66)
    p.tune('horn', 0, OPEN, 84); p.tune('horn', 32, CLOSED, 88); p.tune('horn', 96, CLOSED, 98)
    p.tune('high', 32, CLOSED, 78, 12); p.tune('high', 64, LIFT, 84); p.tune('high', 96, CLOSED, 92, 12)
    p.tune('trumpet', 96, CLOSED, 78)
    # a second voice that moves while the theme rests
    p.tune('second', 32, '-:2 F#4:1 A4:1 -:2 C#4:1 E4:1 D4:2 B3:2 G4:2 D4:2 -:2 A4:1 F#4:1 D4:2 G4:2 E4:2 A4:2 F#4:2 A4:1 -:1', 74)
    p.tune('second', 64, 'D4:2 F#4:2 A4:2 F#4:2 G4:2 B4:2 A4:2 F#4:2 G4:2 E4:2 D4:2 F#4:2 B4:2 G4:2 A4:4', 78)
    p.tune('second', 96, 'F#4:2 A4:2 E4:2 C#4:2 D4:2 F#4:2 G4:2 D4:2 F#4:2 A4:2 B4:2 G4:2 A4:2 G4:2 F#4:3 -:1', 84)
    for at in (2, 34, 98): p.tune('bells', at, 'A5:.5 D6:.5 F#6:1', 60)
    for at in (60, 124): p.tune('bells', at, 'A5:.5 B5:.5 D6:.5 E6:.5 F#6:1', 56)
    mix('music_menu', p, {'strings': (STRINGS, -9, -.2, .5), 'choir': (CHOIR, -13, 0, .8), 'bass': (BASS, -7, .15, .15), 'pizz': (PIZZ, -11, -.45, .35), 'cello': (CELLO, -13, .4, .25),
        'timpani': (TIMPANI, -11, .1, .4), 'shake': (DRUMS, -24, .35, .3), 'swell': (DRUMS, -19, -.1, .5), 'harp': (HARP, -11, .5, .6), 'horn': (HORN, -2, -.1, .45), 'high': (STRINGS, -5, -.3, .5),
        'trumpet': (TRUMPET, -10, .25, .5), 'second': (HORN, -11, .4, .55), 'bells': (BELLS, -21, .3, .7)}, -17, 2, copy)


def low(chord): return key(CHORDS[chord].split()[0]) + 12


def drum(p, part, at, hits, k, v):
    for s, share in hits: p.note(part, at + s, k, .2, v * share)


def grand(p, start):
    """Noble and steady, B minor: horns, strings and soft big drums, 32 bars."""
    theme = 'F#4:3 E4:.5 F#4:.5 D4:3 -:1 A4:3 B4:.5 A4:.5 E4:3 -:1 D5:2 C#5:1 B4:1 '
    asks = theme + 'B4:1 A4:1 G4:2 F#4:2 A4:2 A4:3 -:1'
    home = theme + 'B4:1 A4:1 G4:2 A4:2 C#5:2 B4:3 -:1'
    lift = 'B4:2 D5:2 C#5:2 E5:2 F#5:3 E5:.5 D5:.5 D5:2 B4:2 B4:2 G4:2 A4:2 C#5:2 B4:3 -:1 -:4'
    chords = ('Bm G D A Bm G D A ' + 'Bm G D A Bm G A Bm ' + 'G A D Bm G A Bm A ' + 'Bm G D A Bm G A Bm').split()
    for b, c in enumerate(chords):
        at, t = start + b * 4, CHORDS[c].split(); k = key(t[1]) - 12
        p.chord('strings', at, c, 4.05, 58 if b < 24 else 68)
        p.note('bass', at, low(c), 3.9, 76)
        for s in range(8): p.note('cello', at + s / 2, (k, k, key(t[2]) - 12, k)[s % 4], .35, (80 if s % 4 == 0 else 58) + (6 if b >= 16 else 0))
        drum(p, 'taiko', at, ((0, 1), (1.5, .6), (2, .8), (3.5, .55)) if b >= 8 else ((0, .9), (2, .6)), 45, 78)
        if b >= 16: p.chord('choir', at, c, 4.05, 58)
        if b >= 8: drum(p, 'shake', at, ((1, 1), (3, 1), (2.5, .5), (3.5, .5)), 54, 54)
    p.tune('horn', start, asks, 78); p.tune('high', start + 32, home, 76, 12); p.tune('horn', start + 64, lift, 82)
    p.tune('high', start + 64, lift, 68); p.tune('horn', start + 96, home, 86); p.tune('high', start + 96, home, 78, 12)


def city(p, start):
    """Egypt today, A minor: a guitar tune, strings that answer it, hand drums, 32 bars."""
    theme = 'E5:.5 D5:.5 C5:.5 B4:.5 A4:1 C5:1 B4:.5 C5:.5 D5:1 B4:1 -:1 A4:.5 C5:.5 F5:1 E5:.5 D5:.5 C5:1 E5:2 -:2 D5:.5 F5:.5 A5:1 F5:1 D5:1 C5:.5 E5:.5 A4:1 -:2 '
    asks = theme + 'B4:1 D5:1 G5:1 F5:1 E5:3 -:1'
    home = theme + 'B4:1 D5:.5 C5:.5 B4:1 G4:1 A4:3 -:1'
    lift = 'C5:3 A4:1 B4:2 D5:2 C5:1 E5:1 A5:2 G5:3 -:1 F5:2 A5:2 G5:2 D5:2 E5:3 -:1 -:4'
    chords = ('Am G F C Dm Am G C ' + 'Am G F C Dm Am G Am ' + 'F G Am Em F G C E ' + 'Am G F C Dm Am G Am').split()
    for b, c in enumerate(chords):
        at, t = start + b * 4, CHORDS[c].split()
        p.chord('city_strings', at, c, 4.05, 52)
        for s, k, l in ((0, 0, 1.3), (1.5, 7, .4), (2, 0, .9), (3.5, 0, .4)): p.note('city_bass', at + s, low(c) + k, l, 80 if s in (0, 2) else 62)
        for i in range(8): p.note('harp', at + i / 2, key(t[(1, 3, 2, 3)[i % 4]]) + 12, .8, 52)
        drum(p, 'conga', at, ((0, 1), (2, .9)), 64, 74); drum(p, 'hand', at, ((.5, .8), (1.5, .9), (3, 1), (3.5, .5)), 62, 70)
        if b >= 8: drum(p, 'city_shake', at, ((0, .5), (.5, .6), (1, 1), (1.5, .6), (2, .5), (2.5, .6), (3, 1), (3.5, .6)), 54, 54)
    p.tune('guitar', start, asks, 86); p.tune('guitar', start + 32, home, 86); p.tune('guitar', start + 96, home, 90)
    p.tune('city_high', start + 64, lift, 74); p.tune('flute', start + 64, lift, 64); p.tune('city_high', start + 96, home, 66)
    for at in (12, 44): p.tune('reply', start + at, '-:2 G4:.5 A4:.5 C5:1', 70)
    for at in (20, 52): p.tune('reply', start + at, '-:2 E4:.5 G4:.5 A4:1', 70)


def match(copy):
    """The two the owner chose, one after the other at the same pace, then round again."""
    p = Piece(100, 64)
    grand(p, 0); city(p, 128)
    mix('music_match', p, {'strings': (STRINGS, -9, -.2, .55), 'bass': (BASS, -9, .1, .2), 'cello': (CELLO, -9, .35, .25), 'taiko': (TAIKO, -12, 0, .4), 'choir': (CHOIR, -16, 0, .8),
        'shake': (DRUMS, -28, .35, .3), 'horn': (HORN, -4, -.1, .5), 'high': (STRINGS, -7, -.3, .55),
        'city_strings': (STRINGS, -12, -.2, .6), 'city_bass': (BASS, -6, .1, .15), 'harp': (HARP, -16, .45, .5), 'conga': (DRUMS, -12, 0, .2), 'hand': (DRUMS, -15, .25, .25),
        'city_shake': (DRUMS, -27, -.35, .25), 'guitar': (GUITAR, -2, -.05, .35), 'city_high': (STRINGS, -7, -.3, .5), 'flute': (FLUTE, -11, .3, .55), 'reply': (STRINGS, -8, -.3, .5)}, -19, 4, copy)


if __name__ == '__main__':
    copy = sys.argv[1] if len(sys.argv) > 1 else None
    which = sys.argv[2:] or ['menu', 'match']  # or only one of them
    if 'menu' in which: menu(copy)
    if 'match' in which: match(copy)
