"""Builds the whole sound set of the game from nothing but the code in this folder.

    python -m venv venv && venv/Scripts/pip install -r requirements.txt     (ffmpeg must be on PATH)
    python build.py                 everything: effects, music, manifest
    python build.py sfx LaserLight  only some effects;  python build.py music Battle  only some music
    python check.py [image folder]  measures the results and, with a folder, draws spectrograms

dsp.py          oscillators, noise, filters, reverb, loudness, limiter
instruments.py  timbres shared by interface sounds, alerts and music
sfx.py          one recipe per effect, with loudness target and recommended volume
music.py        the four music tracks

The output goes to Assets/Game/Audio, or to the folder named in RTS_AUDIO_OUT (for experiments). Each sound has its own random seed taken from its name, so
a rebuild gives identical files and changing one recipe does not disturb the others.
"""
import json
import os
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

for v in ("OMP_NUM_THREADS", "OPENBLAS_NUM_THREADS"):
    os.environ.setdefault(v, "1")
os.environ["PYTHONDONTWRITEBYTECODE"] = "1"
sys.dont_write_bytecode = True

import numpy as np
from scipy.io import wavfile

OUT = Path(os.environ.get("RTS_AUDIO_OUT") or Path(__file__).resolve().parents[2] / "Assets" / "Game" / "Audio")


def save_sfx(job):
    import sfx
    name, index, file = job
    x = sfx.render(name, index)
    path = OUT / "Sfx" / (file + ".wav")
    wavfile.write(path, 44100, np.round(x * 32767).astype(np.int16))
    return file


def save_music(name):
    import music
    x = music.render(name)
    path = OUT / "Music" / f"Music_{name}.ogg"
    pcm = np.round(x.T * 32767).astype("<i2").tobytes()
    # bitexact keeps the stream serial number and tags constant, so rebuilds are byte-identical
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", "44100", "-ac", "2", "-i", "-",
                    "-c:a", "libvorbis", "-q:a", "5", "-fflags", "+bitexact", "-flags:a", "+bitexact",
                    "-map_metadata", "-1", str(path)], input=pcm, check=True)
    return path.stem


def manifest():
    import music
    import sfx
    data = {
        "sfx": [dict(name=n, category=r["category"], loop=r["category"] == "Loop", volume=r["volume"],
                     use=r["use"], files=sfx.file_names(n)) for n, r in sfx.RECIPES.items()],
        "music": [dict(name=n, file=f"Music_{n}", loop=True, volume=s["volume"], bpm=s["bpm"], beatsPerBar=4,
                       bars=s["bars"], barSeconds=240 / s["bpm"], lengthSeconds=s["bars"] * 240 / s["bpm"],
                       use=s["use"]) for n, s in music.SONGS.items()],
    }
    (OUT / "AudioManifest.json").write_text(json.dumps(data, indent=2) + "\n", encoding="utf8", newline="\n")


def main(kind=None, *only):
    import music
    import sfx
    (OUT / "Sfx").mkdir(parents=True, exist_ok=True)
    (OUT / "Music").mkdir(parents=True, exist_ok=True)
    jobs = []
    if kind in (None, "sfx"):
        jobs += [(save_sfx, (n, i, f)) for n in sfx.RECIPES if not only or n in only
                 for i, f in enumerate(sfx.file_names(n))]
    if kind in (None, "music"):
        jobs = [(save_music, n) for n in music.SONGS if not only or n in only] + jobs
    with ProcessPoolExecutor(8) as pool:
        for f in [pool.submit(fn, arg) for fn, arg in jobs]:
            print("wrote", f.result(), flush=True)
    manifest()


if __name__ == "__main__":
    main(*sys.argv[1:])
