# Escape Rooms

**Seven locked rooms** floating in the sky, one after another. Each room's iron door is locked: solve the room's puzzle to find its key, use the key at the door, and move on. Escape from the last room, the Vault, as fast as you can.

| Room | Puzzle |
|---|---|
| 1. The Library | Something on the bookshelves isn't a book |
| 2. The Laboratory | Five numbered levers and a lab rule to work out |
| 3. The Gallery | Turn the arrows in four item frames to match their signs |
| 4. The Observatory | Count the stars on the ceiling and type the answer into a keypad |
| 5. The Workshop | Repair a broken redstone wire to light a lamp |
| 6. The Crypt | A riddle about skulls, and a row of levers |
| 7. The Vault | A six-digit code: the numbers engraved on your keys |

Everything uses plain Minecraft parts: buttons, levers, item frames, redstone, signs and a book. No mods.

**Features:**
- **Hints:** a **Hint** item gives up to three hints per room, each more helpful than the last. Each hint adds **30 seconds** to your time.
- **Timer:** shown above your hotbar with your room (for example 3/7) and hints used. It starts when you walk into room 1.
- **Best times leaderboard:** shown on the right of the screen, fastest first (hint penalties included).
- **Finish rewards:** fireworks, a title with your time, and a **Master Escapist** trophy the first time you escape.
- **Friends:** works for several players at once, on a LAN world or a server. Everyone has their own timer, room and keys. When someone solves a puzzle, it resets after a moment, so everyone has to solve each room themselves (or you can team up).

## Compatibility

| | |
|---|---|
| **Type** | Map: a ready-made world, plus a datapack to add the rooms to any world |
| **Minecraft version** | Java Edition, any 26.x |
| **Mod loader** | None needed |
| **Version** | 1.0.0 |
| **Players** | 1 or more (singleplayer, LAN or server) |

## Dependencies

_None._

## Installation

There are two ways to get it. Use **one**.

### Option A: Ready-made world (recommended)

1. Download `escape-rooms-world-1.0.0.zip`: on this repository's GitHub page, click **Releases** (right-hand side) and open **escape-rooms-world-v1.0.0**. (The same file is also in this folder at `release/escape-rooms-world-1.0.0.zip`.)
2. **Unzip it.** You get a folder called **Escape Rooms**.
3. Move that folder into your Minecraft `saves` folder:
   - **Windows:** press **Win + R**, type `%APPDATA%\.minecraft\saves`, press Enter.
   - **macOS:** in Finder, **Go → Go to Folder…**, type `~/Library/Application Support/minecraft/saves`.
   - **Linux:** `~/.minecraft/saves`
4. Start Minecraft (any **26.x**), click **Singleplayer**, and open **Escape Rooms**.

The world is already set up:
- adventure mode, so you can't break your way out
- always daytime and clear weather
- no mobs
- you keep your items when you die

### Option B: Datapack (add the rooms to any world)

