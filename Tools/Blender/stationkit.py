"""The station family.  One core with six spokes, at 90 deg the launch deck (bow, +Y); every tier keeps what the smaller one has:
T1 outpost: core, tower, launch deck, cargo and tank piers, two radiator wings, reactor pier.
T2 adds the inhabited ring that ties the piers together and a taller tower.
T3 adds six shield bastions, a crown ring round the tower and gate towers beside the launch deck."""
import math
from hs import *
import parts as P
from asm import *

BOTTOM_Z = -1.15
R = {1: 8.0, 2: 9.9, 3: 10.6}
RING = (7.15, 8.55)


def pt(r, a): return (r * math.cos(math.radians(a)), r * math.sin(math.radians(a)))
def ngon(r, n, ph=.5): return [pt(r, 360 * (i + ph) / n) for i in range(n)]
def facet(r0, r1, a, da, g=0.0):
    """Trapezoid between two corner radii, a +- da degrees, g = gap at the radial joints."""
    q = [pt(r0, a - da), pt(r1, a - da), pt(r1, a + da), pt(r0, a + da)]
    t = Vector(pt(1, a + 90)) * g
    return ccw([(q[0][0] + t.x, q[0][1] + t.y), (q[1][0] + t.x, q[1][1] + t.y), (q[2][0] - t.x, q[2][1] - t.y), (q[3][0] - t.x, q[3][1] - t.y)])


def drum(k, r, z0, h, n, top=1.0, rows=2, mat="paint2", roof="paint", team=(), over=.07, skip=(), plates=True, lit=.75):
    """Storey with n facets: armour plate or window rows on each, overhanging roof frame."""
    k.loft([[(x, y, z0) for x, y in ngon(r, n)], [(x, y, z0 + h - .10) for x, y in ngon(r * top, n)]], mat)
    k.plate(ngon(r * top + over, n), z0 + h - .13, z0 + h, .035, .03, mat="paint2")
    c = math.cos(math.pi / n)
    for i in range(n):
        a = 360 * i / n
        if i in skip: continue
        p0, p1 = Vector((*pt(r * c, a), z0)), Vector((*pt(r * top * c, a), z0 + h - .12))
        w = 2 * r * (1 + top) / 2 * math.sin(math.pi / n); u = p1 - p0; L = u.length
        tn = Vector((*pt(1, a + 90), 0)); nr = tn.cross(u)
        with k.at(frame((p0 + p1) / 2, tn, nr)):
            if i in team or (plates and i % 2 == 0):
                k.plate(rrect(w * .84, L * .80, min(w, L) * .12), -.02, .06, .018, mat="team" if i in team else "paint", side="paint2")
                with k.at(T(0, -L * .12, .06)):
                    if i % 4 == 0: P.vent(k, w * .42, L * .30, .025, lv=1)
                    else: P.hatch(k, min(w, L) * .42, min(w, L) * .42, .02, "team" if i in team else "paint")
                for s in (-1, 1):
                    with k.at(T(s * w * .36, L * .32, .06)): k.cyl(.016, .010, 6, "steel", lv=1)
            else:
                k.plate(rrect(w * .90, L * .86, .03), -.02, .025, .012, mat="paint", lv=1)
                for j in range(rows):
                    with k.at(T(0, L * ((j + 1) / (rows + 1) - .5) + .02, .026)): P.windows(k, max(3, int(w * .80 / .066)), .042, .036, .024, lit)
        with k.at(frame(Vector((*pt(r + .01, a + 180 / n), z0 + h * .48)), Vector((0, 0, 1)), Vector((*pt(1, a + 180 / n), 0)))):      # corner post
            k.box(h * .84, .10, .07, .02, mat="paint2")


def tiles(k, poly, z, target, team=False, mat="paint", alt=.2, angle=0.0, detail=1.0):
    deck(k, inset(ccw(poly), .035), z, target, "team" if team else mat, "paint2", 0 if team else alt, angle=angle, th=(.03, .045, .06), detail=detail)


