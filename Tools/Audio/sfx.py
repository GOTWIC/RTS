"""Recipes for every sound effect. Each function receives a seeded generator and the variation index
and returns a raw mono signal; dsp.finish() then trims it, fades it and sets its loudness.

Interface sounds and alerts use D minor, the key of the music, so they never clash with it.
"""
import numpy as np

from dsp import (SR, TAU, bp, comb, crackle, curve, db, decay, finish, finish_loop, glide, hp, hz,
                 lp, mix, modal, noise, norm, ns, rng_for, saw, shape, sine, smooth_random, space,
                 square, supersaw, sweep_filter, tt)
from instruments import brass, const, felt, glass, metal_hit, pluck, taiko

RECIPES = {}

# loudness of the loudest 200 ms (loops: average), and what the category is
TARGET = {"Weapon": -15.0, "Impact": -13.5, "UI": -21.0, "Alert": -17.0, "Loop": -23.0}


def recipe(name, category, count, volume, use, **fin):
    """volume: recommended playback volume (linear, 1 = as stored)."""
    def add(fn):
        RECIPES[name] = dict(fn=fn, category=category, count=count, volume=volume, use=use, fin=fin)
        return fn
    return add


def file_names(name):
    c = RECIPES[name]["count"]
    return [f"Sfx_{name}"] if c == 1 else [f"Sfx_{name}_{i + 1:02d}" for i in range(c)]


def render(name, index):
    r = RECIPES[name]
    x = r["fn"](rng_for(f"{name}/{index}"), index)
    if r["category"] == "Loop":
        return finish_loop(x, TARGET["Loop"], **r["fin"])
    return finish(x, TARGET[r["category"]], **r["fin"])


def spread(rng, index, count, width):
    """Pitch factor: variations are placed evenly over +-width semitones, plus a little luck."""
    pos = (index + 0.5) / count * 2 - 1
    return 2 ** ((pos * width + rng.uniform(-.15, .15) * width) / 12)


# ================================================================ weapons

@recipe("LaserLight", "Weapon", 4, 0.40, "light laser of small ships", low=-10, high=5)
def laser_light(r, i):
    d, p = 0.30, spread(r, i, 4, 1.8)
    f = glide(d, 3100 * p, 560 * p, 0.042 * r.uniform(.85, 1.2))
    mod = sine(f * r.uniform(1.38, 1.46)) * 2.1 * decay(d, 0.045)
    zap = sine(f, mod) * decay(d, 0.065)
    edge = 0.5 * (saw(f * .5) + saw(f * .504, .4))
    edge = sweep_filter(edge, glide(d, 5200, 600, .05), 1.2) * decay(d, 0.055)
    body = sine(glide(d, 250, 95, .02)) * decay(d, 0.045)
    click = bp(noise(ns(d), r), 3300, .8) * decay(d, 0.004)
    x = shape(zap + .55 * edge + .8 * body + .5 * click, 1.4)
    x = comb(x, r.uniform(2.2, 3.4), .35)
    return space(x, "tight", .30)


@recipe("FighterGun", "Weapon", 4, 0.34, "twin gun of fighters, one file holds both barrels", low=-6, high=3)
def fighter_gun(r, i):
    p = spread(r, i, 4, 1.6)

    def shot(q):
        d = 0.17
        tone = square(glide(d, 1050 * p * q, 170 * p * q, .016), 0, .35)
        tone = sweep_filter(tone, glide(d, 4200, 500, .03), .9) * decay(d, .03)
        burst = bp(noise(ns(d), r, -1), 1500 * p * q, .7) * decay(d, .018)
        thump = sine(glide(d, 210 * q, 80, .014)) * decay(d, .035)
        return shape(.6 * tone + .8 * burst + 1.0 * thump, 2.0)

    gap = r.uniform(.066, .082)
    return space(mix((shot(1), 1), (shot(r.uniform(1.05, 1.11)), .85, gap)), "tight", .28)


@recipe("FrigateCannon", "Weapon", 4, 0.55, "main cannon of frigates", low=-9, high=1)
def frigate_cannon(r, i):
    d, p = 0.95, spread(r, i, 4, 1.7)
    boom = shape(sine(glide(d, 185 * p, 50 * p, .045)) * decay(d, .20), 2.6)
    blast = sweep_filter(noise(ns(d), r, -3), glide(d, 4600, 380, .08), .8) * decay(d, .14)
    ring = modal(d, np.array([187, 291, 433, 622, 911]) * p * r.uniform(.98, 1.02, 5),
                 [.16, .13, .10, .07, .05], [1, .8, .7, .5, .3], r)
    crack = bp(noise(ns(d), r), 2600, .7) * decay(d, .007)
    x = shape(.75 * boom + 1.0 * blast + .30 * ring + .5 * crack, 1.4)
    return space(x, "bay", .34)


