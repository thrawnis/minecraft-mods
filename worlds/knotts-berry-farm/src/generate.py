"""Generate the Knott's Berry Farm world datapack and print the Arnis command.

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

VERSION = "1.0.0"
TITLE = "Knott's Berry Farm"
NS = "kbf"
PACK_NAME = f"knotts-berry-farm-datapack-{VERSION}"
DATA_FORMAT = 101  # data pack format of Minecraft 26.1
SEARCH_RADIUS = 24  # how far (blocks) to look for solid ground around a station or sign (loose rule)
OPEN_SEARCH_RADIUS = 48  # how far to look for open street-level ground first

# The area: the theme park, Soak City, Independence Hall and the hotel. min_lat, min_lon, max_lat, max_lon
AREAS = {
    "park": ("Knott's Berry Farm", (33.8385, -118.0045, 33.8485, -117.9925)),
}

# Stations: key -> (menu label, lat, lon, placement). "ground" finds solid ground nearby.
STATIONS = {
    "ghost_town": ("Ghost Town", 33.84375, -117.99965, "ground"),
    "calico": ("Calico Mine & Railroad", 33.84440, -118.00060, "ground"),
    "ghostrider": ("GhostRider", 33.84320, -117.99880, "ground"),
    "wild_water": ("Wild Water Wilderness", 33.84250, -118.00120, "ground"),
    "boardwalk": ("The Boardwalk", 33.84540, -118.00120, "ground"),
    "fiesta": ("Fiesta Village", 33.84600, -117.99940, "ground"),
    "camp_snoopy": ("Camp Snoopy", 33.84620, -117.99850, "ground"),
    "independence": ("Independence Hall", 33.84230, -117.99600, "ground"),
    "soak_city": ("Soak City", 33.84150, -117.99520, "ground"),
    "hotel": ("Knott's Hotel", 33.84060, -117.99860, "ground"),
}

# Tour signs: (lat, lon, four lines of at most 15 characters).
SIGNS = [
    (33.84385, -117.99950, ["Knott's Berry", "Farm", "A berry stand", "since 1920"]),
    (33.84360, -117.99980, ["Ghost Town", "Opened 1940", "", ""]),
    (33.84297, -117.99903, ["GhostRider", "Wooden coaster", "Opened 1998", ""]),
    (33.84445, -118.00099, ["Calico Mine", "Ride", "Opened 1960", ""]),
    (33.84434, -118.00035, ["Calico", "Railroad", "Since 1952", ""]),
    (33.84535, -118.00056, ["Timber Mountain", "Log Ride", "Opened 1969", ""]),
    (33.84465, -118.00000, ["Silver Bullet", "Opened 2004", "", ""]),
    (33.84594, -118.00084, ["Xcelerator", "Opened 2002", "", ""]),
    (33.84453, -118.00148, ["HangTime", "Opened 2018", "", ""]),
    (33.84598, -118.00050, ["Supreme Scream", "Opened 1998", "", ""]),
    (33.84556, -118.00158, ["Sky Cabin", "Opened 1976", "", ""]),
    (33.84525, -118.00203, ["Coast Rider", "Opened 2013", "", ""]),
    (33.84584, -117.99925, ["Jaguar!", "Opened 1995", "", ""]),
    (33.84587, -117.99901, ["MonteZOOMa:", "The Forbidden", "Fortress", "First ran 1978"]),
    (33.84548, -117.99968, ["Merry-Go-Round", "Carousel built", "in 1902", ""]),
    (33.84226, -118.00162, ["Calico River", "Rapids", "Opened 1988", ""]),
    (33.84295, -118.00129, ["Pony Express", "Opened 2008", "", ""]),
    (33.84281, -118.00032, ["Mystery Lodge", "Opened 1994", "", ""]),
    (33.84312, -118.00030, ["Bird Cage", "Theatre", "Opened 1954", ""]),
    (33.84358, -118.00077, ["Boothill", "Ghost Town's", "cemetery", ""]),
    (33.84217, -117.99581, ["Independence", "Hall", "Full-size copy", "built 1966"]),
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
    for i, (lat, lon, _) in enumerate(SIGNS):
        x, z = to_block(lat, lon)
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
            lines.append(f"execute positioned {x + 0.5} 0 {z + 0.5} run function {NS}:find_ground")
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
    f["find_ground"] = ["# Spiral out from here to the nearest open ground."]
    for check, radius in (("ground_open", OPEN_SEARCH_RADIUS), ("ground_ok", SEARCH_RADIUS)):
        for dx, dz in spiral_offsets(radius):
            f["find_ground"].append(
                f"execute positioned ~{dx} 0 ~{dz} positioned over motion_blocking_no_leaves "
                f"if function {NS}:{check} run return run function {NS}:found with storage {NS}:tmp")
    f["find_ground"].append(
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

    # Stations
    for key, (label, _, _, _) in STATIONS.items():
        tid = f"station_{key}"
        f[f"put/{tid}"] = [
            f"# {label} station, built here (standing level).",
            f'summon marker ~ ~ ~1 {{Tags:["{NS}_tmp"]}}',
            f"execute as @e[type=marker,tag={NS}_tmp,limit=1] run function {NS}:store/{key}",
            f"kill @e[type=marker,tag={NS}_tmp]",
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