def core(k, tier):
    k.group("core")
    # keel
    k.loft([[(x, y, z) for x, y in ngon(r, 12)] for r, z in ((1.3, BOTTOM_Z), (1.7, -1.0), (2.5, -.86), (4.1, -.12), (4.3, .02))], "paint2")
    for i in range(12):
        with k.at(Rz(30 * i)): k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((2.4, .13, -.95), (4.3, .18, -.10), (4.45, .16, .02), (2.2, .10, -.80))], "dark")
    with k.at(T(0, 0, BOTTOM_Z + .02), Rx(180)): k.lathe([(1.05, -.05), (1.05, .015), (.82, .015), (.78, -.02), (.30, -.02)], (64, 24), ["dark", "dark", "glow", "black"])
    slab(k, ngon(4.6, 12), 0, .86, core=.07)
    for i in range(12):                                    # deck: colour between the spokes
        a = 30 * i; t = i % 2 == 0; own = i % 4 == 0
        if i == 3: continue
        tiles(k, facet(2.95, 3.72, a, 14.4), .86, .36, False, "paint2", .3, a + 90, .5)
        tiles(k, facet(3.72, 4.55, a, 14.6), .86, .42, own, angle=a + 90, detail=.7)
        k.group("core_fit")
        with k.at(Rz(a)):
            if t:
                with k.at(T(3.34, 0, .90)):
                    if i % 4 == 0:
                        for s in (-1, 1):
                            with k.at(T(0, s * .37, 0)): P.fan(k, .27, .09)
                    else:
                        k.box(.52, 1.10, .16, .03, mat="paint2")
                        with k.at(T(0, 0, .16), Rz(90)): P.greebles(k, .96, .40, .12, .012, lo_min=.004)
            with k.at(T(4.30, .62, .91)): P.lamp(k, .032)
            for s in (-1, 1): k.pipe([(3.70, s * .84, .94), (2.6, s * .60, .94), (2.42, s * .56, 1.02)], .035, (12, 5), "copper" if s > 0 else "steel", collars=True)
        k.group("core")
    # lower drum with buttresses
    drum(k, 2.75, .84, 1.12, 12, .97, 4, team=(2, 4, 8, 10), skip=(3,))
    for i in range(12):
        if i in (2, 3): continue
        with k.at(Rz(30 * i + 15)):
            k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((2.70, .11, .86), (3.42, .11, .86), (3.42, .09, 1.02), (2.82, .08, 1.92), (2.66, .08, 1.92))], "paint2")
            k.hull([(x, s * .055, z) for s in (-1, 1) for x, z in ((2.90, 1.90), (3.46, 1.06), (3.40, 1.00), (2.84, 1.84))], "team" if i % 3 == 0 else "paint")
    for i in range(12): tiles(k, facet(1.75, 2.66, 30 * i, 14.5), 1.96, .30, i in (1, 5, 9), angle=30 * i + 90, detail=.5)


