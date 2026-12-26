# San Francisco: Golden Gate to the Wharf

A real-size Minecraft world of **San Francisco's north shore**: the Golden Gate Bridge and its north end, Fort Point, Baker Beach, the Presidio, Crissy Field, the Palace of Fine Arts, the Marina, Fort Mason, Ghirardelli Square, Lombard Street, Fisherman's Wharf, Pier 39, Coit Tower and Alcatraz. It's built from OpenStreetMap data with [Arnis](https://github.com/louis-e/arnis), plus a datapack for teleport stations, a map menu and tour signs.

**Features:**
- **16 teleport stations**, each with one button that opens a **map menu** of every station. Click one and you're there.
- **Tour signs:** 23 signs with names and short facts, e.g. *Golden Gate Bridge / Opened 1937 / 2.7 km long* and *Alcatraz / Federal prison / 1934-1963*.
- **Extra street and shop signs**, from Arnis's `--signage full` option.
- **Walk-in buildings** in the ready-made download: open doorways, and ladders up through buildings with several floors.
- **Normal Minecraft height** (`--vanilla-height`).

## Compatibility

| | |
|---|---|
| **Type** | World (ready-made download, or generated on your computer) + datapack |
| **Minecraft version** | Java Edition, any 26.x |
| **Generator** | Arnis 3.4.0 or newer |
| **Datapack version** | 1.0.2 |
| **Mode** | Creative (sightseeing) |

## Dependencies

