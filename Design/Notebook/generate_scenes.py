#!/usr/bin/env python3
"""Card scenes (events, pact situations, boosts) in the notebook style -> Assets/Resources/Scenes/<Key>.png, <Key>_1.png, <Key>_2.png (256 px, 3 drawings for the boiling-line flipbook).
Run from this folder: python3 generate_scenes.py && NODE_PATH=$(npm root -g) node render.js jobs_scenes.json   (then python3 make_scene_meta.py for the .meta files)"""
import json, os
from ink import D
R = '../../Assets/Resources/Scenes/'
JOBS = []
PAPER = '#fff7e8'; GREEN = '#5bb04a'; DGREEN = '#3f8f3a'; BROWN = '#a06a38'; TAN = '#e8c872'; RED = '#d9482f'; BLUE = '#65aed6'
GRAY = '#c9cfd6'; ORANGE = '#e8913a'; PURPLE = '#8c63b0'; DARK = '#4a423c'; YELLOW = '#ffd24a'; PINK = '#f2a7b8'

def ground(d, y=112):
    d.line([(8, y), (120, y)], w=3, a=.8)
    for x in (22, 44, 70, 96): d.line([(x, y + 3), (x - 8, y + 11)], w=1.6, a=.5, op=.6)

def sprout(d, x, y, s=1.0):
    d.line([(x, y), (x + 1, y - 12 * s), (x, y - 22 * s)], w=3, a=.5)
    d.line([(x, y - 20 * s), (x + 14 * s, y - 30 * s), (x + 22 * s, y - 20 * s), (x + 10 * s, y - 15 * s)], w=2.4, closed=True, fill=GREEN, a=.5)
    d.line([(x, y - 18 * s), (x - 14 * s, y - 28 * s), (x - 22 * s, y - 18 * s), (x - 10 * s, y - 13 * s)], w=2.4, closed=True, fill=DGREEN, a=.5)

def eyes(d, x, y, gap=7, r=2.6):
    d.dot(x - gap, y, r); d.dot(x + gap, y, r)

def sparkle(d, x, y, s=7):
    d.line([(x, y - s), (x + s * .3, y - s * .3), (x + s, y), (x + s * .3, y + s * .3), (x, y + s), (x - s * .3, y + s * .3), (x - s, y), (x - s * .3, y - s * .3)], w=1.8, closed=True, fill=YELLOW, a=.4)

def drop(d, x, y, s=1):
    d.line([(x, y - 7 * s), (x + 5 * s, y + 1 * s), (x, y + 6 * s), (x - 5 * s, y + 1 * s)], w=1.8, closed=True, fill='#8fd6f5', a=.3)

def cloud(d, x, y, s=1, fill=PAPER):
    d.blob(x, y, 22 * s, 11 * s, 14, w=3, fill=fill, a=.8); d.blob(x - 12 * s, y - 6 * s, 12 * s, 9 * s, 10, w=3, fill=fill, a=.6); d.blob(x + 8 * s, y - 9 * s, 13 * s, 10 * s, 10, w=3, fill=fill, a=.6)

def moon(d, x, y, r=12):
    d.blob(x, y, r, r, 14, w=3, fill=YELLOW, a=.7); d.blob(x + 5, y - 3, r * .8, r * .8, 12, w=0.1, fill='#fff7e8', a=.1, op=0)

def scene_gardener(d):
    ground(d); d.blob(40, 96, 13, 13, 12, w=3.5, fill=GRAY, a=.7); d.dot(40, 96, 3)
    d.line([(34, 62), (96, 62), (88, 90), (46, 90)], w=3.5, closed=True, fill=BROWN, a=.8)
    d.line([(96, 62), (118, 50)], w=3.5, a=.6); d.line([(88, 90), (112, 84)], w=3, a=.6)
    for x in (52, 66, 80): sprout(d, x, 62, .8)
    d.line([(22, 100), (34, 90)], w=3, a=.5)

