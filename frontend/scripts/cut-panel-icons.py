"""Cuts the icons of the side panels out of docs/art/yanpaneller.jpeg into webps with rounded corners.

Run from the repository root: python frontend/scripts/cut-panel-icons.py (needs Pillow).
Buildings are the six rows of the construction list; units are the nine rows of the troops list.
"""
from pathlib import Path

from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[2]
picture = Image.open(root / 'docs' / 'art' / 'yanpaneller.jpeg').convert('RGB')
out = root / 'frontend' / 'public' / 'assets' / 'panel'
out.mkdir(parents=True, exist_ok=True)
k = picture.width / 1600  # the measurements were taken on the picture shown at 1600 wide

PITCH = 58.2
TOP = 233.9
SIZE = 42.6
BUILDINGS = {1: 0, 8: 1, 14: 2, 10: 3, 12: 4, 5: 5}  # building id: row of the construction list
UNITS = range(1, 10)  # unit id = row of the troops list


def icon(left, row, name):
    top = TOP + PITCH * row
    box = tuple(round(v * k) for v in (left, top, left + SIZE, top + SIZE))
    piece = picture.crop(box).convert('RGBA')
    mask = Image.new('L', piece.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, piece.width - 1, piece.height - 1), radius=round(piece.width * 0.09), fill=255)
    piece.putalpha(mask)
    piece.save(out / name, lossless=True, method=6)


for building, row in BUILDINGS.items():
    icon(19.3, row, f'building-{building}.webp')
for unit in UNITS:
    icon(1383.7, unit - 1, f'unit-{unit}.webp')
print('done')

# The badge of each drawer, drawn on its own on white (docs/art/constructionlist.jpeg and units.jpeg)
import numpy as np
from PIL import ImageChops, ImageFilter

for source, name in (('constructionlist.jpeg', 'icon-construction.webp'), ('units.jpeg', 'icon-troops.webp')):
    badge = Image.open(root / 'docs' / 'art' / source).convert('RGB')
    solid = Image.fromarray(((np.array(badge).min(axis=2) < 205) * 255).astype('uint8'))
    solid = solid.filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.MinFilter(9))
    padded = Image.new('L', (solid.width + 2, solid.height + 2), 0)
    padded.paste(solid, (1, 1))
    ImageDraw.floodfill(padded, (0, 0), 128)
    solid = padded.point(lambda v: 0 if v == 128 else 255).crop((1, 1, solid.width + 1, solid.height + 1))
    solid = solid.filter(ImageFilter.MinFilter(9)).filter(ImageFilter.GaussianBlur(1.2))
    piece = badge.convert('RGBA')
    piece.putalpha(solid)
    piece = piece.crop(solid.point(lambda v: 255 if v > 40 else 0).getbbox())
    piece = piece.resize((192, round(192 * piece.height / piece.width)), Image.LANCZOS)
    piece.save(out / name, lossless=True, method=6)
    print(name, piece.size)

# The marches drawer: its badge is a framed square, and the icons of its rows already have transparent backgrounds
badge = Image.open(root / 'docs' / 'art' / 'seferler.jpeg').convert('RGBA').resize((192, 192), Image.LANCZOS)
mask = Image.new('L', badge.size, 0)
ImageDraw.Draw(mask).rounded_rectangle((1, 1, 190, 190), radius=18, fill=255)
badge.putalpha(mask)
badge.save(out / 'icon-movements.webp', lossless=True, method=6)

for source, name in (('attack', 'movement-outgoing'), ('incoming_attack', 'movement-incoming'), ('returning', 'movement-returning')):
    piece = Image.open(root / 'docs' / 'art' / f'{source}.png').convert('RGBA')
    piece = piece.crop(piece.getchannel('A').point(lambda v: 255 if v > 40 else 0).getbbox())
    piece.thumbnail((120, 120), Image.LANCZOS)
    square = Image.new('RGBA', (128, 128))
    square.paste(piece, ((128 - piece.width) // 2, (128 - piece.height) // 2))
    square.save(out / f'{name}.webp', quality=90, method=6)
