"""Signal-processing building blocks shared by the effects and the music.

Everything works on float64 numpy arrays at 44.1 kHz. Mono signals have shape (n,), stereo (2, n).
All randomness comes from generators seeded by name, so a rebuild gives the same samples.
"""
import zlib
from functools import lru_cache

import numpy as np
from scipy import signal
from scipy.ndimage import minimum_filter1d

SR = 44100
TAU = 2 * np.pi


def rng_for(name):
    return np.random.default_rng(zlib.crc32(name.encode("utf8")))


def ns(sec):
    return int(round(sec * SR))


def tt(sec):
    return np.arange(ns(sec)) / SR


def db(x):
    return 10 ** (x / 20)


def to_db(x):
    return 20 * np.log10(np.maximum(x, 1e-12))


def hz(midi):
    return 440.0 * 2 ** ((np.asarray(midi, dtype=float) - 69) / 12)


# ---------------------------------------------------------------- oscillators

def glide(dur, f0, f1, tau):
    """Exponential glide from f0 towards f1 with time constant tau."""
    return f1 + (f0 - f1) * np.exp(-tt(dur) / tau)


def curve(dur, points, log=False):
    """Piecewise curve through (time, value) points."""
    ts, vs = zip(*points)
    if log:
        return np.exp(np.interp(tt(dur), ts, np.log(vs)))
    return np.interp(tt(dur), ts, vs)


def phase(f):
    c = np.cumsum(f) / SR
    return c - c[0]


def sine(f, pm=0.0, ph=0.0):
    return np.sin(TAU * (phase(f) + ph) + pm)


def _blep(p, dt):
    out = np.zeros_like(p)
    a = p < dt
    x = p[a] / dt[a]
    out[a] = x + x - x * x - 1
    b = p > 1 - dt
    x = (p[b] - 1) / dt[b]
    out[b] = x * x + x + x + 1
    return out


def saw(f, ph=0.0):
    """Band-limited (polyBLEP) sawtooth."""
    dt = np.maximum(f / SR, 1e-7)
    p = (phase(f) + ph) % 1.0
    return 2 * p - 1 - _blep(p, dt)


def square(f, ph=0.0, width=0.5):
    return saw(f, ph) - saw(f, ph + width)


def supersaw(f, rng, voices=5, cents=14):
    out = np.zeros(len(f))
    for d in np.linspace(-1, 1, voices):
        out += saw(f * 2 ** (d * cents / 1200), rng.random())
    return out / np.sqrt(voices)


# ---------------------------------------------------------------- noise

def noise(n, rng, slope=0.0, lo=20.0):
    """Gaussian noise with a spectral slope in dB per octave (0 white, -3 pink, -6 brown).

    Shaped in the frequency domain, so the result is periodic: it loops without a seam."""
    spec = np.fft.rfft(rng.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / SR)
    g = (np.maximum(f, lo) / 1000.0) ** (slope / 6.02)
    g[f < lo] *= (f[f < lo] / lo) ** 2
    x = np.fft.irfft(spec * g, n)
    return x / (np.std(x) + 1e-12)


def smooth_random(n, rng, rate):
    """Slow random control signal in roughly -1..1, changing `rate` times a second. Periodic."""
    spec = np.fft.rfft(rng.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / SR)
    x = np.fft.irfft(spec * np.exp(-0.5 * (f / rate) ** 2) * (f > 0), n)
    return np.clip(x / (2 * np.std(x) + 1e-12), -1.3, 1.3)


def crackle(dur, rng, rate, bands=(1400, 2300, 3600), q=5.0):
    """Debris and sparks: random impulses exciting small resonances. rate is a curve in events/s."""
    n = ns(dur)
    rate = np.broadcast_to(rate, (n,))
    out = np.zeros(n)
    for fc in bands:
        hits = rng.random(n) < rate / SR / len(bands)
        imp = np.where(hits, rng.exponential(1.0, n) * rng.choice([-1, 1], n), 0.0)
        out += bp(imp, fc * rng.uniform(0.92, 1.08), q)
    return out * 12