def scene_bloom(d):
    ground(d); d.line([(64, 112), (64, 70)], w=4, a=.6)
    d.line([(64, 100), (48, 92), (44, 100), (58, 104)], w=2.4, closed=True, fill=GREEN, a=.4)
    for k in range(8):
        import math
        a = k * math.pi / 4; d.blob(64 + 17 * math.cos(a), 52 + 17 * math.sin(a), 10, 10, 8, w=2.6, fill=PINK if k % 2 else '#ffc2d0', a=.5)
    d.blob(64, 52, 10, 10, 10, w=3, fill=YELLOW, a=.5)
    for (x, y) in ((16, 28), (112, 24), (108, 74), (18, 76)): sparkle(d, x, y, 8)

def scene_scarecrow(d):
    ground(d); d.line([(64, 30), (64, 112)], w=5, a=.7); d.line([(26, 54), (102, 54)], w=5, a=.7)
    d.line([(46, 54), (82, 54), (78, 88), (50, 88)], w=3.5, closed=True, fill=RED, a=.7)
    d.blob(64, 36, 14, 14, 12, w=3.5, fill=TAN, a=.8); d.line([(42, 28), (86, 28), (78, 12), (50, 12)], w=3.5, closed=True, fill=BROWN, a=.7)
    eyes(d, 64, 36, 6, 2.4); d.line([(58, 44), (64, 47), (70, 44)], w=2, a=.4)
    d.blob(100, 22, 16, 11, 12, w=2.6, fill=PAPER, a=.6); d.line([(92, 32), (88, 40), (98, 32)], w=2.4, closed=True, fill=PAPER, a=.4); d.dot(100, 22, 2.2); d.dot(94, 22, 2.2); d.dot(106, 22, 2.2)

def scene_rain(d):
    ground(d); cloud(d, 64, 26, 1.1, '#cfd8e0')
    for (x, y) in ((34, 52), (50, 62), (66, 52), (82, 64), (98, 52), (44, 78), (74, 80), (92, 76)): drop(d, x, y, 1)
    sprout(d, 64, 112, 1.1)

def scene_compost(d):
    ground(d); d.line([(14, 112), (30, 78), (52, 56), (76, 52), (98, 72), (114, 112)], w=3.5, closed=True, fill=BROWN, a=.9)
    for (x, y) in ((44, 88), (66, 76), (84, 96), (56, 100)): d.line([(x, y), (x + 8, y + 3)], w=1.8, a=.5, op=.6)
    d.blob(66, 62, 12, 9, 10, w=2.4, fill=PAPER, a=.4); eyes(d, 66, 62, 5, 2.4)
    for x in (40, 66, 90): d.line([(x, 46), (x + 6, 38), (x - 3, 30), (x + 5, 20)], w=2.4, a=.8, op=.6)

def bird(d, x, y, body, belly=None, s=1.0):
    d.blob(x, y, 24 * s, 17 * s, 14, w=3.5, fill=body, a=.7)
    d.line([(x + 18 * s, y - 14 * s), (x + 36 * s, y - 20 * s), (x + 32 * s, y - 6 * s)], w=2.6, closed=True, fill=ORANGE, a=.4)
    d.blob(x + 17 * s, y - 15 * s, 11 * s, 10 * s, 10, w=3, fill=body, a=.6); d.dot(x + 20 * s, y - 17 * s, 2.4)
    d.line([(x - 22 * s, y + 4 * s), (x - 42 * s, y + 14 * s), (x - 20 * s, y + 12 * s)], w=3, closed=True, fill=body, a=.5)
    d.line([(x - 4 * s, y + 16 * s), (x - 6 * s, y + 28 * s)], w=2.6, a=.4); d.line([(x + 6 * s, y + 16 * s), (x + 8 * s, y + 28 * s)], w=2.6, a=.4)

