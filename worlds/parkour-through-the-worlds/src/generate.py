"""Generate the Parkour Through the Worlds datapack (and the path file the bot test uses).

The course is about 490 jumps through 24 themed zones. Each jump is picked from the jump
catalogue below (JUMPS), which rates every jump type from 0 (a hop onto a wide platform) to
1 (expert: 4-block gaps, 3-up-1 jumps, jumps around walls, head-hitters). The difficulty of
jump i follows DIFFICULTY(i), which rises quickly and smoothly from start to finish.

The course snakes back and forth in long rows, with a checkpoint every CP_EVERY jumps.

Run: python3 src/generate.py          (the course)
     python3 src/generate.py --lab    (a test course with every jump type, for the bot)
"""
import json
import math
import random
import sys
import zipfile
from pathlib import Path

VERSION = "3.0.0"
NS = "ptw"
DATA_FORMAT = 101  # data pack format of Minecraft 26.1
BUILD_Y = 200      # the course floats at this height in any world
SEED = 26          # the course is the same every time the script runs

ROOT = Path(__file__).resolve().parent.parent
LAB = any(a.startswith("--lab") for a in sys.argv)

DIRS = {"E": (1, 0), "S": (0, 1), "W": (-1, 0), "N": (0, -1)}
YAW = {"E": -90, "S": 0, "W": 90, "N": 180}
FACING = {(1, 0): "east", (-1, 0): "west", (0, 1): "south", (0, -1): "north"}

TOTAL_JUMPS = 340  # plus the run-ups the hard jumps need: about 490 jumps in all
CP_EVERY = 12       # a checkpoint pad after every 12 jumps
CP_SIZE = 5         # checkpoint pads are 5x5
LOBBY = 7           # start platform is 7x7
ROW = 150           # the course runs in rows this long (east, then west, ...)
ROW_GAP = 40        # rows are this far apart (the turns run south between them)
Y_BAND = (-24, 30)  # the course stays within this height range of the start


def DIFFICULTY(i, n):
    """Target difficulty (0..1) of jump i of n: rises quickly from the start, then steadily."""
    x = i / max(1, n - 1)
    return min(1.0, 0.02 + 0.98 * x ** 0.8)


# --- Zones: name, then blocks: b = main jump block, alt = second jump block, pad = platforms
# and checkpoint pads, wall = neo walls and climbing walls, ceil = head-hitter ceilings,
# fence = post landings, rod = thin rod landings, decor = (hanging pillar, cap), light.
def Z(name, b, alt, pad, wall, decor, light="lantern", fence="oak_fence", rod="lightning_rod", ceil=None):
    return {"name": name, "block": b, "alt": alt, "pad": pad, "wall": wall, "ceil": ceil or wall,
            "fence": fence, "rod": rod, "decor": decor, "light": light}


ZONES = [
    Z("Plains", "grass_block", "oak_planks", "moss_block", "oak_log", ("oak_log", "oak_leaves[persistent=true]")),
    Z("Flower Forest", "moss_block", "birch_planks", "grass_block", "birch_log", ("birch_log", "flowering_azalea_leaves[persistent=true]")),
    Z("Cherry Grove", "cherry_planks", "pink_terracotta", "cherry_planks", "cherry_log",
      ("cherry_log", "cherry_leaves[persistent=true]"), fence="cherry_fence"),
    Z("Savanna", "coarse_dirt", "acacia_planks", "acacia_planks", "acacia_log", ("acacia_log", "acacia_leaves[persistent=true]"),
      fence="acacia_fence"),
    Z("Desert", "sandstone", "chiseled_sandstone", "smooth_sandstone", "cut_sandstone", ("sandstone", "cut_sandstone"),
      fence="sandstone_wall"),
    Z("Badlands", "terracotta", "orange_terracotta", "red_sandstone", "red_terracotta", ("yellow_terracotta", "white_terracotta"),
      fence="red_sandstone_wall"),
    Z("Jungle", "jungle_log", "mossy_cobblestone", "jungle_planks", "jungle_log", ("jungle_log", "jungle_leaves[persistent=true]"),
      fence="jungle_fence"),
    Z("Swamp", "mud_bricks", "mangrove_planks", "packed_mud", "mangrove_log", ("mangrove_roots", "mangrove_leaves[persistent=true]"),
      fence="mangrove_fence"),
    Z("Mushroom Island", "mycelium", "red_mushroom_block", "brown_mushroom_block", "mushroom_stem",
      ("mushroom_stem", "red_mushroom_block"), light="shroomlight"),
    Z("Ocean", "prismarine", "sea_lantern", "dark_prismarine", "prismarine_bricks", ("prismarine_bricks", "sea_lantern"),
      light="sea_lantern", fence="prismarine_wall"),
    Z("Snowy Taiga", "spruce_planks", "snow_block", "spruce_planks", "spruce_log", ("spruce_log", "spruce_leaves[persistent=true]"),
      fence="spruce_fence"),
    Z("Ice Spikes", "packed_ice", "snow_block", "snow_block", "packed_ice", ("packed_ice", "snow_block")),
    Z("Mountain Peaks", "stone", "calcite", "snow_block", "stone_bricks", ("stone", "calcite"), fence="cobblestone_wall"),
    Z("Lush Caves", "moss_block", "clay", "moss_block", "rooted_dirt", ("rooted_dirt", "flowering_azalea_leaves[persistent=true]"),
      light="glow_lichen[down=true]"),
    Z("Dripstone Caves", "dripstone_block", "calcite", "tuff", "dripstone_block", ("dripstone_block", "tuff"), fence="tuff_wall"),
    Z("Mineshaft", "oak_planks", "cobblestone", "spruce_planks", "oak_log", ("oak_fence", "oak_planks"), fence="oak_fence"),
    Z("Deep Dark", "deepslate_tiles", "sculk", "polished_deepslate", "deepslate_bricks", ("deepslate_bricks", "sculk"),
      light="soul_lantern", fence="deepslate_tile_wall"),
    Z("Stronghold", "stone_bricks", "mossy_stone_bricks", "cracked_stone_bricks", "stone_bricks", ("stone_bricks", "chiseled_stone_bricks"),
      fence="stone_brick_wall"),
    Z("Nether Wastes", "netherrack", "nether_bricks", "nether_bricks", "nether_bricks", ("netherrack", "magma_block"),
      light="glowstone", fence="nether_brick_fence"),
    Z("Crimson Forest", "crimson_nylium", "crimson_planks", "crimson_planks", "crimson_stem", ("crimson_stem", "nether_wart_block"),
      light="shroomlight", fence="crimson_fence"),
    Z("Warped Forest", "warped_nylium", "warped_planks", "warped_planks", "warped_stem", ("warped_stem", "warped_wart_block"),
      light="shroomlight", fence="warped_fence"),
    Z("Basalt Deltas", "polished_basalt", "blackstone", "smooth_basalt", "basalt", ("basalt", "magma_block"),
      light="glowstone", fence="blackstone_wall"),
    Z("Bastion", "polished_blackstone_bricks", "gilded_blackstone", "polished_blackstone", "blackstone",
      ("blackstone", "gold_block"), light="glowstone", fence="polished_blackstone_brick_wall"),
    Z("The End", "end_stone", "purpur_block", "end_stone_bricks", "purpur_pillar", ("purpur_pillar", "obsidian"),
      light="end_rod", rod="end_rod", fence="end_stone_brick_wall"),
]


# --- The jump catalogue -------------------------------------------------------------------
# A jump is (gap, up, side, landing): `gap` blocks of air between the edge you jump from and
# the edge you land on, `up` blocks higher (negative = lower), `side` blocks to the side.
# Landings: "plat" 3x3 platform, "strip" 1 deep x 3 wide, "block" one block, "run:L" an
# L-long runway, "fence" a fence/wall post, "rod" a thin rod, "ladder:H"/"vine:H" a wall you
# climb, "ice:L" a blue-ice runway.
# Extras: "hh" = head-hitter (a ceiling two blocks above where you jump from: it stops the
#         jump almost at once, so only a 1-block gap works),
#         "neo" = a wall straight ahead that you have to jump around.
# `needs`: "line" = must be approached at speed in a straight line (one sprint jump in line
# first), "run" = must be taken off a runway (head-hitters: you can't land under their
# ceiling, you have to run in under it). The generator adds those approaches.
def J(id, diff, gap, up, side, land, extra=None, needs=None, rare=False):
    return {"id": id, "diff": diff, "gap": gap, "up": up, "side": side, "land": land, "extra": extra, "needs": needs,
            "rare": rare}


