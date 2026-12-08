#!/usr/bin/env python3
"""The pests in the notebook ("grafigne") style -> Assets/Resources/Enemies/<Id>.png, <Id>_1.png, <Id>_2.png (256 px, 3 drawings for the boiling-line flipbook; ThiefEnraged too).
Every pest is drawn by hand with the same wobbly ink + crayon toolkit as the scenes (ink.py). Run from this folder:
  python3 generate_enemies.py && NODE_PATH=$(npm root -g) node render.js jobs_enemies.json   (new files need a .meta: see make_enemy_meta.py)"""
import json, math, os
from ink import D
R = '../../Assets/Resources/Enemies/'
JOBS = []
PAPER = '#fff7e8'; GREEN = '#5bb04a'; DGREEN = '#3f8f3a'; MOSS = '#7a8f3a'; BROWN = '#a06a38'; DBROWN = '#6b4526'; TAN = '#e8c872'; RED = '#d9482f'; BLUE = '#65aed6'
GRAY = '#c9cfd6'; ORANGE = '#e8913a'; PURPLE = '#8c63b0'; DARK = '#3a3532'; YELLOW = '#ffd24a'; PINK = '#f2a7b8'; LIME = '#b6df4a'; ICE = '#cdeefa'; WHITE = '#fbfbf6'; PLUM = '#8a4a7a'

def eye(d, x, y, r=6, look=(0, 0), pupil=None, fill=PAPER):
    """A googly eye: a white ball with a dark pupil that looks somewhere."""
    d.blob(x, y, r, r, 10, w=2.4, fill=fill, a=.3)
    d.dot(x + look[0] * r * .4, y + look[1] * r * .4, pupil or max(1.8, r * .45))

def brow(d, x, y, w, tilt):   # angry (tilt>0, inner end down) or sad (tilt<0) eyebrow
    d.line([(x - w / 2, y - tilt), (x + w / 2, y + tilt)], w=3, a=.3)

def leaf(d, x, y, ang, s=1.0, fill=GREEN):
    c, sn = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    P = [(0, 0), (9, -7), (22, -6), (28, 0), (22, 6), (9, 7)]
    d.line([(x + (px * c - py * sn) * s, y + (px * sn + py * c) * s) for px, py in P], w=2.4, closed=True, fill=fill, a=.5)

def drip(d, x, y, s=1, fill=LIME):
    d.line([(x, y - 6 * s), (x + 4 * s, y + 2 * s), (x, y + 7 * s), (x - 4 * s, y + 2 * s)], w=1.8, closed=True, fill=fill, a=.3)

def zig(d, x, y, w, n=4, amp=3, lw=2.4):   # a toothy zig-zag mouth
    pts = [(x - w / 2 + w * i / (n * 2), y + (amp if i % 2 else -amp)) for i in range(n * 2 + 1)]
    d.line(pts, w=lw, a=.3)

def spark(d, x, y, s=6):
    d.line([(x, y - s), (x + s * .3, y - s * .3), (x + s, y), (x + s * .3, y + s * .3), (x, y + s), (x - s * .3, y + s * .3), (x - s, y), (x - s * .3, y - s * .3)], w=1.6, closed=True, fill=YELLOW, a=.3)

# ---------------------------------------------------------------- the pests
def basic(d):   # Withered Stalk: a wheat stalk bent over with age, the head drooping, a bored face on the seed head
    d.line([(60, 120), (58, 90), (62, 62), (74, 40), (92, 36)], w=5, a=.8)
    d.line([(60, 100), (38, 92), (26, 104), (46, 108)], w=2.6, closed=True, fill=MOSS, a=.6)
    d.line([(60, 84), (86, 80), (98, 92), (74, 94)], w=2.6, closed=True, fill='#9a8a4a', a=.6)
    d.blob(96, 54, 19, 28, 14, w=3.5, fill=TAN, a=.8)
    for k in range(5): d.line([(80 + 1.5 * k, 34 + k * 10), (96, 41 + k * 10), (112 - 1.5 * k, 34 + k * 10)], w=1.6, a=.4, op=.7)
    d.dot(90, 52, 2.4); d.dot(102, 52, 2.4); d.line([(90, 62), (96, 59), (102, 62)], w=2, a=.3)
    d.line([(88, 46), (93, 48)], w=2, a=.2); d.line([(105, 46), (100, 48)], w=2, a=.2)
    for (x, y) in ((22, 118), (100, 118)): d.line([(x, y), (x + 12, y)], w=2, a=.5, op=.6)

