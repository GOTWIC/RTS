"""Shipyard, levels 1-5: a slip along +Y in which a ship grows from bare frames to a nearly finished hull.
L1 cradle, a few frames, one welding arm.  L2 gantry crane and first plating.  L3 engines, side yards, control tower, open bay frames.
L4 half-covered slip, workshops.  L5 long covered slip, three cranes, high tower, painted hull."""
import math
from structkit_b import *

NAME = "Struct_Shipyard"; AO_DIST = .7; FINE = .11
Z0 = .30                                                    # height of the slip floor
HZ = .80                                                    # axis of the hull above z = 0 at scale 1
RAIL, GR = .80, 1.02                                        # rails of the arms and of the cranes
PROF = [(.0, .25), (.24, .24), (.40, .08), (.42, -.04), (.30, -.20), (.14, -.27), (.0, -.27)]      # right half of the hull section
MOD = .40                                                   # length of a hull piece


def loop(s=1.0, d=0.0, dz=0.0):
    r = [(x * s - (d if x > 0 else 0), z * s - d * (1 if z > 0 else -1) * .8 + dz) for x, z in PROF]
    return r + [(-x, z) for x, z in reversed(r[1:-1])]


# ---------------------------------------------------------------- the slip
def floor(v):
    """One bay of the slip, .8 long: keel trench with blocks, rails, coloured edges, machinery on the flanks."""
    def f(k):
        L = .8; w = 1.16
        for s in (-1, 1):
            slab(k, [(s * .30, -L / 2), (s * w, -L / 2), (s * w, L / 2), (s * .30, L / 2)], 0, Z0 - .02, core=.05, rimw=lambda n, m: abs(n.x) > .8 and n.x * s > 0, win=v == 0)
            tl(k, [(s * .32, -L / 2), (s * .72, -L / 2), (s * .72, L / 2), (s * .32, L / 2)], Z0 - .02, .12, "paint2", .25, detail=.5, gap=.012, th=(.014, .02))
            tl(k, [(s * .87, -L / 2), (s * .96, -L / 2), (s * .96, L / 2), (s * .87, L / 2)], Z0 - .02, .06, "dark", 0, detail=0, gap=.008, th=(.01, .012))
            tl(k, [(s * 1.07, -L / 2), (s * w, -L / 2), (s * w, L / 2), (s * 1.07, L / 2)], Z0 - .02, .06, "team" if v == 0 else "paint", 0, detail=0, gap=.006, th=(.03,))
            for x, m in ((RAIL, "steel"), (GR, "steel")):                       # rails in their beds
                with k.at(T(s * x, 0, Z0 - .03)): k.box(.10, L, .035, .006, mat="dark"); k.box(.032, L, .070, .006, mat=m)
                for i in range(5):
                    with k.at(T(s * x, -L / 2 + L * (i + .5) / 5, Z0)): k.box(.085, .035, .018, .004, mat="paint2", lv=1)
            k.pipe([(s * .345, -L / 2, Z0 + .035), (s * .345, L / 2, Z0 + .035)], .020, (12, 5), "copper", collars=True)
            for i in range(2):                                                  # light strips along the trench
                with k.at(T(s * .275, -L / 4 + L / 2 * i, Z0 - .05), Ry(-s * 40)): k.box(.05, .28, .018, .004, mat="glow", side="dark", lv=0)
        k.box(.62, L, .10, 0, mat="dark")
        with k.at(T(0, 0, .10)): P.greebles(k, .46, L * .96, .07, .014, lo_min=.02)
        for y in (-.2, .2):                                                     # keel blocks with hydraulic pads
            with k.at(T(0, y, .10)):
                k.hull([(s * x, q * d, z) for s in (-1, 1) for q in (-1, 1) for x, d, z in ((.20, .075, 0), (.12, .06, .27))], "paint2")
                with k.at(T(0, 0, .27)): k.box(.30, .13, .05, .012, mat="yellow", side="paint2")
                for s in (-1, 1): strut(k, (s * .22, 0, .02), (s * .19, 0, .34), .026, lv=1)
        if v == 1:
            for s in (-1, 1):
                with k.at(T(s * .56, 0, Z0 + .012), Rz(90)): P.hazard(k, .7, .06)
    return f


def lip(k):
    """Open front end of the slip (local +Y is outside)."""
    for s in (-1, 1):
        slab(k, [(s * .30, 0), (s * 1.16, 0), (s * 1.16, .16), (s * .98, .36), (s * .30, .36)], 0, Z0 - .02, core=.05, win=False)
        tl(k, [(s * .32, .02), (s * 1.12, .02), (s * 1.12, .15), (s * .96, .20), (s * .32, .20)], Z0 - .02, .12, "team", detail=.6, gap=.012)
        with k.at(T(s * .63, .285, Z0 - .018)): k.box(.62, .11, .012, .003, mat="dark", lv=1)
        with k.at(T(s * .63, .285, Z0 - .006)): P.hazard(k, .60, .09)
        for x in (RAIL, GR):                                                    # buffers
            with k.at(T(s * x, .05, Z0 - .02)): k.box(.13, .09, .15, .02, mat="yellow", side="paint2")
        with k.at(T(s * .36, .30, Z0)): k.cyl(.035, .30, (14, 6), "paint2", c=.01); k.pipe([(0, 0, .28), (0, .07, .34)], .02, (10, 4), "dark"); lamps(k, [(0, .0, .30)], .04)
        lamps(k, [(s * .94, .30, Z0)], .022)
    k.plate([(-.31, 0), (.31, 0), (.31, .30), (-.31, .30)], 0, .11, .02, mat="dark")
    with k.at(T(0, .14, .11)): k.box(.07, .26, .012, .002, mat="glow")


