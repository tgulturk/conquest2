"""Cut buildings out of full_village using per-building polygons and the difference to the empty base.

Polygon coordinates are in a 2576x1449 preview of the image.

Run from the repository root:  python frontend/scripts/cut-village.py
Writes the background, the scene layers, the building pictures and frontend/src/sceneLayout.ts.
Needs Pillow.
"""
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFilter

root = Path(__file__).resolve().parents[2]
assets = root / 'frontend' / 'public' / 'assets'
art = root / 'docs' / 'art'
full = Image.open(art / 'full_village.jpeg').convert('RGB')
base = Image.open(art / 'village_base_1.jpeg').convert('RGB')
W, H = full.size
S = W / 2576

blur = ImageFilter.GaussianBlur(3)
r, g, b = ImageChops.difference(full.filter(blur), base.filter(blur)).split()
diff = ImageChops.lighter(ImageChops.lighter(r, g), b)

P = lambda s: [tuple(map(int, p.split(','))) for p in s.split()]

shapes = {
    'headquarters': ['995,568 1062,515 1066,478 1105,478 1115,505 1282,430 1285,403 1322,400 1330,425 1395,545 1382,560 1382,610 1425,615 1440,690 1375,700 1372,672 1300,725 1310,745 1240,768 1232,750 1232,790 1150,815 1150,770 1095,775 1080,765 1048,778 980,700 980,665 1012,640 1010,578'],
    'woodcutter': ['180,292 345,212 385,255 385,300 375,330 270,372 200,355', '410,232 450,175 605,228 600,275 645,295 575,335 535,320 530,310 505,300 410,275',
                   '135,385 180,350 265,378 205,425', '265,430 375,372 422,425 340,472', '620,262 660,228 722,258 690,285', '190,535 240,500 345,535 300,562',
                   '390,330 455,330 455,366 390,366', '412,440 455,420 475,440 425,462'],
    'clay-pit': ['160,890 365,835 375,925 205,985', '520,1245 690,1170 745,1240 735,1300 600,1372 540,1340', '255,990 295,985 345,1130 315,1140',
                 '390,885 470,890 470,950 390,945', '75,975 165,955 170,1000 80,1055', '390,965 420,965 420,1035 390,1035', '400,1050 455,1050 450,1125 400,1120',
                 '230,1145 320,1160 315,1185 230,1165', '535,1140 605,1135 600,1225 540,1215', '320,1225 385,1225 360,1285 320,1280', '340,1330 385,1330 385,1385 340,1385', '470,1310 505,1310 505,1370 470,1370'],
    'iron-mine': ['2180,335 2255,290 2285,300 2130,415 2115,395', '2230,335 2285,335 2285,362 2230,365'],
    'farm': ['2262,790 2290,772 2345,840 2400,800 2430,815 2375,865 2405,940 2395,985 2305,985 2300,940 2265,910 2262,895 2320,865',
             '2075,1055 2130,1010 2165,990 2170,950 2195,950 2200,970 2285,935 2350,1010 2465,1080 2450,1150 2480,1145 2480,1185 2425,1210 2345,1205 2200,1175 2095,1115',
             '2435,1010 2490,983 2530,1020 2530,1075 2440,1070', '2485,1070 2540,1048 2576,1080 2576,1125 2490,1125', '2320,1250 2370,1230 2412,1270 2405,1295 2325,1285'],
    'rally-point': ['1335,850 1435,797 1508,825 1505,855 1395,908 1370,910 1335,885', '1492,880 1545,860 1555,875 1500,900', '1522,903 1575,880 1585,895 1532,922',
                    '1410,920 1470,898 1480,915 1420,940', '1440,942 1500,920 1508,938 1448,965'],
    'warehouse': ['1435,1040 1650,945 1715,1020 1750,1040 1760,1100 1600,1150 1540,1180 1520,1150 1465,1165 1418,1135 1418,1100 1445,1095'],
    'barracks': ['900,335 935,305 1150,235 1195,300 1185,315 1185,360 1070,405 970,432 905,400',
                 '915,440 1030,445 1025,500 915,500', '1175,405 1215,405 1215,460 1175,460', '1215,355 1275,355 1275,430 1215,430'],
    'stable': ['505,548 560,490 740,415 785,470 780,505 910,570 905,600 690,678 670,665 585,697 525,615'],
    'smithy': ['620,815 655,768 650,755 690,712 700,718 735,690 920,802 908,815 905,870 960,875 955,895 900,895 900,915 835,945 830,965 730,955 725,915 690,918 635,880'],
    'market': ['1000,912 1058,888 1112,918 1112,1005 1008,975', '905,975 960,945 1012,990 1032,1050 1000,1080 910,1030', '1100,965 1175,938 1213,970 1215,1045 1110,1075 1100,1040',
               '845,1075 885,1038 965,1080 975,1150 930,1170 850,1120'],
    'palace': ['1442,510 1470,465 1575,425 1578,400 1620,370 1612,320 1662,240 1705,325 1700,350 1835,292 1860,310 1905,295 1950,370 1950,415 2040,465 2058,505 2030,540 1900,610 1765,665 1650,670 1565,630 1568,590 1500,600 1445,545'],
    'extra/barn': ['1325,285 1380,218 1545,310 1538,375 1455,398 1420,395 1335,325'],
    'extra/yard': ['1662,765 1680,710 1700,745 1885,672 1882,645 1960,628 2132,715 2118,740 2120,780 2140,790 1905,948 1795,890 1795,850 1760,865 1662,810'],
}

