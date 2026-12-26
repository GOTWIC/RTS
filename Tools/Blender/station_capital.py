"""Station_Capital: shipyard for capital ships.  A trough 63 x 63/2 game units, open above, with six deep lit bays on each side, gate towers at the
exit (330 degrees), a citadel at the closed end, cranes over the slip.  The ring is a file of its own: station_capitalring.py.
Modules are written in the frame of the slip: +Y is the way out; pl() turns them into the frame of the base.  1 unit = 2.5 game units."""
from basekit import *

NAME = "Station_Capital"; AO_DIST = 1.4; TEX = 4096; SOLES = False; BOTTOM = .14; CELL_ = 26.0
SPEC = {"paint": ((.180, .190, .200), 0.0, .42, 1.0, .50), "paint2": ((.050, .054, .061), 0.0, .46, .6, .50), "team": ((.240, .240, .240), 0.0, .40, 1.0, .50), "yellow": ((.560, .330, .030), 0.0, .52, .0, .75)}
BUDGET = {1: (140000, 40000, 10500, 2500)}
W = 6.30; BL = 4.20; Y0 = -12.20; Y1 = 13.0               # half width inside, length of a bay, ends of the slip
BY = [Y0 + BL * (i + .5) for i in range(6)]
Z1 = 1.95; Z2 = 3.25                                      # first floor and roof of the side buildings


def facade(k, w, h, cells, rows=2, team="team"):
    """Wall of panels: X right, Y up from the foot, Z outwards.  p armour, t team armour, w windows, v louvres, d lit door, g machinery, h warning plate."""
    n = len(cells); s = w / n
    for i, c in enumerate(cells):
        with k.at(T((i + .5) * s - w / 2, h / 2, 0)):
            if c in "pt":
                k.plate(rrect(s * .92, h * .86, min(s, h) * .10), -.02, .055, .018, mat=team if c == "t" else "paint", side="paint2"); k.plate(rrect(s * .62, h * .50, min(s, h) * .08), .05, .080, .012, mat=team if c == "t" else "paint", side="paint2", lv=1)
                with k.at(T(0, 0, .08)):
                    if i % 2: P.vent(k, s * .36, h * .26, .025, lv=1)
                    else: P.hatch(k, min(s, h) * .34, min(s, h) * .38, .018, team if c == "t" else "paint")
                for x in (-1, 1):
                    for y in (-1, 1):
                        with k.at(T(x * s * .39, y * h * .35, .055)): k.cyl(.016, .010, 6, "steel", lv=1)
            elif c == "w":
                k.plate(rrect(s * .94, h * .90, .04), -.02, .030, .012, mat="paint")
                for g in range(rows):
                    with k.at(T(0, h * ((g + 1) / (rows + 1) - .5), .030)): P.windows(k, max(3, int(s * .84 / .070)), .046, .044, .024, .8)
                    with k.at(T(0, h * ((g + 1) / (rows + 1) - .5) - .055, .030)): k.box(s * .88, .018, .030, .004, mat="paint2", lv=1)
            elif c == "v": k.plate(rrect(s * .94, h * .88, .04), -.02, .030, .012, mat="paint2"); louvre(k, s * .82, h * .72)
            elif c == "d":
                k.plate(rrect(s * .70, h * .92, .06), -.02, .06, .018, mat="paint2"); 
                with k.at(T(0, -h * .04, .06)): k.box(s * .54, h * .74, .012, .003, mat="paint"); k.box(.018, h * .74, .018, 0, mat="black", lv=1); P.hatch(k, s * .16, h * .2, .02, team)
                with k.at(T(0, h * .39, .06)): k.box(s * .5, .045, .05, .006, mat="warm")
            elif c == "g":
                k.box(s * .94, h * .88, .02, .006, mat="dark")
                with k.at(T(0, 0, .02)): P.greebles(k, s * .88, h * .80, .11, .022, lo_min=.04)
            elif c == "h":
                k.plate(rrect(s * .92, h * .86, .05), -.02, .06, .018, mat="paint2")
                with k.at(T(0, h * .30, .06)): P.hazard(k, s * .82, h * .13)
                with k.at(T(0, -h * .30, .06)): P.hazard(k, s * .82, h * .13)
                with k.at(T(0, 0, .06)): k.box(s * .7, h * .34, .02, .006, mat="yellow", lv=1); P.vent(k, s * .5, h * .2, .04, lv=1)
        if i:
            with k.at(T(i * s - w / 2, h / 2, 0)): k.box(.075, h, .085, .014, mat="paint2")


def louvre(k, w, h):
    with k.at(T(0, 0, .03)): P.vent(k, w, h, .045, lv=1)


def block(k, w, d, z0, h, front="", back="", side="", cut=.35, roof="paint", team=False, rows=2, over=.07, target=.32, trim="paint2"):
    """Building: four walls of panels, cornice, plated roof; middle at the origin."""
    p = rrect(w, d, cut); k.plate(p, z0, z0 + h - .05, 0, mat="paint2"); k.plate(rrect(w + 2 * over, d + 2 * over, cut), z0 + h - .15, z0 + h, .035, .03, mat=trim); k.plate(rrect(w + 2 * over, d + 2 * over, cut), z0, z0 + .14, .03, .0, mat="paint2")
    for s, n, L, c in ((front, (0, 1), w, d), (back, (0, -1), w, d), (side, (1, 0), d, w), (side, (-1, 0), d, w)):
        if s:
            with k.at(wallf(n[0] * c / 2, n[1] * c / 2, z0 + .14, n)): facade(k, L - 2 * cut, h - .29, s, rows)
    for x in (-1, 1):                                      # corner armour
        for y in (-1, 1):
            m = Vector((x * (w / 2 - cut / 2), y * (d / 2 - cut / 2))); f = (x * d, y * w); n = Vector((x, y)).normalized()
            with k.at(wallf(m.x, m.y, z0 + .14, (n.x, n.y))): k.plate([(-cut * .56, .04), (cut * .56, .04), (cut * .56, h - .33), (-cut * .56, h - .33)], -.02, .045, .016, mat="paint", side="paint2")
    deck(k, inset(ccw(rrect(w + 2 * over, d + 2 * over, cut)), .08), z0 + h - .004, target, "team" if team else roof, "paint2", 0 if team else .28, th=(.022, .034, .050), detail=.8)


def crate(k, w, l, h, mat="paint"):
    k.box(w, l, h, .018, mat=mat, side="paint2")
    for x in (-1, 1): 
        with k.at(T(x * w * .46, 0, 0)): k.box(.035, l * 1.02, h * 1.02, .005, mat="paint2", lv=1)
    n = max(3, int(l / .07))
    for i in range(n):
        for x in (-1, 1):
            with k.at(T(x * w * .5, (i + .5) * l / n - l / 2, h * .12)): k.box(.018, .026, h * .76, .003, mat=mat, lv=1)
    with k.at(T(0, 0, h)): P.hatch(k, w * .5, l * .3, .014, mat)


def engine(k, r, l):
    """Main engine on a cradle, axis along Y."""
    with k.at(T(0, 0, r + .16), Rx(-90)):
        k.lathe([(r * .30, -l * .5), (r * .62, -l * .48), (r * .66, -l * .20), (r * .50, -l * .10), (r * .46, .02 * l), (r * .60, l * .12), (r * .88, l * .34), (r, l * .5), (r * .94, l * .5), (r * .55, l * .14), (.001, l * .10)], (56, 16), ["paint2", "steel", "paint", "copper", "dark", "nozzle", "nozzle", "steel", "dark", "dark"])
        for z in (-.42, -.30, .18, .28, .38, .46): q = r * (.66 if z < 0 else .62 + (z - .12) * .98); k.lathe([(q, z * l - .015), (q + .025, z * l - .01), (q + .025, z * l + .01), (q, z * l + .015)], 48, "steel", 1, closed=True)
        for i in range(8): a = 45 * i; k.pipe([(*ang(r * .64, a), -l * .42), (*ang(r * .72, a), -l * .16), (*ang(r * .52, a), .02 * l), (*ang(r * .74, a), l * .20)], .018, (8, 3), "copper" if i % 2 else "steel", lv=0 if i % 2 == 0 else 1)
    for y in (-.32, .2):
        with k.at(T(0, y * l, 0)): k.hull([(x, q, z) for q in (-.05, .05) for x, z in ((-r * .9, 0), (r * .9, 0), (r * .9, .10), (r * .55, r * .7), (-r * .55, r * .7), (-r * .9, .10))], "yellow")
    k.box(r * 1.9, l * .8, .07, .01, mat="paint2")


def shells(k, nx, nz, r, l, mat="paint"):
    """Rack with rounds or missiles, axis along Y."""
    w = nx * r * 2.3; h = nz * r * 2.4
    for x in (-1, 1):
        for y in (-.36, .36):
            with k.at(T(x * w * .52, y * l, 0)): k.box(.05, .07, h + .08, .006, mat="yellow")
    for j in range(nz):
        for y in (-.36, .36):
            with k.at(T(0, y * l, j * r * 2.4 + .02)): k.box(w, .06, .04, .005, mat="paint2", lv=1)
        for i in range(nx):
            with k.at(T((i - (nx - 1) / 2) * r * 2.3, 0, j * r * 2.4 + r + .06), Rx(-90)): k.lathe([(r * .7, -l * .5), (r, -l * .46), (r, l * .18), (r * .92, l * .20), (r * .92, l * .24), (r, l * .26), (r * .72, l * .40), (.001, l * .5)] if k.hi else [(r, -l * .5), (r, l * .26), (.001, l * .5)], (24, 7), ["steel", mat, "steel", "yellow", "steel", "team", "team"] if k.hi else mat)