@recipe("ArtilleryLaunch", "Weapon", 3, 0.75, "artillery ship firing: heavy report, recoil, rolling echo", low=-6, high=1)
def artillery(r, i):
    d, p = 1.7, spread(r, i, 3, 1.5)
    boom = shape(sine(glide(d, 135 * p, 34 * p, .10)) * decay(d, .42), 3.2)
    crack = bp(noise(ns(d), r), 1900, .6) * decay(d, .010)
    blast = sweep_filter(noise(ns(d), r, -2), glide(d, 4200, 280, .15), .8) * decay(d, .32)
    roll = lp(noise(ns(d), r, -6, 45), 420) * (1 + .7 * smooth_random(ns(d), r, 9)) * decay(d, .55, .05)
    clunk = modal(.6, np.array([142, 233, 377, 512, 804]) * r.uniform(.96, 1.04, 5),
                  [.10, .08, .07, .05, .03], [1, .9, .7, .5, .3], r) \
        + .8 * bp(noise(ns(.6), r), 900, .8) * decay(.6, .012)
    x = mix((boom, .85), (crack, .5), (blast, .9), (roll, .45), (clunk, .13, r.uniform(.44, .56)))
    return space(x, "void", .36)


@recipe("MissileLaunch", "Weapon", 4, 0.50, "missile leaving its tube and flying off", low=-4, high=3)
def missile(r, i):
    d, p = 1.45, spread(r, i, 4, 3.6)
    n = ns(d)
    peak = r.uniform(.10, .24)
    fc = curve(d, [(0, 380 * p), (peak, 1700 * p), (.6, 1050 * p), (d, 420 * p)], log=True)
    flutter = 1 + .45 * smooth_random(n, r, 38)
    env = decay(d, (.34, .27, .40, .30)[i], .035, (.16, .22, .10, .18)[i])
    jet = sweep_filter(noise(n, r, (-2, -3, -1.2, -2.6)[i]), fc, (1.1, 1.7, .8, 1.3)[i], "bp") * flutter * env
    roar = lp(noise(n, r, -5, 60), 520) * flutter * decay(d, .30, .012, .10)
    hiss = lp(hp(noise(n, r), 2600), 6500) * env * decay(d, .30)
    motor = sweep_filter(saw(fc * .11) + saw(fc * .1113, .5), fc * .8, .8) * env
    pop = shape(sine(glide(.25, 240 * p, 70, .02)) * decay(.25, .05), 2) \
        + .7 * bp(noise(ns(.25), r), 1500, .7) * decay(.25, .012)
    x = mix((jet, 1.3), (roar, .5), (hiss, .10), (motor, (.22, .34, .14, .28)[i]), (pop, .9))
    return space(shape(norm(x), 1.3), "bay", .24)


@recipe("FlakBurst", "Weapon", 4, 0.42, "flak shell bursting: sharp crack and shrapnel", low=-10, high=3)
def flak(r, i):
    d, p = 0.65, spread(r, i, 4, 2.2)
    n = ns(d)
    out = [(shape(sine(glide(d, 330 * p, 105 * p, .018)) * decay(d, .06), 2.2), .8)]
    for k, at in enumerate((0, r.uniform(.018, .03), r.uniform(.05, .075))):
        c = sweep_filter(noise(n, r, -1), glide(d, 6200, 750 * p, .028), .8) * decay(d, .038 - .006 * k)
        out.append((c, .75 * .62 ** k, at))
    shrap = crackle(d, r, 1500 * np.exp(-tt(d) / .15), (1250 * p, 2100 * p, 3300 * p, 4700 * p), 3.5)
    tear = bp(noise(n, r), 2300 * p, 1.2) * np.abs(smooth_random(n, r, 60)) * decay(d, .13)
    out += [(shrap, .13), (tear, .5)]
    return space(shape(norm(mix(*out)), 1.6), "bay", .28)


@recipe("TurretLaser", "Weapon", 4, 0.48, "beam bolt of base turrets, lower and longer than the ship laser", low=-8, high=6)
def turret_laser(r, i):
    d, p = 0.62, spread(r, i, 4, 1.6)
    f = glide(d, 1000 * p, 215 * p, .085)
    beam = supersaw(f, r, 3, 16)
    beam = sweep_filter(beam, glide(d, 5200, 480, .11), 1.3) * decay(d, .14)
    ringm = sine(f * 1.5) * sine(f * .5 + 31) * decay(d, .11)
    sub = shape(sine(glide(d, 190 * p, 62 * p, .04)) * decay(d, .13), 2)
    siz = bp(noise(ns(d), r), 2900, 1.0) * (.5 + .5 * square(f * .125)) * decay(d, .10)
    trem = 1 - .45 * (.5 - .5 * np.cos(TAU * r.uniform(24, 31) * tt(d))) * np.minimum(tt(d) / .08, 1)
    x = shape((.75 * beam + .4 * ringm + .22 * siz) * trem + .85 * sub, 1.7)
    return space(x, "bay", .26)


# ================================================================ impacts

