"""The four music tracks.

Exploration, Tension and Battle share 96 BPM, 4/4, D minor (natural) and one 16-bar chord grid
(40 s; a bar is exactly 2.5 s = 110250 samples). Their lengths are multiples of the grid, so when all three
are started together and simply looped, they agree in beat AND harmony at every moment and can be
crossfaded at any bar. Menu uses the same chords and theme at 64 BPM.

Everything is written into circular buffers: tails, echoes and reverb of the last bar run on into
the first one, which is what makes the loops seamless.
"""
import numpy as np

import instruments as ins
from dsp import (SR, TAU, adsr, circular_convolve, circular_filter, db, decay, hp, hz,
                 impulse, k_weight, limit, lp, noise, ns, rng_for, shelf, sine, smooth_random, supersaw,
                 sweep_filter, tt)

SONGS = {
    "Menu": dict(bpm=64, bars=24, volume=0.70, use="main menu, lobby"),
    "Exploration": dict(bpm=96, bars=64, volume=0.45, use="in the match while nothing threatens"),
    "Tension": dict(bpm=96, bars=48, volume=0.50, use="enemies seen, base being captured, small skirmish"),
    "Battle": dict(bpm=96, bars=48, volume=0.60, use="larger fight, own base under attack"),
}

# eight chords: bass note, pad voicing. Exploration & co. give each two bars, the menu one.
GRID = [
    (38, (50, 57, 60, 64, 65)),   # Dm9
    (34, (53, 57, 58, 62, 65)),   # Bbmaj7
    (41, (53, 57, 60, 65, 67)),   # F add9
    (36, (52, 55, 62, 64, 67)),   # C add9
    (31, (55, 58, 62, 65, 69)),   # Gm9
    (33, (50, 57, 62, 65, 69)),   # Dm/A
    (34, (53, 57, 58, 62, 65)),   # Bbmaj7
    (33, (52, 55, 59, 64, 69)),   # A7sus/E minor colour: no leading note, so the loop never "ends"
]

# the theme of the game: (bar, beat, note, length in beats) over the 16-bar grid
THEME = [
    (0, 0, 74, 3), (0, 3, 76, 1), (1, 0, 77, 2), (1, 2, 76, 1), (1, 3, 72, 1), (2, 0, 74, 4), (3, 0, 69, 3),
    (4, 0, 72, 3), (4, 3, 74, 1), (5, 0, 69, 2), (5, 2, 67, 2), (6, 0, 64, 2), (6, 2, 67, 2), (7, 0, 74, 3.5),
    (8, 0, 70, 2), (8, 2, 72, 1), (8, 3, 74, 1), (9, 0, 77, 3), (9, 3, 74, 1),
    (10, 0, 76, 1), (10, 1, 77, 1), (10, 2, 81, 2), (11, 0, 79, 1), (11, 1, 77, 1), (11, 2, 74, 2),
    (12, 0, 77, 3), (12, 3, 76, 1), (13, 0, 74, 2), (13, 2, 72, 2), (14, 0, 74, 2), (14, 2, 76, 2), (15, 0, 69, 4),
]
# slow second voice, one note per chord
COUNTER = (57, 58, 60, 55, 62, 65, 62, 59)