# ------------------------------------------------------------------ side buildings
def side_bay(kind):
    """One bay of the side buildings.  X along the slip, +Y into the slip, y = 0 the line of the wall."""
    def fn(k):
        h = BL / 2; b = 1.82; yb = -3.05; ye = -4.90; c = 1.80
        slab(k, [(-h, ye), (h, ye), (h, 0), (-h, 0)], ZB, ZF, core=.10, win=False, rimw=lambda n, m: n.y < -.5)
        with k.at(wallf(0, ye + .09, ZB + .56, (0, -1))): P.windows(k, 40, .046, .044, .040, .7)
        # floor of the bay
        deck(k, [(-b, yb), (b, yb), (b, -.05), (-b, -.05)], ZF, .30, "paint2", "paint", .10, th=TH, detail=.6)
        for s in (-1, 1): line(k, s * (b - .20), yb + .3, s * (b - .20), -.08, .045, "yellow")
        # piers beside the opening and what is behind them
        for s in (-1, 1):
            k.plate([(s * b, yb), (s * h, yb), (s * h, -.02), (s * b, -.02)][::s], ZF, Z1 - .05, .0, mat="paint2")
            with k.at(wallf(s * b, yb / 2, TOP, (-s, 0))):   # inside walls: lamps, pipes, lockers
                L = -yb - .2
                with k.at(T(0, 1.52, 0)): k.box(L, .075, .035, .008, mat="paint2"); 
                with k.at(T(0, 1.52, .035)): k.box(L * .94, .040, .012, .003, mat="warm")
                k.pipe([(-L / 2, 1.30, .04), (L / 2, 1.30, .04)], .030, (12, 4), "copper", collars=True); k.pipe([(-L / 2, 1.21, .03), (L / 2, 1.21, .03)], .018, (10, 4), "steel", lv=1)
                for i in range(6):
                    with k.at(T(-L / 2 + (i + .5) * L / 6, .52, 0)): k.plate(rrect(L / 6 * .90, .92, .03), -.01, .05, .012, mat=("paint", "paint2", "team", "paint", "paint2", "paint")[i], side="paint2", lv=1); P.vent(k, L / 6 * .5, .22, .08, lv=1)
        # back wall
        with k.at(wallf(0, yb, TOP, (0, 1))):
            k.plate([(-b, 0), (b, 0), (b, c), (-b, c)], -.06, .02, 0, mat="paint2")
            with k.at(T(0, .10, .02)): facade(k, 2 * b - .1, 1.05, "pdtdp" if kind == "A" else "gpdpg" if kind == "B" else "pgdgt", 1)
            with k.at(T(0, 1.34, .02)): k.box(2 * b - .1, .22, .02, .005, mat="paint", lv=1); 
            with k.at(T(0, 1.34, .04)): P.windows(k, 44, .046, .075, .026, .9, "paint2")
        # ceiling with strip lights and a hoist
        k.plate([(-h, yb), (h, yb), (h, .10), (-h, .10)], c, Z1 - .02, .02, .02, mat="paint2")
        with k.at(T(0, 0, c), Rx(180)):
            for i in range(3):
                with k.at(T(0, .62 + i * .86, 0)): k.box(2 * b - .5, .15, .045, .01, mat="paint2"); k.box(2 * b - .62, .085, .056, .004, mat="warm")
            for x in (-1.0, 1.0):
                with k.at(T(x, 1.5, 0)): k.box(.09, 2.7, .11, .01, mat="yellow")
            with k.at(T(-1.0 if kind == "A" else 1.0, 1.15, .11)): k.box(.24, .30, .15, .02, mat="team", side="paint2"); k.pipe([(0, 0, .14), (0, 0, .52)], .010, (6, 3), "steel"); k.lathe([(.05, .50), (.06, .56), (.03, .62), (.001, .63)], (12, 6), "yellow")
        with k.at(wallf(0, .10, c + .075, (0, 1))): P.hazard(k, 2 * h - .55, .10)
        # upper floor: gallery, control rooms over the slip
        k.plate([(-h, -.60), (h, -.60), (h, .10), (-h, .10)], Z1 - .04, Z1 + .02, .012, mat="dark"); deck(k, [(-h + .03, -.58), (h - .03, -.58), (h - .03, .06), (-h + .03, .06)], Z1 + .016, .18, "paint2", "paint", .3, th=(.012, .018), detail=.3)
        railing(k, [(-h + .25, .06, Z1 + .02), (h - .25, .06, Z1 + .02)], .22, .011, .30)
        k.plate([(-h, ye + .45), (h, ye + .45), (h, -.62), (-h, -.62)], Z1 - .03, Z2 - .12, 0, mat="paint2")
        with k.at(wallf(0, -.62, Z1 + .02, (0, 1))): facade(k, BL - .5, Z2 - Z1 - .22, {"A": "wdwtw", "B": "twwdg", "C": "wwtgw"}[kind], 2)
        # outer walls
        k.plate([(-h, ye), (h, ye), (h, yb), (-h, yb)], ZF, Z1 - .02, 0, mat="paint2")
        with k.at(wallf(0, ye, TOP + .03, (0, -1))): facade(k, BL - .1, Z1 - .02, {"A": "pwpt", "B": "vwwp", "C": "twpg"}[kind], 3)
        k.plate([(-h, ye - .07), (h, ye - .07), (h, ye + .6), (-h, ye + .6)], Z1 - .12, Z1 + .0, .03, .03, mat="paint2"); deck(k, [(-h + .02, ye - .03), (h - .02, ye - .03), (h - .02, ye + .43), (-h + .02, ye + .43)], Z1 - .004, .2, "team" if kind != "B" else "paint", "paint2", 0, th=(.02, .03), detail=.4)
        with k.at(wallf(0, ye + .45, Z1 + .02, (0, -1))): facade(k, BL - .1, Z2 - Z1 - .18, {"A": "wtw", "B": "pwp", "C": "wpw"}[kind], 2)
        # roof
        yr = ye + .38; k.plate([(-h, yr), (h, yr), (h, -.50), (-h, -.50)], Z2 - .15, Z2, .035, .03, mat="paint2")
        deck(k, [(-h + .03, yr + .06), (h - .03, yr + .06), (h - .03, -1.15), (-h + .03, -1.15)], Z2 - .004, .32, "paint", "paint2", .3, th=(.022, .034, .050), detail=.8)
        deck(k, [(-h + .03, -1.10), (h - .03, -1.10), (h - .03, -.55), (-h + .03, -.55)], Z2 - .004, .26, "team", "paint2", 0, th=(.022, .034, .050), detail=.5)
        with k.at(T(0, 0, Z2 + .01)): roof(k, kind, h)
        # contents
        with k.at(T(0, 0, TOP + .01)): stock(k, kind, b)
    return fn


def roof(k, kind, h):
    if kind == "A":
        for s in (-1, 1):
            with k.at(T(s * .95, -2.55, 0)): k.lathe([(.66, 0), (.66, .22), (.60, .27), (.53, .27), (.53, .10)], (64, 20), ["paint2", "steel", "paint2", "dark"]); P.bolt_ring(k, .63, 20, .012, z=.24)
            with k.at(T(s * .95, -2.55, .06)): P.fan(k, .52, .14)
        with k.at(T(0, -3.85, 0)): cabinet(k, 1.7, .60, .34, "team")
        for s in (-1, 1): duct(k, [(s * .95, -3.1, .16), (s * .95, -3.62, .16), (s * .60, -3.85, .16)], .10, hoops=.2)
    elif kind == "B":
        for i in range(3):
            with k.at(T(-1.35 + i * 1.02, -2.65, .10)): radiator(k, .90, 1.75, .06)
            for y in (-3.3, -2.0):
                with k.at(T(-1.35 + i * 1.02, y, 0)): k.box(.5, .08, .12, .01, mat="paint2")
        k.pipe([(-1.8, -3.75, .10), (1.55, -3.75, .10), (1.55, -1.5, .10)], .065, (16, 6), "copper", collars=True); k.pipe([(-1.8, -3.92, .08), (1.75, -3.92, .08), (1.75, -1.5, .08)], .045, (14, 5), "steel", collars=True)
        with k.at(T(-1.55, -4.12, 0)): cabinet(k, .7, .42, .30, "paint")
    else:
        for i, (x, y, m) in enumerate(((-1.45, -3.65, "team"), (-1.45, -2.45, "paint"), (-.75, -3.55, "yellow"), (-.75, -2.40, "team"))):
            with k.at(T(x, y, 0)): crate(k, .58, 1.10, .46, m)
        with k.at(T(-1.45, -3.0, .47), Rz(3)): crate(k, .58, 1.10, .46, "paint")
        for i in range(2):
            with k.at(T(.45 + i * .85, -2.95, 0)): k.lathe([(.33, 0), (.36, .06), (.36, .62), (.30, .76), (.12, .84), (.10, .90), (.001, .90)], (44, 14), ["paint2", "team" if i else "paint", "paint", "paint", "steel", "steel"]); band(k, .36, .18, .04, .015); band(k, .36, .46, .04, .015); ladder(k, (0, .38, 0), (0, .38, .66), .09, (0, 1, 0))
        k.pipe([(.45, -2.95, .90), (.45, -2.95, 1.0), (1.30, -2.95, 1.0), (1.30, -2.95, .90)], .035, (12, 5), "copper", collars=True)
    railing(k, [(-h + .05, -.56, 0), (h - .05, -.56, 0)], .22, .011, .34)


