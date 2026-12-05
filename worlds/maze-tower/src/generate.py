"""Generate the Maze Tower datapack (and the bot's route through it).

Eight maze floors stacked into a tower floating in the sky. Each floor is a bigger maze than the
one below, with its own theme, and the later ones have loops (so following one wall no longer
works), slippery ice, slow soul sand or dim light. A ladder in the exit of each floor climbs up
into the start of the next. A personal timer, checkpoints (each floor's start) and a best-times
leaderboard work for every player separately, so friends can race on a LAN world or server.

Run: python3 src/generate.py        -> release/maze-tower-datapack-<VERSION>.zip and src/route.json
In game: /function mz:build builds the tower above where you stand (the ready-made world has it).
"""
import json
import random
import zipfile
from collections import deque
from pathlib import Path

VERSION = "1.0.0"
NS = "mz"
DATA_FORMAT = 101   # data pack format of Minecraft 26.1
BUILD_Y = 150       # the lobby floor is at this height in any world
SEED = 7            # the mazes are the same every time the script runs
ROOT = Path(__file__).resolve().parent.parent

PITCH = 3           # a cell is 2x2 blocks of corridor plus a 1-block wall
STEP = 5            # floor slab + 4 blocks of wall: each floor is 5 blocks above the last
WALL_H = 4

# name, cells across, slab, wall, wall accent, light level, loop share, extra
FLOORS = [
    ("Hedge Garden", 9, "grass_block", "oak_leaves[persistent=true]", "flowering_azalea_leaves[persistent=true]", 15, 0.0, None),
    ("Stone Dungeon", 11, "stone_bricks", "stone_bricks", "mossy_stone_bricks", 12, 0.0, None),
    ("Desert Temple", 13, "smooth_sandstone", "cut_sandstone", "chiseled_sandstone", 14, 0.04, None),
    ("Frozen Halls", 15, "packed_ice", "snow_block", "blue_ice", 13, 0.06, "ice"),
    ("Lush Caves", 17, "moss_block", "mossy_cobblestone", "azalea_leaves[persistent=true]", 11, 0.08, None),
    ("Nether Fortress", 19, "nether_bricks", "red_nether_bricks", "cracked_nether_bricks", 9, 0.10, "soul"),
    ("Deep Dark", 21, "deepslate_tiles", "deepslate_bricks", "sculk", 5, 0.12, None),
    ("The End", 23, "end_stone_bricks", "purpur_block", "purpur_pillar", 12, 0.12, "sky"),
]
# decorations for dead ends (things you can walk round in a 2-wide corridor)
DECOR = [
    ["rose_bush[half=lower]", "peony[half=lower]", "flowering_azalea"],
    ["skeleton_skull[rotation=3]", "cobblestone_wall", "iron_chain"],
    ["decorated_pot", "chiseled_sandstone", "sandstone_wall"],
    ["powder_snow_cauldron[level=3]", "snow_block", "ice"],
    ["azalea", "big_dripleaf[facing=north]", "moss_carpet"],
    ["soul_lantern", "nether_wart_block", "shroomlight"],
    ["sculk_sensor", "sculk_catalyst", "candle[lit=true,candles=3]"],
    ["end_rod[facing=up]", "purpur_pillar", "purpur_slab"],
]
MIN_WAY = [45, 70, 80, 95, 105, 115, 130, 140]  # shortest way (cells) per floor, at least
DIRS = {"N": (0, -1), "S": (0, 1), "W": (-1, 0), "E": (1, 0)}
OPP = {"N": "S", "S": "N", "W": "E", "E": "W"}
FACING_AWAY = {"N": "south", "S": "north", "W": "east", "E": "west"}  # a ladder on the k wall faces away from it
YAW = {"N": 180, "S": 0, "W": 90, "E": -90}


