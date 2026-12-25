"""Measures every file in Assets/Game/Audio and fails (exit code 1) on technical faults.

    python check.py              table and verdict
    python check.py <folder>     also draws spectrogram sheets into that folder
"""
import os
import re
import subprocess
import sys
from itertools import combinations

sys.dont_write_bytecode = True

import numpy as np
import soundfile as sf
from scipy import signal

import music
import sfx
from build import OUT
from dsp import SR, k_weight, loudness, to_db

faults = []


def fault(name, text):
    faults.append(f"{name}: {text}")


def spectrum(x):
    f, p = signal.welch(x, SR, nperseg=min(4096, len(x)), nfft=4096)
    return f, p


def centroid(x):
    f, p = spectrum(x)
    m = f > 30
    return float(np.sum(f[m] * p[m]) / np.sum(p[m]))


def share_above(x, hz):
    f, p = spectrum(x)
    return 100 * float(p[f > hz].sum() / p.sum())


def seam(x):
    """Step at the loop point against the steps inside the file, and the level on both sides."""
    x = np.atleast_2d(x)
    d = np.abs(np.diff(x, axis=1))
    step = np.max(np.abs(x[:, 0] - x[:, -1])) / (np.percentile(d, 99.9) + 1e-9)
    # second derivative catches kinks, too
    y = np.concatenate([x[:, -4000:], x[:, :4000]], axis=1)
    k = np.abs(np.diff(y, 2, axis=1))
    kink = np.max(k[:, 3990:4008]) / (np.percentile(np.abs(np.diff(x, 2, axis=1)), 99.9) + 1e-9)
    w = SR // 10
    lev = to_db(np.sqrt(np.mean(x[:, :w] ** 2))) - to_db(np.sqrt(np.mean(x[:, -w:] ** 2)))
    allw = to_db(np.sqrt(np.mean(x[:, :x.shape[1] // w * w].reshape(x.shape[0], -1, w) ** 2, axis=(0, 2))))
    typical = np.percentile(np.abs(np.diff(allw)), 99)
    return step, kink, lev, typical


def check_sfx():
    print(f"{'file':28}{'sec':>6}{'peak':>7}{'RMS':>7}{'loud':>7}{'DC':>8}{'on ms':>6}{'tail':>6}"
          f"{'centr':>7}{'>8k %':>6}")
    data = {}
    for name, r in sfx.RECIPES.items():
        for file in sfx.file_names(name):
            info = sf.info(OUT / "Sfx" / f"{file}.wav")
            x, sr = sf.read(OUT / "Sfx" / f"{file}.wav")
            data[file] = x
            if (sr, info.channels, info.subtype) != (SR, 1, "PCM_16"):
                fault(file, f"format {sr} {info.channels} {info.subtype}")
            loop = r["category"] == "Loop"
            peak, rms = to_db(np.abs(x).max()), to_db(np.sqrt(np.mean(x ** 2)))
            loud = -0.691 + 10 * np.log10(np.mean(k_weight(np.tile(x, 2))[len(x):] ** 2)) if loop else loudness(x)
            dc = abs(np.mean(x))
            onset = 1000 * np.argmax(np.abs(x) > np.abs(x).max() * .03) / SR
            tail = to_db(np.sqrt(np.mean(x[-220:] ** 2)) / np.abs(x).max())
            c, hi = centroid(x), share_above(x, 8000)
            print(f"{file:28}{len(x) / SR:6.2f}{peak:7.1f}{rms:7.1f}{loud:7.1f}{dc:8.5f}{onset:6.1f}"
                  f"{tail:6.0f}{c:7.0f}{hi:6.1f}")
            if peak > -1:
                fault(file, f"peak {peak:.2f}")
            if np.sum(np.abs(x) > .999):
                fault(file, "clipped samples")
            if dc > .002:
                fault(file, f"DC {dc:.4f}")
            if abs(loud - sfx.TARGET[r["category"]]) > 1.5:
                fault(file, f"loudness {loud:.1f}, category {sfx.TARGET[r['category']]}")
            if hi > 6:
                fault(file, f"{hi:.1f} % of the energy above 8 kHz")
            if loop:
                s, k, lev, typ = seam(x)
                print(f"{'':10}loop seam: step {s:.2f}, kink {k:.2f} of the loudest inner ones; "
                      f"level {lev:+.1f} dB (inner changes up to {typ:.1f})")
                if s > 1.2 or k > 1.5 or abs(lev) > max(1.5, typ):
                    fault(file, "loop seam")
            else:
                if onset > 5:
                    fault(file, f"starts after {onset:.1f} ms")
                if tail > -55 or abs(x[-1]) > .001:
                    fault(file, f"tail {tail:.0f} dB")
    print("\nvariations: highest waveform correlation, smallest spectral distance (dB) within a set")
    for name in sfx.RECIPES:
        files = sfx.file_names(name)
        if len(files) < 2:
            continue
        cor, dist = 0, 99
        for a, b in combinations(files, 2):
            u, v = data[a], data[b]
            cor = max(cor, np.max(np.abs(signal.correlate(u, v, method="fft")))
                      / np.sqrt(np.sum(u ** 2) * np.sum(v ** 2)))
            dist = min(dist, spectral_distance(u, v))
        print(f"{name:20}{cor:6.2f}{dist:6.1f}")
        if cor > .97 or dist < 1:
            fault(name, f"variations too alike ({cor:.2f}, {dist:.1f} dB)")
    print("\nalerts: smallest spectrogram distance (dB) between any two")
    al = [f for n, r in sfx.RECIPES.items() if r["category"] == "Alert" for f in sfx.file_names(n)]
    ds = sorted((pattern_distance(data[a], data[b]), a, b) for a, b in combinations(al, 2))
    for d, a, b in ds[:4]:
        print(f"{d:6.1f}  {a} / {b}")
    return data


def spectral_distance(u, v):
    edges = np.geomspace(60, 9000, 25)
    def bands(x):
        f, p = spectrum(x / np.std(x))
        return 10 * np.log10(np.array([p[(f >= a) & (f < b)].mean() if np.any((f >= a) & (f < b)) else p[
            np.argmin(abs(f - a))] for a, b in zip(edges, edges[1:])]) + 1e-12)
    return float(np.sqrt(np.mean((bands(u) - bands(v)) ** 2)))


def pattern_distance(u, v):
    n = max(len(u), len(v), SR)
    def s(x):
        f, t, p = signal.stft(np.pad(x / np.abs(x).max(), (0, n - len(x))), SR, nperseg=2048, noverlap=1024)
        p = np.abs(p[(f > 80) & (f < 5000)])
        return np.maximum(to_db(p / p.max()), -50)
    a, b = s(u), s(v)
    m = np.maximum(a, b) > -40
    return float(np.sqrt(np.mean((a - b)[m] ** 2)))


def check_music():
    data = {}
    for name, s in music.SONGS.items():
        path = OUT / "Music" / f"Music_{name}.ogg"
        x, sr = sf.read(path)
        x = x.T
        data[name] = x
        want = round(s["bars"] * 240 / s["bpm"] * SR)
        out = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", str(path), "-af", "ebur128=peak=true",
                              "-f", "null", "-"], capture_output=True, text=True).stderr
        tail = out[out.rfind("Summary"):]
        lufs, lra, tp = (float(re.search(p, tail).group(1)) for p in
                         (r"I:\s+(-?[\d.]+)", r"LRA:\s+(-?[\d.]+)", r"Peak:\s+(-?[\d.]+)"))
        st, k, lev, typ = seam(x)
        corr = np.corrcoef(x)[0, 1]
        print(f"\nMusic_{name}: {x.shape[1] / SR:.3f} s ({x.shape[1]} samples, expected {want}), {sr} Hz, "
              f"{path.stat().st_size / 1e6:.2f} MB\n  {lufs} LUFS, LRA {lra} LU, true peak {tp} dBTP, "
              f"DC {np.abs(x.mean(axis=1)).max():.5f}, stereo correlation {corr:.2f}, centroid {centroid(x.mean(0)):.0f} Hz"
              f"\n  seam: step {st:.2f}, kink {k:.2f}, level {lev:+.1f} dB (inner changes up to {typ:.1f})")
        phrase = SR * 240 // s["bpm"] * 8
        print("  loudness per 8 bars:", " ".join(
            f"{music.gated_loudness(x[:, i:i + phrase]):.1f}" for i in range(0, x.shape[1] - phrase // 2, phrase)))
        f, p = spectrum(x.mean(0))
        bands = [(30, 120), (120, 300), (300, 800), (800, 2500), (2500, 8000), (8000, 16000)]
        print("  energy share %:", " ".join(f"{a}-{b}:{100 * p[(f >= a) & (f < b)].sum() / p.sum():.2f}" for a, b in bands))
        if x.shape[1] != want:
            fault(name, "length differs from whole bars")
        if tp > -1:
            fault(name, f"true peak {tp}")
        if abs(lufs + 18) > .7:
            fault(name, f"{lufs} LUFS")
        if st > 1.2 or k > 1.5 or abs(lev) > max(2, typ):
            fault(name, "loop seam")
        if corr < .2:
            fault(name, "weak in mono")
    return data


def draw(folder, effects, songs):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    os.makedirs(folder, exist_ok=True)

    def panel(ax, x, title, top=16000, nfft=1024):
        x = x if x.ndim == 1 else x.mean(0)
        step = max(1, nfft // 4 if len(x) < 20 * SR else nfft)
        f, t, p = signal.stft(np.pad(x, (0, nfft)), SR, nperseg=nfft, noverlap=nfft - step)
        q = to_db(np.abs(p) / np.abs(p).max())
        ax.pcolormesh(t, np.maximum(f, 20), q, vmin=-80, vmax=0, cmap="magma", shading="auto", rasterized=True)
        ax.set_yscale("log")
        ax.set_ylim(40, top)
        ax.set_title(title, fontsize=8)
        ax.tick_params(labelsize=6)
        w = ax.inset_axes([0, 0, 1, .16])
        k = max(1, len(x) // 1500)
        e = np.abs(x[:len(x) // k * k]).reshape(-1, k).max(1)
        w.fill_between(np.arange(len(e)), -e, e, color="w", lw=0)
        w.set_ylim(-1, 1)
        w.axis("off")

    groups = {}
    for n, r in sfx.RECIPES.items():
        groups.setdefault(r["category"], []).append(n)
    for cat, names in groups.items():
        files = [f for n in names for f in sfx.file_names(n)]
        cols = 4 if cat != "Loop" else 2
        rows = -(-len(files) // cols)
        fig, axes = plt.subplots(rows, cols, figsize=(cols * 3.6, rows * 2.1), squeeze=False)
        for a in axes.flat[len(files):]:
            a.axis("off")
        for a, f in zip(axes.flat, files):
            x = effects[f]
            if cat == "Loop":        # shown with the seam in the middle
                x = np.roll(x, len(x) // 2)
            panel(a, x, f[4:] + (" (seam in the middle)" if cat == "Loop" else ""))
        fig.tight_layout()
        fig.savefig(os.path.join(folder, f"{cat}.png"), dpi=75)
        plt.close(fig)
    fig, axes = plt.subplots(4, 1, figsize=(15, 15))
    for a, (n, x) in zip(axes, songs.items()):
        panel(a, x, n, 16000, 8192)
    fig.tight_layout()
    fig.savefig(os.path.join(folder, "Music.png"), dpi=75)
    fig, axes = plt.subplots(2, 2, figsize=(14, 8))
    for a, (n, x) in zip(axes.flat, songs.items()):
        panel(a, np.concatenate([x[:, -5 * SR:], x[:, :5 * SR]], axis=1), n + ": last 5 s, then first 5 s", 16000, 4096)
    fig.tight_layout()
    fig.savefig(os.path.join(folder, "MusicSeams.png"), dpi=75)


if __name__ == "__main__":
    effects = check_sfx()
    songs = check_music()
    size = sum(f.stat().st_size for f in OUT.rglob("*") if f.is_file() and f.suffix in (".wav", ".ogg"))
    print(f"\ntotal {size / 1e6:.2f} MB")
    if size > 25e6:
        fault("total", "over 25 MB")
    if len(sys.argv) > 1:
        draw(sys.argv[1], effects, songs)
    print("\nFAULTS:\n  " + "\n  ".join(faults) if faults else "\nno faults")
    sys.exit(bool(faults))