def tower(k, tier):
    k.group("tower")
    z = 1.95; n = 8
    drum(k, 1.72, z, 1.05, n, .93, 4, team=(2, 6)); z += 1.05
    if tier >= 2:
        drum(k, 1.42, z, 1.15, n, .95, 5, team=(0, 4), plates=False); z += 1.15
    if tier == 3:
        drum(k, 1.22, z, 1.05, n, .95, 4, team=(2, 6)); z += 1.05
    # machinery between the storeys and the bridge
    r = {1: 1.38, 2: 1.18, 3: 1.02}[tier]
    k.lathe([(r, z), (r, z + .26)], (48, 16), "dark")
    for i in range(16):
        with k.at(Rz(22.5 * i), T(r, 0, z + .13), Ry(90), Rz(90)): P.cuboid(k, .24, .20, .06, i % 6, lv=1)
    z += .24
    b = r + .34
    k.loft([[(x, y, z + q) for x, y in ngon(w, n)] for w, q in ((b * .82, -.10), (b, .10), (b, .20), (b * .95, .24))], "paint2")
    k.plate(ngon(b * .95, n), z + .22, z + .47, 0, mat="black")
    for i in range(n):
        q = b * .95 * math.cos(math.pi / n); w = 2 * b * .95 * math.sin(math.pi / n)
        with k.at(frame(Vector((*pt(q - .002, 45 * i), z + .345)), Vector((*pt(1, 45 * i + 90), 0)), Vector((*pt(1, 45 * i), 0)))):
            for v in (-.05, .05):
                with k.at(T(0, v, 0)): P.windows(k, max(3, int(w / .075)), .058, .062, .016, .9, "black")
    k.plate(ngon(b * 1.03, n), z + .46, z + .62, .05, .03, mat="paint", side="paint2"); z += .62
    for i in range(n):
        tiles(k, facet(.52, b * .98, 45 * i, 21.5), z, .22, i % 4 == 0, angle=45 * i + 90, detail=.4)
    k.lathe([(.50, z - .02), (.50, z + .16), (.42, z + .22), (.30, z + .24)], (40, 16), ["paint2", "steel", "paint2"])
    with k.at(T(0, 0, z + .22)):
        k.cyl(.17, .55, (20, 8), "paint2", c=.03); P.mast(k, 1.25 + .2 * tier, .035, 3)
        for j, a in enumerate((20, 140, 260)): strut(k, (*pt(.40, a), 0), (*pt(.15, a), .50), .030, lv=1)
    with k.at(Rz(200), T(b * .68, 0, z + .05)): P.radar_bar(k, .62)
    with k.at(Rz(75), T(b * .68, 0, z + .05)): P.dome(k, .19, "paint")
    with k.at(Rz(318), T(b * .68, 0, z + .05)): P.dish(k, .30)
    for a in (0, 90, 180, 270):
        with k.at(Rz(a + 22.5), T(b * .97, 0, z + .0)): P.lamp(k, .035)
    return z


def pier(k, L, w0=.72, w1=.60, z0=.10, z1=.72, x0=4.15):
    """Load-bearing beam of a spoke along +X, from the core to x = L."""
    p = [(x0, -w0), (L, -w1), (L, w1), (x0, w0)]
    slab(k, p, z0, z1, core=.06)
    return p


def pier_end(k, x, team=True, big=1.0):
    """Docking head: collar, soft seal and clamps."""
    s = big
    k.plate([(x - .5 * s, -.95 * s), (x + .25 * s, -.95 * s), (x + .55 * s, -.60 * s), (x + .55 * s, .60 * s), (x + .25 * s, .95 * s), (x - .5 * s, .95 * s)], -.12, .92, .09, .09, mat="paint2")
    tiles(k, [(x - .44 * s, -.88 * s), (x + .22 * s, -.88 * s), (x + .48 * s, -.57 * s), (x + .48 * s, .57 * s), (x + .22 * s, .88 * s), (x - .44 * s, .88 * s)], .92, .34, team, detail=.8)
    with k.at(T(x + .54 * s, 0, .40), Ry(90)):
        k.lathe([(.36, -.02), (.36, .10), (.31, .13), (.30, .24), (.34, .26), (.34, .32), (.24, .32), (.22, .12)], (40, 16), ["paint2", "steel", "dark", "dark", "steel", "steel", "dark", "glow"])
        for i in range(4):
            with k.at(Rz(45 + 90 * i), T(.40, 0, .14)): k.box(.10, .16, .30, .02, mat="yellow" if i % 2 else "paint2")
    for q in (-1, 1):
        with k.at(T(x + .1 * s, q * .95 * s, .42), Rx(-90 * q)): P.vent(k, .5 * s, .34, .03, lv=1)
        with k.at(T(x + .38 * s, q * .74 * s, .96)): P.lamp(k, .040)