def stock(k, kind, b):
    if kind == "A":                                        # an engine is being put together
        with k.at(T(.10, -1.45, 0), Rz(4)): engine(k, .52, 1.75)
        for x, y, a, t in ((-1.05, -1.0, -50, (0, .52, .62)), (1.18, -1.9, 70, (0, .50, .70))):
            with k.at(T(x, y, 0), Rz(a)): k.box(.36, .36, .06, .01, mat="paint2"); R.arm(k, .58, .52, Vector(t))
        with k.at(T(-1.35, -2.35, 0)): crate(k, .46, .8, .38, "team")
        with k.at(T(1.38, -.62, 0)): cabinet(k, .42, .55, .42, "paint")
    elif kind == "B":                                      # ammunition and a gun turret for the ship
        with k.at(T(-1.22, -1.75, 0)): shells(k, 4, 4, .105, 1.5)
        with k.at(T(-1.22, -.58, 0), Rz(90)): shells(k, 2, 3, .085, .85, "paint2")
        with k.at(T(.62, -1.55, 0)): k.lathe([(.66, 0), (.66, .10), (.56, .16), (.50, .16)], (48, 14), ["paint2", "yellow", "steel"]); 
        with k.at(T(.62, -1.55, .15), Rz(18)): P.turret_heavy(k, .52)
        with k.at(T(1.50, -2.65, 0)): cabinet(k, .42, .5, .6, "paint")
    else:                                                  # service craft and hull plates
        with k.at(T(.48, -1.35, 0), Rz(-8), Sc(1.75)): pod(k)
        for i in range(6):
            with k.at(T(-1.20, -1.75, .05 + i * .085), Rz(2.5 * math.sin(i * 2.1))): k.plate(rrect(.85, 1.45, .10), 0, .055, .010, mat=("paint", "paint2", "team")[i % 3], side="steel")
        for y in (-2.2, -1.3):
            with k.at(T(-1.20, y, 0)): k.box(.95, .10, .05, .008, mat="yellow")
        for i in range(3):
            with k.at(T(-1.45 + i * .30, -.55, 0)): k.lathe([(.11, 0), (.12, .03), (.12, .34), (.07, .42), (.04, .44)], (24, 8), ["dark", "yellow" if i == 1 else "paint", "paint2", "steel"])
        with k.at(T(1.45, -2.62, 0)): crate(k, .5, .6, .5, "yellow")


def rib(k):
    """Frame between two bays: post with light strip, head that leans over the slip with floodlights."""
    sec = [((-.55, .16), ZF - .1), ((-.55, .16), 1.9), ((-.60, .22), Z2 + .05), ((-.42, .55), Z2 + .75), ((.02, .84), Z2 + 1.22), ((.42, .92), Z2 + 1.36)]
    k.loft([[(-.17, y[0], z), (.17, y[0], z), (.17, y[1], z), (-.17, y[1], z)] for y, z in sec], "paint2")
    k.loft([[(-.215, y[0] - .02, z), (.215, y[0] - .02, z), (.215, y[0] + .16, z), (-.215, y[0] + .16, z)] for y, z in sec[2:]], "team")
    for s in (-1, 1):                                      # flanks: armour with weight openings, cable tray
        with k.at(frame((s * .17, 0, 0), (0, s, 0), (s, 0, 0))):
            for a, b in zip(sec[:-1], sec[1:]):
                p = [Vector((s * a[0][0], a[1])), Vector((s * a[0][1], a[1])), Vector((s * b[0][1], b[1])), Vector((s * b[0][0], b[1]))]; c = sum(p, Vector((0, 0))) / 4; L = b[1] - a[1]
                q = ccw([tuple(c + (v - c) * .86) for v in p]); k.plate(q, -.01, .035, .012, mat="team" if L < .5 else "paint", side="paint2", lv=1)
                with k.at(T(c.x, c.y, .035)):
                    if L > 1: 
                        for y in (-.42, 0, .42): 
                            with k.at(T(0, y, 0)): P.hatch(k, .26, .26, .018, "paint") if y else P.vent(k, .30, .24, .03, lv=1)
                    else: k.lathe([(.13, 0), (.13, .02), (.095, .02), (.085, -.02), (.001, -.02)], (28, 8), ["steel", "steel", "dark", "black"], 1)
    for z0, z1, m in ((.05, .60, "yellow"), (.72, 1.72, "paint"), (2.15, 3.05, "team")):
        with k.at(wallf(0, .16 if z1 < 1.9 else .19, z0, (0, 1))):
            k.plate([(-.215, 0), (.215, 0), (.215, z1 - z0), (-.215, z1 - z0)], -.03, .045, .014, mat=m, side="paint2")
            with k.at(T(0, (z1 - z0) / 2, .045)): k.box(.055, (z1 - z0) * .84, .016, .004, mat="glow" if m != "yellow" else "dark")
            for s in (-1, 1):
                for q in (.12, .5, .88):
                    with k.at(T(s * .16, (z1 - z0) * q, .045)): k.cyl(.013, .009, 6, "steel", lv=1)
    with k.at(wallf(0, .20, .32, (0, 1))): P.hazard(k, .36, .46) if k.hi else None
    for s in (-1, 1):
        k.pipe([(s * .20, .10, ZF), (s * .20, .10, Z2 - .1), (s * .19, .36, Z2 + .70)], .022, (10, 4), "copper" if s > 0 else "steel", lv=0 if s > 0 else 1, bend=.1)
        for z in (.5, 1.2, 1.9, 2.6):
            with k.at(T(s * .20, .10, z)): k.box(.06, .07, .035, .005, mat="paint2", lv=1)
    with k.at(T(0, .80, Z2 + 1.20), Rx(-28)):               # floodlights
        k.box(.92, .16, .12, .02, mat="paint2")
        for x in (-.33, 0, .33):
            with k.at(T(x, .02, 0), Rx(180)): k.box(.26, .22, .12, .02, mat="paint2"); k.box(.21, .17, .130, .004, mat="light")
    with k.at(T(0, .48, Z2 + 1.38)): P.lamp(k, .04, "red")