def head(k):
    """Closed rear end: winch house with windows (local -Y is outside)."""
    slab(k, [(-1.16, 0), (-1.16, -.18), (-.98, -.40), (.98, -.40), (1.16, -.18), (1.16, 0)], 0, Z0 - .02, core=.05)
    for s in (-1, 1):
        tl(k, [(s * .74, -.02), (s * 1.12, -.02), (s * 1.12, -.17), (s * .96, -.36), (s * .74, -.36)], Z0 - .02, .12, "team", detail=.7, gap=.012)
        for x in (RAIL, GR):
            with k.at(T(s * x, -.05, Z0 - .02)): k.box(.13, .09, .15, .02, mat="yellow", side="paint2")
        lamps(k, [(s * 1.06, -.20, Z0 + .01)], .03)
    k.loft([[(x, y, z) for x, y in p] for p, z in (([(-.70, -.38), (.70, -.38), (.70, -.02), (-.70, -.02)], Z0 - .03), ([(-.70, -.38), (.70, -.38), (.70, -.02), (-.70, -.02)], .60), ([(-.62, -.33), (.62, -.33), (.62, -.06), (-.62, -.06)], .68))], "paint2")
    tl(k, [(-.24, -.32), (.24, -.32), (.24, -.07), (-.24, -.07)], .68, .10, "paint", .1, detail=.9, gap=.012)
    for s in (-1, 1): tl(k, [(s * .25, -.32), (s * .60, -.32), (s * .60, -.07), (s * .25, -.07)], .68, .10, "team", detail=.9, gap=.012)
    with k.at(frame((0, -.383, .50), (1, 0, 0), (0, -1, 0))): P.windows(k, 17, .042, .040, .026, .8)
    for s in (-1, 1):
        with k.at(frame((s * .36, -.383, .37), (1, 0, 0), (0, -1, 0))): louvre(k, .44, .13)
        with k.at(frame((s * .36, -.015, .48), (-1, 0, 0), (0, 1, 0))): k.box(.36, .16, .012, .004, mat="dark", lv=1); P.windows(k, 5, .042, .045, .026, .9)
        with k.at(T(s * .60, -.20, .66), Rz(90)): k.cyl(.06, .26, (18, 7), "dark", c=.012); lamps(k, [(0, 0, .26)], .025)
    with k.at(T(-.20, -.02, .43), Rx(-90)): k.cyl(.10, .05, (24, 10), "steel", c=.01); k.cyl(.035, .09, (12, 6), "copper")


# ---------------------------------------------------------------- the ship
def frames(k, s0=1.0, s1=1.0, sm=None, dz=0.0):
    """Hull piece as bare frames: two web frames, stringers, keel plate, machinery already inside.  s0 / s1: size of the section aft and forward."""
    y0, y1 = -MOD / 2, MOD / 2
    at = lambda y: s0 + (s1 - s0) * (y - y0) / (y1 - y0)
    for y in (y0 + .055, y0 + .055 + MOD / 2):
        s = at(y); o, i = loop(s, 0, dz), loop(s, .055, dz)
        hoop(k, o, i, y - .013, y + .013, "steel")
        hoop(k, loop(s, .0, dz), loop(s, .016, dz), y - .030, y + .030, "steel", lv=1)
        for x in (-.2, 0, .2):                                                    # lightening holes are read as dark discs
            with k.at(frame((x * s, y - .015, -.24 * s + dz), (1, 0, 0), (0, -1, 0))): k.cyl(.012, .003, 8, "black", lv=1)
    for j, (x, z) in enumerate(loop(1.0)):
        if j == 6: continue
        k.pipe([(x * .965 * s0, y0, z * .965 * s0 + dz), (x * .965 * s1, y1, z * .965 * s1 + dz)], .017, (8, 4), "steel" if j % 3 else "copper", bend=0)
    k.hull([(a * .10 * s, y, z * s + dz) for a in (-1, 1) for y, s in ((y0, s0), (y1, s1)) for z in (-.27, -.21)], "paint2")
    k.hull([(a * .22 * s, y, z * s + dz) for a in (-1, 1) for y, s in ((y0, s0), (y1, s1)) for z in (-.075, -.055)], "dark")
    m = (s0 + s1) / 2
    with k.at(T(0, 0, -.055 * m + dz)): P.greebles(k, .36 * m, MOD * .92, .10 * m, .012, lo_min=.012)


def ribs(k): frames(k)
def bow_ribs(k): frames(k, 1.0, .72, dz=-.0)
def tip_ribs(k): frames(k, .72, .34)


def hull_shell(k, st, mats, team=lambda seg: False, tgt=.03):
    """Plated piece: closed body and separate plates; st = [(y, scale)], y falling."""
    sh = Shell([(y, [(x * s, z * s) for x, z in PROF]) for y, s in st]); sh.body(k, "dark")
    y1, y0 = st[0][0], st[-1][0]

    def side(sd):
        for seg in range(5):
            m = ["team"] if team(seg) else mats[seg]
            sh.strip(k, seg, y1 - .006, y0 + .006, tgt * (1.6 if seg in (0, 1) else 1), m, h=(.010, .020), gap=.006, skip=.0, lv=0 if seg < 4 else 1)
    k.both(side)
    return sh


GREY = [["paint"], ["paint", "paint", "paint2"], ["paint2", "paint"], ["paint2"], ["dark"]]


def plated(k):
    """Middle piece, primed plates, one still missing."""
    sh = hull_shell(k, [(MOD / 2, 1.0), (-MOD / 2, 1.0)], GREY)
    with k.at(T(0, 0, .262)): P.greebles(k, .20, MOD * .8, .045, .010, lo_min=.012)
    for s in (-1, 1):
        with k.at(sh.on(1, .5, .08, .018) if s > 0 else Sc(-1, 1, 1) @ sh.on(1, .5, .08, .018)): louvre(k, .12, .11, .016)