def cargo(k, L, ring):
    pier(k, L - .5); pier_end(k, L - .55)
    rng = k.rng; a, b = 4.75, (RING[0] - .15 if ring else L - 1.15)
    tiles(k, [(4.6, -.66), (L - 1.05, -.56), (L - 1.05, .56), (4.6, .66)], .72, .30, False, "paint2", .2, detail=.3)
    n = int((b - a) / .56)
    for i in range(n):                                     # container rows in cradles beside and on the pier
        x = a + (i + .5) * (b - a) / n
        for s in (-1, 1):
            for lvl in range(2 if (i + (s > 0)) % 3 else 1):
                m = ("team", "paint", "paint2", "paint", "dark")[(i * 2 + lvl + (s > 0)) % 5]
                with k.at(T(x, s * 1.22, .30 + lvl * .40)):
                    k.box(.46, 1.0, .36, .025, .025, mat=m, side=m)
                    for j in range(5):
                        with k.at(T(0, -.40 + j * .20, .355)): k.box(.40, .06, .018, .006, mat=m, lv=1)
                    for sy in (-1, 1):
                        with k.at(T(0, sy * .50, .18), Rx(-90 * sy)): k.box(.34, .28, .012, .004, mat="dark", lv=1)
    for s in (-1, 1):
        k.plate([(a - .05, s * .62), (b + .05, s * .60), (b + .05, s * 1.76), (a - .05, s * 1.76)], .16, .28, .02, mat="paint2")
        k.pipe([(a, s * 1.80, .30), (b, s * 1.80, .30)], .035, (12, 5), "steel")
    # travelling gantry crane
    x = (a + b) / 2 + .1
    for s in (-1, 1):
        for d in (-.30, .30): k.pipe([(x + d, s * 1.82, .30), (x + d * .55, s * 1.74, 1.42)], .045, (12, 5), "yellow")
        with k.at(T(x, s * 1.82, .26)): k.box(.80, .16, .14, .02, mat="dark")
    with k.at(T(x, 0, 1.40)):
        k.box(.34, 3.72, .16, .03, mat="yellow"); k.box(.18, 3.4, .18, .01, mat="dark", lv=1)
        with k.at(T(0, .5, .15)): k.box(.52, .50, .20, .04, mat="paint2"); P.lamp(k, .03)
        with k.at(T(0, .5, .0), Rx(180)): k.cyl(.05, .22, (12, 6), "steel")


def tanks(k, L, ring):
    pier(k, L - .5); pier_end(k, L - .55)
    a, b = 4.7, (RING[0] - .1 if ring else L - 1.15)
    tiles(k, [(4.6, -.66), (L - 1.05, -.56), (L - 1.05, .56), (4.6, .66)], .72, .30, False, "paint2", .2, detail=.3)
    n = 3; r = (b - a) / n * .46
    for i in range(n):
        x = a + (i + .5) * (b - a) / n
        for s in (-1, 1):
            with k.at(T(x, s * 1.42, .12)): P.tank(k, r, 1.55, "team" if i == 1 else "paint", 3)
            k.pipe([(x, s * .66, .50), (x, s * .50, .84), (x + .02, s * .22, .84)], .045, (12, 5), "copper", collars=True)
    for s in (-1, 1):
        with k.at(T((a + b) / 2, s * 1.42, .02)): k.box(b - a + .1, .22, .16, .03, mat="paint2"); 
        with k.at(T((a + b) / 2, s * 2.0, .02)): k.box(b - a + .1, .14, .16, .03, mat="paint2")
    P.bundle(k, [(4.5, 0, .86), (L - 1.3, 0, .86)], .045, 4, lv=0)
    for i in range(3):
        with k.at(T(a + .4 + i * (b - a - .8) / 2, 0, .76)): P.cuboid(k, .24, .50, .24, i + 1, mat="paint2")


def wingpair(k, L, ring):
    """Big heat radiators, tilted, on both sides of a lattice boom."""
    pier(k, 5.5, .60, .50)
    truss(k, (5.3, 0, .42), (L - .75, 0, .42), .50, .040)
    n = 2 if L < 9 else 3; a = 5.05; b = RING[0] - .05 if ring else L - .55
    if ring: n = 2
    for i in range(n):
        x = a + (i + .5) * (b - a) / n; w = (b - a) / n - .10
        for s in (-1, 1):
            with k.at(T(x, s * 1.62, .52), Rx(s * 13), Rz(90 * s)): radiator(k, 2.35, w, .07, fins=20)
            strut(k, (x, s * .25, .26), (x, s * 1.35, .42), .05)
    with k.at(T(L - .62, 0, .16)):
        k.box(.46, .95, .56, .07, .05, mat="paint2")
        with k.at(T(0, 0, .56)): k.box(.36, .80, .05, .02, mat="team", side="paint2"); P.hatch(k, .2, .3, .07, "team")
        with k.at(T(.235, 0, .28), Ry(90)): P.vent(k, .34, .60, .03, lv=1)
        for s in (-1, 1):
            with k.at(T(0, s * .36, .62)): P.lamp(k, .034)