def locker(d):   # Bramble: a ball of thorny canes that peers out at you
    for ang in range(0, 360, 30):
        c, sn = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        d.line([(64 + 36 * c - 5 * sn, 64 + 36 * sn + 5 * c), (64 + 56 * c, 64 + 56 * sn), (64 + 36 * c + 5 * sn, 64 + 36 * sn - 5 * c)], w=2.4, closed=True, fill='#5d4a2a', a=.4)
    d.blob(64, 64, 40, 38, 18, w=4, fill=DGREEN, a=1.2)
    for (a0, b0, a1, b1) in ((28, 44, 100, 84), (30, 84, 98, 44), (40, 30, 90, 98)):
        d.line([(a0, b0), (64, (b0 + b1) / 2 + 6), (a1, b1)], w=4.5, a=.8, op=.8)
    d.blob(64, 64, 22, 18, 12, w=3, fill=DARK, a=.6)
    eye(d, 54, 62, 6, (1, 0), fill=YELLOW); eye(d, 76, 62, 6, (1, 0), fill=YELLOW)
    d.line([(46, 52), (60, 57)], w=3, a=.3); d.line([(84, 52), (70, 57)], w=3, a=.3)

def poisoner(d):   # Blightspore: a grumpy toadstool puffing spores
    d.line([(46, 124), (50, 84), (78, 84), (82, 124)], w=3.5, closed=True, fill='#e6dcb0', a=.8)
    d.line([(52, 98), (76, 98)], w=1.6, a=.3, op=.5)
    d.blob(64, 66, 44, 30, 18, w=4, fill=PURPLE, a=1)
    d.line([(20, 72), (108, 72)], w=3, a=.5)
    for (x, y, r) in ((40, 58, 6), (64, 46, 7), (88, 58, 6), (52, 70, 4), (80, 69, 4)): d.blob(x, y, r, r, 8, w=2, fill=LIME, a=.3)
    eye(d, 56, 96, 4, (0, 1)); eye(d, 72, 96, 4, (0, 1)); d.line([(58, 108), (64, 105), (70, 108)], w=2, a=.3)
    brow(d, 56, 89, 10, 2); brow(d, 72, 89, 10, -2)
    for (x, y, r) in ((14, 40, 3.5), (30, 22, 4), (104, 28, 3.5), (116, 54, 3), (96, 14, 3), (62, 14, 2.6)): d.blob(x, y, r, r, 7, w=1.8, fill=LIME, a=.3)

def heavylocker(d):   # Deadroot: a dead stump walking on its roots, ember eyes in a hollow, bark scars
    for (x0, x1) in ((30, 10), (46, 40), (84, 90), (100, 118)):
        d.line([(x0, 100), (x1 + 6, 118), (x1, 128)], w=6, a=.6, op=.95)
    d.line([(28, 112), (36, 84), (30, 40), (46, 28), (60, 44), (74, 26), (92, 40), (98, 84), (102, 112)], w=4, closed=True, fill=BROWN, a=1.1)
    for x in (44, 84): d.line([(x, 54), (x - 4, 88), (x - 2, 106)], w=1.6, a=.6, op=.5)
    for (x, y, h) in ((38, 38, -20), (62, 40, -24), (88, 38, -18)): d.line([(x - 5, y), (x + 1, y + h), (x + 6, y)], w=2.4, closed=True, fill=DBROWN, a=.3)
    d.blob(50, 62, 9, 8, 10, w=2.6, fill='#2e1c10', a=.4); d.blob(78, 62, 9, 8, 10, w=2.6, fill='#2e1c10', a=.4)
    for x in (50, 78): d.blob(x, 62, 4.5, 3.6, 8, w=1.6, fill=RED, a=.2); d.dot(x, 62, 1.6)
    d.line([(40, 50), (58, 58)], w=4, a=.3); d.line([(88, 50), (70, 58)], w=4, a=.3)
    d.blob(64, 90, 14, 10, 10, w=3, fill='#2e1c10', a=.4)
    for x in (56, 64, 72): d.line([(x - 2, 82), (x, 88), (x + 2, 82)], w=1.6, closed=True, fill=PAPER, a=.2)
    d.blob(98, 70, 7, 6, 8, w=2, fill=MOSS, a=.3); d.blob(30, 98, 6, 5, 8, w=2, fill=MOSS, a=.3)