def scene_crow(d):
    ground(d); d.line([(18, 84), (110, 84)], w=5, a=.6); bird(d, 58, 62, DARK, s=1.0); d.blob(100, 54, 6, 6, 8, w=2.2, fill=YELLOW, a=.3); sparkle(d, 104, 40, 6)

def scene_greenhouse(d):
    ground(d); d.line([(20, 112), (20, 62), (64, 36), (108, 62), (108, 112)], w=3.5, closed=True, fill='#dff3f0', a=.7)
    d.line([(20, 62), (108, 62)], w=2.2, a=.5); d.line([(64, 36), (64, 112)], w=2.2, a=.5); d.line([(42, 50), (42, 112)], w=1.6, a=.4, op=.6); d.line([(86, 50), (86, 112)], w=1.6, a=.4, op=.6)
    moon(d, 106, 22, 10); d.blob(64, 92, 8, 11, 10, w=2.6, fill=YELLOW, a=.4)
    for (x, y) in ((50, 78), (80, 78), (64, 70)): sparkle(d, x, y, 5)

def scene_well(d):
    ground(d); d.box(30, 66, 68, 46, fill=GRAY, lw=3.5, a=.9, r=8)
    for y in (80, 94): d.line([(30, y), (98, y)], w=1.8, a=.5, op=.6)
    d.line([(24, 62), (64, 36), (104, 62)], w=3.5, closed=True, fill=RED, a=.7); d.line([(36, 62), (36, 40)], w=3.5, a=.5); d.line([(92, 62), (92, 40)], w=3.5, a=.5)
    d.blob(64, 66, 22, 5, 12, w=2.4, fill=BLUE, a=.4); d.blob(60, 63, 4, 4, 8, w=1.8, fill=YELLOW, a=.3)
    d.line([(64, 40), (64, 60)], w=2, a=.4)

def scene_beekeeper(d):
    ground(d); d.box(34, 54, 40, 56, fill=ORANGE, lw=3.5, a=.7, r=9); d.box(32, 46, 44, 12, fill=BROWN, lw=3.2, a=.6, r=5)
    d.box(40, 68, 28, 24, fill=PAPER, lw=2.4, a=.5, r=5); d.line([(46, 80), (62, 80)], w=2, a=.4)
    bee(d, 96, 40); bee(d, 100, 78, .8); d.line([(88, 52), (84, 64), (90, 72)], w=1.6, a=1, op=.5)

def bee(d, x, y, s=1.0):
    d.blob(x, y, 11 * s, 8 * s, 10, w=2.8, fill=YELLOW, a=.4); d.line([(x - 3 * s, y - 7 * s), (x - 3 * s, y + 7 * s)], w=2.6, a=.3); d.line([(x + 3 * s, y - 7 * s), (x + 3 * s, y + 7 * s)], w=2.6, a=.3)
    d.blob(x - 4 * s, y - 12 * s, 7 * s, 5 * s, 8, w=1.8, fill='#dff3f0', a=.3); d.blob(x + 5 * s, y - 12 * s, 7 * s, 5 * s, 8, w=1.8, fill='#dff3f0', a=.3); d.dot(x + 8 * s, y - 1 * s, 1.8)

def scene_cat(d):
    ground(d); d.line([(26, 112), (22, 70), (106, 70), (102, 112)], w=3.5, closed=True, fill=TAN, a=.8); d.line([(20, 72), (108, 72)], w=3, a=.6)
    d.blob(64, 58, 24, 20, 14, w=3.5, fill=ORANGE, a=.7); d.line([(44, 46), (42, 26), (56, 38)], w=3, closed=True, fill=ORANGE, a=.4); d.line([(84, 46), (86, 26), (72, 38)], w=3, closed=True, fill=ORANGE, a=.4)
    d.line([(52, 58), (58, 56)], w=2.4, a=.3); d.line([(70, 58), (76, 56)], w=2.4, a=.3); d.dot(64, 66, 2.4)
    for dx in (-1, 1): d.line([(64 + dx * 4, 66), (64 + dx * 22, 62)], w=1.4, a=.5); d.line([(64 + dx * 4, 68), (64 + dx * 22, 72)], w=1.4, a=.5)