def reactor(k, L, ring):
    """Aft spoke: fusion vessel in a cage of coils."""
    pier(k, L - .4, .80, .70, .02, .46); pier_end(k, L - .55, True)
    x0 = 4.75; x1 = (RING[0] - .1 if ring else L - 1.1); c = .98; l = x1 - x0
    with k.at(T(x0, 0, c), Ry(90)):
        k.lathe([(.34, 0), (.52, .08), (.60, .22), (.60, l - .22), (.52, l - .08), (.34, l)], (56, 20), ["steel", "paint2", "dark", "paint2", "steel"])
        m = 5
        for i in range(m):
            z = .30 + (l - .60) * i / (m - 1)
            with k.at(T(0, 0, z)):
                k.lathe([(.60, -.115), (.80, -.10), (.80, .10), (.60, .115)], (56, 18), ["paint2", "team" if i % 2 == 0 else "paint", "paint2"])
                P.bolt_ring(k, .72, 14, .014, z=.112)
                for q in range(6):
                    with k.at(Rz(60 * q + 30), T(.80, 0, 0), Ry(90)): k.box(.17, .26, .035, .012, mat="paint2", lv=1)
            if i < m - 1:
                with k.at(T(0, 0, z + (l - .60) / (m - 1) / 2)): k.lathe([(.605, -.045), (.63, -.035), (.63, .035), (.605, .045)], (56, 18), "glow")
    for s in (-1, 1):
        k.plate([(x0, s * .62), (x1, s * .62), (x1, s * 1.18), (x0, s * 1.18)], .10, .42, .04, mat="paint2")
        with k.at(T((x0 + x1) / 2, s * .94, .42)): P.greebles(k, l * .92, .36, .20, .014, lo_min=.004)
        k.pipe([(4.4, s * .5, .92), (4.7, s * .5, .98), (x0 + .05, s * .30, c)], .06, (14, 6), "copper", collars=True)
        k.pipe([(x0 + .2, s * 1.05, .62), (x1 - .2, s * 1.05, .62)], .05, (12, 5), "steel", collars=True)


