"""Generate the Las Vegas Strip world datapack and print the Arnis command.

The world itself is built by Arnis (https://github.com/louis-e/arnis) as a normal standalone
world (--projection web_mercator --vanilla-height). Arnis centres that world on the area, using
a Web Mercator frame; this script uses the same formulas to work out which blocks the stations
and tour signs land on, and bakes those into the datapack.

What the datapack does in game:
- Teleport stations: one button each, which opens a map menu (a dialog) of every station.
- Tour signs at landmarks (name + short fact), on solid ground near the landmark.

Run: python3 src/generate.py
"""
import json
import math
import zipfile
from pathlib import Path

VERSION = "1.0.2"
TITLE = "Las Vegas Strip"
NS = "lvs"
PACK_NAME = f"las-vegas-strip-datapack-{VERSION}"
DATA_FORMAT = 101  # data pack format of Minecraft 26.1
SEARCH_RADIUS = 24  # how far (blocks) to look for solid ground around a station or sign (loose rule)
OPEN_SEARCH_RADIUS = 48  # how far to look for open street-level ground first
SIGN_CLEARANCE = 12  # signs within this many blocks of a station are moved aside
SIGN_KEEP_AWAY = 8  # in the game, a sign is never built closer than this to a station


# The area: Las Vegas Boulevard from the "Welcome to Fabulous Las Vegas" sign to the Strat tower,
# with Allegiant Stadium and the Sphere. min_lat, min_lon, max_lat, max_lon
AREAS = {
    "strip": ("Las Vegas Strip", (36.0780, -115.1880, 36.1520, -115.1480)),
}

# Stations: key -> (menu label, lat, lon, placement). "ground" finds solid ground nearby.
# Most stand on the boulevard's sidewalk in front of each resort: the resorts themselves are far
# bigger than the ground search, so a point in the middle of one would land on its roof.
STATIONS = {
    "welcome_sign": ("Welcome sign", 36.08206, -115.17277, "ground"),
    "mandalay_bay": ("Mandalay Bay", 36.09196, -115.17342, "ground"),
    "luxor": ("Luxor", 36.09542, -115.17345, "ground"),
    "excalibur": ("Excalibur", 36.09878, -115.17349, "ground"),
    "new_york": ("New York-New York", 36.10214, -115.17347, "ground"),
    "mgm_grand": ("MGM Grand", 36.10284, -115.17240, "ground"),
    "citycenter": ("Aria & Cosmopolitan", 36.10900, -115.17355, "ground"),
    "bellagio": ("Bellagio fountains", 36.11268, -115.17345, "ground"),
    "paris": ("Paris & Eiffel Tower", 36.11259, -115.17246, "ground"),
    "caesars": ("Caesars Palace", 36.11693, -115.17338, "ground"),
    "flamingo": ("Flamingo", 36.11647, -115.17241, "ground"),
    "high_roller": ("LINQ & High Roller", 36.11852, -115.17232, "ground"),
    "venetian": ("The Venetian", 36.12218, -115.17093, "ground"),
    "treasure_island": ("Treasure Island", 36.12410, -115.17074, "ground"),
    "wynn": ("Wynn", 36.12737, -115.16750, "ground"),
    "sphere": ("Sphere", 36.12124, -115.16400, "ground"),
    "resorts_world": ("Resorts World", 36.13296, -115.16498, "ground"),
    "sahara": ("Sahara", 36.14288, -115.15737, "ground"),
    "strat": ("The Strat", 36.14719, -115.15519, "ground"),  # on the boulevard: the tower stands on a huge base
    "stadium": ("Allegiant Stadium", 36.09050, -115.18080, "ground"),
}