def plague(d):   # Rotbloom: a rotting bloom with one big sickly eye, petals dripping
    pet = [PLUM, '#a5607f', '#7a4568', '#b2708e']
    for i in range(9):
        a = math.radians(i * 40 - 90); c, s_ = math.cos(a), math.sin(a)
        P = [(64 + 22 * c - 9 * s_, 64 + 22 * s_ + 9 * c), (64 + 50 * c - 14 * s_, 64 + 50 * s_ + 14 * c), (64 + 60 * c, 64 + 60 * s_), (64 + 50 * c + 14 * s_, 64 + 50 * s_ - 14 * c), (64 + 22 * c + 9 * s_, 64 + 22 * s_ - 9 * c)]
        d.line(P, w=3, closed=True, fill=pet[i % 4], a=.6)
    for (x, y, s) in ((20, 100, 1.2), (112, 94, 1), (66, 124, 1.1), (34, 116, .9)): drip(d, x, y, s)
    d.blob(64, 64, 22, 22, 14, w=3.5, fill='#e8d77a', a=.6)
    d.blob(64, 64, 15, 15, 12, w=2.4, fill=PAPER, a=.4); d.blob(64, 64, 5, 12, 10, w=2, fill=LIME, a=.2); d.dot(64, 64, 3)
    d.line([(46, 44), (84, 50)], w=3, a=.3, op=.0)

def thief(d, angry=False):   # Crow: a black bird, a stolen seed in its beak
    body = DARK
    d.line([(14, 100), (40, 84), (46, 100), (22, 116)], w=3, closed=True, fill='#26211f', a=.5)   # tail
    d.blob(54, 82, 32, 28, 16, w=4, fill=body, a=1)
    d.blob(56, 90, 18, 14, 10, w=0.1, fill='#5a524c', a=.8, op=0)
    d.line([(34, 78), (50, 68), (68, 72), (78, 88), (66, 102), (48, 104), (38, 96)], w=2.6, closed=True, fill='#4a423c', a=.4)   # wing
    for y in (82, 92): d.line([(42, y), (66, y + 4)], w=1.6, a=.3, op=.6)
    d.blob(80, 50, 21, 19, 14, w=4, fill=body, a=.9)
    if angry:
        for (x, y) in ((64, 34), (72, 28), (82, 30), (92, 34)): d.line([(x, y + 6), (x + 2, y - 8), (x + 8, y + 4)], w=2.4, closed=True, fill=body, a=.3)
        d.line([(88, 54), (116, 44), (110, 52), (118, 62), (88, 62)], w=3, closed=True, fill=ORANGE, a=.4)
        d.blob(82, 46, 7, 7, 10, w=2.2, fill=RED, a=.3); d.dot(84, 46, 2.4); d.line([(72, 36), (90, 44)], w=3.5, a=.3, op=.9)
        for (x, y) in ((100, 24), (108, 30)): d.line([(x, y), (x + 8, y + 6)], w=2.4, a=.3)
    else:
        d.line([(92, 46), (122, 54), (92, 62)], w=3, closed=True, fill=ORANGE, a=.4)
        d.blob(112, 50, 5, 4, 8, w=1.6, fill=YELLOW, a=.2)   # the stolen seed
        eye(d, 82, 46, 6, (1, 0)); d.line([(72, 38), (90, 42)], w=2.6, a=.3)
    d.line([(46, 108), (46, 122)], w=3, a=.3); d.line([(60, 108), (60, 122)], w=3, a=.3)
    d.line([(38, 122), (54, 122)], w=2.4, a=.3); d.line([(54, 122), (68, 122)], w=2.4, a=.3)

def thief_enraged(d): thief(d, True)