def scene_toolshed(d):
    ground(d); d.box(22, 48, 84, 64, fill=BROWN, lw=3.5, a=.8, r=4)
    d.line([(14, 52), (64, 18), (114, 52)], w=3.5, closed=True, fill=RED, a=.7)
    for x in (42, 62, 82): d.line([(x, 52), (x, 110)], w=1.6, a=.4, op=.5)
    d.line([(52, 112), (52, 66), (80, 66), (80, 112)], w=3, closed=True, fill=DARK, a=.6); d.line([(52, 66), (40, 72), (40, 112), (52, 112)], w=3, closed=True, fill=BROWN, a=.5)
    d.blob(68, 84, 4, 4, 6, w=1.8, fill=YELLOW, a=.3); d.blob(66, 94, 3, 3, 6, w=1.8, fill=YELLOW, a=.3)

def mushroom(d, x, y, s=1.0, cap=RED):
    d.line([(x - 5 * s, y), (x - 4 * s, y - 14 * s), (x + 4 * s, y - 14 * s), (x + 5 * s, y)], w=2.6, closed=True, fill=PAPER, a=.4)
    d.line([(x - 17 * s, y - 13 * s), (x - 12 * s, y - 28 * s), (x + 12 * s, y - 28 * s), (x + 17 * s, y - 13 * s)], w=3, closed=True, fill=cap, a=.5)
    d.dot(x - 6 * s, y - 21 * s, 2); d.dot(x + 5 * s, y - 19 * s, 2)

def scene_mushrooms(d):
    ground(d); mushroom(d, 30, 98, .9, RED); mushroom(d, 98, 98, .9, PURPLE); mushroom(d, 64, 108, 1.1, ORANGE); mushroom(d, 46, 72, .7, RED); mushroom(d, 84, 72, .7, PINK)
    d.blob(64, 90, 46, 20, 18, w=1.6, a=.8, op=.3)
    for (x, y) in ((64, 30), (50, 40), (80, 38)): sparkle(d, x, y, 5)

def note(d, x, y):
    d.blob(x, y, 5, 4, 8, w=2.2, fill=DARK, a=.2); d.line([(x + 5, y), (x + 5, y - 16), (x + 12, y - 12)], w=2, a=.3)

def scene_choir(d):
    ground(d); bee(d, 32, 72, 1.1); bee(d, 64, 58, 1.3); bee(d, 96, 72, 1.1)
    for (x, y) in ((24, 36), (52, 30), (80, 32), (104, 40)): note(d, x, y)
    for x in (32, 64, 96): d.blob(x - 1, 82 + (0 if x != 64 else -12), 2.5, 3, 6, w=1.6, fill=DARK, a=.2)

def scene_gnome(d):
    ground(d); d.line([(40, 112), (88, 112), (80, 78), (48, 78)], w=3.5, closed=True, fill=BLUE, a=.8)
    d.line([(48, 78), (80, 78), (76, 90), (52, 90)], w=2.6, closed=True, fill=BROWN, a=.4)
    d.blob(64, 70, 15, 14, 12, w=3.2, fill='#f3c9a5', a=.7); d.line([(46, 72), (64, 100), (82, 72), (64, 80)], w=3, closed=True, fill=PAPER, a=.7)
    d.line([(46, 62), (64, 12), (84, 62)], w=3.5, closed=True, fill=RED, a=.7); eyes(d, 64, 68, 6, 2.2); d.blob(64, 73, 3.5, 3, 6, w=2, fill='#e79b7a', a=.3)
    d.box(88, 82, 22, 28, fill=PAPER, lw=2.6, a=.5, r=3); d.line([(92, 90), (106, 90)], w=1.6, a=.4); d.line([(92, 98), (106, 98)], w=1.6, a=.4)

