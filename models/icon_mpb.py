"""Loadout icons for the MPB-1000 and MPB-1000G, 512x256 like the game's: white lines on black, nose left.
usage: python icon_mpb.py OUTDIR   (needs Pillow). Original drawings, same outline as mpb.py.
A = from the side, B = from above, where the glide version shows its open wings."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

S, K, W = 8, 118.0, 2.0   # oversampling, pixels per metre, line width
BODY = [(-0.86, .262), (-0.42, .272), (0.30, .272), (0.60, .264), (0.86, .240), (1.10, .194)]
TAIL = [(-1.92, .178), (-1.82, .196), (-1.10, .243), (-0.90, .254), (-0.86, .262)]
NOSE = {False: [(1.13, .20), (1.30, .152), (1.445, .107)], True: [(1.13, .208), (1.52, .188), (1.66, .178), (1.735, .164)]}
GLASS = {False: (1.445, .086, .09), True: (1.735, .150, .16)}


def draw(glide, top, dest):
    im = Image.new('L', (512 * S, 256 * S), 0)
    d = ImageDraw.Draw(im)
    mid = (1.91 - 1.92) / 2 if glide else (1.54 - 1.92) / 2
    k = K * (0.86 if glide and top else 1)

    def line(pts, w=W, fill=None, closed=False):
        p = [((256 - (y - mid) * k) * S, (128 - z * k) * S) for y, z in pts]
        if fill is not None:
            d.polygon(p, fill=fill)
        if closed:
            p = p + p[:2]
        d.line(p, fill=255, width=round(w * S), joint='curve')

    def both(pts, **a):
        for q in (1, -1):
            line([(y, q * z) for y, z in pts], **a)
    if glide and top:
        t = math.tan(math.radians(14))
        both([(0.46, .22), (0.46 - 1.10 * t, 1.12), (0.32 - 1.10 * t, 1.12), (0.24, .22)], fill=0, closed=True)
    if glide and not top:                      # wing kit under the body
        line([(0.36, -.355), (-1.00, -.355), (-1.00, -.335), (0.36, -.335)], w=1.6, fill=0, closed=True)
        line([(0.66, -.22), (0.52, -.335), (-0.66, -.335), (-0.82, -.22)], fill=0, closed=True)
    rows = TAIL + BODY + NOSE[glide]
    line(rows + [(y, -r) for y, r in reversed(rows)], fill=0, closed=True)
    y0, r0, l = GLASS[glide]
    line([(y0 + l * math.sin(a), r0 * math.cos(a)) for a in (math.pi * i / 24 for i in range(25))], fill=255, closed=True)
    line([(0.94, .222), (0.94, -.222), (0.84, -.243), (0.84, .243)], fill=255, closed=True)   # yellow band
    for y, r in ((1.115, .20), (-0.86, .262)):
        line([(y, r), (y, -r)])
    both([(-1.36, .14), (-1.62, .40), (-1.88, .40), (-1.86, .14)], fill=0, closed=True)
    if glide:
        both([(1.55, .10), (1.42, .30), (1.27, .30), (1.25, .10)], fill=0, closed=True)
        for y in (0.49, -0.56):
            line([(y - .03, .27), (y - .03, -.27)], w=1.6)
            line([(y + .03, .27), (y + .03, -.27)], w=1.6)
    if top:
        for y in (0.381, -0.381):
            line([(y + .06, .035), (y + .06, -.035), (y - .06, -.035), (y - .06, .035)], fill=255, closed=True)
    else:
        for y in (0.30, -0.381) if glide else (0.381, -0.381):
            line([(y + .035, .272), (y + .035, .33), (y - .035, .33), (y - .035, .272)], fill=255, closed=True)
    im = im.resize((512, 256), Image.LANCZOS)
    Image.merge('RGBA', (im, im, im, Image.new('L', im.size, 255))).save(dest)


if __name__ == '__main__':
    for glide, name in ((False, 'MPB-1000'), (True, 'MPB-1000G')):
        for top, style in ((False, 'A'), (True, 'B')):
            draw(glide, top, Path(sys.argv[1]) / f'{name}_{style}.png')