outer = '1250,168 1420,162 1580,165 1740,215 1960,290 2120,390 2190,460 2245,720 2240,790 2000,985 1960,1040 1850,1125 1640,1215 1420,1300 1145,1300 1010,1285 840,1190 715,1105 640,1010 420,790 388,625 415,520 580,395 700,315 860,240 1000,205'
inner = '1250,235 1420,230 1560,235 1700,270 1900,350 2090,450 2140,520 2190,720 2185,745 1950,920 1900,960 1830,1035 1620,1150 1420,1210 1150,1200 1030,1180 870,1100 760,1030 690,950 470,745 455,625 480,545 620,460 720,400 880,300 1000,265'
towers = ['782,230 830,192 892,238 885,340 800,350', '1522,135 1570,100 1615,132 1610,250 1525,250']


def mask_of(polys, hole=None):
    m = Image.new('L', (W, H), 0)
    d = ImageDraw.Draw(m)
    for s in polys:
        d.polygon([(x * S, y * S) for x, y in P(s)], fill=255)
    if hole:
        d.polygon([(x * S, y * S) for x, y in P(hole)], fill=0)
    return m


# parts whose colour is too close to the ground for the difference to find: kept whole
solid = {
    'rally-point': ['1338,848 1420,812 1420,806 1446,805 1448,815 1468,805 1504,826 1503,852 1400,900 1388,903 1372,904 1340,884'],
    'clay-pit': ['528,1240 690,1175 738,1240 722,1250 718,1302 600,1358 548,1335 545,1262'],
    'extra/yard': ['1885,648 1960,630 2130,716 2118,735 2112,775 2058,800 2050,735 1888,665'],
}


layers = {}