# ------------------------------------------------------------------ slip
def floor(kind):
    """Half of the floor, from the keel pit (-X) to the bays (+X), one bay long."""
    def fn(k):
        h = BL / 2; x0, x1 = -2.725, 2.725
        k.plate([(x0, -h), (x1, -h), (x1, h), (x0, h)], ZF - .30, ZF, 0, mat="paint2")
        fld = lambda a, b, c, d, t, m, alt=.2: deck(k, inset([(a, c), (b, c), (b, d), (a, d)], .015), ZF, t, m, "paint2" if m != "paint2" else "paint", alt, th=TH, detail=.8)
        fld(x0, x0 + .50, -h, h, .24, "team", 0); fld(x1 - .62, x1, -h, h, .24, "paint2", .15)
        fld(x0 + .5, x1 - 1.0, -h, -h + 2.0 if kind == "A" else -h + 2.6, .44, "paint"); fld(x0 + .5, x1 - 1.0, -h + (2.0 if kind == "A" else 2.6), h, .44, "paint2" if kind == "A" else "paint", .12)
        # track for the floor cranes
        xr = x1 - .58; k.plate([(xr - .17, -h), (xr + .17, -h), (xr + .17, h), (xr - .17, h)], ZF - .02, ZF + .008, 0, mat="black", lv=1)
        for s in (-1, 1):
            with k.at(T(xr + s * .10, 0, ZF)): k.box(.035, BL, .045, .005, mat="steel", lv=1)
        for i in range(14):
            with k.at(T(xr, -h + (i + .5) * .3, ZF)): k.box(.34, .06, .022, .004, mat="paint2", lv=1)
        dash = lambda x, n, w, m: [line(k, x, -h + (i + .1) * BL / n, x, -h + (i + .7) * BL / n, w, m) for i in range(n)]
        dash(x1 - .26, 9, .07, "yellow"); line(k, x0 + .60, -h, x0 + .60, h, .035, "white"); line(k, x1 - 1.08, -h, x1 - 1.08, h, .035, "white"); line(k, x0 + .8, -h + .06, x1 - 1.2, -h + .06, .04, "white")
        for i in range(7):                                 # guide lights along the way out
            with k.at(T(x0 + .25, -h + (i + .5) * .6, TOP - .008)): k.box(.12, .30, .020, .006, mat="paint2"); k.box(.075, .24, .027, .004, mat="glow", lv=1)
        if kind == "A":                                    # sunken lit grating
            with k.at(T(-.45, -1.05, ZF)):
                k.box(2.06, 1.16, TOP - ZF + .012, .012, mat="yellow"); k.box(1.92, 1.02, TOP - ZF + .016, .004, mat="black", lv=1)
                for x in (-.48, .48):
                    with k.at(T(x, 0, TOP - ZF + .012)): k.box(.70, .80, .010, .003, mat="glow", lv=1)
                for i in range(30):
                    with k.at(T(0, -.49 + i * .0338, TOP - ZF + .014)): k.box(1.90, .013, .026, .002, mat="steel", lv=1)
                for x in (-.95, 0, .95):
                    with k.at(T(x, 0, TOP - ZF + .012)): k.box(.05, 1.02, .034, .004, mat="paint2", lv=1)
            with k.at(T(-.9, 1.20, 0)):                    # painted mark: ring, cross and direction bars
                arc(k, .44, .50, 8, 82); arc(k, .44, .50, 98, 172); arc(k, .44, .50, 188, 262); arc(k, .44, .50, 278, 352); arc(k, .30, .325, 0, 360, mat="yellow")
                for a in (0, 90, 180, 270): line(k, *ang(.38, a), *ang(.60, a), .05, "white")
                line(k, -.14, 0, .14, 0, .04, "yellow"); line(k, 0, -.14, 0, .14, .04, "yellow")
            with k.at(T(.62, 1.15, TOP - .012)): P.round_hatch(k, .40)
        else:
            for x, y in ((-1.2, -1.35), (.6, -1.35), (-.3, .1)):
                with k.at(T(x, y, TOP - .012)): P.hatch(k, .56, .46, .030, "paint", lv=1); 
                with k.at(T(x, y, TOP + .018)): P.hazard(k, .46, .06)
            for i in range(5): line(k, -1.6 + .26 * i, 1.35, -1.40 + .26 * i, 1.75, .09, "yellow")
            with k.at(T(.75, 1.45, ZF)): k.box(.72, .46, .12, .02, mat="paint2"); P.vent(k, .56, .32, .17, lv=1)
            stub_ = [("copper", -.15), ("steel", 0), ("red", .15)]
            for m, d in stub_:
                k.pipe([(x1 - 1.35, .55 + d, ZF + .02), (x1 - 1.35, .55 + d, TOP + .05), (x1 - 2.0, .55 + d, TOP + .05)], .030, (12, 5), m)
                with k.at(T(x1 - 2.0, .55 + d, TOP + .05), Ry(-90)): k.cyl(.045, .06, (14, 6), "yellow", c=.008)
        for x in (-1.9, -.1, 1.4):                          # tie-downs
            for y in (-1.9, 1.95):
                with k.at(T(x, y, TOP - .008)): k.lathe([(.075, 0), (.075, .012), (.048, .012), (.048, 0)], 20, "steel", 1, closed=True)
    return fn


def pit(k):
    """Keel pit in the middle of the slip: open, lit from the sides, with keel blocks that carry the ship."""
    h = BL / 2; w = .85; zb = ZF - .55
    k.plate([(-w - .02, -h), (w + .02, -h), (w + .02, h), (-w - .02, h)], zb - .10, zb, 0, mat="dark"); deck(k, [(-w, -h), (w, -h), (w, h), (-w, h)], zb, .3, "paint2", "dark", .3, th=(.012, .02), detail=.6)
    for s in (-1, 1):
        k.plate([(s * (w - .10), -h), (s * w, -h), (s * w, h), (s * (w - .10), h)][::s], zb, TOP + .012, .012, mat="yellow", side="paint2")
        with k.at(wallf(s * (w - .10), 0, zb + .30, (-s, 0))): k.box(BL * .96, .06, .02, .004, mat="warm")
        k.pipe([(s * .60, -h, zb + .09), (s * .60, h, zb + .09)], .055, (14, 5), "copper" if s > 0 else "steel", collars=True); k.pipe([(s * .47, -h, zb + .07), (s * .47, h, zb + .07)], .030, (10, 4), "dark", lv=1)
        if k.hi:
            with k.at(T(s * (w - .05), 0, TOP + .013), Rz(90)): P.hazard(k, BL, .085)
    for y in (-1.05, 1.05):                                # keel blocks
        with k.at(T(0, y, zb)):
            k.box(.52, .56, .40, .025, mat="paint2"); k.hull([(x, q, z) for q in (-.20, .20) for x, z in ((-.24, .38), (.24, .38), (.17, .66), (-.17, .66))], "yellow")
            with k.at(T(0, 0, .66)): k.box(.30, .38, .05, .012, mat="dark")
            for s in (-1, 1): strut(k, (s * .62, 0, .04), (s * .20, 0, .46), .045)
    for i in range(7):
        with k.at(T(0, -1.8 + .6 * i, zb + .33)): k.box(2 * w - .2, .05, .05, .006, mat="paint2", lv=0 if i in (0, 3, 6) else 1)


def sill(k):
    """End of the slip under the open gate; +Y is outside."""
    y0, y1 = -1.15, 1.15; w = W
    slab(k, [(-w, y0), (w, y0), (w, y1), (-w, y1)], ZB - .5, ZF, core=.12, win=False, rimw=lambda n, m: n.y > .5)
    deck(k, [(-w + .02, y0 + .02), (w - .02, y0 + .02), (w - .02, .35), (-w + .02, .35)], ZF, .36, "paint", "paint2", .3, th=TH, detail=.8)
    for i in range(6): a = -w + 2 * w * i / 6; deck(k, inset([(a, .40), (a + 2 * w / 6, .40), (a + 2 * w / 6, y1 - .22), (a, y1 - .22)], .02), ZF, .3, "team" if i in (0, 2, 3, 5) else "paint2", "paint2", 0, th=TH, detail=.6)
    with k.at(T(0, y1 - .11, ZF)): k.box(2 * w - .1, .18, .06, .012, mat="paint2")
    with k.at(T(0, y1 - .11, ZF + .06)): P.hazard(k, 2 * w - .2, .14)
    with k.at(wallf(0, y1, ZF - .22, (0, 1))): k.box(2 * w - .4, .10, .04, .008, mat="paint2"); k.box(2 * w - .6, .05, .05, .004, mat="glow")
    with k.at(wallf(0, y1 - .02, ZB - .40, (0, 1))): P.windows(k, 90, .06, .05, .060, .7)
    for i in range(3):
        for s in (-1, 1):
            if k.hi: k.raw([(x, y, TOP + .006) for x, y in ccw([(0, -.10 + i * .34), (s * .75, -.55 + i * .34), (s * .75, -.40 + i * .34), (0, .05 + i * .34)])], [[0, 1, 2, 3]], "white", 1, rnd=.5)
    for s in (-1, 1):
        for x in (1.6, 3.3, 5.0):
            for i in range(4):
                with k.at(T(s * x, y0 + .3 + i * .5, TOP - .008)): k.box(.12, .30, .020, .006, mat="paint2"); k.box(.075, .24, .027, .004, mat="glow", lv=1)
        for x in (2.4, 4.2, 5.9):
            with k.at(T(s * x, y1 - .42, ZF)): k.lathe([(.13, 0), (.13, .06), (.09, .10), (.09, .26), (.12, .28), (.12, .34), (.05, .36)], (28, 10), ["paint2", "steel", "yellow", "yellow", "paint2", "paint2"])
            with k.at(T(s * x, y1 - .42, ZF + .36)): P.lamp(k, .05)


def belly(k):
    """Under side, one bay long."""
    h = BL / 2; X = 11.2; q = [(-X, ZB + .05), (-X, -1.45), (-7.6, -2.75), (-2.6, -3.25), (2.6, -3.25), (7.6, -2.75), (X, -1.45), (X, ZB + .05)]
    k.loft([[(x, y, z) for x, z in q] for y in (h, -h)], "paint2")
    for s in (-1, 1):
        for a, b, m in (((X, -1.45), (7.6, -2.75), "paint"), ((7.6, -2.75), (2.6, -3.25), "paint2")):
            a, b = Vector((s * a[0], 0, a[1])), Vector((s * b[0], 0, b[1])); u = b - a; n = Vector((0, 1, 0)).cross(u).normalized(); n = n if n.z < 0 else -n
            with k.at(frame((a + b) / 2, u, n)):
                L = u.length; deck(k, [(-L / 2 + .1, -h + .25), (L / 2 - .1, -h + .25), (L / 2 - .1, h - .25), (-L / 2 + .1, h - .25)], 0, .6, m, "paint", .3, th=(.03, .05), detail=.8)
                for y in (-h + .10, h - .10):
                    with k.at(T(0, y, 0)): k.box(L, .20, .12, .02, mat="dark")
        with k.at(T(s * 5.1, 0, -3.02), Rx(180)): k.box(.5, 1.6, .16, .03, mat="paint2", lv=1); k.box(.3, 1.3, .18, .006, mat="glow", lv=1)
    k.pipe([(-1.4, -h, -3.36), (-1.4, h, -3.36)], .16, (20, 7), "paint", collars=True); k.pipe([(1.4, -h, -3.36), (1.4, h, -3.36)], .16, (20, 7), "copper", collars=True)
    with k.at(T(0, 0, -3.25), Rx(180)): k.box(1.6, 2.4, .20, .04, mat="paint2"); P.greebles(k, 1.4, 2.2, .30, .04, lo_min=.2)


