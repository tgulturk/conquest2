"""Makes the logo for the screen out of the big frontend/public/assets/logo.webp: trimmed to the drawing and 640 wide.

Run from the repository root: python frontend/scripts/make-logo.py (needs Pillow).
"""
from pathlib import Path

from PIL import Image

assets = Path(__file__).resolve().parents[1] / 'public' / 'assets'
logo = Image.open(assets / 'logo.webp').convert('RGBA')
logo = logo.crop(logo.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox())
logo = logo.resize((640, round(640 * logo.height / logo.width)), Image.LANCZOS)
logo.save(assets / 'logo-small.webp', quality=90, method=6)
print(logo.size)
