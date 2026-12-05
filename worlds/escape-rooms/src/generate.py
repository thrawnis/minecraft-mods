"""Generate the Escape Rooms datapack (and the in-game test's solution script).

Seven themed rooms in a row, floating in the sky, each locked by a puzzle made from plain
Minecraft parts: a hidden button, a lever code, item frames, a star-counting keypad, a broken
redstone wire, a crypt riddle and a final vault code. Solving a room's puzzle gives you that
room's key (with a number engraved on it); use the key at the iron door to step into the next
room. A hint item gives up to three hints per room (each adds 30 seconds). Your own timer,
checkpoint and best time work separately for each player, on a LAN world or a server: a solved
puzzle resets after a moment, so everyone has to solve it themselves.

Run: python3 src/generate.py   -> release/escape-rooms-datapack-<VERSION>.zip and src/solution.json
In game: /function esc:build builds the rooms above where you stand (the ready-made world has them).
"""
import json
import zipfile
from pathlib import Path

VERSION = "1.0.0"
NS = "esc"
DATA_FORMAT = 101  # data pack format of Minecraft 26.1
BUILD_Y = 150
ROOT = Path(__file__).resolve().parent.parent
HINT_PENALTY = 30  # seconds per hint
DIGITS = [4, 1, 7, 3, 9, 2]  # engraved on the keys of rooms 1-6: the vault code
VAULT_CODE = int("".join(map(str, DIGITS)))
STAR_COUNT = 11

# Each room's inside is 9x9 (x 1..9, z 0..8) and 5 high (y 1..5), in "room" coordinates;
# room r's x is 11r + local x. Room 0 is the lobby, 1-7 are the puzzles, 8 is the treasure room.
ROOMS = [
    # name, floor, wall, ceiling, light level
    ("Lobby", "polished_andesite", "stone_bricks", "stone_bricks", 15),
    ("The Library", "dark_oak_planks", "dark_oak_planks", "dark_oak_planks", 10),
    ("The Laboratory", "white_concrete", "quartz_block", "quartz_block", 15),
    ("The Gallery", "smooth_quartz", "white_terracotta", "smooth_quartz", 15),
    ("The Observatory", "deepslate_tiles", "black_concrete", "black_concrete", 0),
    ("The Workshop", "spruce_planks", "bricks", "spruce_planks", 14),
    ("The Crypt", "cobbled_deepslate", "deepslate_bricks", "deepslate_bricks", 12),
    ("The Vault", "polished_blackstone", "iron_block", "polished_blackstone", 13),
    ("The Treasure Room", "gold_block", "quartz_bricks", "glass", 15),
]
N_PUZZLES = 7

HINTS = {
    1: ["Not every book can be read... look closely at the bookshelves, low down.",
        "Check the bookshelves along the south wall (on your right as you came in).",
        "There's a small wooden button on the south shelves, just above the floor, near the door."],
    2: ["The numbers above the levers matter. The note on the wall says which ones to switch on.",
        "'Prime suspects': which of the numbers 1 to 5 are prime numbers?",
        "Turn on levers 2, 3 and 5 only (1 and 4 off), then press the TEST button."],
    3: ["Right-click an item frame to turn its arrow.",
        "Point each arrow at what the sign under it names. You're facing north.",
        "Sky: up. Sunrise (east): right. Floor: down. Sunset (west): left. Then press TEST."],
    4: ["Look up at the ceiling.",
        "Count only the white-blue stars. The yellow lights are planets.",
        f"There are {STAR_COUNT} stars. Press the keypad button and enter {STAR_COUNT}."],
    5: ["Fix the broken wire: place redstone dust on the dark gaps, then flip the lever.",
        "Get redstone dust from the button on the south wall. It only goes on the dark blocks.",
        "There are three gaps in the wire. Fill all three, then flip the lever at the west end."],
    6: ["Look at which way each skull is facing.",
        "The exit is the iron door, on the east wall.",
        "Turn on the levers in front of the 1st and 3rd skulls (from the left), then press TEST."],
    7: ["Every key you found had a number engraved on it.",
        "Enter the six numbers in order, from room 1 to room 6, as one number.",
        f"The code is {VAULT_CODE}. Press the keypad button and enter it."],
}


def X(r, lx):
    return 11 * r + lx  # every room has its own walls (x0 and x0 + 10), so each side shows its own room's blocks


LOBBY = (X(0, 5), 1, 4)  # where you stand at the start (feet), room coordinates


def R(x, y, z):
    return f"~{x - LOBBY[0]} ~{y - LOBBY[1]} ~{z - LOBBY[2]}"


def rel(x, y, z):
    return [x - LOBBY[0], y - LOBBY[1], z - LOBBY[2]]


def nbt_text(lines):
    msgs = "[" + ",".join(json.dumps(s) for s in lines) + "]"
    return f"{{has_glowing_text:1b,messages:{msgs}}}"


def wall_sign(x, y, z, facing, lines, wood="oak"):
    return f"setblock {R(x, y, z)} {wood}_wall_sign[facing={facing}]{{is_waxed:1b,front_text:{nbt_text(lines)}}}"


def marker(x, y, z, kind, ident):
    return f'summon marker {R(x, y, z)} {{Tags:["{NS}","{NS}_{kind}"],data:{{id:"{ident}"}}}}'


class Build:
    def __init__(self):
        self.steps = []
        self.solution = []   # bot actions, room coordinates

    def act(self, **kw):
        self.solution.append(kw)


