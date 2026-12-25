"""Beauty render of a high-poly source: lookdev.py -- frigate out.jpg [views].  Views scale with the module's LEN."""
import os, sys, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import studio as S, pbrmats, hs
a = sys.argv[sys.argv.index("--") + 1:]
mod = importlib.import_module(a[0]); out = a[1]; views = a[2:] or ["q"]
S.setup(samples=64)
k = hs.Kit("hi", 3); mod.build(k); obs = k.objects("hi_")
kl = hs.Kit("lo", 3, getattr(mod, "FINE", None)); mod.build(kl)
print("hi tris", sum(len(p) - 2 for b in k.bufs.values() for p in b.f), " lo tris", {n: sum(len(p) - 2 for p in b.f) for n, b in kl.bufs.items()}, sum(len(p) - 2 for b in kl.bufs.values() for p in b.f))
pbrmats.make("beauty", "blue", heat=getattr(mod, "HEAT", None), soot=getattr(mod, "SOOT", None))
f = getattr(mod, "LEN", 9.2) / 9.2; cy, cz = getattr(mod, "MID", (0, 0))
V = {"q": ((0, 0, .1), 11.5, 32, 145, (1600, 1000)), "t": ((0, .2, 0), 10.5, 89, 0, (1100, 1100)), "r": ((0, .3, 0), 12, 50, 25, (1600, 1000)),
     "c": ((.3, -1.6, .6), 4.6, 35, 35, (1600, 1000)), "p": ((.6, 2.6, .2), 4.6, 35, 140, (1600, 1000)), "s": ((0, -3, .2), 5.5, 22, 20, (1600, 1000))}
for v in views:
    c, w, p, h, res = V[v]
    S.shoot(out.replace(".jpg", "_%s.jpg" % v), (c[0] * f, c[1] * f + cy, c[2] * f + cz), w * f, p, h, res)