# Tour signs: (lat, lon, four lines of at most 15 characters). Next to the stations, a few
# metres north, so they stand on the same sidewalk.
SIGNS = [
    (36.08218, -115.17277, ["Welcome to", "Fabulous", "Las Vegas sign", "Since 1959"]),
    (36.09208, -115.17342, ["Mandalay Bay", "Opened 1999", "", ""]),
    (36.09554, -115.17345, ["Luxor", "A glass pyramid", "Opened 1993", ""]),
    (36.09890, -115.17349, ["Excalibur", "A castle hotel", "Opened 1990", ""]),
    (36.10226, -115.17347, ["New York-", "New York", "Opened 1997", ""]),
    (36.10296, -115.17240, ["MGM Grand", "Opened 1993", "", ""]),
    (36.10912, -115.17355, ["CityCenter", "Aria opened", "2009", ""]),
    (36.11280, -115.17345, ["Fountains of", "Bellagio", "Bellagio opened", "1998"]),
    (36.11271, -115.17246, ["Paris", "Half-size", "Eiffel Tower", "Opened 1999"]),
    (36.11705, -115.17338, ["Caesars Palace", "Opened 1966", "", ""]),
    (36.11659, -115.17241, ["Flamingo", "Opened 1946", "Oldest resort", "on the Strip"]),
    (36.11864, -115.17232, ["High Roller", "Ferris wheel", "167 m tall", "Opened 2014"]),
    (36.12230, -115.17093, ["The Venetian", "Canals with", "gondolas", "Opened 1999"]),
    (36.12422, -115.17074, ["Treasure", "Island", "Opened 1993", ""]),
    (36.12749, -115.16750, ["Wynn", "Opened 2005", "", ""]),
    (36.12136, -115.16400, ["Sphere", "LED-covered", "dome", "Opened 2023"]),
    (36.13308, -115.16498, ["Resorts World", "Opened 2021", "", ""]),
    (36.14300, -115.15737, ["Sahara", "Opened 1952", "", ""]),
    (36.14751, -115.15549, ["The Strat", "Tower 350 m", "Opened 1996", ""]),
    (36.09062, -115.18080, ["Allegiant", "Stadium", "Opened 2020", ""]),
]

# Block tags: what counts as solid ground to build on (Arnis's surface blocks), and air.
GROUND = ["grass_block", "dirt", "coarse_dirt", "podzol", "dirt_path", "sand", "gravel",
          "smooth_stone", "gray_concrete", "light_gray_concrete", "gray_concrete_powder",
          "cyan_terracotta", "black_concrete", "white_concrete", "yellow_concrete",
          "stone_bricks", "polished_andesite", "moss_block", "rooted_dirt"]
HOLLOW = ["air", "cave_air", "void_air"]

# Same as Arnis src/projection/web_mercator.rs
EARTH_RADIUS = 6_371_000.0
SCALE = 1.0  # blocks per metre


def mercator_y(lat):
    return EARTH_RADIUS * math.log(math.tan(math.pi / 4 + math.radians(lat) / 2))


def frame():
    min_lat, min_lon, max_lat, max_lon = next(iter(AREAS.values()))[1]
    # Arnis (standalone world, --projection web_mercator): origin = centre of the area.
    return (min_lat + max_lat) / 2, (min_lon + max_lon) / 2


def to_block(lat, lon):
    origin_lat, origin_lon = frame()
    k = SCALE * math.cos(math.radians(origin_lat))
    x = EARTH_RADIUS * math.radians(lon - origin_lon) * k
    z = -(mercator_y(lat) - mercator_y(origin_lat)) * k
    return math.floor(x), math.floor(z)


def check_inside_areas():
    for name, lat, lon in [(v[0], v[1], v[2]) for v in STATIONS.values()] + [(s[2][0], s[0], s[1]) for s in SIGNS]:
        if not any(a <= lat <= c and b <= lon <= d for _, (a, b, c, d) in AREAS.values()):
            raise SystemExit(f"{name} ({lat}, {lon}) is outside every area")


def spiral_offsets(radius):
    pts = [(dx, dz) for dx in range(-radius, radius + 1) for dz in range(-radius, radius + 1)
           if dx * dx + dz * dz <= radius * radius]
    return sorted(pts, key=lambda p: (p[0] ** 2 + p[1] ** 2, p))


def text(s):
    return json.dumps(s)