class Song:
    def __init__(self, name):
        self.name = name
        s = SONGS[name]
        self.bars = s["bars"]
        self.beat = SR * 60 / s["bpm"]
        self.sec = 60 / s["bpm"]              # seconds per beat
        self.n = int(round(self.bars * 4 * self.beat))
        self.rng = rng_for("music/" + name)
        self.bus = {}

    def put(self, bus, x, bar, beat=0.0, gain=1.0, pan=0.0, human=0.0):
        """Add a mono or stereo note; anything past the end wraps to the start."""
        b = self.bus.setdefault(bus, np.zeros((2, self.n), np.float32))
        if x.ndim == 1:
            a = (pan + 1) * np.pi / 4
            x = np.array([x * np.cos(a), x * np.sin(a)]) * np.sqrt(2)
        i = int(round((bar * 4 + beat) * self.beat + self.rng.normal() * human * SR)) % self.n
        x = x * gain
        while x.shape[1]:
            k = min(self.n - i, x.shape[1])
            b[:, i:i + k] += x[:, :k]
            x, i = x[:, k:], 0

    def wash(self, bus, bands, rate, gain=1.0):
        """Slow wind: noise bands that swell independently on both sides."""
        b = self.bus.setdefault(bus, np.zeros((2, self.n), np.float32))
        for fc in bands:
            for ch in (0, 1):
                x = circular_filter(noise(self.n, self.rng, -2), fc * .75, fc * 1.3)
                b[ch] += gain * x / np.std(x) * np.maximum(0, .45 + smooth_random(self.n, self.rng, rate)) ** 1.5

    def pump(self, buses, hits, depth, tau=0.11):
        """Side-chain: make room for the kick."""
        g = np.ones(self.n)
        k = 1 - depth * np.exp(-tt(.6) / tau) * np.minimum(tt(.6) / .004, 1)
        for bar, beat in hits:
            i = (int((bar * 4 + beat) * self.beat) + np.arange(len(k))) % self.n
            g[i] = np.minimum(g[i], k)
        for b in buses:
            if b in self.bus:
                self.bus[b] *= g.astype(np.float32)

    def mixdown(self, desk, bright, target=-18.0, ceiling=-2.0):
        """desk: bus -> (loudness, low cut, high cut, hall send, echo send).
        Faders are set by measured loudness, not by guesswork about oscillator levels.
        bright: high shelf of the whole mix in dB."""
        master = np.zeros((2, self.n))
        hall, echo = np.zeros((2, self.n)), np.zeros((2, self.n))
        for name, (level, lo, hi, rev, dly) in desk.items():
            x = circular_filter(self.bus.pop(name).astype(float), lo, hi)
            x *= db(level - gated_loudness(x))
            master += x
            hall += rev * x
            echo += dly * x
        assert not self.bus, f"no fader for {list(self.bus)}"
        if echo.any():
            wet, d = np.zeros_like(echo), int(round(self.beat * .75))
            tap = circular_filter(echo, 250, 4200)
            for k in range(1, 7):               # dotted-eighth ping-pong
                tap = circular_filter(np.roll(tap, d, axis=1)[::-1], None, 3800, 1) * .62
                side = np.array([[1.0], [.35]]) if k % 2 else np.array([[.35], [1.0]])
                wet += tap * side
            master += .8 * wet
            hall += .35 * wet
        ir = impulse("hall", 2)
        master += .9 * circular_filter(np.array([circular_convolve(hall[c], ir[c]) for c in (0, 1)]), 140, 6500, 1)
        # low end to the middle, extremes off
        side = .8 * circular_filter((master[0] - master[1]) / 2, 130)
        mid = (master[0] + master[1]) / 2
        master = circular_filter(np.array([mid + side, mid - side]), 30, 12500)
        pad = SR * 3
        x = np.concatenate([master[:, -pad:], master, master[:, :pad]], axis=1)
        x = shelf(x, 1500, bright, "high")
        for _ in range(3):
            x = limit(x * db(target - gated_loudness(x[:, pad:-pad])), db(ceiling), .006)
        return x[:, pad:-pad]


def gated_loudness(x):
    """Integrated loudness after BS.1770 with absolute and relative gate."""
    p = np.sum(k_weight(np.concatenate([x[:, -SR:], x], axis=1))[:, SR:] ** 2, axis=0)
    c = np.concatenate([[0], np.cumsum(p)])
    w, h = ns(.4), ns(.1)
    e = (c[w::h] - c[:-w:h][:len(c[w::h])]) / w + 1e-14
    loud = lambda v: -0.691 + 10 * np.log10(np.mean(v))
    e = e[e > 10 ** ((-70 + .691) / 10)]
    if not len(e):
        return -70.0
    return loud(e[e > 10 ** ((loud(e) - 10 + .691) / 10)])