def launch(k, tier):
    """Hangar with an open, lit mouth and the launch deck towards +Y."""
    k.group("launch"); L = R[tier] + (.35 if tier == 3 else 0); w = 1.42
    slab(k, [(-w, 4.1), (w, 4.1), (w, L - .55), (w - .5, L), (.5 - w, L), (-w, L - .55)], .02, .66, core=.06)
    for s in (-1, 1):
        for i in range(int((L - 4.6) / 1.1)):
            y = 4.72 + i * 1.1
            tiles(k, [(s * .10, y), (s * (w - .32), y), (s * (w - .32), y + 1.06), (s * .10, y + 1.06)], .66, .5, False, "paint2", .0, detail=.15)
            with k.at(T(s * (w - .20), y + .30, .67)): k.box(.10, .30, .05, .012, mat="glow")
            with k.at(T(s * (w - .20), y + .80, .67)): k.box(.12, .36, .035, .01, mat="dark", lv=1)
        k.plate([(s * (w - .10), 4.7), (s * (w + .22), 4.7), (s * (w + .22), L - 1.25), (s * (w - .10), L - .80)], .10, .96, .05, .04, mat="paint2")
        for i in range(int((L - 6.0) / .8)):
            with k.at(T(s * (w + .06), 5.15 + i * .8, .96)): k.box(.24, .70, .045, .012, mat="team", side="paint2")
        k.pipe([(s * (w + .26), 4.8, .60), (s * (w + .26), L - 1.4, .60)], .04, (12, 5), "copper", collars=True)
        k.plate([(s * .04, L - .44), (s * .86, L - .44), (s * .86, L - .10), (s * .04, L - .10)], .65, .72, .01, mat="dark")
        with k.at(T(s * .45, L - .27, .72)): P.hazard(k, .78, .24)
        with k.at(T(s * (w - .30), L - .42, .66)): P.lamp(k, .05)
    with k.at(T(0, (L + 4.6) / 2, .665)):
        k.box(.09, L - 5.2, .035, .006, mat="glow")
    # hangar: two side walls, back wall, roof; really hollow
    y0, y1, h = 2.75, 4.62, 1.02
    for s in (-1, 1):
        k.hull([(s * x, y, z) for x, y, z in ((1.18, y0, .7), (1.95, y0, .7), (1.18, y1, .7), (1.80, y1 - .1, .7), (1.18, y0, .7 + h), (1.80, y0, .7 + h), (1.18, y1 - .15, .7 + h), (1.62, y1 - .28, .7 + h))], "paint2")
        with k.at(frame((s * 1.17, (y0 + y1) / 2 + .1, .7 + h * .72), (0, 1, 0), (-s, 0, 0))): k.box(1.45, .07, .02, .004, mat="glow")
        with k.at(frame((s * 1.885, (y0 + y1) / 2 - .05, .7 + h * .5), (0, 1, 0), (s, 0, .16))): k.plate(rrect(1.40, .72, .10), -.02, .06, .018, mat="team", side="paint2")
        with k.at(frame((s * 1.94, (y0 + y1) / 2 - .05, .7 + h * .46), (0, 1, 0), (s, 0, .16))): P.vent(k, .60, .26, .03, lv=1)
    k.plate([(-1.2, y0), (1.2, y0), (1.2, y0 + .15), (-1.2, y0 + .15)], .66, .7 + h, 0, mat="dark")
    with k.at(frame((0, y0 + .155, .7 + h * .62), (-1, 0, 0), (0, 1, 0))): P.windows(k, 26, .055, .05, .03, .9)
    k.plate([(-1.2, y0 + .1), (1.2, y0 + .1), (1.2, y1 + .02), (-1.2, y1 + .02)], .66, .70, 0, mat="dark")
    k.plate([(-1.86, y0 - .05), (1.86, y0 - .05), (1.86, y1 - .38), (1.44, y1 + .06), (-1.44, y1 + .06), (-1.86, y1 - .38)], .7 + h - .06, .7 + h + .16, .05, .05, mat="paint2")
    z = .7 + h + .16
    tiles(k, [(-1.76, y0 + .03), (-.55, y0 + .03), (-.55, y1 - .02), (-1.42, y1 - .02), (-1.76, y1 - .40)], z, .36, True, detail=.6)
    tiles(k, [(1.76, y0 + .03), (.55, y0 + .03), (.55, y1 - .02), (1.42, y1 - .02), (1.76, y1 - .40)], z, .36, True, detail=.6)
    with k.at(T(0, (y0 + y1) / 2, z - .01)):
        k.box(.94, 1.56, .10, .03, mat="paint2")
        with k.at(T(0, -.30, .10)): P.fan(k, .32, .08)
        with k.at(T(0, .40, .10)): P.greebles(k, .74, .52, .10, .012, lo_min=.004)
    with k.at(frame((0, y1 + .055, .7 + h + .05), (-1, 0, 0), (0, 1, 0))):
        with k.at(T(0, 0, .0)): k.box(2.2, .12, .02, .004, mat="yellow", lv=1)
    k.group("core_fit")
    with k.at(T(-1.12, (y0 + y1) / 2 + .15, z + .063), Rz(180)): P.text(k, "%02d" % (tier * 11), .52, "white")


