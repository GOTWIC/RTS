"""Shared shapes of the special bases (support, capital): storeys with windows and armour, open lit bays, dishes, radomes, phased arrays, masts.
Compass angles are clockwise from +Y as in station_ring.py.  1 unit = 2.5 game units."""
from structkit_a import *
import station_ring as R
from station_ring import ang, circle, at, arc, dashed, line, TOP, ZB, ZF, TH, RR, place

C15 = math.cos(math.radians(15))


def wallf(x, y, z, n, lean=0.0):
    """Frame on an upright wall with outward normal n: X to the right for somebody who looks at the wall, Y up, Z outwards."""
    return frame((x, y, z), (-n[1], n[0], 0), (n[0], n[1], lean))


def storey(k, pts, back, z0, h, top=.97, rows=3, kinds="pwpw", mat="paint2", roof="paint", over=.06, target=.30, lit=.75, roof_team=False, cut=1.4):
    """Part of a storey.  pts: outer corners, clockwise seen from above (compass order); back: inner corners in the same order.
    kinds per facet: p armour plate, t the same in team colour, w windows, v big louvres, - bare."""
    c = Vector((sum(p[0] for p in pts + back) / len(pts + back), sum(p[1] for p in pts + back) / len(pts + back)))
    up = [(p[0] * top, p[1] * top) for p in pts]; q = ccw(pts + back[::-1]); qt = ccw(up + back[::-1])
    if len(q) == len(qt): k.loft([[(x, y, z0) for x, y in q], [(x, y, z0 + h - .10) for x, y in qt]], mat)
    k.plate(inset(qt, -over), z0 + h - .13, z0 + h, .030, .025, mat="paint2")
    for i in range(len(pts) - 1):
        kd = kinds[i % len(kinds)]
        a0, a1, b0, b1 = Vector((*pts[i], z0)), Vector((*pts[i + 1], z0)), Vector((*up[i], z0 + h - .12)), Vector((*up[i + 1], z0 + h - .12))
        p0, p1 = (a0 + a1) / 2, (b0 + b1) / 2; u = p1 - p0; L = u.length; tn = (a0 - a1).normalized(); w = ((a0 - a1).length + (b0 - b1).length) / 2; nr = tn.cross(u)
        with k.at(frame(p0, tn, nr)):                      # X along the wall, Y up the wall
            m = max(1, round(w / cut)); s = w / m
            for j in range(m):
                x = (j + .5) * s - w / 2
                e = kd if kd not in "pt" or m == 1 else (kd if (j + i) % 2 == 0 else "w")
                with k.at(T(x, L / 2, 0)):
                    if e in "pt":
                        k.plate(rrect(s * .90, L * .82, min(s, L) * .10), -.02, .05, .016, mat="team" if e == "t" else "paint", side="paint2")
                        with k.at(T(0, -L * .10, .05)):
                            if (i + j) % 3 == 0: P.vent(k, s * .42, L * .34, .025, lv=1)
                            else: P.hatch(k, min(s, L) * .42, min(s, L) * .46, .018, "team" if e == "t" else "paint")
                        for d in (-1, 1):
                            for f in (-1, 1):
                                with k.at(T(d * s * .38, f * L * .33, .05)): k.cyl(.013, .008, 6, "steel", lv=1)
                    elif e == "v":
                        k.plate(rrect(s * .92, L * .84, .04), -.02, .03, .012, mat="paint2")
                        with k.at(T(0, 0, .03)): P.vent(k, s * .80, L * .68, .040, lv=1)
                    elif e == "w":
                        k.plate(rrect(s * .94, L * .88, .03), -.02, .022, .010, mat="paint", lv=1)
                        for g in range(rows):
                            with k.at(T(0, L * ((g + 1) / (rows + 1) - .5), .023)): P.windows(k, max(3, int(s * .82 / .060)), .038, .034, .022, lit)
                if j and e != "-":
                    with k.at(T(x - s / 2, L / 2, 0)): k.box(.045, L * .92, .045, .012, mat="paint2", lv=1)
    for p, t in zip(pts, up):                              # corner posts
        beam(k, (*p, z0), (*t, z0 + h - .10), .085, .085, "paint2", up=(p[0], p[1], 0))
    deck(k, inset(qt, .06), z0 + h - .004, target, "team" if roof_team else roof, "paint2", 0 if roof_team else .25, th=(.022, .034, .046), detail=.8)


