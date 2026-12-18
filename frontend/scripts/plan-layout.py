"""Plans where the villages stand on the 100 x 100 map and draws it.

Villages fill a disc around the middle of the map, working outwards. Inside the disc players, bandit villages and
free places alternate evenly, so there is room for newcomers between them. The very middle and the outer rim are
left out. One player can be sent far out (--far).
Usage: python scripts/plan-layout.py --players 16 --bandits 6 [--far 1] [--out layout.png]
"""
import argparse
import json
import math
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
p = argparse.ArgumentParser()
p.add_argument("--players", type=int, default=16)
p.add_argument("--bandits", type=int, default=6)
p.add_argument("--free", type=float, default=0.6, help="free places kept between villages, as a share of players+bandits")
p.add_argument("--far", type=int, default=1, help="players sent to the outer band")
p.add_argument("--skip-centre", type=int, default=3, help="innermost places nobody gets")
p.add_argument("--skip-rim", type=int, default=10, help="outermost places nobody gets")
p.add_argument("--out", default="layout.png")
p.add_argument("--villages", help="JSON list of {name,x,y} (bandits are named 'bandit'); sets the counts and labels the picture")
p.add_argument("--far-at", default=None, help="X,Y on the 1600 px picture: the far player takes the place nearest to it instead of the rim")
p.add_argument("--min-bandits", type=int, default=0, help="at least this many bandit villages, placed along the rim")
p.add_argument("--move-bandit", action="append", default=[], help="FROMX,FROMY:TOX,TOY on the 1600 px picture; moves the bandit nearest FROM to the place nearest TO")
p.add_argument("--pin", action="append", default=[], help="NAME=X,Y on the 1600 px picture: that player takes the player place nearest to it")
p.add_argument("--seed", type=int, default=None, help="shuffle the players that are not pinned (default: by the direction of their old village)")
p.add_argument("--to-free", action="append", default=[], help="NAME=X,Y: the player moves to the free place nearest to that point; the place he leaves becomes free")
p.add_argument("--export", default=None, help="write the final assignment (role, name, cell) as JSON")
p.add_argument("--far-name", default=None, help="the player sent to the outer band")
a = p.parse_args()
live = json.loads(Path(a.villages).read_text()) if a.villages else None
if live:
    a.bandits = sum(1 for v in live if v["name"] == "bandit")
    a.players = len(live) - a.bandits
    a.far = 1 if a.far_name else 0
a.bandits = max(a.bandits, a.min_bandits)

data = json.loads((ROOT / "src/mapSlots.json").read_text())
slots = data["slots"]
size = data["size"]
cx = cy = (size - 1) / 2
by_distance = sorted(slots, key=lambda s: math.hypot(s["x"] - cx, s["y"] - cy))
usable = by_distance[a.skip_centre: len(by_distance) - a.skip_rim]
outer = by_distance[len(by_distance) - a.skip_rim:]  # the rim: only the far player goes here

rim_bandits = a.min_bandits > 0
inner_bandits = 0 if rim_bandits else a.bandits
need = a.players - a.far + inner_bandits + math.ceil((a.players - a.far + inner_bandits) * a.free)
disc = usable[:min(need, len(usable))]


def spread_order(items):
    """Order places so every prefix is evenly spread: each next one is the farthest from those chosen."""
    left = list(items)
    first = max(left, key=lambda s: math.atan2(s["y"] - cy, s["x"] - cx))
    order = [left.pop(left.index(first))]
    while left:
        nxt = max(left, key=lambda s: min(math.hypot(s["px"] - o["px"], s["py"] - o["py"]) for o in order))
        order.append(left.pop(left.index(nxt)))
    return order


order = spread_order(disc)
roles = {}
n_players = a.players - a.far
# Spread order: bandits first, then free places, so each is evenly spread; players take the rest.
if rim_bandits:
    ring = list(by_distance[len(by_distance) - max(a.skip_rim, a.bandits):])
    bandit_places = spread_order(ring)[:a.bandits]
    outer = [s_ for s_ in outer if s_ not in bandit_places]
    free_places = order[:len(disc) - n_players]
else:
    bandit_places = order[:a.bandits]
    free_places = order[a.bandits:a.bandits + (len(disc) - n_players - a.bandits)]
for s in bandit_places:
    roles[s["id"]] = "bandit"
for s in free_places:
    roles[s["id"]] = "free"
for s in disc:
    roles.setdefault(s["id"], "player")