def build():
    b = Build()
    shells = []
    for r, (name, floor, wall, ceil, light) in enumerate(ROOMS):
        x0 = X(r, 0)
        shells += [
            f"fill {R(x0, 0, -1)} {R(x0 + 10, 6, 9)} {wall} hollow",
            f"fill {R(x0 + 1, 0, 0)} {R(x0 + 9, 0, 8)} {floor}",
            f"fill {R(x0 + 1, 6, 0)} {R(x0 + 9, 6, 8)} {ceil}",
        ]
        if light:
            for lx in (3, 7):
                for lz in (2, 6):
                    shells.append(f"setblock {R(X(r, lx), 5, lz)} light[level={light}]")
    b.steps.append(shells)

    # doors: room r's door is in its east wall (local x 10) at z 4, with a doorway in the next room's west wall
    doors = []
    for r in range(0, N_PUZZLES + 1):
        x = X(r, 10)
        if r == 0:
            doors.append(f"fill {R(x, 1, 3)} {R(x + 1, 3, 5)} air")  # the lobby opens straight into room 1
            continue
        doors += [
            f"fill {R(x + 1, 1, 4)} {R(x + 1, 2, 4)} air",
            f"setblock {R(x, 1, 4)} iron_door[facing=east,half=lower,hinge=left]",
            f"setblock {R(x, 2, 4)} iron_door[facing=east,half=upper,hinge=left]",
            f"setblock {R(x, 3, 4)} gold_block" if r == N_PUZZLES else f"setblock {R(x, 3, 4)} chiseled_stone_bricks",
            marker(X(r, 9), 1, 4, "door", f"d{r}"),
        ]
        if r < N_PUZZLES:
            doors.append(wall_sign(X(r, 9), 3, 3, "west", ["LOCKED", "Use this room's", "key here", ""]))
    b.steps.append(doors)

    c = []
    # ---------- lobby ----------
    c += [
        wall_sign(X(0, 1), 3, 4, "east", ["ESCAPE ROOMS", "7 locked rooms.", "Solve each one", "to find its key"]),
        wall_sign(X(0, 1), 3, 2, "east", ["Use the KEY", "item at the", "iron door to", "go on"]),
        wall_sign(X(0, 1), 3, 6, "east", ["Stuck? Use the", "HINT item.", f"Each hint adds", f"{HINT_PENALTY} seconds"]),
        wall_sign(X(0, 9), 3, 1, "west", ["Your timer", "starts when", "you enter", "room 1 ->"]),
        f"fill {R(X(0, 1), 0, 0)} {R(X(0, 9), 0, 0)} polished_andesite",
        f"setblock {R(X(0, 5), 0, 4)} gold_block",
        f"fill {R(X(0, 3), 2, -1)} {R(X(0, 7), 4, -1)} glass",
        f"fill {R(X(0, 3), 2, 9)} {R(X(0, 7), 4, 9)} glass",
    ]
    b.act(t="walk", p=[X(1, 2) + 0.5, 1, 4.5])
    b.act(t="check_room", room=1)

    # ---------- 1: library ----------
    r = 1
    c += [f"fill {R(X(r, 1), 1, 0)} {R(X(r, 9), 4, 0)} bookshelf",
          f"fill {R(X(r, 1), 1, 8)} {R(X(r, 9), 4, 8)} bookshelf",
          f"fill {R(X(r, 3), 1, 1)} {R(X(r, 3), 3, 2)} bookshelf",
          f"fill {R(X(r, 6), 1, 1)} {R(X(r, 6), 3, 2)} bookshelf",
          f"setblock {R(X(r, 5), 1, 1)} lectern[facing=south,has_book=true]{{Book:{{id:\"written_book\",count:1,components:"
          f"{{\"minecraft:written_book_content\":{{title:\"Librarian's note\",author:\"The Librarian\",pages:["
          f"\"I hid the key to this room behind a little secret.\\n\\nNot every book on these shelves can be read. One of them can be pressed.\"]}}}}}}}}",
          f"setblock {R(X(r, 8), 1, 7)} oak_button[face=wall,facing=north]",
          marker(X(r, 8), 1, 7, "btn", "lib"),
          f"setblock {R(X(r, 2), 1, 1)} lantern",
          f"setblock {R(X(r, 9), 1, 1)} potted_fern",
          wall_sign(X(r, 9), 3, 6, "west", ["The Library", "Not every book", "can be read...", ""])]
    b.act(t="walk", p=[X(r, 8) + 0.5, 1, 5.5])
    b.act(t="use_block", at=[X(r, 8) + 0.5, 1.5, 7.9])
    b.act(t="key", room=r, door=[X(r, 9) + 0.5, 1, 4.5])

    # ---------- 2: laboratory ----------
    r = 2
    for i in range(5):
        c += [f"setblock {R(X(r, 3 + i), 2, 0)} lever[face=wall,facing=south]",
              wall_sign(X(r, 3 + i), 3, 0, "south", ["", str(i + 1), "", ""])]
    c += [f"setblock {R(X(r, 9), 2, 0)} stone_button[face=wall,facing=south]",
          wall_sign(X(r, 9), 3, 0, "south", ["", "TEST", "", ""]),
          marker(X(r, 9), 2, 0, "btn", "lab"),
          wall_sign(X(r, 5), 3, 8, "north", ["LAB RULES", "Only PRIME", "suspects may be", "switched on"]),
          wall_sign(X(r, 4), 3, 8, "north", ["Set the levers,", "then press", "TEST", ""]),
          f"setblock {R(X(r, 1), 1, 8)} brewing_stand",
          f"setblock {R(X(r, 2), 1, 8)} water_cauldron[level=3]",
          f"setblock {R(X(r, 9), 1, 8)} brewing_stand",
          f"fill {R(X(r, 1), 1, 0)} {R(X(r, 1), 2, 0)} glass",
          wall_sign(X(r, 9), 3, 6, "west", ["The Laboratory", "", "", ""])]
    b.act(t="walk", p=[X(r, 5) + 0.5, 1, 2.5])
    for i in (1, 2, 4):
        b.act(t="use_block", at=[X(r, 3 + i) + 0.5, 2.5, 0.15])
    b.act(t="walk", p=[X(r, 8) + 0.5, 1, 2.0])
    b.act(t="use_block", at=[X(r, 9) + 0.5, 2.5, 0.1])
    b.act(t="key", room=r, door=[X(r, 9) + 0.5, 1, 4.5])

    # ---------- 3: gallery ----------
    r = 3
    labels = ["Sky", "Sunrise", "Floor", "Sunset"]
    for i, lab in enumerate(labels):
        x = X(r, 2 + 2 * i)
        c += [f'summon item_frame {R(x, 3, 0)} {{Facing:3b,Invulnerable:1b,Item:{{id:"minecraft:arrow",count:1}},ItemRotation:0b,'
              f'Tags:["{NS}","{NS}_f{i + 1}"]}}',
              wall_sign(x, 2, 0, "south", ["", lab, "", ""])]
    c += [f"setblock {R(X(r, 9), 2, 2)} stone_button[face=wall,facing=west]",
          wall_sign(X(r, 9), 3, 2, "west", ["", "TEST", "", ""]),
          marker(X(r, 9), 2, 2, "btn", "gal"),
          wall_sign(X(r, 5), 3, 8, "north", ["THE GALLERY", "Point each arrow", "where its sign", "says"]),
          f"setblock {R(X(r, 1), 1, 8)} quartz_pillar", f"setblock {R(X(r, 1), 2, 8)} potted_poppy",
          f"setblock {R(X(r, 9), 1, 8)} quartz_pillar", f"setblock {R(X(r, 9), 2, 8)} potted_blue_orchid",
          wall_sign(X(r, 9), 3, 6, "west", ["The Gallery", "", "", ""])]
    for i, turns in enumerate((7, 1, 3, 5)):
        b.act(t="walk", p=[X(r, 2 + 2 * i) + 0.5, 1, 1.8])
        b.act(t="use_frame", at=[X(r, 2 + 2 * i) + 0.5, 3.5, 0.05], times=turns)
    b.act(t="walk", p=[X(r, 5) + 0.5, 1, 5.5])
    b.act(t="shot", at=[X(r, 5) + 0.5, 2.6, 0.0], name="gallery-arrows-set")
    b.act(t="walk", p=[X(r, 8) + 0.5, 1, 2.5])
    b.act(t="use_block", at=[X(r, 9) + 0.9, 2.5, 2.5])
    b.act(t="key", room=r, door=[X(r, 9) + 0.5, 1, 4.5])

    # ---------- 4: observatory ----------
    r = 4
    stars = [(2, 1), (3, 3), (2, 6), (4, 7), (5, 2), (6, 5), (7, 1), (8, 3), (7, 7), (9, 5), (4, 4)]
    planets = [(5, 6), (8, 8), (1, 4)]
    assert len(stars) == STAR_COUNT
    c += [f"setblock {R(X(r, x), 6, z)} sea_lantern" for x, z in stars]
    c += [f"setblock {R(X(r, x), 6, z)} glowstone" for x, z in planets]
    c += [f"setblock {R(X(r, 9), 2, 2)} polished_blackstone_button[face=wall,facing=west]",
          wall_sign(X(r, 9), 3, 2, "west", ["KEYPAD", "How many stars", "are shining?", ""]),
          marker(X(r, 9), 2, 2, "btn", "obs"),
          wall_sign(X(r, 5), 2, 8, "north", ["Stars shine", "white and blue.", "Planets glow", "yellow."]),
          f"setblock {R(X(r, 2), 1, 8)} lightning_rod",
          f"fill {R(X(r, 3), 2, -1)} {R(X(r, 7), 4, -1)} tinted_glass",
          wall_sign(X(r, 9), 3, 6, "west", ["The Observatory", "", "", ""])]
    b.act(t="walk", p=[X(r, 5) + 0.5, 1, 4.5])
    b.act(t="shot", at=[X(r, 5) + 0.5, 6.0, 3.0], name="observatory-ceiling")
    b.act(t="walk", p=[X(r, 8) + 0.5, 1, 2.5])
    b.act(t="use_block", at=[X(r, 9) + 0.9, 2.5, 2.5])
    b.act(t="dialog")
    b.act(t="code", value=STAR_COUNT)
    b.act(t="key", room=r, door=[X(r, 9) + 0.5, 1, 4.5])

    # ---------- 5: workshop ----------
    r = 5
    gaps = (3, 5, 7)
    c += [f"setblock {R(X(r, 2), 1, 6)} lever[face=floor,facing=east]",
          f"setblock {R(X(r, 8), 1, 6)} redstone_lamp",
          marker(X(r, 8), 1, 6, "lamp", "ws")]
    for lx in range(3, 8):
        if lx in gaps:
            c.append(f"setblock {R(X(r, lx), 0, 6)} polished_blackstone")
        else:
            c.append(f"setblock {R(X(r, lx), 1, 6)} redstone_wire[east=side,west=side]")
    c += [f"setblock {R(X(r, 2), 2, 8)} stone_button[face=wall,facing=north]",
          wall_sign(X(r, 2), 3, 8, "north", ["REDSTONE", "Press for", "dust", ""]),
          marker(X(r, 2), 2, 8, "btn", "dust"),
          wall_sign(X(r, 5), 3, 8, "north", ["Fix the wire", "on the floor,", "then flip the", "lever"]),
          f"setblock {R(X(r, 1), 1, 0)} crafting_table", f"setblock {R(X(r, 2), 1, 0)} anvil[facing=east]",
          f"setblock {R(X(r, 3), 1, 0)} smithing_table", f"setblock {R(X(r, 9), 1, 0)} barrel[facing=up]",
          wall_sign(X(r, 9), 3, 6, "west", ["The Workshop", "", "", ""])]
    b.act(t="walk", p=[X(r, 2) + 0.5, 1, 7.3])
    b.act(t="use_block", at=[X(r, 2) + 0.5, 2.5, 8.1])
    b.act(t="walk", p=[X(r, 5) + 0.5, 1, 4.5])
    for lx in gaps:
        b.act(t="place", at=[X(r, lx) + 0.5, 1.0, 6.5])
    b.act(t="walk", p=[X(r, 2) + 0.5, 1, 4.5])
    b.act(t="use_block", at=[X(r, 2) + 0.5, 1.2, 6.5])
    b.act(t="key", room=r, door=[X(r, 9) + 0.5, 1, 4.5])

    # ---------- 6: crypt ----------
    r = 6
    rots = [12, 0, 12, 4]   # east, south, east, west
    for i, rot in enumerate(rots):
        x = X(r, 2 + 2 * i)
        c += [f"setblock {R(x, 1, 1)} polished_deepslate", f"setblock {R(x, 2, 1)} skeleton_skull[rotation={rot}]",
              f"setblock {R(x, 1, 2)} lever[face=floor,facing=south]"]
    c += [f"setblock {R(X(r, 9), 2, 2)} stone_button[face=wall,facing=west]",
          wall_sign(X(r, 9), 3, 2, "west", ["", "TEST", "", ""]),
          marker(X(r, 9), 2, 2, "btn", "cry"),
          wall_sign(X(r, 5), 3, 8, "north", ["Only the dead", "who gaze upon", "the way out", "may rise"]),
          f"setblock {R(X(r, 1), 4, 8)} cobweb", f"setblock {R(X(r, 9), 4, 8)} cobweb",
          f"setblock {R(X(r, 1), 1, 8)} soul_lantern", f"setblock {R(X(r, 9), 1, 8)} candle[candles=4,lit=true]",
          wall_sign(X(r, 9), 3, 6, "west", ["The Crypt", "", "", ""])]
    b.act(t="walk", p=[X(r, 4) + 0.5, 1, 4.0])
    for i in (0, 2):
        b.act(t="use_block", at=[X(r, 2 + 2 * i) + 0.5, 1.1, 2.5])
    b.act(t="walk", p=[X(r, 5) + 0.5, 1, 6.0])
    b.act(t="shot", at=[X(r, 5) + 0.5, 1.6, 1.0], name="crypt-skulls")
    b.act(t="walk", p=[X(r, 8) + 0.5, 1, 3.0])
    b.act(t="use_block", at=[X(r, 9) + 0.9, 2.5, 2.5])
    b.act(t="key", room=r, door=[X(r, 9) + 0.5, 1, 4.5])

    # ---------- 7: vault ----------
    r = 7
    c += [f"setblock {R(X(r, 9), 2, 2)} polished_blackstone_button[face=wall,facing=west]",
          wall_sign(X(r, 9), 3, 2, "west", ["VAULT KEYPAD", "", "", ""]),
          marker(X(r, 9), 2, 2, "btn", "vault"),
          wall_sign(X(r, 5), 3, 8, "north", ["Every key had", "a number on it.", "Enter them in", "order: 1 to 6"]),
          f"fill {R(X(r, 1), 1, 8)} {R(X(r, 3), 1, 8)} gold_block", f"fill {R(X(r, 7), 1, 8)} {R(X(r, 9), 1, 8)} gold_block",
          f"setblock {R(X(r, 9), 3, 4)} gold_block",
          wall_sign(X(r, 9), 3, 6, "west", ["The Vault", "", "", ""])]
    # (the hint is tested here, before solving: it costs 30 seconds)
    b.act(t="hint")
    b.act(t="walk", p=[X(r, 8) + 0.5, 1, 2.5])
    b.act(t="use_block", at=[X(r, 9) + 0.9, 2.5, 2.5])
    b.act(t="dialog")
    b.act(t="code", value=123)
    b.act(t="code", value=VAULT_CODE)
    b.act(t="finish")

    # ---------- 8: treasure room ----------
    r = 8
    c += [f"fill {R(X(r, 3), 1, 0)} {R(X(r, 7), 1, 0)} chest[facing=south]",
          f"fill {R(X(r, 3), 1, 8)} {R(X(r, 7), 1, 8)} diamond_block",
          f"setblock {R(X(r, 5), 2, 8)} beacon",
          f"fill {R(X(r, 10), 1, 2)} {R(X(r, 10), 4, 6)} glass",
          wall_sign(X(r, 5), 3, 0, "south", ["YOU ESCAPED!", "", "Use the clock", "to play again"])]
    b.steps.append([x for x in c if x])
    return b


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


