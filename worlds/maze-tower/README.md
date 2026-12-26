# Maze Tower

A tower of **8 maze floors** floating in the sky. Find the way through each maze to the ladder at its exit, climb up into the next floor, and escape from the top. Every floor has its own theme and is bigger and trickier than the one below.

| Floor | Theme | Maze | What makes it tricky |
|---|---|---|---|
| 1 | Hedge Garden | 9 × 9 | Nothing: a warm-up |
| 2 | Stone Dungeon | 11 × 11 | Bigger, with long dead ends |
| 3 | Desert Temple | 13 × 13 | A few loops: following one wall may no longer get you out |
| 4 | Frozen Halls | 15 × 15 | Slippery packed-ice floor |
| 5 | Lush Caves | 17 × 17 | More loops, dimmer light |
| 6 | Nether Fortress | 19 × 19 | Patches of soul sand slow you down |
| 7 | Deep Dark | 21 × 21 | Very dark: hard to see where you've been |
| 8 | The End | 23 × 23 | The biggest maze, open to the sky |

The shortest way through grows from about 50 to about 150 maze cells per floor, and there are plenty of dead ends to get lost in.

**Features:**
- **Checkpoints:** the start of each floor. Your floor is saved, so you can leave and come back.
- **Timer:** shown above your hotbar with your floor (for example 3/8). It starts when you walk into the maze.
- **Best times leaderboard:** shown on the right of the screen, fastest first.
- **Finish rewards:** fireworks, a title with your time, and a **Maze Master** trophy the first time you finish.
- **Two hotbar items:** **Back to this floor's start** and **Restart the tower**.
- **Friends:** works for several players at once, on a LAN world or a server. Everyone has their own timer, floor and leaderboard time.

## Compatibility

| | |
|---|---|
| **Type** | Map: a ready-made world, plus a datapack to add the tower to any world |
| **Minecraft version** | Java Edition, any 26.x |
| **Mod loader** | None needed |
| **Version** | 1.0.0 |
| **Players** | 1 or more (singleplayer, LAN or server) |

## Dependencies

_None._

## Installation

There are two ways to get it. Use **one**.

### Option A: Ready-made world (recommended)

1. Download `maze-tower-world-1.0.0.zip`: on this repository's GitHub page, click **Releases** (right-hand side) and open **maze-tower-world-v1.0.0**. (The same file is also in this folder at `release/maze-tower-world-1.0.0.zip`.)
2. **Unzip it.** You get a folder called **Maze Tower**.
3. Move that folder into your Minecraft `saves` folder:
   - **Windows:** press **Win + R**, type `%APPDATA%\.minecraft\saves`, press Enter.
   - **macOS:** in Finder, **Go → Go to Folder…**, type `~/Library/Application Support/minecraft/saves`.
   - **Linux:** `~/.minecraft/saves`
4. Start Minecraft (any **26.x**), click **Singleplayer**, and open **Maze Tower**.

The world is already set up:
- adventure mode, so the walls can't be broken
- always daytime and clear weather
- no mobs
- no fall damage
- you keep your items when you die

### Option B: Datapack (add the tower to any world)

