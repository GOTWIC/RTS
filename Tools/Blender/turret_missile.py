"""Missile turret: two big raised launch boxes with open cells left and right of a command mast."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from turretkit import *

NAME = "Turret_Missile"; LEN = 5.8; FINE = 0.07; HEAD = PIVOT; ORIGIN = (0, 0, 0); AO_DIST = .7; BOTTOM = .3
TILT = 20


def box_launcher(k, sd):
    """Launch box around its own origin, cells facing +Y: 3 wide, 2 high."""
    W, L, H = 1.02, 2.10, .76; c = .30; r = .125
    # frame: rear block, front face with square cells, four corner beams
    k.plate([(-W / 2, -L / 2), (W / 2, -L / 2), (W / 2, L / 2 - .24), (-W / 2, L / 2 - .24)], -H / 2 + .04, H / 2 - .04, .05, .05, mat="paint2")
    zs, xs = (-.17, .17), (-.31, 0, .31)
    # front frame with real openings: bars between the cells
    y0, y1 = L / 2 - .26, L / 2
    for x in (-W / 2 + .045, -.155, .155, W / 2 - .045):
        with k.at(T(x, (y0 + y1) / 2, -H / 2 + .02)): k.box(.09 if abs(x) > .3 else .055, y1 - y0, H - .04, .012, .012, mat="paint2")
    for z in (-H / 2 + .02, -.028, H / 2 - .085):
        with k.at(T(0, (y0 + y1) / 2 + .004, z)): k.box(W, y1 - y0 + .008, .065, .012, .012, mat="paint2")
    for x in xs:
        for z in zs:
            with k.at(T(x, y0 - .02, z), Rx(-90)):
                k.lathe([(r * 1.10, -.02), (r * 1.10, .16), (r * 1.02, .16), (r * 1.0, .03)], (32, 12), ["dark", "steel", "black", "black"], lv=1)
                k.lathe([(r * .72, .0), (r * .72, .12), (r * .58, .20), (r * .30, .28), (r * .05, .31)], (32, 12), ["white", "white", "red", "red", "dark"])
                with k.at(T(0, 0, .07)): k.lathe([(r * .73, 0), (r * .75, .006), (r * .75, .024), (r * .73, .03)], 32, "dark", lv=1)
                for a in range(0, 360, 90):
                    with k.at(Rz(a + 45), T(r * .85, 0, .0)): k.box(r * .3, .010, .10, .002, mat="steel", lv=1)
    # lids folded up over the front edge and down under it
    for x in xs:
        for s in (-1, 1):
            with k.at(T(x, L / 2 - .02, s * (H / 2 - .01)), Rx(s * 34), T(0, .13, 0)):
                k.box(.27, .27, .028, .008, .008, mat="team" if s > 0 else "paint", side="paint2")
                with k.at(T(0, 0, .028)): k.box(.16, .16, .010, .003, mat="dark", lv=1)
            with k.at(T(x - .08, L / 2 - .02, s * (H / 2 - .01)), Ry(90)): k.cyl(.022, .16, 12, "steel", lv=1)
    # roof and flank armour
    top = [(-W / 2 + .03, -L / 2 + .05), (W / 2 - .03, -L / 2 + .05), (W / 2 - .03, L / 2 - .30), (-W / 2 + .03, L / 2 - .30)]
    a, b = (-1, .28), (1, .28)
    front, back = cut_poly(top, a, b)
    deck(k, front, H / 2 - .05, .30, "team", "team", 0, detail=.8)
    deck(k, back, H / 2 - .05, .34, "paint", "paint2", .2, detail=.9)
    for s in (-1, 1):
        with k.at(frame((s * (W / 2 - .01), -.14, 0), (0, 1, 0), (s, 0, 0))):
            k.plate(rrect(1.60, .54, .10), 0, .05, .016, mat="paint", side="paint2")
            k.plate(rrect(.46, .42, .08), .04, .085, .014, mat="team" if s > 0 else "paint", side="paint2")
            with k.at(T(-.52, 0, .05)): P.vent(k, .34, .28, .03, lv=1)
            with k.at(T(.55, 0, .05)): P.hatch(k, .26, .24, .02)
            P.bolts(k, [(sx * .74, sy * .20) for sx in (-1, 1) for sy in (-1, 1)], .018, .062)
        for y in (-.84, .30, .72):
            with k.at(T(s * W / 2, y, -H / 2 + .02)): k.box(.075, .085, H - .04, .014, .014, mat="paint2")
    # blast deflectors at the rear
    for x in xs:
        for z in zs:
            with k.at(T(x, -L / 2, z), Rx(90)): k.lathe([(r * 1.15, -.02), (r * 1.25, .10), (r * 1.10, .10), (r * .9, .0)], (32, 12), ["nozzle", "nozzle", "black", "black"])


def build(k):
    base(k)
    with k.at(T(*PIVOT)):
        k.group("head_body")
        turntable(k)
        # pedestal with arms to the boxes
        b = sym([(0, .56), (.36, .56), (.46, .36), (.46, -.62), (.32, -.86), (0, -.86)])
        t = sym([(0, .40), (.26, .40), (.34, .26), (.34, -.54), (.24, -.72), (0, -.72)])
        k.loft([[(x, y, .14) for x, y in b], [(x, y, .30) for x, y in b], [(x, y, 1.02) for x, y in t]], "paint2")
        deck(k, inset(t, .015), 1.015, .12, "paint", "paint2", .1, detail=.6, th=(.02, .032))
        k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((.20, .51, .34), (.15, .43, .92), (.20, .565, .36), (.15, .48, .90))], "team")
        with k.at(frame((0, .515, .66), (1, 0, 0), (0, 1, .19))): P.windows(k, 4, .045, .030, .02, .9)
        for s in (-1, 1):
            with k.at(T(s * .36, -.08, .80), Ry(90 * s)):                              # trunnions
                k.lathe([(.26, 0), (.26, .08), (.20, .11), (.20, .20)], (48, 20), ["paint2", "steel", "dark", "dark"]); P.bolt_ring(k, .23, 12, .016, z=.095)
            k.hull([(s * x, y, z) for x, y, z in ((.46, .30, .14), (.46, -.44, .14), (.86, .16, .14), (.86, -.32, .14), (.46, .26, .30), (.46, -.40, .30), (.86, .12, .24), (.86, -.28, .24))], "dark")
            strut(k, (s * .74, .42, .16), (s * .74, .60, .66), .065)
            with k.at(frame((s * .43, -.40, .60), (0, 1, 0), (s, 0, .16))): P.vent(k, .22, .30, .03, lv=1)
            k.pipe([(s * .30, -.78, .40), (s * .46, -.96, .50), (s * .62, -.98, .62)], .040, (14, 6), "copper")
            k.pipe([(s * .22, -.80, .55), (s * .44, -1.0, .66), (s * .62, -1.02, .74)], .028, (12, 6), "red" if s > 0 else "dark")
        # command mast
        k.group("head_mast")
        with k.at(T(0, -.18, 1.04)):
            k.lathe([(.17, 0), (.15, .08), (.09, .14), (.08, .42)], (32, 14), ["paint2", "paint2", "dark", "steel"])
            with k.at(T(0, 0, .30)): P.radar_bar(k, .80)
        with k.at(T(.18, .20, 1.045)): P.dome(k, .085, "black")
        with k.at(T(-.18, .18, 1.045)): P.hatch(k, .18, .18)
        with k.at(T(-.20, -.52, 1.045)): P.mast(k, .62, .013, 2)
        with k.at(T(.18, -.54, 1.045)): P.lamp(k, .03)
        k.plate(sym([(0, -.80), (.34, -.80), (.28, -1.10), (0, -1.14)]), .10, .56, .04, .03, mat="paint2")
        with k.at(T(0, -.96, .56)): P.greebles(k, .52, .24, .09, .010, lo_min=.003)
        for s, n in ((1, "head_boxR"), (-1, "head_boxL")):
            k.group(n)
            with k.at(Sc(s, 1, 1)):
                with k.at(T(1.06, -.08, .88), Rx(TILT), T(0, .14, 0)): box_launcher(k, s)


_y, _z = -.08 + 1.25 * math.cos(math.radians(TILT)), .88 + 1.25 * math.sin(math.radians(TILT))
EMPTIES = {"Muzzle_%d" % i: (s * (1.06 + x), _y + .02, PIVOT[2] + _z) for i, (s, x) in enumerate(((-1, 0), (1, 0), (-1, .31), (1, .31), (-1, -.31), (1, -.31)))}
