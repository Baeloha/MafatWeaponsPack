"""Targeting pod: body, roll section and a sensor ball that turns towards the target. Runs inside Blender.
Axes: X right, Y forward, Z up, metres. Origin = the aircraft's pylon point. Our own shape, no game parts.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import firefly
import lm50 as kit
from firefly import empty
from lm50 import ball, box, loft, ring

R = 0.180                         # body radius
DROP = -0.262                     # body axis below the pylon point
TAIL, ROLL, NECK = -1.10, 0.62, 0.80
BALL_Y, BALL_R = 0.915, 0.158     # centre and radius of the sensor ball

COLOURS = {  # name: (colour, metallic, roughness)
    'TP_body': ((0.40, 0.42, 0.42), 0.0, 0.5), 'TP_light': ((0.55, 0.56, 0.55), 0.0, 0.5),
    'TP_dark': ((0.035, 0.037, 0.04), 0.0, 0.5), 'TP_ball': ((0.10, 0.105, 0.11), 0.1, 0.42),
    'TP_metal': ((0.34, 0.34, 0.35), 0.9, 0.35), 'TP_white': ((0.80, 0.80, 0.76), 0.0, 0.5),
    'TP_glass': ((0.012, 0.030, 0.055), 0.4, 0.05), 'TP_gold': ((0.42, 0.20, 0.035), 0.75, 0.10),
    'TP_red': ((0.30, 0.012, 0.012), 0.4, 0.08),
}
kit.COLOURS.update(COLOURS)


def hull(rows, material, root, name='hull', **kw):
    return loft(name, [ring(y, r, 56) for y, r in rows], material, root, **kw)


def build_body():
    """Fixed part, with the pylon adapter. Built around the body axis, then hung below the pylon point."""
    base = empty('Body')
    root = empty('axis')
    root.parent = base
    root.location = (0, 0, DROP)
    hull([(TAIL, 0.108), (-1.075, 0.122), (-0.98, 0.150), (-0.88, 0.171), (-0.80, R), (ROLL - 0.006, R)], 'TP_body', root)
    # tail: exhaust of the cooling unit
    hull([(TAIL - 0.004, 0.092), (TAIL + 0.01, 0.092)], 'TP_dark', root)
    for i in range(-3, 4):
        w = 2 * math.sqrt(0.086 ** 2 - (i * 0.023) ** 2)
        box('slat', (w, 0.010, 0.007), (0, TAIL - 0.006, i * 0.023), 'TP_metal', root, 0.002)
    # seams, bands and service panels
    for y in (-0.62, -0.12, 0.34):
        hull([(y, R + 0.0009), (y + 0.006, R + 0.0009)], 'TP_dark', root, caps=False)
    hull([(0.545, R + 0.0014), (0.575, R + 0.0014)], 'TP_white', root, caps=False)
    for y, a, half in ((-0.37, 12, 0.13), (0.11, -14, 0.15), (-0.37, 168, 0.13), (0.11, 194, 0.15)):
        patch(root, y - half, y + half, a - 17, a + 17, 0.0018, 'TP_light')
        for dy in (-half + 0.018, half - 0.018):
            for da in (-14, 14):
                t = math.radians(a + da)
                p = Vector((math.cos(t), 0, math.sin(t)))
                s = ball('screw', 0.0055, p * (R + 0.0015) + Vector((0, y + dy, 0)), 'TP_metal', root)
                s.scale = (0.6, 1, 0.6)
    # air scoop of the cooling unit below, with a dark mouth
    prof = lambda k, top: [(-0.062 * k, top), (0.062 * k, top), (0.048 * k, top - 0.058 * k), (-0.048 * k, top - 0.058 * k)]
    loft('scoop', [[(x, y, z) for x, z in prof(k, -R + 0.02)] for y, k in ((-0.80, 0.25), (-0.56, 1), (-0.36, 1))], 'TP_body', root, 30)
    loft('mouth', [[(x * 0.84, y, z * 0.985 - 0.0035) for x, z in prof(1, -R + 0.012)] for y in (-0.362, -0.357)], 'TP_dark', root, 30)
    # strongback that joins it to the pylon
    rows = ((-0.52, 0.35), (-0.42, 1), (0.38, 1), (0.50, 0.30))
    loft('strongback', [[(x * k, y, z) for x, z in ((-0.060, 0.150), (0.060, 0.150), (0.046, 0.236), (-0.046, 0.236))] for y, k in rows], 'TP_body', root, 30)
    for y in (-0.178, 0.178):  # hooks, 14 inches apart
        box('foot', (0.05, 0.075, 0.010), (0, y, 0.240), 'TP_metal', root, 0.003)
        box('hook', (0.014, 0.034, 0.030), (0, y, 0.250), 'TP_metal', root, 0.004)
    return base


def patch(root, y0, y1, a0, a1, lift, material, r=R):
    n, rows = 10, []
    for y in (y0, y1):
        arc = [math.radians(a0 + (a1 - a0) * i / n) for i in range(n + 1)]
        out = [((r + lift) * math.cos(a), y, (r + lift) * math.sin(a)) for a in arc]
        rows.append(out + [((r - 0.004) * math.cos(a), y, (r - 0.004) * math.sin(a)) for a in reversed(arc)])
    return loft('patch', rows, material, root, 30)


def build_roll():
    """Turns about the body axis. Origin on that axis at the front of the body. Two cheeks hold the ball."""
    root = empty('Roll')
    d = ROLL
    hull([(0, R - 0.010), (0.010, R - 0.010)], 'TP_dark', root)
    hull([(0.010, R), (NECK - d - 0.04, R), (NECK - d, 0.172), (NECK - d + 0.004, 0.158)], 'TP_light', root)
    hull([(NECK - d + 0.002, 0.150), (NECK - d + 0.012, 0.135)], 'TP_dark', root)
    y0, y1 = 0.045, BALL_Y - d
    for s in (-1, 1):
        # arm: wraps around the ball's side and ends round at its axis
        n, rows = 14, []
        for x, k in ((BALL_R - 0.012, 0.93), (BALL_R + 0.004, 1.0), (R - 0.004, 0.97), (R + 0.001, 0.90)):
            h = 0.078 * k
            out = [(s * x, y0, -h * 1.05), (s * x, y0, h * 1.05)]
            out += [(s * x, y1 + h * math.sin(math.pi * i / n), h * math.cos(math.pi * i / n)) for i in range(n + 1)]
            rows.append(out)
        loft('arm', rows, 'TP_light', root, 30)
        bolt = loft('pivot', [[(s * x, y1 + r * math.cos(2 * math.pi * i / 24), r * math.sin(2 * math.pi * i / 24)) for i in range(24)] for x, r in ((R - 0.002, 0.040), (R + 0.007, 0.037))], 'TP_metal', root, 30)
    return root


def window(root, at, r, glass, rim=0.010):
    """Round window on the ball; at = (left/right, up/down) angles in degrees from straight ahead."""
    yaw, pitch = map(math.radians, at)
    out = Vector((math.sin(yaw) * math.cos(pitch), math.cos(yaw) * math.cos(pitch), math.sin(pitch)))
    q = Vector((0, 1, 0)).rotation_difference(out)
    holder = empty('window')
    holder.parent = root
    holder.rotation_mode = 'QUATERNION'
    holder.rotation_quaternion = q
    front = BALL_R + 0.003            # the glass is flat and stands just clear of the ball
    foot = math.sqrt(BALL_R ** 2 - (r + rim) ** 2) - 0.004
    loft('rim', [ring(foot, r + rim, 40), ring(front + 0.001, r + rim, 40), ring(front + 0.005, r + rim * 0.65, 40), ring(front + 0.005, r, 40), ring(front - 0.002, r, 40)], 'TP_metal', holder, 30, caps=False)
    loft('glass', [ring(front - 0.001, r, 40), ring(front + 0.0008, r * 0.8, 40), ring(front + 0.0018, r * 0.1, 40)], glass, holder, 60)


def build_ball():
    """Turns up and down between the arms. Origin at its centre, looks along +Y."""
    root = empty('Ball')
    n = 28
    loft('shell', [ring(BALL_R * -math.cos(a), max(BALL_R * math.sin(a), 0.002), 56) for a in (math.pi * i / n for i in range(n + 1))], 'TP_ball', root, 60)
    for x in (-0.088, 0.088):  # seams of the shell
        w = math.sqrt(BALL_R ** 2 - x * x) + 0.0007
        loft('seam', [[(x + d, w * math.cos(2 * math.pi * i / 56), w * math.sin(2 * math.pi * i / 56)) for i in range(56)] for d in (-0.0015, 0.0015)], 'TP_dark', root, caps=False)
    window(root, (0, 14), 0.066, 'TP_gold')      # heat camera
    window(root, (-20, -33), 0.034, 'TP_glass')  # day camera
    window(root, (20, -33), 0.034, 'TP_red')     # laser
    return root


ROLL_AT = Vector((0, ROLL, DROP))
BALL_AT = Vector((0, BALL_Y - ROLL, 0))  # inside the roll section


def build_pod(roll=0, pitch=0):
    """Whole pod. The mod turns the two moving parts the same way."""
    root = build_body()
    section, eye = build_roll(), build_ball()
    section.parent = root
    section.location = ROLL_AT
    section.rotation_euler = (0, math.radians(roll), 0)
    eye.parent = section
    eye.location = BALL_AT
    eye.rotation_euler = (math.radians(pitch), 0, 0)
    return root