far = []
if a.far:
    # Far players: the rim places farthest from everything else.
    taken = [s for s in disc if roles[s["id"]] != "free"]
    for _ in range(a.far):
        if a.far_at:
            fx, fy = (float(v) * data["image"] / 1600 for v in a.far_at.split(","))
            best = min((s for s in slots if roles.get(s["id"]) in (None, "free")), key=lambda s: math.hypot(s["px"] - fx, s["py"] - fy))
        else:
            best = max(outer, key=lambda s: min(math.hypot(s["px"] - t["px"], s["py"] - t["py"]) for t in taken + far))
        far.append(best)
        roles[best["id"]] = "far"

labels = {}
if live:
    old_c = 24.5
    ang = lambda x, y, c: math.atan2(y - c, x - c)
    players = [v for v in live if v["name"] != "bandit" and v["name"] != a.far_name]
    players.sort(key=lambda v: ang(v["x"], v["y"], old_c))
    place_ids = [s_ for s_ in disc if roles[s_["id"]] == "player"]
    place_ids.sort(key=lambda s_: ang(s_["x"], s_["y"], cx))
    if a.pin or a.seed is not None:
        import random
        free_ids = list(place_ids)
        for pin in a.pin:
            nm, xy = pin.split("=")
            fx, fy = (float(v) * data["image"] / 1600 for v in xy.split(","))
            spot = min(free_ids, key=lambda s_: math.hypot(s_["px"] - fx, s_["py"] - fy))
            free_ids.remove(spot)
            labels[spot["id"]] = nm
        rest = [v for v in players if v["name"] not in labels.values()]
        if a.seed is not None:
            random.Random(a.seed).shuffle(rest)
        for v, spot in zip(rest, free_ids):
            labels[spot["id"]] = v["name"]
    else:
        for v, s_ in zip(players, place_ids):
            labels[s_["id"]] = v["name"]
    if a.far_name and far:
        labels[far[0]["id"]] = a.far_name

for move in a.to_free:
    nm, xy = move.split("=")
    fx, fy = (float(v) * data["image"] / 1600 for v in xy.split(","))
    old = next(i for i, n_ in labels.items() if n_ == nm)
    spot = min((s_ for s_ in slots if roles.get(s_["id"]) == "free"), key=lambda s_: math.hypot(s_["px"] - fx, s_["py"] - fy))
    roles[old] = "free"
    roles[spot["id"]] = "player"
    del labels[old]
    labels[spot["id"]] = nm


def near(x, y, pool):
    fx, fy = x * data["image"] / 1600, y * data["image"] / 1600
    return min(pool, key=lambda s_: math.hypot(s_["px"] - fx, s_["py"] - fy))


for move in a.move_bandit:
    src, dst = (tuple(float(v) for v in part.split(",")) for part in move.split(":"))
    mine = near(*src, [s_ for s_ in slots if roles.get(s_["id"]) == "bandit"])
    there = near(*dst, [s_ for s_ in slots if roles.get(s_["id"]) in (None, "free")])
    del roles[mine["id"]]
    roles[there["id"]] = "bandit"

counts = {k: sum(1 for v in roles.values() if v == k) for k in ("player", "bandit", "free", "far")}
print(counts, "of", len(slots), "places; unused:", len(slots) - len(roles))

if a.export:
    out = [{"id": s_["id"], "x": s_["x"], "y": s_["y"], "role": roles[s_["id"]], "name": labels.get(s_["id"])} for s_ in slots if s_["id"] in roles]
    Path(a.export).write_text(json.dumps(out, indent=1))

img = Image.open(ROOT / "public/assets/map.webp").convert("RGB")
scale = 1600 / img.size[0]
img = img.resize((1600, 1600), Image.LANCZOS)
d = ImageDraw.Draw(img, "RGBA")
colours = {"player": (40, 120, 255, 255), "bandit": (210, 40, 40, 255), "free": (255, 255, 255, 255), "far": (255, 200, 0, 255)}
for s in slots:
    x, y = s["px"] * scale, s["py"] * scale
    role = roles.get(s["id"])
    if role is None:
        d.ellipse([x - 7, y - 7, x + 7, y + 7], outline=(0, 0, 0, 170), width=2)
        continue
    r = 17 if role != "free" else 13
    if role == "free":
        d.ellipse([x - r, y - r, x + r, y + r], outline=colours[role], width=4)
    else:
        d.ellipse([x - r, y - r, x + r, y + r], fill=colours[role], outline=(255, 255, 255, 255), width=3)
d.ellipse([cx / size * 1600 - 6, cy / size * 1600 - 6, cx / size * 1600 + 6, cy / size * 1600 + 6], fill=(255, 0, 255, 255))
for s in slots:
    if s["id"] in labels:
        x, y = s["px"] * scale, s["py"] * scale
        d.text((x + 20, y - 8), labels[s["id"]], fill=(255, 255, 255, 255), stroke_width=2, stroke_fill=(0, 0, 0, 255), font_size=18)
img.save(a.out)
print("saved", a.out)