def plated_b(k):
    """Middle piece with colour and a gun ring on deck."""
    sh = hull_shell(k, [(MOD / 2, 1.0), (-MOD / 2, 1.0)], GREY, team=lambda q: q == 1)
    with k.at(T(0, 0, .255)):
        k.lathe([(.155, 0), (.155, .035), (.13, .045), (.115, .045), (.115, .01)], (40, 14), ["paint2", "steel", "steel", "dark", "black"]); P.bolt_ring(k, .142, 18, .006, z=.040)
    for s in (-1, 1):
        with k.at(frame((s * .425, 0, .02), (0, s, 0), (s, 0, .1))): P.windows(k, 5, .030, .022, .020, .8)


def bow(k):
    """Finished bow, 1.0 long, from y = -.2 on."""
    sh = hull_shell(k, [(.80, .16), (.55, .52), (.20, .82), (-.20, 1.0)], GREY, team=lambda q: q == 1, tgt=.045)
    with k.at(T(0, .02, .235), Rx(-7)): P.greebles(k, .16, .30, .04, .010, lo_min=.012)
    for s in (-1, 1): k.pipe([(s * .10, .50, .03), (s * .10, .92, .02)], .022, (14, 6), "steel"); lamps(k, [(s * .26, .20, .20)], .020)


def stern(k):
    """Engine block, .7 long, from y = .2 back to y = -.5."""
    sh = hull_shell(k, [(.20, 1.0), (-.12, 1.06), (-.30, .92)], GREY, team=lambda q: q == 1, tgt=.04)
    for s in (-1, 1):
        with k.at(T(s * .19, -.26, -.02), Rx(90)):
            k.lathe([(.15, 0), (.165, .05), (.165, .10), (.135, .14), (.15, .24), (.145, .30), (.125, .30), (.10, .16), (.03, .14)], (44, 16), ["paint2", "paint2", "dark", "nozzle", "nozzle", "nozzle", "nozzle", "black", "black"])
            for i in range(12):
                with k.at(Rz(30 * i), T(.150, 0, .15)): k.box(.018, .05, .12, .004, mat="nozzle", lv=1)
    for s in (-1, 1):
        with k.at(T(s * .46, -.02, -.02)):
            k.hull([(s * x, y, z) for x, y, z in ((-.06, .18, -.08), (-.06, -.26, -.08), (.10, .06, -.05), (.10, -.22, -.05), (-.06, .16, .10), (-.06, -.24, .10), (.09, .04, .07), (.09, -.20, .07))], "paint2")
            with k.at(T(s * .015, -.06, .083), Ry(s * 10)): k.box(.12, .20, .014, .004, mat="team")
    with k.at(T(0, -.05, .262), Rz(0)): P.greebles(k, .26, .34, .07, .014, lo_min=.012)


def bridge(k):
    """Deck house of the ship under construction, stands on the hull top."""
    p = [(-.15, -.20), (.15, -.20), (.17, .06), (.09, .20), (-.09, .20), (-.17, .06)]
    k.plate(inset(p, -.03), -.02, .05, .012, mat="paint2"); z = tower(k, p, .04, .22, .84, .05, .02, win=.026)
    with k.at(T(0, -.06, z)): P.hatch(k, .10, .12); P.mast(k, .24, .008, 2, lv=1)
    with k.at(T(.09, .05, z)): P.dome(k, .030, lv=1)


# ---------------------------------------------------------------- machines
TIPS = {"arm": (-.50, 0, .60), "arm_b": (-.37, 0, .74)}      # welding tips; the arms reach inwards (-X) from their rail


def arm(tip):
  def f(k):
    """Welding robot on a rail carriage; everything reaches towards local -X."""
    k.box(.20, .34, .09, .015, .015, mat="paint2");
    for y in (-.13, .13):
        with k.at(T(0, y, -.01)): k.box(.15, .06, .07, .01, mat="dark")
    with k.at(T(0, 0, .09)): k.lathe([(.095, 0), (.095, .04), (.075, .06), (.075, .12)], (32, 12), ["paint2", "steel", "dark", "dark"]); P.bolt_ring(k, .085, 10, .007, z=.045)
    a, b, c, e = Vector((0, 0, .27)), Vector((.12, 0, .74)), Vector((-.33, 0, .90)) + Vector((tip[0] + .5, 0, (tip[2] - .6) * .9)), Vector(tip)
    for s in (-1, 1):                                                             # fork and lower arm
        k.hull([(x, s * y, z) for x, z in ((-.07, .20), (.07, .20), (-.05, .30), (.05, .30)) for y in (.045, .075)], "yellow")
    d = (b - a).normalized(); n = Vector((d.z, 0, -d.x))
    k.hull([a + n * u * .055 + Vector((0, v * .036, 0)) for u in (-1, 1) for v in (-1, 1)] + [b + n * u * .040 + Vector((0, v * .032, 0)) for u in (-1, 1) for v in (-1, 1)], "yellow")
    d = (c - b).normalized(); n = Vector((d.z, 0, -d.x)); q = b - d * .12
    k.hull([q + n * u * .055 + Vector((0, v * .05, 0)) for u in (-1, 1) for v in (-1, 1)] + [c + n * u * .028 + Vector((0, v * .026, 0)) for u in (-1, 1) for v in (-1, 1)], "yellow")
    with k.at(frame(q - d * .005, (0, 1, 0), -d)): k.box(.12, .13, .08, .014, mat="paint2"); louvre(k, .08, .08, .09)
    for p, r, w in ((a, .062, .18), (b, .056, .16), (c, .038, .09)):              # joints with drives
        with k.at(T(*p), Rx(90), T(0, 0, -w / 2)): k.cyl(r, w, (28, 10), "dark", c=.008); k.cyl(r * .6, w + .02, (18, 6), "steel", lv=1)
    strut(k, (-.055, 0, .24), (.055, 0, .62), .022)
    t = (e - c); m = c + t * .55
    k.pipe([c, m], .024, (14, 6), "paint2"); k.pipe([m, e], .011, (10, 5), "copper")
    with k.at(frame(m, (0, 1, 0), t)): k.cyl(.034, .05, (18, 7), "dark", c=.006)
    k.pipe([(.06, .06, .12), (.17, .07, .45), (.17, .05, .74), (.02, .045, .90), (-.24, .03, .93), m + Vector((0, .02, .03))], .010, (8, 4), "red", lv=1, bend=.10)
    k.pipe([(.06, -.06, .12), (.19, -.06, .45), (.18, -.05, .76), (.02, -.045, .91), (-.24, -.03, .94), m + Vector((0, -.02, .03))], .012, (8, 4), "dark", lv=0, bend=.10)
    with k.at(T(-.16, 0, .905)): k.box(.10, .055, .04, .01, mat="paint2")
  return f