def cut(name, region):
    box = region.getbbox()
    m = diff.crop(box).point(lambda v: 255 if v > 22 else 0)
    m = m.filter(ImageFilter.MedianFilter(5))
    m = m.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.MinFilter(9))  # close gaps
    # fill small holes: whatever the outside cannot reach belongs to the building
    if name != 'wall':
        padded = Image.new('L', (m.width + 2, m.height + 2), 0)
        padded.paste(m, (1, 1))
        ImageDraw.floodfill(padded, (0, 0), 128)
        m = padded.point(lambda v: 0 if v == 128 else 255).crop((1, 1, m.width + 1, m.height + 1))
    if name in solid:
        m = ImageChops.lighter(m, mask_of(solid[name]).crop(box))
    m = ImageChops.multiply(m, region.crop(box)).filter(ImageFilter.GaussianBlur(1))
    tight = m.getbbox()
    out = full.crop(box).convert('RGBA')
    out.putalpha(m)
    out = out.crop(tight)
    if not name.startswith('extra/'):
        x, y = box[0] + tight[0], box[1] + tight[1]
        k = 1920 / W
        (assets / 'scene').mkdir(exist_ok=True)
        out.resize((round(out.width * k), round(out.height * k)), Image.LANCZOS).save(assets / 'scene' / f'{name}.png', optimize=True)
        layers[name] = (x / W, y / H, out.width / W, out.height / H)
    side = int(max(out.size) * 1.04)
    square = Image.new('RGBA', (side, side), (0, 0, 0, 0))
    square.paste(out, ((side - out.width) // 2, (side - out.height) // 2))
    target = art / f'{name}.png' if name.startswith('extra/') else assets / 'buildings' / f'{name}.png'
    target.parent.mkdir(parents=True, exist_ok=True)
    square.resize((512, 512), Image.LANCZOS).save(target)
    print(name, out.size)
    return square.resize((512, 512), Image.LANCZOS)


results = {n: cut(n, mask_of(p)) for n, p in shapes.items()}
wall = ImageChops.lighter(mask_of([outer], inner), mask_of(towers))
results['wall'] = cut('wall', wall)

(assets / 'bg').mkdir(exist_ok=True)
base.resize((1920, 1080), Image.LANCZOS).save(assets / 'bg' / 'village.jpg', quality=86, optimize=True, progressive=True)

# by building number: picture, the part that takes clicks, chimneys (all in preview coordinates)
spec = {
    1: ('headquarters', (1000, 430, 1390, 770), [(1083, 478), (1304, 402)]),
    2: ('woodcutter', (150, 180, 600, 470), []),
    3: ('clay-pit', (140, 975, 740, 1370), []),
    4: ('iron-mine', (2060, 135, 2420, 410), []),
    5: ('farm', (2080, 775, 2470, 1200), []),
    6: ('rally-point', (1335, 800, 1585, 965), []),
    7: ('warehouse', (1420, 950, 1750, 1175), []),
    8: ('barracks', (905, 245, 1195, 430), []),
    9: ('stable', (510, 420, 905, 690), []),
    10: ('smithy', (625, 690, 920, 890), [(714, 712)]),
    11: ('wall', (1005, 1150, 1150, 1295), []),
    12: ('market', (845, 895, 1215, 1165), []),
    13: ('palace', (1445, 245, 2055, 670), []),
    # No picture yet: the workshop goes on the clear ground left of the stable, outside the wall.
    14: (None, (215, 640, 385, 780), []),
    15: (None, (2350, 625, 2510, 735), []),
}
pc = lambda v: round(v * 100, 2)
box4 = lambda x, y, w, h: f'[{pc(x)}, {pc(y)}, {pc(w)}, {pc(h)}]'
lines = []
for n, (name, (x0, y0, x1, y1), smoke) in spec.items():
    hit = box4(x0 / 2576, y0 / 1449, (x1 - x0) / 2576, (y1 - y0) / 1449)
    parts = [f'hit: {hit}']
    if name:
        parts.append(f"layer: {{ src: '/assets/scene/{name}.png', box: {box4(*layers[name])} }}")
    if smoke:
        parts.append('smoke: [' + ', '.join(f'[{pc(x / 2576)}, {pc(y / 1449)}]' for x, y in smoke) + ']')
    lines.append(f'  {n}: {{\n    ' + ',\n    '.join(parts) + ',\n  },')
(root / 'frontend' / 'src' / 'sceneLayout.ts').write_bytes(("""// Where everything stands on the village picture, in percent of it: [left, top, width, height].
// The layers are cut from a picture of the full village that lines up with the background.

export type Box = [number, number, number, number]

export interface Spot {
  /** The part that takes clicks. */
  hit: Box
  /** The building as it looks in the village. Without one the background already shows it. */
  layer?: { src: string; box: Box }
  /** Chimneys that smoke once built: [left, top]. */
  smoke?: [number, number][]
}

/** By building number. */
export const spots: Record<number, Spot> = {
""" + '\n'.join(lines) + '\n}\n').encode('utf-8'))
