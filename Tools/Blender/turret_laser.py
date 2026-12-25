"""Laser turret: one long optical cannon in a fork, cooling discs, capacitors and two radiator wings at the back."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from turretkit import *

NAME = "Turret_Laser"; LEN = 6.2; HEAD = PIVOT; ORIGIN = (0, 0, 0); AO_DIST = .7; BOTTOM = .3
AX = .80                                              # axis of the cannon above the pivot


def build(k):
    base(k)
    with k.at(T(*PIVOT)):
        k.group("head_body")
        turntable(k)
        # saddle and fork
        k.loft([[(x, y, z) for x, y in p] for p, z in ((sym([(0, .62), (.58, .62), (.80, .30), (.80, -.72), (.52, -1.0), (0, -1.0)]), .15),
                                                       (sym([(0, .56), (.54, .56), (.74, .27), (.74, -.68), (.48, -.94), (0, -.94)]), .34))], "paint2")

        def fork(sd):
            out = [(-.92, .30), (.50, .30), (.58, .48), (.30, 1.02), (-.18, 1.14), (-.62, 1.06), (-.92, .72)]           # (y, z)
            sec = lambda x, s, d=0: [(x, y, z) for y, z in inset(ccw(out), d)]
            k.loft([sec(.50, 0, .03), sec(.53, 0), sec(.72, 0), sec(.75, 0, .03)], "paint2")
            ap = inset(ccw(out), .09)
            k.loft([[(.74, y, z) for y, z in ap], [(.80, y, z) for y, z in ap], [(.82, y, z) for y, z in inset(ap, .025)]], "team")
            with k.at(T(.80, -.10, AX), Ry(90)):                                   # trunnion
                k.lathe([(.28, 0), (.28, .05), (.25, .07), (.20, .07), (.19, .11), (.08, .12)], (48, 20), ["paint2", "paint2", "dark", "steel", "steel", "dark"])
                P.bolt_ring(k, .235, 12, .016, z=.07)
            with k.at(frame((.822, -.62, .62), (0, 1, 0), (1, 0, 0))): P.vent(k, .26, .20, .025, lv=1)
            with k.at(frame((.822, .30, .48), (0, 1, 0), (1, 0, 0))): P.hatch(k, .22, .16, .02, "team")
            with k.at(T(.63, -.18, 1.13)): k.box(.17, .46, .05, .014, mat="paint")
            strut(k, (.36, .66, .28), (.30, 1.05, AX - .20), .06)
            # radiator wings and coolant lines
            with k.at(T(.66, -.94, .50), Rz(-24), Ry(-14), T(.52, 0, 0)): radiator(k, .92, .78, .06, edge="team")
            k.pipe([(.40, -.86, .40), (.62, -.92, .46), (.80, -.98, .54)], .045, (14, 6), "copper")
            k.pipe([(.40, -.62, .92), (.66, -.70, .98), (.74, -.80, .60)], .030, (12, 6), "dark", collars=True)
        k.both(fork)
        with k.at(T(0, .42, .34)): P.greebles(k, .8, .28, .08, .014, lo_min=.004)

        # capacitor bank behind the fork
        k.group("head_caps")
        k.plate(sym([(0, -.80), (.56, -.80), (.56, -1.36), (.44, -1.48), (0, -1.48)]), .10, .38, .04, .03, mat="paint2")
        for x in (-.38, 0, .38):
            for y in (-1.02, -1.28):
                if x == 0 and y < -1.1: continue
                with k.at(T(x, y, .36)):
                    k.lathe([(.115, 0), (.125, .02), (.125, .42), (.10, .47), (.045, .49)], (32, 14), ["dark", "paint", "steel", "dark", "copper"])
                    for z in (.08, .20, .32):
                        with k.at(T(0, 0, z)): k.lathe([(.125, -.012), (.135, -.008), (.135, .008), (.125, .012)], 32, "dark", lv=1, closed=True)
                    k.pipe([(0, 0, .48), (0, 0, .56), (0 if x else .12, .24, .58)], .018, (10, 5), "copper", lv=0)
        with k.at(frame((0, -1.485, .24), (1, 0, 0), (0, -1, 0))): P.vent(k, .62, .16, .03, lv=1)
        for s in (-1, 1):
            with k.at(T(s * .50, -1.40, .38)): P.mast(k, .55 if s > 0 else .36, .012, 2)

        # cannon
        k.group("head_gun")
        with k.at(T(0, 0, AX), Rx(-86.5)):
            k.lathe([(.18, -1.02), (.30, -.96), (.40, -.84), (.40, .34), (.33, .42), (.20, .44)], (72, 32), ["steel", "paint2", "paint", "paint2", "dark", "dark"])
            for z in (-.70, -.30, .10):
                with k.at(T(0, 0, z)): k.lathe([(.40, -.035), (.425, -.028), (.425, .028), (.40, .035)], (64, 32), "paint2", closed=True)
            k.lathe([(.20, .40), (.20, 1.52)], (48, 16), "copper")
            for i in range(9):                                                    # cooling discs, growing towards the breech
                r = .39 - .010 * i
                with k.at(T(0, 0, .50 + i * .115)): k.lathe([(.19, -.030), (r - .012, -.022), (r, -.012), (r, .012), (r - .012, .022), (.19, .030)], (64, 28), "steel" if i % 4 == 1 else "dark")
            k.lathe([(.22, 1.50), (.27, 1.54), (.27, 1.70), (.225, 1.76), (.205, 2.46), (.26, 2.54)], (64, 24), ["dark", "paint", "dark", "paint2", "paint2", "dark"])
            for i in range(4):                                                    # light escaping from the resonator
                with k.at(Rz(45 + 90 * i), T(.216, 0, 2.08), Ry(90)): k.box(.46, .045, .008, .002, mat="glow", lv=1); k.box(.52, .09, .005, .002, mat="dark", lv=1)
            k.lathe([(.27, 2.50), (.345, 2.56), (.345, 2.78), (.31, 2.84), (.235, 2.84), (.21, 2.72), (.10, 2.67)], (64, 32), ["dark", "paint", "steel", "steel", "black", "glow", "glow"])
            for i in range(4):                                                    # focusing claws
                with k.at(Rz(90 * i + 45)):
                    k.hull([(.33, sy * y, z) for sy in (-1, 1) for y, z in ((.09, 2.52), (.09, 2.80))] + [(.43, sy * .075, z) for sy in (-1, 1) for z in (2.56, 2.82)] +
                           [(x, sy * .035, z) for sy in (-1, 1) for x, z in ((.30, 3.16), (.37, 3.14))], "paint2")
                    with k.at(T(.42, 0, 2.68), Ry(90)): k.box(.18, .10, .018, .005, mat="team", lv=1)
                    k.pipe([(.28, .10, 1.62), (.30, .10, 2.2), (.34, .07, 2.54)], .016, (10, 4), "copper" if i % 2 else "red", lv=1, collars=True)
            for a in (-32, 212):                                                  # cable runs along the housing
                with k.at(Rz(a)): k.pipe([(.42, 0, -.75), (.43, 0, .30), (.41, 0, .46), (.29, 0, 1.50)], .028, (12, 6), "dark", collars=True)
        # saddle on top of the housing with sight
        with k.at(T(0, 0, AX), Rx(3.5)):
            k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((.20, -.80, .34), (.20, .34, .34), (.13, -.74, .52), (.13, .20, .52), (.13, .30, .46))], "paint2")
            k.plate(rrect(.22, .78, .05), .51, .555, .012, mat="team", side="paint2")
            with k.at(T(0, -.12, .555)): P.vent(k, .13, .30, .03, lv=1)
            with k.at(T(.26, .10, .34)):
                k.box(.15, .42, .17, .025, .02, mat="paint")
                with k.at(T(0, .21, .09), Rx(-90)): k.cyl(.055, .03, (24, 10), "dark"); k.cyl(.042, .034, 24, "black", lv=1)
            with k.at(T(-.27, -.05, .33)): P.cuboid(k, .13, .40, .12, 1, mat="paint2")


EMPTIES = {"Muzzle_0": (0, 3.2, PIVOT[2] + AX + .19)}
