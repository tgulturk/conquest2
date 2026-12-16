"""Cuts the unit stat icons out of docs/art/unit_stats.jpeg (five in a row on magenta) into transparent webps.

Run from the repository root: python frontend/scripts/cut-unit-stat-icons.py (needs Pillow and numpy).
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

root = Path(__file__).resolve().parents[2]
picture = Image.open(root / 'docs' / 'art' / 'unit_stats.jpeg').convert('RGB')
out = root / 'frontend' / 'public' / 'assets' / 'panel'
NAMES = ('attack', 'infantry-defense', 'cavalry-defense', 'carry', 'speed')

rgb = np.array(picture).astype(float)
magenta = np.minimum(rgb[..., 0], rgb[..., 2]) - rgb[..., 1]
alpha = Image.fromarray((np.clip((150 - magenta) / 110, 0, 1) * 255).astype('uint8')).filter(ImageFilter.MinFilter(5))
# Take the magenta that bled into the outline back out
spill = np.clip(magenta, 0, None)
rgb[..., 0] -= spill
rgb[..., 2] -= spill
sheet = Image.fromarray(rgb.clip(0, 255).astype('uint8')).convert('RGBA')
sheet.putalpha(alpha)

cell = sheet.width / len(NAMES)
for i, name in enumerate(NAMES):
    piece = sheet.crop((round(cell * i), 0, round(cell * (i + 1)), sheet.height))
    piece = piece.crop(piece.getchannel('A').point(lambda v: 255 if v > 40 else 0).getbbox())
    piece.thumbnail((92, 92), Image.LANCZOS)
    square = Image.new('RGBA', (96, 96))
    square.paste(piece, ((96 - piece.width) // 2, (96 - piece.height) // 2))
    square.save(out / f'stat-{name}.webp', quality=90, method=6)
    print(f'stat-{name}.webp', piece.size)