def functions():
    f = {}
    targets = []  # (id, x, z, mode)
    for key, (_, lat, lon, mode) in STATIONS.items():
        x, z = to_block(lat, lon)
        targets.append((f"station_{key}", x, z, mode))
    stations = [(x, z) for _, x, z, _ in targets]
    for i, (lat, lon, _) in enumerate(SIGNS):
        x, z = to_block(lat, lon)
        # a sign right by a station would be built where you arrive: move it a few blocks east
        if any(abs(x - sx) <= SIGN_CLEARANCE and abs(z - sz) <= SIGN_CLEARANCE for sx, sz in stations):
            x += SIGN_CLEARANCE - 3
        targets.append((f"sign_{i}", x, z, "ground"))

    f["load"] = [
        f"scoreboard objectives add {NS} dummy",
        f"scoreboard objectives add {NS}_go trigger",
        f"scoreboard players set #16 {NS} 16",
        f"execute unless data storage {NS}:state {{built:1b}} run function {NS}:setup",
    ]
    f["setup"] = ["# Load each station's and sign's chunk while they are built."]
    f["setup"] += sorted({f"forceload add {x} {z}" for _, x, z, _ in targets})
    f["setup"] += [f"schedule function {NS}:build 20t"]
    f["build"] = ["# Wait until every chunk is loaded, then build one item per tick."]
    f["build"] += sorted({f"execute unless loaded {x} 0 {z} run return run schedule function {NS}:build 20t"
                          for _, x, z, _ in targets})
    f["build"] += [f"function {NS}:build/0"]
    for i, (tid, x, z, mode) in enumerate(targets):
        lines = [f'data modify storage {NS}:tmp id set value "{tid}"']
        if mode == "top":
            lines.append(f"execute positioned {x + 0.5} 0 {z + 0.5} positioned over motion_blocking run function {NS}:put/{tid}")
        else:
            finder = "find_sign_ground" if tid.startswith("sign_") else "find_ground"
            lines.append(f"execute positioned {x + 0.5} 0 {z + 0.5} run function {NS}:{finder}")
        nxt = f"build/{i + 1}" if i + 1 < len(targets) else "build/done"
        lines.append(f"schedule function {NS}:{nxt} 1t")
        f[f"build/{i}"] = lines
    f["build/done"] = sorted({f"forceload remove {x} {z}" for _, x, z, _ in targets}) + [
        f"data modify storage {NS}:state built set value 1b",
        f'tellraw @a {{"text":"{TITLE}: stations and tour signs are ready. Press a station button for the map.","color":"green"}}',
    ]

    # Ground search: nearest column within SEARCH_RADIUS whose top is ground (not a roof).
    # Spiral out to the nearest open ground. First pass: Arnis's real ground (a thin crust with
    # open space under it). Second pass: the older, looser rule. Last resort: the top block.
    # Tour signs use the same search, but skip spots near a station, so a sign never ends up
    # where you arrive (the nearest good ground may be right by the station).
    for finder, prefix in (("find_ground", ""), ("find_sign_ground", "sign_")):
        f[finder] = ["# Spiral out from here to the nearest open ground."]
        for check, radius in (("ground_open", OPEN_SEARCH_RADIUS), ("ground_ok", SEARCH_RADIUS)):
            for dx, dz in spiral_offsets(radius):
                f[finder].append(
                    f"execute positioned ~{dx} 0 ~{dz} positioned over motion_blocking_no_leaves "
                    f"if function {NS}:{prefix}{check} run return run function {NS}:found with storage {NS}:tmp")
        f[finder].append(
            f"execute positioned over motion_blocking_no_leaves run function {NS}:found with storage {NS}:tmp")
    f["ground_open"] = [
        "# Arnis's ground is a crust a few blocks thick with open space under it. A roof has floors",
        "# or the ground crust somewhere in the 6-16 blocks below it, so it fails this check.",
        "execute if block ~ ~-1 ~ #minecraft:replaceable run return fail",
        "execute if block ~ ~-1 ~ water run return fail",
        "execute if block ~ ~-1 ~ lava run return fail",
    ] + [f"execute unless block ~ ~-{d} ~ #{NS}:hollow run return fail" for d in (6, 8, 10, 12, 14, 16)] + [
        "return 1",
    ]
    away = f"execute if entity @e[type=marker,tag={NS}_station,distance=..{SIGN_KEEP_AWAY}] run return fail"
    f["sign_ground_open"] = ["# Like ground_open, but not near a station."] + [away] + f["ground_open"]
    f["found"] = [f"$function {NS}:put/$(id)"]
    f["ground_ok"] = [
        "# Standing here: ground underfoot, and solid below it (a roof has rooms or air under it).",
        f"execute unless block ~ ~-1 ~ #{NS}:ground run return fail",
        f"execute if block ~ ~-3 ~ #{NS}:hollow run return fail",
        f"execute if block ~ ~-4 ~ #{NS}:hollow run return fail",
        "# Not the top of a wall or ledge: no drop of more than 3 blocks right next to it.",
        f"execute if block ~1 ~-4 ~ #{NS}:hollow run return fail",
        f"execute if block ~-1 ~-4 ~ #{NS}:hollow run return fail",
        f"execute if block ~ ~-4 ~1 #{NS}:hollow run return fail",
        f"execute if block ~ ~-4 ~-1 #{NS}:hollow run return fail",
        "return 1",
    ]
    f["sign_ground_ok"] = ["# Like ground_ok, but not near a station."] + [away] + f["ground_ok"]

    # Stations
    for key, (label, _, _, _) in STATIONS.items():
        tid = f"station_{key}"
        f[f"put/{tid}"] = [
            f"# {label} station, built here (standing level).",
            f'summon marker ~ ~ ~1 {{Tags:["{NS}_tmp"]}}',
            f"execute as @e[type=marker,tag={NS}_tmp,limit=1] run function {NS}:store/{key}",
            f"kill @e[type=marker,tag={NS}_tmp]",
            f"kill @e[type=marker,tag={NS}_station,distance=..1]",
            f'summon marker ~ ~ ~ {{Tags:["{NS}_station"]}}',
            f"function {NS}:station/structure",
            f"setblock ~ ~2 ~-1 oak_wall_sign[facing=south]{{is_waxed:1b,front_text:{{has_glowing_text:1b,"
            f"messages:[{text('Station')},{text(label)},{text('Press button')},{text('for map menu')}]}}}}",
        ]
        f[f"store/{key}"] = [
            f"execute store result storage {NS}:stations {key}.{axis} double 0.5 run data get entity @s Pos[{i}] 2"
            for i, axis in enumerate("xyz")
        ]
        f[f"go/{key}"] = [
            f"# Teleport yourself to the {label} station.",
            f'execute unless data storage {NS}:stations {key} run return run tellraw @s {{"text":"That station is not built yet.","color":"red"}}',
            f"function {NS}:tp with storage {NS}:stations {key}",
            f'tellraw @s {{"text":"Welcome to {label}!","color":"gold"}}',
        ]
        f[f"move/{key}"] = [
            f"# Rebuild the {label} station where you are standing.",
            f"execute align xz positioned ~0.5 ~ ~0.5 run function {NS}:put/{tid}",
            f'tellraw @s {{"text":"{label} station moved here.","color":"green"}}',
        ]
    f["tp"] = ["$tp @s $(x) $(y) $(z) 180 0"]
    f["tick"] = [
        "# Map menu buttons set this trigger; teleport whoever pressed one.",
        f"scoreboard players enable @a {NS}_go",
        f"execute as @a[scores={{{NS}_go=1..}}] at @s run function {NS}:menu_choice",
    ]
    f["menu_choice"] = [
        f"execute if score @s {NS}_go matches {i + 1} run function {NS}:go/{key}"
        for i, key in enumerate(STATIONS)
    ] + [f"scoreboard players set @s {NS}_go 0"]
    f["menu"] = [f"dialog show @s {NS}:menu"]
    f["station/structure"] = [
        "# Platform, a short wall with one button that opens the map menu. You stand 2 in front.",
        "fill ~-2 ~ ~-3 ~2 ~4 ~2 air",
        "fill ~-2 ~-1 ~-3 ~2 ~-1 ~2 smooth_stone",
        "fill ~-1 ~ ~-2 ~1 ~2 ~-2 smooth_stone",
        "setblock ~-1 ~2 ~-2 sea_lantern",
        "setblock ~1 ~2 ~-2 sea_lantern",
        f'setblock ~ ~1 ~-2 command_block[facing=up]{{Command:"execute as @p run function {NS}:menu"}}',
        "setblock ~ ~1 ~-1 stone_button[face=wall,facing=south]",
    ]

    # Tour signs
    for i, (_, _, lines) in enumerate(SIGNS):
        msgs = "[" + ",".join(text(s) for s in lines) + "]"
        side = f"{{has_glowing_text:1b,messages:{msgs}}}"
        f[f"put/sign_{i}"] = [
            f"# Tour sign: {' / '.join(s for s in lines if s)}",
            "setblock ~ ~ ~ stone_brick_wall",
            f"setblock ~ ~1 ~ oak_sign[rotation=0]{{is_waxed:1b,front_text:{side},back_text:{side}}}",
        ]

    return f


