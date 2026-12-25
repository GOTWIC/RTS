"""Pitched instruments and drums used by the interface sounds, the alerts and the music,
so that everything the player hears comes from one family of timbres."""
from functools import lru_cache

import numpy as np

from dsp import (SR, TAU, adsr, bp, db, decay, glide, hp, lp, modal, noise, norm, ns, rng_for, saw,
                 shape, sine, supersaw, sweep_filter, tt)


def const(f, dur):
    return np.full(ns(dur), float(f))


# ---------------------------------------------------------------- struck and plucked

def glass(f, dur, bright=1.0, tau=None):
    """Soft holographic bell: FM with a fast-fading index."""
    tau = tau or dur * 0.28
    t = tt(dur)
    idx = 1.5 * bright * np.exp(-t / (tau * 0.3))
    mod = np.sin(TAU * f * 3.003 * t) * idx
    a = np.sin(TAU * f * t + mod)
    b = np.sin(TAU * f * 2.001 * t) * 0.22 * np.exp(-t / (tau * 0.6))
    c = np.sin(TAU * f * 5.43 * t) * 0.07 * bright * np.exp(-t / (tau * 0.18))
    e = np.exp(-t / tau) * np.minimum(t / 0.0025, 1)
    e *= np.clip((dur - t) / (dur * 0.25), 0, 1)
    return (a + b + c) * e


def felt(f, dur, vel=0.7, rng=None):
    """Soft felt-piano-like tone: slightly stretched partials, high ones die first, dull hammer."""
    rng = rng or rng_for(f"felt{f:.1f}")
    ring = max(1.2, 5.5 * (220 / f) ** 0.5)
    t = tt(min(dur + 1.2, ring * 1.6))
    out = np.zeros(len(t))
    for k in range(1, 13):
        fk = f * k * np.sqrt(1 + 0.00035 * k * k)
        if fk > 7000:
            break
        amp = k ** (-1.5 - 0.9 * (1 - vel)) * (1.0 if k != 7 else 0.4)
        for det in (-0.35, 0.35):  # two strings beating slowly against each other
            out += 0.5 * amp * np.sin(TAU * (fk + det) * t + rng.uniform(0, 1)) \
                   * np.exp(-t / (ring * 0.42 / k ** 0.75))
    ham = lp(rng.standard_normal(len(t)), 500, 2) * np.exp(-t / 0.018)
    out += 0.5 * vel * ham
    a = ns(0.004)
    out[:a] *= np.linspace(0, 1, a) ** 0.7
    held = np.clip((t - dur) / 0.9, 0, 1)
    out *= (0.5 + 0.5 * np.cos(np.pi * held)) * np.clip((t[-1] - t) / 0.05, 0, 1)
    return out * 0.6


def pluck(f, dur, bright=1.0, rng=None):
    """Muted analogue pluck with a closing filter."""
    rng = rng or rng_for(f"pluck{f:.1f}")
    x = 0.6 * saw(const(f, dur), rng.random()) + 0.5 * saw(const(f * 1.003, dur), rng.random()) \
        + 0.4 * sine(const(f / 2, dur))
    fc = np.minimum(f * 1.3 + f * 7 * bright * np.exp(-tt(dur) / 0.07), 8000)
    x = sweep_filter(x, fc, 1.0, "lp")
    return x * decay(dur, dur * 0.28, 0.003) * np.clip((dur - tt(dur)) / 0.03, 0, 1)


def brass(f, dur, rng, bright=1.0, attack=0.05, release=0.25, bend=0.0):
    """Synthetic horn section: detuned saws, a filter that opens with the note, light saturation."""
    total = dur + release
    t = tt(total)
    vib = 1 + 0.0035 * np.sin(TAU * 5.1 * t + rng.uniform(0, 6)) * np.clip((t - 0.35) / 0.5, 0, 1)
    fr = f * vib * 2 ** ((bend * np.clip((t - dur * 0.4) / (dur * 0.6 + release), 0, 1)
                          - 0.25 * np.exp(-t / 0.025)) / 12)
    x = supersaw(fr, rng, 5, 11) + 0.35 * sine(fr) + 0.2 * supersaw(fr / 2, rng, 2, 6)
    env = adsr(dur, attack, 0.5, 0.75, release)[:len(t)]
    fc = 250 + np.minimum(f * 6.5 * bright, 4200) * env ** 1.4
    x = sweep_filter(x, fc, 0.8, "lp", 2)
    return shape(norm(x, 0.8) * env, 1.6)


def bass(f, dur, bright=1.0, rng=None):
    """Short filtered bass note for ostinatos."""
    rng = rng or rng_for(f"bass{f:.1f}")
    x = saw(const(f, dur), 0.0) * 0.6 + saw(const(f * 1.006, dur), 0.3) * 0.5 + sine(const(f, dur)) * 0.8
    fc = 130 + 1500 * bright * np.exp(-tt(dur) / 0.06)
    x = sweep_filter(x, fc, 1.3, "lp")
    e = decay(dur, dur * 0.6, 0.003) * np.clip((dur - tt(dur)) / 0.025, 0, 1)
    return shape(norm(x, 0.9) * e, 1.8)


# ---------------------------------------------------------------- drums

