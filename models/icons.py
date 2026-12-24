"""Weapon icons, 512x256 like the game's: side view, nose left, white lines on black.
usage: python icons.py LM50_RAW.png OUTDIR      (needs Pillow; LM50_RAW.png comes from icon_lm50.py)
The RQ-4D is an original drawing, not a trace of the game's Q-4D icon."""
import math, os, sys
from PIL import Image, ImageDraw, ImageFont
raw, out = sys.argv[1:3]
S = 8

def curve(p, n=16):
    """Smooth line through the points (Catmull-Rom)."""
    q = [p[0], *p, p[-1]]; r = []
    for i in range(1, len(q) - 2):
        a, b, c, d = q[i - 1:i + 3]
        for k in range(n):
            t = k / n
            r.append(tuple(0.5 * (2*b[j] + (c[j]-a[j])*t + (2*a[j]-5*b[j]+4*c[j]-d[j])*t*t + (3*b[j]-a[j]-3*c[j]+d[j])*t**3) for j in (0, 1)))
    return r + [p[-1]]

def drone(beam):
    im = Image.new('L', (512*S, 256*S), 0); d = ImageDraw.Draw(im); up = -44 if beam else 6
    P = lambda pts: [(x*S, (y+up)*S) for x, y in pts]
    def line(pts, w=1.8, fill=None):
        p = P(pts)
        if fill is not None: d.polygon(p, fill=fill)
        d.line(p, fill=255, width=round(w*S), joint='curve')
        for x, y in (p[0], p[-1]): r = w*S/2; d.ellipse((x-r, y-r, x+r, y+r), fill=255)
    def disc(x, y, r, w=1.8):
        y += up; d.ellipse(((x-r)*S, (y-r)*S, (x+r)*S, (y+r)*S), fill=0, outline=255, width=round(w*S))
    if beam:
        def dash(a, b, on=9, off=6):
            L = math.dist(a, b); t = 0
            while t < L:
                u = min(t+on, L); line([tuple(a[i]+(b[i]-a[i])*k/L for i in (0, 1)) for k in (t, u)], 1.6); t += on+off
        dash((108, 176), (52, 268)); dash((124, 176), (180, 268))
        e = [(116+70*math.cos(k*math.pi/60), 272+11*math.sin(k*math.pi/60)) for k in range(121)]; line(e, 1.8)
    # tail fin, behind the body
    line([(362, 108), (399, 78), (428, 79), (422, 116)], fill=0); line([(414, 79), (408, 112)], 1.4)
    top = curve([(26, 131), (70, 119), (120, 109), (163, 102)]) + curve([(163, 102), (186, 91), (236, 89), (300, 95), (362, 105), (425, 115), (486, 131)])
    bottom = curve([(486, 131), (415, 144), (335, 151), (170, 151), (110, 146), (60, 138), (26, 131)])
    line(top + bottom, fill=0)
    line(curve([(163, 102), (230, 104), (300, 104), (362, 105)]), 1.4)               # spine
    line([(163, 102), (176, 110), (171, 122), (179, 133), (166, 151)], 1.4)          # intake
    line([(122, 109), (130, 128), (124, 147)], 1.4)                                  # nose joint
    line([(180, 146), (338, 146)], 1.4)                                              # bay door
    line([(392, 110), (388, 128), (392, 147)], 1.4)                                  # tail joint
    line([(48, 131), (92, 123), (101, 126), (78, 134), (48, 131)], 1.4, 0)           # canard
    line([(206, 132), (262, 123), (392, 128), (418, 133), (310, 139), (206, 132)], fill=0)   # wing
    line([(262, 123), (285, 131), (418, 133)], 1.2)
    # sensor ball: about twice its true size, so that it reads in the small panel
    line([(98, 144), (100, 154), (132, 154), (134, 148)], fill=0)
    disc(116, 164, 14); disc(110, 168, 6, 1.6)
    return im.resize((512, 256), Image.LANCZOS)

icons = {'LM-50': Image.open(raw).convert('L').resize((512, 256), Image.LANCZOS), 'RQ-4D_A': drone(False), 'RQ-4D_B': drone(True)}
os.makedirs(out, exist_ok=True)
for k, v in icons.items(): v.convert('RGBA').save(f'{out}/{k}.png')

# preview: full size, then small in the panel's green
f = lambda n: ImageFont.truetype('/System/Library/Fonts/Helvetica.ttc', n)
W = Image.new('RGB', (1120, 900), (38, 44, 50)); d = ImageDraw.Draw(W)
for i, (k, v) in enumerate(icons.items()):
    y = 20 + i*293; W.paste(v, (20, y)); d.text((20, y+260), k.replace('_', ' version '), font=f(20), fill=(230, 230, 230))
    d.rectangle((580, y, 1099, y+255), fill=(0, 0, 0)); s = v.resize((192, 96), Image.LANCZOS); z = Image.new('L', s.size, 0)
    W.paste(Image.merge('RGB', (z, s, z)), (680, y+80)); d.text((900, y+88), k.split('_')[0], font=f(24), fill=(0, 255, 0)); d.text((900, y+122), '2' if i == 0 else '1', font=f(28), fill=(0, 255, 0))
W.save(f'{out}/preview.png')