def reclaimer(d):   # Creeping Vine: a thick vine coiled like a snake, a cyclops head with a leaf crest, wrapped in a leaf-shield bubble
    pts = []
    for k in range(15):   # a spiral from the outside in
        t = k / 14.0; a = math.radians(200 + t * 400); r = 44 - 26 * t
        pts.append((64 + r * math.cos(a), 70 + r * 0.8 * math.sin(a)))
    for k, (x, y) in enumerate(pts[:-1]):   # the body: a chain of green knuckles
        d.blob(x, y, 11 - k * .25, 11 - k * .25, 10, w=2.6, fill=GREEN if k % 2 else '#4f9a3c', a=.4)
    for i, ang in ((2, 150), (5, 40), (8, 190), (11, -10)):
        x, y = pts[i]; leaf(d, x, y, ang, .8, DGREEN if i % 2 else GREEN)
    hx, hy = pts[-1]
    d.blob(hx, hy, 15, 13, 12, w=3.5, fill='#6fb34a', a=.5)
    d.blob(hx, hy - 1, 7, 7, 8, w=2.4, fill=YELLOW, a=.3); d.dot(hx + 1, hy - 1, 2.6)
    d.line([(hx - 12, hy - 9), (hx - 2, hy - 6)], w=3, a=.3)
    for (a_, s_) in ((-70, .8), (-110, .7), (-30, .6)): leaf(d, hx, hy - 12, a_, s_, DGREEN)
    d.line([(hx - 6, hy + 8), (hx, hy + 11), (hx + 6, hy + 8)], w=2, a=.3)
    d.blob(64, 66, 58, 54, 22, w=2.2, fill=None, a=1.2, op=.45)
    d.line([(22, 30), (30, 22)], w=2, a=.3, op=.7); d.line([(100, 104), (108, 96)], w=2, a=.3, op=.7)

def leech(d):   # Root Leech: a fat sucker worm rearing out of the dirt, ring of teeth
    d.line([(22, 120), (20, 84), (34, 52), (62, 38), (92, 44), (94, 76), (74, 82), (68, 120)], w=4, closed=True, fill=BROWN, a=1)
    for y in (62, 78, 94, 108): d.line([(24 + (y - 60) * .1, y), (62 + (y - 60) * .1, y - 3)], w=2.2, a=.3, op=.6)
    d.blob(86, 48, 26, 24, 14, w=4, fill='#b4503a', a=.8)
    d.blob(88, 50, 14, 13, 12, w=2.6, fill='#4a1b1b', a=.5)
    for i in range(10):
        a = math.radians(i * 36); d.line([(88 + 14 * math.cos(a), 50 + 13 * math.sin(a)), (88 + 7 * math.cos(a), 50 + 6.5 * math.sin(a))], w=2, a=.2)
    d.line([(70, 28), (64, 12)], w=2.6, a=.4); d.line([(96, 26), (102, 10)], w=2.6, a=.4)
    eye(d, 64, 11, 5, (1, 1)); eye(d, 102, 9, 5, (-1, 1))
    for (x, y) in ((8, 120), (100, 118)): d.line([(x, y), (x + 20, y)], w=2, a=.5, op=.6)
    drip(d, 100, 74, .9, '#d0705a')

def colorhater(d):   # Invasive Bloom: every petal a different colour, one furious face
    cols = [RED, ORANGE, YELLOW, GREEN, BLUE, PURPLE, PINK, '#e55c9a']
    for i in range(8):
        a = math.radians(i * 45 - 90); c, s_ = math.cos(a), math.sin(a)
        P = [(64 + 20 * c - 10 * s_, 64 + 20 * s_ + 10 * c), (64 + 50 * c - 14 * s_, 64 + 50 * s_ + 14 * c), (64 + 60 * c, 64 + 60 * s_), (64 + 50 * c + 14 * s_, 64 + 50 * s_ - 14 * c), (64 + 20 * c + 10 * s_, 64 + 20 * s_ - 10 * c)]
        d.line(P, w=3, closed=True, fill=cols[i], a=.6)
    d.blob(64, 64, 25, 25, 14, w=4, fill='#4a2e22', a=.7)
    eye(d, 54, 60, 5, (0, 1)); eye(d, 74, 60, 5, (0, 1))
    d.line([(44, 50), (60, 56)], w=3.5, a=.3); d.line([(84, 50), (68, 56)], w=3.5, a=.3)
    d.line([(52, 78), (58, 72), (70, 72), (76, 78)], w=3, a=.3)