# ---------------------------------------------------------------- envelopes

def decay(dur, tau, attack=0.0006, hold=0.0):
    t = tt(dur)
    e = np.exp(-np.maximum(t - attack - hold, 0) / tau)
    a = t < attack
    e[a] = 0.5 - 0.5 * np.cos(np.pi * t[a] / attack)
    return e


def adsr(dur, a, d, s, r):
    """dur is the time the key is held; the release comes after it."""
    t = tt(dur + r)
    e = np.where(t < a, 0.5 - 0.5 * np.cos(np.pi * np.minimum(t / max(a, 1e-5), 1)),
                 s + (1 - s) * np.exp(-np.maximum(t - a, 0) / max(d, 1e-5)))
    k = ns(dur)
    if k < len(e):
        rel = np.linspace(0, 1, len(e) - k)
        e[k:] = e[k - 1] * (0.5 + 0.5 * np.cos(np.pi * rel)) ** 1.6
    return e


# ---------------------------------------------------------------- filters

def _sos(kind, fc, order):
    fc = np.clip(np.asarray(fc, dtype=float), 5, SR * 0.48)
    return signal.butter(order, fc, kind, fs=SR, output="sos")


def lp(x, fc, order=2):
    return signal.sosfilt(_sos("lowpass", fc, order), x)


def hp(x, fc, order=2):
    return signal.sosfilt(_sos("highpass", fc, order), x)


def _rbj(kind, fc, q):
    w = TAU * min(max(fc, 10.0), SR * 0.45) / SR
    c, a = np.cos(w), np.sin(w) / (2 * q)
    if kind == "lp":
        b = ((1 - c) / 2, 1 - c, (1 - c) / 2)
    elif kind == "hp":
        b = ((1 + c) / 2, -(1 + c), (1 + c) / 2)
    else:
        b = (a, 0.0, -a)
    a0 = 1 + a
    return [b[0] / a0, b[1] / a0, b[2] / a0, 1.0, -2 * c / a0, (1 - a) / a0]


def bp(x, fc, q=1.0):
    return signal.sosfilt(np.array([_rbj("bp", fc, q)]), x)