def blast(r, size, d, p=1.0, bright=1.0):
    """General explosion. size 0..1.3 moves it from a pop to a catastrophe."""
    n = ns(d)
    tau = .10 + .42 * size
    sub = shape(sine(glide(d, (150 - 40 * size) * p, (52 - 18 * size) * p, .05 + .06 * size))
                * decay(d, tau * .8), 2.8)
    turb = 1 + .6 * smooth_random(n, r, 26 - 10 * size)
    fire = sweep_filter(noise(n, r, -3), glide(d, 5600 * bright, 330 + 160 * (1 - size), tau * .45), .8) \
        * turb * decay(d, tau * .8)
    rumble = lp(noise(n, r, -6, 45), 380) * (1 + .7 * smooth_random(n, r, 7)) * decay(d, tau * 1.5, .02)
    body = bp(noise(n, r, -1), 430 * p, .8) * turb * decay(d, tau * .55)
    crack = bp(noise(n, r), 2200 * bright, .6) * decay(d, .008)
    debris = crackle(d, r, (700 + 600 * size) * np.exp(-tt(d) / (tau * 1.1)) * np.minimum(tt(d) / .06, 1),
                     (900 * p, 1700 * p, 2900 * p, 4300 * p), 2.5)
    x = .8 * sub + 1.0 * fire + .3 * rumble + .8 * body + .55 * crack + .045 * debris
    return shape(norm(x), 1.9)


@recipe("HitHull", "Impact", 4, 0.30, "small shot hitting armour", low=-8, high=7)
def hit_hull(r, i):
    d, p = 0.38, spread(r, i, 4, 3.0)
    ratio = np.array([1, 1.58, 2.24, 2.92, 3.76, 5.1]) * r.uniform(.97, 1.03, 6)
    plate = modal(d, 330 * p * ratio, .085 / ratio ** .55, 1 / ratio ** .55, r)
    tickn = bp(noise(ns(d), r), 2400, .7) * decay(d, .006)
    thud = shape(sine(glide(d, 190, 78, .014)) * decay(d, .04), 2)
    grit = crackle(d, r, 900 * np.exp(-tt(d) / .06), (1600, 2900, 4100), 3)
    return space(shape(.34 * plate + .8 * tickn + .85 * thud + .12 * grit, 1.4), "tight", .22)


@recipe("ShellExplosion", "Impact", 4, 0.60, "artillery shell or missile exploding", low=-6, high=2)
def shell_explosion(r, i):
    return space(blast(r, .42, 1.5, spread(r, i, 4, 2.0), r.uniform(.85, 1.15)), "bay", .30)


@recipe("ShipDeathSmall", "Impact", 4, 0.65, "fighter or other small ship destroyed", low=-7, high=3)
def ship_death_small(r, i):
    p, d = spread(r, i, 4, 2.4), 1.0
    f = glide(d, 880 * p, 75 * p, .28) * (1 + .05 * sine(const(r.uniform(13, 19), d)))
    whine = sweep_filter(sine(f, 1.4 * sine(f * 1.01)) + .4 * saw(f * .5), glide(d, 3000, 400, .3), 1) \
        * decay(d, .30, .02)
    x = mix((blast(r, .45, 1.6, p), 1), (whine, .20, .05),
            (blast(r, .18, .7, p * 1.3), .55, r.uniform(.15, .24)),
            (blast(r, .12, .6, p * 1.5, .8), .35, r.uniform(.34, .46)))
    return space(x, "bay", .30)


@recipe("ShipDeathLarge", "Impact", 3, 0.90, "capital ship destroyed: chain of blasts, then the reactor", low=-5, high=1)
def ship_death_large(r, i):
    p, d = spread(r, i, 3, 3.0), 1.9
    n = ns(d)
    f = 62 * p * 2 ** (.35 * smooth_random(n, r, 3.5))
    groan = saw(f) * np.abs(smooth_random(n, r, 11)) + .3 * noise(n, r, -3)
    groan = bp(groan, 310 * p, 5) + .8 * bp(groan, 560 * p, 7) + .5 * bp(groan, 930 * p, 8)
    groan *= np.minimum(tt(d) / .15, 1) * decay(d, .7, .01, .7)
    main, tint = (1.15, .82, 1.45)[i], (1.0, 1.3, .72)[i]
    layers = [(blast(r, .5, 1.6, p * 1.1, tint), .62), (groan, .55 / (np.std(groan) * 6), .12)]
    for at in np.sort(r.uniform(.22, main - .12, (3, 2, 5)[i])):
        layers.append((blast(r, r.uniform(.2, .38), 1.0, p * r.uniform(1.1, 1.5)), r.uniform(.35, .5), at))
    layers += [(blast(r, 1.15, 3.1, p * .92, tint), 1.1, main),
               (blast(r, .3, 1.1, p * 1.2, .7), .3, main + r.uniform(.45, .7)),
               (metal_hit(r, 1, 118 * p, 1.8), .13, main + .03)]
    return space(mix(*layers), "void", .34)