def arc_ring(k, r0, r1, z0, z1, n, skip, team, rows=True, name="ring", target=.42):
    """Inhabited ring in straight segments: armour sandwich with machinery groove and windows, joints as frames."""
    k.group(name); da = 180 / n
    for i in range(n):
        a = 360 * i / n
        if i in skip: continue
        rad = Vector((*pt(1, a), 0))
        slab(k, facet(r0, r1, a, da - .02), z0, z1, core=.06, rimw=lambda q, m: abs(q.dot(rad)) > .8)
        tiles(k, facet(r0 + .10, r0 + (r1 - r0) * .62, a, da, .09), z1, target, False, "paint", .25, a + 90, .8)
        tiles(k, facet(r0 + (r1 - r0) * .66, r1 - .06, a, da, .09), z1, target, team(i), "paint2", .2, a + 90, .4)
    for i in range(n):
        if i in skip and (i + 1) % n in skip: continue
        a = 360 * (i + .5) / n
        with k.at(Rz(a)):
            q0, q1 = r0 - .07, r1 + .08
            k.loft([[(x, s * .075, z) for x, z in ((q0, z0 + .05), (q0 + .10, z0 - .06), (q1 - .10, z0 - .06), (q1, z0 + .05), (q1, z1), (q1 - .14, z1 + .11), (q0 + .14, z1 + .11), (q0, z1))] for s in (1, -1)], "paint2")
            with k.at(T(q1 - .12, 0, z1 + .10)): P.lamp(k, .032)


def bastion(k, a):
    """Shield projector on the ring of T3: armoured prow with a glowing emitter between two horns."""
    with k.at(Rz(a)):
        x = RING[0]
        k.hull([(x - .35, s * y, z) for s in (-1, 1) for y, z in ((.80, .05), (.95, .35), (.80, 1.15))] + [(x + 1.7, s * y, z) for s in (-1, 1) for y, z in ((.95, .0), (1.12, .35), (.90, 1.05))] +
               [(x + 2.75, s * y, z) for s in (-1, 1) for y, z in ((.62, .12), (.70, .35), (.55, .72))], "paint2")
        sl = (-.06, 0, x + .7, 0)
        tiles(k, [(x - .30, -.76), (x + .55, -.80), (x + .55, .80), (x - .30, .76)], 1.13, .34, False, detail=.8)
        for s in (-1, 1):
            k.hull([(x + u, s * v, z) for u, v, z in ((.60, .42, 1.0), (.60, 1.0, .95), (1.70, .42, 1.0), (1.70, 1.0, .92), (.66, .46, 1.24), (.66, .90, 1.22), (1.70, .46, 1.36), (1.70, .84, 1.34), (2.95, .30, .72), (2.95, .62, .60), (3.05, .30, 1.02), (3.05, .50, 1.0))], "team")
            with k.at(T(x + 1.18, s * .67, 1.295), Ry(-6)): P.vent(k, .44, .24, .035, lv=1)
            with k.at(T(x + 2.95, s * .42, 1.03)): P.lamp(k, .045)
            with k.at(frame((x + .72, s * 1.035, .42), (1, 0, 0), (0, s, .10))):
                k.plate(rrect(1.55, .50, .10), -.08, .06, .02, mat="paint", side="paint2")
                with k.at(T(-.36, 0, .06)): P.windows(k, 9, .042, .040, .026, .85)
                with k.at(T(.44, 0, .06)): P.vent(k, .42, .28, .03, lv=1)
        # emitter
        with k.at(T(x + 1.75, 0, .98)):
            k.lathe([(.36, 0), (.36, .16), (.28, .22)], (40, 16), ["paint2", "steel", "dark"])
            for j in range(4):
                with k.at(T(0, 0, .22 + j * .13)): k.lathe([(.16, 0), (.25 - j * .025, .02), (.25 - j * .025, .07), (.16, .09), (.15, .13)], (32, 12), ["steel", "steel", "steel", "glow"])
            k.lathe([(.15, .74), (.13, .82), (.07, .88), (.001, .90)], (24, 10), ["dark", "dark", "steel"])
        for s in (-1, 1): strut(k, (x + .8, s * .22, 1.14), (x + 1.66, s * .12, 1.60), .05)
        with k.at(T(x + .15, 0, 1.17), Rz(90)): P.greebles(k, .7, .34, .12, .012, lo_min=.004)