def shapehater(d):   # Invasive Weed: a stiff square block with straight-edged spiky leaves, intolerant
    for (x, a_) in ((36, 0), (50, 1), (64, 2), (78, 1), (92, 0)):
        h = (30, 40, 50, 40, 30)[a_ + (1 if x == 64 else 0) - (0 if x != 64 else 0)] if False else (26 + 8 * (2 - abs(x - 64) // 14))
        d.line([(x - 8, 48), (x, 48 - h), (x + 8, 48)], w=2.6, closed=True, fill=GREEN if x % 28 else DGREEN, a=.4)
    d.box(24, 44, 80, 70, fill='#7fc058', lw=4.5, a=1, r=6)
    d.line([(24, 78), (104, 78)], w=1.6, a=.3, op=.4); d.line([(64, 44), (64, 114)], w=1.6, a=.3, op=.35)
    d.line([(38, 60), (56, 66)], w=4, a=.3); d.line([(90, 60), (72, 66)], w=4, a=.3)
    d.box(40, 66, 14, 12, fill=PAPER, lw=2.4, a=.3, r=2); d.box(74, 66, 14, 12, fill=PAPER, lw=2.4, a=.3, r=2); d.dot(48, 73, 2.4); d.dot(80, 73, 2.4)
    d.line([(46, 98), (54, 92), (62, 98), (70, 92), (78, 98), (84, 94)], w=2.6, a=.3)
    d.line([(28, 114), (22, 122)], w=3, a=.3); d.line([(100, 114), (106, 122)], w=3, a=.3)

def blightmoth(d):   # Blightmoth: a fuzzy moth with spotted wings and a very hungry look
    d.line([(60, 52), (24, 22), (8, 56), (20, 88), (58, 82)], w=3.5, closed=True, fill='#b8cf86', a=.8)
    d.line([(68, 52), (104, 22), (120, 56), (108, 88), (70, 82)], w=3.5, closed=True, fill='#b8cf86', a=.8)
    d.line([(58, 84), (30, 112), (22, 104), (36, 88)], w=3, closed=True, fill='#98b070', a=.4)
    d.line([(70, 84), (98, 112), (106, 104), (92, 88)], w=3, closed=True, fill='#98b070', a=.4)
    for (x, y, r) in ((26, 46, 8), (22, 68, 5), (44, 64, 6), (102, 46, 8), (106, 68, 5), (84, 64, 6)): d.blob(x, y, r, r, 8, w=2, fill=DARK, a=.3, op=1)
    d.blob(64, 72, 10, 26, 12, w=3.5, fill='#8a7448', a=.7)
    for y in (66, 76, 86): d.line([(56, y), (72, y)], w=1.8, a=.3, op=.6)
    d.blob(64, 46, 11, 11, 12, w=3.5, fill='#a89260', a=.5)
    eye(d, 59, 45, 4, (0, 1), fill=YELLOW); eye(d, 69, 45, 4, (0, 1), fill=YELLOW)
    d.line([(60, 38), (46, 14), (38, 12)], w=2.4, a=.4); d.line([(68, 38), (82, 14), (90, 12)], w=2.4, a=.4)
    d.line([(36, 12), (42, 8), (44, 14)], w=1.8, a=.2); d.line([(92, 12), (86, 8), (84, 14)], w=1.8, a=.2)

def hoarfrost(d):   # Hoarfrost: a spiky ice-crystal imp, cold breath, icicle teeth
    for i in range(8):
        a = math.radians(i * 45 - 90); c, s_ = math.cos(a), math.sin(a)
        L = 58 if i % 2 == 0 else 46
        d.line([(64 + 28 * c - 7 * s_, 64 + 28 * s_ + 7 * c), (64 + L * c, 64 + L * s_), (64 + 28 * c + 7 * s_, 64 + 28 * s_ - 7 * c)], w=3, closed=True, fill=ICE, a=.5)
        if i % 2 == 0: d.line([(64 + 40 * c, 64 + 40 * s_), (64 + 48 * c + 8 * -s_, 64 + 48 * s_ + 8 * c)], w=2, a=.3, op=.8)
    d.blob(64, 64, 30, 28, 14, w=4, fill='#e8f7fd', a=.8)
    d.line([(40, 56), (50, 62)], w=1.5, a=.2, op=.5); d.line([(78, 76), (90, 70)], w=1.5, a=.2, op=.5)
    eye(d, 54, 58, 5, (0, 1), fill='#bfe6f7'); eye(d, 74, 58, 5, (0, 1), fill='#bfe6f7')
    d.line([(44, 48), (60, 54)], w=3.5, a=.3); d.line([(84, 48), (68, 54)], w=3.5, a=.3)
    d.line([(52, 76), (76, 76)], w=2.6, a=.3)
    for x in (56, 64, 72): d.line([(x - 3, 76), (x, 86), (x + 3, 76)], w=1.8, closed=True, fill=PAPER, a=.2)
    for (x, y) in ((14, 98), (24, 112), (108, 104)): d.line([(x, y), (x + 10, y - 3), (x + 18, y)], w=2, a=.4, op=.6)

def locust(d):   # Locust Swarm: a big green grasshopper, a gold coin in its jaws
    d.line([(18, 74), (44, 38), (96, 40), (112, 66), (82, 86), (30, 90)], w=4, closed=True, fill='#6ea83a', a=1)
    d.line([(32, 56), (60, 46), (104, 54), (70, 62)], w=2.8, closed=True, fill='#a8d05a', a=.6)    # wing
    for x in (40, 54, 68, 82): d.line([(x, 78), (x + 2, 86)], w=1.8, a=.3, op=.6)
    d.line([(46, 86), (26, 110), (14, 126)], w=4, a=.5); d.line([(60, 86), (54, 112), (50, 126)], w=3.5, a=.4)    # legs
    d.line([(96, 76), (118, 100), (104, 118)], w=4, a=.5)
    d.blob(110, 52, 16, 15, 12, w=3.5, fill='#7cba48', a=.6)
    eye(d, 112, 46, 6, (1, 1), fill=YELLOW); d.line([(100, 38), (118, 44)], w=3, a=.3)
    d.line([(104, 30), (96, 10), (84, 6)], w=2.4, a=.4); d.line([(114, 30), (122, 12)], w=2.4, a=.4)
    d.blob(106, 70, 9, 9, 10, w=2.6, fill=YELLOW, a=.3); d.line([(102, 70), (110, 70)], w=1.4, a=.2)
    d.line([(100, 62), (94, 72), (102, 76)], w=2.4, a=.3)
    for (x, y) in ((6, 40), (14, 24), (10, 96)): d.line([(x, y), (x + 12, y + 2)], w=2, a=.4, op=.6)

def rotgrub(d):   # Rotgrub: a fat larva curled up inside a fallen leaf, one chewed bite taken out
    d.line([(10, 86), (30, 40), (74, 24), (112, 44), (118, 84), (84, 108), (38, 112)], w=4, closed=True, fill='#b06a30', a=1)
    d.line([(14, 90), (60, 70), (116, 82)], w=2.2, a=.5, op=.6)
    for (x, y) in ((40, 54), (60, 40), (84, 44), (96, 60)): d.line([(66, 74), (x, y)], w=1.6, a=.4, op=.5)
    d.blob(66, 76, 40, 24, 16, w=3.5, fill='#efe0b4', a=.9)
    for x in (42, 56, 70, 84): d.line([(x, 56), (x + 2, 94)], w=1.6, a=.3, op=.4)
    d.blob(34, 80, 16, 15, 12, w=3.5, fill='#8a5a30', a=.6)
    eye(d, 30, 76, 5, (0, 1)); eye(d, 42, 76, 5, (0, 1))
    d.line([(26, 88), (34, 92), (42, 88)], w=2.4, a=.3); d.box(32, 88, 4, 5, fill=PAPER, lw=1.2, a=.2, r=1)
    d.blob(112, 86, 8, 6, 8, w=0, fill='#fff7e8', a=0, op=0)

def fruitworm(d):   # Fruitworm: an apple with a smiling pink worm sticking out of a hole
    d.line([(64, 34), (60, 20), (62, 10)], w=3.5, a=.4)
    leaf(d, 62, 18, -20, .8, GREEN)
    d.blob(64, 76, 46, 42, 20, w=4.5, fill='#d6403a', a=1)
    d.blob(44, 58, 8, 12, 8, w=0.1, fill='#f2776a', a=.8, op=0)
    d.line([(34, 50), (30, 66)], w=3, a=.5, op=.8)
    d.blob(78, 84, 15, 13, 12, w=3, fill='#3a1814', a=.4)
    d.line([(78, 90), (80, 62), (92, 40), (112, 44)], w=11, a=.6, op=.0)
    pts = [(78, 90), (80, 74), (92, 56), (108, 46)]
    d.line(pts, w=13, a=.5, op=.9); d.line(pts, w=9, a=.5, op=0)
    d.blob(108, 44, 13, 12, 12, w=3, fill=PINK, a=.5)
    eye(d, 104, 40, 4.4, (1, 0)); eye(d, 114, 41, 4.4, (1, 0))
    d.line([(100, 50), (108, 54), (116, 49)], w=2.4, a=.3); d.line([(96, 62), (104, 66)], w=1.6, a=.2, op=.5)
    d.line([(88, 70), (96, 74)], w=1.6, a=.2, op=.5)

def whitefly(d):   # Whitefly Cloud: three fluffy flies with big see-through wings, buzzing in a puff
    def fly(x, y, s, flip=1):
        d.line([(x, y), (x - 26 * s, y - 28 * s), (x - 40 * s, y - 8 * s), (x - 18 * s, y + 6 * s)], w=2.6, closed=True, fill='#eaf4f6', a=.5)
        d.line([(x, y), (x + 26 * s, y - 28 * s), (x + 40 * s, y - 8 * s), (x + 18 * s, y + 6 * s)], w=2.6, closed=True, fill='#eaf4f6', a=.5)
        d.blob(x, y + 12 * s, 10 * s, 15 * s, 10, w=3, fill=WHITE, a=.5)
        d.blob(x, y - 4 * s, 7 * s, 7 * s, 8, w=2.6, fill=WHITE, a=.4)
        d.dot(x - 3 * s, y - 5 * s, 2 * s + .6, ); d.dot(x + 3 * s, y - 5 * s, 2 * s + .6)
        d.line([(x - 3 * s, y - 10 * s), (x - 8 * s, y - 20 * s)], w=1.6, a=.3); d.line([(x + 3 * s, y - 10 * s), (x + 8 * s, y - 20 * s)], w=1.6, a=.3)
    d.blob(64, 80, 54, 30, 18, w=0.1, fill='#e8eef0', a=1.5, op=0)
    d.blob(30, 84, 22, 14, 12, w=3, fill='#f4f8f8', a=.9); d.blob(62, 96, 28, 16, 12, w=3, fill='#f4f8f8', a=.9); d.blob(98, 84, 22, 14, 12, w=3, fill='#f4f8f8', a=.9)
    fly(64, 50, 1.25); fly(26, 70, .75); fly(102, 72, .75)
    for (x, y) in ((8, 40), (118, 40), (64, 12)): d.line([(x, y), (x + 8, y - 4)], w=1.8, a=.3, op=.6); d.line([(x, y + 6), (x + 8, y + 2)], w=1.8, a=.3, op=.6)

PESTS = [('Basic', basic), ('Locker', locker), ('Poisoner', poisoner), ('HeavyLocker', heavylocker), ('Plague', plague), ('Thief', thief), ('ThiefEnraged', thief_enraged),
         ('Reclaimer', reclaimer), ('Leech', leech), ('ColorHater', colorhater), ('ShapeHater', shapehater), ('Blightmoth', blightmoth), ('Hoarfrost', hoarfrost),
         ('Locust', locust), ('Rotgrub', rotgrub), ('Fruitworm', fruitworm), ('Whitefly', whitefly)]
if __name__ == '__main__':
    os.makedirs('svg', exist_ok=True)
    for n, (key, fn) in enumerate(PESTS):
        for k, suffix in enumerate(('', '_1', '_2')):
            d = D(2000 + n * 7 + k); fn(d)
            svg = d.svg(128, 128).replace('width="128" height="128"', 'width="256" height="256"')
            path = 'svg/Pest_%s%s.svg' % (key, suffix)
            open(path, 'w').write(svg); JOBS.append((path, R + key + suffix + '.png', 256, 256, True))
    json.dump(JOBS, open('jobs_enemies.json', 'w')); print(len(JOBS))