@recipe("TurretDestroyed", "Impact", 3, 0.70, "base turret destroyed: blast, clang, falling pieces", low=-7, high=2)
def turret_destroyed(r, i):
    p = spread(r, i, 3, 2.0)
    layers = [(blast(r, .45, 1.5, p), 1), (metal_hit(r, 1, 196 * p, 1.3), .30, .015)]
    at, gap = r.uniform(.42, .5), r.uniform(.23, .28)
    for k in range(5):  # a piece of plating bouncing to rest
        layers.append((metal_hit(r, 1, 330 * p * r.uniform(.93, 1.07), .5) * decay(.5, .055), .34 * .74 ** k, at))
        layers.append((shape(sine(glide(.2, 170, 85, .02)) * decay(.2, .03), 2), .22 * .72 ** k, at))
        at, gap = at + gap, gap * .68
    d = .9
    f = glide(d, 420 * p, 60, .35)
    servo = sweep_filter(square(f, 0, .3), f * 3.5, 1.5) * decay(d, .33, .03)
    return space(mix(*layers, (servo, .10, .08)), "bay", .32)


@recipe("BaseFalling", "Impact", 2, 1.0, "whole base destroyed: collapse, final detonation, debris", low=-4, high=1)
def base_falling(r, i):
    p, total = spread(r, i, 2, 2.4), 5.2
    main, tint = (1.75, 2.15)[i], (.85, 1.25)[i]
    d = main + .5
    power = np.zeros(ns(d))
    for m in (38, 45, 50):  # power chord of the base dying: D A D sliding down
        f = hz(m) * p * 2 ** (-np.clip((tt(d) - .3) / d, 0, 1) ** 1.6 * 14 / 12)
        power += supersaw(f, r, 3, 12)
    power = sweep_filter(power, glide(d, 1800, 200, .9), 1) * decay(d, 1.2, .03, .3)
    layers = [(blast(r, .7, 2.2, p, tint), .75), (norm(power), .26, .05)]
    for k in range(6):
        at = main * (1 - (1 - (k + r.random() * .7) / 6) ** 1.0) + .2
        layers.append((blast(r, r.uniform(.2, .45), 1.1, p * r.uniform(1.0, 1.5), .9),
                       .26 + .045 * k, min(at, main - .06)))
    n = ns(total - main)
    rain = crackle(total - main, r, 900 * np.exp(-np.arange(n) / SR / .9), (700, 1300, 2200, 3300), 3)
    rumble = lp(noise(n, r, -6, 40), 240) * (1 + .7 * smooth_random(n, r, 5)) \
        * decay(total - main, 1.1, .05)
    layers += [(blast(r, 1.3, total - main, p * .85, tint), 1.2, main), (rumble, .30, main), (rain, .06, main + .1),
               (metal_hit(r, 1, 92 * p, 2.4), .16, main + .02),
               (metal_hit(r, 1, 139 * p, 1.6), .08, main + r.uniform(.7, .9))]
    return space(mix(*layers), "void", .36)


@recipe("ShipLaunch", "Impact", 3, 0.42, "new ship leaving its station: clamps let go, gas, engines come up", low=-5, high=3)
def ship_launch(r, i):
    d, p, peak = 2.3, spread(r, i, 3, 5), (1.0, .8, 1.25)[i]
    n = ns(d)
    out = []
    for k, at in enumerate((0, r.uniform(.07, .11), r.uniform(.17, .24))):
        thud = shape(sine(glide(.5, 150 * p, 58 * p, .03)) * decay(.5, .07), 1.8)
        clack = bp(noise(ns(.5), r), (1250, 1700, 980)[k] * p, 1.4) * decay(.5, .016)
        out += [(thud, .8 * .75 ** k, at), (clack, .5 * .8 ** k, at)]
    gas = lp(hp(noise(n, r), 1500), 7000) * curve(d, [(0, .001), (.05, 1), (.45, .35), (1.0, .02), (d, .001)], log=True)
    rise = curve(d, [(0, .001), (peak - .7, .01), (peak, 1), (peak + .45, .6), (d, .001)], log=True)
    flutter = 1 + .35 * smooth_random(n, r, 26)
    fc = curve(d, [(0, 160 * p), (peak, 620 * p), (d, 330 * p)], log=True)
    jet = sweep_filter(noise(n, r, -3), fc, 1.0, "bp") * rise * flutter
    motor = sweep_filter(saw(fc * .16) + saw(fc * .162, .4), fc * 1.1, .8) * rise
    out += [(gas, (.22, .42, .12)[i]), (jet, (1.1, .8, 1.2)[i]), (motor, (.22, .4, .12)[i])]
    return space(shape(norm(mix(*out)), 1.2), "bay", .26)


@recipe("Weld", "Impact", 4, 0.16, "welding torch at a construction site: arc buzz and spatter", low=-10, high=6)
def weld(r, i):
    d, p = 0.75, spread(r, i, 4, 2.5)
    n = ns(d)
    length = r.uniform(.28, .5)
    env = curve(d, [(0, .001), (.012, 1), (length, .7), (length + .05, .02), (d, .001)], log=True)
    stutter = np.clip(.6 + .8 * smooth_random(n, r, 45), 0, 1)
    buzz = bp(square(curve(d, [(0, 104 * p), (d, 98 * p)])), 1900 * p, .7) * env * stutter
    arc = bp(noise(n, r), 2900 * p, 1.1) * env * stutter
    spatter = crackle(d, r, 420 * np.exp(-tt(d) / .22), (2100 * p, 3100 * p, 4300 * p), 5)
    return lp(space(shape(norm(mix((buzz, .6), (arc, .6), (spatter, .3))), 1.2), "bay", .2), 6500)