def taiko(rng, f=72, vel=1.0, dur=1.5):
    """Large drum: membrane modes with a pitch drop, and a skin slap."""
    out = np.zeros(ns(dur))
    for r, a, tau in ((1, 1, .34), (1.59, .5, .2), (2.14, .32, .14), (2.65, .2, .09), (3.5, .12, .06)):
        out += a * sine(glide(dur, f * r * 1.5, f * r, 0.03)) * decay(dur, tau * (0.7 + 0.3 * vel), 0.001)
    slap = lp(hp(rng.standard_normal(len(out)), 250), 900 + 2600 * vel) * decay(dur, 0.022)
    return shape(norm(out, 0.9) + 0.35 * vel * slap, 1.5) * vel


def kick(rng, vel=1.0):
    d = 0.5
    x = sine(glide(d, 170, 47, 0.022)) * decay(d, 0.13, 0.001)
    return shape(x + 0.1 * lp(rng.standard_normal(len(x)), 3000) * decay(d, 0.006), 1.8) * vel


def snare(rng, vel=1.0):
    d = 0.6
    n = noise(ns(d), rng, -2)
    x = 0.55 * sine(glide(d, 260, 175, 0.015)) * decay(d, 0.07) \
        + 0.5 * bp(n, 1700, 0.6) * decay(d, 0.09) + 0.12 * lp(hp(n, 3000), 7000) * decay(d, 0.11)
    return shape(x, 1.4) * vel


def tick(rng, vel=1.0, f=2100):
    """Dry clockwork tick, instead of a hi-hat."""
    d = 0.09
    x = modal(d, [f, f * 1.52, f * 2.31], [.012, .008, .005], [1, .5, .25], rng)
    x = x + 0.4 * bp(rng.standard_normal(len(x)), f * 1.6, 1.0) * decay(d, 0.006)
    return x * vel


def hat(rng, vel=1.0, tau=0.03):
    d = max(0.12, tau * 5)
    x = lp(hp(rng.standard_normal(ns(d)), 4200, 2), 8500, 2)
    return x * decay(d, tau, 0.002) * vel * 0.5 * np.clip((d - tt(d)) / 0.02, 0, 1)


def metal_hit(rng, vel=1.0, f=210, dur=2.4):
    """Struck hull plate, used as an orchestral accent."""
    r = np.array([1, 1.47, 2.09, 2.56, 3.39, 4.08, 5.21])
    x = modal(dur, f * r * rng.uniform(.995, 1.005, 7), 0.7 / r ** 0.6, 1 / r ** 0.7, rng, 0.001)
    return norm(x + 0.8 * bp(rng.standard_normal(len(x)), 1200, .7) * decay(dur, .02)) * vel \
        * np.clip((dur - tt(dur)) / 0.3, 0, 1)


# ---------------------------------------------------------------- sustained ensembles (PADsynth method)

FORMANTS = {"choir": ((360, 1.0, 130), (780, .7, 170), (2500, .16, 400)),
            "strings": ((480, .7, 260), (1150, .7, 500), (2700, .35, 900))}


@lru_cache(maxsize=256)
def ensemble_table(f, timbre, bright):
    """12 s of stereo ensemble tone built in the frequency domain with random phases.
    Each partial is a narrow band, which sounds like many players. The table itself loops."""
    n = 2 ** 19
    rng = rng_for(f"ens/{f:.2f}/{timbre}")
    freqs = np.fft.rfftfreq(n, 1 / SR)
    mag = np.zeros(len(freqs))
    slope, cents, top = {"warm": (1.55, 26, 2600), "strings": (1.0, 22, 5200),
                         "choir": (1.0, 30, 3800), "air": (2.0, 9, 5000)}[timbre]
    for k in range(1, 60):
        fk = f * k
        if fk > 9000:
            break
        a = k ** -slope
        if timbre == "air" and k not in (1, 2, 3, 5, 8):
            continue
        if timbre in FORMANTS:
            a *= 0.12 + sum(g * np.exp(-0.5 * ((fk - c) / w) ** 2) for c, g, w in FORMANTS[timbre])
        a /= np.sqrt(1 + (fk / (top * bright)) ** 4)
        bw = max(0.35, (2 ** (cents / 1200) - 1) * fk * 0.5)
        i0, i1 = np.searchsorted(freqs, (fk - 5 * bw, fk + 5 * bw))
        mag[i0:i1] += a / np.sqrt(bw) * np.exp(-0.5 * ((freqs[i0:i1] - fk) / bw) ** 2)
    out = [np.fft.irfft(mag * np.exp(1j * rng.uniform(0, TAU, len(mag))), n) for _ in range(2)]
    out = np.array(out)
    return (out / np.sqrt(np.mean(out ** 2))).astype(np.float32)


def ensemble(f, dur, timbre="warm", attack=1.0, release=1.5, bright=(0.35, 1.0), swell=None, rng=None,
             level=0.16):
    """Stereo sustained note; `bright` is the filter range, `swell` a 0..1 curve moving through it."""
    rng = rng or rng_for(f"e{f:.2f}{dur:.2f}")
    env = adsr(dur, attack, 3.0, 0.85, release)
    n = len(env)
    o = rng.integers(0, 2 ** 19)
    idx = (o + np.arange(n)) % 2 ** 19
    dark = ensemble_table(round(float(f), 3), timbre, bright[0])[:, idx]
    lite = ensemble_table(round(float(f), 3), timbre, bright[1])[:, idx]
    if swell is None:
        m = 0.5 - 0.5 * np.cos(np.pi * np.clip(np.arange(n) / max(ns(dur), 1), 0, 1) * 1.6)
    else:
        m = np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(swell)), swell)
    return (dark * (1 - m) + lite * m) * env * level