def sweep_filter(x, fc, q=0.75, kind="lp", stages=1, block=48):
    """Resonant filter whose cutoff follows the curve fc (updated every ~1 ms, state carried over)."""
    out = np.empty_like(x)
    zi = np.zeros((stages, 2))
    for i in range(0, len(x), block):
        s = np.array([_rbj(kind, fc[min(i + block // 2, len(x) - 1)], q)] * stages)
        out[i:i + block], zi = signal.sosfilt(s, x[i:i + block], zi=zi)
    return out


def shelf(x, fc, gain, kind):
    """Gentle low or high shelf, gain in dB."""
    a, w = 10 ** (gain / 40), TAU * fc / SR
    c, al = np.cos(w), np.sin(w) / 2 * np.sqrt((a + 1 / a) * (1 / .7 - 1) + 2)
    s, r = (1 if kind == "low" else -1), 2 * np.sqrt(a) * al
    b = [a * ((a + 1) - s * (a - 1) * c + r), s * 2 * a * ((a - 1) - s * (a + 1) * c),
         a * ((a + 1) - s * (a - 1) * c - r)]
    d = [(a + 1) + s * (a - 1) * c + r, -s * 2 * ((a - 1) + s * (a + 1) * c), (a + 1) + s * (a - 1) * c - r]
    return signal.sosfilt(np.array([b + d]) / d[0], x)


def shape(x, drive):
    """Soft saturation, four times oversampled to keep aliasing down."""
    y = signal.resample_poly(x, 4, 1, axis=-1)
    y = np.tanh(drive * y) / np.tanh(drive)
    return signal.resample_poly(y, 1, 4, axis=-1)[..., :x.shape[-1]]


def comb(x, ms, mix, fb=0.0):
    d = max(1, ns(ms / 1000))
    b = np.zeros(d + 1)
    b[0], b[d] = 1, mix
    a = np.zeros(d + 1)
    a[0], a[d] = 1, -fb
    return signal.lfilter(b, a, x)


def modal(dur, freqs, taus, amps, rng, attack=0.0004):
    """Struck object: a sum of decaying partials."""
    t = tt(dur)
    out = np.zeros(len(t))
    for f, tau, a in zip(freqs, taus, amps):
        if f < SR * 0.42:
            out += a * np.sin(TAU * f * t + rng.uniform(0, 0.6)) * np.exp(-t / tau)
    k = ns(attack)
    out[:k] *= np.linspace(0, 1, k)
    return out


# ---------------------------------------------------------------- assembly

def norm(x, peak=1.0):
    return x * peak / (np.max(np.abs(x)) + 1e-12)


def fade_end(x, sec):
    k = min(len(x), ns(sec))
    x = x.copy()
    x[len(x) - k:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, k))
    return x


def mix(*layers):
    """Sum (signal, gain, start seconds) layers of different lengths, each with a soft end."""
    end = max(ns(l[2] if len(l) > 2 else 0) + len(l[0]) for l in layers)
    out = np.zeros(end)
    for l in layers:
        s = ns(l[2] if len(l) > 2 else 0)
        out[s:s + len(l[0])] += fade_end(l[0], min(.03, len(l[0]) / SR / 4)) * l[1]
    return out


# name: (length, rt60 low, rt60 mid, rt60 high, predelay, early reflections)
SPACES = {
    "tight": (0.35, 0.30, 0.25, 0.14, 0.003, 6),
    "bay": (1.0, 0.95, 0.75, 0.35, 0.008, 9),
    "void": (2.6, 2.6, 2.0, 0.8, 0.018, 10),
    "hall": (5.0, 4.0, 3.6, 1.5, 0.030, 12),
}


@lru_cache(maxsize=None)
def impulse(name, channels=1):
    """Synthetic room response: sparse early reflections and a dense tail whose highs die first."""
    length, lo, mid, hi, pre, early = SPACES[name]
    n = ns(length)
    t = np.arange(n) / SR
    out = []
    for ch in range(channels):
        rng = rng_for(f"space/{name}/{ch}")
        w = rng.standard_normal(n)
        low = lp(w, 300, 2)
        high = hp(w, 2800, 2)
        body = w - low - high
        ir = (low * 10 ** (-3 * t / lo) + body * 10 ** (-3 * t / mid)
              + 0.6 * high * 10 ** (-3 * t / hi))
        ir = lp(ir, 7500, 1)
        ir *= 1 - np.exp(-t / (pre * 1.2))
        for k in range(early):
            i = ns(pre * (0.5 + 3 * (k + rng.random()) / early))
            ir[i] += 14 * rng.choice([-1, 1]) * (1 - 0.6 * k / early)
        ir = hp(ir, 90, 1)
        out.append(ir / np.sqrt(np.sum(ir ** 2)))
    return np.array(out) if channels > 1 else out[0]


def space(x, name, wet, tail=None):
    """Dry signal plus reverb; the result is longer by the tail."""
    ir = impulse(name)
    if tail:
        ir = fade_end(ir[:ns(tail)], tail / 2)
    x = fade_end(x, len(x) / SR * .3)
    y = signal.fftconvolve(x, ir)
    y[:len(x)] = y[:len(x)] * wet + x
    y[len(x):] *= wet
    return y


# ---------------------------------------------------------------- loudness and finishing

def k_weight(x):
    """ITU-R BS.1770 K weighting (coefficients recomputed for 44.1 kHz)."""
    f0, g, q = 1681.974450955533, 3.999843853973347, 0.7071752369554196
    k = np.tan(np.pi * f0 / SR)
    vh, vb = 10 ** (g / 20), (10 ** (g / 20)) ** 0.4996667741545416
    a0 = 1 + k / q + k * k
    s1 = [(vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0,
          1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0]
    f0, q = 38.13547087602444, 0.5003270373238773
    k = np.tan(np.pi * f0 / SR)
    a0 = 1 + k / q + k * k
    s2 = [1, -2, 1, 1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0]
    return signal.sosfilt(np.array([s1, s2]), x)


def loudness(x, window=0.2):
    """Loudest 200 ms, K-weighted, in LUFS-like dB. Suits short effects that ebur128 cannot gate."""
    y = k_weight(np.concatenate([np.atleast_2d(x), np.zeros((np.atleast_2d(x).shape[0], ns(window)))], axis=1))
    p = np.sum(y ** 2, axis=0)
    c = np.concatenate([[0], np.cumsum(p)])
    w = ns(window)
    return -0.691 + 10 * np.log10(np.max(c[w:] - c[:-w]) / w + 1e-14)


def limit(x, ceiling, look=0.003):
    """Look-ahead peak limiter; never exceeds the ceiling."""
    p = np.max(np.abs(np.atleast_2d(x)), axis=0)
    if p.max() <= ceiling:
        return x
    g = np.minimum(1.0, ceiling / np.maximum(p, 1e-9))
    w = 2 * ns(look) + 1
    g = minimum_filter1d(g, w, mode="nearest")
    win = np.hanning(w + 2)[1:-1]
    g = np.convolve(np.pad(g, w // 2, mode="edge"), win / win.sum(), "valid")
    return x * np.minimum(g, 1.0)


def finish(x, target, ceiling=-1.5, low_cut=28, air=9500, fade=0.25, floor=-60, low=0.0, high=0.0):
    """Common last stage of every one-shot: clean the extremes, trim, fade, set the loudness.
    low / high: shelves below 170 Hz and above 1.1 kHz in dB, the balance knob of each recipe."""
    x = hp(x, low_cut, 2)
    x = shelf(shelf(x, 170, low, "low"), 1100, high, "high")
    x = lp(x, air, 2)
    m = np.max(np.abs(x))
    first = np.argmax(np.abs(x) > m * db(-46))
    x = x[max(0, first - ns(0.0005)):].copy()
    env = np.sqrt(np.convolve(x ** 2, np.ones(441) / 441, "same"))
    last = np.nonzero(env > env.max() * db(floor))[0][-1]
    x = x[:min(len(x), last + ns(0.02))]
    k = ns(0.0004)
    x[:k] *= np.linspace(0, 1, k)
    f = max(ns(0.02), int(len(x) * fade))
    x[-f:] *= (0.5 + 0.5 * np.cos(np.linspace(0, np.pi, f))) ** 1.3
    for _ in range(4):
        x = limit(x * db(target - loudness(x)), db(ceiling))
    return x


def finish_loop(x, target, ceiling=-3.0, air=9000, low_cut=28, low=0.0, high=0.0):
    """Loops are filtered in the frequency domain, i.e. circularly, so the seam stays invisible."""
    x = circular_filter(x, low_cut, air)
    y = shelf(shelf(np.concatenate([x, x, x]), 170, low, "low"), 1100, high, "high")
    for _ in range(3):
        k = k_weight(y)[len(x):2 * len(x)]
        y = limit(y * db(target - (-0.691 + 10 * np.log10(np.mean(k ** 2)))), db(ceiling))
    x = y[len(x):2 * len(x)]
    # start where the waveform crosses zero upwards, next to the quietest moment
    env = np.convolve(np.concatenate([x[-1000:], x, x[:1000]]) ** 2, np.ones(2001) / 2001, "valid")
    z = np.nonzero((x <= 0) & (np.roll(x, -1) > 0))[0]
    return np.roll(x, -(z[np.argmin(env[z])] + 1))


def circular_filter(x, low_cut=None, high_cut=None, order=2):
    """Butterworth filter applied circularly (for material that loops)."""
    n = x.shape[-1]
    f = np.fft.rfftfreq(n, 1 / SR)
    h = np.ones(len(f), dtype=complex)
    if low_cut:
        h *= signal.sosfreqz(_sos("highpass", low_cut, order), f, fs=SR)[1]
    if high_cut:
        h *= signal.sosfreqz(_sos("lowpass", high_cut, order), f, fs=SR)[1]
    return np.fft.irfft(np.fft.rfft(x) * h, n)


def circular_convolve(x, ir):
    n = x.shape[-1]
    return np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(ir, n), n)