# ================================================================ interface

@recipe("UiHover", "UI", 3, 0.18, "pointer enters a button", fade=.4)
def ui_hover(r, i):
    x = glass(hz(86 + (0, 1, -2)[i]), .07, .5, .014)
    return space(x + .25 * bp(noise(len(x), r), 3200, 1.5) * decay(.07, .003), "tight", .15, .12)


@recipe("UiClick", "UI", 3, 0.40, "button pressed", fade=.4)
def ui_click(r, i):
    d, p = .12, (1, 1.06, .94)[i]
    body = sine(glide(d, 620 * p, 300 * p, .010)) * decay(d, .018)
    top = glass(hz(81) * p, d, .8, .016)
    snap = bp(noise(ns(d), r), 2600 * p, .9) * decay(d, .003)
    return space(.8 * body + .45 * top + .6 * snap, "tight", .18, .15)


@recipe("UiError", "UI", 3, 0.50, "order rejected, not enough resources, invalid placement", low=0, high=3)
def ui_error(r, i):
    d = .10 + .01 * i
    a, b = (50, 51), (49.5, 50.5)

    def buzz(notes):
        x = sum(square(const(hz(m + 12 + (0, .8, -.9)[i]), d), r.random(), (.4, .33, .46)[i]) for m in notes)
        x = sweep_filter(x, glide(d, 1500, 700, .05), .9)
        return x * decay(d, .10, .003) * np.clip((d - tt(d)) / .02, 0, 1)

    return space(mix((buzz(a), 1), (buzz(b), .95, d + .035 + .006 * i)), "tight", .20, .2)


@recipe("UnitSelect", "UI", 4, 0.42, "one unit selected")
def unit_select(r, i):
    n = [(74, 81), (74, 79), (72, 79), (76, 81)][i]
    x = mix((glass(hz(n[0]), .16, .7, .035), .7), (glass(hz(n[1]), .3, .9, .06), .8, .045),
            (bp(noise(ns(.08), r), 1500, 1) * decay(.08, .006), .3))
    return space(x, "tight", .35)


@recipe("GroupSelect", "UI", 3, 0.46, "several units selected", low=-3, high=3)
def group_select(r, i):
    notes = [(62, 69, 74, 77), (62, 69, 72, 79), (60, 67, 74, 76)][i]
    layers = [(glass(hz(m), .42, .7, .085), .6, k * .028 + r.uniform(0, .004)) for k, m in enumerate(notes)]
    layers.append((sine(glide(.2, 190, 110, .03)) * decay(.2, .05, .002), .7))
    return space(mix(*layers), "tight", .40)


@recipe("OrderMove", "UI", 4, 0.42, "move order confirmed", low=-3, high=4)
def order_move(r, i):
    a, b = [(69, 74), (67, 74), (69, 76), (65, 72)][i]
    d = .22
    air = sweep_filter(noise(ns(d), r, -2), glide(d, 500, 2400, .10), 1.6, "bp") \
        * np.sin(np.pi * np.minimum(tt(d) / d, 1)) ** 1.5
    x = mix((pluck(hz(a), .16, .5, r), .7), (pluck(hz(b), .30, .7, r), .85, .075), (air, .22))
    return space(x, "tight", .38)


@recipe("OrderAttack", "UI", 4, 0.50, "attack order confirmed", low=-5, high=5)
def order_attack(r, i):
    a, b = [(57, 50), (58, 50), (57, 51), (55, 50)][i]
    d = .15
    def stab(m, dur):
        x = supersaw(glide(dur, hz(m) * 1.12, hz(m), .012), r, 4, 14)
        return shape(sweep_filter(x, glide(dur, 3600, 600, .05), 1.2) * decay(dur, dur * .32, .002), 2)
    x = mix((stab(a, d), .8), (stab(b, .34), 1, .085), (taiko(r, 88, .7, .4), .7, .085),
            (bp(noise(ns(.1), r), 2500, .9) * decay(.1, .008), .35, .085))
    return space(x, "tight", .34)


@recipe("ChatMessage", "UI", 3, 0.35, "chat line arrives while the chat is open", fade=.35)
def chat_message(r, i):
    d, m = .14, (79, 81, 77)[i]
    x = sine(glide(d, hz(m) * .62, hz(m), .014)) * decay(d, .03, .003)
    x += .2 * sine(glide(d, hz(m) * 1.24, hz(m) * 2, .014)) * decay(d, .014, .003)
    return space(x, "tight", .22, .18)


@recipe("ChatNotify", "UI", 1, 0.60, "private or clan message, or a line while the chat is closed")
def chat_notify(r, i):
    x = mix((glass(hz(81), .5, .8, .13), .8), (glass(hz(77), .5, .6, .12), .55, .11),
            (glass(hz(84), .8, .9, .20), .8, .22))
    return space(x, "bay", .30)