def bay(k, w, y0, y1, h, z=TOP, roof_team=True, arms=True, craft=True):
    """Open service hangar, mouth towards +Y: lit inside, tool racks, two robot arms, a small craft in it.  w = half width inside."""
    t = .22
    for s in (-1, 1):
        k.hull([(s * x, y, q) for x, y, q in ((w, y0, z), (w + t, y0, z), (w, y1, z), (w + t, y1, z), (w, y0, z + h), (w + t, y0, z + h), (w, y1 - .22, z + h), (w + t, y1 - .22, z + h))], "paint2")
        with k.at(wallf(s * w, (y0 + y1) / 2, z, (-s, 0))):                                         # inside: light strips, lockers, pipes
            L = y1 - y0 - .3
            for q in (.90, .48):
                with k.at(T(0, h * q, 0)): k.box(L, .045, .018, .004, mat="glow" if q > .6 else "warm")
            for i in range(int(L / .42)):
                with k.at(T(-L / 2 + .21 + i * .42, h * .22, 0)): k.box(.36, h * .36, .05, .010, mat=("paint", "team", "paint2")[i % 3], lv=1); P.vent(k, .2, .10, .07, lv=1)
            k.pipe([(-L / 2, h * .66, .03), (L / 2, h * .66, .03)], .020, (10, 4), "copper", lv=1, collars=True); k.pipe([(-L / 2, h * .73, .03), (L / 2, h * .73, .03)], .014, (8, 4), "steel", lv=1)
        with k.at(wallf(s * (w + t), (y0 + y1) / 2, z + h * .5, (s, 0))): k.plate(rrect(y1 - y0 - .3, h * .7, .08), -.02, .035, .014, mat="paint", side="paint2"); P.vent(k, .5, h * .3, .06, lv=1)
    with k.at(wallf(0, y0, z, (0, 1))):                                                               # back wall
        k.plate([(-w, 0), (w, 0), (w, h), (-w, h)], -.10, .02, 0, mat="paint2")
        for q in (.62, .80):
            with k.at(T(0, h * q, .02)): P.windows(k, int(1.6 * w / .062), .040, .036, .022, .9)
        for s in (-1, 0, 1):
            with k.at(T(s * w * .62, h * .26, .02)): k.plate(rrect(w * .50, h * .44, .05), 0, .035, .010, mat="team" if s == 0 else "paint", side="paint2", lv=1); P.hatch(k, w * .26, h * .28, .05, "paint")
    k.plate([(-w - t, y0 - .1), (w + t, y0 - .1), (w + t, y1 - .30), (w * .8, y1 - .02), (-w * .8, y1 - .02), (-w - t, y1 - .30)], z + h - .02, z + h + .13, .035, .035, mat="paint2")
    deck(k, inset(ccw([(-w - t, y0 - .1), (w + t, y0 - .1), (w + t, y1 - .30), (w * .8, y1 - .02), (-w * .8, y1 - .02), (-w - t, y1 - .30)]), .06), z + h + .126, .30, "team" if roof_team else "paint", "paint2", 0, th=(.022, .034, .046), detail=.8)
    with k.at(T(0, y1 - .06, z + h - .02), Rx(180)): k.box(1.4 * w, .05, .02, .004, mat="light")
    with k.at(wallf(0, y1 - .02, z + h + .05, (0, 1))): P.hazard(k, 1.5 * w, .085)
    if arms:
        for s in (-1, 1):
            with k.at(T(s * w * .72, y0 + .55, z), Rz(-s * 60)): R.arm(k, .42, .40, Vector((0, .50, .42)))
    if craft:
        with k.at(T(0, y0 + (y1 - y0) * .52, z + .05)): pod(k)


