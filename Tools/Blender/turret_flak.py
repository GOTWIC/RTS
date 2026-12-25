"""Flak turret: squat and wide, four short automatic guns, ammunition drums on both flanks, tracking dish."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from turretkit import *

NAME = "Turret_Flak"; LEN = 5.6; FINE = 0.07; HEAD = PIVOT; ORIGIN = (0, 0, 0); AO_DIST = .7; BOTTOM = .3


def build(k):
    base(k)
    with k.at(T(*PIVOT)):
        k.group("head_body")
        turntable(k)
        b = sym([(0, .66), (.62, .66), (.92, .28), (.92, -.62), (.66, -1.0), (0, -1.0)])
        t = sym([(0, .36), (.50, .36), (.74, .10), (.74, -.56), (.54, -.84), (0, -.84)])
        k.loft([[(x, y, .14) for x, y in b], [(x, y, .30) for x, y in b], [(x, y, .74) for x, y in t]], "paint2")
        deck(k, inset(t, .02), .735, .22, "paint", "paint2", .1, detail=.6, th=(.03, .045))
        k.plate(sym([(0, .26), (.20, .26), (.20, -.76), (0, -.76)]), .74, .81, .014, mat="team", side="paint2")
        with k.at(T(0, -.02, .81)): P.vent(k, .24, .30, .04)
        # crew cabin on the left, sight on the right
        with k.at(T(-.46, -.18, .76)):
            zt = tower(k, rrect(.40, .52, .09), 0, .30, .86, .06, .02, win=.045)
            with k.at(T(0, 0, zt)): P.hatch(k, .20, .22, .02)
        with k.at(T(.46, -.10, .76)):
            k.box(.30, .40, .22, .03, .02, mat="paint")
            for x in (-.07, .07):
                with k.at(T(x, .20, .12), Rx(-90)): k.cyl(.055, .05, (24, 10), "dark"); k.cyl(.043, .054, 24, "black", lv=1)
            with k.at(T(0, -.02, .22)): P.vent(k, .18, .16, .025, lv=1)
        k.group("head_side")

        def side(sd):
            k.hull([(.93, .20, .28), (.93, -.58, .28), (.76, .06, .70), (.76, -.52, .70), (.975, .16, .28), (.975, -.54, .28), (.80, .04, .68), (.80, -.50, .68)], "paint")
            k.hull([(.66, .66, .30), (.92, .32, .30), (.52, .40, .68), (.74, .16, .68), (.71, .71, .30), (.98, .36, .30), (.56, .45, .68), (.79, .20, .68)], "paint")
            # drum: axis across, feed chute to the breech
            with k.at(T(1.05, -.16, .54), Ry(90)):
                k.lathe([(.40, 0), (.46, .03), (.46, .13), (.42, .15), (.42, .25), (.46, .27), (.46, .37), (.40, .40), (.16, .40), (.14, .45)], (64, 32),
                        ["dark", "paint2", "dark", "dark", "dark", "paint2", "paint2", "team", "steel", "steel"])
                for i in range(16):
                    with k.at(Rz(i * 22.5), T(.42, 0, .14)): k.box(.05, .055, .12, .008, mat="copper" if i % 2 else "steel", lv=1)
                for i in range(8):
                    with k.at(Rz(i * 45), T(.29, 0, .40)): k.box(.16, .05, .025, .006, mat="paint2", lv=1)
                P.bolt_ring(k, .20, 8, .016, z=.40)
            for i in range(7):                                                      # feed belt
                a = math.radians(100 - i * 13)
                with k.at(T(1.25, -.16 + .50 * math.cos(a), .54 + .50 * math.sin(a)), Rx(math.degrees(a) - 90)): k.box(.17, .10, .06, .012, mat="copper" if i % 2 else "steel", lv=0 if i % 2 else 1)
            k.hull([(1.14, -.10, .95), (1.36, -.10, .95), (1.14, .30, .80), (1.36, .30, .80), (1.14, -.08, 1.12), (1.36, -.08, 1.12), (1.14, .34, 1.00), (1.36, .30, 1.00)], "paint2")
            k.hull([(1.16, -.02, .86), (1.16, .30, .82), (1.16, -.02, 1.06), (1.16, .30, .99), (.56, .10, .66), (.56, .38, .62), (.56, .10, .88), (.56, .38, .84)], "dark")
            with k.at(frame((.86, .19, .985), (.60, 0, .19), (-.19, 0, .60))): k.box(.44, .22, .035, .010, mat="team", side="paint2")
            for i in range(9):
                with k.at(Rz(0), T(1.05, -.16, .54), Rx(i * 40), T(0, .24, 0), Ry(-90)): k.box(.05, .26, .02, .005, mat="paint2", lv=1)
            k.hull([(.88, -.34, .16), (.88, .02, .16), (1.40, -.30, .12), (1.40, -.02, .12), (1.40, -.30, .20), (1.40, -.02, .20), (.88, -.34, .30), (.88, .02, .30)], "dark")
        k.both(side)

        # rear: engine deck with dish
        k.group("head_rear")
        k.plate(sym([(0, -.86), (.60, -.86), (.52, -1.30), (0, -1.34)]), .10, .52, .05, .04, mat="paint2")
        with k.at(T(0, -1.09, .52)): P.greebles(k, 1.0, .34, .10, .016, lo_min=.004)
        with k.at(frame((0, -1.33, .30), (1, 0, 0), (0, -1, 0))): P.vent(k, .70, .22, .03, lv=1)
        with k.at(T(0, -.98, .52)):
            k.lathe([(.12, 0), (.10, .10), (.07, .14), (.07, .56)], (28, 12), ["paint2", "paint2", "steel", "steel"])
            with k.at(T(0, 0, .52)): k.box(.30, .16, .14, .02, .02, mat="paint2")
            with k.at(T(0, .06, .64), Rx(-62)):
                k.lathe([(.10, 0), (.34, .06), (.52, .18), (.505, .20), (.33, .09), (.05, .035)], (64, 28), ["paint2", "paint2", "paint2", "paint", "paint", "dark"])
                for a in (90, 210, 330):
                    with k.at(Rz(a)): k.pipe([(.40, 0, .12), (.03, 0, .40)], .012, (8, 4), "steel")
                with k.at(T(0, 0, .34)): k.cyl(.045, .10, (18, 8), "dark", c=.01)
                for i in range(12):
                    with k.at(Rz(i * 30), T(.30, 0, .072), Ry(-14)): k.box(.36, .010, .008, .002, mat="dark", lv=1)
        for s in (-1, 1):
            with k.at(T(s * .44, -.74, .77)): P.mast(k, .5 if s > 0 else .34, .012, 1)

        # guns
        k.group("head_guns")
        with k.at(T(0, .36, .50), Rx(9)):
            k.hull([(sx * .56, y, z) for sx in (-1, 1) for y, z in ((-.20, -.22), (.16, -.20), (.26, .0), (.16, .20), (-.20, .24))], "dark")
            k.plate(sym([(0, -.16), (.50, -.16), (.50, .10), (0, .10)]), .21, .27, .014, mat="team", side="paint2")
            for x in (-.42, -.17, .17, .42):
                up = .06 if abs(x) < .3 else -.05
                with k.at(T(x, .20, up), Rx(-90)):
                    k.lathe([(.105, -.05), (.105, .16), (.075, .20), (.075, .86), (.050, .90), (.045, 1.42)], (32, 14), ["paint2", "dark", "dark", "dark", "steel", "steel"])
                    for j in range(11):                                              # recoil spring
                        with k.at(T(0, 0, .24 + j * .052)): k.lathe([(.074, -.018), (.090, 0), (.074, .018)], 28, "copper" if x * x < .1 else "steel", lv=1)
                    k.lathe([(.05, 1.36), (.062, 1.38), (.088, 1.66), (.074, 1.66), (.040, 1.44)], (32, 14), ["dark", "dark", "steel", "black", "black"])
                    for j in range(6):
                        with k.at(Rz(j * 60), T(.072, 0, 1.52), Ry(86)): k.box(.13, .022, .008, .002, mat="black", lv=1)
                    with k.at(T(0, 0, .93)): k.lathe([(.05, 0), (.066, .01), (.066, .05), (.05, .06)], 28, "paint2", lv=1, closed=True)
            for x in (-.295, .295):
                with k.at(T(x, .62, 0)): k.box(.34, .07, .08, .012, .01, mat="paint2")
        for s in (-1, 1): strut(k, (s * .28, .62, .20), (s * .28, .92, .42), .05)


EMPTIES = {"Muzzle_%d" % i: (x, 2.25, PIVOT[2] + .80) for i, x in enumerate((-.42, .42, -.17, .17))}