def snowflake(d, x, y, s=1.0):
    import math
    for k in range(3):
        a = k * math.pi / 3; d.line([(x - 12 * s * math.cos(a), y - 12 * s * math.sin(a)), (x + 12 * s * math.cos(a), y + 12 * s * math.sin(a))], w=2.2, a=.4, op=.9)

def scene_frost(d):
    ground(d); snowflake(d, 30, 30, 1.2); snowflake(d, 98, 24, 1.0); snowflake(d, 70, 50, .8); snowflake(d, 108, 62, .7)
    for x in (34, 64, 94): sprout(d, x, 112, .9)
    for x in (34, 64, 94): d.line([(x - 8, 100), (x - 12, 104)], w=1.6, a=.3, op=.6); d.line([(x + 8, 100), (x + 12, 104)], w=1.6, a=.3, op=.6)
    d.blob(64, 112, 52, 6, 14, w=2, fill='#f4fbff', a=.5, op=.6)

def scene_peddler(d):
    ground(d); d.line([(16, 40), (112, 40), (104, 56), (24, 56)], w=3.5, closed=True, fill=RED, a=.6)
    for x in (30, 50, 70, 90): d.line([(x, 40), (x - 2, 56)], w=2, a=.3, op=.6)
    d.line([(26, 56), (26, 98)], w=3, a=.5); d.line([(102, 56), (102, 98)], w=3, a=.5)
    d.box(22, 82, 84, 22, fill=BROWN, lw=3.5, a=.7, r=5)
    for (x, c) in ((36, YELLOW), (50, GREEN), (64, RED), (78, PURPLE), (92, ORANGE)): d.blob(x, 78, 6, 7, 8, w=2.2, fill=c, a=.3)
    d.blob(38, 108, 10, 10, 10, w=3, fill=GRAY, a=.5); d.blob(92, 108, 10, 10, 10, w=3, fill=GRAY, a=.5)

def scene_hat(d):
    ground(d); d.line([(64, 52), (64, 112)], w=5, a=.7); d.line([(34, 70), (94, 70)], w=5, a=.6)
    d.blob(64, 40, 44, 8, 16, w=3.5, fill=BROWN, a=.7); d.line([(40, 38), (46, 10), (82, 10), (88, 38)], w=3.5, closed=True, fill=BROWN, a=.7)
    d.line([(42, 30), (86, 30)], w=6, a=.4); d.line([(45, 20), (83, 20)], w=1.6, a=.3, op=.5)
    d.blob(92, 22, 5, 5, 8, w=2, fill=RED, a=.3); sparkle(d, 26, 24, 7)

def scene_chime(d):
    ground(d, 116); d.line([(20, 20), (108, 20)], w=4, a=.6); d.blob(64, 28, 18, 8, 10, w=3, fill=TAN, a=.5)
    for (x, l) in ((38, 40), (52, 56), (66, 46), (80, 62), (94, 38)):
        d.line([(x, 28), (x, 28 + l * .3)], w=1.4, a=.3, op=.7); d.line([(x - 4, 30 + l * .3), (x + 4, 30 + l * .3), (x + 4, 34 + l), (x - 4, 34 + l)], w=2.6, closed=True, fill=GRAY, a=.4)
    for (x, y) in ((16, 70), (110, 74)): d.line([(x, y), (x + 8, y - 6), (x + 16, y + 2)], w=1.8, a=.6, op=.6)

def scene_mole(d):
    ground(d); d.line([(10, 112), (24, 82), (64, 66), (104, 82), (118, 112)], w=3.5, closed=True, fill=BROWN, a=.9)
    d.blob(64, 62, 12, 14, 12, w=3.5, fill='#7a6a60', a=.6); d.blob(64, 54, 4, 3, 6, w=2.4, fill=PINK, a=.3); eyes(d, 64, 60, 8, 1.8)
    d.line([(46, 72), (36, 76)], w=3, a=.4); d.line([(82, 72), (92, 76)], w=3, a=.4)
    sparkle(d, 100, 52, 9); sparkle(d, 28, 56, 6)