# ------------------------------------------------------------------ towers and citadel
def gate(k):
    """Corner tower, 4.9 x 2.5: control of the way out, light signals on the sides."""
    slab(k, rrect(4.9, 2.5, .35), ZB - .7, ZF, core=.10, win=False, rimw=lambda n, m: True)
    block(k, 4.7, 2.36, TOP - .03, 2.55, "pwwhp", "pwwhp", "hw", .35, rows=4); z = TOP + 2.52
    block(k, 3.5, 1.72, z - .04, 1.55, "wtw", "wtw", "g", .30, rows=3, team=True); z2 = z + 1.51
    k.plate(rrect(2.4, 1.30, .3), z2 - .05, z2 + .22, .05, 0, mat="paint2"); k.plate(rrect(2.7, 1.55, .34), z2 + .20, z2 + .58, 0, mat="black")
    for n, w, d in (((0, 1), 2.7, 1.55), ((0, -1), 2.7, 1.55), ((1, 0), 1.55, 2.7), ((-1, 0), 1.55, 2.7)):
        with k.at(wallf(n[0] * d / 2, n[1] * d / 2, z2 + .39, n)):
            for v in (-.07, .07):
                with k.at(T(0, v, 0)): P.windows(k, int((w - .7) / .085), .062, .080, .016, .95, "black")
    k.plate(rrect(2.95, 1.80, .36), z2 + .56, z2 + .74, .05, .04, mat="team", side="paint2"); deck(k, inset(ccw(rrect(2.95, 1.80, .36)), .12), z2 + .736, .26, "paint", "paint2", .3, th=(.02, .03), detail=.7)
    with k.at(T(.75, 0, z2 + .76)): P.dish(k, .42)
    with k.at(T(-.95, .35, z2 + .76)): P.mast(k, 1.3, .026, 3)
    with k.at(T(-.95, -.40, z2 + .76)): P.mast(k, .8, .02, 2)
    with k.at(T(-.2, 0, z2 + .76)): cabinet(k, .5, .6, .22, "paint")
    for s in (-1, 1):                                      # tall signal boards on both narrow sides
        with k.at(wallf(s * 1.76, 0, z + .22, (s, 0))):
            k.plate(rrect(.78, 1.12, .08), 0, .09, .02, mat="paint2")
            for j in range(4):
                for i in range(2):
                    with k.at(T((i - .5) * .32, -.0 + .0, .09), T(0, (j - 1.5) * .25 , 0)): k.lathe([(.105, 0), (.105, .045), (.085, .045), (.080, .012), (.001, .020)], (24, 8), ["paint2", "steel", "dark", "glow" if j % 2 else "warm"])
        for y in (-.80, .80):
            with k.at(T(s * 2.05, y, z)): P.lamp(k, .05)
    for i in range(5):                                     # roof of the lower part
        with k.at(T(-1.95 + i * .97, 1.05, z)): P.lamp(k, .034)
    for s in (-1, 1): railing(k, [(-2.0, s * 1.10, z), (2.0, s * 1.10, z)], .20, .011, .34)


def aftwall(k):
    """Closed end of the slip: great lit hall with a reactor in it, doors, gallery, windows of the yard offices.  Origin on the wall line, +Y into the slip."""
    d = 2.4; H = 4.35; b = 2.9; c = 2.55; yb = -2.0
    slab(k, [(-W, -d), (W, -d), (W, 0), (-W, 0)], ZB, ZF, core=.1, rimw=lambda n, m: False)
    deck(k, [(-b, yb), (b, yb), (b, -.03), (-b, -.03)], ZF, .34, "paint2", "paint", .2, th=TH, detail=.6)
    for s in (-1, 1):
        k.plate([(s * b, -d), (s * W, -d), (s * W, 0), (s * b, 0)][::s], ZF, c + .02, 0, mat="paint2")
        with k.at(wallf(s * (b + W) / 2, 0, TOP + .05, (0, 1))): facade(k, W - b - .30, c - .10, "tdgw" if s > 0 else "wgdt", 5)
        with k.at(wallf(s * b, yb / 2, TOP, (-s, 0))):
            facade(k, 1.8, 1.75, "gpg", 1)
            for y in (1.95, 2.25):
                with k.at(T(0, y, 0)): k.box(1.85, .09, .03, .006, mat="paint2"); k.box(1.75, .05, .045, .004, mat="warm")
        with k.at(wallf(s * (b + .10), .0, TOP, (0, 1))): k.plate([(-.16, 0), (.16, 0), (.16, c), (-.16, c)], -.02, .13, .02, mat="yellow", side="paint2"); 
        with k.at(wallf(s * (b + .10), .13, TOP + c * .5, (0, 1)), Rz(90)): P.hazard(k, c * .9, .22)
    with k.at(wallf(0, yb, TOP, (0, 1))):
        k.plate([(-b, 0), (b, 0), (b, c), (-b, c)], -.4, .02, 0, mat="paint2"); facade(k, 2 * b - .1, 1.45, "pgdtdgp", 1)
        with k.at(T(0, 1.78, .02)): P.windows(k, 66, .056, .085, .030, .9, "paint2")
        with k.at(T(0, 2.15, .02)): k.box(5.4, .10, .05, .008, mat="paint2"); k.box(5.3, .055, .06, .004, mat="warm")
    k.plate([(-W, -d), (W, -d), (W, .12), (-W, .12)], c, c + .18, .03, .03, mat="paint2")
    with k.at(T(0, 0, c), Rx(180)):
        for y in (.5, 1.1, 1.7):
            with k.at(T(0, y, 0)): k.box(5.3, .16, .05, .01, mat="paint2"); k.box(5.1, .095, .06, .004, mat="warm")
    with k.at(wallf(0, .12, c + .09, (0, 1))): P.hazard(k, 2 * b, .13)
    # reactor for the ship in the hall
    with k.at(T(0, -.98, TOP + .02)):
        k.lathe([(.86, 0), (.86, .10), (.72, .16), (.66, .16)], (64, 18), ["yellow", "steel", "paint2"]); P.bolt_ring(k, .79, 24, .016, z=.13)
        k.lathe([(.50, .14), (.58, .24), (.58, .55), (.44, .62), (.44, 1.12), (.58, 1.20), (.58, 1.50), (.40, 1.68), (.18, 1.74), (.14, 1.90), (.001, 1.90)], (64, 18), ["steel", "paint", "steel", "glow", "steel", "paint", "team", "paint2", "steel", "steel"])
        for i in range(8):
            with k.at(Rz(45 * i)): k.hull([(x, y, z) for y in (-.035, .035) for x, z in ((.44, .5), (.62, .5), (.70, .7), (.70, 1.04), (.62, 1.24), (.44, 1.24), (.52, 1.0), (.52, .72))], "team" if i % 2 else "paint2")
    for s in (-1, 1):
        with k.at(T(s * 1.75, -.85, TOP), Rz(s * 82)): k.box(.40, .40, .06, .01, mat="paint2"); R.arm(k, .75, .66, Vector((0, .85, 1.0)))
        with k.at(T(s * 2.40, -1.50, TOP)): crate(k, .55, .75, .5, "team" if s > 0 else "yellow")
        with k.at(T(s * 2.45, -.48, TOP)): cabinet(k, .5, .5, .55, "paint")
    # gallery and offices above
    deck(k, [(-W + .03, -.62), (W - .03, -.62), (W - .03, .08), (-W + .03, .08)], c + .176, .2, "paint2", "paint", .3, th=(.012, .02), detail=.3); railing(k, [(-W + .2, .07, c + .18), (W - .2, .07, c + .18)], .22, .012, .32)
    k.plate([(-W, -d), (W, -d), (W, -.65), (-W, -.65)], c + .1, H - .1, 0, mat="paint2")
    with k.at(wallf(0, -.65, c + .20, (0, 1))): facade(k, 2 * W - .3, H - c - .36, "wtwwdwwtw", 3)
    k.plate([(-W, -d - .05), (W, -d - .05), (W, -.52), (-W, -.52)], H - .14, H, .035, .03, mat="paint2"); deck(k, [(-W + .05, -d), (W - .05, -d), (W - .05, -.58), (-W + .05, -.58)], H - .004, .32, "team", "paint2", 0, th=(.022, .034, .05), detail=.8)
    for x in (-5.2, -2.6, 0, 2.6, 5.2):                     # floodlights over the slip
        with k.at(T(x, -.45, H - .05), Rx(-35)): k.box(.62, .18, .20, .03, mat="paint2"); 
        with k.at(T(x, -.30, H - .02), Rx(-125)): k.box(.52, .15, .02, .004, mat="light")
    with k.at(wallf(0, -.52, H + .16, (0, 1))): k.plate(rrect(3.4, .62, .06), -.06, .0, .015, mat="paint2"); P.text(k, "SLIPWAY 1", .40, "white")
    for x in (-1.4, 1.4): strut(k, (x, -1.0, H), (x, -.60, H + .35), .035)