# ---------------------------------------------------------------- parts used by several tracks

def sub(f, dur, attack=.08, release=.5):
    e = adsr(dur, attack, 2.0, .85, release)
    t = np.arange(len(e)) / SR
    return (np.sin(TAU * f * t) + .32 * np.sin(TAU * 2 * f * t) + .14 * np.sin(TAU * 3 * f * t)) * e


def riser(rng, dur):
    n = ns(dur)
    u = np.arange(n) / n
    fc = 350 * 14 ** (u ** 1.3)
    x = np.array([sweep_filter(noise(n, rng, -2), fc, .9, "bp") for _ in (0, 1)])
    return x * u ** 2.4 * np.clip((1 - u) * n / ns(.03), 0, 1)


def cymbal(rng, dur=2.6, vel=1.0):
    x = np.array([lp(hp(rng.standard_normal(ns(dur)), 1900), 7500, 1) for _ in (0, 1)])
    return x * decay(dur, dur * .22, .004) * vel * np.clip((dur - tt(dur)) / .2, 0, 1)


def deep_call(rng, f, dur):
    """Far-away sliding tone, like something large answering."""
    t = tt(dur)
    fr = f * 2 ** ((2.0 * np.sin(np.pi * t / dur) + .15 * np.sin(TAU * 4.3 * t)) / 12)
    return (sine(fr) + .25 * sine(fr * 2) + .1 * sine(fr * 3)) * np.sin(np.pi * t / dur) ** 2


def staccato(f, dur, rng, bright=1.0):
    """Short string-section stroke."""
    x = supersaw(ins.const(f, dur), rng, 4, 13)
    x = sweep_filter(x, 500 + min(f * 6, 4200) * bright * np.exp(-tt(dur) / .09), .8)
    return x * decay(dur, dur * .42, .008) * np.clip((dur - tt(dur)) / .03, 0, 1)