def scene_barrel(d):
    ground(d); d.line([(32, 112), (28, 42), (100, 42), (96, 112)], w=3.5, closed=True, fill=BROWN, a=.8)
    for y in (54, 98): d.line([(28, y), (100, y)], w=4.5, a=.4, op=.9)
    for x in (48, 64, 80): d.line([(x, 46), (x, 110)], w=1.4, a=.3, op=.5)
    d.blob(64, 42, 36, 7, 14, w=3, fill=BLUE, a=.5); d.blob(64, 42, 16, 3, 8, w=1.4, a=.3, op=.4)
    drop(d, 64, 26, 1.1); drop(d, 40, 28, .8); drop(d, 90, 24, .8)

def scene_magpie(d):
    ground(d); bird(d, 54, 70, '#3b4a63', s=1.05); d.blob(52, 74, 14, 9, 10, w=0.1, fill=PAPER, a=.2, op=0)
    d.line([(96, 56), (108, 46), (120, 56), (108, 70)], w=2.4, closed=True, fill=YELLOW, a=.3); sparkle(d, 100, 40, 6); sparkle(d, 116, 74, 5)

def scene_hedgehog(d):
    ground(d); d.blob(60, 80, 34, 24, 16, w=3.5, fill=BROWN, a=.8)
    import math
    for k in range(10):
        a = math.pi * (1 + k / 9.0); d.line([(60 + 28 * math.cos(a), 80 + 20 * math.sin(a)), (60 + 44 * math.cos(a), 80 + 34 * math.sin(a))], w=2.6, a=.4)
    d.blob(92, 90, 14, 11, 10, w=3, fill='#f3c9a5', a=.5); d.dot(98, 86, 2.2); d.dot(104, 92, 3)
    d.line([(88, 74), (96, 62), (108, 70), (100, 78)], w=2.4, closed=True, fill=GREEN, a=.4)
    d.line([(46, 108), (46, 114)], w=3, a=.3); d.line([(72, 108), (72, 114)], w=3, a=.3)

def scene_chest(d):
    ground(d); d.box(22, 62, 84, 46, fill=BROWN, lw=3.5, a=.7, r=5)
    d.line([(22, 66), (26, 40), (102, 40), (106, 66)], w=3.5, closed=True, fill='#b8793c', a=.6)
    d.line([(22, 82), (106, 82)], w=3, a=.4, op=.8); d.box(56, 74, 16, 18, fill=YELLOW, lw=2.6, a=.4, r=4); d.dot(64, 83, 2)
    for x in (36, 92): d.line([(x, 62), (x, 108)], w=2.6, a=.4, op=.8)
    sparkle(d, 108, 30, 8); sparkle(d, 20, 36, 6)

def scene_market(d):
    ground(d); d.line([(14, 52), (114, 52), (104, 68), (24, 68)], w=3.5, closed=True, fill=PURPLE, a=.6)
    for x in (30, 50, 70, 90): d.line([(x, 52), (x - 2, 68)], w=2, a=.3, op=.6)
    d.line([(20, 68), (20, 110)], w=3, a=.5); d.line([(108, 68), (108, 110)], w=3, a=.5); d.box(18, 90, 92, 14, fill=BROWN, lw=3, a=.6, r=4)
    d.blob(44, 82, 7, 8, 8, w=2.4, fill=RED, a=.3); d.blob(64, 80, 7, 8, 8, w=2.4, fill=BLUE, a=.3); d.blob(84, 82, 7, 8, 8, w=2.4, fill=GREEN, a=.3)
    lantern(d, 28, 28); lantern(d, 64, 22); lantern(d, 100, 28)

