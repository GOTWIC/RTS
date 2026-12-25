"""What the three turrets share: a free-floating armoured platform with three mooring arms, and the turntable of the head."""
import math
from hs import *
import parts as P
from asm import *

PIVOT = (0, 0, .92)                       # the head turns here; everything in groups named head* belongs to it


def ngon(r, n, ph=0.0): return [(r * math.cos(2 * math.pi * (i + ph) / n), r * math.sin(2 * math.pi * (i + ph) / n)) for i in range(n)]


def hexc(r, cut=13):                      # hexagon with cut corners
    return [(r * math.cos(math.radians(60 * i + s)), r * math.sin(math.radians(60 * i + s))) for i in range(6) for s in (-cut, cut)]


def base(k, R=1.72, ring=1.0):
    k.group("base")
    # keel with foot, reactor bulge
    k.loft([[(x, y, z) for x, y in hexc(r)] for r, z in ((R * .42, 0), (R * .46, .05), (R * .74, .24), (R * .80, .30))], "paint2")
    for i in range(6):
        with k.at(Rz(60 * i + 30)):
            k.hull([(R * .44, -.10, .06), (R * .44, .10, .06), (R * .76, -.13, .20), (R * .76, .13, .20), (R * .47, -.09, .03), (R * .47, .09, .03), (R * .80, -.11, .19), (R * .80, .11, .19)], "dark")
    slab(k, hexc(R), .22, .62)
    # deck in six sectors; every second one carries the colour of the owner on its outer half
    for i in range(6):
        a0, a1 = 60 * i + 2.0, 60 * i + 58.0
        pt = lambda r, a: (r * math.cos(math.radians(a)), r * math.sin(math.radians(a)))
        ri, rm, ro = ring + .10, (ring + R) / 2 + .10, R - .05
        flat = lambda a: ro * math.cos(math.radians(17)) / max(.5, math.cos(math.radians(a - (60 * i + 30))))
        k.group("base")
        inner = [pt(ri / math.cos(math.radians(28)) * math.cos(math.radians(28)), a0), pt(rm * .98, a0), pt(rm * .98, a1), pt(ri, a1)]
        outer = [pt(rm, a0), pt(ro, 60 * i + 12), pt(ro, 60 * i + 48), pt(rm, a1)]
        deck(k, inner, .62, .30, "paint2", "paint", .25, detail=.4, th=(.022, .034))
        deck(k, outer, .62, .34, "team" if i % 2 else "paint", "paint2", 0 if i % 2 else .2, angle=60 * i + 30, detail=.9)
    # barbette
    with k.at(T(0, 0, .60)):
        k.lathe([(ring + .10, 0), (ring + .10, .10), (ring + .03, .17), (ring - .03, .17), (ring - .03, .30)], (96, 36), ["paint2", "paint2", "steel", "dark"])
        for i in range(60):
            with k.at(Rz(i * 6), T(ring - .03, 0, .185)): k.box(.035, .045, .10, .006, mat="steel", lv=1)
        P.bolt_ring(k, ring + .075, 36, .013, z=.12)
        for i in range(24):                                      # warning blocks on the turning circle
            if i % 2 == 0:
                with k.at(Rz(i * 15), T(ring + .103, 0, .05), Ry(90)): k.box(.07, .16, .004, .001, mat="yellow", lv=1)
    # conduits from the reactor hatch into the ring
    for a in (15, 135, 255):
        with k.at(Rz(a)):
            for j, (m, r) in enumerate((("copper", .022), ("dark", .026), ("red", .015))):
                k.pipe([(R - .30, -.08 + j * .075, .66), (ring + .22, -.08 + j * .075, .69), (ring + .12, -.08 + j * .06, .66)], r, (12, 5), m, lv=0 if j < 2 else 1, collars=True)
            with k.at(T(R - .27, 0, .64)): P.cuboid(k, .20, .30, .13, 1, mat="paint2")
    # three arms with position thrusters and clamps
    for n, a in enumerate((30, 150, 270)):
        k.group("arm%d" % n)
        with k.at(Rz(a)):
            k.hull([(R * .86, sy * y, z) for sy in (-1, 1) for y, z in ((.26, .28), (.30, .36), (.26, .52))] + [(R + .46, sy * y, z) for sy in (-1, 1) for y, z in ((.15, .28), (.18, .36), (.15, .48))], "paint2")
            with k.at(T(R + .20, 0, .485), Rz(90)): P.greebles(k, .30, .40, .08, .010, lo_min=.003)
            for s in (-1, 1): strut(k, (R * .92, s * .40, .40), (R + .50, s * .24, .40), .045)
            c = R + .66
            k.plate([(c - .26, -.34), (c + .10, -.34), (c + .26, -.16), (c + .26, .16), (c + .10, .34), (c - .26, .34)], .14, .56, .05, .05, mat="paint2")
            k.plate([(c - .20, -.28), (c + .07, -.28), (c + .20, -.13), (c + .20, .13), (c + .07, .28), (c - .20, .28)], .55, .63, .025, mat="team", side="paint2")
            with k.at(T(c - .02, 0, .63), Rz(90)): P.hatch(k, .24, .20, .02, "team")
            for s in (-1, 1):
                with k.at(T(c - .08, s * .33, .35), Rx(-90 * s)):
                    k.lathe([(.12, 0), (.105, .05), (.14, .17), (.12, .17), (.06, .05)], (28, 12), ["dark", "nozzle", "nozzle", "nozzle", "black"])
            with k.at(T(c + .255, 0, .36), Ry(90)): P.vent(k, .20, .22, .02, lv=1)
            for s in (-1, 1):
                with k.at(T(c + .15, s * .20, .60)): P.lamp(k, .026)
    k.group("base")


def turntable(k, r=.98, h=.16):
    """Bottom plate of the head, z from 0 (the pivot height) to h."""
    k.lathe([(r * .93, -.02), (r, .02), (r, h * .75), (r * .97, h)], (96, 36), ["dark", "paint2", "paint2", "paint2"])
    P.bolt_ring(k, r * .93, 40, .012, z=h)
    for i in range(12):
        with k.at(Rz(i * 30 + 15), T(r, 0, h * .42), Ry(90)): k.box(.07, .22, .02, .005, mat="dark" if i % 3 else "yellow", lv=1)
