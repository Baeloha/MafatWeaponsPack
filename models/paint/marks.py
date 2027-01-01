"""The markings of each weapon. Sizes in metres, angles in degrees (0 = right side, 90 = top)."""
from atlas import *
from stage import TMP


def fin(name, span, chord, lines=(), words='NO STEP', col=BLACK, size=.022, at=.5, y=-.25, root=0.):
    a = Atlas(root, span, 1, 1400, flat=chord)
    for x in lines: a.seam(x, .003, -chord / 2, chord / 2)
    a.text(words, span * at, chord * y, size, col, 'small')
    return a.save(TMP / name)


def mpb(glide):
    a = Atlas(-1.95, 2.0, .272); nm = 'MPB-1000G' if glide else 'MPB-1000'
    c = -.03 if glide else .10; a.both(nm, c, 10, .125, YELLOW, 'stencil')
    a.both('BOMB GUIDED 1000 KG  HE', c, -14, .032, YELLOW); a.both('LOT MWP-27-014   SER 0%d   DATE 01/27' % (451 if glide else 147), c, -22.5, .022, YELLOW)
    a.hazard(.66, 10, .15); a.hazard(.66, 170, .15)
    for d in (62, 118): a.text('LIFT HERE', .381, d, .026, WHITE); a.text('LIFT HERE', -.381, d, .026, WHITE); a.centre(0, d, .065, YELLOW)
    for y in (.381, -.381): a.both('▲'.replace('▲', ''), y, 50, .01); a.rough(y - .10, y + .10, 62, 118, 210)
    for d in (50, 130):
        for y in (.381, -.381): a.arrow(y, d, .05, WHITE, 90 if d < 90 else 270)
    for y in (-.42, .30): a.seam(y, .003)
    a.rough(.80, 1.12, k=120); a.rough(-.9, -.75, k=130)
    # tail kit
    for d in (0, 180): a.panel(-1.26, -.98, d - 17, d + 17); a.panel(-1.80, -1.42, d - 12, d + 12)
    a.screws(-.90, 16); a.screws(-1.335, 16, 11); a.both('TAIL KIT  TK-7G', -1.12, -25, .026, BLACK); a.both('DO NOT LIFT\nBY FINS', -1.12, 30, .026, RED)
    for d in (0, 180): a.arrow(-1.60, d + 24, .06, BLACK, 180)
    a.caution(-.60, 2, .085); a.caution(-.60, 178, .085); a.both('CAUTION\nFINS SPRING OPEN', -.60, -14, .020, YELLOW)
    a.soot(-1.95, -1.55, .35)
    # nose kit
    a.screws(1.155, 12)
    if glide:
        for d in (0, 180): a.panel(1.33, 1.56, d - 16, d + 16)
        a.screws(1.68, 12, 15); a.both('SEEKER  DO NOT TOUCH GLASS', 1.45, 30, .020, BLACK); a.both('GCU', 1.19, 5, .035, BLACK)
    else: a.both('REMOVE COVER\nBEFORE FLIGHT', 1.26, 0, .024, RED); a.caution(1.27, 24, .05); a.caution(1.27, 156, .05)
    return a.save(TMP / nm)


def popeye(kind):
    he = kind == 'HE'; ink = BLACK if he else WHITE; a = Atlas(-2.14, 2.14, .31)
    a.both('POPEYE-' + kind, .11, 25, .088, ink, 'stencil'); a.both('MISSILE GUIDED AIR TO GROUND', .11, 14, .024, ink); a.both('SER 0%d   WT 1125 KG   CONTRACT MWP-0419' % (208 if he else 316), .05, -23, .024, ink)
    a.hazard(.86, 26, .14); a.hazard(.86, 154, .14); a.both('WARHEAD ' + ('BLAST 340 KG' if he else 'PENETRATOR 350 KG'), .86, -27, .030, ink)
    for d in (0, 180): a.panel(1.28, 1.50, d + 17, d + 47); a.panel(-1.62, -1.40, d - 5, d + 30)
    a.panel(.72, 1.0, 76, 104)
    for y in (1.19, 1.25, .65, .59, -.15, -.21, -1.27, -1.33): a.screws(y, 20, 9 if y > 0 else 0)
    for y in (.38, -.38):
        a.rough(y - .12, y + .12, 65, 115, 220); [a.text('HOIST POINT', y, d, .024, ink) for d in (68, 112)]; [a.arrow(y, d, .05, YELLOW, 90 if d < 90 else 270) for d in (58, 122)]
    a.both('ROCKET MOTOR\nDO NOT HEAT', -1.10, 22, .030, ink); a.caution(-1.46, 48, .09); a.caution(-1.46, 132, .09)
    a.both('NO PUSH', 1.55, -20, .028, ink); a.both('SEEKER GLASS  KEEP COVERED', 1.55, 0, .020, RED if he else WHITE); [a.centre(-.06, d, .07, ink) for d in (52, 128)]
    a.both('DATA LINK', -1.90, -45, .022, ink); a.soot(-2.14, -1.55, .8)
    return a.save(TMP / ('pop' + kind))