def build(k, tier):
    k.rim_lo = .02
    k.tile_bevel = False                                   # tiles are baked: their edges are too small to need geometry
    core(k, tier); top = tower(k, tier); launch(k, tier)
    ring = tier >= 2; L = R[tier]
    for a, fn, g in ((30, cargo, "cargo"), (150, tanks, "tanks"), (210, wingpair, "wings"), (330, wingpair, "wings"), (270, reactor, "reactor")):
        k.group(g)
        with k.at(Rz(a)): fn(k, L, ring)
    if ring:
        # 24 segments of 15 degrees; the launch corridor (90) stays open
        arc_ring(k, *RING, .04, .80, 24, {5, 6, 7}, lambda i: i % 4 == 0)
        k.group("ring")
        for i, a in enumerate((0, 60, 120, 180, 240, 300)):
            if tier == 3: continue
            with k.at(Rz(a)):                              # habitat blocks on the ring
                x = (RING[0] + RING[1]) / 2 - .12
                with k.at(T(x, 0, 0)):
                    k.plate(rrect(.86, 1.40, .14), .78, 1.34, .06, mat="paint2")
                    k.plate(rrect(.70, 1.22, .12), 1.33, 1.41, .025, mat="team" if i % 2 else "paint", side="paint2")
                    with k.at(T(0, 0, 1.41)): (P.fan(k, .25, .07) if i % 2 else P.hatch(k, .40, .60, .03, "paint", lv=0))
                    for s in (-1, 1):
                        with k.at(frame((s * .432, 0, 1.08), (0, s, 0), (s, 0, 0))): P.windows(k, 17, .042, .040, .026, .8)
    if tier == 3:
        k.group("bastions")
        for a in (0, 60, 120, 180, 240, 300): bastion(k, a)
        # crown ring round the tower on struts
        arc_ring(k, 2.35, 3.05, 3.55, 3.98, 16, set(), lambda i: i % 2 == 0, name="crown", target=.30)
        for i in range(8):
            with k.at(Rz(45 * i)):
                k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((1.30, .10, 3.62), (1.30, .10, 3.88), (2.45, .08, 3.66), (2.45, .08, 3.86))], "paint2")
                strut(k, (1.62, 0, 2.98), (2.62, 0, 3.52), .055)
        # gate towers
        k.group("gate")
        for s in (-1, 1):
            with k.at(T(s * 2.32, 9.2, 0)):
                k.plate(rrect(.90, 1.9, .22), .0, 1.0, .06, .06, mat="paint2")
                k.plate(rrect(.74, 1.7, .18), .99, 1.07, .03, mat="team", side="paint2")
                with k.at(T(0, .15, 1.06)): k.plate(rrect(.52, .62, .12), 0, .60, .05, mat="paint2"); k.plate(rrect(.62, .72, .14), .58, .68, .03, mat="paint", side="paint2")
                with k.at(T(0, .15, 1.74)): P.dome(k, .16, "paint")
                with k.at(frame((-s * .265, .15, 1.45), (0, -s, 0), (-s, 0, 0))): P.windows(k, 6, .05, .07, .025, 1)
                with k.at(T(0, -.55, 1.06)): P.mast(k, .8, .03, 2)
                for q in (-1, 1):
                    with k.at(frame((q * .45, 0, .50), (0, q, 0), (q, 0, 0))):
                        k.plate(rrect(1.36, .62, .12), -.04, .05, .02, mat="paint", side="paint2")
                        for v in (-.12, .0): 
                            with k.at(T(-.25, v, .05)): P.windows(k, 9, .042, .036, .024, .8)
                        with k.at(T(.42, -.04, .05)): P.hatch(k, .30, .36, .02)
                for y in (-.6, .1, .7):
                    with k.at(T(-s * .46, y, .72), Ry(-90 * s)): P.lamp(k, .05)
            k.hull([(s * x, y, z) for x, y, z in ((1.5, 8.7, .1), (1.5, 9.6, .1), (2.0, 8.7, .1), (2.0, 9.6, .1), (1.5, 8.7, .5), (1.5, 9.6, .5), (2.0, 8.7, .6), (2.0, 9.6, .6))], "dark")
            truss(k, (s * 2.35, 8.3, .4), (s * 2.55, 6.6, .4), .36, .035)


def empties(tier):
    r = R[tier] + 1.6
    e = {"TurretSlot_%d" % i: (*pt(r, 60 * i), .3) for i in range(6)}
    e["SpawnPoint"] = (0, R[tier] + .6, .9)
    return e
