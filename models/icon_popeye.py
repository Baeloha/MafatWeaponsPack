"""Weapon icons for both Popeyes, 512x256 like the game's: side view, nose left, white lines on black.
usage: python icon_popeye.py OUTDIR   (needs Pillow). Original drawings, same outline as popeye.py."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

S, K, W = 8, 110.0, 2.0  # oversampling, pixels per metre, line width
R, END, TIP = 0.31, -2.00, 2.12
REAR = ((END, 0.268), (-1.93, 0.288), (-1.80, 0.296), (-1.30, 0.299), (-1.18, R), (0.62, R))
NOSE = {
    'HE': ((1.00, 0.309), (1.25, 0.303), (1.45, 0.292), (1.62, 0.275), (1.76, 0.253), (1.86, 0.231)),
    'BB': ((0.90, 0.307), (1.15, 0.295), (1.38, 0.271), (1.58, 0.235), (1.76, 0.186), (1.88, 0.143), (1.96, 0.108)),
}


def draw(kind, dest):
    im = Image.new('L', (512 * S, 256 * S), 0)
    d = ImageDraw.Draw(im)

    def line(pts, w=W, fill=None, closed=False):
        p = [((256 - y * K) * S, (128 - z * K) * S) for y, z in pts]
        if fill is not None:
            d.polygon(p, fill=fill)
        if closed:
            p = p + p[:2]
        d.line(p, fill=255, width=round(w * S), joint='curve')

    he = kind == 'HE'
    half = (1.62 if he else 1.44) / 2 * math.sin(math.radians(45))
    tip = 0.30 if he else 0.42
    line([(END + 0.02, -0.02), (-2.09, -0.05), (-2.12, -0.13), (-2.09, -0.21), (END + 0.02, -0.24)], fill=0)
    line([(END, 0.215), (-2.05, 0.228), (-2.05, 0.012), (END, 0.025)], fill=0)
    for k in (-1, 1):
        line([(-0.11, k * 0.22), (-0.75 + tip / 2, k * half), (-0.75 - tip / 2, k * half), (-1.13, k * 0.22)], fill=0)
        line([(-1.55, k * 0.205), (-1.735, k * 0.43), (-1.955, k * 0.43), (-1.97, k * 0.205)], fill=0)
    rows = REAR + NOSE[kind]
    y0, r0 = rows[-1]
    glass = [(y0 + (TIP - y0) * math.sin(a), r0 * math.cos(a)) for a in (math.pi * i / 24 for i in range(1, 12))]
    line(list(rows) + glass + [(TIP, 0)] + [(y, -r) for y, r in reversed(list(rows) + glass)], fill=0, closed=True)
    line([(y0, r0), (y0, -r0)])
    # the wings that point at the viewer, seen at a slant
    for k in (-1, 1):
        line([(-0.11, k * 0.22), (-0.75 + tip / 2, k * half), (-0.75 - tip / 2, k * half), (-1.13, k * 0.22)], fill=0, closed=True)
        line([(-1.55, k * 0.205), (-1.735, k * 0.43), (-1.955, k * 0.43), (-1.97, k * 0.205)], fill=0, closed=True)
    line([(0.355, 0.034), (0.355, -0.034), (-1.595, -0.034), (-1.595, 0.034)], 1.6, closed=True)
    line([(1.30, 0), (0.90, 0)], 3)
    if he:
        for y in (0.535, 0.465):
            line([(y, R), (y, -R)])
    else:  # solid band and a solid steel tip
        line([(0.55, R), (0.37, R), (0.37, -R), (0.55, -R)], fill=255, closed=True)
        line([(1.38, 0.271), (1.38, -0.271)])
        cone = [(1.58, 0.235), (1.76, 0.186), (1.88, 0.143), (y0, r0)]
        line(cone + [(y, -r) for y, r in reversed(cone)], fill=255, closed=True)
    im = im.resize((512, 256), Image.LANCZOS)
    Image.merge('RGBA', (im, im, im, Image.new('L', im.size, 255))).save(dest)


for kind in NOSE:
    draw(kind, Path(sys.argv[1]) / f'Popeye-{kind}.png')
