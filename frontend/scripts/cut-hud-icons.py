"""Cuts the five icons of the resource bar out of docs/art/bilgilendirme.jpeg into transparent webps.

Run from the repository root: python frontend/scripts/cut-hud-icons.py (needs Pillow and numpy).
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

root = Path(__file__).resolve().parents[2]
picture = Image.open(root / 'docs' / 'art' / 'bilgilendirme.jpeg').convert('RGB')
out = root / 'frontend' / 'public' / 'assets' / 'hud'
out.mkdir(parents=True, exist_ok=True)
k = picture.width / 2576  # the boxes were measured on the picture shown at 2576 wide

boxes = {
    'wood': (700, 50, 785, 125),
    'clay': (935, 50, 1020, 125),
    'iron': (1165, 50, 1255, 125),
    'storage': (1400, 50, 1490, 125),
    'population': (1641, 50, 1715, 125),
}

for name, box in boxes.items():
    crop = picture.crop(tuple(round(v * k) for v in box))
    pixels = np.array(crop).astype(int)
    edge = np.concatenate([pixels[0], pixels[-1], pixels[:, 0], pixels[:, -1]])
    background = np.median(edge, axis=0)
    distance = np.abs(pixels - background).max(axis=2)
    mask = Image.fromarray(((distance > 20) * 255).astype('uint8'))
    mask = mask.filter(ImageFilter.MedianFilter(3)).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.MinFilter(5))
    # whatever the outside cannot reach belongs to the icon
    padded = Image.new('L', (mask.width + 2, mask.height + 2), 0)
    padded.paste(mask, (1, 1))
    ImageDraw.floodfill(padded, (0, 0), 128)
    mask = padded.point(lambda v: 0 if v == 128 else 255).crop((1, 1, mask.width + 1, mask.height + 1))
    mask = mask.filter(ImageFilter.GaussianBlur(0.8))
    icon = crop.convert('RGBA')
    icon.putalpha(mask)
    icon = icon.crop(mask.point(lambda v: 255 if v > 40 else 0).getbbox())
    icon.save(out / f'icon-{name}.webp', lossless=True, method=6)
    print(name, icon.size)