def lantern(d, x, y, s=1.0):
    d.line([(x, y - 10 * s), (x, y - 4 * s)], w=1.6, a=.3, op=.7); d.blob(x, y + 6 * s, 8 * s, 11 * s, 10, w=2.8, fill=YELLOW, a=.4); d.line([(x - 6 * s, y - 4 * s), (x + 6 * s, y - 4 * s)], w=2.4, a=.3)

# ---- pact situations (the five stories of PactCatalog.Situations, in order) ----
def scene_soil(d):
    ground(d); d.line([(10, 112), (10, 70), (118, 70), (118, 112)], w=3, closed=True, fill=BROWN, a=.7)
    for x in (38, 90):
        d.blob(x, 84, 14, 11, 10, w=2.6, fill=PAPER, a=.4); eyes(d, x, 84, 5, 2.4)
        d.line([(x - 8, 70), (x - 4, 62)], w=2, a=.3); d.line([(x + 8, 70), (x + 4, 62)], w=2, a=.3)
    sprout(d, 64, 70, .8); d.line([(52, 98), (76, 98)], w=1.8, a=.5, op=.5)

def scene_crowmole(d):
    ground(d); bird(d, 34, 64, DARK, s=.72); d.line([(70, 112), (80, 90), (112, 90), (122, 112)], w=3, closed=True, fill=BROWN, a=.7)
    d.blob(96, 84, 10, 11, 10, w=3, fill='#7a6a60', a=.5); d.blob(96, 78, 3, 2.4, 6, w=1.8, fill=PINK, a=.3); eyes(d, 96, 83, 6, 1.6)
    d.line([(46, 102), (64, 96)], w=1.8, a=.4, op=.6); sparkle(d, 56, 44, 6); sparkle(d, 100, 56, 6)

def scene_wind(d):
    ground(d); import math
    for (y, s) in ((34, 1.0), (56, .8), (78, .9)):
        d.line([(10, y), (36, y - 8), (62, y + 4), (88, y - 6), (114, y)], w=2.6, a=.5, op=.9)
        d.line([(88, y - 6), (96, y - 18), (104, y - 8)], w=2.2, a=.4, op=.9)
    d.box(18, 88, 30, 20, fill=PAPER, lw=2.6, a=.5, r=3); d.box(80, 88, 30, 20, fill=PAPER, lw=2.6, a=.5, r=3)
    d.line([(24, 96), (42, 96)], w=1.6, a=.4); d.line([(86, 96), (104, 96)], w=1.6, a=.4); sprout(d, 64, 112, .8)

def scene_lanterns(d):
    ground(d); d.line([(10, 28), (118, 28)], w=2.4, a=1, op=.7)
    lantern(d, 36, 40, 1.5); lantern(d, 92, 40, 1.5)
    d.box(18, 78, 36, 28, fill=PAPER, lw=2.6, a=.5, r=3); d.box(74, 78, 36, 28, fill=PAPER, lw=2.6, a=.5, r=3)
    for y in (88, 96): d.line([(24, y), (48, y)], w=1.6, a=.4); d.line([(80, y), (104, y)], w=1.6, a=.4)

def scene_bag(d):
    ground(d); d.line([(30, 112), (22, 66), (42, 50), (86, 50), (106, 66), (98, 112)], w=3.5, closed=True, fill=TAN, a=.8)
    d.line([(42, 50), (50, 36), (78, 36), (86, 50)], w=3, closed=True, fill=BROWN, a=.5); d.line([(40, 56), (88, 56)], w=3, a=.4)
    d.blob(64, 82, 12, 12, 10, w=2.2, fill=PAPER, a=.5); d.dot(60, 80, 2); d.dot(68, 80, 2); d.line([(58, 88), (64, 91), (70, 88)], w=1.8, a=.3)
    for (x, y) in ((100, 36), (112, 52), (18, 40), (10, 56)): d.line([(x, y), (x + 5, y - 5), (x + 10, y)], w=1.8, a=.4, op=.6)