# ================================================================ alerts

@recipe("AlertBaseAttack", "Alert", 1, 0.90, "own base under attack: three pulses of a tritone klaxon", low=-6, high=5)
def alert_base_attack(r, i):
    layers = []
    for k in range(3):
        for j, m in enumerate((69, 63)):
            d = .15
            x = .7 * supersaw(const(hz(m), d), r, 4, 12) + .4 * square(const(hz(m - 12), d))
            x = sweep_filter(x, glide(d, 3400, 1500, .06), 1.0)
            x *= decay(d, .25, .004) * np.clip((d - tt(d)) / .025, 0, 1)
            layers.append((shape(norm(x), 1.6), .8, k * .46 + j * .165))
        layers.append((taiko(r, 70, .8, .5), .6, k * .46))
    return space(mix(*layers), "bay", .26)


@recipe("AlertUnitReady", "Alert", 1, 0.55, "a unit left the shipyard: quick bright rise")
def alert_unit_ready(r, i):
    x = mix((glass(hz(69), .4, .9, .09), .6), (glass(hz(74), .4, .9, .10), .7, .085),
            (glass(hz(81), 1.0, 1.0, .24), .9, .17), (pluck(hz(62), .5, .6, r), .5, .17))
    return space(x, "bay", .28)


@recipe("AlertConstruction", "Alert", 1, 0.65, "building finished: docking clunk, then a warm chord", low=-4, high=5)
def alert_construction(r, i):
    clunk = metal_hit(r, 1, 128, .5) * decay(.5, .10) + shape(sine(glide(.5, 150, 62, .02)) * decay(.5, .07), 2)
    layers = [(clunk, .55), (bp(noise(ns(.16), r, -2), 1400, 1.2) * decay(.16, .05, .03), .3, .06)]
    for k, m in enumerate((50, 57, 62, 66, 69)):
        layers.append((brass(hz(m), .55, r, .6, .02, .5), .24, .17 + k * .022))
        layers.append((glass(hz(m + 12), 1.1, .6, .28), .17, .17 + k * .045))
    return space(mix(*layers), "bay", .32)


@recipe("AlertBaseCaptured", "Alert", 1, 0.85, "a base was captured: rising major fanfare", low=-4, high=6)
def alert_base_captured(r, i):
    layers = [(taiko(r, 74, .9, 1.0), .7), (taiko(r, 74, 1, 1.4), .8, .48)]
    for m, at, d in ((57, 0, .14), (62, .16, .14), (66, .32, .14)):
        layers += [(brass(hz(m), d, r, 1.0, .012, .10), .5, at), (brass(hz(m + 12), d, r, .7, .012, .10), .2, at)]
    for m in (50, 57, 62, 66, 69, 74):
        layers.append((brass(hz(m), .85, r, 1.05, .02, .55), .26, .48))
    layers += [(glass(hz(m), 1.2, .8, .35), .12, .48 + k * .06) for k, m in enumerate((74, 78, 81, 86))]
    return space(mix(*layers), "void", .26)


@recipe("AlertBaseLost", "Alert", 1, 0.90, "own base lost: falling minor line that sinks at the end", low=-3, high=4)
def alert_base_lost(r, i):
    layers = [(blast(r, .5, 1.5, .9, .5), .40)]
    for m, at, d, bend in ((65, .0, .26, 0), (64, .32, .26, 0), (58, .64, 1.0, -2.2)):
        layers += [(brass(hz(m), d, r, .75, .02, .3, bend), .5, at),
                   (brass(hz(m - 12), d, r, .7, .02, .3, bend), .4, at)]
    layers += [(brass(hz(43), 1.0, r, .9, .03, .4, -2.2), .45, .64), (taiko(r, 55, 1, 1.6), .8, .64)]
    return space(mix(*layers), "void", .28)


@recipe("AlertLowResources", "Alert", 1, 0.60, "resources running out: two dull hollow knocks, repeated", low=0, high=3)
def alert_low_resources(r, i):
    def knock(m):
        f = hz(m)
        x = modal(.3, [f, f * 2.76, f * 5.1], [.075, .03, .012], [1, .28, .08], r, .001)
        return x + .35 * sweep_filter(square(const(f, .3), 0, .5), glide(.3, 1200, 300, .04), 1) * decay(.3, .06)
    x = mix((knock(65), 1), (knock(60), .9, .13), (knock(65), .8, .42), (knock(60), .75, .55))
    return space(x, "tight", .32)


