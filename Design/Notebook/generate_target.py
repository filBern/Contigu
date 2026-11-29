#!/usr/bin/env python3
"""The targeting mark around the pest the damage goes to: a hand-drawn reticle (ring, four red arrow heads, short ticks), 3 drawings for the boiling-line flipbook
-> Assets/Resources/Icons/TargetMark{,_1,_2}.png (256 px, transparent). Run: python3 generate_target.py && NODE_PATH=$(npm root -g) node render.js jobs_target.json"""
import math, json
from ink import D
R = '../../Assets/Resources/Icons/'
JOBS = []
RED = '#e0452f'

def mark(seed):
    d = D(seed, hatch=False)
    cx = cy = 128
    ring = [(cx + 84 * math.cos(math.radians(a)), cy + 84 * math.sin(math.radians(a))) for a in range(0, 360, 12)]
    d.line(ring, w=5.5, closed=True, a=2.4)
    # arrow heads outside the ring, pointing at the pest
    for ang in (270, 0, 90, 180):
        a = math.radians(ang)
        tip = (cx + 70 * math.cos(a), cy + 70 * math.sin(a))
        base = 112
        left = (cx + base * math.cos(a) - 22 * math.sin(a), cy + base * math.sin(a) + 22 * math.cos(a))
        right = (cx + base * math.cos(a) + 22 * math.sin(a), cy + base * math.sin(a) - 22 * math.cos(a))
        d.line([tip, left, right], w=5, closed=True, fill=RED, a=1.6)
    # short ticks inside the ring, between the arrows
    for ang in (45, 135, 225, 315):
        a = math.radians(ang)
        d.line([(cx + 62 * math.cos(a), cy + 62 * math.sin(a)), (cx + 76 * math.cos(a), cy + 76 * math.sin(a))], w=4.5, a=1.2)
    return d.svg(256, 256)

for i, name in enumerate(('TargetMark', 'TargetMark_1', 'TargetMark_2')):
    open('svg/%s.svg' % name, 'w').write(mark(90 + i))
    JOBS.append(('svg/%s.svg' % name, R + name + '.png', 256, 256, True))
json.dump(JOBS, open('jobs_target.json', 'w')); print(len(JOBS))