def citadel(k):
    """Command block behind the closed end; origin at its middle, 12.6 x 5.4."""
    poly = [(-W, 2.7), (-W, -1.2), (-4.4, -2.9), (4.4, -2.9), (W, -1.2), (W, 2.7)]
    slab(k, ccw(poly), ZB - .9, ZF, core=.12, win=False, rimw=lambda n, m: n.y < .5)
    k.loft([[(x * s, y * s + (1 - s) * .5, z) for x, y in ccw(poly)] for s, z in ((.45, -3.4), (.90, ZB - .85))], "paint2")
    deck(k, inset(ccw(poly), .08), ZF, .36, "paint", "paint2", .3, th=TH, detail=.8)
    with k.at(T(0, .15, 0)): block(k, 11.6, 4.9, TOP - .03, 2.5, "", "pwtwwtwp", "wpvw", 1.2, rows=4, target=.40)
    z = TOP + 2.47
    with k.at(T(0, .55, 0)): block(k, 8.6, 3.5, z - .04, 1.65, "", "wtwwtw", "pwp", .8, rows=3, team=False, target=.36)
    z2 = z + 1.61
    with k.at(T(0, .75, 0)): block(k, 5.6, 2.4, z2 - .04, 1.25, "wpw", "wpwpw", "tg", .6, rows=2, team=True, target=.32)
    for s in (-1, 1):                                      # on the terraces
        with k.at(T(s * 5.05, .6, z)): P.tank(k, .30, 1.7, "paint", 3)
        with k.at(T(s * 4.95, -1.0, z)): cabinet(k, .8, .9, .42, "team")
        with k.at(T(s * 3.0, -1.72, z)): cabinet(k, 1.3, .55, .34, "paint")
        with k.at(T(s * 1.0, -1.75, z)): k.lathe([(.34, 0), (.34, .16), (.29, .20), (.25, .20), (.25, .08)], (44, 14), ["paint2", "steel", "paint2", "dark"]); 
        with k.at(T(s * 1.0, -1.75, z + .04)): P.fan(k, .25, .10)
        with k.at(T(s * 3.55, .75, z2)): cabinet(k, .75, 1.3, .36, "paint")
        railing(k, [(s * 5.72, 2.2, z), (s * 5.72, -.95, z), (s * 4.60, -2.10, z), (0, -2.22, z)], .20, .011, .36)
        duct(k, [(s * 3.0, -1.45, z + .16), (s * 3.0, -1.16, z + .16)], .13)
        k.pipe([(s * 5.40, -1.6, TOP), (s * 5.40, -1.6, 1.2), (s * 5.40, -1.95, 1.2), (s * 5.40, -1.95, ZF - .4)], .08, (16, 6), "copper", collars=True)


def bridge(k):
    """Command bridge with wings; origin on the roof of the citadel."""
    k.plate(rrect(3.6, 1.7, .35), -.04, .34, .06, 0, mat="paint2")
    with k.at(wallf(0, .85, .02, (0, 1))): facade(k, 2.7, .30, "gpg", 1)
    p = [(-2.9, -.55), (-1.7, -1.0), (1.7, -1.0), (2.9, -.55), (2.9, .35), (1.5, 1.15), (-1.5, 1.15), (-2.9, .35)]
    k.plate(p, .30, .44, .02, .06, mat="paint"); k.plate(inset(p, .10), .42, .92, 0, mat="black"); q = inset(p, .10); q = ccw(q)
    for i in range(len(q)):
        a, b = Vector(q[i - 1]), Vector(q[i]); e = b - a; n = Vector((e.y, -e.x)).normalized(); m = (a + b) / 2
        with k.at(wallf(m.x, m.y, .67, (n.x, n.y))):
            for v in (-.10, .10):
                with k.at(T(0, v, 0)): P.windows(k, max(3, int((e.length - .1) / .10)), .074, .115, .016, .95, "black")
    for x, y in q: beam(k, (x, y, .42), (x, y, .94), .07, .07, up=(x, y, 0))
    k.plate(inset(p, -.12), .90, 1.10, .06, .05, mat="team", side="paint2"); deck(k, inset(p, .05), 1.096, .30, "paint", "paint2", .3, th=(.022, .034, .05), detail=.8)
    for s in (-1, 1):
        with k.at(T(s * 2.35, -.1, 1.12)): P.dish(k, .36)
        with k.at(T(s * 1.55, -.45, 1.12)): P.mast(k, 1.5, .026, 3)
        with k.at(T(s * 2.75, .1, 1.12)): P.lamp(k, .05, "red" if s < 0 else "light")
    with k.at(T(0, .55, 1.12)): P.radar_bar(k, 1.1)
    with k.at(T(-.75, .45, 1.12)): cabinet(k, .5, .5, .22)


def bastion(k):
    """Foot of a spoke on the long side; +Y away from the slip."""
    slab(k, rrect(5.0, 1.9, .35), ZB - .3, ZF, core=.1, win=False, rimw=lambda n, m: abs(n.y) < .5 or n.y > .5)
    block(k, 4.6, 1.66, TOP - .03, 1.75, "gpdpg", "", "w", .32, rows=2, team=True); z = TOP + 1.72
    for s in (-1, 1):
        with k.at(T(s * 1.55, 0, z)): P.tank(k, .30, 1.15, "paint", 3)
        k.pipe([(s * 1.55, .55, z + .3), (s * .7, .55, z + .3), (s * .7, .2, z + .1)], .04, (12, 5), "copper", collars=True)
        with k.at(T(s * 2.2, .70, z)): P.lamp(k, .045)
    with k.at(T(0, 0, z)): cabinet(k, 1.1, .9, .36, "paint")


# ------------------------------------------------------------------ cranes
HEAD = (0, 3.35, 1.62)                                     # welding head of a swing crane


def swing(k):
    """Swing crane on the roof edge with a welding head; reaches 3.35 along +Y."""
    k.lathe([(.44, 0), (.44, .10), (.34, .16), (.24, .22), (.22, 2.20), (.32, 2.26), (.32, 2.38)], (48, 14), ["paint2", "steel", "paint2", "yellow", "steel", "paint2"])
    for z, m in ((.62, "dark"), (1.18, "steel"), (1.74, "dark")): k.lathe([(.22, z - .05), (.262, z - .04), (.262, z + .04), (.22, z + .05)], (48, 14), m, closed=True)
    wrap(k, .232, .228, .70, 1.10, 6, ("team", "paint2"), .018, .012, nu=4, lv=1); wrap(k, .230, .226, 1.26, 1.66, 6, ("paint2", "yellow"), .014, .012, nu=4, lv=1)
    ladder(k, (0, -.29, .15), (0, -.29, 2.22), .13, (0, -1, 0))
    for a, m in ((60, "copper"), (74, "dark"), (300, "steel")): k.pipe([(*ang(.30, a), .12), (*ang(.275, a), .34), (*ang(.265, a), 2.22)], .020, (10, 4), m, lv=0 if a != 74 else 1)
    for a in range(0, 360, 60):
        with at(k, .32, a, .10): k.hull([(x, y, z) for x in (-.018, .018) for y, z in ((.09, 0), (-.09, 0), (-.09, .30))], "paint2", lv=0 if a % 120 == 0 else 1)
    with at(k, .24, 180, .52): k.box(.24, .16, .34, .02, mat="paint", side="paint2"); P.bolt_ring(k, .39, 16, .016, z=.13)
    with k.at(T(0, 0, 2.38)):
        k.box(.62, .90, .16, .03, mat="paint2")
        with k.at(T(.0, -.72, 0)): k.box(.70, .55, .44, .04, mat="team", side="paint2"); P.vent(k, .4, .3, .47, lv=1)
        with k.at(T(-.48, .22, -.10)): k.box(.36, .46, .52, .05, mat="paint", side="paint2"); 
        with k.at(wallf(-.48, .455, .20, (0, 1))): P.windows(k, 3, .085, .20, .016, 1.0, "black")
        for x in (-.17, .17):
            for z0, z1 in ((.10, .10), (.42, .24)): k.pipe([(x, .1, z0), (x, 3.5, z1)], .030, (10, 4), "yellow")
            for i in range(9): y = .1 + i * .38; f = lambda q: .42 - .18 * (q - .1) / 3.4; k.pipe([(x, y, .10), (x, min(3.5, y + .19), f(y + .19))], .015, (6, 3), "yellow", lv=0 if i % 2 == 0 else 1); k.pipe([(x, y + .19, f(y + .19)), (x, min(3.5, y + .38), .10)], .015, (6, 3), "yellow", lv=0 if i % 2 == 0 else 1)
        for i in range(10): k.pipe([(-.17, .1 + i * .377, .10), (.17, .1 + i * .377, .10)], .014, (6, 3), "yellow", lv=0 if i % 3 == 0 else 1)
        k.hull([(x, y, z) for x in (-.10, .10) for y, z in ((-.35, .15), (.05, .15), (-.18, 1.05), (-.06, 1.05))], "yellow")
        k.pipe([(0, -.12, 1.03), (0, 2.6, .30)], .014, (6, 3), "steel"); k.pipe([(0, -.12, 1.03), (0, -.85, .42)], .014, (6, 3), "steel")
        with k.at(T(0, 3.35, .0)):
            k.box(.44, .40, .20, .03, mat="paint2"); 
            with k.at(T(0, 0, -.38)): k.lathe([(.07, 0), (.07, .40)], (20, 8), "steel")
            with k.at(T(0, 0, -.52)): k.lathe([(.05, -.0), (.15, .05), (.17, .16), (.10, .24)], (28, 10), ["glow", "paint2", "team", "paint2"]); k.lathe([(.020, -.24), (.035, -.05), (.05, .0)], (14, 6), ["warm", "steel"])
            for s in (-1, 1): k.pipe([(s * .15, 0, .02), (s * .22, 0, -.2), (s * .13, 0, -.40)], .018, (8, 3), "copper" if s > 0 else "dark", bend=.06)
        for y in (.7, 2.0, 3.2):
            with k.at(T(0, y, .08), Rx(180)): k.box(.26, .14, .05, .01, mat="paint2", lv=1); k.box(.20, .09, .06, .003, mat="light", lv=1)