def maze(n, start, loops, rng):
    """A perfect maze (depth-first), then `loops` of the remaining inner walls knocked out."""
    open_ = {(i, j): set() for i in range(n) for j in range(n)}
    seen = {start}
    stack = [start]
    while stack:
        c = stack[-1]
        nxt = [(d, (c[0] + dx, c[1] + dz)) for d, (dx, dz) in DIRS.items()
               if (c[0] + dx, c[1] + dz) in open_ and (c[0] + dx, c[1] + dz) not in seen]
        if not nxt:
            stack.pop()
            continue
        d, m = rng.choice(nxt)
        open_[c].add(d)
        open_[m].add(OPP[d])
        seen.add(m)
        stack.append(m)
    walls = [(c, d) for c in sorted(open_) for d in ("E", "S")
             if d not in open_[c] and (c[0] + DIRS[d][0], c[1] + DIRS[d][1]) in open_]
    rng.shuffle(walls)
    for c, d in walls[:int(len(walls) * loops)]:
        m = (c[0] + DIRS[d][0], c[1] + DIRS[d][1])
        open_[c].add(d)
        open_[m].add(OPP[d])
    return open_


def bfs(open_, start):
    prev = {start: None}
    q = deque([start])
    while q:
        c = q.popleft()
        for d in open_[c]:
            m = (c[0] + DIRS[d][0], c[1] + DIRS[d][1])
            if m not in prev:
                prev[m] = c
                q.append(m)
    return prev


def path_to(prev, end):
    out = []
    while end is not None:
        out.append(end)
        end = prev[end]
    return out[::-1]