def crane(H, w=GR, big=False):
    """Portal crane across the slip, legs on the outer rails, trolley with hook."""
    def f(k):
        d = .26 if not big else .34; r = .036 if not big else .046
        for s in (-1, 1):
            for q in (-1, 1):
                k.pipe([(s * w, q * d, .10), (s * (w - .05), q * d * .42, H - .06)], r, (12, 6), "yellow")
                with k.at(T(s * w, q * d, 0)): k.box(.12, .18, .11, .018, mat="paint2"); k.box(.14, .05, .05, .006, mat="dark", lv=1)
            k.pipe([(s * w, -d, .16), (s * w, d, .16)], r * .8, (10, 5), "yellow")
            zm = H * .5; k.pipe([(s * (w - .025), -d * .70, zm), (s * (w - .025), d * .70, zm)], r * .7, (10, 5), "yellow")
            for q in (-1, 1): k.pipe([(s * w, q * d * .95, .18), (s * (w - .022), -q * d * .72, zm)], r * .42, (8, 4), "steel")
            with k.at(T(s * (w + .02), 0, .20)): P.cuboid(k, .12, .22, .15, 1 if s > 0 else 5, mat="paint2")
        for q in (-1, 1):                                                          # twin girders
            with k.at(T(0, q * .105, H - .07)): k.box(2 * w + .14, .075, .15, .012, mat="yellow");
            with k.at(T(0, q * .105, H + .08)): k.box(2 * w - .1, .022, .022, .004, mat="steel", lv=1)
            for i in range(9):
                with k.at(T(-w + (i + .5) * 2 * w / 9, q * .145, H - .05), Rx(-90 * q)): k.box(.02, .10, .012, .003, mat="yellow", lv=1)
            for x in (-w + .12, w - .12):
                with k.at(frame((x, q * .1435, H + .005), (-q, 0, 0), (0, q, 0))): P.hazard(k, .20, .10)
            with k.at(frame((-.42, q * .1435, H + .005), (-q, 0, 0), (0, q, 0))): P.text(k, "K-%02d" % (7 if big else 4), .105, "black")
        for s in (-1, 1):
            with k.at(T(s * (w + .02), 0, H - .08)): k.box(.13, .34, .19, .02, mat="yellow", side="paint2")
            lamps(k, [(s * (w + .02), .12, H + .11), (s * .5, 0, H - .1)], .026)
        with k.at(T(.26 if not big else -.30, 0, H + .07)):                        # trolley
            k.box(.30, .30, .05, .01, mat="paint2");
            with k.at(T(0, .03, .05)): k.box(.22, .16, .10, .018, mat="team", side="paint2");
            with k.at(T(-.11, -.10, .10), Ry(90)): k.cyl(.045, .22, (20, 8), "steel");
            for x in (-.04, .04): k.pipe([(x, -.02, .0), (x, -.02, -.30)], .007, (6, 3), "steel")
            with k.at(T(0, -.02, -.40)): k.box(.13, .07, .10, .015, mat="yellow"); k.pipe([(0, 0, 0), (0, 0, -.05), (.03, 0, -.08), (.05, 0, -.04)], .011, (8, 4), "steel")
        with k.at(T(-w + .22, .20, H - .26)):                                      # cabin
            k.plate(rrect(.20, .17, .03), 0, .20, .02, .02, mat="paint", side="black"); k.plate(rrect(.22, .19, .03), .18, .22, .01, mat="paint"); k.box(.21, .18, .05, .01, mat="paint2")
            with k.at(frame((0, .087, .11), (-1, 0, 0), (0, 1, 0))): P.windows(k, 3, .042, .060, .012, 1, "black")
    return f


def flood(k):
    """Floodlight mast; the lamps look towards local -X."""
    with k.at(T(0, 0, 0)): k.box(.16, .16, .10, .02, mat="paint2"); P.bolts(k, [(x, y) for x in (-.055, .055) for y in (-.055, .055)], .009, .11)
    k.cyl(.030, 1.42, (14, 6), "paint2", r2=.020)
    for z in (.45, .85):
        with k.at(T(0, 0, z)): k.cyl(.040, .03, 14, "dark", lv=1)
    k.pipe([(.034, 0, .1), (.034, 0, 1.34)], .008, (6, 3), "dark", lv=1)
    with k.at(T(-.02, 0, 1.40), Ry(-62)):
        k.box(.20, .40, .035, .008, mat="dark")
        for y in (-.10, .10):
            with k.at(T(0, y, .035)): k.box(.15, .15, .055, .012, mat="paint2");
            with k.at(T(0, y, .088)): k.box(.115, .115, .012, .003, mat="light")