JUMPS = [
    # easy: wide landings, short gaps
    J("plat-1", 0.00, 1, 0, 0, "plat"),
    J("plat-down", 0.02, 2, -1, 0, "plat"),
    J("plat-2", 0.03, 2, 0, 0, "plat"),
    J("plat-up", 0.05, 1, 1, 0, "plat"),
    J("strip-2", 0.07, 2, 0, 0, "strip"),
    J("strip-up", 0.08, 1, 1, 0, "strip"),
    J("block-1", 0.09, 1, 0, 0, "block"),
    J("block-down", 0.11, 2, -1, 0, "block"),
    J("block-2", 0.13, 2, 0, 0, "block"),
    J("block-up", 0.14, 1, 1, 0, "block"),
    J("vine", 0.15, 1, 0, 0, "vine:3"),
    J("plat-3", 0.16, 3, 0, 0, "plat"),
    J("run-2", 0.17, 2, 0, 0, "run:3"),
    J("block-2-side", 0.20, 2, 0, 1, "block"),
    J("ladder", 0.22, 1, 0, 0, "ladder:5"),
    # medium: sprint jumps onto single blocks, posts
    J("block-3", 0.25, 3, 0, 0, "block"),
    J("block-3-down", 0.27, 3, -1, 0, "block"),
    J("block-2-up", 0.29, 2, 1, 0, "block"),
    J("fence-1", 0.31, 1, 0, 0, "fence"),
    J("plat-4-down", 0.33, 4, -1, 0, "plat"),
    J("ice-run", 0.35, 1, 0, 0, "ice:6"),
    J("block-3-side", 0.38, 3, 0, 1, "block"),
    J("rod-1", 0.40, 1, 0, 0, "rod"),
    J("block-2-up-side", 0.41, 2, 1, 1, "block"),
    J("fence-2", 0.43, 2, 0, 0, "fence"),
    J("block-4-down", 0.46, 4, -1, 0, "block"),
    J("hh-1", 0.48, 1, 0, 0, "block", extra="hh", needs="run"),
    # hard: posts and rods further out, long drops at an angle
    J("rod-2", 0.54, 2, 0, 0, "rod"),
    J("block-4-down-side", 0.58, 4, -1, 1, "block"),
    J("block-3-up", 0.68, 3, 1, 0, "block", needs="run"),
    # expert: jumps around walls, the longest post and rod jumps, and a rod one block up
    J("fence-3-down", 0.76, 3, -1, 0, "fence", needs="run"),
    J("neo-1", 0.82, 1, 0, 0, "block", extra="neo", needs="plat"),
    J("rod-3", 0.86, 3, 0, 0, "rod", needs="line"),
    J("rod-2-up", 0.92, 2, 1, 0, "rod"),
    J("neo-2", 0.97, 2, 0, 0, "block", extra="neo", needs="plat"),
]
APPROACH = {"line": J("approach", 0.0, 2, 0, 0, "block"), "run": J("approach", 0.0, 1, 0, 0, "run:5"),
            "plat": J("approach", 0.0, 1, 0, 0, "plat")}


class Course:
    def __init__(self):
        self.blocks = {}      # (x, y, z) -> block
        self.decor = {}       # decoration, dropped wherever it would get in the way
        self.section = {}     # (x, y, z) -> build section
        self.sec = 0
        self.nodes = []       # bot path: {"blocks", "entry", "kind", "tpl", "via"?}
        self.markers = []     # (kind, id, x, y, z, yaw, floor, section)
        self.signs = []       # (x, y, z, facing, lines, section)
        self.cps = []         # checkpoint titles, by id
        self.solid_ok = set() # cells a flight path may pass next to (walls/ceilings it's meant to dodge)
        self.flights = []     # (from, to) for the clearance check
        self.route = []       # (pos, section, zone index, heading) after each jump
        self.scenery = 0
        self.ornaments = set()
        self.views = []

    def put(self, x, y, z, block):
        self.blocks[(x, y, z)] = block
        self.section[(x, y, z)] = self.sec

    def ornament(self, x, y, z, block):
        """Decoration that's part of the course (posts, arches): removed if it's in anyone's way."""
        if (x, y, z) not in self.blocks:
            self.put(x, y, z, block)
            self.ornaments.add((x, y, z))

    def node(self, blocks, kind, tpl="", entry=None, via=None):
        n = {"blocks": [list(b) for b in blocks], "entry": list(entry or blocks[0]), "kind": kind, "tpl": tpl}
        if via is not None:
            n["via"] = list(via)
        self.nodes.append(n)


def add(a, *bs):
    return tuple(sum(v) for v in zip(a, *bs))


def mul(v, k):
    return tuple(c * k for c in v)