# ---- boosts (a pest has fallen) ----
def scene_gift(d):
    ground(d); d.box(32, 62, 64, 48, fill=RED, lw=3.5, a=.7, r=5); d.box(28, 50, 72, 16, fill='#e5604a', lw=3.2, a=.6, r=4)
    d.line([(64, 50), (64, 110)], w=7, a=.3, op=.9); d.line([(64, 50), (46, 30), (36, 40), (56, 50)], w=2.6, closed=True, fill=YELLOW, a=.4); d.line([(64, 50), (82, 30), (92, 40), (72, 50)], w=2.6, closed=True, fill=YELLOW, a=.4)
    sparkle(d, 20, 34, 8); sparkle(d, 108, 28, 7); sparkle(d, 108, 80, 5)

def scene_fallen(d):
    ground(d); d.blob(64, 82, 28, 18, 14, w=3.5, fill=GREEN, a=.7); d.blob(64, 62, 13, 11, 10, w=3.2, fill=GREEN, a=.6)
    d.line([(52, 56), (44, 40)], w=2.2, a=.3); d.line([(76, 56), (84, 40)], w=2.2, a=.3)
    d.line([(60, 60), (66, 66)], w=2.4, a=.3); d.line([(66, 60), (60, 66)], w=2.4, a=.3); d.line([(74, 60), (80, 66)], w=2.4, a=.3); d.line([(80, 60), (74, 66)], w=2.4, a=.3)
    for dx in (-18, 0, 18): d.line([(64 + dx, 96), (64 + dx + (6 if dx >= 0 else -6), 108)], w=2.4, a=.4)
    for (x, y) in ((24, 40), (104, 36)): d.line([(x, y), (x + 6, y - 8), (x + 12, y)], w=1.8, a=.5, op=.6)

def scene_pollen(d):
    ground(d)
    for (x, y, r) in ((64, 58, 22), (30, 40, 10), (98, 36, 12), (36, 84, 8), (96, 86, 9)):
        d.blob(x, y, r, r, 12, w=3, fill=YELLOW, a=.6); d.blob(x - r * .25, y - r * .25, r * .3, r * .3, 6, w=1.6, fill='#fff3b0', a=.3)
    sprout(d, 64, 112, 1.1)

SCENES = [
    ('Event_01', scene_gardener), ('Event_02', scene_bloom), ('Event_03', scene_scarecrow), ('Event_04', scene_rain), ('Event_05', scene_compost),
    ('Event_06', scene_crow), ('Event_07', scene_greenhouse), ('Event_08', scene_well), ('Event_09', scene_beekeeper), ('Event_10', scene_cat),
    ('Event_11', scene_toolshed), ('Event_12', scene_mushrooms), ('Event_13', scene_choir), ('Event_14', scene_gnome), ('Event_15', scene_frost),
    ('Event_16', scene_peddler), ('Event_17', scene_hat), ('Event_18', scene_chime), ('Event_19', scene_mole), ('Event_20', scene_barrel),
    ('Event_21', scene_magpie), ('Event_22', scene_hedgehog), ('Event_23', scene_chest), ('Event_24', scene_market),
    ('PactA', scene_soil), ('PactB', scene_crowmole), ('PactC', scene_wind), ('PactD', scene_lanterns), ('PactE', scene_bag),
    ('BoostA', scene_gift), ('BoostB', scene_fallen), ('BoostC', scene_pollen),
]
os.makedirs(R, exist_ok=True)
for n, (key, fn) in enumerate(SCENES):
    for k, suffix in enumerate(('', '_1', '_2')):
        d = D(1000 + n * 7 + k); fn(d)
        svg = d.svg(128, 128).replace('width="128" height="128"', 'width="256" height="256"')
        path = 'svg/Scene_%s%s.svg' % (key, suffix)
        open(path, 'w').write(svg); JOBS.append((path, R + key + suffix + '.png', 256, 256, True))
json.dump(JOBS, open('jobs_scenes.json', 'w')); print(len(JOBS))