def key_item(r):
    return (f'carrot_on_a_stick[custom_data={{{NS}:"key",room:{r}}},item_model="minecraft:trial_key",'
            f'custom_name={{text:"Key {r}",color:"gold",italic:false}},'
            f'lore=[{{text:"Engraved: {DIGITS[r - 1] if r <= 6 else ""}",color:"yellow",italic:false}},'
            f'{{text:"Use it at this room\'s iron door",color:"gray",italic:false}}],unbreakable={{}}]')


def functions(b):
    f = {}
    span = (X(0, 0), -1, X(8, 10), 9)
    f["build"] = [
        "# Build the escape rooms above where you stand: you'll be in the lobby. Run once.",
        f"execute align xz positioned ~0.5 {BUILD_Y + 1} ~0.5 run function {NS}:build_here",
    ]
    lo = rel(span[0] - 1, 0, span[1] - 1)
    hi = rel(span[2] + 1, 0, span[3] + 1)
    f["build_here"] = [
        f"kill @e[type=marker,tag={NS}]",
        f"kill @e[type=item_frame,tag={NS}]",
        f"data modify storage {NS}:state built set value 0b",
        f"forceload add ~{lo[0]} ~{lo[2]} ~{hi[0]} ~{hi[2]}",
        f'summon marker ~ ~ ~ {{Tags:["{NS}","{NS}_origin"]}}',
        'tellraw @a {"text":"Building the escape rooms...","color":"yellow"}',
        f"schedule function {NS}:build_0 20t",
    ]
    for i, lines in enumerate(b.steps):
        nxt = f"schedule function {NS}:build_{i + 1} 2t" if i + 1 < len(b.steps) else f"schedule function {NS}:build_done 2t"
        f[f"build_{i}"] = [f"execute at @e[type=marker,tag={NS}_origin,limit=1] run function {NS}:build_{i}_blocks", nxt]
        f[f"build_{i}_blocks"] = lines
    f["build_done"] = [f"execute as @e[type=marker,tag={NS}_origin,limit=1] at @s run function {NS}:build_finish"]
    box = rel(span[0] - 2, -6, span[1] - 2)
    f["build_finish"] = [
        *[f"execute store result storage {NS}:state l{a} double 0.5 run data get entity @s Pos[{i}] 2" for i, a in enumerate("xyz")],
        f"summon marker ~{box[0]} ~{box[1]} ~{box[2]} {{Tags:[\"{NS}_tmp\"]}}",
        f"execute as @e[type=marker,tag={NS}_tmp,limit=1] run function {NS}:save_box",
        f"kill @e[type=marker,tag={NS}_tmp]",
        f"data modify storage {NS}:state dx set value {span[2] - span[0] + 4}",
        f"data modify storage {NS}:state dy set value 20",
        f"data modify storage {NS}:state dz set value {span[3] - span[1] + 4}",
        f"forceload remove ~{lo[0]} ~{lo[2]} ~{hi[0]} ~{hi[2]}",
        f"data modify storage {NS}:state built set value 1b",
        f"execute as @a run function {NS}:restart",
        'tellraw @a {"text":"The escape rooms are ready! You\'re in the lobby.","color":"green"}',
    ]
    f["save_box"] = [f"execute store result storage {NS}:state b{a} double 1 run data get entity @s Pos[{i}]" for i, a in enumerate("xyz")]

    f["load"] = [
        f"scoreboard objectives add {NS}_c dummy",
        *[f"scoreboard players set #{n} {NS}_c {n}" for n in (2, 20, 1200)],
        f"scoreboard players set #-1 {NS}_c -1",
        *[f"scoreboard objectives add {NS}_{o} dummy" for o in ("cp", "run", "time", "best", "h", "hints", "id", "m", "s", "t")],
        f'scoreboard objectives add {NS}_board dummy {{"text":"Escape Rooms best","color":"gold"}}',
        f"scoreboard objectives add {NS}_use minecraft.used:minecraft.carrot_on_a_stick",
        f"scoreboard objectives add {NS}_code trigger",
        f"scoreboard objectives add {NS}_restart trigger",
        f"scoreboard objectives setdisplay sidebar {NS}_board",
    ]
    f["tick"] = [
        f"execute if data storage {NS}:state {{built:1b}} run function {NS}:tick_all with storage {NS}:state",
    ]
    f["tick_all"] = [
        f"execute as @e[type=marker,tag={NS}_door,tag=!{NS}_init] run function {NS}:init_door",
        "# buttons: act once per press",
        f"execute as @e[type=marker,tag={NS}_btn] at @s if block ~ ~ ~ #minecraft:buttons[powered=true] unless entity @s[tag={NS}_down] "
        f"run function {NS}:pressed with entity @s data",
        f"execute as @e[type=marker,tag={NS}_btn,tag={NS}_down] at @s unless block ~ ~ ~ #minecraft:buttons[powered=true] run tag @s remove {NS}_down",
        f"execute as @e[type=marker,tag={NS}_lamp] at @s if block ~ ~ ~ redstone_lamp[lit=true] unless entity @s[tag={NS}_down] run function {NS}:solved_ws",
        f"execute as @e[type=marker,tag={NS}_lamp,tag={NS}_down] at @s unless block ~ ~ ~ redstone_lamp[lit=true] run tag @s remove {NS}_down",
        f"$execute as @a[x=$(bx),y=$(by),z=$(bz),dx=$(dx),dy=$(dy),dz=$(dz),gamemode=!spectator] at @s run function {NS}:player with storage {NS}:state",
    ]
    f["init_door"] = []
    # door markers carry their room number
    for r in range(1, N_PUZZLES + 1):
        f["init_door"].append(f'execute if entity @s[nbt={{data:{{id:"d{r}"}}}}] run scoreboard players set @s {NS}_id {r}')
    f["init_door"].append(f"tag @s add {NS}_init")
    f["pressed"] = [f"tag @s add {NS}_down", f"$function {NS}:btn/$(id)"]

    f["player"] = [
        f"scoreboard players enable @s {NS}_code",
        f"scoreboard players enable @s {NS}_restart",
        f"execute unless score @s {NS}_cp matches 0.. run return run function {NS}:restart",
        f"execute if score @s {NS}_restart matches 1.. run return run function {NS}:restart",
        f"execute if score @s {NS}_use matches 1.. run function {NS}:use_item",
        f"execute unless score @s {NS}_code matches 0 run function {NS}:code",
        "# walking from the lobby into room 1 starts the timer",
        f"$execute if score @s {NS}_run matches 0 if score @s {NS}_cp matches 0 positioned $(lx) $(ly) $(lz) "
        f"positioned ~{X(1, 0) - LOBBY[0]} ~-2 ~{-LOBBY[2]} if entity @s[dx=9,dy=6,dz=9] run function {NS}:start",
        "effect give @s saturation 1 0 true",
        f"execute if score @s {NS}_run matches 1 run scoreboard players add @s {NS}_time 1",
        f"execute if score @s {NS}_run matches 1 run function {NS}:hud",
    ]
    f["restart"] = [
        f"scoreboard players set @s {NS}_restart 0",
        f"scoreboard players set @s {NS}_cp 0",
        f"scoreboard players set @s {NS}_run 0",
        f"scoreboard players set @s {NS}_time 0",
        f"scoreboard players set @s {NS}_h 0",
        f"scoreboard players set @s {NS}_hints 0",
        f"clear @s carrot_on_a_stick[custom_data~{{{NS}:\"key\"}}]",
        "clear @s redstone",
        f"function {NS}:to_lobby with storage {NS}:state",
        f"function {NS}:give_items",
        'title @s actionbar {"text":"In the lobby: walk into room 1 to start your timer","color":"yellow"}',
    ]
    f["to_lobby"] = ["$tp @s $(lx) $(ly) $(lz) -90 0"]
    f["give_items"] = [
        f'clear @s carrot_on_a_stick[custom_data={{{NS}:"hint"}}]',
        f'clear @s carrot_on_a_stick[custom_data={{{NS}:"restart"}}]',
        f'item replace entity @s hotbar.7 with carrot_on_a_stick[custom_data={{{NS}:"hint"}},item_model="minecraft:book",'
        f'custom_name={{text:"Hint (+{HINT_PENALTY} s)",color:"aqua",italic:false}},unbreakable={{}}]',
        f'item replace entity @s hotbar.8 with carrot_on_a_stick[custom_data={{{NS}:"restart"}},item_model="minecraft:clock",'
        f'custom_name={{text:"Restart from the lobby",color:"red",italic:false}},unbreakable={{}}]',
    ]
    f["use_item"] = [
        f"scoreboard players set @s {NS}_use 0",
        f'execute if items entity @s weapon.mainhand carrot_on_a_stick[custom_data={{{NS}:"hint"}}] run return run function {NS}:hint',
        f'execute if items entity @s weapon.mainhand carrot_on_a_stick[custom_data={{{NS}:"restart"}}] run return run function {NS}:restart',
        f'execute if items entity @s weapon.mainhand carrot_on_a_stick[custom_data~{{{NS}:"key"}}] run return run function {NS}:use_key',
    ]
    f["start"] = [
        f"scoreboard players set @s {NS}_run 1",
        f"scoreboard players set @s {NS}_cp 1",
        f"scoreboard players set @s {NS}_time 0",
        f"scoreboard players set @s {NS}_h 0",
        "playsound minecraft:block.note_block.pling master @s ~ ~ ~ 1 1.5",
        f'title @s subtitle {{"text":"Room 1/{N_PUZZLES}: {ROOMS[1][0]}","color":"green"}}',
        'title @s title ""',
    ]
    # hints
    f["hint"] = [
        f"execute if score @s {NS}_cp matches 0 run return run tellraw @s {{\"text\":\"Walk into room 1 first.\",\"color\":\"gray\"}}",
        f"execute if score @s {NS}_h matches 3.. run return run tellraw @s {{\"text\":\"No more hints for this room: you've had all three.\",\"color\":\"gray\"}}",
        f"scoreboard players add @s {NS}_h 1",
        f"scoreboard players add @s {NS}_hints 1",
        f"execute if score @s {NS}_run matches 1 run scoreboard players add @s {NS}_time {HINT_PENALTY * 20}",
        "playsound minecraft:item.book.page_turn master @s ~ ~ ~ 1 1",
    ]
    for r, hs in HINTS.items():
        for k, text in enumerate(hs, start=1):
            f["hint"].append(
                f'execute if score @s {NS}_cp matches {r} if score @s {NS}_h matches {k} run tellraw @s '
                f'[{{"text":"Hint {k}/3 (+{HINT_PENALTY} s): ","color":"aqua"}},{{"text":{json.dumps(text)},"color":"white"}}]')
    # keys and doors
    f["give_key"] = [
        "# as the solver: the key for the room you're in (only one at a time)",
        f"clear @s carrot_on_a_stick[custom_data~{{{NS}:\"key\"}}]",
        "playsound minecraft:block.chest.open master @s ~ ~ ~ 1 1.2",
    ]
    for r in range(1, N_PUZZLES):
        f["give_key"] += [
            f"execute if score @s {NS}_cp matches {r} run give @s {key_item(r)}",
            f'execute if score @s {NS}_cp matches {r} run tellraw @s [{{"text":"You found Key {r}! ","color":"gold"}},'
            f'{{"text":"A number is engraved on it: ","color":"white"}},{{"text":"{DIGITS[r - 1]}","color":"yellow","bold":true}},'
            f'{{"text":". Use the key at the iron door.","color":"white"}}]',
        ]
    f["give_key"].append(f'title @s actionbar {{"text":"You found the key! Use it at the iron door.","color":"gold"}}')
    f["use_key"] = [
        f"tag @s add {NS}_self",
        f"execute as @e[type=marker,tag={NS}_door,distance=..3.5] if score @s {NS}_id = @p[tag={NS}_self] {NS}_cp run tag @p[tag={NS}_self] add {NS}_open",
        f"execute if entity @s[tag={NS}_open] run function {NS}:through_door",
        f"execute unless entity @s[tag={NS}_open] run tellraw @s {{\"text\":\"Use the key at this room's iron door (on the east wall).\",\"color\":\"gray\"}}",
        f"tag @s remove {NS}_open",
        f"tag @s remove {NS}_self",
    ]
    f["through_door"] = [
        f"clear @s carrot_on_a_stick[custom_data~{{{NS}:\"key\"}}]",
        "playsound minecraft:block.iron_door.open master @s ~ ~ ~ 1 1",
        f"scoreboard players add @s {NS}_cp 1",
        f"scoreboard players set @s {NS}_h 0",
        f"function {NS}:to_room with storage {NS}:state",
    ] + [f'execute if score @s {NS}_cp matches {r} run title @s subtitle {{"text":"Room {r}/{N_PUZZLES}: {ROOMS[r][0]}","color":"green"}}'
         for r in range(2, N_PUZZLES + 1)] + ['title @s title ""']
    f["to_room"] = ["# just inside the west door of your room"]
    for r in range(1, N_PUZZLES + 2):
        x, y, z = rel(X(r, 1), 1, 4)
        f["to_room"].append(f"$execute if score @s {NS}_cp matches {r} positioned $(lx) $(ly) $(lz) run tp @s ~{x} ~{y} ~{z} -90 0")
    # button puzzles (run as the button's marker, at the button)
    near = "@p[distance=..6,gamemode=!spectator]"
    f["btn/lib"] = [f"execute as {near} if score @s {NS}_cp matches 1 run function {NS}:give_key",
                    "playsound minecraft:block.wooden_button.click_on master @a ~ ~ ~ 1 0.6"]
    lab_ok = " ".join(f"if block ~{-6 + i} ~ ~ lever[powered={'true' if i + 1 in (2, 3, 5) else 'false'}]" for i in range(5))
    f["btn/lab"] = [
        f"execute {lab_ok} as {near} if score @s {NS}_cp matches 2 run function {NS}:give_key",
        f"execute {lab_ok} run return run function {NS}:reset_lab",
        f"tellraw {near} {{\"text\":\"Bzzt. Wrong levers: the experiment fizzles and they all switch off.\",\"color\":\"red\"}}",
        "playsound minecraft:block.fire.extinguish master @a ~ ~ ~ 1 1",
        f"function {NS}:reset_lab",
    ]
    f["reset_lab"] = [f"fill ~-6 ~ ~ ~-2 ~ ~ lever[face=wall,facing=south,powered=false] replace lever"]
    gal_ok = " ".join(f"if entity @e[type=item_frame,tag={NS}_f{i + 1},nbt={{ItemRotation:{rot}b}}]"
                      for i, rot in enumerate((7, 1, 3, 5)))
    f["btn/gal"] = [
        f"execute {gal_ok} as {near} if score @s {NS}_cp matches 3 run function {NS}:give_key",
        f"execute {gal_ok} run return run function {NS}:reset_gal",
        f"tellraw {near} {{\"text\":\"Click. The arrows spin back: that wasn't right.\",\"color\":\"red\"}}",
        f"function {NS}:reset_gal",
    ]
    f["reset_gal"] = [f'data merge entity @e[type=item_frame,tag={NS}_f{i},limit=1] {{ItemRotation:0b,Item:{{id:"minecraft:arrow",count:1}}}}'
                      for i in range(1, 5)]
    f["btn/obs"] = [f"execute as {near} run dialog show @s {NS}:keypad", "playsound minecraft:block.stone_button.click_on master @a ~ ~ ~ 1 1"]
    f["btn/vault"] = f["btn/obs"]
    f["btn/dust"] = [
        f"execute as {near} run clear @s redstone",
        f'execute as {near} run give @s redstone[can_place_on=[{{blocks:"minecraft:polished_blackstone"}}]] 3',
        f"tellraw {near} {{\"text\":\"Here's some redstone. It only sticks to the dark blocks in the wire.\",\"color\":\"gray\"}}",
    ]
    f["solved_ws"] = [
        "# as the lamp's marker: the wire works",
        f"tag @s add {NS}_down",
        f"execute as @p[distance=..8,gamemode=!spectator] if score @s {NS}_cp matches 5 run function {NS}:give_key",
        "# reset: take the dust out of the gaps and flip the lever back",
    ] + [f"setblock ~{lx - 8} ~ ~ air" for lx in (3, 5, 7)] + [
        "setblock ~-6 ~ ~ lever[face=floor,facing=east,powered=false]",
        "playsound minecraft:block.beacon.power_select master @a ~ ~ ~ 1 1.5",
    ]
    cry_ok = " ".join(f"if block ~{-7 + 2 * i} ~-1 ~ lever[powered={'true' if i in (0, 2) else 'false'}]" for i in range(4))
    f["btn/cry"] = [
        f"execute {cry_ok} as {near} if score @s {NS}_cp matches 6 run function {NS}:give_key",
        f"execute {cry_ok} run return run function {NS}:reset_cry",
        f"tellraw {near} {{\"text\":\"The skulls rattle... and the levers snap back. Wrong ones.\",\"color\":\"red\"}}",
        "playsound minecraft:entity.skeleton.ambient master @a ~ ~ ~ 1 0.6",
        f"function {NS}:reset_cry",
    ]
    f["reset_cry"] = [f"setblock ~{-7 + 2 * i} ~-1 ~ lever[face=floor,facing=south,powered=false]" for i in range(4)]
    # keypad codes
    f["code"] = [
        f"scoreboard players operation #code {NS}_c = @s {NS}_code",
        f"scoreboard players set @s {NS}_code 0",
        f"execute if score @s {NS}_cp matches 4 if score #code {NS}_c matches {STAR_COUNT} run return run function {NS}:give_key",
        f"execute if score @s {NS}_cp matches 7 if score #code {NS}_c matches {VAULT_CODE} run return run function {NS}:finish",
        f"execute if score @s {NS}_cp matches 4 run return run function {NS}:wrong_code",
        f"execute if score @s {NS}_cp matches 7 run return run function {NS}:wrong_code",
        f"tellraw @s {{\"text\":\"There's no keypad in this room.\",\"color\":\"gray\"}}",
    ]
    f["wrong_code"] = [
        'tellraw @s {"text":"Beep! Wrong code.","color":"red"}',
        "playsound minecraft:block.note_block.bass master @s ~ ~ ~ 1 0.5",
    ]
    f["hud"] = fmt_time_fn() + [f"function {NS}:hud_show with storage {NS}:tmp"]
    f["hud_show"] = [
        f'$title @s actionbar [{{"text":"Time $(m):$(pad)$(s).$(t)","color":"gold"}},{{"text":"   Room ","color":"gray"}},'
        f'{{"score":{{"name":"@s","objective":"{NS}_cp"}},"color":"white"}},{{"text":"/{N_PUZZLES}","color":"white"}},'
        f'{{"text":"   Hints ","color":"gray"}},{{"score":{{"name":"@s","objective":"{NS}_hints"}},"color":"white"}}]',
    ]
    f["finish"] = [
        f"scoreboard players set @s {NS}_run 0",
        f"scoreboard players set @s {NS}_cp {N_PUZZLES + 1}",
        "playsound minecraft:block.iron_door.open master @s ~ ~ ~ 1 0.8",
        f"function {NS}:to_room with storage {NS}:state",
        *fmt_time_fn(),
        f"execute if entity @s[gamemode=creative] run return run function {NS}:finish_creative",
        f"function {NS}:finish_msg with storage {NS}:tmp",
        f"execute if score @s {NS}_best matches 1.. if score @s {NS}_time >= @s {NS}_best run tellraw @s "
        '{"text":"Not a new best this time. Keep trying!","color":"gray"}',
        f"execute unless score @s {NS}_best matches 1.. run function {NS}:new_best with storage {NS}:tmp",
        f"execute if score @s {NS}_time < @s {NS}_best run function {NS}:new_best with storage {NS}:tmp",
        f"execute unless entity @s[tag={NS}_trophy] run function {NS}:trophy",
        f"execute at @s run function {NS}:fireworks",
    ]
    f["finish_creative"] = [
        'tellraw @s {"text":"Escaped in creative mode, so it doesn\'t count for the leaderboard. Switch to adventure or survival.","color":"yellow"}',
    ]
    f["finish_msg"] = [
        'title @s title {"text":"You escaped!","color":"gold"}',
        '$title @s subtitle {"text":"$(m):$(pad)$(s).$(t)","color":"yellow"}',
        f'$tellraw @a [{{"selector":"@s","color":"aqua"}},{{"text":" escaped all {N_PUZZLES} rooms in $(m):$(pad)$(s).$(t)! (hints used: ","color":"white"}},'
        f'{{"score":{{"name":"@s","objective":"{NS}_hints"}}}},{{"text":")","color":"white"}}]',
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
        'give @s nether_star[custom_name={text:"Master Escapist",color:"gold",italic:false},'
        'lore=[{text:"Escaped all seven rooms",color:"gray",italic:false}],enchantment_glint_override=true]',
        'tellraw @s {"text":"You earned the Master Escapist trophy!","color":"gold"}',
    ]
    fw = ('{LifeTime:%d,FireworksItem:{id:"minecraft:firework_rocket",count:1,components:{"minecraft:fireworks":'
          '{flight_duration:1,explosions:[{shape:"%s",colors:[I;%d,%d],has_twinkle:1b,has_trail:1b}]}}}}')
    f["fireworks"] = [
        "summon firework_rocket ~2 ~1 ~ " + fw % (20, "large_ball", 16766720, 16711680),
        "summon firework_rocket ~2 ~1 ~2 " + fw % (25, "star", 65280, 255),
    ]
    return f