1. **Make a backup** of the world first. The rooms replace whatever is in the sky where they're built.
2. With the world closed, copy `release/escape-rooms-datapack-1.0.0.zip` (don't unzip it) into that world's `datapacks` folder:
   `<saves folder>/<your world>/datapacks/`
   (Saves folder: `%APPDATA%\.minecraft\saves` on Windows, `~/Library/Application Support/minecraft/saves` on macOS, `~/.minecraft/saves` on Linux.)
3. Open the world. Cheats must be on (the world was created with **Allow Commands**, or you used **Esc → Open to LAN → Allow Commands: ON**).
4. Stand where you want the rooms and type:
   ```
   /function esc:build
   ```
   The rooms are built **at height 150, above you**, in a row about 95 blocks long going east. It takes a few seconds; chat says when they're ready and you're put in the lobby.
5. **Switch to adventure mode** with `/gamemode adventure`. In creative or survival you could break the walls, and the puzzles need adventure mode's rules (for example, the redstone dust only sticks where it should).

Build the rooms only once per world. Running `/function esc:build` again builds new rooms at your new position, but the old ones stay where they were.

## Usage

**Starting:**
1. You start in the **lobby**. Two items are in your hotbar: **Hint** (slot 8, a book) and **Restart from the lobby** (slot 9, a clock).
2. Walk east through the doorway into **room 1**. The timer starts.
3. Above your hotbar you'll see your **Time**, **Room** (for example 1/7) and **Hints**.

**Playing:**
- **Look around:** read the signs and books, and try the buttons, levers and item frames (right-click them).
- **TEST buttons:** in some rooms you set things up, then press the button marked **TEST**. Wrong answers reset the room, so you can try again.
- **Keypads:** press the keypad button, type the number, and click **Enter code**.
- **Keys:** solving a room gives you its key. A number is engraved on each one (it's in chat and on the key's label). **Remember the numbers**: the Vault needs them.
- **Doors:** hold the key, stand by the iron door on the east wall and right-click. You go through into the next room.

**Your items** (select the slot, then right-click):

| Item | What it does |
|---|---|
| **Hint (+30 s)** | Shows the next hint for the room you're in (up to three per room). Adds 30 seconds to your time |
| **Restart from the lobby** | Back to the lobby, with the timer, hints and keys reset |

If you lose the items, type `/trigger esc_restart` (works without cheats); restarting gives them back.

**Finishing:**
- Type the right code into the Vault's keypad to escape into the **Treasure Room**.
- The timer stops. You get a title with your time, fireworks, and a chat message to everyone with your time and number of hints.
- If it's your fastest time, it goes on the leaderboard on the right of the screen.
- Your first escape also earns the **Master Escapist** trophy (a glowing nether star).
- To play again, use **Restart from the lobby**. The puzzles stay the same.

**Rules for the leaderboard:**
- Escaping in creative mode doesn't count. Play in adventure mode.

## Special instructions

- **Spoilers:** the answers are in the hints, and in `src/generate.py`. Don't look if you want to solve them yourself!
- **Multiplayer:** players share the rooms. If two people use the same levers or item frames at the same time they'll get in each other's way, so take turns or work together. Keys, keypad codes, hints and times are per player.
- **Datapack version, in a normal world:** the timer and rooms only apply to players inside the rooms' area. Players elsewhere in the world aren't affected.
- **Hide the leaderboard:** `/scoreboard objectives setdisplay sidebar` (needs cheats). Show it again with `/scoreboard objectives setdisplay sidebar esc_board`.
- **Newer Minecraft versions:** Minecraft upgrades the world the first time you open it, which can't be undone, so keep the zip if you also play an older version. If it asks whether to join the world now, choose **Yes**. Tested: the released world was opened, and the whole map played by the test bot, on 26.1, 26.1.1, 26.1.2, 26.2, 26.3, 26.4 and 26.4.1.

## How it was tested

The rooms and datapack were tested in a real 26.1 game by a bot that solved every room the way a player would: walking, looking at things and right-clicking them, and typing codes into the keypad.
- **Every puzzle:** the bot pressed the hidden button in the Library, set the lab levers, turned the four arrows in the Gallery, entered the star count, placed the three redstone dusts and flipped the lever in the Workshop, set the Crypt's levers, and entered the Vault code. Each one gave the right key, and every key opened its door. It escaped in 1:14.8, including one 30-second hint.
- **Wrong answers:** a wrong Vault code says "Beep! Wrong code." and nothing opens.
- **Keypad:** pressing a keypad button opens the keypad screen.
- **Hint item:** gives the room's first hint and adds 30 seconds.
- **Finish:** the timer stops, the best time goes on the leaderboard and the trophy is given.
- **Restart item:** back to the lobby's centre, with the timer reset.
- **Screenshots** checked that the arrows point up, right, down and left, and that the stars and skulls can be seen.
- **The ready-made world zip:** opened again as a fresh world. It starts in the lobby in adventure mode with the items and an empty leaderboard, and walking into room 1 starts the timer.

Two players at once weren't tested in-game here (only one game client can run), but every score, key and hint is kept per player, the same way as in the Parkour map, which was.

## Building from source

```bash
cd worlds/escape-rooms
python3 src/generate.py          # writes release/escape-rooms-datapack-1.0.0.zip and src/solution.json
cd test
./gradlew runClientGameTest      # the bot solves every room in a real 26.1 game (needs a display; on Linux: xvfb-run -a ./gradlew ...)
./gradlew runClientGameTest -Pmakeworld=../release/escape-rooms-world-1.0.0.zip     # build the ready-made world
./gradlew runClientGameTest -Pverifyworld=../release/escape-rooms-world-1.0.0.zip   # open it like a player would
```

The rooms, puzzles, hints and key numbers are all in `src/generate.py`. The test project needs JDK 25.

## Changelog

- **1.0.0**: First release.
