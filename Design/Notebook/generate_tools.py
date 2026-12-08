#!/usr/bin/env python3
"""Garden tools in the notebook style -> Assets/Resources/Icons/Tools/{Shears,Trowel,WateringCan,Scarecrow}.png (128 px) and Icons/Workshop/ToolPack.png (the crate, 256 px).
Run from this folder: python3 generate_tools.py && NODE_PATH=$(npm root -g) node render.js jobs_tools.json"""
import json, os
from ink import D
R = '../../Assets/Resources/Icons/'
JOBS = []
PAPER = '#fff7e8'

def shears(d):
    d.line([(62, 66), (32, 14), (42, 8), (70, 62)], w=4, closed=True, fill='#c9cfd6', a=1)
    d.line([(66, 66), (96, 14), (86, 8), (58, 62)], w=4, closed=True, fill='#d7dce2', a=1)
    d.line([(60, 70), (44, 88)], w=5, a=.8); d.line([(68, 70), (84, 88)], w=5, a=.8)
    d.blob(42, 100, 15, 19, 12, w=4.5, fill='#d9482f', a=1)
    d.blob(86, 100, 15, 19, 12, w=4.5, fill='#d9482f', a=1)
    d.blob(42, 100, 6, 9, 8, w=3, fill=PAPER, a=.6)
    d.blob(86, 100, 6, 9, 8, w=3, fill=PAPER, a=.6)
    d.dot(64, 66, 4)

def trowel(d):
    d.line([(64, 8), (90, 50), (78, 72), (50, 72), (38, 50)], w=4.5, closed=True, fill='#c9cfd6', a=1.2)
    d.line([(64, 20), (64, 66)], w=2.5, a=.6, op=.6)
    d.line([(64, 72), (64, 88)], w=5, a=.8)
    d.box(52, 86, 24, 36, fill='#a06a38', lw=4.5, a=1, r=9)
    d.line([(54, 98), (74, 98)], w=2.2, a=.5, op=.6); d.line([(54, 108), (74, 108)], w=2.2, a=.5, op=.6)

def can(d):
    d.box(24, 54, 62, 50, fill='#65aed6', lw=4.5, a=1.1, r=10)
    d.line([(86, 76), (112, 40), (120, 46), (90, 90)], w=4.5, closed=True, fill='#4f93c4', a=1)
    d.line([(108, 34), (124, 42), (116, 56)], w=4, closed=True, fill='#c9cfd6', a=.8)
    d.line([(28, 60), (12, 72), (12, 92), (28, 100)], w=5, a=.8)
    d.line([(38, 54), (54, 34), (74, 54)], w=5, a=.8)
    for (x, y) in ((118, 66), (110, 76), (122, 82), (104, 90)):
        d.blob(x, y, 3.2, 4.5, 6, w=1.5, fill='#8fd6f5', a=.4)
    d.line([(34, 70), (76, 70)], w=2.2, a=.5, op=.5)

def scarecrow(d):
    d.line([(64, 22), (64, 120)], w=6, a=.8)
    d.line([(16, 54), (112, 54)], w=6, a=.9)
    d.line([(46, 54), (82, 54), (78, 90), (50, 90)], w=4.5, closed=True, fill='#d9482f', a=1)
    d.line([(52, 66), (76, 66)], w=2, a=.4, op=.5); d.line([(51, 78), (77, 78)], w=2, a=.4, op=.5)
    d.blob(64, 34, 17, 17, 14, w=4.5, fill='#e8c872', a=1.1)
    d.line([(40, 26), (88, 26), (78, 8), (50, 8)], w=4.5, closed=True, fill='#a06a38', a=1)
    d.dot(58, 34, 3); d.dot(70, 34, 3); d.line([(57, 43), (64, 47), (71, 43)], w=2.5, a=.4)
    for (x, y) in ((18, 62), (108, 62)):
        d.line([(x, y - 8), (x - 8, y + 6), (x + 8, y + 6)], w=2.4, a=.5, closed=True, fill='#e8c872')

def crate(d):
    d.box(30, 70, 196, 150, fill='#d9a35a', lw=6, a=1.6, r=14)
    d.line([(30, 120), (226, 120)], w=3, a=1, op=.7); d.line([(30, 170), (226, 170)], w=3, a=1, op=.7)
    d.box(24, 52, 208, 36, fill='#8c63b0', lw=6, a=1.4, r=10)
    d.box(70, 100, 116, 96, fill=PAPER, lw=5, a=1.1, r=10)
    # the emblem: a tiny pair of shears
    d.line([(124, 112), (100, 142), (108, 146), (130, 118)], w=3, closed=True, fill='#c9cfd6', a=.8)
    d.line([(132, 112), (156, 142), (148, 146), (126, 118)], w=3, closed=True, fill='#d7dce2', a=.8)
    d.blob(106, 168, 11, 14, 10, w=3.5, fill='#d9482f', a=.9)
    d.blob(150, 168, 11, 14, 10, w=3.5, fill='#d9482f', a=.9)

for i, (name, fn) in enumerate((('Shears', shears), ('Trowel', trowel), ('WateringCan', can), ('Scarecrow', scarecrow))):
    d = D(70 + i); fn(d)
    open('svg/Tool_%s.svg' % name, 'w').write(d.svg(128, 128)); JOBS.append(('svg/Tool_%s.svg' % name, R + 'Tools/%s.png' % name, 128, 128, True))
d = D(80); crate(d)
FONT = 'file://' + os.path.abspath('../../Assets/Resources/Font/PatrickHand-Regular.ttf')
pack = d.svg(256, 256).replace('</svg>', '<style>@font-face{font-family:PH;src:url(%s)} text{font-family:PH,cursive}</style>'
    '<text x="128" y="78" text-anchor="middle" font-size="30" fill="#2a2420" textLength="104" lengthAdjust="spacingAndGlyphs" transform="rotate(-1.6 128 70)">Tool Pack</text></svg>' % FONT)   # the name, written on the crate's band
open('svg/Tool_Pack.svg', 'w').write(pack); JOBS.append(('svg/Tool_Pack.svg', R + 'Workshop/ToolPack.png', 256, 256, True))
json.dump(JOBS, open('jobs_tools.json', 'w')); print(len(JOBS))
