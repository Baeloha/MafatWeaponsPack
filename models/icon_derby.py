"""Weapon icon of the Derby-LR, 512x256 like the game's: side view, nose left, white lines on black.
usage: python icon_derby.py OUTFILE   (needs Pillow). Original drawing, same outline as derby.py."""
import math
import sys

from PIL import Image, ImageDraw

S, K, W, THICK = 8, 96.0, 2.0, 1.35  # oversampling, pixels per metre, line width, body drawn a little thicker so it reads
R, TIP, END, CONE = 0.115 * THICK, 2.5, -2.5, 1.72
im = Image.new('L', (512 * S, 256 * S), 0)
d = ImageDraw.Draw(im)


def line(pts, w=W, fill=None, closed=False):
    p = [((256 - y * K) * S, (128 - z * K) * S) for y, z in pts]
    if fill is not None:
        d.polygon(p, fill=fill)
    if closed:
        p = p + p[:2]
    d.line(p, fill=255, width=round(w * S), joint='curve')


for y, reach, root, tip, back in ((1.10, 0.300, 0.40, 0.17, 0.115), (0.66, 0.075, 0.24, 0.13, 0.055), (-2.10, 0.335, 0.62, 0.30, 0.160)):
    for k in (-1, 1):
        top = R + reach * 0.85
        line([(y + root / 2, k * R), (y - back + tip / 2, k * top), (y - back - tip / 2, k * top), (y - root / 2, k * R)], fill=0)
nose = [(CONE + (TIP - CONE) * i / 16, R * (1 - (i / 16) ** 1.75) ** 0.92) for i in range(17)]
line([(END, 0.087 * THICK), (END + 0.10, R)] + nose + [(y, -r) for y, r in reversed(nose)] + [(END + 0.10, -R), (END, -0.087 * THICK)], fill=0, closed=True)
for y in (CONE, 0.30, 0.25, -0.40, -1.70):
    line([(y, R), (y, -R)])
im = im.resize((512, 256), Image.LANCZOS)
Image.merge('RGBA', (im, im, im, Image.new('L', im.size, 255))).save(sys.argv[1])