- None for the ready-made download.
- To build it yourself: [Arnis](https://github.com/louis-e/arnis/releases). Download it **only** from its GitHub Releases page or arnismc.com; Arnis warns that copies elsewhere may be malicious. You also need an internet connection while generating (Arnis downloads the map data).

## What to expect

- **Area:** about 7.9 km × 5.8 km, much of it the bay and the Golden Gate strait.
- **Real size:** 1 block = 1 metre. Streets, building shapes and heights, parks, water and terrain are in the right places.
- **Buildings are simple blocks**, empty inside. There are no detailed fronts or logos.
- **Walk-in buildings** (ready-made download only): nearly every building has an open doorway at street level, and those with several floors have a ladder up through them. A world you generate yourself with the Arnis program has closed buildings instead, since this comes from a small change to Arnis that only the automatic build includes.
- **Hills:** the city's hills are there, squeezed into Minecraft's normal height range.
- **The bay is real water.** Alcatraz is an island: use its station, or fly or take a boat.
- **Size:** medium as Arnis worlds go: generating it takes a while.

## Installation

### Easiest: download the ready-made world

A ready-to-play copy is built automatically on GitHub. It's already converted for 26.1, named **San Francisco**, and has the datapack installed with the stations built, so you can skip Steps 1–4 below.

1. On this repository's GitHub page, click **Releases** (right-hand side), open **sf-golden-gate-world-v1.0.2** and download `sf-golden-gate-world-1.0.2.zip` (a few hundred MB). If the download is split into `.zip.part00`, `.zip.part01`… files, download them all and join them first: on Windows run `copy /b sf-golden-gate-world-1.0.2.zip.part00 + sf-golden-gate-world-1.0.2.zip.part01 sf-golden-gate-world-1.0.2.zip` in Command Prompt (add more parts with `+`); on macOS or Linux run `cat sf-golden-gate-world-1.0.2.zip.part* > sf-golden-gate-world-1.0.2.zip`.
2. Close Minecraft and unzip it into your saves folder (see the paths in Step 2 below), so you get `saves/San Francisco/level.dat`.
3. Open Minecraft (any **26.x**), click **Singleplayer**, and open **San Francisco**.

Map data © OpenStreetMap contributors, available under the Open Database License (ODbL).

To build it yourself instead, follow the steps below.

### Step 1: Download Arnis

Get the latest release for your system from https://github.com/louis-e/arnis/releases and unzip it.

- **Windows:** if SmartScreen warns, click **More info → Run anyway**. If it doesn't start, install the Microsoft WebView2 runtime ("Evergreen Bootstrapper").
- **macOS:** the app isn't notarized. Open it once, then go to **System Settings → Privacy & Security → Open Anyway**.
- **Linux:** install `webkit2gtk-4.1` with your package manager, or use the AppImage.

### Step 2: Generate the world

**Close Minecraft first.** Open a terminal (Windows: **Command Prompt**) in the folder where you unzipped Arnis and run this command. **Don't change the numbers**, or the stations and signs end up in the wrong place.

Replace `arnis` with the name of the program you downloaded (on Windows it's something like `arnis-windows.exe`). Replace `SAVES_FOLDER` with your saves folder:
- **Windows:** `%APPDATA%\.minecraft\saves`
- **macOS:** `~/Library/Application Support/minecraft/saves`
- **Linux:** `~/.minecraft/saves`

```text
arnis --bbox="37.786,-122.488,37.838,-122.398" --projection web_mercator --vanilla-height --signage full --spawn-lat 37.8075 --spawn-lng -122.475 --output-dir="SAVES_FOLDER"
```

For example, on Windows:
`arnis-windows.exe --bbox="37.786,-122.488,37.838,-122.398" ... --output-dir="%APPDATA%\.minecraft\saves"`

When it's done, there's a new world folder called **Arnis World 1** (or 2, 3…) in your saves folder.

### Step 3: Name it and convert it (one time)

Arnis saves worlds in an older Minecraft format. Converting it once, before playing, avoids heavy lag and freezes.

1. Open Minecraft (any **26.x**) and click **Singleplayer**.
2. Click the new **Arnis World** once to select it (don't open it), then click **Edit**.
3. Change **World Name** to **San Francisco**.
4. Click **Optimize World**, leave **Erase Cached Data** unticked, and click **Create Backup and Optimize**. Wait for it to finish.

### Step 4: Add the datapack

1. Close Minecraft.
2. Copy `release/sf-golden-gate-datapack-1.0.2.zip` (don't unzip it) into the world's `datapacks` folder: `<saves folder>/Arnis World N/datapacks/`

### Step 5: Play

Open **San Francisco** from **Singleplayer**. A few seconds after it loads, chat says **"San Francisco: stations and tour signs are ready."** You start next to the first station.

## Usage

**Travel around:**
1. Walk up to a station: a small stone wall with two glowing lanterns and a sign saying **Station**.
2. Press the **button** on the wall (right-click it). A **map menu** pops up with every station.
3. Click where you want to go. You arrive in front of that station. Click **Close** or press **Esc** to cancel.

You can also open the menu anywhere with `/function sfgg:menu`, or go straight to a station with `/function sfgg:go/<station>`.

| Station | Name for commands |
|---|---|
| Golden Gate Bridge | `bridge_south` |
| Vista Point (north end) | `vista_north` |
| Fort Point | `fort_point` |
| Baker Beach | `baker_beach` |
| Presidio Main Post | `presidio` |
| Crissy Field | `crissy_field` |
| Palace of Fine Arts | `palace` |
| Marina Green | `marina_green` |
| Fort Mason | `fort_mason` |
| Ghirardelli Square | `ghirardelli` |
| Lombard Street | `lombard` |
| Fisherman's Wharf | `wharf` |
| Pier 39 | `pier_39` |
| Coit Tower | `coit_tower` |
| Exploratorium | `exploratorium` |
| Alcatraz Island | `alcatraz` |

**Sightseeing:**
- **Tour signs** stand at landmarks: a sign on a stone post with a name and a short fact. Their text glows at night.
- **Fly** by double-tapping **Space**. You're in creative mode.

**Move a station:** if one is in an awkward spot, stand where you want it and type `/function sfgg:move/<station>`. It's rebuilt at your feet and becomes that station's teleport point.

**Turn it off:** delete the datapack zip from the world's `datapacks` folder. The stations and signs already built stay; you can break them in creative.

## If it runs slowly

- **Did you do Step 3 (Optimize World)?** It's the most important step (the ready-made world is already converted).
- **Give Minecraft more memory.** In the launcher, go to **Installations**, then **… → Edit → More options**. In **JVM arguments**, change `-Xmx2G` to `-Xmx6G` (with 16 GB of RAM).
- **Lower the view distance:** **Options → Video Settings**, Render Distance **8**, Simulation Distance **5**.
- **Teleport rather than fly far and fast.**

## Special instructions

- **Station and sign positions** come from OpenStreetMap coordinates. Each one looks for open ground nearby, avoiding roofs, but some may land a little off; use the move command above.
- **The Golden Gate Bridge** is shaped from the map data (deck and approaches); its towers and cables are simplified.
- **Newer Minecraft versions:** Minecraft upgrades the world the first time you open it, which can't be undone, so keep the zip if you also play an older version. If it asks whether to join the world now, choose **Yes**. Tested: the datapack was tested on 26.1, 26.2, 26.3, 26.4 and 26.4.1 servers, and every station was visited in a real game on 26.4.1.

## How it works

With `--projection web_mercator`, Arnis centres the world on the area using a Web Mercator map frame. `src/generate.py` uses the same formulas as Arnis (`src/projection/web_mercator.rs`) to work out which block each station and sign lands on, and bakes those into the datapack.

When the world first loads, the datapack:
1. temporarily loads those chunks;
2. finds solid ground near each spot;
3. builds the stations and signs;
4. releases the chunks.

The map menu is a Minecraft dialog. Its buttons run `/trigger sfgg_go`, which every player may use, so there's no "Confirm Command Execution" screen.

The ready-made world is built by this repository's GitHub Actions workflow (`.github/workflows/build-sf-golden-gate.yml`): it runs Arnis with `src/arnis-args.txt`, adds the datapack, and opens the world once in a real 26.1 server, which converts it and builds the stations.

## Testing

The datapack was tested on a real Minecraft 26.1 server, added to a world as a `.zip` (together with this repository's other new world datapacks):
- it loaded without errors, and every station and tour sign was built on first load, after which the temporary chunk loading was released
- each station's teleport point was saved

The station buttons, map menu and teleport use the same code as the Disneyland world, which was tested in a real 26.1 game. The ready-made world is checked by its automatic build, which only publishes it once the stations are built in a real 26.1 server.

The ready-made world was also opened in a real 26.1 game, and the player was teleported to seven stations (Golden Gate Bridge, Vista Point, Palace of Fine Arts, Lombard Street, Pier 39, Coit Tower, Alcatraz): each was built at street level or on open ground, with its button and sign. Version 1.0.2 was checked again in-game at Alcatraz, Lombard Street, Coit Tower and Pier 39: no tour sign stands in front of a station. On a test server, every one of the 16 stations was built with no tour sign within 8 blocks.

## Building from source

```bash
cd sf-golden-gate
python3 src/generate.py
```

This rebuilds the datapack zip in `release/`, rewrites `src/arnis-args.txt` and prints the Arnis command and station coordinates. Stations and signs are listed at the top of the script.

## Changelog

- **1.0.2**: The Alcatraz tour sign still ended up in front of the station: the spot it was moved to is in the water, so it was built on the nearest land, by the station. Tour signs are now never built within 8 blocks of a station.
- **1.0.1**: Eight tour signs stood right where you arrive at a station (for example at Alcatraz); they're now a few blocks to the side.
- **1.0.0**: First release.