def derby():
    a = Atlas(-2.55, 2.55, .115, 1500)
    a.both('DERBY-LR', .05, 12, .064, BLACK, 'stencil'); a.both('MISSILE GUIDED AIR TO AIR   SER 0092', .05, -20, .018, BLACK)
    a.both('ROCKET MOTOR  STAGE 2', -.72, 30, .024, WHITE); a.both('ROCKET MOTOR  STAGE 1', -1.30, 30, .024, WHITE); a.both('CAUTION  MOTOR LOADED', -1.30, 8, .016, YELLOW)
    a.hazard(.66, 0, .075, '1.1'); a.hazard(.66, 180, .075, '1.1'); a.hazard(-1.02, 0, .075, '1.3'); a.hazard(-1.02, 180, .075, '1.3')
    for d in (0, 180): a.panel(1.16, 1.32, d - 24, d + 24, .0032, .05); a.panel(.90, 1.02, d - 24, d + 24, .0032, .05); a.panel(1.42, 1.56, d + 20, d + 58, .0032, .05)
    for y in (1.335, 1.385, .815, .865, .435, .485, -.155, -.205, -1.675, -1.725): a.screws(y, 12, 0, .0032)
    a.both('RADOME  NO PUSH', 1.82, 0, .020, BLACK); [a.arrow(1.62, d, .035, WHITE, 0) for d in (0, 180)]; a.both('NO LIFT', 1.62, -22, .018, WHITE)
    for y in (-.75, .05, 1.45): a.rough(y - .07, y + .07, 55, 125, 220)
    for d in (58, 122): a.text('HOIST', -.75, d, .016, WHITE); a.text('HOIST', .05, d, .016, WHITE); a.arrow(-.62, d, .028, YELLOW, 180); a.centre(-.35, d, .035, WHITE)
    a.rough(1.68, 1.78, k=150); a.soot(-2.55, -2.1, .9); a.caution(-1.90, 0, .055); a.caution(-1.90, 180, .055)
    return a.save(TMP / 'derby')


def dragon():
    a = Atlas(-2.02, 2.02, .175, 1500)
    a.both('DRAGON', -.30, 12, .095, BLACK, 'stencil'); a.both('CRUISE MISSILE   SER 0%d   MWP-27' % 731, -.30, -13, .020, BLACK); a.hazard(.55, 0, .10); a.hazard(.55, 180, .10); a.both('WARHEAD', .55, -25, .022, BLACK)
    for d in (0, 180): a.panel(1.14, 1.38, d - 20, d + 22, .0038, .06); a.panel(-.88, -.66, d + 14 if d == 0 else d - 50, d + 50 if d == 0 else d - 14, .0038, .06); a.panel(-1.56, -1.32, d - 20, d + 20, .0038, .06)
    for y in (.735, .785, .32, -.60, -1.10, -1.90): a.seam(y, .0028) if y not in (.735, .785) else None; a.screws(y + .02, 14, 0, .0035)
    a.run(-1.05, .30, -52); a.run(-1.05, .30, 232); a.both('FUEL', .18, 34, .020, BLACK); [a.shape(lambda g, n: g.ellipse([.08 * n, .08 * n, .92 * n, .92 * n], outline=(*RED, 255), width=int(.14 * n)), .045, .18, d) for d in (18, 162)]
    a.caution(1.45 + .05, 2, .075); a.caution(1.50, 178, .075); a.both('SEEKER WINDOW\nNO TOUCH', 1.62, 2, .018, RED); a.both('ENGINE INTAKE\nKEEP CLEAR', -.97, -30, .022, RED); [a.arrow(-.82, d, .045, RED, 180) for d in (-30, 210)]
    a.both('NO LIFT', -1.72, 0, .022, BLACK); a.both('LIFT HERE', -.10 + .95, -35, .018, BLACK); a.soot(-2.02, -1.6, .8); a.rough(.1, .4, 40, 140, 200)
    return a.save(TMP / 'dragon')


