"""Cuts the icons of the side panels out of docs/art/yanpaneller.jpeg into pngs with rounded corners.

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
    piece.save(out / name, optimize=True)


for building, row in BUILDINGS.items():
    icon(19.3, row, f'building-{building}.png')
for unit in UNITS:
    icon(1383.7, unit - 1, f'unit-{unit}.png')
print('done')