# ---------------------------------------------------------------- side yards
def side(v, w=.62):
    """Yard beside the slip, .8 long; inner edge at local x = 0."""
    def f(k):
        L = .8
        slab(k, [(0, -L / 2), (w, -L / 2), (w, L / 2), (0, L / 2)], 0, Z0 - .05, core=.05, rimw=lambda n, m: n.x > .8, win=v == 1)
        tl(k, [(.02, -L / 2), (w - .16, -L / 2), (w - .16, L / 2), (.02, L / 2)], Z0 - .05, .10, "paint" if v else "paint2", .3, detail=.7, gap=.012)
        tl(k, [(w - .16, -L / 2), (w, -L / 2), (w, L / 2), (w - .16, L / 2)], Z0 - .05, .10, "team", detail=.3, gap=.012)
        lamps(k, [(w - .04, -L / 2 + .06, Z0 - .01)], .016)
    return f


def side_end(w):
    """Bevelled end of a yard (local +Y outside)."""
    def f(k):
        slab(k, [(0, 0), (w, 0), (w - .26, .30), (0, .30)], 0, Z0 - .05, core=.05, win=False)
        tl(k, [(.02, .01), (w - .06, .01), (w - .29, .28), (.02, .28)], Z0 - .05, .10, "paint", .3, detail=.6, gap=.012)
        lamps(k, [(w - .26, .20, Z0 - .02)], .020)
    return f


def rack(k):
    """Hull plates standing in a rack, sorted by size."""
    k.box(.50, .66, .05, .01, mat="dark")
    for y in (-.28, 0, .28):
        with k.at(T(0, y, .04)): k.box(.50, .045, .05, .008, mat="yellow" if y == 0 else "paint2")
        for s in (-1, 1): k.pipe([(s * .235, y, .05), (s * .235, y, .46)], .018, (8, 4), "paint2")
    for i in range(6):
        h = (.42, .38, .44, .34, .40, .30)[i]; l = (.58, .62, .50, .60, .54, .46)[i]; m = ("paint", "team", "steel", "paint", "paint2", "paint")[i]
        with k.at(T(-.185 + i * .070, (i % 3 - 1) * .02, .09), Ry(7), Rz(90), Rx(90)):
            k.plate([(-l / 2, 0), (l / 2, 0), (l / 2, h * .75), (l / 2 - h * .25, h), (-l / 2, h)] if i % 2 else [(-l / 2, 0), (l / 2, 0), (l / 2, h), (-l / 2 + .08, h), (-l / 2, h - .08)], -.013, .013, .005, mat=m)