@recipe("AlertMatchStart", "Alert", 1, 0.90, "match begins: drum hit, swell, open horn fifth", low=-4, high=6)
def alert_match_start(r, i):
    d = 1.15
    rise = sweep_filter(noise(ns(d), r, -3), glide(d, 300, 5200, .9), 1.0, "bp") * (tt(d) / d) ** 2.2 \
        * np.clip((d - tt(d)) / .02, 0, 1)
    swell = supersaw(const(hz(50), d), r, 5, 14) + supersaw(const(hz(57), d), r, 5, 14)
    swell = sweep_filter(swell, 200 + 2200 * (tt(d) / d) ** 2, .9) * (.12 + .88 * (tt(d) / d) ** 1.5) \
        * np.minimum(tt(d) / .01, 1) * np.clip((d - tt(d)) / .03, 0, 1)
    layers = [(taiko(r, 62, .9, 1.4), .85), (rise, .5), (swell, .22),
              (taiko(r, 80, .6, .6), .4, .86), (taiko(r, 80, .7, .6), .5, 1.0),
              (taiko(r, 54, 1, 1.8), 1.0, d), (blast(r, .55, 1.6, .8, .6), .40, d)]
    for m in (38, 50, 57, 62, 69, 74):
        layers.append((brass(hz(m), 1.1, r, 1.0, .03, .8), .27, d))
    return space(mix(*layers), "void", .28)


@recipe("AlertVictory", "Alert", 1, 1.0, "match won: fanfare from B flat over C to D major", low=-4, high=6)
def alert_victory(r, i):
    layers = []
    b = .30
    chords = [(0, 1.7, (46, 53, 58, 62, 65)), (2 * b * 1, 0, ()), (4 * b, 1.7, (48, 55, 60, 64, 67)),
              (8 * b, 5.0, (38, 50, 57, 62, 66, 69))]
    for at, beats, notes in chords:
        for m in notes:
            layers.append((brass(hz(m), beats * 2 * b, r, .9, .03, .3 if beats < 3 else 1.2), .20, at))
        if notes:
            layers.append((taiko(r, 66, 1, 1.4), .8, at))
    tune = [(70, 0, 1.4), (70, 1.5, .4), (74, 2, 1.8), (72, 4, 1.4), (72, 5.5, .4), (76, 6, 1.8), (78, 8, 1.8),
            (81, 10, 7)]
    for m, at, d in tune:
        layers += [(brass(hz(m), d * b, r, 1.15, .015, .22 if d < 3 else 1.1), .42, at * b)]
    layers += [(taiko(r, 82, .6 + .1 * k, .7), .45, (6.5 + k * .5) * b) for k in range(3)]
    layers.append((taiko(r, 52, 1, 1.8), .8, 10 * b))
    layers += [(glass(hz(m), 1.8, .8, .5), .10, 8 * b + k * b / 2)
               for k, m in enumerate((74, 78, 81, 86, 81, 86, 90, 93))]
    return space(mix(*layers), "void", .30)


@recipe("AlertDefeat", "Alert", 1, 0.95, "match lost: slow descent into a low D minor", low=-3, high=4)
def alert_defeat(r, i):
    layers = [(taiko(r, 54, .8, 1.8), .7), (taiko(r, 50, .9, 1.8), .8, 2.7), (taiko(r, 48, .6, 1.6), .5, 3.5)]
    for at, d, notes, bend in ((0, 1.2, (50, 57, 62, 65), 0), (1.35, 1.2, (46, 53, 58, 62), 0),
                               (2.7, 1.9, (38, 45, 50, 53), -.6)):
        for m in notes:
            layers.append((brass(hz(m), d, r, .55, .12, .7, bend), .24, at))
    for m, at, d in ((69, 0, .9), (67, .9, .4), (65, 1.35, .9), (64, 2.25, .4), (62, 2.7, 2.0)):
        layers += [(felt(hz(m), d, .8, r), .65, at), (brass(hz(m - 12), d, r, .7, .05, .4), .26, at)]
    return space(mix(*layers), "void", .34)


# ================================================================ loops
# Every tone completes a whole number of cycles in the loop and the noise is periodic.

def cyc(f, d):
    """Nearest frequency that fits a whole number of cycles into d seconds."""
    return round(f * d) / d


def tone(f, d, r):
    return np.sin(TAU * (cyc(f, d) * tt(d) + r.random()))


def lfo(cycles, d, r):
    return np.sin(TAU * (cycles * tt(d) / d + r.random()))


def ring(x, name, wet):
    """Circular reverb."""
    from dsp import circular_convolve, impulse
    ir = impulse(name)
    return x + wet * circular_convolve(x, ir[:len(x)])


@recipe("LoopEngineSmall", "Loop", 1, 0.25, "engine of small ships; pitch 0.9-1.2 with speed", low=-6, high=5)
def loop_engine_small(r, i):
    d = 4.0
    n = ns(d)
    x = np.zeros(n)
    for k in range(1, 15):
        x += tone(98 * k * (1 + .0006 * k), d, r) * k ** -.95 * (1 + .25 * lfo(r.integers(2, 9), d, r))
    turbine = sum(tone(f, d, r) * a for f, a in ((742, .5), (749, .4), (1113, .22), (1484, .10)))
    air = bp(np.tile(noise(n, r, -1), 2), 1300, .8)[n:] * (1 + .25 * smooth_random(n, r, 6))
    low = noise(n, r, -6, 60)
    return ring(.5 * x + .22 * turbine + .55 * air + .25 * low, "tight", .3)