class Tower:
    """Everything in tower coordinates: floor k's cell (i, j) has its corridor at blocks
    x = base_k + 3i + 1..2, z = base_k + 3j + 1..2, with base_k = -3k, so every floor's grid lines up
    with the one below (cell (i, j) on floor k is right above cell (i - 1, j - 1) on floor k + 1's grid).
    Floor k's slab is at y = 5k; you stand at 5k + 1."""

    def __init__(self):
        rng = random.Random(SEED)
        self.cmds = []          # (floor, command) with tower coordinates already made relative
        self.floors = []        # per floor: dict with start, exit, ladder info
        self.route = []         # the bot's route
        n0 = FLOORS[0][1]
        start = (n0 // 2, n0 - 1)  # middle of the south edge, entered from the lobby
        for k, (name, n, *_rest) in enumerate(FLOORS):
            loops = FLOORS[k][6]
            # each floor's shortest way is longer than the last: re-roll until it's long enough
            best = None
            for _ in range(3000):
                m = maze(n, start, loops, rng)
                prev = bfs(m, start)
                dead = [c for c in m if len(m[c]) == 1 and c != start]
                far = max(dead, key=lambda c: (len(path_to(prev, c)), c))
                if best is None or len(path_to(prev, far)) > len(path_to(best[1], best[2])):
                    best = (m, prev, far)
                if len(path_to(prev, far)) >= MIN_WAY[k]:
                    break
            m, prev, far = best
            self.floors.append({"name": name, "n": n, "maze": m, "start": start, "exit": far,
                                "route": path_to(prev, far), "rng": random.Random(SEED * 100 + k)})
            start = (far[0] + 1, far[1] + 1)

    @staticmethod
    def base(k):
        return -PITCH * k

    def cell_block(self, k, c):
        """(x0, z0) of the cell's 2x2 corridor."""
        b = self.base(k)
        return b + PITCH * c[0] + 1, b + PITCH * c[1] + 1


T = Tower()
N0 = FLOORS[0][1]
S0 = PITCH * N0 + 1
# Lobby: a platform south of the tower, joined to floor 1's entrance by a bridge. The datapack
# works relative to the lobby centre (where you stand when you start): LOBBY in tower coordinates.
ENTRY_X = T.cell_block(0, T.floors[0]["start"])[0]   # the entrance corridor's west column
LOBBY = (ENTRY_X + 1, 1, S0 + 30)                     # feet position, tower coordinates (block)
LOBBY_R = 5                                            # lobby platform is 11x11


def rel(x, y, z):
    return x - LOBBY[0], y - LOBBY[1], z - LOBBY[2]


def R(x, y, z):
    a, b, c = rel(x, y, z)
    return f"~{a} ~{b} ~{c}"


def build_commands():
    """Commands per build step (lists), all relative to the lobby centre."""
    steps = []
    for k, fl in enumerate(T.floors):
        name, n, slab, wall, accent, light, loops, extra = FLOORS[k]
        rng = fl["rng"]
        b = T.base(k)
        size = PITCH * n + 1
        y0 = STEP * k
        c = []
        # slab and solid walls, then carve the corridors
        c.append(f"fill {R(b, y0, b)} {R(b + size - 1, y0, b + size - 1)} {slab}")
        c.append(f"fill {R(b, y0 + 1, b)} {R(b + size - 1, y0 + WALL_H, b + size - 1)} {wall}")
        for cell, opens in sorted(fl["maze"].items()):
            x0, z0 = T.cell_block(k, cell)
            c.append(f"fill {R(x0, y0 + 1, z0)} {R(x0 + 1, y0 + WALL_H, z0 + 1)} air")
            if "E" in opens:
                c.append(f"fill {R(x0 + 2, y0 + 1, z0)} {R(x0 + 2, y0 + WALL_H, z0 + 1)} air")
            if "S" in opens:
                c.append(f"fill {R(x0, y0 + 1, z0 + 2)} {R(x0 + 1, y0 + WALL_H, z0 + 2)} air")
        # accents in the walls (the outside of the tower too), on a fixed pattern
        for x in range(b, b + size):
            for z in range(b, b + size):
                lx, lz = x - b, z - b
                if lx % PITCH == 0 or lz % PITCH == 0:
                    for y in range(y0 + 1, y0 + WALL_H + 1):
                        if rng.random() < 0.08:
                            c.append(f"execute if block {R(x, y, z)} {wall.split('[')[0]} run setblock {R(x, y, z)} {accent}")
        # floor extras
        cells = sorted(fl["maze"])
        if extra == "soul":
            for cell in cells:
                if cell not in (fl["start"], fl["exit"]) and rng.random() < 0.25:
                    x0, z0 = T.cell_block(k, cell)
                    c.append(f"fill {R(x0, y0, z0)} {R(x0 + 1, y0, z0 + 1)} soul_sand")
        # light (invisible light blocks), dimmer on the higher floors
        for cell in cells:
            x0, z0 = T.cell_block(k, cell)
            if (cell[0] + cell[1]) % 2 == 0:
                c.append(f"setblock {R(x0, y0 + 3, z0)} light[level={light}]")
        # decorations in the dead ends (not the start or exit)
        for cell in cells:
            opens = fl["maze"][cell]
            if len(opens) != 1 or cell in (fl["start"], fl["exit"]) or rng.random() > 0.45:
                continue
            x0, z0 = T.cell_block(k, cell)
            # the far corner from the opening
            d = next(iter(opens))
            cx = x0 + (1 if d == "W" else 0) if d in "WE" else x0 + rng.randint(0, 1)
            cz = z0 + (1 if d == "N" else 0) if d in "NS" else z0 + rng.randint(0, 1)
            block = rng.choice(DECOR[k])
            c.append(f"setblock {R(cx, y0 + 1, cz)} {block}")
            if block.startswith(("rose_bush", "peony")):
                c.append(f"setblock {R(cx, y0 + 2, cz)} {block.split('[')[0]}[half=upper]")
        steps.append(c)
    # ladders, holes, signs and the finish (after every floor, since a hole cuts the next slab)
    c = []
    for k, fl in enumerate(T.floors):
        y0 = STEP * k
        x0, z0 = T.cell_block(k, fl["exit"])
        d_open = next(iter(fl["maze"][fl["exit"]]))
        back = OPP[d_open]       # the dead end's back wall: the ladder stands on it
        fl["ladder_wall"] = back
        if k + 1 < len(T.floors):
            bx, bz = ladder_column(x0, z0, back)
            facing = FACING_AWAY[back]
            for y in range(y0 + 1, y0 + STEP + 1):
                c.append(f"setblock {R(bx, y, bz)} ladder[facing={facing}]")
            fl["ladder"] = (bx, bz)
            nxt = T.floors[k + 1]["name"]
            c.append(sign_at(x0, y0, z0, back, other_column=True,
                             lines=["Ladder up", f"to floor {k + 2}:", nxt, ""]))
        else:
            # finish: gold pad, lights and a banner of end rods
            c.append(f"fill {R(x0, y0, z0)} {R(x0 + 1, y0, z0 + 1)} gold_block")
            c.append(f"setblock {R(x0, y0 + 3, z0)} light[level=15]")
            c.append(sign_at(x0, y0, z0, back, other_column=False, lines=["FINISH", "You beat the", "Maze Tower!", ""]))
        # sign at the start of each floor
        sx, sz = T.cell_block(k, fl["start"])
        walls = [d for d in "NESW" if d not in fl["maze"][fl["start"]]]
        if k == 0:
            walls = [d for d in walls if d != "S"]
        if walls:
            c.append(sign_at(sx, y0, sz, walls[0], other_column=k > 0 and walls[0] == T.floors[k - 1].get("ladder_wall"),
                             lines=[f"Floor {k + 1} of {len(FLOORS)}", fl["name"], f"{fl['n']}x{fl['n']} maze", ""]))
    # the entrance to floor 1: a gap in the south wall
    ex, ez = T.cell_block(0, T.floors[0]["start"])
    c.append(f"fill {R(ex, 1, S0 - 1)} {R(ex + 1, 3, S0 - 1)} air")
    c.append(f"fill {R(ex, 4, S0 - 1)} {R(ex + 1, 4, S0 - 1)} oak_leaves[persistent=true]")
    steps.append(c)
    # lobby and bridge
    lx, ly, lz = LOBBY
    c = [
        f"fill {R(lx - LOBBY_R, 0, lz - LOBBY_R)} {R(lx + LOBBY_R, 0, lz + LOBBY_R)} polished_andesite",
        f"fill {R(lx - LOBBY_R + 1, 0, lz - LOBBY_R + 1)} {R(lx + LOBBY_R - 1, 0, lz + LOBBY_R - 1)} smooth_stone",
        f"fill {R(lx - 1, 0, lz - 1)} {R(lx + 1, 0, lz + 1)} gold_block",
        f"fill {R(lx - LOBBY_R, 1, lz - LOBBY_R)} {R(lx + LOBBY_R, 1, lz + LOBBY_R)} stone_brick_wall",
        f"fill {R(lx - LOBBY_R + 1, 1, lz - LOBBY_R + 1)} {R(lx + LOBBY_R - 1, 1, lz + LOBBY_R - 1)} air",
        # bridge to the entrance (2 wide, with walls)
        f"fill {R(ex, 0, S0)} {R(ex + 1, 0, lz - LOBBY_R)} stone_bricks",
        f"fill {R(ex - 1, 1, S0)} {R(ex - 1, 1, lz - LOBBY_R)} stone_brick_wall",
        f"fill {R(ex + 2, 1, S0)} {R(ex + 2, 1, lz - LOBBY_R)} stone_brick_wall",
        f"fill {R(ex, 1, lz - LOBBY_R)} {R(ex + 1, 2, lz - LOBBY_R)} air",
    ]
    for dx in (-LOBBY_R, LOBBY_R):
        for dz in (-LOBBY_R, LOBBY_R):
            c.append(f"setblock {R(lx + dx, 2, lz + dz)} lantern")
    for i in range(S0 + 2, lz - LOBBY_R, 4):
        c.append(f"setblock {R(ex - 1, 2, i)} lantern")
        c.append(f"setblock {R(ex + 2, 2, i)} lantern")
    c.append(lobby_sign(lx - 2, lz - LOBBY_R, ["MAZE TOWER", f"{len(FLOORS)} floors of", "mazes. Climb", "to the top!"]))
    c.append(lobby_sign(lx + 2, lz - LOBBY_R, ["Your timer", "starts when", "you enter the", "maze. Good luck"]))
    c.append(lobby_sign(lx - 2, lz + LOBBY_R, ["Lost? Use the", "compass item to", "go back to your", "floor's start"], facing="north"))
    c.append(lobby_sign(lx + 2, lz + LOBBY_R, ["The clock item", "restarts from", "the beginning", ""], facing="north"))
    steps.append(c)
    return steps


def ladder_column(x0, z0, back):
    """The corridor block against the back wall where the ladder goes (west/north column)."""
    if back == "N":
        return x0, z0
    if back == "S":
        return x0, z0 + 1
    if back == "W":
        return x0, z0
    return x0 + 1, z0


def sign_at(x0, y0, z0, wall, other_column, lines):
    """A wall sign at eye height on the cell's `wall` side, in the column away from a ladder."""
    if wall in "NS":
        x = x0 + (1 if other_column else 0)
        z = z0 if wall == "N" else z0 + 1
    else:
        z = z0 + (1 if other_column else 0)
        x = x0 if wall == "W" else x0 + 1
    return sign_cmd(x, y0 + 2, z, FACING_AWAY[wall], lines)


def lobby_sign(x, z, lines, facing="south"):
    return f"setblock {R(x, 2, z)} oak_sign[rotation={0 if facing == 'south' else 8}]" + sign_nbt(lines)


def sign_nbt(lines):
    msgs = "[" + ",".join(json.dumps(s) for s in lines) + "]"
    side = f"{{has_glowing_text:1b,messages:{msgs}}}"
    return f"{{is_waxed:1b,front_text:{side},back_text:{side}}}"


def sign_cmd(x, y, z, facing, lines):
    return f"setblock {R(x, y, z)} oak_wall_sign[facing={facing}]" + sign_nbt(lines)


def bot_route():
    """Waypoints (tower coordinates, feet) for the in-game test bot."""
    out = []
    lx, ly, lz = LOBBY
    ex, ez = T.cell_block(0, T.floors[0]["start"])
    out.append({"t": "walk", "p": [ex + 1.0, 1, lz - LOBBY_R - 1.0]})
    out.append({"t": "walk", "p": [ex + 1.0, 1, S0 + 1.0]})
    for k, fl in enumerate(T.floors):
        y = STEP * k + 1
        for cell in fl["route"]:
            x0, z0 = T.cell_block(k, cell)
            out.append({"t": "walk", "p": [x0 + 1.0, y, z0 + 1.0], "floor": k + 1})
        if "ladder" in fl:
            bx, bz = fl["ladder"]
            d = DIRS[fl["ladder_wall"]]
            nx0, nz0 = T.cell_block(k + 1, T.floors[k + 1]["start"])
            out.append({"t": "ladder", "p": [bx + 0.5, y, bz + 0.5], "wall": list(d), "top": y + STEP,
                        "off": [nx0 + 1.0, nz0 + 1.0], "floor": k + 1})
    return out


def fmt_time_fn():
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


def functions():
    f = {}
    nf = len(FLOORS)
    steps = build_commands()
    top = T.floors[-1]
    b_top = T.base(nf - 1)
    size_top = PITCH * top["n"] + 1
    lx, ly, lz = LOBBY
    # the area everyone in the game is in (tower + lobby), relative to the lobby
    x1, _, z1 = rel(b_top - 4, 0, b_top - 4)
    x2, _, z2 = rel(b_top + size_top + 4, 0, lz + LOBBY_R + 4)
    box = (x1, -30, z1, x2 - x1, STEP * nf + 40, z2 - z1)

    f["build"] = [
        "# Build the Maze Tower above where you stand: you'll be in its lobby. Run once.",
        f"execute align xz positioned ~0.5 {BUILD_Y + 1} ~0.5 run function {NS}:build_here",
    ]
    fx1, _, fz1 = rel(b_top - 2, 0, b_top - 2)
    fx2, _, fz2 = rel(b_top + size_top + 2, 0, lz + LOBBY_R + 2)
    f["build_here"] = [
        f"kill @e[type=marker,tag={NS}]",
        f"data modify storage {NS}:state built set value 0b",
        f"forceload add ~{fx1} ~{fz1} ~{fx2} ~{fz2}",
        f'summon marker ~ ~ ~ {{Tags:["{NS}","{NS}_origin"]}}',
        'tellraw @a {"text":"Building the Maze Tower...","color":"yellow"}',
        f"schedule function {NS}:build_0 20t",
    ]
    for i, lines in enumerate(steps):
        nxt = f"schedule function {NS}:build_{i + 1} 1t" if i + 1 < len(steps) else f"schedule function {NS}:build_done 1t"
        f[f"build_{i}"] = [f"execute at @e[type=marker,tag={NS}_origin,limit=1] run function {NS}:build_{i}_blocks", nxt]
        f[f"build_{i}_blocks"] = lines
    f["build_done"] = [f"execute as @e[type=marker,tag={NS}_origin,limit=1] at @s run function {NS}:build_finish"]
    fin_x, fin_z = T.cell_block(nf - 1, top["exit"])
    fx, fy, fz = rel(fin_x + 1, STEP * (nf - 1) + 1, fin_z + 1)
    f["build_finish"] = [
        *[f"execute store result storage {NS}:state l{a} double 0.5 run data get entity @s Pos[{i}] 2" for i, a in enumerate("xyz")],
        *[f"execute store result storage {NS}:state b{a} int 1 run data get entity @s Pos[{i}]" for i, a in enumerate("xyz")],
        f"function {NS}:save_box with storage {NS}:state",
        f"forceload remove ~{fx1} ~{fz1} ~{fx2} ~{fz2}",
        f"data modify storage {NS}:state built set value 1b",
        f"execute as @a run function {NS}:restart",
        'tellraw @a {"text":"The Maze Tower is ready! You\'re in the lobby.","color":"green"}',
    ]
    f["save_box"] = [
        "# the box everyone in the game is in, and the finish pad, in world coordinates",
        f"$execute positioned $(bx) $(by) $(bz) positioned ~{box[0]} ~{box[1]} ~{box[2]} summon marker run function {NS}:save_pos {{key:\"box\"}}",
        f"$execute positioned $(bx) $(by) $(bz) positioned ~{fx} ~{fy} ~{fz} summon marker run function {NS}:save_pos {{key:\"fin\"}}",
        f"data modify storage {NS}:state dx set value {box[3]}",
        f"data modify storage {NS}:state dy set value {box[4]}",
        f"data modify storage {NS}:state dz set value {box[5]}",
    ]
    f["save_pos"] = [
        f"$execute store result storage {NS}:state $(key)x double 1 run data get entity @s Pos[0]",
        f"$execute store result storage {NS}:state $(key)y double 1 run data get entity @s Pos[1]",
        f"$execute store result storage {NS}:state $(key)z double 1 run data get entity @s Pos[2]",
        "kill @s",
    ]

    f["load"] = [
        f"scoreboard objectives add {NS}_c dummy",
        *[f"scoreboard players set #{n} {NS}_c {n}" for n in (2, 20, 1200)],
        f"scoreboard players set #-1 {NS}_c -1",
        f"scoreboard players set #{STEP} {NS}_c {STEP}",
        *[f"scoreboard objectives add {NS}_{o} dummy" for o in ("cp", "run", "time", "best", "y", "fl", "m", "s", "t")],
        f'scoreboard objectives add {NS}_board dummy {{"text":"Maze Tower best","color":"gold"}}',
        f"scoreboard objectives add {NS}_use minecraft.used:minecraft.carrot_on_a_stick",
        f"scoreboard objectives add {NS}_restart trigger",
        f"scoreboard objectives add {NS}_back trigger",
        f"scoreboard objectives setdisplay sidebar {NS}_board",
    ]
    f["tick"] = [f"execute if data storage {NS}:state {{built:1b}} run function {NS}:tick_players with storage {NS}:state"]
    f["tick_players"] = [
        f"$execute as @a[x=$(boxx),y=$(boxy),z=$(boxz),dx=$(dx),dy=$(dy),dz=$(dz),gamemode=!spectator] at @s run function {NS}:player with storage {NS}:state",
    ]
    f["player"] = [
        f"scoreboard players enable @s {NS}_restart",
        f"scoreboard players enable @s {NS}_back",
        f"execute unless score @s {NS}_cp matches 0.. run return run function {NS}:restart",
        f"execute if score @s {NS}_restart matches 1.. run return run function {NS}:restart",
        f"execute if score @s {NS}_back matches 1.. run return run function {NS}:back",
        f"execute if score @s {NS}_use matches 1.. run return run function {NS}:use_item",
        "# which floor you're on, from your height above the lobby",
        f"execute store result score @s {NS}_y run data get entity @s Pos[1]",
        f"$scoreboard players remove @s {NS}_y $(by)",
        f"execute if score @s {NS}_y matches ..-8 run return run function {NS}:fall",
        f"scoreboard players operation @s {NS}_fl = @s {NS}_y",
        f"scoreboard players add @s {NS}_fl 1",
        f"scoreboard players operation @s {NS}_fl /= #{STEP} {NS}_c",
        f"scoreboard players add @s {NS}_fl 1",
        "# entering the maze starts the timer",
        f"$execute if score @s {NS}_run matches 0 if score @s {NS}_cp matches 0 positioned $(lx) $(ly) $(lz) unless entity @s[distance=..{LOBBY[2] - S0 - 1}] run function {NS}:start",
        f"execute if score @s {NS}_run matches 1 if score @s {NS}_fl > @s {NS}_cp if score @s {NS}_fl matches 2.. run function {NS}:reach_floor",
        "effect give @s saturation 1 0 true",
        f"execute if score @s {NS}_run matches 1 run scoreboard players add @s {NS}_time 1",
        f"execute if score @s {NS}_run matches 1 run function {NS}:hud",
        f"$execute if score @s {NS}_run matches 1 positioned $(finx) $(finy) $(finz) if entity @s[distance=..1.6] run function {NS}:finish",
    ]
    f["restart"] = [
        f"scoreboard players set @s {NS}_restart 0",
        f"scoreboard players set @s {NS}_cp 0",
        f"scoreboard players set @s {NS}_run 0",
        f"scoreboard players set @s {NS}_time 0",
        f"function {NS}:to_lobby with storage {NS}:state",
        f"function {NS}:give_items",
        'title @s actionbar {"text":"In the lobby: walk over the bridge into the maze to start","color":"yellow"}',
    ]
    f["to_lobby"] = ["$tp @s $(lx) $(ly) $(lz) 180 0"]
    f["give_items"] = [
        f'clear @s carrot_on_a_stick[custom_data={{{NS}:"back"}}]',
        f'clear @s carrot_on_a_stick[custom_data={{{NS}:"restart"}}]',
        f'item replace entity @s hotbar.7 with carrot_on_a_stick[custom_data={{{NS}:"back"}},item_model="minecraft:recovery_compass",'
        f'custom_name={{text:"Back to this floor\'s start",color:"green",italic:false}},unbreakable={{}}]',
        f'item replace entity @s hotbar.8 with carrot_on_a_stick[custom_data={{{NS}:"restart"}},item_model="minecraft:clock",'
        f'custom_name={{text:"Restart the tower",color:"red",italic:false}},unbreakable={{}}]',
    ]
    f["use_item"] = [
        f"scoreboard players set @s {NS}_use 0",
        f'execute if items entity @s weapon.mainhand carrot_on_a_stick[custom_data={{{NS}:"back"}}] run function {NS}:back',
        f'execute if items entity @s weapon.mainhand carrot_on_a_stick[custom_data={{{NS}:"restart"}}] run function {NS}:restart',
    ]
    f["back"] = [
        f"scoreboard players set @s {NS}_back 0",
        f"execute if score @s {NS}_cp matches 0 run return run function {NS}:to_lobby with storage {NS}:state",
        f"function {NS}:to_floor with storage {NS}:state",
    ]
    f["to_floor"] = ["# Teleport to the start of your floor (your checkpoint)."]
    for k, fl in enumerate(T.floors):
        sx, sz = T.cell_block(k, fl["start"])
        x, y, z = rel(sx + 1, STEP * k + 1, sz + 1)
        open_dir = next(iter(sorted(fl["maze"][fl["start"]])))
        f["to_floor"].append(f"$execute if score @s {NS}_cp matches {k + 1} positioned $(lx) $(ly) $(lz) run tp @s ~{x} ~{y} ~{z} {YAW[open_dir]} 0")
    f["fall"] = [
        f"execute if score @s {NS}_cp matches 0 run return run function {NS}:to_lobby with storage {NS}:state",
        f"function {NS}:to_floor with storage {NS}:state",
    ]
    f["start"] = [
        f"scoreboard players set @s {NS}_run 1",
        f"scoreboard players set @s {NS}_cp 1",
        f"scoreboard players set @s {NS}_time 0",
        "playsound minecraft:block.note_block.pling master @s ~ ~ ~ 1 1.5",
        f'title @s subtitle {{"text":"Floor 1/{nf}: {FLOORS[0][0]}","color":"green"}}',
        'title @s title ""',
    ]
    f["reach_floor"] = [
        f"scoreboard players operation @s {NS}_cp = @s {NS}_fl",
        "playsound minecraft:entity.player.levelup master @s ~ ~ ~ 1 1.2",
    ] + [
        f'execute if score @s {NS}_cp matches {k + 1} run title @s subtitle {{"text":"Floor {k + 1}/{nf}: {fl[0]}","color":"green"}}'
        for k, fl in enumerate(FLOORS)
    ] + ['title @s title ""']
    f["hud"] = fmt_time_fn() + [f"function {NS}:hud_show with storage {NS}:tmp"]
    f["hud_show"] = [
        f'$title @s actionbar [{{"text":"Time $(m):$(pad)$(s).$(t)","color":"gold"}},{{"text":"   Floor ","color":"gray"}},'
        f'{{"score":{{"name":"@s","objective":"{NS}_cp"}},"color":"white"}},{{"text":"/{nf}","color":"white"}}]',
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
        'title @s title {"text":"You escaped the maze!","color":"gold"}',
        '$title @s subtitle {"text":"$(m):$(pad)$(s).$(t)","color":"yellow"}',
        '$tellraw @a [{"selector":"@s","color":"aqua"},{"text":" climbed the Maze Tower in $(m):$(pad)$(s).$(t)!","color":"white"}]',
    ]
    f["new_best"] = [
        f"scoreboard players operation @s {NS}_best = @s {NS}_time",
        f"scoreboard players operation @s {NS}_board = @s {NS}_time",
        f"scoreboard players operation @s {NS}_board *= #-1 {NS}_c",
        f'$scoreboard players display numberformat @s {NS}_board fixed {{"text":"$(m):$(pad)$(s).$(t)","color":"yellow"}}',
        'tellraw @s {"text":"New personal best!","color":"gold","bold":true}',
    ]
    f["trophy"] = [
        f"tag @s add {NS}_trophy",
        'give @s nether_star[custom_name={text:"Maze Master",color:"gold",italic:false},'
        'lore=[{text:"Climbed the Maze Tower",color:"gray",italic:false}],enchantment_glint_override=true]',
        'tellraw @s {"text":"You earned the Maze Master trophy!","color":"gold"}',
    ]
    fw = ('{LifeTime:%d,FireworksItem:{id:"minecraft:firework_rocket",count:1,components:{"minecraft:fireworks":'
          '{flight_duration:1,explosions:[{shape:"%s",colors:[I;%d,%d],has_twinkle:1b,has_trail:1b}]}}}}')
    f["fireworks"] = [
        "summon firework_rocket ~1 ~1 ~1 " + fw % (20, "large_ball", 16766720, 16711680),
        "summon firework_rocket ~-1 ~1 ~1 " + fw % (25, "star", 65280, 255),
        "summon firework_rocket ~1 ~1 ~-1 " + fw % (30, "burst", 16777215, 16753920),
    ]
    return f


def build():
    out = ROOT / "release" / f"maze-tower-datapack-{VERSION}.zip"
    out.parent.mkdir(exist_ok=True)
    for old in out.parent.glob("maze-tower-datapack-*.zip"):
        if old != out:
            old.unlink()
    funcs = functions()
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("pack.mcmeta", json.dumps({"pack": {
            "description": f"Maze Tower v{VERSION}", "min_format": DATA_FORMAT, "max_format": 1000}}, indent=2))
        z.writestr("data/minecraft/tags/function/load.json", json.dumps({"values": [f"{NS}:load"]}))
        z.writestr("data/minecraft/tags/function/tick.json", json.dumps({"values": [f"{NS}:tick"]}))
        for name, lines in funcs.items():
            z.writestr(f"data/{NS}/function/{name}.mcfunction", "\n".join(lines) + "\n")
    route = [{**s, "p": list(rel(*s["p"])) if len(s["p"]) == 3 else s["p"]} for s in bot_route()]
    for s in route:
        if s["t"] == "ladder":
            s["top"] -= LOBBY[1]
            s["off"] = [s["off"][0] - LOBBY[0], s["off"][1] - LOBBY[2]]
    (ROOT / "src" / "route.json").write_text(json.dumps({"route": route, "floors": len(FLOORS)}))
    biggest = max(len(v) for v in funcs.values())
    print(f"wrote {out.relative_to(ROOT)}: {len(FLOORS)} floors, route {len(route)} steps, largest function {biggest} lines")
    for k, fl in enumerate(T.floors):
        print(f"  floor {k + 1} {fl['name']}: {fl['n']}x{fl['n']} cells, shortest way {len(fl['route'])} cells")


if __name__ == "__main__":
    build()