1. **Make a backup** of the world first. The tower replaces whatever is in the sky where it's built.
2. With the world closed, copy `release/maze-tower-datapack-1.0.0.zip` (don't unzip it) into that world's `datapacks` folder:
   `<saves folder>/<your world>/datapacks/`
   (Saves folder: `%APPDATA%\.minecraft\saves` on Windows, `~/Library/Application Support/minecraft/saves` on macOS, `~/.minecraft/saves` on Linux.)
3. Open the world. Cheats must be on (the world was created with **Allow Commands**, or you used **Esc → Open to LAN → Allow Commands: ON**).
4. Stand where you want the tower and type:
   ```
   /function mz:build
   ```
   The tower is built **at height 150 to 190, above you**, in an area of about 70 × 85 blocks: the lobby where you stand, the tower to the north. It takes a few seconds; chat says when it's ready and you're put in the lobby.
5. Switch to adventure mode with `/gamemode adventure`, so you can't break through the walls.

Build the tower only once per world. Running `/function mz:build` again builds a new one at your new position, but the old one stays where it was.

## Usage

**Starting:**
1. You start in the **lobby**, a small platform with a gold centre. The tower floats above you to the north. Two items are in your hotbar: **Back to this floor's start** (slot 8, a compass) and **Restart the tower** (slot 9, a clock).
2. Walk across the **bridge** to the hedge doorway. The timer starts as you go into the maze.
3. Above your hotbar you'll see your **Time** and **Floor** (for example 1/8).

**Playing:**
- Find the **ladder**: it's at the far end of a dead end, with a sign "Ladder up to floor 2". Walk into the ladder to climb it, then step off at the top.
- Each floor's start has a sign with the floor's name. Reaching a new floor saves it as your checkpoint.
- You can't climb over the walls or see over them. Light is dimmer on the higher floors.
- Lost? **Back to this floor's start** puts you back at the start of your current floor. The timer keeps running.
- Fell down a ladder hole? Just climb back up.

**Your items** (select the slot, then right-click):

| Item | What it does |
|---|---|
| **Back to this floor's start** | Teleports you to the start of your current floor |
| **Restart the tower** | Back to the lobby, with the timer reset |

If you lose the items, type `/trigger mz_restart` (back to the lobby, and you get the items again) or `/trigger mz_back`. These work without cheats.

**Finishing:**
- The finish is a **gold floor** at the end of floor 8, with a sign "FINISH".
- Step on it to stop the timer. You get a title with your time, fireworks, and a chat message to everyone.
- If it's your fastest time, it goes on the leaderboard on the right of the screen.
- Your first finish also earns the **Maze Master** trophy (a glowing nether star).
- To go again, use **Restart the tower**.

**Rules for the leaderboard:**
- Finishing in creative mode doesn't count. Play in adventure or survival.

## Special instructions

- **Multiplayer:** everyone joining the world or server gets their own timer, floor and items, and all players share one leaderboard.
- **Datapack version, in a normal world:** the timer and floors only apply to players in the tower's area. Players elsewhere in the world aren't affected.
- **Hide the leaderboard:** `/scoreboard objectives setdisplay sidebar` (needs cheats). Show it again with `/scoreboard objectives setdisplay sidebar mz_board`.
- **Same mazes every time:** the mazes are generated once, so they're the same in every copy of the world. Racing friends on the same mazes is fair; just don't peek at their route.
- **Newer Minecraft versions:** Minecraft upgrades the world the first time you open it, which can't be undone, so keep the zip if you also play an older version. If it asks whether to join the world now, choose **Yes**. Tested: the released world was opened, and the whole map played by the test bot, on 26.1, 26.1.1, 26.1.2, 26.2, 26.3, 26.4 and 26.4.1.

## How it was tested

The tower and datapack were tested in a real 26.1 game by a bot that climbed the whole tower using only the movement keys (forward and jump) and turning to face where it was going, following the shortest way through each maze.
- **Every floor:** the bot walked through all 8 mazes, climbed all 7 ladders and stepped off onto each next floor, in 10:11 of game time. Each new floor became its checkpoint.
- **Back item:** right after the first ladder it teleported the bot to the start of floor 2.
- **Finish:** the gold floor on floor 8 stopped the timer, put the time on the leaderboard and gave the trophy.
- **Restart item:** back to the lobby's centre, with the timer reset.
- **The ready-made world zip:** opened again as a fresh world. It starts in the lobby in adventure mode with the items and an empty leaderboard, and walking over the bridge into the maze starts the timer on floor 1.

Two players at once weren't tested in-game here (only one game client can run), but every score is kept per player, the same way as in the Parkour map, which was.

## Building from source

```bash
cd worlds/maze-tower
python3 src/generate.py          # writes release/maze-tower-datapack-1.0.0.zip and src/route.json
cd test
./gradlew runClientGameTest      # the bot climbs the whole tower in a real 26.1 game (needs a display; on Linux: xvfb-run -a ./gradlew ...)
./gradlew runClientGameTest -Pmakeworld=../release/maze-tower-world-1.0.0.zip     # build the ready-made world
./gradlew runClientGameTest -Pverifyworld=../release/maze-tower-world-1.0.0.zip   # open it like a player would
```

The floors, their themes and sizes are listed at the top of `src/generate.py`. The test project needs JDK 25.

## Changelog

- **1.0.0**: First release.