def pod(k, s=1.0):
    """Small repair craft."""
    with k.at(Sc(s)):
        k.loft([[(x * w, y, .10 + zz * h) for x, zz in ((-.5, 0), (.5, 0), (.62, .4), (.42, 1), (-.42, 1), (-.62, .4))] for y, w, h in ((-.38, .30, .20), (-.26, .42, .30), (.12, .40, .30), (.40, .20, .14))], "paint")
        k.loft([[(x * w, y, .27 + zz * h) for x, zz in ((-.5, 0), (.5, 0), (.36, 1), (-.36, 1))] for y, w, h in ((.02, .28, .10), (.16, .26, .11), (.33, .14, .02))], "glass")
        for q in (-1, 1):
            k.hull([(q * x, y, z) for x, y in ((.20, -.24), (.52, -.30), (.52, -.12), (.20, .10)) for z in (.18, .23)], "team")
            with k.at(T(q * .50, -.10, .20), Rx(90)): k.lathe([(.055, -.12), (.07, .0), (.07, .16), (.045, .22)], (18, 8), ["dark", "paint2", "paint2", "glow"])
            k.pipe([(q * .22, -.1, .12), (q * .26, -.1, .0)], .016, (8, 3), "steel"); k.pipe([(q * .10, .25, .12), (q * .10, .27, .0)], .014, (8, 3), "steel")


def big_dish(k, r, f=None, tilt=42, rim="team", mount=True):
    """Parabolic antenna on a turntable with yoke; origin on the roof, looks to +Y and up."""
    f = f or r * .62; n = (72, 28); st = 9 if k.hi else 4; zc = r * .74
    if mount:
        k.lathe([(r * .40, 0), (r * .40, .10), (r * .34, .13), (r * .30, .13), (r * .28, .30), (r * .20, .34)], (56, 20), ["paint2", "steel", "dark", "paint2", "steel"]); P.bolt_ring(k, r * .365, 24, .014, z=.13)
        for s in (-1, 1):
            k.hull([(s * x, y, z) for x in (r * .21, r * .29) for y, z in ((-r * .20, .28), (r * .20, .28), (-r * .09, zc + r * .06), (r * .09, zc + r * .06))], "paint2")
            k.hull([(s * x, y, z) for x in (r * .29, r * .31) for y, z in ((-r * .14, .36), (r * .14, .36), (-r * .05, zc - r * .12), (r * .05, zc - r * .12))], "team", lv=1)
            with k.at(T(s * r * .20, 0, zc), Ry(90 * s)): k.lathe([(r * .11, -.02), (r * .11, r * .13), (r * .08, r * .15)], (28, 10), ["steel", "paint2", "yellow"]); P.bolt_ring(k, r * .09, 8, .012, z=r * .14)
        strut(k, (0, -r * .26, .30), (0, -r * .20, zc - r * .10), .05)
    with k.at(T(0, 0, zc if mount else 0), Rx(-tilt), T(0, 0, r * .10)):
        g = lambda q: q * q / (4 * f)
        prof = [(r * i / st, g(r * i / st)) for i in range(1, st + 1)]
        k.lathe([(.001, -.09)] + [(x, z - .06) for x, z in prof] + [(r + .03, g(r) - .03), (r + .03, g(r) + .015)] + [(x, z) for x, z in prof[::-1]] + [(.001, 0)], n, ["paint2"] * (st + 1) + [rim, rim] + ["paint"] * (st + 1))
        for i in range(24 if k.hi else 0):                 # joints and rings of the reflector
            a = 15 * i; k.pipe([(*ang(r * (.16 + .84 * j / 7), a), g(r * (.16 + .84 * j / 7)) + .003) for j in range(8)], .006, (4, 3), "dark", lv=1, bend=.001)
        for q in (.35, .62, .84):
            k.lathe([(r * q + .012, g(r * q) + .000), (r * q + .008, g(r * q) + .012), (r * q - .008, g(r * q) + .010), (r * q - .012, g(r * q) - .002)], n, "steel" if q != .84 else rim, 1, closed=True)
        if rim: k.lathe([(r * .985, g(r * .985) - .02), (r * .985, g(r * .985) + .012), (r * .86, g(r * .86) + .010), (r * .86, g(r * .86) - .02)], n, rim, 0, closed=True)
        for i in range(12):                                # ribs on the back
            a = 30 * i; c, s = math.sin(math.radians(a)), math.cos(math.radians(a)); u = Vector((s, -c, 0)) * .014
            q = [Vector((c * x, s * x, z)) for x, z in ((r * .16, -.10), (r * .16, -r * .22), (r * .55, g(r * .55) - r * .12), (r * .97, g(r * .97) - .05), (r * .55, g(r * .55) - .05))]; k.hull([p + d for p in q for d in (u, -u)], "paint2", lv=0 if i % 2 == 0 else 1)
        k.lathe([(r * .26, -r * .20), (r * .26, -.06), (r * .10, -.04)], (32, 12), ["paint2", "steel", "dark"])
        k.lathe([(r * .12, .0), (r * .10, .05), (r * .05, .07)], (24, 10), ["steel", "paint2", "dark"])
        top = f * .98                                      # feed horn on three legs
        for a in (0, 120, 240): k.pipe([(*ang(r * .80, a), g(r * .80)), (*ang(.05, a), top)], .020, (10, 4), "paint")
        with k.at(T(0, 0, top - .10)): k.lathe([(.05, -.10), (.11, .0), (.11, .16), (.07, .22)], (24, 10), ["glow", "paint2", "team", "steel"]); k.lathe([(.118, .04), (.13, .05), (.13, .09), (.118, .10)], 24, "yellow", 1, closed=True)
        with k.at(T(0, 0, top + .12)): P.lamp(k, .03, "red")


