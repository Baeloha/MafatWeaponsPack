"""Which paint each exported part gets. dress() returns the name of its texture set, or None for plain colours (parachutes)."""
import math, bpy, worn, marks
from marks import fin, Atlas, BLACK, WHITE, RED, YELLOW, TMP
SIZE = {'mpb1000': 3072, 'mpb1000g': 3072, 'popeye_he': 3072, 'popeye_bb': 3072, 'dragon': 3072, 'derby': 3072}


def weights(group, obs): pass


def sign(name, w, h, loc, rot, draw, p):
    a = Atlas(-w / 2, w / 2, 1, 1400, flat=h); draw(a); a.save(TMP / name); me = bpy.data.meshes.new('sign'); me.from_pydata([(-w / 2, -h / 2, 0), (w / 2, -h / 2, 0), (w / 2, h / 2, 0), (-w / 2, h / 2, 0)], [], [(0, 1, 2, 3)]); o = bpy.data.objects.new('sign', me); bpy.context.collection.objects.link(o)
    o.location = loc; o.rotation_euler = [math.radians(q) for q in rot]; o.parent = p; k = 'sg_' + name; m = bpy.data.materials.get(k)
    if not m: m = bpy.data.materials.new(k); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.21, .235, .165, 1)
    me.materials.append(worn.paint(m, a, .6, tag=name))


def signs(p):
    import dragon
    def warn(a): a.block(-.6, .6, -.06, .06, (40, 44, 34)); a.stripes(-.6, -.36, -.06, .06); a.stripes(.36, .6, -.06, .06); a.text('CAUTION  STAND CLEAR', 0, 0, .038, YELLOW, 'stencil')
    def data(a): a.block(-.3, .3, -.1, .1, (40, 44, 34)); a.frame(-.285, .285, -.085, .085, WHITE); a.text('DRAGON PALLET  6 MISSILES\nMAX LOAD 8000 KG   SER 0014', 0, .005, .026, WHITE)
    def fwd(s):
        def f(a): a.block(-.25, .25, -.07, .07, (40, 44, 34)); a.arrow(.17 * s, 0, .12, YELLOW, 0 if s > 0 else 180); a.text('FORWARD', -.06 * s, 0, .04, YELLOW, 'stencil')
        return f
    for s in (1, -1):
        r = (90, 0, 90 * s); x = 1.255 * s
        sign('warn', 1.2, .12, (x, 0, dragon.CELL_Z + .06 - .11), r, warn, p); sign('data', .6, .2, (x, 1.28, .02), r, data, p); sign(f'fwd{s}', .5, .14, (x, -1.35, .02), r, fwd(s), p)


def dress(weapon, root, i):
    n = root.name.split('.')[0]; A = worn.apply
    if 'anopy' in n: return None
    if weapon == 'mpb':
        fins = {'tailfin': fin('mf', .50, .8, (.25,), 'NO STEP', BLACK, .024, .72, -.15, .15), 'nosefin': fin('mn', .36, .5, (), 'NO LIFT', BLACK, .018, .74, -.2, .15), 'wing': fin('mw', 1.5, .6, (.2, 1.1), 'NO STEP', BLACK, .03, .5, 0)}
        g = n != 'MPB1000'; A(root, None if n.startswith('Wing') else cached('mpb%d' % g, lambda: marks.mpb(g)), fins, .272); return 'mpb1000g' if g else 'mpb1000'
    if weapon == 'popeye':
        k = n[-2:]; c = BLACK if k == 'HE' else WHITE
        A(root, marks.popeye(k), {'wing': fin('pw' + k, .55, 1.3, (.12, .36), 'NO STEP', c, .034, .45, -.10), 'tail': fin('pt' + k, .36, .6, (.08,), 'NO LIFT', c, .022, .5, -.1)}, .31); return 'popeye_' + k.lower()
    if weapon == 'derby': A(root, marks.derby(), {'tail': fin('dt', .36, .8, (.07,), 'NO STEP', WHITE, .020, .5, -.1), 'front': fin('df', .32, .6, (), 'NO LIFT', WHITE, .016, .45, -.05)}, .115); return 'derby'
    if weapon == 'dragon':
        if n == 'Pallet': A(root, None, {}, .27); signs(root); return 'pallet'
        A(root, None if n.startswith('Wing') else marks.dragon(), {'tail': fin('rt', .42, .6, (), 'NO STEP', BLACK, .018, .72, -.15, .12)}, .175); return 'dragon'
    if weapon == 'lm50':
        pod = 'Pod' in n; panel = n in ('blade', 'main_wing', 'tail_wing'); fins = {'main_wing': fin('hw', .75, .2, (.10,), 'NO STEP', YELLOW, .014, .5, 0), 'tail_wing': fin('hq', .5, .2, (), 'NO LIFT', YELLOW, .010, .5, 0)}
        A(root, None if pod or panel else cached('lm', marks.lm50), fins, .146 if pod else .085); return 'lm50'
    if weapon == 'firefly': A(root, None if n in ('Rack', 'Canister') else cached('ff', marks.firefly), {'tail': fin('fq', .13, .3, (), 'NO LIFT', WHITE, .010, .55, -.05)}, .09 if n == 'Rack' else .076); return 'firefly'
    if weapon == 'chandelier': A(root, None if n == 'Canister' else cached('ch', marks.chandelier), {'plate': fin('cp', .14, .3, (), 'NO STEP', WHITE, .014, .5, 0)}, .15); return 'chandelier'
    if weapon == 'caracal':
        import caracal; A(root, marks.caracal() if n == 'Body' else None, {}, .18, frame=(0, 0, caracal.DROP)); return 'caracal'
    raise ValueError(weapon)


_c = {}
def cached(k, f): return _c.setdefault(k, None) or _c.update({k: f()}) or _c[k]
