"""Turns the public maps listed in docs/CREDITS.md into the textures of the planets below the battlefield.
blender --background --factory-startup --python planets.py -- <folder with the downloads> <Assets/Game/Art/Textures>"""
import sys
import numpy as np
import OpenImageIO as oiio

source, target = sys.argv[sys.argv.index("--") + 1:][:2]
W, H = 4096, 2048


def load(name):
    image = oiio.ImageBuf(f"{source}/{name}")
    if image.has_error:
        raise SystemExit(image.geterror())
    out = oiio.ImageBufAlgo.resize(image, filtername="lanczos3" if image.spec().width < W else "box", roi=oiio.ROI(0, W, 0, H, 0, 1, 0, image.nchannels))
    return np.clip(out.get_pixels(oiio.FLOAT), 0, 1)


def save(name, pixels):
    pixels = np.ascontiguousarray(np.clip(pixels, 0, 1), dtype=np.float32)
    spec = oiio.ImageSpec(pixels.shape[1], pixels.shape[0], pixels.shape[2], oiio.UINT8)
    spec.attribute("CompressionQuality", 93)
    out = oiio.ImageOutput.create(f"{target}/{name}.jpg")
    out.open(f"{target}/{name}.jpg", spec)
    out.write_image(pixels)
    out.close()
    print("wrote", name, pixels.mean(axis=(0, 1)))


for name, file in (("Planet_Jupiter", "jupiter.tif"), ("Planet_Mars", "mars.tif"), ("Planet_Moon", "moon.tif")):
    save(name, load(file)[..., :3])

# Slopes of the moon from the laser altimeter: 16 bit, 0.5 m per step, radius 1737.4 km. Exaggerated, or nothing shows.
height = load("moon_height.tif")[..., 0] * 65535 * 0.5
step = np.pi * 1737400 / H
latitude = (0.5 - (np.arange(H) + 0.5) / H) * np.pi
east = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * step * np.maximum(np.cos(latitude), 0.05)[:, None])
north = -np.gradient(height, axis=0) / step
relief = 5.0
normal = np.stack([-east * relief, -north * relief, np.ones_like(east)], -1)
normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
save("Planet_Moon_Normal", normal * 0.5 + 0.5)
