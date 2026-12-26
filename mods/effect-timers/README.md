# Effect Timers

Shows your potion effects on the **left side of the screen**, each with its icon, name, level and **the time it has left**. No need to open your inventory to check.

- Counts down live, for example **Speed II 1:27**.
- The effect that runs out first is on top.
- The time turns **red** for the last 10 seconds.
- Effects that never end show **∞**.

## Compatibility

| | |
|---|---|
| **Type** | Mod |
| **Minecraft version** | Java Edition, any 26.x (one jar for all of them) |
| **Mod loader** | Fabric Loader 0.19.5 or newer |
| **Java version** | 25 (bundled with the Minecraft launcher) |
| **Mod version** | 1.1.0 |
| **Side** | Client only. Install it in your own game; servers don't need it. |

## Dependencies

- [Fabric Loader](https://fabricmc.net/use/installer/), required.
- [Fabric API](https://modrinth.com/mod/fabric-api), required. Download the version that matches your Minecraft version.

## Installation

Three steps: install Fabric once, add the two mod files, then start the game with the Fabric profile. If you already installed Fabric for another mod (like Forever Flying), skip Step 1.

### Step 1: Install Fabric (one-time)

Fabric is a free mod loader. It adds a separate **fabric-loader** profile to the Minecraft launcher, and your normal (unmodded) profile keeps working as before.

1. **Run Minecraft once without mods** for the version you want (for example 26.4.1), then close it. This makes sure the game and your `.minecraft` folder exist.
2. **Download the Fabric installer** from https://fabricmc.net/use/installer/
   - **Windows:** click **Download for Windows** (an `.exe`).
   - **macOS / Linux:** click **Download universal JAR** (a `.jar`). You need Java to open it; if double-clicking does nothing, install Java 25 from https://adoptium.net/ and try again, or run `java -jar fabric-installer-*.jar` in a terminal.
3. **Run the installer** and on the **Client** tab:
   - **Minecraft Version:** choose the version you play (e.g. 26.4.1).
   - **Loader Version:** leave it on the newest.
   - **Launcher Location:** leave the default.
   - Keep **Create profile** ticked.
   - Click **Install**, wait for "Successfully installed", then close the installer.
4. **Open the Minecraft launcher.** Next to the **Play** button, pick the new **fabric-loader-26.4.1** profile (the number matches your version). If you don't see it, look under **Installations** and make sure it's enabled.
5. Click **Play** once to check it starts, then close the game. This also creates the `mods` folder.

### Step 2: Add the mod files

1. **Download Fabric API** (needed by almost every Fabric mod) from https://modrinth.com/mod/fabric-api: open the **Versions** tab and download the file for your Minecraft version. If it's already in your `mods` folder, you don't need another copy.
2. **Download the Effect Timers jar:** `effect-timers-1.1.0.jar` from `release/`. The same file works on every Minecraft 26.x.
3. **Put both jars** (Fabric API and Effect Timers) into your `mods` folder. Don't unzip them. Create the folder if it doesn't exist:
   - **Windows:** press **Win + R**, type `%APPDATA%\.minecraft\mods`, press Enter.
   - **macOS:** in Finder, **Go → Go to Folder…**, type `~/Library/Application Support/minecraft/mods`.
   - **Linux:** `~/.minecraft/mods`

### Step 3: Play

Start the launcher, select the **fabric-loader** profile, click **Play**. Servers don't need the mod, so you can join any server as usual.

### Troubleshooting

- **The game says a mod needs a different Minecraft version, or "Incompatible mods found":** the Effect Timers or Fabric API jar doesn't match your Minecraft version. Download the matching ones and remove the others from `mods`.
- **"requires fabric-api":** Fabric API is missing from `mods`.
- **No fabric-loader profile in the launcher:** run the Fabric installer again and make sure **Create profile** is ticked and the launcher was closed while installing.

## Usage

There's nothing to press: your effects appear on the left as soon as you have any, and each one disappears when it runs out.

**Try it out:** drink any potion, or in a world with cheats type `/effect give @s speed 90 1`.

**Hide it for a moment:** press **F1** to hide everything on the screen, and F1 again to bring it back.

**Turn it off / remove it:** pick your normal (not fabric-loader) profile in the launcher, or delete the Effect Timers jar from your `mods` folder.

## Special instructions

- **All effects count**, not only potions: beacons, golden apples, suspicious stew, Bad Omen and so on, plus effects from other mods.
- **Only your own effects.** The game doesn't tell you how long other players' effects last.
- **Minecraft's own icons** in the top right corner stay where they are.
- **Size:** the list is drawn smaller than the rest of the screen. To make it larger or smaller, change **Options → Video Settings → GUI Scale** (this changes everything else on the screen too).
- **Many effects at once:** when they no longer fit, the list switches to small rows with just the icon and time. A very long list can reach down behind chat messages.
- **F3:** the list hides while the debug screen is open, because that text uses the same place.
- **Hidden effects:** effects a server or command gives you without an icon aren't listed, the same as in the normal game.
- **Server rules:** it only shows what your inventory screen already tells you, but check a server's rules on client mods if you're unsure.

## How it was tested

Automated tests gave a player real effects in a real game and compared the lines on the screen: names, levels, order, counting down, disappearing at the end, effects without an end, 16 effects at once, F1, and clearing them all. Screenshots were checked by eye, also with chat messages showing.

## Building from source

Needs Java 25 (e.g. [Temurin 25](https://adoptium.net/)). The Gradle wrapper downloads everything else.

```bash
cd mods/effect-timers
./gradlew build               # one jar for every 26.x, built against 26.1
# output: build/libs/effect-timers-<version>.jar  → copy to release/
```

Automated in-game tests (start a real client and world):

```bash
./gradlew runClientGameTest -Pmc=26.4.1               # needs a display
xvfb-run -a ./gradlew runClientGameTest -Pmc=26.4.1   # Linux without a display
```

The mod's code is the same for every Minecraft version; only the test entry point differs (`versioned/`), because hiding the HUD changed in 26.2. To test another version, add it to `fabricApis` in `build.gradle`.

## Changelog

- **1.1.0**: The list is smaller, about half to two thirds of its old size.
- **1.0.0**: First release. Potion effects with their time left on the left side of the screen.