def stacks(k):
    """Containers and pipes in cradles."""
    for i, (y, m, z) in enumerate(((-.22, "team", 0), (.05, "paint", 0), (-.09, "paint2", .20))):
        with k.at(T(-.05, y, z)):
            k.box(.44, .24, .19, .014, .014, mat=m)
            for j in range(6):
                with k.at(T(-.175 + j * .07, 0, .187)): k.box(.026, .21, .010, .003, mat=m, lv=1)
            with k.at(T(.222, 0, .095), Ry(90)): k.box(.15, .19, .008, .003, mat="dark", lv=1)
    for i in range(3):
        k.pipe([(-.25, .24 + (i % 2) * .07, .035 + (i // 2) * .06), (.20, .24 + (i % 2) * .07, .035 + (i // 2) * .06)], .032, (12, 6), "steel" if i else "copper")
    with k.at(T(.02, .275, 0)): k.box(.05, .19, .03, .005, mat="dark", lv=1)


def shop(k):
    """Workshop hall, .78 long, .56 wide, shed roof with skylights; big door towards the slip (local -X)."""
    L, w = .74, .52
    k.loft([[(x, y, z) for x, z in ((-w / 2, 0), (w / 2, 0), (w / 2, .40), (w / 2 - .10, .52), (-w / 2 + .06, .60), (-w / 2, .54))] for y in (-L / 2, L / 2)], "paint2")
    for y0, y1, m in ((-L / 2, -.13, "paint"), (-.13, .13, "team"), (.13, L / 2, "paint")):          # roof plates on the slope
        c = (y0 + y1) / 2
        with k.at(T(-.02, c, .565), Ry(12.5)): k.box(.34, y1 - y0 - .02, .03, .008, mat=m); (P.fan(k, .085, .05) if m == "team" else louvre(k, .20, .12, .05))
    for y in (-.25, .25):
        with k.at(T(.20, y, .455), Ry(50)): k.box(.10, .19, .02, .004, mat="glow", side="dark")
    with k.at(frame((-w / 2, 0, .24), (0, -1, 0), (-1, 0, 0))):                    # door, half open, light inside
        k.box(.40, .42, .012, .003, mat="dark");
        with k.at(T(0, .10, .010)): k.box(.36, .18, .016, .004, mat="yellow", lv=0)
        with k.at(T(0, -.10, .010)): k.box(.34, .17, .006, 0, mat="window", lv=1)
    with k.at(frame((w / 2, 0, .24), (0, 1, 0), (1, 0, 0))):
        P.windows(k, 10, .042, .040, .026, .75)
        with k.at(T(0, -.12, 0)): louvre(k, .5, .10)
    for s in (-1, 1):
        with k.at(frame((0, s * L / 2, .22), (-s, 0, 0), (0, s, 0))): k.plate(rrect(.40, .30, .05), 0, .022, .008, mat="paint", side="paint2"); P.hatch(k, .16, .22, .035)
    with k.at(T(.10, -.30, .46)): k.cyl(.035, .30, (14, 6), "nozzle", c=.006)
    with k.at(T(.10, -.20, .46)): k.cyl(.028, .24, (14, 6), "nozzle", c=.006)


def store(k):
    """Gas tanks for the welders."""
    k.box(.50, .60, .04, .01, mat="dark")
    for i, (x, y, m) in enumerate(((-.12, -.17, "paint"), (.12, -.17, "team"), (-.12, .10, "team"), (.12, .10, "paint"))):
        with k.at(T(x, y, .03)): tank_up(k, .105, .46, m)
    k.pipe([(-.12, -.17, .52), (-.12, .10, .54), (.12, .10, .52)], .014, (10, 4), "copper"); k.pipe([(.12, -.17, .52), (.0, -.17, .56), (.0, .24, .56), (0, .26, .05)], .014, (10, 4), "red", lv=1)
    with k.at(T(0, .25, .03)): P.cuboid(k, .34, .10, .16, 1, mat="paint2")


# ---------------------------------------------------------------- covered slip
BW, BH = 1.27, 1.92                                         # half width at the foot, eaves height


def bay(k):
    """Portal frame over the slip."""
    for s in (-1, 1):
        k.hull([(s * x, q * .085, z) for q in (-1, 1) for x, z in ((BW - .10, Z0 - .06), (BW + .10, Z0 - .06), (BW - .04, 1.0), (BW + .07, 1.0))], "paint2")
        k.hull([(s * x, q * .070, z) for q in (-1, 1) for x, z in ((BW - .04, .98), (BW + .07, .98), (BW - .14, BH), (BW + .09, BH - .06))], "paint2")
        k.hull([(s * x, q * .062, z) for q in (-1, 1) for x, z in ((BW - .16, BH - .14), (BW + .07, BH - .02), (.60, BH + .24), (.60, BH + .38), (BW - .10, BH + .06))], "paint2")
        with k.at(frame((s * (BW + .085), 0, .72), (0, s, 0), (s, 0, .06))): k.plate(rrect(.12, .62, .03), -.02, .022, .008, mat="team", side="paint2")
        with k.at(T(s * BW, 0, Z0 - .07)): k.box(.30, .28, .07, .015, mat="dark"); P.bolts(k, [(x, y) for x in (-.12, .12) for y in (-.11, .11)], .011, .08)
        k.pipe([(s * (BW - .10), .095, Z0), (s * (BW - .11), .080, 1.0), (s * (BW - .20), .075, BH - .12), (s * .62, .07, BH + .20)], .014, (8, 4), "copper", lv=1)
        lamps(k, [(s * (BW + .02), 0, BH + .0)], .020)
        for x, z in ((.72, BH + .15), (.98, BH + .02)):
            with k.at(T(s * x, 0, z - .03), Rx(180)): k.box(.14, .10, .03, .006, mat="light", side="dark")
    with k.at(T(0, 0, BH + .245)):                                                   # ridge box with the cable trunk
        for y in (-.045, .045): k.pipe([(-.62, y, .05), (.62, y, .05)], .024, (10, 5), "paint2")
        k.box(.16, .16, .12, .02, mat="paint2")


def roof(k):
    """Roof between two frames (.8 long), open along the ridge so that the ship stays visible."""
    L = .8
    for s in (-1, 1):
        a = math.degrees(math.atan2(.32, BW - .10 - .60))
        with k.at(T(s * ((BW - .10 + .60) / 2), 0, BH + .235), Ry(s * a)):
            w = math.hypot(.32, BW - .70)
            k.box(w + .06, L - .02, .05, .01, .01, mat="dark")
            with k.at(T(0, 0, .05)):
                for i, (y0, y1) in enumerate(((-L / 2, -.10), (-.10, .10), (.10, L / 2))):
                    if i == 1:
                        with k.at(T(0, 0, 0)): k.box(w * .94, .13, .012, .003, mat="glow", side="dark");
                        for j in range(6):
                            with k.at(T(-w * .40 + j * w * .16, 0, 0)): k.box(.018, .15, .024, .004, mat="paint2", lv=1)
                    else:
                        for j, (x0, x1) in enumerate(((-w / 2, -.06), (-.06, w / 2))):
                            m = "team" if (j == (1 if s > 0 else 0)) else "paint"
                            with k.at(T((x0 + x1) / 2, (y0 + y1) / 2, 0)):
                                k.box(x1 - x0 - .02, y1 - y0 - .03, .030, .008, mat=m)
                                if (i + j) % 2 == 0:
                                    with k.at(T(0, 0, .03)): louvre(k, .16, .11, .025)
            with k.at(T(-s * (w / 2 + .02), 0, .02)): k.box(.07, L, .075, .012, mat="yellow", side="paint2")
        k.pipe([(s * (BW - .02), -L / 2, BH + .10), (s * (BW - .02), L / 2, BH + .10)], .036, (12, 5), "paint2")
        k.pipe([(s * (BW + .06), -L / 2, 1.02), (s * (BW + .06), L / 2, 1.02)], .026, (10, 5), "steel")
        for q in (-1, 1): k.pipe([(s * (BW + .04), q * L / 2, 1.02), (s * (BW + .0), 0, BH + .06)], .014, (8, 4), "steel", lv=0)


# ---------------------------------------------------------------- control tower
def tfoot(k):
    k.plate(rrect(.78, .78, .20), 0, .16, .03, mat="paint2"); k.plate(rrect(.62, .62, .17), .15, .30, .03, mat="paint2")
    for i in range(4):
        with k.at(Rz(90 * i), T(.31, 0, .23), Ry(90)): louvre(k, .10, .26, .03)
    lamps(k, [(x, y, .16) for x in (-.28, .28) for y in (-.28, .28)], .024)
    P.bolt_ring(k, .35, 4, .012, z=.16)


SH = .56                                                    # height of a storey


def storey(k):
    """Octagonal storey: windows and armour alternate, floor frames top and bottom."""
    r = .285; n = 8; c = r * math.cos(math.pi / n); w = 2 * r * math.sin(math.pi / n)
    k.loft([[(x, y, z) for x, y in ngon(r, n)] for z in (0, SH)], "paint2")
    k.plate(ngon(r + .035, n), SH - .07, SH, .018, .018, mat="paint2")
    for i in range(n):
        with k.at(frame((*pt(c, 45 * i), SH * .44), (*pt(1, 45 * i + 90), 0), (*pt(1, 45 * i), 0))):
            if i % 4 == 0:
                k.plate(rrect(w * .92, SH * .78, .04), -.02, .035, .012, mat="team", side="paint2"); louvre(k, .10, .16, .05)
            elif i % 4 == 2:
                k.plate(rrect(w * .92, SH * .78, .04), -.02, .030, .012, mat="paint", side="paint2"); P.hatch(k, .11, .17, .045)
            else:
                for v in (-.13, -.02, .09):
                    with k.at(T(0, v, .0)): P.windows(k, 3, .042, .040, .022, .8)
    with k.at(Rz(112.5)):
        for y in (-.035, .035): k.pipe([(r + .03, y, 0), (r + .03, y, SH)], .009, (6, 4), "steel", lv=1)
        for i in range(9): k.pipe([(r + .03, -.035, .03 + i * .06), (r + .03, .035, .03 + i * .06)], .006, (6, 3), "steel", lv=1)
    with k.at(Rz(22.5)): k.pipe([(r + .03, 0, 0), (r + .03, 0, SH)], .020, (10, 5), "copper", collars=True)


def cab(k):
    """Glazed control room with roof, radar and mast."""
    n = 8
    k.loft([[(x, y, z) for x, y in ngon(r, n)] for r, z in ((.27, 0), (.42, .11), (.42, .15), (.40, .16))], "paint2")
    k.loft([[(x, y, z) for x, y in ngon(r, n)] for r, z in ((.385, .15), (.43, .34))], "black")
    for i in range(n):
        q = .407 * math.cos(math.pi / n)
        with k.at(frame((*pt(q, 45 * i), .245), (*pt(1, 45 * i + 90), 0), Vector((*pt(1, 45 * i), -.21)))):
            for v in (-.042, .042):
                with k.at(T(0, v, -.004)): P.windows(k, 4, .060, .060, .010, .9, "black")
    k.plate(ngon(.47, n), .335, .40, .03, .02, mat="paint2")
    for i in range(n): tl(k, facet(.17, .445, 45 * i, 22.5), .40, .2, "team" if i % 2 == 0 else "paint", 0, 45 * i + 90, .0, .010, (.02,))
    k.lathe([(.17, .39), (.17, .46), (.12, .49)], (28, 10), ["paint2", "steel", "paint2"])
    with k.at(T(0, 0, .48)): P.mast(k, .74, .020, 3)
    with k.at(T(.28, 0, .42)): P.dome(k, .075, "paint")
    with k.at(T(-.20, .20, .42)): P.radar_bar(k, .26)
    with k.at(T(-.12, -.27, .42)): P.dish(k, .10)
    lamps(k, [(*pt(.43, a), .42) for a in (22, 112, 202, 292)], .022)


# ---------------------------------------------------------------- layout
def mul(ms):
    r = Matrix()
    for m in ms: r = r @ m
    return r


PARTS = {"floor_a": floor(0), "floor_b": floor(1), "lip": lip, "head": head,
         "ribs": ribs, "bow_ribs": bow_ribs, "tip_ribs": tip_ribs, "plated": plated, "plated_b": plated_b, "bow": bow, "stern": stern, "bridge": bridge,
         "arm": arm(TIPS["arm"]), "arm_b": arm(TIPS["arm_b"]), "crane": crane(1.52), "crane_l": crane(1.78, big=True), "flood": flood,
         "side_a": side(0), "side_b": side(1), "side_end": side_end(.62), "side_wa": side(0, 1.02), "side_wb": side(1, 1.02), "side_wend": side_end(1.02), "rack": rack, "stacks": stacks, "shop": shop, "store": store,
         "bay": bay, "roof": roof, "tfoot": tfoot, "storey": storey, "cab": cab}
BAYS = {1: 3, 2: 4, 3: 5, 4: 6, 5: 7}; ARM = {1: "arm", 2: "arm", 3: "arm", 4: "arm", 5: "arm_b"}


def ship(L):
    """Pieces of the hull from stern to bow, and the scale of the section."""
    return {1: (["ribs", "ribs", "ribs", "bow_ribs"], .92), 2: (["plated", "plated", "ribs", "ribs", "ribs", "bow_ribs", "tip_ribs"], .96),
            3: (["stern", "plated", "plated_b", "plated", "ribs", "ribs", "ribs", "bow_ribs", "tip_ribs"], 1.0),
            4: (["stern", "plated", "plated_b", "plated", "plated_b", "ribs", "ribs", "bow_ribs", "tip_ribs"], 1.12),
            5: (["stern", "plated", "plated_b", "plated", "plated_b", "plated", "ribs", "bow"], 1.30)}[L]


def arms(L):
    """(side, y, turn) of the welding arms."""
    return {1: [(1, .35, 0)], 2: [(1, .55, 0), (-1, .05, 0)], 3: [(1, .95, 0), (-1, .55, 0), (1, .05, 0)],
            4: [(1, 1.35, 0), (-1, 1.0, 0), (1, .45, 0), (-1, .1, 0)], 5: [(1, 1.55, 0), (-1, 1.45, 0), (1, .9, 0), (-1, .7, 0), (1, .1, 0), (-1, -.2, 0)]}[L]


def arm_m(L, s, y): return T(s * RAIL, y, Z0 + .04) @ (Matrix() if s > 0 else Rz(180))


def layout(L):
    out = []; add = lambda p, *m: out.append((p, mul(m)))
    n = BAYS[L]; h = n * .4; mir = Sc(-1, 1, 1)
    for i in range(n): add("floor_a" if i % 2 == 0 else "floor_b", T(0, -h + .4 + .8 * i, 0))
    add("lip", T(0, h, 0)); add("head", T(0, -h, 0))
    # the ship, stern towards the station
    pcs, s = ship(L); y = {1: -.62, 2: -1.18, 3: -1.45, 4: -1.75, 5: -1.95}[L]; z = Z0 + .125 + .27 * s
    for i, p in enumerate(pcs): add(p, T(0, y + i * MOD * s, z), Sc(s))
    if L >= 4: add("bridge", T(0, y + (2.0 if L == 4 else 2.9) * MOD * s, z + .27 * s), Sc(1.25 if L == 5 else 1.0))
    for sd, yy, _ in arms(L): add(ARM[L], arm_m(L, sd, yy))
    # cranes
    if L == 2: add("crane", T(0, -.35, Z0 + .04))
    if L == 3: add("crane", T(0, 1.42, Z0 + .04)); add("crane", T(0, .30, Z0 + .04), Rz(180))
    if L == 4: add("crane_l", T(0, 1.72, Z0 + .04)); add("crane", T(0, .74, Z0 + .04), Rz(180))
    if L == 5: add("crane_l", T(0, 2.42, Z0 + .04)); add("crane_l", T(0, 1.22, Z0 + .04), Rz(180)); add("crane", T(0, -1.0, Z0 + .04))
    # side yards: list of (first bay centre, number) on both sides
    yards = {1: [], 2: [(1, -.4, 2)], 3: [(1, -.8, 3), (-1, -.8, 3)], 4: [(1, -1.2, 4), (-1, -1.2, 4)], 5: [(1, -1.6, 5), (-1, -1.6, 5)]}[L]
    for sd, y0, m in yards:
        fl = Matrix() if sd > 0 else mir
        for i in range(m): add(("side_a", "side_b", "side_wa", "side_wb")[i % 2 + 2 * (L >= 4)], fl, T(1.16, y0 + .8 * i, 0))
        e = "side_wend" if L >= 4 else "side_end"; add(e, fl, T(1.16, y0 + .8 * (m - .5), 0)); add(e, fl, T(1.16, y0 - .4, 0), Sc(1, -1, 1))
    zs = Z0 - .01; X = 1.50
    if L == 2: add("rack", T(1.44, -.40, zs)); add("stacks", T(1.44, .38, zs))
    if L == 3:
        add("rack", T(1.46, .80, zs)); add("stacks", T(1.46, .02, zs)); add("store", T(1.46, -.80, zs))
        add("shop", T(-1.47, .62, zs), Rz(180)); add("rack", T(-1.46, -.10, zs), Rz(180))
    X = 1.80
    if L == 4:
        for p, yy in (("rack", 1.18), ("shop", .40), ("store", -.38), ("stacks", -1.14)): add(p, T(X, yy, zs))
        for p, yy in (("shop", 1.14), ("stacks", .38), ("shop", -.42)): add(p, T(-X, yy, zs), Rz(180))
    if L == 5:
        for p, yy in (("rack", 1.62), ("shop", .84), ("store", .06), ("shop", -.72), ("stacks", -1.52)): add(p, T(X + .04, yy, zs))
        for p, yy in (("stacks", 1.62), ("shop", .86), ("rack", .08), ("shop", -.72)): add(p, T(-X - .04, yy, zs), Rz(180))
    # lights
    for x, yy in {1: [(-1.06, -.85)], 2: [(-1.09, -1.40), (1.09, 1.50)], 3: [(-1.09, 1.90), (1.09, 1.90), (1.30, -1.36)],
                  4: [(-1.09, 2.30), (1.09, 2.30), (1.36, 1.55), (-1.36, 1.55)], 5: [(-1.09, 2.72), (1.09, 2.72), (1.40, 2.10), (-1.40, 2.10)]}[L]:
        add("flood", T(x, yy, Z0 - .02 if abs(x) < 1.16 else Z0 - .04), Matrix() if x > 0 else Rz(180), Sc({1: .80, 2: .95, 3: 1.05, 4: 1.15, 5: 1.25}[L]))
    # frames and roof
    fr = {3: [-1.6, -.8], 4: [-2.0, -1.2, -.4, .4], 5: [-2.4, -1.6, -.8, 0, .8]}.get(L, [])
    for yy in fr: add("bay", T(0, yy, 0))
    if L >= 4:
        for a, b in zip(fr[:-1], fr[1:]): add("roof", T(0, (a + b) / 2, 0))
    return out + extra(L)


def extra(L):
    out = []; add = lambda p, *m: out.append((p, mul(m))); zs = Z0 - .01
    # tower on the station side of the left yard
    if L >= 3:
        x, y = {3: (-1.56, -1.02), 4: (-1.80, -1.28), 5: (-1.80, -1.62)}[L]; m = {3: 1, 4: 3, 5: 5}[L]; s = {3: .88, 4: .95, 5: 1.0}[L]; b = T(x, y, zs) @ Sc(s)
        add("tfoot", b)
        for i in range(m): add("storey", b, T(0, 0, .29 + SH * i), Rz(45 * i))
        add("cab", b, T(0, 0, .29 + SH * m))
    return out


def empties(L):
    e = {}
    for i, (s, y, _) in enumerate(arms(L)): e["Weld" if i == 0 else "Weld.%03d" % i] = tuple(arm_m(L, s, y) @ Vector(TIPS[ARM[L]]))
    return e