def dialog():
    return {
        "type": "minecraft:multi_action",
        "title": {"text": f"{TITLE} map", "color": "gold"},
        "body": {"type": "minecraft:plain_message", "contents": "Where would you like to go?"},
        "columns": 2,
        "actions": [
            # /trigger needs no permissions, so the game runs it without a confirmation screen.
            {"label": label, "action": {"type": "minecraft:run_command", "command": f"trigger {NS}_go set {i + 1}"}}
            for i, (key, (label, _, _, _)) in enumerate(STATIONS.items())
        ],
        "exit_action": {"label": "Close"},
    }


def build():
    check_inside_areas()
    out = Path(__file__).resolve().parent.parent / "release" / f"{PACK_NAME}.zip"
    out.parent.mkdir(exist_ok=True)
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("pack.mcmeta", json.dumps({"pack": {
            "description": f"{TITLE}: stations and tour signs v{VERSION}",
            "min_format": DATA_FORMAT,
            "max_format": 1000,
        }}, indent=2))
        z.writestr("data/minecraft/tags/function/load.json", json.dumps({"values": [f"{NS}:load"]}, indent=2))
        z.writestr("data/minecraft/tags/function/tick.json", json.dumps({"values": [f"{NS}:tick"]}, indent=2))
        for tag, blocks in {"ground": GROUND, "hollow": HOLLOW}.items():
            z.writestr(f"data/{NS}/tags/block/{tag}.json", json.dumps({"values": blocks}, indent=2))
        z.writestr(f"data/{NS}/dialog/menu.json", json.dumps(dialog(), indent=2))
        for name, lines in functions().items():
            z.writestr(f"data/{NS}/function/{name}.mcfunction", "\n".join(lines) + "\n")
    print("wrote", out)


def arnis_args():
    """The Arnis options for this world (no --output-dir). Also used by the GitHub build."""
    (a, b, c, d) = next(iter(AREAS.values()))[1]
    _, lat, lon, _ = STATIONS[next(iter(STATIONS))]
    return [f"--bbox={a},{b},{c},{d}", "--projection", "web_mercator", "--vanilla-height",
            "--signage", "full", "--spawn-lat", str(lat), "--spawn-lng", str(lon)]


def commands():
    args = arnis_args()
    (Path(__file__).resolve().parent / "arnis-args.txt").write_text("\n".join(args) + "\n")
    print("\nArnis command (add --output-dir):")
    print("  " + " ".join(f'"{x}"' if "," in x else x for x in args))
    print("\nStation block coordinates (before the ground search):")
    for key, (label, lat, lon, _) in STATIONS.items():
        x, z = to_block(lat, lon)
        print(f"  {label}: x={x} z={z}")


if __name__ == "__main__":
    build()
    commands()
