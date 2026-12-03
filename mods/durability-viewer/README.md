# Durability Viewer

Shows how much wear is left on your tools, weapons and armour as a **percentage right on the item**, wherever you see it: the hotbar, your inventory, chests and every other screen. No hovering, no tooltips, no F3+H.

- **On every used item:** a small percentage in the corner of the slot, just above the durability bar, coloured like the bar (green when nearly new, through yellow, to red when it's about to break).
- **Your armour next to the hotbar:** the four pieces you're wearing are shown in a row to the right of the hotbar, each with its percentage, so you can check your armour in the middle of a fight without opening your inventory.

## Compatibility

| | |
|---|---|
| **Type** | Mod |
| **Minecraft version** | Java Edition 26.1.x, 26.2, 26.3 (one jar per version) |
| **Mod loader** | Fabric Loader 0.19.5 or newer |
| **Java version** | 25 (bundled with the Minecraft launcher) |
| **Mod version** | 1.0.0 |
| **Side** | Client only. Install it in your own game; servers don't need it. |

## Dependencies

- [Fabric Loader](https://fabricmc.net/use/installer/), required.
- [Fabric API](https://modrinth.com/mod/fabric-api), required. Download the version that matches your Minecraft version.

## Installation

Three steps: install Fabric once, add the two mod files, then start the game with the Fabric profile. If you already installed Fabric for another mod (like Forever Flying or Shield Highlighter), skip Step 1.

### Step 1: Install Fabric (one-time)

Fabric is a free mod loader. It adds a separate **fabric-loader** profile to the Minecraft launcher, and your normal (unmodded) profile keeps working as before.

1. **Run Minecraft once without mods** for the version you want (for example 26.1), then close it. This makes sure the game and your `.minecraft` folder exist.
2. **Download the Fabric installer** from https://fabricmc.net/use/installer/
   - **Windows:** click **Download for Windows** (an `.exe`).
   - **macOS / Linux:** click **Download universal JAR** (a `.jar`). You need Java to open it; if double-clicking does nothing, install Java 25 from https://adoptium.net/ and try again, or run `java -jar fabric-installer-*.jar` in a terminal.
3. **Run the installer** and on the **Client** tab:
   - **Minecraft Version:** choose the version you play (e.g. 26.1).
   - **Loader Version:** leave it on the newest.
   - **Launcher Location:** leave the default.
   - Keep **Create profile** ticked.
   - Click **Install**, wait for "Successfully installed", then close the installer.
4. **Open the Minecraft launcher.** Next to the **Play** button, pick the new **fabric-loader-26.1** profile (the number matches your version). If you don't see it, look under **Installations** and make sure it's enabled.
5. Click **Play** once to check it starts, then close the game. This also creates the `mods` folder.

### Step 2: Add the mod files

1. **Download Fabric API** (needed by almost every Fabric mod) from https://modrinth.com/mod/fabric-api: open the **Versions** tab and download the file for your Minecraft version. If it's already in your `mods` folder, you don't need another copy.
2. **Pick the Durability Viewer jar for your Minecraft version** from `release/`:

   | Minecraft version | File |
   |---|---|
   | 26.1, 26.1.1, 26.1.2 | `durability-viewer-1.0.0+mc26.1.jar` |
   | 26.2 | `durability-viewer-1.0.0+mc26.2.jar` |
   | 26.3 | `durability-viewer-1.0.0+mc26.3.jar` |

3. **Put both jars** (Fabric API and Durability Viewer) into your `mods` folder. Don't unzip them. Create the folder if it doesn't exist:
   - **Windows:** press **Win + R**, type `%APPDATA%\.minecraft\mods`, press Enter.
   - **macOS:** in Finder, **Go → Go to Folder…**, type `~/Library/Application Support/minecraft/mods`.
   - **Linux:** `~/.minecraft/mods`

### Step 3: Play

Start the launcher, select the **fabric-loader** profile, click **Play**. Servers don't need the mod, so you can join any server as usual.

### Troubleshooting

- **The game says a mod needs a different Minecraft version, or "Incompatible mods found":** the Durability Viewer or Fabric API jar doesn't match your Minecraft version. Download the matching ones and remove the others from `mods`.
- **"requires fabric-api":** Fabric API is missing from `mods`.
- **No fabric-loader profile in the launcher:** run the Fabric installer again and make sure **Create profile** is ticked and the launcher was closed while installing.

## Usage

There's nothing to press: the percentages show as soon as you're in a world.

| You see | Where | It means |
|---|---|---|
| `92%` in green | On any tool, weapon, armour piece, shield, bow, fishing rod, elytra… | 92% of its uses are left |
| `40%` in yellow | | It's getting worn: think about repairing it |
| `8%` in red | | Nearly broken |
| A row of armour right of the hotbar | Bottom of the screen | The armour you're wearing, with each piece's percentage (a new piece shows `100%`) |

- **Only used items get a label in slots.** A brand-new item has no label, just like it has no durability bar. Items that don't wear out (blocks, food…) never get one.
- **The armour row** only shows pieces that wear out (a carved pumpkin or a mob head on your head isn't shown). It hides when you wear no armour, when you press **F1** to hide the HUD, and in spectator mode. It moves over to make room for the off-hand slot (if you're left-handed) and the attack indicator (if you set it to show on the hotbar).
- **Percentages are rounded,** but never to 100% for an item that's lost any durability, or to 0% for one that still works.

**Try it out:** in a creative world, use a sword or pickaxe a few times (or type `/give @s diamond_sword[damage=1000]`), then look at your hotbar and open your inventory. Put on some armour to see the row next to the hotbar.

**Turn it off / remove it:** pick your normal (not fabric-loader) profile in the launcher, or delete the Durability Viewer jar from your `mods` folder.

## Special instructions

- **Always on.** There's no settings screen or toggle key. Remove the jar to turn it off.
- **Small text:** the percentage is drawn at half size so it fits in a slot without covering the item. If it's hard to read, a bigger **GUI Scale** (**Options → Video Settings → GUI Scale**) makes it larger.
- **Works with other mods and resource packs** that change items or the inventory, since it only adds the label on top of each slot.
- **Server rules:** it only shows information the game already has (the same number as F3+H tooltips), but some servers have rules about client mods. Check a server's rules before using it there.

## How it was tested

Automated in-game tests started a real game in 26.1 and 26.2, gave the player damaged and new tools, weapons, a shield and armour, and checked that:
- the percentages are right (half used reads 50%, one use down reads 99%, one use left reads 1%), new items and blocks get no label
- labels are drawn on the hotbar and in the inventory screen (screenshots checked by eye too)
- the four worn armour pieces show next to the hotbar, disappear when you take them off, and hide and come back with **F1**

The 26.3 jar is built against 26.3, which uses the same game code the mod hooks into, but the 26.3 game couldn't open a window in the test environment, so it wasn't run there.

## Building from source

Needs Java 25 (e.g. [Temurin 25](https://adoptium.net/)). The Gradle wrapper downloads everything else.

```bash
cd mods/durability-viewer
./gradlew build -Pmc=26.1     # or 26.2 / 26.3
# output: build/libs/durability-viewer-<version>+mc<mc>.jar  → copy to release/
```

Automated in-game tests (start a real client and world):

```bash
./gradlew runClientGameTest -Pmc=26.1               # needs a display
xvfb-run -a ./gradlew runClientGameTest -Pmc=26.1   # Linux without a display
```

**How it works:** every item slot the game draws goes through one method (`GuiGraphicsExtractor.itemDecorations`, which draws the stack count and durability bar). A mixin adds the percentage at the end of it. The armour row is a HUD element attached after the hotbar with Fabric API.

**Project layout:** the mod's code is the same for every supported Minecraft version (`src/`). Only the test entry point differs (`versioned/`), because hiding the HUD changed in 26.2. To add a version, add it to `targets` in `build.gradle`, build, and run the tests.

## Changelog

- **1.0.0**: First release. Durability percentage on every worn item's slot, coloured like the durability bar; worn armour with percentages next to the hotbar. Builds for 26.1.x, 26.2 and 26.3.