class Walker:
    """Places jumps one after another from `pos` (the block you jump from)."""

    def __init__(self, c, pos, heading):
        self.c, self.pos, self.heading = c, pos, heading
        self.last = None       # last jump placed
        self.zone = ZONES[0]
        self.alt = False

    def frame(self):
        fx, fz = DIRS[self.heading]
        return (fx, 0, fz), (-fz, 0, fx)

    def place(self, j, side_sign=1):
        c, zone = self.c, self.zone
        f, r = self.frame()
        land, gap, up, side = j["land"], j["gap"], j["up"], j["side"] * side_sign
        start = self.pos
        near = add(start, mul(f, gap + 1), mul(r, side), (0, up, 0))
        kind, tpl = land.split(":")[0], j["id"]
        if j["extra"] == "hh":
            # ceiling 2 blocks above the head of someone standing on the take-off block
            for k in (0, 1):
                cell = add(start, mul(f, k), (0, 3, 0))
                c.put(*cell, zone["ceil"])
                c.solid_ok.add(cell)
        if j["extra"] == "neo":
            # a wall right in front, gap deep, from the line out to 2 blocks on the far side
            for k in range(1, gap + 1):
                for s in range(-2, 1):
                    for dy in (1, 2, 3):
                        cell = add(start, mul(f, k), mul(r, s * side_sign), (0, dy, 0))
                        c.put(*cell, zone["wall"])
                        c.solid_ok.add(cell)
            # go round the open end: aim at the middle of the gap, a block out to the side
            via = add(start, mul(f, (gap + 1) / 2), mul(r, 1.1 * side_sign))
        else:
            via = None
        if kind in ("plat", "strip"):
            depth = 3 if kind == "plat" else 1
            cells = [add(near, mul(f, a), mul(r, b)) for a in range(depth) for b in (-1, 1, 0)]  # front centre last
            for p in cells:
                c.put(*p, zone["pad"])
            entry = add(near, mul(f, depth // 2))
            c.node(cells, kind, tpl, entry=entry)
            self.pos = add(near, mul(f, depth - 1))
        elif kind in ("run", "ice"):
            length = int(land.split(":")[1])
            cells = [add(near, mul(f, a)) for a in range(length)]
            for p in cells:
                c.put(*p, zone["pad"] if kind == "run" else "blue_ice")
            c.node(cells, kind, tpl, entry=add(near, mul(f, 1)))
            self.pos = cells[-1]
        elif kind in ("ladder", "vine"):
            height = int(land.split(":")[1])
            c.put(*near, zone["block"])
            wall = add(near, f)
            for dy in range(1, height + 1):
                c.put(*add(wall, (0, dy, 0)), zone["wall"])
                if kind == "ladder":
                    c.put(*add(near, (0, dy, 0)), f"ladder[facing={FACING[(-f[0], -f[2])]}]")
                else:
                    c.put(*add(near, (0, dy, 0)), f"vine[{FACING[(f[0], f[2])]}=true]")
            top = add(wall, (0, height, 0))
            c.node([near], kind, tpl)
            c.node([top], "top", tpl)
            self.pos = top
        else:
            block = {"block": zone["alt"] if self.alt else zone["block"], "fence": zone["fence"], "rod": zone["rod"]}[kind]
            if kind == "block":
                self.alt = not self.alt
            if kind == "rod" and block in ("end_rod", "lightning_rod"):
                block += "[facing=up]"
            c.put(*near, block)
            c.node([near], kind, tpl, via=via)
            self.pos = near
        c.flights.append((start, near, j["extra"]))
        c.route.append((self.pos, c.sec, ZONES.index(zone), self.heading))
        self.last = j

    def decorate(self, n):
        """A pillar hanging below the course off to one side, with a light on top."""
        f, r = self.frame()
        s = 6 if n % 2 else -6
        base = add(self.pos, mul(r, s))
        for dy in range(-6, 0):
            self.c.decor.setdefault(add(base, (0, dy, 0)), (self.zone["decor"][0], self.c.sec))
        self.c.decor.setdefault(base, (self.zone["decor"][1], self.c.sec))
        self.c.decor.setdefault(add(base, (0, 1, 0)), (self.zone["light"], self.c.sec))


def checkpoint(c, w, cp_id, final=False, title="", sign=("", "", "", ""), gateway=False):
    """A 5x5 pad (7x7 gold for the finish) two blocks ahead; you leave from its far edge."""
    f, r = w.frame()
    size = 7 if final else CP_SIZE
    hs = size // 2
    centre = add(w.pos, mul(f, 2 + hs))
    pad = [add(centre, mul(f, a), mul(r, b)) for a in range(-hs, hs + 1) for b in range(-hs, hs + 1)]
    for p in pad:
        c.put(*p, "gold_block" if final else w.zone["pad"])
    c.put(*centre, "diamond_block" if final else "emerald_block")
    # lantern posts just outside the corners; a gateway arch where a new world starts
    zone = w.zone
    out = hs + 1
    for a in (-out, out):
        for b in (-out, out):
            post = add(centre, mul(f, a), mul(r, b))
            height = 5 if gateway or final else 2
            for dy in range(1, height + 1):
                c.ornament(*add(post, (0, dy, 0)), zone["wall"] if gateway or final else zone["fence"])
            c.ornament(*add(post, (0, height + 1, 0)), zone["light"] if zone["light"] not in ("end_rod", "glow_lichen[down=true]") else "lantern")
    if gateway or final:
        back = add(centre, mul(f, -9), mul(r, 5), (0, 6, 0))
        c.views.append([*back, YAW[w.heading] - 25, 22, zone["name"]])
        for b in (-out, out):          # beams along both sides
            for a in range(-out, out + 1):
                c.ornament(*add(centre, mul(f, a), mul(r, b), (0, 5, 0)), zone["wall"])
        for b in range(-out + 1, out):  # and across the way out, high above your head
            c.ornament(*add(centre, mul(f, out), mul(r, b), (0, 5, 0)), zone["block"] if zone["block"] != "grass_block" else zone["alt"])
            c.ornament(*add(centre, mul(f, -out), mul(r, b), (0, 5, 0)), zone["block"] if zone["block"] != "grass_block" else zone["alt"])
    yaw = YAW[w.heading]
    x, y, z = centre
    c.markers.append(("finish" if final else "cp", 99 if final else cp_id, x, y + 1, z, yaw, None, c.sec))
    c.node(pad, "finish" if final else "cp", entry=centre)
    corner = add(centre, mul(f, hs), mul(r, -hs))
    c.signs.append((*add(corner, (0, 1, 0)), FACING[(-f[0], -f[2])], list(sign), c.sec))
    c.cps.append(title)
    w.pos = add(centre, mul(f, hs))
    w.last = None


class Track:
    """The course's route: rows east and west, joined by short runs south."""

    def __init__(self, start_x):
        self.legs = []
        x0, x1 = start_x, start_x + ROW
        z = 0
        for k in range(200):
            east = k % 2 == 0
            self.legs.append(("E" if east else "W", z, x1 if east else x0))   # row along z = const
            self.legs.append(("S", x1 if east else x0, z + ROW_GAP))          # run south to the next row
            z += ROW_GAP
        self.i = 0

    def heading_for(self, pos):
        """Current heading, and how far the path is off the leg's line (to steer back)."""
        while True:
            d, line, end = self.legs[self.i]
            if d in ("E", "W"):
                along, off = pos[0], pos[2] - line
                done = along >= end if d == "E" else along <= end
            else:
                along, off = pos[2], pos[0] - line
                done = along >= end
            if not done:
                return d, off
            self.i += 1


def approached(last, needs):
    """Whether the jump just placed already gives the approach `needs` asks for."""
    if last is None:
        return False
    if needs == "run":
        return last["land"].startswith(("run", "ice"))
    if needs == "plat":
        return last["land"] == "plat"
    return last["side"] == 0 and last["gap"] >= 2 and not last["land"].startswith(("ladder", "vine")) \
        and last["extra"] is None


def pick(rng, target, recent, y_off):
    pool = []
    for j in JUMPS:
        if j["id"] in recent:
            continue
        climbs = j["land"].startswith(("ladder", "vine"))
        rise = j["up"] + (int(j["land"].split(":")[1]) if climbs else 0)
        if y_off + rise > Y_BAND[1] or (y_off <= Y_BAND[0] and rise < 0):
            continue
        if y_off < Y_BAND[0] + 6 and rise < 0 and rng.random() < 0.7:
            continue
        d = abs(j["diff"] - target)
        if d <= 0.07:
            pool.append((d, j))
    if not pool:
        return min(JUMPS, key=lambda j: abs(j["diff"] - target))
    weights = [(0.25 if j["rare"] else 1.0) / (0.02 + d) for d, j in pool]
    return rng.choices([j for _, j in pool], weights)[0]


def build_course(lab=False):
    rng = random.Random(SEED)
    c = Course()
    h = LOBBY // 2
    for x in range(-h, h + 1):
        for z in range(-h, h + 1):
            c.put(x, 0, z, "gold_block" if z == -h else "polished_andesite")
    c.markers.append(("lobby", 0, 0, 1, 0, YAW["E"], None, 0))
    c.node([(h, 0, 0)], "lobby", entry=(0, 0, 0))
    jumps_total = len(lab_plan()) if lab else TOTAL_JUMPS
    c.signs.append((-h, 1, -1, "east", ["Parkour", "Through the", "Worlds", f"{len(ZONES)} worlds"], 0))
    c.signs.append((-h, 1, 1, "east", ["Run east to", "start the timer", "Fall = back to", "checkpoint"], 0))
    w = Walker(c, (h, 0, 0), "E")
    track = Track(h)
    if lab:
        return build_lab(c, w, track)
    n_sec = math.ceil(TOTAL_JUMPS / CP_EVERY)
    zone_of = lambda sec: min(len(ZONES) - 1, sec * len(ZONES) // n_sec)  # worlds change at checkpoints
    recent = []
    since_cp, cp_id = 0, 0
    i = 0
    while i < TOTAL_JUMPS:
        zi = zone_of(c.sec)
        w.zone = ZONES[zi]
        heading, off = track.heading_for(w.pos)
        turned = heading != w.heading
        w.heading = heading
        target = DIFFICULTY(i, TOTAL_JUMPS)
        j = pick(rng, target, recent[-2:], w.pos[1])
        if turned and (j["needs"] or j["extra"] == "neo" or j["land"] in ("fence", "rod")):
            # a turn: one easy jump on the new heading first, so long jumps and posts get a straight run
            j = APPROACH["line"]
        elif not j["needs"] and w.last and w.last["land"] in ("fence", "rod") and \
                (j["gap"] >= 3 or (j["gap"] >= 2 and (j["up"] > 0 or j["side"]))):
            # you stop dead on a post or rod: a long jump after one needs somewhere to run from
            w.place(APPROACH["plat"])
            heading2, off = track.heading_for(w.pos)
            if heading2 != w.heading:
                continue
        elif j["needs"] and not approached(w.last, j["needs"]):
            w.place(APPROACH[j["needs"]])
            heading2, off = track.heading_for(w.pos)
            if heading2 != w.heading:
                continue
        side_sign = -1 if off > 0 else 1 if off < 0 else rng.choice((-1, 1))
        w.place(j, side_sign)
        recent.append(j["id"])
        i += 1
        since_cp += 1
        if i % 3 == 1:
            w.decorate(i)
        if since_cp >= CP_EVERY and i < TOTAL_JUMPS:
            cp_id += 1
            nzi = zone_of(c.sec + 1)
            nz = ZONES[nzi]
            new_zone = nzi != zi
            title = f"next: {nz['name']}" if new_zone else f"{nz['name']}"
            sign = ([f"Checkpoint {cp_id}", "Next world:", nz["name"], ""] if new_zone
                    else [f"Checkpoint {cp_id}", nz["name"], "", ""])
            w.zone = nz
            checkpoint(c, w, cp_id, title=title, sign=sign, gateway=new_zone)
            c.sec += 1
            since_cp = 0
    checkpoint(c, w, 99, final=True, title="", sign=("FINISH", "Well done!", "", ""))
    finish_course(c)
    return c


def lab_plan():
    """Every catalogue jump, three ways: from a platform, after a sprint jump in line, off a runway.
    `--lab=id,id` tests just those jumps."""
    only = next((a.split("=", 1)[1].split(",") for a in sys.argv if a.startswith("--lab=")), None)
    plan = []
    for j in JUMPS:
        if only and j["id"] not in only:
            continue
        for how in ("plat", "line", "run"):
            plan.append((j, how))
    return plan


def build_lab(c, w, track):
    """A test course: each jump type in turn, each starting from a rest platform."""
    rest = J("rest", 0.0, 1, 0, 0, "plat")
    for n, (j, how) in enumerate(lab_plan()):
        w.zone = ZONES[n % len(ZONES)]
        heading, _ = track.heading_for(w.pos)
        w.heading = heading
        w.place(rest)
        c.nodes[-1]["kind"] = "plat"
        c.nodes[-1]["seg"] = f"{j['id']}@{how}"
        if how == "line":
            w.place(APPROACH["line"])
        elif how == "run":
            w.place(APPROACH["run"])
        w.place(j)
        if n % 12 == 11:
            c.sec += 1
    w.place(rest)
    checkpoint(c, w, 99, final=True, title="", sign=("FINISH", "", "", ""))
    finish_course(c)
    return c


def finish_course(c):
    """Drop decoration that gets in the way, check head room, and work out fall heights."""
    near = set()
    keep_clear = set(c.blocks)
    for a, b, _ in c.flights:  # the air a jump flies through counts as course too
        for k in range(1, 12):
            u = k / 12
            keep_clear.add((round(a[0] + (b[0] - a[0]) * u), max(a[1], b[1]), round(a[2] + (b[2] - a[2]) * u)))
    for (x, y, z) in keep_clear:
        for dx in range(-2, 3):
            for dz in range(-2, 3):
                for dy in range(-7, 5):
                    near.add((x + dx, y + dy, z + dz))
    for p, (b, s) in c.decor.items():
        if p not in near and p not in c.blocks:
            c.blocks[p] = b
            c.section[p] = s
    # head room: nothing solid in the 3 blocks above any landing, or along a flight line,
    # except the walls and ceilings a jump is built around
    attached = ("ladder", "vine", "lantern", "soul_lantern", "end_rod", "glow_lichen", "lightning_rod")
    bad = []
    for n in c.nodes:
        for b in n["blocks"]:
            for dy in (1, 2):
                q = (b[0], b[1] + dy, b[2])
                if q in c.blocks and q not in c.solid_ok and not c.blocks[q].startswith(attached) \
                        and n["kind"] not in ("ladder", "vine"):
                    bad.append((n["tpl"], b, q, c.blocks[q]))
    for a, b, extra in c.flights:
        if extra:
            continue
        steps = 12
        for k in range(1, steps):
            t = k / steps
            px, pz = a[0] + (b[0] - a[0]) * t, a[2] + (b[2] - a[2]) * t
            py = max(a[1], b[1])
            for dy in (1, 2):
                q = (round(px), py + dy, round(pz))
                if q in c.blocks and q not in c.solid_ok and not c.blocks[q].startswith(attached):
                    bad.append(("flight", a, q, c.blocks[q]))
    # ornaments in the way go; anything else in the way is a bug
    for _, _, q, _ in bad:
        if q in c.ornaments:  # take the whole post or arch column, not just the cell in the way
            for dy in range(-7, 8):
                o = (q[0], q[1] + dy, q[2])
                if o in c.ornaments:
                    c.blocks.pop(o, None)
                    c.section.pop(o, None)
    bad = [x for x in bad if x[2] not in c.ornaments]
    if bad:
        raise SystemExit(f"blocked head room: {bad[:5]} ({len(bad)} in all)")
    # fall height for each section: 3 below its lowest block
    low = {}
    for p, s in c.section.items():
        low[s] = min(low.get(s, p[1]), p[1])
    lowest = min(low.values())
    def floor(kind, s, y):
        if LAB:
            return lowest - 60  # the lab bot retries a missed jump itself
        return min(low.get(s, y), low.get(s + 1, y) if kind != "finish" else y) - 3
    c.markers = [(k, i, x, y, z, yaw, floor(k, s, y), s) for (k, i, x, y, z, yaw, _, s) in c.markers]
    if not LAB:
        c.scenery = add_scenery(c, low)


# --- Scenery -------------------------------------------------------------------------------
# Floating islands off to the sides of the route and below it, themed for each world. They're
# kept out of reach: nothing within REACH blocks of the route (sideways) unless it's below the
# fall line, so a falling player is sent back before landing on scenery, and nobody can use an
# island as a shortcut.
REACH = 8


def _h(*v):
    """A repeatable pseudo-random number in [0, 1) from integers."""
    n = 0
    for x in v:
        n = (n * 1000003 + int(x) * 7919 + 12345) & 0xFFFFFFFF
    n ^= n >> 13
    n = (n * 0x5BD1E995) & 0xFFFFFFFF
    n ^= n >> 15
    return (n & 0xFFFFFF) / 0x1000000


LEAF = "[persistent=true]"
SCENES = {
    # name: (top, body, underside, features)
    "Plains": ("grass_block", "dirt", "stone", ["tree:oak_log:oak_leaves", "flowers:poppy,dandelion,oxeye_daisy,cornflower,short_grass"]),
    "Flower Forest": ("grass_block", "dirt", "stone", ["tree:birch_log:birch_leaves",
                      "flowers:allium,azure_bluet,red_tulip,orange_tulip,pink_tulip,lily_of_the_valley,cornflower,blue_orchid"]),
    "Cherry Grove": ("grass_block", "dirt", "stone", ["tree:cherry_log:cherry_leaves", "flowers:pink_petals,pink_petals,short_grass"]),
    "Savanna": ("grass_block", "coarse_dirt", "stone", ["flattree:acacia_log:acacia_leaves", "flowers:short_grass,short_grass,dead_bush"]),
    "Desert": ("sand", "sandstone", "sandstone", ["cactus", "flowers:dead_bush", "pillar:cut_sandstone:chiseled_sandstone"]),
    "Badlands": ("red_sand", "terracotta", "orange_terracotta", ["mesa", "flowers:dead_bush"]),
    "Jungle": ("grass_block", "dirt", "mossy_cobblestone", ["bigtree:jungle_log:jungle_leaves", "flowers:fern,short_grass,melon"]),
    "Swamp": ("mud", "packed_mud", "mud_bricks", ["tree:mangrove_log:mangrove_leaves", "flowers:moss_carpet,blue_orchid,brown_mushroom"]),
    "Mushroom Island": ("mycelium", "dirt", "stone", ["mushroom:red_mushroom_block", "mushroom:brown_mushroom_block",
                        "flowers:red_mushroom,brown_mushroom"]),
    "Ocean": ("sand", "prismarine", "dark_prismarine", ["pillar:prismarine_bricks:sea_lantern",
              "flowers:dead_tube_coral,dead_brain_coral,dead_fire_coral,sea_pickle"]),
    "Snowy Taiga": ("snow_block", "dirt", "stone", ["spruce", "flowers:sweet_berry_bush[age=3],fern"]),
    "Ice Spikes": ("snow_block", "packed_ice", "packed_ice", ["spike:packed_ice", "spike:blue_ice"]),
    "Mountain Peaks": ("snow_block", "stone", "andesite", ["peak", "flowers:snow"]),
    "Lush Caves": ("moss_block", "clay", "stone", ["tree:oak_log:flowering_azalea_leaves", "flowers:azalea,moss_carpet,short_grass",
                   "hang:cave_vines[berries=true]"]),
    "Dripstone Caves": ("dripstone_block", "dripstone_block", "tuff", ["stalagmite", "hang:pointed_dripstone"]),
    "Mineshaft": ("cobblestone", "stone", "andesite", ["frame", "flowers:rail,cobweb"]),
    "Deep Dark": ("sculk", "deepslate", "cobbled_deepslate", ["pillar:deepslate_bricks:soul_lantern", "flowers:sculk_sensor,sculk_vein[down=true]"]),
    "Stronghold": ("stone_bricks", "stone", "cobblestone", ["ruin:stone_bricks:mossy_stone_bricks", "flowers:cobweb"]),
    "Nether Wastes": ("netherrack", "netherrack", "netherrack", ["pillar:nether_bricks:glowstone", "flowers:fire,nether_quartz_ore",
                      "hang:glowstone"]),
    "Crimson Forest": ("crimson_nylium", "netherrack", "netherrack", ["fungus:crimson_stem:nether_wart_block",
                       "flowers:crimson_roots,crimson_fungus", "hang:weeping_vines"]),
    "Warped Forest": ("warped_nylium", "netherrack", "netherrack", ["fungus:warped_stem:warped_wart_block",
                      "flowers:warped_roots,nether_sprouts,twisting_vines"]),
    "Basalt Deltas": ("blackstone", "basalt", "basalt", ["columns", "flowers:magma_block"]),
    "Bastion": ("polished_blackstone", "blackstone", "blackstone", ["ruin:polished_blackstone_bricks:gilded_blackstone",
                "flowers:iron_chain", "hang:iron_chain"]),
    "The End": ("end_stone", "end_stone", "end_stone", ["chorus", "pillar:obsidian:end_rod"]),
}
# blocks that hang from the block above them (placed top down), and other attached blocks
HANGING_BLOCKS = ("cave_vines", "weeping_vines", "pointed_dripstone[vertical_direction=down", "iron_chain", "lantern[hanging=true]")
PLANTS = ("poppy", "dandelion", "oxeye_daisy", "cornflower", "short_grass", "allium", "azure_bluet", "red_tulip", "orange_tulip",
          "pink_tulip", "lily_of_the_valley", "blue_orchid", "pink_petals", "dead_bush", "fern", "moss_carpet", "brown_mushroom",
          "red_mushroom", "dead_tube_coral", "dead_brain_coral", "dead_fire_coral", "sea_pickle", "sweet_berry_bush", "snow",
          "azalea", "rail", "cobweb", "sculk_sensor", "sculk_vein", "fire", "crimson_roots", "crimson_fungus", "warped_roots",
          "nether_sprouts", "twisting_vines", "cactus", "chorus", "pointed_dripstone")


class Scene:
    def __init__(self):
        self.blocks = {}  # (x, y, z) -> (block, build section)
        self.sec = 0

    def set(self, p, b, keep=True):
        if keep and p in self.blocks:
            return
        self.blocks[p] = (b, self.sec)


def island(s, cx, cy, cz, radius, theme, seed):
    top, body, under, features = theme
    depth = max(3, int(radius * 1.2))
    surface = []
    for x in range(cx - radius, cx + radius + 1):
        for z in range(cz - radius, cz + radius + 1):
            d = math.hypot(x - cx, z - cz) + _h(seed, x, z) * 0.9
            if d > radius:
                continue
            # how deep the island goes under this column: deepest in the middle
            col = int(depth * (1 - d / (radius + 1)) ** 0.8 + _h(seed, z, x) * 2)
            s.set((x, cy, z), top, keep=False)
            for k in range(1, col + 1):
                s.set((x, cy - k, z), under if k > col * 0.55 else body, keep=False)
            surface.append(((x, cy, z), d, col))
    # features on top
    for n, feat in enumerate(features):
        kind, *args = feat.split(":")
        r = _h(seed, n, 99)
        inner = [p for p, d, _ in surface if d < radius - 1.5]
        if not inner:
            continue
        spot = inner[int(r * len(inner))]
        x, y, z = spot
        if kind == "flowers":
            opts = args[0].split(",")
            for p, d, _ in surface:
                if d < radius - 0.5 and _h(seed, p[0], p[2], 7) < 0.33 and (p[0], p[1] + 1, p[2]) not in s.blocks:
                    s.set((p[0], p[1] + 1, p[2]), opts[int(_h(seed, p[2], p[0], 3) * len(opts))])
        elif kind == "hang":
            for p, d, col in surface:
                if d < radius - 1 and _h(seed, p[0], p[2], 11) < 0.25:
                    length = 2 + int(_h(seed, p[0], p[2], 5) * 4)
                    for k in range(length):
                        yy = y - col - 1 - k
                        b = args[0]
                        if b == "pointed_dripstone":
                            thick = "tip" if k == length - 1 else "frustum" if k == length - 2 else "middle"
                            b = f"pointed_dripstone[vertical_direction=down,thickness={thick}]"
                        elif b == "cave_vines[berries=true]":
                            b = "cave_vines[berries=true]" if k == length - 1 else "cave_vines_plant[berries=true]"
                        elif b == "weeping_vines":
                            b = "weeping_vines" if k == length - 1 else "weeping_vines_plant"
                        elif b == "glowstone":
                            if k > 1:
                                break
                            b = "glowstone_hang"
                        s.set((p[0], yy, p[2]), b)
        else:
            for k in range(1 + (radius >= 6)):
                q = inner[int(_h(seed, n, k, 5) * len(inner))]
                structure(s, q, kind, args, seed + k)


def structure(s, base, kind, args, seed):
    x, y, z = base
    y += 1
    if kind in ("tree", "bigtree", "flattree"):
        log, leaves = args
        h = 4 + int(_h(seed, 1) * 3) + (4 if kind == "bigtree" else 0)
        for k in range(h):
            s.set((x, y + k, z), log, keep=False)
        r = 3 if kind == "bigtree" else 2
        cy = y + h - (1 if kind != "flattree" else 0)
        for dx in range(-r - 1, r + 2):
            for dz in range(-r - 1, r + 2):
                for dy in range(-1, 3 if kind != "flattree" else 1):
                    if math.hypot(dx, dz, dy * 1.4) <= r + 0.5 + _h(seed, dx, dz, dy) * 0.6:
                        s.set((x + dx, cy + dy, z + dz), leaves + LEAF)
    elif kind == "spruce":
        h = 7 + int(_h(seed) * 4)
        for k in range(h):
            s.set((x, y + k, z), "spruce_log", keep=False)
        for k in range(2, h + 1):
            r = max(0, int((h - k) / 2.5)) + (k % 2)
            for dx in range(-r, r + 1):
                for dz in range(-r, r + 1):
                    if abs(dx) + abs(dz) <= r + 0.5:
                        s.set((x + dx, y + k, z + dz), "spruce_leaves" + LEAF)
        s.set((x, y + h + 1, z), "snow")
    elif kind == "mushroom":
        cap = args[0]
        h = 4 + int(_h(seed) * 3)
        for k in range(h):
            s.set((x, y + k, z), "mushroom_stem", keep=False)
        r = 3 if cap.startswith("brown") else 2
        for dx in range(-r, r + 1):
            for dz in range(-r, r + 1):
                if abs(dx) == r and abs(dz) == r:
                    continue
                s.set((x + dx, y + h, z + dz), cap)
                if cap.startswith("red") and (abs(dx) == r or abs(dz) == r):
                    for dy in (1, 2):
                        s.set((x + dx, y + h - dy, z + dz), cap)
    elif kind == "cactus":
        for k in range(2 + int(_h(seed) * 3)):
            s.set((x, y + k, z), "cactus", keep=False)
    elif kind in ("pillar", "ruin"):
        b, cap = args
        h = 3 + int(_h(seed) * 5)
        if kind == "pillar":
            for k in range(h):
                s.set((x, y + k, z), b, keep=False)
            s.set((x, y + h, z), cap, keep=False)
        else:
            # a broken wall with an arch
            for dx in range(-2, 3):
                for k in range(h - abs(dx)):
                    if dx in (-1, 0, 1) and k < 2:
                        continue
                    s.set((x + dx, y + k, z), cap if _h(seed, dx, k) < 0.3 else b, keep=False)
    elif kind == "mesa":
        bands = ["terracotta", "orange_terracotta", "yellow_terracotta", "white_terracotta", "red_terracotta", "brown_terracotta"]
        h = 6 + int(_h(seed) * 6)
        for k in range(h):
            r = 2 if k < h - 2 else 1
            for dx in range(-r, r + 1):
                for dz in range(-r, r + 1):
                    s.set((x + dx, y + k, z + dz), bands[(k + seed) % len(bands)], keep=False)
    elif kind == "spike":
        b = args[0]
        h = 8 + int(_h(seed) * 10)
        for k in range(h):
            r = 1 if k < h * 0.4 else 0
            for dx in range(-r, r + 1):
                for dz in range(-r, r + 1):
                    if abs(dx) + abs(dz) <= r:
                        s.set((x + dx, y + k, z + dz), b, keep=False)
    elif kind == "peak":
        h = 7 + int(_h(seed) * 6)
        for k in range(h):
            r = int((h - k) / 2.5)
            for dx in range(-r, r + 1):
                for dz in range(-r, r + 1):
                    if abs(dx) + abs(dz) <= r + 0.5:
                        top = k >= h - 3 or abs(dx) + abs(dz) >= r
                        s.set((x + dx, y + k, z + dz), "snow_block" if top and k > h * 0.5 else "calcite" if top else "stone", keep=False)
    elif kind == "stalagmite":
        h = 2 + int(_h(seed) * 4)
        for k in range(h):
            thick = "tip" if k == h - 1 else "frustum" if k == h - 2 else "middle" if k else "base"
            s.set((x, y + k, z), f"pointed_dripstone[vertical_direction=up,thickness={thick}]", keep=False)
    elif kind == "frame":
        for dy in range(4):
            s.set((x - 2, y + dy, z), "oak_log", keep=False)
            s.set((x + 2, y + dy, z), "oak_log", keep=False)
        for dx in range(-2, 3):
            s.set((x + dx, y + 4, z), "oak_planks", keep=False)
        s.set((x, y + 3, z), "lantern[hanging=true]", keep=False)
    elif kind == "fungus":
        stem, wart = args
        h = 5 + int(_h(seed) * 4)
        for k in range(h):
            s.set((x, y + k, z), stem, keep=False)
        for dx in range(-2, 3):
            for dz in range(-2, 3):
                for dy in range(-2, 2):
                    if math.hypot(dx, dz, dy * 1.2) <= 2.6:
                        s.set((x + dx, y + h + dy, z + dz), "shroomlight" if _h(seed, dx, dz, dy) < 0.12 else wart)
    elif kind == "columns":
        for k in range(3):
            cx, cz = x + int(_h(seed, k) * 5) - 2, z + int(_h(seed, k, 1) * 5) - 2
            for dy in range(3 + int(_h(seed, k, 2) * 7)):
                s.set((cx, y + dy, cz), "basalt[axis=y]", keep=False)
    elif kind == "chorus":
        for k in range(2):
            cx, cz = x + int(_h(seed, k) * 3) - 1, z + int(_h(seed, k, 1) * 3) - 1
            h = 3 + int(_h(seed, k, 2) * 4)
            for dy in range(h):
                s.set((cx, y + dy, cz), "chorus_plant[up=true,down=true]", keep=False)
            s.set((cx, y + h, cz), "chorus_flower", keep=False)


def add_scenery(c, low):
    """Islands along the route: small ones beside it, big ones below it and between the rows,
    themed by world. Each island is checked whole: it must be out of reach of the route, or
    below the fall line there; if not it's moved lower, or left out."""
    floor_near = {}
    for p, s in c.section.items():
        fl = low.get(s, p[1]) - 3
        for dx in range(-REACH, REACH + 1):
            for dz in range(-REACH, REACH + 1):
                k = (p[0] + dx, p[2] + dz)
                if fl < floor_near.get(k, 10 ** 9):
                    floor_near[k] = fl
    placed = {}

    def fits(blocks):
        for q in blocks:
            if q in c.blocks or q in placed:
                return False
            fl = floor_near.get((q[0], q[2]))
            if fl is not None and q[1] >= fl - 2:
                return False
        return True

    def try_island(sec, cx, cy, cz, radius, theme, seed):
        for drop in (0, 10, 20):
            s = Scene()
            s.sec = sec
            island(s, cx, cy - drop, cz, radius, theme, seed)
            if fits(s.blocks):
                placed.update(s.blocks)
                return True
        return False

    for n, (pos, sec, zi, heading) in enumerate(c.route):
        theme = SCENES[ZONES[zi]["name"]]
        fx, fz = DIRS[heading]
        rx, rz = -fz, fx
        if n % 4 == 0:
            # beside the route, just out of reach, a little lower than it
            side = 1 if (n // 4) % 2 else -1
            radius = 3 + int(_h(n, 4) * 3)
            d = REACH + radius + 2 + int(_h(n, 2) * 6)
            try_island(sec, pos[0] + rx * side * d, pos[1] - 2 - int(_h(n, 3) * 6), pos[2] + rz * side * d, radius, theme, n)
        if n % 10 == 5:
            # a big one below the route
            off = int(_h(n, 5) * 10) - 5
            try_island(sec, pos[0] + rx * off, low.get(sec, pos[1]) - 12 - int(_h(n, 6) * 8), pos[2] + rz * off,
                       6 + int(_h(n, 7) * 4), theme, n + 7)
        if n % 14 == 9 and heading in ("E", "W"):
            # a large one out in the space between this row and the next, lower down
            d = ROW_GAP // 2 + int(_h(n, 8) * 6) - 3
            try_island(sec, pos[0], pos[1] - 10 - int(_h(n, 9) * 10), pos[2] + d, 8 + int(_h(n, 10) * 4), theme, n + 13)
    added = 0
    for p, (b, sec) in placed.items():
        c.blocks[p] = "glowstone" if b == "glowstone_hang" else b
        c.section[p] = sec
        added += 1
    return added


def sign_cmd(x, y, z, facing, lines):
    msgs = "[" + ",".join(json.dumps(s) for s in lines) + "]"
    return (f"setblock ~{x} ~{y} ~{z} oak_wall_sign[facing={facing}]{{is_waxed:1b,front_text:"
            f"{{has_glowing_text:1b,messages:{msgs}}}}}")


def fmt_time_fn():
    """Split @s ptw_time into minutes, seconds, tenths (scores) and a padded copy in storage."""
    return [
        f"scoreboard players operation @s {NS}_m = @s {NS}_time",
        f"scoreboard players operation @s {NS}_m /= #1200 {NS}_c",
        f"scoreboard players operation @s {NS}_s = @s {NS}_time",
        f"scoreboard players operation @s {NS}_s %= #1200 {NS}_c",
        f"scoreboard players operation @s {NS}_s /= #20 {NS}_c",
        f"scoreboard players operation @s {NS}_t = @s {NS}_time",
        f"scoreboard players operation @s {NS}_t %= #20 {NS}_c",
        f"scoreboard players operation @s {NS}_t /= #2 {NS}_c",
        f"execute store result storage {NS}:tmp m int 1 run scoreboard players get @s {NS}_m",
        f"execute store result storage {NS}:tmp s int 1 run scoreboard players get @s {NS}_s",
        f"execute store result storage {NS}:tmp t int 1 run scoreboard players get @s {NS}_t",
        f'data modify storage {NS}:tmp pad set value ""',
        f'execute if score @s {NS}_s matches ..9 run data modify storage {NS}:tmp pad set value "0"',
    ]


def functions(c):
    f = {}
    n_cps = len(c.cps) - 1  # the last entry is the finish
    # --- build ---
    # The course is built one section at a time (a section ends at a checkpoint): each
    # section's area is force-loaded, built and released, so no single command loads more
    # chunks than Minecraft allows.
    sections = sorted(set(c.section.values()))
    xs = [p[0] for p in c.blocks]
    zs = [p[2] for p in c.blocks]
    bounds = (min(xs) - 8, min(zs) - 8, max(xs) + 8, max(zs) + 8)
    f["build"] = [
        "# Build the course at height 200 above where you stand. Run once.",
        f"execute align xz positioned ~0.5 {BUILD_Y} ~0.5 run function {NS}:build_here",
    ]
    f["build_here"] = [
        f"kill @e[type=marker,tag={NS}]",
        f"data modify storage {NS}:state built set value 0b",
        "forceload add ~-8 ~-8 ~8 ~8",
        f"summon marker ~ ~ ~ {{Tags:[\"{NS}\",\"{NS}_origin\"]}}",
        'tellraw @a {"text":"Building Parkour Through the Worlds...","color":"yellow"}',
        f"schedule function {NS}:build_s{sections[0]} 20t",
    ]
    attached = ("ladder", "vine", "lantern", "soul_lantern", "end_rod", "glow_lichen", "lightning_rod")
    by_sec = {s: [] for s in sections}
    for pos, b in c.blocks.items():
        by_sec[c.section[pos]].append((pos, b))
    for k, s in enumerate(sections):
        items = by_sec[s]
        sx = [p[0] for p, _ in items] + [m[2] for m in c.markers if m[7] == s]
        sz = [p[2] for p, _ in items] + [m[4] for m in c.markers if m[7] == s]
        box = (min(sx) - 1, min(sz) - 1, max(sx) + 1, max(sz) + 1)
        nxt = f"schedule function {NS}:build_s{sections[k + 1]} 1t" if k + 1 < len(sections) else \
            f"schedule function {NS}:build_done 1t"
        f[f"build_s{s}"] = [f"execute at @e[type=marker,tag={NS}_origin,limit=1] run forceload add ~{box[0]} ~{box[1]} ~{box[2]} ~{box[3]}",
                            f"schedule function {NS}:build_s{s}_go 5t"]
        f[f"build_s{s}_go"] = [f"execute at @e[type=marker,tag={NS}_origin,limit=1] run function {NS}:build_s{s}_blocks",
                               f"execute at @e[type=marker,tag={NS}_origin,limit=1] run forceload remove ~{box[0]} ~{box[1]} ~{box[2]} ~{box[3]}",
                               nxt]
        def rank(b):
            if b.startswith(HANGING_BLOCKS):
                return 2
            return 1 if b.startswith(attached) or b.startswith(PLANTS) else 0
        order = sorted(items, key=lambda kv: (rank(kv[1]), -kv[0][1] if rank(kv[1]) == 2 else kv[0][1], kv[0]))
        # solid blocks bottom up, then what stands on them, then what hangs (top down)
        lines = [f"setblock ~{x} ~{y} ~{z} {b}" for (x, y, z), b in order]
        lines += [sign_cmd(*sg[:5]) for sg in c.signs if sg[5] == s]
        for kind, i, x, y, z, yaw, floor, ms in c.markers:
            if ms != s:
                continue
            tags = f'"{NS}","{NS}_cp"' + (f',"{NS}_lobby"' if kind == "lobby" else "") + (f',"{NS}_finish"' if kind == "finish" else "")
            # The marker carries its own number and fall height; ptw:init_marker reads them in once
            # its chunk's entities are loaded (that can be later than the build, far from the start).
            lines.append(f"summon marker ~{x} ~{y} ~{z} {{Tags:[{tags}],Rotation:[{yaw}f,0f],data:{{id:{i},drop:{y - floor}}}}}")
        f[f"build_s{s}_blocks"] = lines
    f["build_done"] = [f"execute at @e[type=marker,tag={NS}_origin,limit=1] run function {NS}:build_finish"]
    f["build_finish"] = [
        f'summon marker ~ ~1 ~ {{Tags:["{NS}_tmp"]}}',
        f"execute as @e[type=marker,tag={NS}_tmp,limit=1] run function {NS}:save_state",
        f"kill @e[type=marker,tag={NS}_tmp]",
        "forceload remove ~-8 ~-8 ~8 ~8",
        f"data modify storage {NS}:state built set value 1b",
        f"execute as @a run function {NS}:restart",
        'tellraw @a {"text":"Parkour Through the Worlds is ready! You\'re at the start.","color":"green"}',
    ]
    lobby_floor = next(m[6] for m in c.markers if m[0] == "lobby")
    ys = [p[1] for p in c.blocks]
    def add(score, n):
        return f"scoreboard players {'add' if n >= 0 else 'remove'} {score} {NS}_c {abs(n)}"
    f["save_state"] = [
        "# Run as a marker standing at the start. Saves where the course is, for restart and tracking.",
        *[f"execute store result storage {NS}:state l{a} double 0.5 run data get entity @s Pos[{i}] 2" for i, a in enumerate("xyz")],
        f"execute store result score #v {NS}_c run data get entity @s Pos[1]",
        add("#v", lobby_floor - 1),
        f"execute store result storage {NS}:state lfloor int 1 run scoreboard players get #v {NS}_c",
        "# the box everyone on the course is in",
        f"execute store result score #v {NS}_c run data get entity @s Pos[0]",
        add("#v", bounds[0]),
        f"execute store result storage {NS}:state x1 int 1 run scoreboard players get #v {NS}_c",
        f"execute store result score #v {NS}_c run data get entity @s Pos[1]",
        add("#v", min(ys) - 41),
        f"execute store result storage {NS}:state y1 int 1 run scoreboard players get #v {NS}_c",
        f"execute store result score #v {NS}_c run data get entity @s Pos[2]",
        add("#v", bounds[1]),
        f"execute store result storage {NS}:state z1 int 1 run scoreboard players get #v {NS}_c",
        f"data modify storage {NS}:state dx set value {bounds[2] - bounds[0]}",
        f"data modify storage {NS}:state dy set value {max(ys) - min(ys) + 60}",
        f"data modify storage {NS}:state dz set value {bounds[3] - bounds[1]}",
    ]

    # --- load / tick ---
    f["load"] = [
        f"scoreboard objectives add {NS}_c dummy",
        *[f"scoreboard players set #{n} {NS}_c {n}" for n in (2, 20, 1200)],
        *[f"scoreboard objectives add {NS}_{o} dummy" for o in ("id", "cp", "floor", "run", "time", "falls", "best", "y", "m", "s", "t")],
        f'scoreboard objectives add {NS}_board dummy {{"text":"Best times","color":"gold"}}',
        f"scoreboard objectives add {NS}_use minecraft.used:minecraft.carrot_on_a_stick",
        f"scoreboard objectives add {NS}_restart trigger",
        f"scoreboard objectives add {NS}_back trigger",
        f"scoreboard objectives setdisplay sidebar {NS}_board",
    ]
    f["tick"] = [
        f"execute as @e[type=marker,tag={NS}_cp,tag=!{NS}_init] run function {NS}:init_marker",
        f"execute if data storage {NS}:state {{built:1b}} run function {NS}:tick_players with storage {NS}:state",
    ]
    f["tick_players"] = [
        "# Everyone inside the course's box (saved at build time) is on the course.",
        f"$execute as @a[x=$(x1),y=$(y1),z=$(z1),dx=$(dx),dy=$(dy),dz=$(dz),gamemode=!spectator] at @s run function {NS}:player",
    ]
    f["player"] = [
        f"tag @s add {NS}_self",
        f"function {NS}:player_tick",
        f"tag @s remove {NS}_self",
    ]
    f["player_tick"] = [
        "# Anything that teleports you ends this tick for you, so the checks below don't use",
        "# your old position.",
        f"scoreboard players enable @s {NS}_restart",
        f"scoreboard players enable @s {NS}_back",
        f"execute unless score @s {NS}_cp matches 0.. run return run function {NS}:restart",
        f"execute if score @s {NS}_restart matches 1.. run return run function {NS}:restart",
        f"execute if score @s {NS}_back matches 1.. run return run function {NS}:back",
        f"execute if score @s {NS}_use matches 1.. run return run function {NS}:use_item",
        "# reached a new checkpoint?",
        f"execute as @e[type=marker,tag={NS}_cp,tag=!{NS}_lobby,tag=!{NS}_finish,distance=..3] "
        f"if score @s {NS}_id > @p[tag={NS}_self] {NS}_cp run function {NS}:reach_cp",
        "# left the start platform: start the timer",
        f"execute if score @s {NS}_run matches 0 if score @s {NS}_cp matches 0 run function {NS}:start_check with storage {NS}:state",
        "# fell below this section: back to the checkpoint",
        f"execute store result score @s {NS}_y run data get entity @s Pos[1]",
        f"execute if score @s {NS}_y < @s {NS}_floor run return run function {NS}:fall",
        "# never hungry on the course: you can't sprint with less than 3 food bars",
        "effect give @s saturation 1 0 true",
        f"execute if score @s {NS}_run matches 1 run scoreboard players add @s {NS}_time 1",
        f"execute if score @s {NS}_run matches 1 run function {NS}:hud",
        f"execute if score @s {NS}_run matches 1 if entity @e[type=marker,tag={NS}_finish,distance=..3.5] run function {NS}:finish",
    ]
    f["init_marker"] = [
        f"execute store result score @s {NS}_id run data get entity @s data.id",
        f"execute store result score @s {NS}_floor run data get entity @s Pos[1]",
        f"execute store result score #drop {NS}_c run data get entity @s data.drop",
        f"scoreboard players operation @s {NS}_floor -= #drop {NS}_c",
        f"tag @s add {NS}_init",
    ]
    f["restart"] = [
        "# Back to the start, timer reset.",
        f"scoreboard players set @s {NS}_restart 0",
        f"scoreboard players set @s {NS}_cp 0",
        f"scoreboard players set @s {NS}_run 0",
        f"scoreboard players set @s {NS}_time 0",
        f"scoreboard players set @s {NS}_falls 0",
        f"function {NS}:to_lobby with storage {NS}:state",
        f"function {NS}:give_items",
        'title @s actionbar {"text":"At the start: run east to begin","color":"yellow"}',
    ]
    f["to_lobby"] = [
        "$scoreboard players set @s ptw_floor $(lfloor)",
        "$tp @s $(lx) $(ly) $(lz) -90 0",
    ]
    f["give_items"] = [
        f'clear @s carrot_on_a_stick[custom_data={{{NS}:"back"}}]',
        f'clear @s carrot_on_a_stick[custom_data={{{NS}:"restart"}}]',
        f'item replace entity @s hotbar.7 with carrot_on_a_stick[custom_data={{{NS}:"back"}},item_model="minecraft:recovery_compass",'
        f'custom_name={{text:"Back to checkpoint",color:"green",italic:false}},unbreakable={{}}]',
        f'item replace entity @s hotbar.8 with carrot_on_a_stick[custom_data={{{NS}:"restart"}},item_model="minecraft:clock",'
        f'custom_name={{text:"Restart course",color:"red",italic:false}},unbreakable={{}}]',
    ]
    f["use_item"] = [
        f"scoreboard players set @s {NS}_use 0",
        f'execute if items entity @s weapon.mainhand carrot_on_a_stick[custom_data={{{NS}:"back"}}] run function {NS}:back',
        f'execute if items entity @s weapon.mainhand carrot_on_a_stick[custom_data={{{NS}:"restart"}}] run function {NS}:restart',
    ]
    f["back"] = [
        f"scoreboard players set @s {NS}_back 0",
        f"function {NS}:to_cp",
    ]
    f["start_check"] = [
        "# Uses the start's saved position, which works even before that area has loaded.",
        f"$execute unless entity @s[x=$(lx),y=$(ly),z=$(lz),distance=..5.2] run function {NS}:start",
    ]
    f["start"] = [
        f"scoreboard players set @s {NS}_run 1",
        f"scoreboard players set @s {NS}_time 0",
        f"scoreboard players set @s {NS}_falls 0",
        "playsound minecraft:block.note_block.pling master @s ~ ~ ~ 1 1.5",
    ]
    f["reach_cp"] = [
        "# as the checkpoint marker",
        f"scoreboard players operation @p[tag={NS}_self] {NS}_cp = @s {NS}_id",
        f"scoreboard players operation @p[tag={NS}_self] {NS}_floor = @s {NS}_floor",
        f"execute as @p[tag={NS}_self] at @s run playsound minecraft:entity.player.levelup master @s ~ ~ ~ 1 1.2",
    ]
    for i, title in enumerate(c.cps[:-1], start=1):
        f["reach_cp"].append(
            f'execute if score @s {NS}_id matches {i} run title @p[tag={NS}_self] subtitle '
            f'{{"text":"Checkpoint {i}/{n_cps}: {title}","color":"green"}}')
    f["reach_cp"].append(f'title @p[tag={NS}_self] title ""')
    f["fall"] = [
        f"execute if score @s {NS}_run matches 1 run scoreboard players add @s {NS}_falls 1",
        f"function {NS}:to_cp",
        "playsound minecraft:entity.enderman.teleport master @s ~ ~ ~ 0.6 1",
    ]
    f["to_cp"] = [
        "# Teleport to your current checkpoint (facing the way to go).",
        f"tag @s add {NS}_tp",
        f"execute as @e[type=marker,tag={NS}_cp] if score @s {NS}_id = @p[tag={NS}_tp] {NS}_cp run tp @p[tag={NS}_tp] @s",
        f"execute if score @s {NS}_cp matches 0 run function {NS}:to_lobby with storage {NS}:state",
        f"tag @s remove {NS}_tp",
    ]
    f["hud"] = fmt_time_fn() + [f"function {NS}:hud_show with storage {NS}:tmp"]
    f["hud_show"] = [
        f'$title @s actionbar [{{"text":"Time $(m):$(pad)$(s).$(t)","color":"gold"}},{{"text":"   Falls ","color":"gray"}},'
        f'{{"score":{{"name":"@s","objective":"{NS}_falls"}},"color":"white"}},{{"text":"   Checkpoint ","color":"gray"}},'
        f'{{"score":{{"name":"@s","objective":"{NS}_cp"}},"color":"white"}},{{"text":"/{n_cps}","color":"white"}}]',
    ]
    f["finish"] = [
        f"scoreboard players set @s {NS}_run 0",
        *fmt_time_fn(),
        f"execute if entity @s[gamemode=creative] run return run function {NS}:finish_creative",
        f"function {NS}:finish_msg with storage {NS}:tmp",
        f"execute if score @s {NS}_best matches 1.. if score @s {NS}_time >= @s {NS}_best run tellraw @s "
        '{"text":"Not a new best this time. Keep trying!","color":"gray"}',
        f"execute unless score @s {NS}_best matches 1.. run function {NS}:new_best with storage {NS}:tmp",
        f"execute if score @s {NS}_time < @s {NS}_best run function {NS}:new_best with storage {NS}:tmp",
        f"execute unless entity @s[tag={NS}_trophy] run function {NS}:trophy",
        f"function {NS}:fireworks",
    ]
    f["finish_creative"] = [
        'tellraw @s {"text":"Finished in creative mode, so it doesn\'t count for the leaderboard. Switch to adventure or survival.","color":"yellow"}',
    ]
    f["finish_msg"] = [
        'title @s title {"text":"Finished!","color":"gold"}',
        f'$title @s subtitle {{"text":"$(m):$(pad)$(s).$(t)","color":"yellow"}}',
        f'$tellraw @a [{{"selector":"@s","color":"aqua"}},{{"text":" finished Parkour Through the Worlds in $(m):$(pad)$(s).$(t) with ","color":"white"}},'
        f'{{"score":{{"name":"@s","objective":"{NS}_falls"}}}},{{"text":" falls!","color":"white"}}]',
    ]
    f["new_best"] = [
        f"scoreboard players operation @s {NS}_best = @s {NS}_time",
        f"scoreboard players operation @s {NS}_board = @s {NS}_time",
        f"scoreboard players operation @s {NS}_board *= #-1 {NS}_c",
        f'$scoreboard players display numberformat @s {NS}_board fixed {{"text":"$(m):$(pad)$(s).$(t)","color":"yellow"}}',
        'tellraw @s {"text":"New personal best!","color":"gold","bold":true}',
    ]
    f["load"].insert(1, f"scoreboard players set #-1 {NS}_c -1")
    f["trophy"] = [
        f"tag @s add {NS}_trophy",
        'give @s nether_star[custom_name={text:"Parkour Champion",color:"gold",italic:false},'
        'lore=[{text:"Finished Parkour Through the Worlds",color:"gray",italic:false}],enchantment_glint_override=true]',
        'tellraw @s {"text":"You earned the Parkour Champion trophy!","color":"gold"}',
    ]
    fw = ('{LifeTime:%d,FireworksItem:{id:"minecraft:firework_rocket",count:1,components:{"minecraft:fireworks":'
          '{flight_duration:1,explosions:[{shape:"%s",colors:[I;%d,%d],has_twinkle:1b,has_trail:1b}]}}}}')
    f["fireworks"] = [
        "summon firework_rocket ~2 ~1 ~2 " + fw % (20, "large_ball", 16766720, 16711680),
        "summon firework_rocket ~-2 ~1 ~2 " + fw % (25, "star", 65280, 255),
        "summon firework_rocket ~2 ~1 ~-2 " + fw % (30, "burst", 16777215, 16753920),
        "summon firework_rocket ~-2 ~1 ~-2 " + fw % (22, "large_ball", 11141290, 65535),
    ]
    return f


def build():
    c = build_course(lab=LAB)
    if LAB:
        out = ROOT / "test" / "build" / "lab" / "lab-datapack.zip"
        path_out = out.with_name("lab-path.json")
    else:
        out = ROOT / "release" / f"parkour-through-the-worlds-datapack-{VERSION}.zip"
        path_out = ROOT / "src" / "path.json"
    out.parent.mkdir(parents=True, exist_ok=True)
    funcs = functions(c)
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("pack.mcmeta", json.dumps({"pack": {
            "description": f"Parkour Through the Worlds v{VERSION}",
            "min_format": DATA_FORMAT,
            "max_format": 1000,
        }}, indent=2))
        z.writestr("data/minecraft/tags/function/load.json", json.dumps({"values": [f"{NS}:load"]}))
        z.writestr("data/minecraft/tags/function/tick.json", json.dumps({"values": [f"{NS}:tick"]}))
        for name, lines in funcs.items():
            z.writestr(f"data/{NS}/function/{name}.mcfunction", "\n".join(lines) + "\n")
    # Path for the bot test (relative to the origin marker's block).
    path_out.write_text(json.dumps({
        "nodes": c.nodes,
        "markers": [{"kind": m[0], "id": m[1], "pos": list(m[2:5]), "floor": m[6]} for m in c.markers],
        # viewpoints for screenshots: behind and above each world's gateway, looking along the way on
        "views": c.views,
    }))
    jumps = sum(1 for n in c.nodes if n["kind"] not in ("top", "cp", "finish", "lobby"))
    biggest = max(len(v) for k, v in funcs.items())
    print(f"wrote {out.relative_to(ROOT)}: {len(c.blocks)} blocks, {jumps} jumps, {len(c.cps) - 1} checkpoints, "
          f"{len(set(c.section.values()))} build sections (largest function {biggest} lines)")


if __name__ == "__main__":
    build()