@recipe("LoopEngineLarge", "Loop", 1, 0.40, "engine of frigates and capital ships; pitch 0.85-1.1 with speed", low=-3, high=4)
def loop_engine_large(r, i):
    d = 6.0
    n = ns(d)
    x = np.zeros(n)
    for k in range(1, 13):
        for det in (0, .34):
            x += tone(43.5 * k + det * k ** .5, d, r) * k ** -.8 * (.35 if k == 1 else 1)
    x *= 1 + .22 * lfo(4, d, r) + .10 * lfo(9, d, r)
    throb = np.tile(noise(n, r, -4, 45), 2)
    throb = lp(throb, 420)[n:] * (1 + .35 * lfo(12, d, r) + .3 * smooth_random(n, r, 4))
    air = bp(np.tile(noise(n, r, -2), 2), 620, .7)[n:] * (1 + .3 * lfo(2, d, r))
    whine = tone(392, d, r) * .5 + tone(394, d, r) * .5
    return ring(.42 * x + .5 * throb + .32 * air + .10 * whine, "bay", .35)


@recipe("LoopCapture", "Loop", 1, 0.45, "base capture in progress: pulsing signal, 120 pulses a minute", low=-6, high=6)
def loop_capture(r, i):
    d, step = 4.0, .25
    n = ns(d)
    x = np.zeros(2 * n)
    for k in range(16):
        m = (50, 57, 62, 57)[k % 4]
        note = pluck(hz(m), .24, .35 + .35 * (k % 8) / 7, r) * (1 if k % 2 == 0 else .55)
        high = glass(hz((74, 77, 81, 77)[(k // 2) % 4]), .3, .5, .07) * (.30 if k % 2 == 0 else 0)
        s = ns(k * step)
        x[s:s + len(note)] += note
        x[s:s + len(high)] += high
    x = x[:n] + x[n:]
    bed = sum(tone(hz(m) + o, d, r) for m, o in ((38, 0), (38, .5), (45, 0), (50, .25)))
    pulse = .55 + .45 * np.cos(TAU * 2 * tt(d))
    field = bp(np.tile(noise(n, r, -2), 2), 900, 2)[n:] * pulse
    return ring(.9 * x + .10 * bed * (.7 + .3 * pulse) + .13 * field, "bay", .35)


@recipe("LoopBaseAmbience", "Loop", 1, 0.30, "background of a base: ventilation, transformers, far-off work", low=-6, high=5)
def loop_base_ambience(r, i):
    d = 10.0
    n = ns(d)
    vent = lp(np.tile(noise(n, r, -4, 50), 2), 900)[n:] * (1 + .18 * lfo(3, d, r) + .12 * lfo(7, d, r))
    hum = sum(tone(f, d, r) * a * (1 + .3 * lfo(c, d, r))
              for f, a, c in ((55, .8, 2), (110, .7, 3), (110.3, .5, 1), (165, .35, 4), (220, .28, 5), (330, .12, 3)))
    far = np.zeros(3 * n)
    for at in (1.3, 3.05, 5.9, 7.6):
        h = lp(metal_hit(r, 1, r.uniform(150, 260), 1.8), 1100) * r.uniform(.5, 1)
        far[ns(at):ns(at) + len(h)] += h
    for at in (2.2, 4.7, 8.5):
        for k in range(3):
            g = glass(hz(r.choice([74, 77, 81, 86])), .2, .4, .03) * .16
            s = ns(at + k * .11)
            far[s:s + len(g)] += g
    far = far[:n] + far[n:2 * n]
    return ring(.55 * vent + .16 * hum, "bay", .2) + ring(far, "void", 1.6) * .16


@recipe("LoopRepairBeam", "Loop", 1, 0.35, "repair beam: shimmering tone with welding sparks", low=-9, high=8)
def loop_repair(r, i):
    d = 4.0
    n = ns(d)
    t = tt(d)
    x = np.zeros(n)
    for m, a, c in ((62, .7, 22), (69, .8, 26), (74, .55, 30), (78, .30, 34), (81, .22, 38)):
        f = cyc(hz(m), d)
        x += a * np.sin(TAU * f * t + 2.2 * np.sin(TAU * c * t / d) + r.uniform(0, 6)) \
            * (1 + .35 * lfo(r.integers(3, 12), d, r))
    shimmer = x * (1 + .4 * np.sin(TAU * 14 * t))
    beam = bp(np.tile(noise(n, r, -1), 2), 2100, 1.4)[n:] * (.7 + .3 * np.sin(TAU * 28 * t))
    rate = 26 * np.maximum(0, smooth_random(n, r, 2.2) + .15) * 3
    sparks = np.tile(np.where(r.random(n) < rate / SR, r.exponential(1, n), 0), 2)
    sparks = (bp(sparks, 2700, 6) + bp(sparks, 4300, 6))[n:] * 14
    low = tone(hz(38), d, r) + .6 * tone(hz(50), d, r)
    return ring(.42 * shimmer + .20 * beam + .26 * sparks + .30 * low, "bay", .4)