def gantry(k):
    """Travelling crane across the slip, 13.2 wide, runs on the roof edges; origin at the height of the roofs."""
    X = 6.62; zt = 2.55
    for s in (-1, 1):
        with k.at(T(s * X, 0, 0)):
            k.box(.44, 3.0, .10, .01, mat="dark")
            for y in (-1.15, 1.15):
                with k.at(T(0, y, .06)): k.box(.52, .80, .30, .04, mat="paint2"); 
                for d in (-.22, .22):
                    with k.at(T(.0, y + d, .14), Ry(90), T(0, 0, -.30)): k.cyl(.12, .60, (28, 10), "steel")
                with k.at(T(0, y * 1.36, .10)): k.box(.40, .10, .20, .02, mat="yellow")
            with k.at(T(0, 0, .34)): k.box(.34, 2.9, .20, .03, mat="yellow")
            for y in (-1, 1): k.hull([(x, y * q, z) for x in (-.15, .15) for q, z in ((1.30, .50), (.95, .50), (.80, zt), (.45, zt))], "yellow")
            for a, b in (((-1.0, .6), (.72, 1.5)), ((1.0, .6), (-.72, 1.5)), ((-.85, 1.5), (.62, 2.4)), ((.85, 1.5), (-.62, 2.4))): k.pipe([(0, a[0], a[1]), (0, b[0], b[1])], .035, (10, 4), "yellow")
            ladder(k, (s * .18, -.95, .5), (s * .18, -.60, zt), .12, (s, 0, 0)); 
            with k.at(T(s * .10, 0, .56)): cabinet(k, .34, .8, .42, "team")
    for y in (-.62, .62):                                  # box lattice girders
        for u, z in ((-.16, zt), (.16, zt), (-.16, zt + .62), (.16, zt + .62)): k.pipe([(-X - .3, y + u, z), (X + .3, y + u, z)], .042, (12, 5), "yellow")
        n = 18
        for i in range(n):
            x0, x1 = -X - .2 + (2 * X + .4) * i / n, -X - .2 + (2 * X + .4) * (i + 1) / n
            for u in (-.16, .16): k.pipe([(x0, y + u, zt if i % 2 else zt + .62), (x1, y + u, zt + .62 if i % 2 else zt)], .020, (8, 3), "yellow", lv=0 if u * y > 0 else 1)
            k.pipe([(x0, y - .16, zt + .62), (x0, y + .16, zt + .62)], .016, (6, 3), "yellow", lv=1); k.pipe([(x0, y - .16, zt), (x0, y + .16, zt)], .016, (6, 3), "yellow", lv=1)
        with k.at(T(0, y, zt + .66)): k.box(2 * X, .06, .05, .006, mat="steel")
    for s in (-1, 1):
        with k.at(T(s * (X + .12), 0, zt - .02)): k.box(.40, 1.75, .72, .05, mat="paint2"); k.box(.42, 1.1, .5, .02, mat="team", lv=1)
        for x in (1.6, 3.4, 5.2):
            with k.at(T(s * x, 0, zt - .05)): k.box(.16, 1.5, .08, .012, mat="paint2")
            with k.at(T(s * x, 0, zt - .05), Rx(180)): k.box(.5, .3, .10, .02, mat="paint2"); k.box(.42, .22, .115, .004, mat="light")
    with k.at(T(-1.3, 0, zt + .70)):                       # trolley, cabin and load
        k.box(1.5, 1.6, .22, .03, mat="paint2"); 
        with k.at(T(-.25, 0, .22)): cabinet(k, .8, 1.0, .40, "team")
        for s in (-1, 1):
            with k.at(T(.45, s * .35, .36), Rx(90), T(0, 0, -.18)): k.lathe([(.20, 0), (.20, .03), (.14, .04), (.14, .32), (.20, .33), (.20, .36)], (28, 10), ["steel", "paint2", "dark", "paint2", "steel"])
        with k.at(T(1.05, 0, -1.20)): k.box(.62, .72, .78, .06, mat="paint", side="paint2"); 
        for n, a in (((0, 1), .36), ((0, -1), .36), ((1, 0), .31), ((-1, 0), .31)):
            with k.at(wallf(1.05 + n[0] * a, n[1] * a, -.72, n)): P.windows(k, 4, .10, .26, .016, 1.0, "black")
        with k.at(T(1.05, 0, -.45)): k.box(.4, .4, .5, .02, mat="paint2")
        for x in (-.35, .20):
            for y in (-.22, .22): k.pipe([(x, y, 0), (x, y, -.35)], .012, (6, 3), "steel")
        with k.at(T(-.08, 0, -.58)): k.box(1.0, .62, .24, .03, mat="yellow"); 
        for x in (-.95, .80):
            for y in (-.45, .45): k.pipe([(-.08 + x * .5, y * .5, -.55), (x, y, -1.15)], .010, (6, 3), "steel")
        with k.at(T(-.08, 0, -1.25)): k.plate([(-1.25, -.55), (1.05, -.75), (1.25, .55), (-.9, .75)], 0, .12, .025, mat="team", side="steel"); k.plate([(-.8, -.35), (.7, -.45), (.8, .3), (-.6, .42)], .12, .16, .015, mat="paint", side="paint2", lv=1)


def scaff(k):
    """Working tower on the floor track: three platforms, lamps, cable drum; the ship is on the +Y side."""
    a, b = .85, .25; H = 2.55; lev = (.75, 1.55, 2.35)
    k.box(2 * a + .3, 2 * b + .16, .12, .02, mat="yellow", side="paint2")
    for x in (-.8, .8):
        for y in (-.12, .12):
            with k.at(T(x, y, .02), Rx(90), T(0, 0, -.03)): k.cyl(.075, .06, (20, 8), "steel")
    for x in (-a, a):
        for y in (-b, b): beam(k, (x, y, .1), (x, y, H), .055, .055, "yellow", up=(0, 1, 0))
    for y in (-b, b):
        z0 = .12
        for i, z in enumerate(lev): k.pipe([(-a, y, z0), (a, y, z)] if i % 2 else [(a, y, z0), (-a, y, z)], .018, (8, 3), "yellow", lv=0 if y > 0 else 1); z0 = z
    for i, z in enumerate(lev):
        k.plate([(-a - .10, -b - .06), (a + .10, -b - .06), (a + .10, b + .10), (-a - .10, b + .10)], z - .03, z + .02, .008, mat="dark"); deck(k, [(-a - .08, -b - .04), (a + .08, -b - .04), (a + .08, b + .08), (-a - .08, b + .08)], z + .01, .22, "paint" if i % 2 else "paint2", "paint2", .3, th=(.010, .016), detail=.3)
        railing(k, [(-a - .08, b + .08, z + .02), (a + .08, b + .08, z + .02), (a + .08, -b - .04, z + .02)], .20, .010, .34)
        for x in (-.55, .55):
            with k.at(T(x, b + .11, z - .05), Rx(-60)): k.box(.20, .10, .06, .01, mat="paint2"); k.box(.16, .07, .068, .003, mat="light")
    ladder(k, (-a - .14, 0, .1), (-a - .14, 0, H), .14, (-1, 0, 0))
    with k.at(T(.40, 0, .12)): cabinet(k, .55, .42, .34, "team")
    with k.at(T(-.35, 0, .32), Ry(90), T(0, 0, -.20)): k.lathe([(.20, 0), (.20, .04), (.13, .05), (.13, .35), (.20, .36), (.20, .40)], (32, 10), ["yellow", "yellow", "red", "yellow", "yellow"])
    with k.at(T(.35, -.05, lev[1] + .02)): crate(k, .36, .30, .24, "paint")
    with k.at(T(-.40, 0, lev[2] + .02)): cabinet(k, .4, .36, .26, "paint")
    with k.at(T(.45, .05, lev[2] + .02), Rz(0)): k.box(.24, .24, .06, .01, mat="paint2"); R.arm(k, .34, .30, Vector((0, .20, .40)))
    for x in (-a, a):
        with k.at(T(x, -b, H)): P.lamp(k, .035, "red")


def tel(k): big_dish(k, 1.75, tilt=38)
def dome_(k): radome(k, .92, .5)
def aerial(k): lattice(k, 3.2, .28)


