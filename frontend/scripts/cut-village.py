"""Cut buildings out of buildings.jpeg using per-building polygons and the difference to the empty base (village_base_0).
The wall is not a layer: village_base_0..3 are the same village with no wall, a fence, a palisade and a stone wall,
and the scene picks the background by wall level. The wall's own picture is cut from the stone wall's south gate.

Polygon coordinates are in a 2576x1449 preview of the image.

Run from the repository root:  python frontend/scripts/cut-village.py
Writes the background, the scene layers, the building pictures and frontend/src/sceneLayout.ts.
Needs Pillow.
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

root = Path(__file__).resolve().parents[2]
assets = root / 'frontend' / 'public' / 'assets'
art = root / 'docs' / 'art'
full = Image.open(art / 'buildings.jpeg').convert('RGB')
bases = [Image.open(art / f'village_base_{i}.jpeg').convert('RGB') for i in range(4)]
base = bases[0]
walled = bases[3]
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
    'clay-pit': ['108,1052 252,971 473,966 618,1052 740,1075 750,1240 740,1300 600,1372 330,1420 140,1330 100,1200 100,1100', '160,890 365,835 375,925 205,985', '520,1245 690,1170 745,1240 735,1300 600,1372 540,1340', '255,990 295,985 345,1130 315,1140',
                 '390,885 470,890 470,950 390,945', '75,975 165,955 170,1000 80,1055', '390,965 420,965 420,1035 390,1035', '400,1050 455,1050 450,1125 400,1120',
                 '230,1145 320,1160 315,1185 230,1165', '535,1140 605,1135 600,1225 540,1215', '320,1225 385,1225 360,1285 320,1280', '340,1330 385,1330 385,1385 340,1385', '470,1310 505,1310 505,1370 470,1370'],
    'iron-mine': ['2058,196 2144,148 2260,124 2365,119 2452,158 2500,292 2567,345 2567,485 2365,485 2240,422 2072,427 2058,292', '2180,335 2255,290 2285,300 2130,415 2115,395', '2230,335 2285,335 2285,362 2230,365'],
    'hidden-stash': ['2335,650 2380,625 2440,605 2500,630 2535,665 2530,720 2490,745 2420,745 2345,715 2330,690'],
    'farm': ['2262,790 2290,772 2345,840 2400,800 2430,815 2375,865 2405,940 2395,985 2305,985 2300,940 2265,910 2262,895 2320,865',
             '2075,1055 2130,1010 2165,990 2170,950 2195,950 2200,970 2285,935 2350,1010 2465,1080 2450,1150 2480,1145 2480,1185 2425,1210 2345,1205 2200,1175 2095,1115',
             '2435,1010 2490,983 2530,1020 2530,1075 2440,1070', '2485,1070 2540,1048 2576,1080 2576,1125 2490,1125', '2320,1250 2370,1230 2412,1270 2405,1295 2325,1285',
             # the fenced pasture with its animals, and the fence along the field
             '1640,1320 1700,1290 1955,1150 1990,1150 2060,1190 2300,1300 2400,1449 1900,1449 1650,1380',
             '2300,1230 2400,1150 2576,1150 2576,1320 2480,1340 2400,1300'],
    'community': ['1335,850 1435,797 1508,825 1505,855 1395,908 1370,910 1335,885', '1492,880 1545,860 1555,875 1500,900', '1522,903 1575,880 1585,895 1532,922',
                    '1410,920 1470,898 1480,915 1420,940', '1440,942 1500,920 1508,938 1448,965'],
    'warehouse': ['1435,1040 1650,945 1715,1020 1750,1040 1760,1100 1600,1150 1540,1180 1520,1150 1465,1165 1418,1135 1418,1100 1445,1095'],
    'barracks': ['900,335 935,305 1150,235 1195,300 1185,315 1185,360 1070,405 970,432 905,400',
                 '915,440 1030,445 1025,500 915,500', '1175,405 1215,405 1215,460 1175,460', '1215,355 1275,355 1275,430 1215,430'],
    'stable': ['505,548 560,490 740,415 785,470 780,505 910,570 905,600 690,678 670,665 585,697 525,615'],
    'smithy': ['620,815 655,768 650,755 690,712 700,718 735,690 920,802 908,815 905,870 960,875 955,895 900,895 900,915 835,945 830,965 730,955 725,915 690,918 635,880'],
    'market': ['1000,912 1058,888 1112,918 1112,1005 1008,975', '905,975 960,945 1012,990 1032,1050 1000,1080 910,1030', '1100,965 1175,938 1213,970 1215,1045 1110,1075 1100,1040',
               ],
    'palace': ['1442,510 1470,465 1575,425 1578,400 1620,370 1612,320 1662,240 1705,325 1700,350 1835,292 1860,310 1905,295 1950,370 1950,415 2040,465 2058,505 2030,540 1900,610 1765,665 1650,670 1565,630 1568,590 1500,600 1445,545'],
    'extra/barn': ['1325,285 1380,218 1545,310 1538,375 1455,398 1420,395 1335,325'],
    'notice-board': ['1150,740 1235,728 1240,760 1236,805 1224,812 1214,800 1165,815 1155,805'],
}

gate = '930,1040 1260,1040 1260,1315 930,1315'


# the notice board and the old mailbox stand in front of the main building but are their own spots
apart = ['1150,740 1235,728 1240,760 1236,805 1224,812 1214,800 1165,815 1155,805',
         '1392,596 1420,598 1432,615 1450,625 1438,650 1425,668 1428,700 1415,712 1395,705 1385,660 1390,630']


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
    'farm': ['1640,1320 1700,1290 1955,1150 1990,1150 2060,1190 2300,1300 2400,1449 1900,1449 1650,1380', '2300,1230 2400,1150 2576,1150 2576,1320 2480,1340 2400,1300'],
    'community': ['1338,848 1420,812 1420,806 1446,805 1448,815 1468,805 1504,826 1503,852 1400,900 1388,903 1372,904 1340,884'],
    'hidden-stash': ['2335,650 2380,625 2440,605 2500,630 2535,665 2530,720 2490,745 2420,745 2345,715 2330,690'],
    'iron-mine': ['2058,196 2144,148 2260,124 2365,119 2452,158 2500,292 2567,345 2567,485 2365,485 2240,422 2072,427 2058,292'],
    'clay-pit': ['108,1052 252,971 473,966 618,1052 740,1075 750,1240 740,1300 600,1372 330,1420 140,1330 100,1200 100,1100', '528,1240 690,1175 738,1240 722,1250 718,1302 600,1358 548,1335 545,1262'],
}


def wall_ring(stage):
    """Where the wall of this stage is, as a mask the size of the picture, before it is softened."""
    wr, wg, wb = ImageChops.difference(bases[stage].filter(blur), base.filter(blur)).split()
    ring = ImageChops.lighter(ImageChops.lighter(wr, wg), wb).point(lambda v: 255 if v > 22 else 0)
    ring = ring.filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.MaxFilter(15)).filter(ImageFilter.MinFilter(15))
    # the ground beside the storehouse differs from the bare village too (grey, not wall): keep it out of the ring
    from PIL import ImageDraw
    patch = Image.new('L', ring.size, 0)
    ImageDraw.Draw(patch).polygon([(x * S, y * S) for x, y in [(1440, 1090), (1560, 1050), (1668, 1062), (1668, 1125), (1560, 1135), (1480, 1130)]], fill=255)
    # ...but wall passes through that spot as well: there only a strong difference counts, which grey ground does not give
    strong = ImageChops.lighter(ImageChops.lighter(wr, wg), wb).point(lambda v: 255 if v > 60 else 0)
    strong = strong.filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.MaxFilter(15)).filter(ImageFilter.MinFilter(15))
    ring = ImageChops.subtract(ring, patch.filter(ImageFilter.MaxFilter(9)))
    if stage != 3:
        ring = ImageChops.lighter(ring, ImageChops.multiply(strong, patch))
    if stage == 3:
        # the top of the stone wall there is as bright as the ground, so the difference misses it: drawn by hand (preview units)
        edge = [(1489, 1154), (1566, 1136), (1633, 1109), (1673, 1074), (1727, 1053), (1767, 1029), (1790, 1022)]
        top = [(x, y - 8) for x, y in edge]
        wall_here = Image.new('L', ring.size, 0)
        ImageDraw.Draw(wall_here).polygon([(x * S, y * S) for x, y in top + [(1790, 1181), (1489, 1181)]], fill=255)
        ring = ImageChops.lighter(ring, wall_here)
    return ring


layers = {}
shadows = {'smithy': ['575,795 640,758 705,745 705,900 690,955 640,965 590,905 570,850']}
k_scene = 1920 / 2688  # scene layers are stored at 1920 wide


def cut(name, region, src=None, df=None):
    src = src or full
    shadow = mask_of(shadows[name]) if name in shadows else None
    box = ImageChops.lighter(region, shadow).getbbox() if shadow else region.getbbox()
    m = (df or diff).crop(box).point(lambda v: 255 if v > 22 else 0)
    m = m.filter(ImageFilter.MedianFilter(5))
    m = m.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.MinFilter(9))  # close gaps
    # fill small holes: whatever the outside cannot reach belongs to the building
    if True:
        padded = Image.new('L', (m.width + 2, m.height + 2), 0)
        padded.paste(m, (1, 1))
        ImageDraw.floodfill(padded, (0, 0), 128)
        m = padded.point(lambda v: 0 if v == 128 else 255).crop((1, 1, m.width + 1, m.height + 1))
    if name in solid:
        m = ImageChops.lighter(m, mask_of(solid[name]).crop(box))
    m = ImageChops.multiply(m, region.crop(box)).filter(ImageFilter.GaussianBlur(1))
    out = src.crop(box).convert('RGBA')
    out.putalpha(m)
    if shadow:
        # soft ground shadow: black where the picture with the building is darker than the bare village
        darker = ImageChops.subtract(base.convert('L').filter(ImageFilter.GaussianBlur(5)), full.convert('L').filter(ImageFilter.GaussianBlur(5)))
        cast = darker.crop(box).point(lambda v: min(170, max(0, (v - 5) * 6)))
        cast = ImageChops.multiply(cast, shadow.crop(box).filter(ImageFilter.GaussianBlur(6)))
        dark = Image.new('RGBA', out.size, (0, 0, 0, 0))
        dark.putalpha(cast)
        out = Image.alpha_composite(dark, out)
    tight = out.getchannel('A').getbbox()
    out = out.crop(tight)
    if not name.startswith('extra/') and name != 'wall':
        x, y = box[0] + tight[0], box[1] + tight[1]
        k = 1920 / W
        (assets / 'scene').mkdir(exist_ok=True)
        out.resize((round(out.width * k), round(out.height * k)), Image.LANCZOS).save(assets / 'scene' / f'{name}.webp', quality=90, method=6)
        layers[name] = (x / W, y / H, out.width / W, out.height / H)
    if name in ('community', 'notice-board'):
        print(name, out.size)
        return None
    side = int(max(out.size) * 1.04)
    square = Image.new('RGBA', (side, side), (0, 0, 0, 0))
    square.paste(out, ((side - out.width) // 2, (side - out.height) // 2))
    target = art / f'{name}.png' if name.startswith('extra/') else assets / 'buildings' / f'{name}.webp'
    target.parent.mkdir(parents=True, exist_ok=True)
    square.resize((512, 512), Image.LANCZOS).save(target, **({} if target.suffix == '.png' else {'quality': 90, 'method': 6}))
    print(name, out.size)
    return square.resize((512, 512), Image.LANCZOS)


def region_of(name, polys):
    m = mask_of(polys)
    return ImageChops.subtract(m, mask_of(apart)) if name == 'headquarters' else m


results = {n: cut(n, region_of(n, p)) for n, p in shapes.items()}

# the wall of each stage as one piece: the ring that lights up when the pointer is on it
wall_layers = []
for stage in (1, 2, 3):
    ring = wall_ring(stage)
    ring = ring.filter(ImageFilter.GaussianBlur(1))
    tight = ring.getbbox()
    piece = bases[stage].convert('RGBA')
    piece.putalpha(ring)
    piece = piece.crop(tight)
    k = 1920 / W
    piece.resize((round(piece.width * k), round(piece.height * k)), Image.LANCZOS).save(assets / 'scene' / f'wall-{stage}.webp', quality=90, method=6)
    wall_layers.append((tight[0] / W, tight[1] / H, piece.width / W, piece.height / H))
    print('wall', stage, piece.size)

# the workshop was drawn on its own (docs/art/workshop.png): it fills the gap between the barracks and the palace
def clean(path):
    if str(path).endswith('.jpeg'):
        # drawn on plain white: whatever the white outside reaches is background
        rgb = Image.open(path).convert('RGB')
        near = Image.fromarray(((np.array(rgb).min(axis=2) >= 216) * 255).astype('uint8')).copy()
        ImageDraw.floodfill(near, (0, 0), 128)
        outside = near.point(lambda v: 255 if v == 128 else 0)
        # white shadows and ropes against the white sheet, cut off from the outside by the tent: pale and colourless
        colours = np.array(rgb).astype(int)
        pale = Image.fromarray((((colours.min(axis=2) >= 212) & (colours.max(axis=2) - colours.min(axis=2) <= 16)) * 255).astype('uint8')).copy()
        outside = ImageChops.lighter(outside, pale.filter(ImageFilter.MaxFilter(3)))
        inside = ImageChops.invert(outside).filter(ImageFilter.MinFilter(9))
        # the ground fades to white at its rim: along the edge, pale pixels turn into the colour of the earth
        rim = ImageChops.subtract(inside, inside.filter(ImageFilter.MinFilter(71))).filter(ImageFilter.GaussianBlur(6))
        pixels = np.array(rgb).astype(float)
        neutral = np.clip((34 - (pixels.max(axis=2) - pixels.min(axis=2))) / 12, 0, 1)  # salt is grey, the canvas is warm
        pale = np.clip((pixels.min(axis=2) - 105) / 60, 0, 1) * neutral * (np.array(rim) / 255)
        pale[: int(pale.shape[0] * 0.5)] = 0  # only the ground, never the roof
        earth = np.array([112, 96, 70], dtype=float)
        pixels = pixels * (1 - pale[..., None]) + earth * pale[..., None]
        piece = Image.fromarray(pixels.astype('uint8')).convert('RGBA')
        piece.putalpha(inside.filter(ImageFilter.GaussianBlur(1.5)))
        return piece.crop(piece.getchannel('A').point(lambda v: 255 if v > 40 else 0).getbbox())
    piece = Image.open(path).convert('RGBA')
    mask = piece.getchannel('A').point(lambda v: 255 if v > 170 else 0).filter(ImageFilter.MedianFilter(7)).filter(ImageFilter.GaussianBlur(1.2))
    piece.putalpha(mask)
    return piece.crop(piece.getbbox())


def place(name, source, x, y, width):
    """Put a picture drawn on its own into the village: left, top and width in preview coordinates."""
    piece = clean(art / source)
    side = int(max(piece.size) * 1.04)
    square = Image.new('RGBA', (side, side), (0, 0, 0, 0))
    square.paste(piece, ((side - piece.width) // 2, (side - piece.height) // 2))
    square.resize((512, 512), Image.LANCZOS).save(assets / 'buildings' / f'{name}.webp', quality=90, method=6)
    height = round(width * piece.height / piece.width)
    on_scene = piece.resize((round(width * S), round(height * S)), Image.LANCZOS)
    on_scene.resize((round(width * S * k_scene), round(height * S * k_scene)), Image.LANCZOS).save(assets / 'scene' / f'{name}.webp', quality=90, method=6)
    layers[name] = (x * S / W, y * S / H, width * S / W, height * S / H)
    return (x, y, x + width, y + height)


# the workshop fills the gap between the barracks and the palace; the rally point stands inside the east wall
workshop_box = place('workshop', 'workshop.png', 1262, 226, 300)
rally_box = place('rally-point', 'rally-tent.jpeg', 1640, 560, 430)

# the mailbox is a picture of its own: it stands where the old one was
post = Image.open(assets / 'buildings' / 'post.webp').convert('RGBA')
post = post.crop(post.getbbox())
px, py, pw = 1385, 586, 70
ph = round(pw * post.height / post.width)
post.resize((round(pw * k_scene * S), round(ph * k_scene * S)), Image.LANCZOS).save(assets / 'scene' / 'post.webp', quality=90, method=6)
layers['post'] = (px * S / W, py * S / H, pw * S / W, ph * S / H)

wr, wg, wb = ImageChops.difference(walled.filter(blur), base.filter(blur)).split()
wall_diff = ImageChops.lighter(ImageChops.lighter(wr, wg), wb)
results['wall'] = cut('wall', mask_of([gate]), walled, wall_diff)

(assets / 'bg').mkdir(exist_ok=True)
for i, picture in enumerate(bases):
    picture.resize((1920, 1080), Image.LANCZOS).save(assets / 'bg' / f'village-{i}.webp', quality=90, method=6)

# by building number: picture, the part that takes clicks, chimneys (all in preview coordinates)
spec = {
    1: ('headquarters', (1000, 430, 1390, 770), [(1083, 478), (1304, 402)]),
    2: ('woodcutter', (150, 180, 600, 470), []),
    3: ('clay-pit', (140, 975, 740, 1370), []),
    4: ('iron-mine', (2060, 135, 2420, 410), []),
    5: ('farm', (2000, 775, 2576, 1449), []),
    6: ('rally-point', rally_box, []),
    7: ('warehouse', (1420, 950, 1750, 1175), []),
    8: ('barracks', (905, 245, 1195, 430), []),
    9: ('stable', (510, 420, 905, 690), []),
    10: ('smithy', (625, 690, 920, 890), [(714, 712)]),
    11: (None, (1000, 1110, 1260, 1310), []),
    12: ('market', (845, 895, 1215, 1165), []),
    13: ('palace', (1445, 245, 2055, 670), []),
    14: ('workshop', workshop_box, []),
    15: ('hidden-stash', (2340, 610, 2535, 750), []),
}
pc = lambda v: round(v * 100, 2)
box4 = lambda x, y, w, h: f'[{pc(x)}, {pc(y)}, {pc(w)}, {pc(h)}]'
extras = {
    'board': ('notice-board', (1145, 725, 1245, 820), []),
    'post': ('post', (1380, 586, 1455, 715), []),
    'clan': ('community', (1335, 800, 1585, 965), []),
}
# pieces moved after the cut, in preview units: the platform towards the main building, the storehouse off the wall
moved = {'community': (-45, -25), 'warehouse': (-50, -40), 'smithy': (30, -12)}
for name, (dx, dy) in moved.items():
    x, y, w, h = layers[name]
    layers[name] = (x + dx * S / W, y + dy * S / H, w, h)
lines = []
extra_lines = []
for n, (name, (x0, y0, x1, y1), smoke) in list(spec.items()) + list(extras.items()):
    dx, dy = moved.get(name, (0, 0))
    x0, x1, y0, y1 = x0 + dx, x1 + dx, y0 + dy, y1 + dy
    hit = box4(x0 / 2576, y0 / 1449, (x1 - x0) / 2576, (y1 - y0) / 1449)
    parts = [f'hit: {hit}']
    if name:
        parts.append(f"layer: {{ src: '/assets/scene/{name}.webp', box: {box4(*layers[name])} }}")
    if smoke:
        parts.append('smoke: [' + ', '.join(f'[{pc(x / 2576)}, {pc(y / 1449)}]' for x, y in smoke) + ']')
    (extra_lines if n in extras else lines).append(f'  {n}: {{\n    ' + ',\n    '.join(parts) + ',\n  },')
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
""" + '\n'.join(lines) + '''
}

/** The whole wall at each stage (fence, palisade, stone wall), as a picture that lines up with the background. */
export const wallLayers: { src: string; box: Box }[] = [
''' + '\n'.join(f"  {{ src: '/assets/scene/wall-{i + 1}.webp', box: {box4(*b)} }}," for i, b in enumerate(wall_layers)) + '''
]

/** Things in the village that are not buildings: the notice board (rankings), the mailbox (messages), the meeting platform (clan). */
export const extras: Record<'board' | 'post' | 'clan', Spot> = {
''' + '\n'.join(extra_lines) + '\n}\n').encode('utf-8'))
