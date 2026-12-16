"""Makes the medium and low quality copies of the heavy pictures the game loads, into the mid and low folders under
public/assets and public/map.

Run it again after any of those pictures changes. The paths must match what src/quality.ts rewrites.

    python scripts/make-low-images.py
"""
from __future__ import annotations

from pathlib import Path

from PIL import Image

public = Path(__file__).resolve().parents[1] / 'public'
assets = public / 'assets'


def save(source: Path, target: Path, quality: int, width: int | None = None) -> None:
    picture = Image.open(source)
    if width and picture.width > width:
        picture = picture.resize((width, round(picture.height * width / picture.width)), Image.LANCZOS)
    target.parent.mkdir(parents=True, exist_ok=True)
    picture.save(target, 'WEBP', quality=quality, alpha_quality=100, method=6)


# name: (buildings and scene, map, village background, width of the village background)
tiers = {'mid': (80, 80, 80, None), 'low': (65, 60, 65, 1920)}

for tier, (sprites, world, background, width) in tiers.items():
    save(assets / 'bg' / 'village_base.webp', assets / tier / 'bg' / 'village_base.webp', background, width)
    for folder in ('scene', 'buildings'):
        for source in sorted((assets / folder).glob('*.webp')):
            save(source, assets / tier / folder / source.name, sprites)
    save(public / 'map' / 'world.webp', public / 'map' / tier / 'world.webp', world)
    for village in range(1, 5):
        name = f'village_t{village}.webp'
        save(public / 'map' / name, public / 'map' / tier / name, sprites)