MODULES = {"bayA": side_bay("A"), "bayB": side_bay("B"), "bayC": side_bay("C"), "rib": rib, "floorA": floor("A"), "floorB": floor("B"), "pit": pit, "sill": sill, "belly": belly, "gate": gate, "aftwall": aftwall,
           "citadel": citadel, "bridge": bridge, "bastion": bastion, "swing": swing, "scaff": scaff, "gantry": gantry, "dish": tel, "radome": dome_, "mast": aerial}
POINTS = {"swing": {"Weld": [HEAD]}}
LIT = ("bayA", "bayB", "bayC", "rib", "floorA", "floorB", "pit", "aftwall", "sill", "gate", "bridge", "swing", "scaff"); LITK = .6


def spill(x, y, w, n, z=.9, m="warm"):
    """Stand-in for the light that falls out of a neighbouring bay."""
    def fn(k):
        with k.at(wallf(x, y, z, n)): k.plate([(-w / 2, -.6), (w / 2, -.6), (w / 2, .6), (-w / 2, .6)], 0, .01, 0, mat="window", lv=1)
    return fn


def flood(z, w, l, y=0):
    """Weak light from the floods above."""
    def fn(k):
        with k.at(T(0, y, z), Rx(180)): k.box(w, l, .05, 0, mat="ember", lv=1)
    return fn


LITX = {"floorA": spill(3.4, 0, 3.4, (-1, 0)), "floorB": spill(3.4, 0, 3.4, (-1, 0))}

# ------------------------------------------------------------------ simple shapes for the distance
q_ = BL / 2
fl_ = lambda k: k.plate([(-2.725, -q_), (2.725, -q_), (2.725, q_), (-2.725, q_)], ZF - .3, TOP - .012, 0)


def bay_far(k, kind="B"):
    for b in {"A": ((-1.62, 1.62, -3.2, -1.9, Z2, Z2 + .27), (-.85, .85, -4.15, -3.55, Z2, Z2 + .36)), "B": ((-1.85, 1.2, -3.55, -1.75, Z2, Z2 + .16),), "C": ((-1.76, -.46, -4.22, -1.85, Z2, Z2 + .47), (.09, 1.66, -3.3, -2.6, Z2, Z2 + .86))}[kind]: k.plate([(b[0], b[2]), (b[1], b[2]), (b[1], b[3]), (b[0], b[3])], b[4], b[5], 0)
    for y0, y1, z0, z1 in ((-4.95, -3.05, ZB, Z1), (-4.5, -.55, Z1 - .12, Z2)): k.plate([(-q_, y0), (q_, y0), (q_, y1), (-q_, y1)], z0, z1, 0)
    k.plate([(-q_, -3.1), (q_, -3.1), (q_, 0), (-q_, 0)], ZB, TOP - .01, 0)
    for s in (-1, 1): k.plate([(s * 1.82, -3.05), (s * q_, -3.05), (s * q_, 0), (s * 1.82, 0)][::s], ZF, Z1, 0)


bx = lambda *a: far_shape(*[("b", *q) for q in a])
FLAT = TOP + .045
FAR = {"floorA": fl_, "floorB": fl_}
EARLY = ("floorA", "floorB")
FAR3 = {"bayA": lambda k: bay_far(k, "A"), "bayB": bay_far, "bayC": lambda k: bay_far(k, "C"), "rib": lambda k: k.loft([[(-.2, a, z), (.2, a, z), (.2, b, z), (-.2, b, z)] for a, b, z in ((-.55, .18, ZF), (-.6, .22, Z2), (.35, .92, Z2 + 1.36))], "paint"),
        "pit": lambda k: k.plate([(-.86, -q_), (.86, -q_), (.86, q_), (-.86, q_)], ZF - .65, ZF - .5, 0), "sill": bx((-W, W, -1.15, 1.15, ZB - .5, TOP)),
        "belly": lambda k: k.loft([[(x, y, z) for x, z in ((-11.2, ZB + .05), (-11.2, -1.45), (-5, -3.2), (5, -3.2), (11.2, -1.45), (11.2, ZB + .05))] for y in (q_, -q_)], "paint"),
        "gate": bx((-2.45, 2.45, -1.25, 1.25, ZB - .7, 2.44), (-1.8, 1.8, -.9, .9, 2.4, 3.95), (-1.45, 1.45, -.88, .88, 4.1, 4.7)),
        "aftwall": bx((-W, W, -2.4, -2.0, ZB, 2.6), (-W, W, -2.4, 0, ZB, TOP), (-W, -2.9, -2.1, .05, TOP, 2.6), (2.9, W, -2.1, .05, TOP, 2.6), (-W, W, -2.4, -.6, 2.55, 4.35), (-.6, .6, -1.5, -.4, TOP, 1.8)),
        "citadel": bx((-6.1, 6.1, -2.3, 2.7, -2.2, 2.42), (-4.35, 4.35, -1.2, 2.3, 2.4, 4.0), (-2.85, 2.85, -.45, 1.95, 4.0, 5.24), *[(s * 5.05 - .32, s * 5.05 + .32, -.30, 1.5, 2.4, 3.0) for s in (-1, 1)], *[(s * 4.95 - .42, s * 4.95 + .42, -1.45, -.55, 2.4, 2.86) for s in (-1, 1)]), "bridge": bx((-2.6, 2.6, -.8, .9, 0, 1.12)), "bastion": bx((-2.4, 2.4, -.95, .95, ZB - .3, 1.68), (-1.9, 1.9, -.5, .5, 1.68, 2.15)),
        "swing": far_shape(("b", -.24, .24, -.24, .24, 0, 2.3), ("b", -.34, .34, -1.0, .4, 2.36, 2.82), ("b", -.18, .18, .4, 3.55, 2.42, 2.74)),
        "gantry": far_shape(*[("b", x - .2, x + .2, y - .25, y + .25, 0, 2.6) for x in (-6.62, 6.62) for y in (-1, 1)], *[("b", -6.9, 6.9, y - .17, y + .17, 2.52, 3.2) for y in (-.62, .62)], ("b", -2.05, -.55, -.8, .8, 3.2, 3.9), ("b", -2.4, -.2, -.6, .6, 1.95, 2.15)),
        "dish": far_shape(("p", [(.6, 0), (.4, 1.2), (1.1, 1.5), (1.6, 2.0), (.001, 1.6)], 8)), "radome": far_shape(("p", [(.76, 0), (.76, .7), (.92, 1.07), (.64, 1.72), (.001, 1.99)], 7)), "mast": far_shape(("b", -.15, .15, -.15, .15, 0, 3.2), ("b", -.4, .4, .1, .34, 1.6, 2.2))}
FAR3["scaff"] = bx((-1.0, 1.0, -.42, .42, 0, .12), *[(-.95, .95, -.40, .44, z - .03, z + .10) for z in (.75, 1.55, 2.35)], (-.88, -.80, -.34, .34, .1, 2.5), (.80, .88, -.34, .34, .1, 2.5))
FAR2 = ("mast", "swing", "gantry", "scaff")


def pl(m, x, y, z=0, t=0):
    a = math.radians(30); return (m, x * math.cos(a) - y * math.sin(a), x * math.sin(a) + y * math.cos(a), z, t + 30)


KINDS = ("bayC", "bayA", "bayB", "bayA", "bayC", "bayB"), ("bayB", "bayC", "bayA", "bayB", "bayA", "bayC")
ZC = TOP + 2.47 + 1.61 + 1.21                             # roof of the citadel
LEVELS = {1: [pl(KINDS[s > 0][i], s * W, y, 0, 90 * s) for s in (-1, 1) for i, y in enumerate(BY)] + [pl("rib", s * W, Y0 + BL * i, 0, 90 * s) for s in (-1, 1) for i in range(7)] +
             [pl("floorA" if (i + (s > 0)) % 2 else "floorB", s * 3.575, y, 0, 0 if s > 0 else 180) for s in (-1, 1) for i, y in enumerate(BY)] + [pl("pit", 0, y) for y in BY] + [pl("belly", 0, y) for y in BY] +
             [pl("sill", 0, Y1 + 1.15)] + [pl("gate", s * 8.75, y) for s in (-1, 1) for y in (Y1 + 1.25, Y0 - 1.25)] + [pl("aftwall", 0, Y0), pl("citadel", 0, Y0 - 2.4 - 2.7), pl("bridge", 0, Y0 - 5.1 + .75, ZC), pl("dish", 3.3, Y0 - 5.2, TOP + 4.05, 140)] +
             [pl("bastion", s * 12.15, 0, 0, -90 * s) for s in (-1, 1)] + [pl("radome", -3.4, Y0 - 5.2, TOP + 4.05), pl("mast", -5.0, Y0 - 3.2, TOP + 2.45), pl("mast", 5.0, Y0 - 3.2, TOP + 2.45, 70)] +
             [pl("swing", s * (W + 1.0), Y0 + BL * i + .75 * (1 if s > 0 else -1), Z2, 90 * s + t) for s, i, t in ((-1, 2, 20), (-1, 4, -25), (-1, 6, 30), (1, 1, -20), (1, 3, 28), (1, 5, -22))] + [pl("gantry", 0, Y0 + 1.6, Z2)] +
             [pl("scaff", s * 5.72, y, TOP + .02, 90 * s) for s, y in ((-1, -4.6), (-1, 5.6), (1, -.4), (1, 8.4))]}