def radome(k, r, h=.5, team=(2,), mat="white"):
    """Panelled dome on a drum with a gallery."""
    zc = h + r * .62; n = (64, 22)
    k.lathe([(r * .86, 0), (r * .86, h * .3), (r * .78, h * .36), (r * .78, h + r * .06)], n, ["paint2", "steel", "paint2"])
    wrap(k, r * .78, r * .78, h * .40, h * .98, 10, ("paint", "paint2", "team"), .022, .014, nu=3, lv=1)
    st = 14 if k.hi else 6; a0 = -.66
    k.lathe([(r * math.cos(a0 + (math.pi / 2 - a0) * j / st) + (.001 if j == st else 0), zc + r * math.sin(a0 + (math.pi / 2 - a0) * j / st)) for j in range(st + 1)], n, mat)
    S = lambda u, v: (Vector((r * math.cos(v) * math.cos(u), r * math.cos(v) * math.sin(u), zc + r * math.sin(v))), Vector((math.cos(v) * math.cos(u), math.cos(v) * math.sin(u), math.sin(v))))
    if k.hi:
        for j, (v0, v1, m) in enumerate(((-.60, -.24, 14), (-.23, .12, 14), (.13, .46, 12), (.47, .80, 10), (.81, 1.12, 7), (1.13, 1.42, 5))):
            for i in range(m): g = .007 / r / max(.3, math.cos(v0)); u0 = 2 * math.pi * (i + .5 * (j % 2)) / m; k.skin(S, u0 + g, u0 + 2 * math.pi / m - g, v0 + .006, v1 - .006, .012, c=.005, nu=3, nv=3, mat="team" if j in team else mat, lv=1)
    gallery(k, r * .80, r * 1.10, h * .98, brackets=8, n=(56, 18))
    with k.at(T(0, 0, zc + r)): k.cyl(.05, .05, (16, 6), "steel"); P.mast(k, .35, .012, 1, lv=1)
    ladder(k, (*ang(r * 1.12, 160), .02), (*ang(r * 1.12, 160), h * 1.1), .07, (*ang(1, 160), 0))