def lm50():
    a = Atlas(-.85, .78, .085, 2400)
    a.both('LM-50', .10, 12, .050, BLACK, 'stencil'); a.both('HORNET   SER 0%d' % 288, .10, -20, .014, BLACK); a.hazard(.40, 0, .052); a.hazard(.40, 180, .052); a.both('CAMERA\nDO NOT TOUCH', .605, 0, .0095, RED)
    for d in (0, 180): a.panel(-.20, -.06, d - 24, d + 24, .0025, .04); a.panel(-.48, -.30, d - 26, d + 26, .0025, .045)
    for y in (-.505, -.035, .235, .30, .55): a.screws(y, 10, 0, .0025)
    a.both('BATTERY', -.39, 35, .012, BLACK); a.both('WING UNLOCK', .33, -38, .011, RED); a.caution(-.60, 0, .04); a.caution(-.60, 180, .04); a.both('PROPELLER', -.68, 0, .012, RED); a.soot(-.85, -.62, .5)
    return a.save(TMP / 'lm50')


def firefly():
    a = Atlas(-.84, .84, .076, 2400)
    a.both('FIREFLY', -.20, 14, .042, BLACK, 'stencil'); a.both('FLARE ILLUMINATING   SER 0%d' % 517, -.20, -20, .013, BLACK); a.hazard(.095 - .04, 0, .046, '1.3'); a.hazard(.055, 180, .046, '1.3')
    a.both('NOSE OPENS IN FLIGHT', .47, 0, .0135, RED); a.caution(.47, 34, .034); a.caution(.47, 146, .034); [a.arrow(.60, d, .03, RED, 0) for d in (0, 180)]
    for y in (-.425, -.455, .035, .285, .32): a.screws(y, 10, 0, .0024)
    for d in (0, 180): a.panel(-.60 + .02, -.48, d - 24, d + 24, .0024, .04)
    a.both('ROCKET MOTOR', -.64, 2, .012, BLACK); a.soot(-.84, -.5, .95); a.both('NO PUSH', .69, 0, .010, BLACK)
    return a.save(TMP / 'firefly')


def chandelier():
    a = Atlas(-1.16, 1.16, .15, 1700)
    a.both('CHANDELIER', .02 - .05, 16, .062, BLACK, 'stencil'); a.both('BOMB ILLUMINATING   3 FLARES   SER 0%d' % 64, -.05, -7, .020, BLACK); a.hazard(.30, 8, .085, '1.3'); a.hazard(.30, 172, .085, '1.3')
    for y in (-.235, -.20, .155, .19): a.screws(y, 14, 0, .0036)
    a.both('SHELL SPLITS OPEN\nKEEP CLEAR', -.42, 8, .020, RED); a.caution(-.42, 36, .055); a.caution(-.42, 144, .055)
    for y in (.178, -.178): a.rough(y - .07, y + .07, 62, 118, 210); [a.text('LIFT', y, d, .018, BLACK) for d in (66, 114)]; [a.arrow(y, d, .035, BLACK, 90 if d < 90 else 270) for d in (54, 126)]
    a.screws(.60, 14, 0, .0036); a.both('FUZE  SET BEFORE FLIGHT', .72, 0, .018, RED); a.screws(-.69, 12, 0, .0034); a.both('NO STEP', .88, 0, .016, BLACK); a.soot(-1.16, -.8, .35)
    return a.save(TMP / 'chand')


def caracal():
    a = Atlas(-1.12, .7, .18, 1500)
    a.both('CARACAL', -.37, -24, .06, BLACK, 'stencil'); a.both('TARGETING POD   SER 0%d' % 23, -.37, -37, .018, BLACK); a.both('SENSOR HEAD\nNO HANDHOLD', .46, 0, .018, RED); a.both('LASER', .46, 26, .024, BLACK); a.caution(.46, 44, .06); a.caution(.46, 136, .06)
    for y in (-.595, -.64, -.095, -.14, .36, .325): a.screws(y, 14, 6, .004)
    for d in (0, 180): a.panel(-.78, -.66, d - 18, d + 18, .004, .06)
    a.both('COOLANT\nAIR OUT', -.90, 0, .018, BLACK); [a.arrow(-.99, d, .04, BLACK, 180) for d in (0, 180)]; a.both('GROUND HERE', -.72, 36, .014, BLACK); a.rough(-.25, .25, 60, 120, 200); a.soot(-1.12, -.9, .3)
    return a.save(TMP / 'caracal')