def chord_at(bar):
    return GRID[(bar % 16) // 2]


def arp_notes(bar, lo=62, hi=87):
    return sorted(m + o for m in chord_at(bar)[1] for o in (0, 12, 24) if lo <= m + o <= hi)


def pads(s, bus, chord, bar, bars, timbre, gain, notes=None, shift=0, bright=(.3, .9), attack=1.2, release=2.2,
         swell=None):
    for m in (notes or GRID[chord][1]):
        x = ins.ensemble(float(hz(m + shift)), bars * 4 * s.sec, timbre, attack, release, bright, swell, s.rng)
        s.put(bus, x, bar, 0, gain)


# ---------------------------------------------------------------- tracks

def menu():
    s = Song("Menu")
    r = s.rng
    beat = s.sec
    for bar in range(24):
        c, cyc = bar % 8, bar // 8
        root, _ = GRID[c]
        g = (.85, 1.0, .95)[cyc]
        pads(s, "pad", c, bar, 1, "warm", g, attack=1.0, release=2.6)
        pads(s, "air", c, bar, 1, "air", (1, .8, 1)[cyc], GRID[c][1][2:], 12, attack=1.6, release=3)
        if cyc:
            pads(s, "choir", c, bar, 1, "choir", (0, .8, 1)[cyc], GRID[c][1][1:4], attack=1.3, release=2.4)
        s.put("sub", sub(hz(root), 3.7 * beat, .25, .8), bar, 0, (.8, 1, 1)[cyc])
        # broken chord of the piano, left hand
        order = (0, 1, 2, 4, 3, 2) if cyc else (0, 2, 4)
        for k, j in enumerate(order):
            pos = k * (.5 if cyc else 1.0)
            s.put("piano", ins.felt(hz(GRID[c][1][j]), 1.6 * beat, .35 + .1 * r.random(), r), bar, pos,
                  .34 * (1.15 if k == 0 else r.uniform(.75, 1)), -.25, .008)
    # theme in half the bars, i.e. twice as many notes a bar as in the match music
    for b, bt, m, d in THEME:
        bar, bt2 = b // 2, (b % 2) * 2 + bt / 2
        if b < 2 or 8 <= b < 10:                                   # first cycle: only a hint
            s.put("piano", ins.felt(hz(m), d / 2 * beat, .55, r), bar, bt2, .8, .15, .006)
        s.put("piano", ins.felt(hz(m), d / 2 * beat + .3, .72, r), bar + 8, bt2, .95, .15, .006)
        x = ins.ensemble(float(hz(m)), d / 2 * beat, "strings", .22, .8, (.4, .9), None, r)
        s.put("strings", x, bar + 16, bt2, .9 if b < 14 else .6)
        if d >= 2:
            s.put("bell", ins.glass(hz(m + 12), 2.6, .5, .7), bar + 16, bt2, .5, r.uniform(-.5, .5), .01)
        if cyc_edge(b):
            s.put("bell", ins.glass(hz(m + 12), 2.6, .45, .7), bar, bt2 + .5, .35, r.uniform(-.6, .6), .01)
    for c, m in enumerate(COUNTER):
        x = ins.ensemble(float(hz(m - 12 if m > 60 else m)), 4 * beat, "strings", .7, 1.2, (.3, .7), None, r)
        s.put("strings", x, 8 + c, 0, .55)
        s.put("strings", x, 16 + c, 0, .6)
    for bar, f in ((3, 196), (6.5, 147), (15.5, 220), (22.5, 165)):
        s.put("call", deep_call(r, f, 5.5), bar, 1, 1, r.uniform(-.6, .6))
    for bar in (8, 16):
        s.put("drum", ins.taiko(r, 50, .55, 2.0), bar, 0)
        s.put("rise", riser(r, 3.6), bar - 1, .16)
    s.put("drum", ins.taiko(r, 50, .4, 2.0), 0, 0)
    s.wash("wind", (420, 900, 1700), .12)
    return s.mixdown({"pad": (-24, 130, 3500, .45, 0), "air": (-33, 400, 6000, .8, .2),
                      "choir": (-30, 220, 4500, .8, 0), "sub": (-30, 32, 320, .05, 0),
                      "piano": (-22, 90, 6500, .45, .10), "strings": (-26, 160, 5500, .6, .05),
                      "bell": (-32, 500, 8000, .7, .5), "call": (-36, 120, 2000, 1.2, .3),
                      "drum": (-31, 32, 1500, .5, 0), "rise": (-38, 300, 6000, .5, 0),
                      "wind": (-41, 250, 5000, .3, 0)}, 5)


def cyc_edge(b):
    return b in (3, 7, 11, 15)


def exploration():
    s = Song("Exploration")
    r = s.rng
    beat = s.sec
    for p in range(32):
        bar, c, cyc = p * 2, p % 8, p // 8
        root, notes = GRID[c]
        pads(s, "pad", c, bar, 2, "warm", (.95, .9, 1, .85)[cyc], attack=1.3, release=2.6, bright=(.25, .85))
        pads(s, "air", c, bar, 2, "air", (1, .7, .8, 1)[cyc], notes[1:4], 12, attack=2.0, release=3)
        if cyc == 2 or (cyc == 1 and c >= 4):
            pads(s, "choir", c, bar, 2, "choir", 1 if cyc == 2 else .7, notes[1:4], attack=1.6, release=2.4)
        s.put("sub", sub(hz(root), 7.4 * beat, .3, .9), bar, 0, (.75, .95, 1, .7)[cyc])
        if cyc in (1, 2):
            m = COUNTER[c]
            x = ins.ensemble(float(hz(m - 12 if m > 60 else m)), 7.5 * beat, "strings", .9, 1.3, (.25, .75), None, r)
            s.put("cello", x, bar, 0, 1 if cyc == 1 else .7)
            s.put("drum", ins.taiko(r, 48, .45, 2.0), bar, 0, .9)
            if c % 2:
                s.put("drum", ins.taiko(r, 60, .3, 1.5), bar + 1, 3, .7)
    # arpeggio: eighths with gaps; rises and falls through the chord
    for bar in range(12, 56):
        level = np.interp(bar, (12, 20, 46, 55), (.35, 1, 1, .3))
        ns_ = arp_notes(bar)
        for k in range(8):
            if r.random() < (.80 if k % 2 == 0 else .62):
                i = (bar * 8 + k) % (2 * len(ns_) - 2)
                m = ns_[i if i < len(ns_) else 2 * len(ns_) - 2 - i]
                s.put("arp", ins.pluck(hz(m), .42, .35 + .35 * level * r.random(), r), bar, k * .5,
                      level * (1 if k in (0, 3, 6) else .65) * r.uniform(.8, 1), r.uniform(-.55, .55), .005)
    for b, bt, m, d in THEME:
        s.put("lead", ins.felt(hz(m), d * beat, .6, r), 32 + b, bt, 1, .1, .008)
        s.put("bell", ins.glass(hz(m + 12), 2.4, .5, .6), 32 + b, bt, .32, .25, .01)
        if b in (0, 1, 8, 9, 14):                       # fragments answer from afar in the calm parts
            s.put("bell", ins.glass(hz(m), 2.8, .5, .75), b + (2 if b < 2 else 0), bt, .8, r.uniform(-.5, .5), .012)
        if b in (0, 1, 2, 12, 13):
            s.put("lead", ins.felt(hz(m - 12), d * beat, .45, r), 48 + b, bt, .8, -.15, .01)
    for bar, f in ((5, 147), (13.5, 110), (30.5, 175), (55, 131), (61, 98)):
        s.put("call", deep_call(r, f, 6), bar, 0, 1, r.uniform(-.7, .7))
    for bar in (16, 32):
        s.put("rise", riser(r, 4.8), bar - 2, .3)
    s.wash("wind", (380, 850, 1600), .09)
    return s.mixdown({"pad": (-23, 130, 3200, .5, 0), "air": (-32, 400, 6000, .8, .2),
                      "choir": (-30, 220, 4500, .8, 0), "sub": (-30, 32, 320, .05, 0),
                      "cello": (-27, 80, 3500, .5, 0), "arp": (-27, 200, 6500, .4, .45),
                      "lead": (-24, 120, 6500, .5, .22), "bell": (-30, 450, 8000, .7, .5),
                      "call": (-34, 90, 1800, 1.2, .3), "drum": (-31, 32, 1400, .6, 0),
                      "rise": (-39, 300, 6000, .5, 0), "wind": (-39, 250, 5000, .3, 0)}, 5)


def tension():
    s = Song("Tension")
    r = s.rng
    beat = s.sec
    up = np.linspace(0, 1, 40)
    for p in range(24):
        bar, c, cyc = p * 2, p % 8, p // 8
        root, notes = GRID[c]
        low = [m - 12 if m > 58 else m for m in notes[:3]]
        pads(s, "pad", c, bar, 2, "strings", (.8, .9, 1)[cyc], low, bright=(.12, .5), attack=.9, release=1.6)
        pads(s, "choir", c, bar, 2, "choir", (.6, .8, 1)[cyc], (50, 57), attack=1.4, release=2)
        if c % 2:   # high semitone cluster E-F, growing out of nothing
            pads(s, "high", c, bar, 2, "strings", .4 + .3 * cyc, (76, 77), bright=(.15, .8), attack=3.6,
                 release=.7, swell=up ** 2)
        if cyc == 2:
            for m in notes[1:4]:
                x = ins.ensemble(float(hz(m + 12)), 8 * beat, "strings", .5, .5, (.25, .9), None, r)
                t = np.arange(x.shape[1]) / SR
                x *= .45 + .55 * np.abs(np.sin(np.pi * t / (beat / 4)))      # bowed tremolo in sixteenths
                s.put("trem", x, bar, 0, .5 + .5 * c / 7)
        s.put("sub", sub(hz(26 if cyc == 0 else root), 7.6 * beat, .1, .4), bar, 0, 1)
        if c % 2 == 0:
            for m in (root + 12, root + 19):
                s.put("horn", ins.brass(hz(m), 3.2 * beat, r, .55, .9, 1.2), bar, 0, .7 + .15 * cyc, r.uniform(-.3, .3))
    accent = (1, .45, .65, .5, .85, .45, .7, .6)
    for bar in range(48):
        cyc, c = bar // 16, (bar % 16) // 2
        root, notes = GRID[c]
        grow = (bar % 16) / 15
        b = 38 if cyc == 0 else (root + 12 if root < 36 else root)
        for k in range(8):
            s.put("bass", ins.bass(hz(b), .27, .35 + .45 * grow * accent[k] + .12 * cyc, r), bar, k * .5,
                  accent[k], 0, .002)
        for k in range(16):
            if k % 4 == 0 or (k % 2 == 0 and bar >= 8) or (bar >= 32 and r.random() < .7):
                s.put("tick", ins.tick(r, 1, 2100 if k % 8 else 1650), bar, k * .25,
                      (1 if k % 4 == 0 else .5) * r.uniform(.75, 1), .35 if k % 4 else -.35, .003)
        s.put("drum", ins.taiko(r, 47, .7, 1.6), bar, 0, .9)
        s.put("drum", ins.taiko(r, 50, .5, 1.4), bar, .75, .6)
        if cyc:
            s.put("drum", ins.taiko(r, 84, .45, .8), bar, 2.5, .45, .3)
            if bar % 4 == 3:
                for k in range(6):
                    s.put("drum", ins.taiko(r, 92 - 5 * k, .4 + .08 * k, .7), bar, 2.5 + k * .25, .5, .4 - .16 * k, .004)
        if bar >= 16 and bar % 16 < 15:
            pat = (62, 65, 64, 62, 69, 65, 64, 60) if c in (0, 5) else [notes[j] + (12 if notes[j] < 60 else 0)
                                                                      for j in (1, 3, 2, 1, 4, 3, 2, 0)]
            for k in range(16):
                if (k * 3) % 8 < (4 if cyc == 1 else 6):
                    s.put("arp", ins.pluck(hz(pat[k % 8]), .2, .25 + .5 * grow, r), bar, k * .25,
                          (1 if k % 4 == 0 else .6) * r.uniform(.8, 1), .5 * np.sin(k), .003)
    # the head of the theme, darkened with an E flat
    for start in (16 + 4, 16 + 12, 32 + 4):
        for bt, m, d in ((0, 62, 2.5), (3, 64, .9), (4, 65, 2), (6, 63, 2), (8, 62, 5)):
            s.put("lead", ins.felt(hz(m), d * beat, .7, r), start, bt, .9, -.1, .006)
            x = ins.ensemble(float(hz(m)), d * beat, "strings", .25, .8, (.2, .7), None, r)
            s.put("cello", x, start, bt, .8)
    for bar in (0, 8, 16, 24, 32, 40):
        s.put("metal", ins.metal_hit(r, 1, (98, 123, 98, 110, 87, 98)[bar // 8], 3.2), bar, 0, .8, r.uniform(-.4, .4))
        s.put("rise", riser(r, 4.9), bar - 2, 0, .5 + .5 * (bar % 16 == 0))
    s.wash("wind", (300, 650, 1300), .15)
    return s.mixdown({"pad": (-25, 90, 3000, .45, 0), "choir": (-29, 150, 2600, .7, 0),
                      "high": (-34, 500, 6500, .8, .1), "trem": (-29, 250, 6500, .5, 0),
                      "sub": (-32, 30, 260, 0, 0), "horn": (-28, 60, 2600, .5, 0),
                      "bass": (-24, 55, 3000, .12, 0), "tick": (-32, 700, 8000, .35, .25),
                      "drum": (-27, 36, 3500, .4, 0), "arp": (-28, 200, 5500, .3, .35),
                      "lead": (-28, 120, 5500, .6, .3), "cello": (-29, 100, 3500, .5, 0),
                      "metal": (-34, 80, 4000, 1.0, .2), "rise": (-33, 250, 7000, .4, 0),
                      "wind": (-38, 200, 4000, .3, 0)}, 6)


def battle():
    s = Song("Battle")
    r = s.rng
    beat = s.sec
    calm = lambda bar: 32 <= bar < 40                  # half-time breakdown before the last climb
    kicks = []
    for p in range(24):
        bar, c, cyc = p * 2, p % 8, p // 8
        root, notes = GRID[c]
        pads(s, "pad", c, bar, 2, "strings", .9 if not calm(bar) else .7, notes, bright=(.3, .8), attack=.25,
             release=.9)
        if calm(bar) or cyc == 1:
            pads(s, "choir", c, bar, 2, "choir", 1.1 if calm(bar) else .7, notes[1:], bright=(.5, 1), attack=.5,
                 release=1.2)
        s.put("sub", sub(hz(root), 7.8 * beat, .02, .2), bar, 0, 1)
        for m in (root + 12, root + 19, root + 24):      # low brass holds the harmony
            s.put("horn", ins.brass(hz(m), 6.5 * beat if calm(bar) else 3.0 * beat, r, .75, .08, .5), bar, 0, .8,
                  r.uniform(-.35, .35))
        if not calm(bar) and cyc != 1:                   # 3-3-2 stabs answer in the second bar
            for bt in (0, 1.5, 3):
                for m in notes[1:]:
                    s.put("stab", ins.brass(hz(m), .16, r, 1.1, .012, .12), bar + 1, bt, .7, r.uniform(-.5, .5), .004)
    t16 = (1, 0, 0, .55, 0, 0, .75, 0, .9, 0, .45, .55, 0, .5, .8, .45)
    b16 = (0, 0, 12, 0, 0, 7, 0, 12, 0, 0, 12, 0, 7, 0, 10, 12)
    a16 = (1, .5, .7, .9, .5, .7, .9, .5, .7, .9, .5, .7, .9, .5, .85, .6)          # 3+3+3+3+4 accents
    for bar in range(48):
        cyc, c = bar // 16, (bar % 16) // 2
        root, notes = GRID[c]
        quiet = calm(bar)
        b = root + 12 if root < 36 else root
        for k in range(16):
            iv = b16[k]
            if c in (1, 2, 3, 6) and iv == 10:          # the seventh only over minor chords
                iv = 7
            if not quiet or k % 2 == 0:
                s.put("bass", ins.bass(hz(b + (iv if not quiet else 0)), .15 if not quiet else .27,
                                       (.45 if quiet else .8) * a16[k] + .2, r), bar, k * .25, a16[k], 0, .002)
            if not quiet:
                j = (0, 2, 1, 2, 3, 2, 1, 2)[k % 8]
                s.put("ost", staccato(hz(notes[j] + (12 if notes[j] < 62 else 0)), .15, r, .6 + .4 * a16[k]), bar,
                      k * .25, a16[k] * r.uniform(.85, 1), -.4 if k % 2 else .3, .003)
            v = t16[k] if not quiet else t16[k] * (k in (0, 6, 8, 14)) * .8
            if v:
                s.put("taiko", ins.taiko(r, r.choice((66, 74, 70)), v * r.uniform(.85, 1), 1.0), bar, k * .25, 1,
                      (.35 if k % 8 > 3 else -.35), .004)
            if not quiet and k % 2 == 0:
                s.put("hat", ins.hat(r, .55 + .45 * (k % 4 == 2), .05 if k % 8 == 6 else .025), bar, k * .25,
                      r.uniform(.8, 1), .25, .002)
            elif not quiet and cyc and r.random() < .6:
                s.put("hat", ins.hat(r, .35, .015), bar, k * .25, 1, -.3, .002)
        pat = ((0, .75, 2, 2.75) if bar % 2 == 0 else (0, 1.5, 2, 3.5)) if not quiet else (0,)
        for bt in pat:
            s.put("kick", ins.kick(r, 1 if bt in (0, 2) else .8), bar, bt)
            kicks.append((bar, bt))
        for bt in ((1, 3) if not quiet else (2,)):
            s.put("snare", ins.snare(r, 1 if not quiet else .6), bar, bt, 1, 0, .002)
        if bar % 8 == 7:                                 # fills at the end of a phrase
            for k in range(8):
                s.put("taiko", ins.taiko(r, 118 - 7 * k, .6 + .05 * k, .8), bar, 2 + k * .25, .9, .6 - .17 * k, .003)
                if k > 3:
                    s.put("snare", ins.snare(r, .35 + .08 * k), bar, 2 + k * .25)
    for b, bt, m, d in THEME:
        for start, on in ((16, True), (32, b >= 8)):     # whole theme, and its second half as finale
            if on:
                s.put("lead", ins.brass(hz(m - 12), d * beat * .93, r, 1.15, .03, .18), start + b, bt, 1, -.12, .004)
                s.put("lead", ins.brass(hz(m), d * beat * .93, r, .8, .04, .2), start + b, bt, .55, .2, .006)
                x = ins.ensemble(float(hz(m)), d * beat, "strings", .1, .35, (.6, 1), None, r)
                s.put("strings", x, start + b, bt, 1)
        if b < 8:                                        # breakdown: only the piano remembers it
            s.put("piano", ins.felt(hz(m), d * beat, .8, r), 32 + b, bt, 1, .1, .005)
    for c in range(8):                                   # long string line above the first cycle
        m = COUNTER[c] + 12
        x = ins.ensemble(float(hz(m)), 7.6 * beat, "strings", .3, .6, (.5, 1), None, r)
        s.put("strings", x, 2 * c, 0, .8)
    for bar in (0, 8, 16, 24, 32, 40):
        s.put("crash", cymbal(r, 2.8), bar, 0, 1)
        s.put("metal", ins.metal_hit(r, 1, 98, 2.6), bar, 0, 1, .2)
        s.put("rise", riser(r, 2.45 if bar != 40 else 9.9), bar - (1 if bar != 40 else 4), 0, 1)
    s.pump(("pad", "bass", "sub", "horn", "choir", "ost"), kicks, .45)
    return s.mixdown({"pad": (-27, 150, 4500, .4, 0), "choir": (-29, 250, 4500, .6, 0),
                      "sub": (-34, 32, 220, 0, 0), "horn": (-26, 70, 3200, .35, 0),
                      "stab": (-28, 180, 5500, .4, .12), "bass": (-23, 50, 3500, .06, 0),
                      "ost": (-26, 220, 6500, .3, 0), "taiko": (-23, 50, 4500, .35, 0),
                      "kick": (-26, 38, 5000, .05, 0), "snare": (-25, 130, 7000, .3, 0),
                      "hat": (-32, 3000, 9500, .15, 0), "lead": (-22, 110, 5500, .35, .12),
                      "strings": (-27, 250, 6500, .45, 0), "piano": (-24, 120, 6500, .5, .25),
                      "crash": (-33, 1500, 8000, .4, 0), "metal": (-33, 90, 4000, .6, 0),
                      "rise": (-33, 250, 7000, .3, 0)}, 5)


def render(name):
    return {"Menu": menu, "Exploration": exploration, "Tension": tension, "Battle": battle}[name]()