def dialog():
    return {
        "type": "minecraft:notice",
        "title": {"text": "Keypad", "color": "gold"},
        "body": {"type": "minecraft:plain_message", "contents": "Type the code (numbers only) and press Enter code."},
        "inputs": [{"type": "minecraft:text", "key": "code", "label": "Code", "max_length": 9}],
        "action": {"label": "Enter code",
                   "action": {"type": "minecraft:dynamic/run_command", "template": f"trigger {NS}_code set $(code)"}},
    }


def main():
    b = build()
    out = ROOT / "release" / f"escape-rooms-datapack-{VERSION}.zip"
    out.parent.mkdir(exist_ok=True)
    for old in out.parent.glob("escape-rooms-datapack-*.zip"):
        if old != out:
            old.unlink()
    funcs = functions(b)
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("pack.mcmeta", json.dumps({"pack": {
            "description": f"Escape Rooms v{VERSION}", "min_format": DATA_FORMAT, "max_format": 1000}}, indent=2))
        z.writestr("data/minecraft/tags/function/load.json", json.dumps({"values": [f"{NS}:load"]}))
        z.writestr("data/minecraft/tags/function/tick.json", json.dumps({"values": [f"{NS}:tick"]}))
        z.writestr(f"data/{NS}/dialog/keypad.json", json.dumps(dialog(), indent=2))
        for name, lines in funcs.items():
            z.writestr(f"data/{NS}/function/{name}.mcfunction", "\n".join(lines) + "\n")
    sol = []
    for a in b.solution:
        a = dict(a)
        for k in ("p", "at", "door"):
            if k in a:
                a[k] = [a[k][0] - LOBBY[0], a[k][1] - LOBBY[1], a[k][2] - LOBBY[2]]
        sol.append(a)
    (ROOT / "src" / "solution.json").write_text(json.dumps({"steps": sol, "rooms": N_PUZZLES, "penalty": HINT_PENALTY}, indent=1))
    print(f"wrote {out.relative_to(ROOT)}: {len(funcs)} functions, solution {len(sol)} steps")


if __name__ == "__main__":
    main()
