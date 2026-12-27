# Parkour Through the Worlds

A huge sky-high parkour course through **24 themed worlds**, from the Plains to The End. It starts with easy hops onto wide platforms, but gets harder quickly: medium by the fourth world, hard by the halfway point, and expert jumps for the last third or so.

| Worlds | Difficulty | Jumps you'll meet |
|---|---|---|
| Plains, Flower Forest, Cherry Grove | Easy | 1–2 block hops onto platforms, small step-ups, vines, first single blocks |
| Savanna, Desert, Badlands, Jungle | Medium | 3-block sprint jumps, ladders, fence posts, blue-ice runways, sideways jumps |
| Swamp, Mushroom Island, Ocean | Medium to hard | Thin rods, 4-block drops, a low ceiling over your head (head-hitter) |
| Snowy Taiga, Ice Spikes, Mountain Peaks, Lush Caves, Dripstone Caves | Hard | Rods further out, long drops at an angle, 3-up-1 jumps |
| Mineshaft, Deep Dark, Stronghold, Nether Wastes, Crimson Forest, Warped Forest, Basalt Deltas, Bastion, The End | Expert | Long jumps down onto posts, 3-block rod jumps, rods one block up, jumps around walls (neo) |

About **500 jumps and 28 checkpoints**. Expect a few hours, more if expert jumps are new to you. Your checkpoint is saved, so you can leave and come back.

**Scenery:** every world has its own floating islands beside and below the course (trees, flower fields, cherry groves, cacti, mesas, giant mushrooms, ice spikes, glow berries and stalactites hanging under cave islands, fungus forests and bastion ruins in the Nether, chorus plants in The End), and each new world starts at a gateway arch.

**Features:**
- **Checkpoints:** a pad every 12 jumps or so. Fall and you're put back on your last checkpoint, not the start.
- **Timer and fall counter:** shown above your hotbar while you run. The timer starts when you leave the start platform.
- **Best times leaderboard:** shown on the right of the screen, with everyone's best time, fastest first.
- **Finish rewards:** fireworks, a "Finished!" title, and a **Parkour Champion** trophy the first time you finish.
- **Two hotbar items:** **Back to checkpoint** and **Restart course**.
- **Friends:** works for several players at once, on a LAN world or a server. Everyone has their own timer and checkpoint.
- **Never hungry:** on the course you don't lose food, so you can always sprint.

## Compatibility

| | |
|---|---|
| **Type** | Map: a ready-made world, plus a datapack to add the course to any world |
| **Minecraft version** | Java Edition, any 26.x |
| **Mod loader** | None needed |
| **Version** | 3.0.0 |
| **Players** | 1 or more (singleplayer, LAN or server) |

## Dependencies

_None._

## Installation

There are two ways to get it. Use **one**.

### Option A: Ready-made world (recommended)

1. Download `parkour-through-the-worlds-world-3.0.0.zip`: on this repository's GitHub page, click **Releases** (right-hand side) and open **parkour-through-the-worlds-world-v3.0.0**. (The same file is also in this folder at `release/parkour-through-the-worlds-world-3.0.0.zip`.)
2. **Unzip it.** You get a folder called **Parkour Through the Worlds**.
3. Move that folder into your Minecraft `saves` folder:
   - **Windows:** press **Win + R**, type `%APPDATA%\.minecraft\saves`, press Enter.
   - **macOS:** in Finder, **Go → Go to Folder…**, type `~/Library/Application Support/minecraft/saves`.
   - **Linux:** `~/.minecraft/saves`
4. Start Minecraft (any **26.x**), click **Singleplayer**, and open **Parkour Through the Worlds**.

The world is already set up for parkour:
- adventure mode, so blocks can't be broken
- always daytime and clear weather
- no mobs
- no fall damage
- you keep your items when you die

### Option B: Datapack (add the course to any world)

