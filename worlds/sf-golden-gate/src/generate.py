"""Generate the San Francisco: Golden Gate to the Wharf world datapack and print the Arnis command.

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
TITLE = "San Francisco"
NS = "sfgg"
PACK_NAME = f"sf-golden-gate-datapack-{VERSION}"
DATA_FORMAT = 101  # data pack format of Minecraft 26.1
SEARCH_RADIUS = 24  # how far (blocks) to look for solid ground around a station or sign (loose rule)
OPEN_SEARCH_RADIUS = 48  # how far to look for open street-level ground first
SIGN_CLEARANCE = 12  # signs within this many blocks of a station are moved aside
SIGN_KEEP_AWAY = 8  # in the game, a sign is never built closer than this to a station


# The area: San Francisco's north shore, from the Golden Gate Bridge (and its north end) and the
# Presidio along the Marina to Fisherman's Wharf, Pier 39, Coit Tower and Alcatraz.
# min_lat, min_lon, max_lat, max_lon
AREAS = {
    "north_shore": ("San Francisco north shore", (37.7860, -122.4880, 37.8380, -122.3980)),
}

# Stations: key -> (menu label, lat, lon, placement). "ground" finds solid ground nearby.
STATIONS = {
    "bridge_south": ("Golden Gate Bridge", 37.80750, -122.47500, "ground"),
    "vista_north": ("Vista Point (north end)", 37.83229, -122.47964, "ground"),
    "fort_point": ("Fort Point", 37.81020, -122.47650, "ground"),
    "baker_beach": ("Baker Beach", 37.79315, -122.48420, "ground"),
    "presidio": ("Presidio Main Post", 37.80180, -122.45700, "ground"),
    "crissy_field": ("Crissy Field", 37.80577, -122.44913, "ground"),
    "palace": ("Palace of Fine Arts", 37.80230, -122.44700, "ground"),
    "marina_green": ("Marina Green", 37.80660, -122.43913, "ground"),
    "fort_mason": ("Fort Mason", 37.80633, -122.42900, "ground"),
    "ghirardelli": ("Ghirardelli Square", 37.80560, -122.42295, "ground"),
    "lombard": ("Lombard Street", 37.80211, -122.41881, "ground"),
    "wharf": ("Fisherman's Wharf", 37.80813, -122.41659, "ground"),
    "pier_39": ("Pier 39", 37.80900, -122.41000, "ground"),
    "coit_tower": ("Coit Tower", 37.80238, -122.40583, "ground"),
    "exploratorium": ("Exploratorium", 37.80060, -122.39900, "ground"),
    "alcatraz": ("Alcatraz Island", 37.82673, -122.42300, "ground"),
}

# Tour signs: (lat, lon, four lines of at most 15 characters).
SIGNS = [
    (37.80770, -122.47530, ["Golden Gate", "Bridge", "Opened 1937", "2.7 km long"]),
    (37.80800, -122.47460, ["Its towers rise", "227 m above", "the water", ""]),
    (37.83229, -122.47964, ["Vista Point", "Golden Gate", "Bridge, north", ""]),
    (37.81051, -122.47710, ["Fort Point", "Built 1853-61", "under the", "bridge's arch"]),
    (37.79315, -122.48474, ["Baker Beach", "", "", ""]),
    (37.80131, -122.45653, ["Presidio", "Military post", "1776-1994", ""]),
    (37.80577, -122.44913, ["Crissy Field", "A former Army", "airfield", ""]),
    (37.80292, -122.44839, ["Palace of", "Fine Arts", "Built 1915 for", "a world's fair"]),
    (37.80660, -122.43913, ["Marina Green", "", "", ""]),
    (37.80633, -122.42900, ["Fort Mason", "", "", ""]),
    (37.80641, -122.42390, ["Maritime", "Museum", "Art Deco", "bathhouse"]),
    (37.80951, -122.42190, ["Hyde Street", "Pier", "Historic ships", ""]),
    (37.80704, -122.42124, ["Cable car", "turntable", "Cable cars", "since 1873"]),
    (37.80587, -122.42295, ["Ghirardelli", "Square", "A chocolate", "factory"]),
    (37.80211, -122.41881, ["Lombard Street", "8 hairpin", "turns", ""]),
    (37.80813, -122.41659, ["Fisherman's", "Wharf", "", ""]),
    (37.80925, -122.41579, ["Musée", "Mécanique", "Antique arcade", "machines"]),
    (37.80993, -122.41018, ["Pier 39", "Opened 1978", "", ""]),
    (37.81064, -122.41158, ["Pier 39", "Sea lions", "Here since 1990", ""]),
    (37.80238, -122.40583, ["Coit Tower", "Built 1933", "64 m tall", ""]),
    (37.80090, -122.39853, ["Exploratorium", "Science museum", "on Pier 15", ""]),
    (37.82673, -122.42300, ["Alcatraz", "Federal prison", "1934-1963", ""]),
    (37.82625, -122.42229, ["Alcatraz", "Lighthouse", "Built 1909", ""]),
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
    # where you arrive (on a small island the nearest land may be right by the station).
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
