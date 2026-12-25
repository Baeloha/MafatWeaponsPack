"""Weapon icon for the Caracal, 512x256 like the game's: side view, nose left, white lines on black.
usage: python icon_caracal.py OUT.png   (needs Pillow). Original drawing."""
import math, sys
from PIL import Image, ImageDraw

S, K = 8, 205.0                       # oversampling, pixels per metre
im = Image.new('L', (512 * S, 256 * S), 0); d = ImageDraw.Draw(im)
P = lambda y, z: ((256 - (y - (-0.014)) * K) * S, (122 - z * K) * S)   # y forward, z up from the pod's axis


def line(pts, w=2.0, fill=None, closed=False):
    p = [P(*q) for q in pts]
    if fill is not None: d.polygon(p, fill=fill)
    if closed: p = p + p[:2]
    d.line(p, fill=255, width=round(w * S), joint='curve')


def circle(y, z, r, w=2.0, fill=None):
    line([(y + r * math.cos(a), z + r * math.sin(a)) for a in (i * math.pi / 40 for i in range(80))], w, fill, True)


R = 0.18
line([(-0.52, 0.17), (-0.42, 0.236), (0.38, 0.236), (0.50, 0.17)], fill=0)                       # strongback
line([(-0.80, -0.16), (-0.56, -0.238), (-0.36, -0.238), (-0.36, -0.16)], fill=0)                 # scoop
top = [(-1.10, 0.108), (-1.075, 0.122), (-0.98, 0.150), (-0.88, 0.171), (-0.80, R), (0.76, R), (0.80, 0.165)]
line(top + [(y, -z) for y, z in reversed(top)], fill=0, closed=True)
circle(0.915, 0, 0.158, fill=0)
for y in (-0.62, -0.12, 0.34, 0.62): line([(y, -R), (y, R)], 1.6)
arc = [(0.915 + 0.078 * math.sin(math.pi * i / 20), 0.078 * math.cos(math.pi * i / 20)) for i in range(21)]
line([(0.665, 0.078)] + arc + [(0.665, -0.078)], fill=0, closed=True)                             # arm that holds the ball
circle(0.915, 0, 0.035, 1.6)
a, b = math.radians(38), math.radians(-8)                                                          # window edge on
line([(0.915 + 0.158 * math.cos(a), 0.158 * math.sin(a)), (0.915 + 0.185 * math.cos(a), 0.185 * math.sin(a)),
      (0.915 + 0.185 * math.cos(b), 0.185 * math.sin(b)), (0.915 + 0.158 * math.cos(b), 0.158 * math.sin(b))])
for x, y in ((-0.37, 0.05), (0.11, -0.05)): line([(x - 0.12, y - 0.05), (x + 0.12, y - 0.05), (x + 0.12, y + 0.05), (x - 0.12, y + 0.05)], 1.4, closed=True)
im = im.resize((512, 256), Image.LANCZOS)
Image.merge('RGBA', (im, im, im, Image.new('L', im.size, 255))).save(sys.argv[1])