1. **Make a backup** of the world first. The course replaces whatever is in the sky where it's built.
2. With the world closed, copy `release/parkour-through-the-worlds-datapack-3.0.0.zip` (don't unzip it) into that world's `datapacks` folder:
   `<saves folder>/<your world>/datapacks/`
   (Saves folder: `%APPDATA%\.minecraft\saves` on Windows, `~/Library/Application Support/minecraft/saves` on macOS, `~/.minecraft/saves` on Linux.)
3. Open the world. Cheats must be on (the world was created with **Allow Commands**, or you used **Esc → Open to LAN → Allow Commands: ON**).
4. Stand where you want the course and type:
   ```
   /function ptw:build
   ```
   The course is built **around height 200 (from about 155 to 236), above you**. It covers an area of about 200 × 490 blocks, to the east and a long way south. It's built one section at a time, which takes a minute or so; chat says when it's ready and you're teleported to the start.
5. Optional: switch to adventure mode with `/gamemode adventure`, so you can't break the course by accident.

Build the course only once per world. Running `/function ptw:build` again rebuilds it at your new position, but the old one stays where it was.

## Usage

**Starting a run:**
1. You start on a grey platform with a gold edge. Two items are in your hotbar: **Back to checkpoint** (slot 8, a compass) and **Restart course** (slot 9, a clock).
2. Run east (the way you're facing) and jump onto the first block. The timer starts as soon as you leave the platform.
3. Above your hotbar you'll see your **Time**, **Falls** and **Checkpoint** (for example 3/28).

**Playing:**
- **Checkpoints** are the larger square pads with lantern posts at the corners and an emerald block in the middle. Step on one to save your progress. Where a new world starts, the checkpoint has a gateway arch and its sign names the world.
- **Fall** off the course and you're teleported back to your last checkpoint. The fall counter goes up, and the timer keeps running.
- **Climb** ladders and vines by walking into them.
- **Sprint** (double-tap **W**, or hold **Ctrl**) for anything longer than 2 blocks.
- **Runways** (long straight strips) come before the hardest jumps. Use the whole length to get up to full speed, and jump from the very end.

**The expert jumps**, and how to make them:

| Jump | What it looks like | How |
|---|---|---|
| Head-hitter | A block two above your head where you jump | Sprint and jump; you bump your head and drop quickly, so it only works for short gaps |
| 3-up-1 | A block 3 away and 1 higher, after a runway | Full sprint down the runway, jump from the last block |
| Post / rod | A fence post, wall or thin rod to land on | Aim for the middle; tap **S** (back) just before you land if you're going to overshoot |
| Neo | A wall straight ahead, the landing right behind it | Jump towards the open end of the wall and curve round it in the air |
| Rod one up | A thin rod 2 away and 1 higher | Sprint, jump from the edge, and land in the middle of the rod; the hardest jumps in the course, with the 2-block neo |

**Your items** (select the slot, then right-click):

| Item | What it does |
|---|---|
| **Back to checkpoint** | Teleports you to your last checkpoint (handy if you're stuck) |
| **Restart course** | Back to the start, with the timer and falls reset |

If you lose the items, use **Restart course** in chat instead: type `/trigger ptw_restart`, or `/trigger ptw_back` for back to checkpoint. These work without cheats, and restarting gives you the items again.

**Finishing:**
- The finish is a large **gold platform** with a diamond block in the middle and a gateway, at the end of The End.
- Step on it to stop the timer. You get a title with your time, fireworks, and a chat message to everyone.
- If it's your fastest time, it goes on the **Best times** list on the right of the screen.
- Your first finish also earns the **Parkour Champion** trophy (a glowing nether star).
- To go again, use **Restart course**.

**Rules for the leaderboard:**
- Finishing in creative mode doesn't count. Play in adventure or survival.

## Special instructions

- **Multiplayer:** everyone joining the world or server gets their own timer, checkpoint and items, and all players share one leaderboard.
- **Datapack version, in a normal world:** the timer, checkpoints and falls only apply to players inside the course area. Players elsewhere in the world aren't affected.
- **Hide the leaderboard:** `/scoreboard objectives setdisplay sidebar` (needs cheats). Show it again with `/scoreboard objectives setdisplay sidebar ptw_board`.
- **Newer Minecraft versions:** Minecraft upgrades the world the first time you open it, which can't be undone, so keep the zip if you also play an older version. If it asks whether to join the world now, choose **Yes**. Tested: the released world was opened, and the whole map played by the test bot, on 26.1, 26.1.1, 26.1.2, 26.2, 26.3, 26.4 and 26.4.1.

## How it was tested

The course and datapack were tested in a real 26.1 game by a bot that played the whole course using only movement keys: forward, sprint, back and jump, plus turning to face the next block.
- **Every jump:** the bot made all 502 jumps in one run, in 10:33.6 of game time. 468 went first time; 34 needed more goes (it's put back a few steps and tries again, as you would after a fall): 1-block neo jumps and 3-up-1 jumps.
- **Every jump type, on its own:** before that, a test course tried each jump type three ways (from a platform, straight after another jump, and off a runway) to find out which approach each one needs.
- **Jumps it couldn't prove were left out:** flat 4-block gaps, flat 3-block jumps onto fence posts, 3-block neo jumps and 3-block diagonal jumps one block up were too close to the limit for the bot to make reliably, so they aren't in the course. Every jump in the course has been made in-game.
- **Features checked in the same run:** the hotbar items, all 28 checkpoints, falling back to a checkpoint, the timer, the finish (title, best time, leaderboard, trophy) and the Restart item.
- **Scenery:** screenshots of each world's gateway, to check the islands and arches; the course is checked when it's generated so no scenery is in the way of a jump or above a landing.
- **The ready-made world zip:** opened again as a fresh world. It starts at the course in adventure mode with the items, the whole course is built, and leaving the start platform starts the timer.

A human player isn't as precise as the bot, so expect falls in the later worlds; that's what the checkpoints are for.

## Building from source

Needs Python 3:

```bash
cd worlds/parkour-through-the-worlds
python3 src/generate.py
```

This rebuilds `release/parkour-through-the-worlds-datapack-3.0.0.zip` and `src/path.json`, the course path the bot follows. The course is generated from a fixed seed, so it comes out the same every time. What's where in `src/generate.py`:
- `JUMPS`: the jump catalogue. Each jump type has a difficulty from 0 to 1, a gap, height change, sideways step and landing.
- `DIFFICULTY`: the difficulty curve. Each jump is picked from the catalogue near the curve's value at that point.
- `ZONES`: the 24 worlds' blocks. `SCENES`: their scenery.
- `TOTAL_JUMPS`, `CP_EVERY`, `ROW`: the course's length, checkpoint spacing and layout.

**In-game tests** (needs Java 25; the first run downloads Minecraft):

```bash
cd worlds/parkour-through-the-worlds/test
./gradlew runClientGameTest                                                              # bot plays the course
./gradlew runClientGameTest -Plab              # bot tries every jump type (run `python3 ../src/generate.py --lab` first)
./gradlew runClientGameTest -Pshots            # screenshots of each world's gateway and scenery
./gradlew runClientGameTest -Pmakeworld=../release/parkour-through-the-worlds-world-3.0.0.zip    # rebuild the world zip
./gradlew runClientGameTest -Pverifyworld=../release/parkour-through-the-worlds-world-3.0.0.zip  # open it and check it
```

On Linux without a screen, put `xvfb-run -a` in front.

## Changelog

- **3.0.0**: Half the size, and harder sooner.
  - **About 500 jumps** (was nearly 1,000) with 28 checkpoints, still through all 24 worlds.
  - **Difficulty rises much faster:** medium by the fourth world and hard by the middle.
  - Checkpoints are closer together: every 12 jumps or so (was 16).
- **2.0.0**: A whole new, much bigger course.
  - **24 worlds and nearly 1,000 jumps** (was 8 and about 100), with 43 checkpoints.
  - **Difficulty rises slowly and steadily:** every jump comes from a rated catalogue, following a smooth curve from easy platform hops to expert jumps (3-up-1, neo jumps round walls, long post and rod jumps, rods one block up).
  - **Scenery:** themed floating islands beside and below the course, a gateway arch at each new world, and lantern posts at every checkpoint.
  - **No hunger on the course,** so you can always sprint.
  - The datapack builds the course one section at a time.
- **1.0.0**: First release. Eight zones, about 100 jumps, checkpoints, timer, fall counter, leaderboard, finish rewards, ready-made world and datapack.