def phased(k, w, h):
    """Flat array antenna on legs, looks to +Y and slightly up; origin on the deck below its middle."""
    with k.at(T(0, .10, .22 + h * .48), Rx(-72)):          # local Z = view direction
        k.plate(rrect(w, h, .16), -.12, .0, .02, .04, mat="paint2"); k.plate(rrect(w * .94, h * .94, .14), -.01, .03, .012, mat="team", side="paint2"); k.plate(rrect(w * .82, h * .82, .10), .0, .045, .006, mat="dark")
        if k.hi:
            nx, ny = int(w * .78 / .062), int(h * .78 / .062)
            for i in range(nx):
                for j in range(ny):
                    if (i in (0, nx - 1)) and (j in (0, ny - 1)): continue
                    with k.at(T((i - (nx - 1) / 2) * .062, (j - (ny - 1) / 2) * .062, .045)): k.box(.046, .046, .012, .004, mat="steel" if (i * 7 + j * 3) % 11 else "glow", lv=1)
        for s in (-1, 1):
            with k.at(T(s * w * .30, 0, -.12), Rx(180)): k.box(.10, h * .8, .07, .012, mat="paint2"); P.vent(k, .07, .3, .09, lv=1)
    for s in (-1, 1):
        beam(k, (s * w * .30, -.42, 0), (s * w * .30, -.02, .30 + h * .5), .06, .07); beam(k, (s * w * .30, .16, 0), (s * w * .30, .14, .28), .06, .07); k.pipe([(s * w * .3, -.40, .05), (-s * w * .3, -.1, .24 + h * .4)], .012, (8, 3), "steel", lv=1)
    k.box(w * .7, .34, .08, .015, mat="paint2")


def lattice(k, h, w=.30, dishes=((.40, .55, 20), (.30, .74, 140), (.34, .90, 260))):
    """Antenna mast: lattice girder with platforms, dishes, dipoles and whips."""
    k.plate(rrect(w * 3, w * 3, .12), 0, .08, .015, mat="paint2")
    for a in (45, 135, 225, 315): strut(k, (*ang(w * 1.7, a), .06), (*ang(w * .7, a), h * .16), .03)
    truss(k, (0, 0, .06), (0, 0, h), w, .020, n=max(6, int(h / w)), mat="yellow", core=None)
    ladder(k, (0, .03, .1), (0, .03, h), .08, (0, 1, 0)); k.pipe([(.06, 0, .05), (.06, 0, h * .97)], .014, (8, 3), "copper", lv=1); k.pipe([(-.05, .02, .05), (-.05, .02, h * .97)], .010, (8, 3), "dark", lv=1)
    for r, t, a in dishes:
        z = h * t; gallery(k, w * .55, w * 1.25, z - .22, brackets=4, n=(28, 10), rail=False)
        with k.at(T(0, 0, z), Rz(-a)):
            k.pipe([(0, w * .45, 0), (0, w * .45 + .16, 0)], .035, (12, 5), "steel")
            with k.at(T(0, w * .45 + .14, 0), Rx(-78)):
                k.lathe([(.05, -.05), (r * .6, .0), (r, r * .34), (r, r * .38), (r * .6, .05), (.04, .02)], (40, 16), ["paint2", "paint2", "team", "paint", "paint"]); k.pipe([(0, 0, .0), (0, 0, r * .72)], .012, (8, 3), "steel"); k.cyl(.03, .05, (10, 5), "dark", lv=1)
    for i, a in enumerate((60, 180, 300)):
        x, y = ang(w * .7, a); k.pipe([(x, y, h - .05), (x, y, h + .55 + .15 * i)], .009, (6, 3), "steel")
        for q in range(4): k.pipe([(x - .10, y, h + .12 + q * .11), (x + .10, y, h + .12 + q * .11)], .006, (5, 3), "steel", lv=1)
    k.plate(rrect(w * 1.5, w * 1.5, .06), h - .03, h + .02, .01, mat="paint2"); k.pipe([(0, 0, h), (0, 0, h + .95)], .013, (8, 4), "steel")
    with k.at(T(0, 0, h + .95)): P.lamp(k, .035, "red")
