# Hit Flash

Everyone you hit flashes **dark red** for a moment, so you can see at a glance that your hit landed. Choose how long: **0.1, 0.2, 0.3 or 0.5 seconds** (it starts at 0.3).

- Works on players and mobs, for sword hits, sweeps, arrows and anything else that counts as your damage.
- Only for **your** hits. Damage from anyone or anything else keeps Minecraft's normal bright red flash.
- Armour flashes too. In normal Minecraft it doesn't, so a hit on someone in full armour is hard to see.

## Compatibility

| | |
|---|---|
| **Type** | Mod |
| **Minecraft version** | Java Edition, any 26.x (one jar for all of them) |
| **Mod loader** | Fabric Loader 0.19.5 or newer |
| **Java version** | 25 (bundled with the Minecraft launcher) |
| **Mod version** | 1.0.0 |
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
2. **Download the Hit Flash jar:** `hit-flash-1.0.0.jar` from `release/`. The same file works on every Minecraft 26.x.
3. **Put both jars** (Fabric API and Hit Flash) into your `mods` folder. Don't unzip them. Create the folder if it doesn't exist:
   - **Windows:** press **Win + R**, type `%APPDATA%\.minecraft\mods`, press Enter.
   - **macOS:** in Finder, **Go → Go to Folder…**, type `~/Library/Application Support/minecraft/mods`.
   - **Linux:** `~/.minecraft/mods`

### Step 3: Play

Start the launcher, select the **fabric-loader** profile, click **Play**. Servers don't need the mod, so you can join any server as usual.

### Troubleshooting

- **The game says a mod needs a different Minecraft version, or "Incompatible mods found":** the Hit Flash or Fabric API jar doesn't match your Minecraft version. Download the matching ones and remove the others from `mods`.
- **"requires fabric-api":** Fabric API is missing from `mods`.
- **No fabric-loader profile in the launcher:** run the Fabric installer again and make sure **Create profile** is ticked and the launcher was closed while installing.

## Usage

| Key | What it does |
|---|---|
| **H** | Changes the flash length: 0.3 → 0.5 → 0.1 → 0.2 → back to 0.3 seconds. The new length shows above your hotbar. |

Your choice is remembered the next time you play. To use another key, go to **Options → Controls → Key Binds → Hit Flash**.

**Try it out:** in a survival world, hit any animal or mob. Press **H** and hit it again to compare.

**Turn it off / remove it:** pick your normal (not fabric-loader) profile in the launcher, or delete the Hit Flash jar from your `mods` folder.

## Special instructions

- **It replaces the normal flash:** for your hits, the dark red takes the place of Minecraft's half second of bright red.
- **Hits that do nothing don't flash**, for example on someone in creative mode, on a raised shield, or when you hit again too quickly to do damage. The flash starts when the server confirms the damage.
- **Kills:** something you kill stays dark red while it falls over, the way Minecraft normally keeps it bright red.
- **Not included:** the Ender Dragon keeps its normal red. Armour trims keep their own colour.
- **Your choice is saved** in `.minecraft/config/hitflash.txt`. Delete the file to go back to 0.3 seconds.
- **Server rules:** it only changes how your own hits look, but check a server's rules on client mods if you're unsure.

## How it was tested

Automated tests hit real mobs in a real game and checked every tick what was about to be drawn: each of the four lengths is exact (2, 4, 6 and 10 ticks), other damage keeps the normal red, and hits without damage don't flash. Screenshots of mobs with and without armour, including enchanted and trimmed pieces, were checked by eye. Hits on other players weren't tested with a second real player; they're drawn by the same code.

## Building from source

Needs Java 25 (e.g. [Temurin 25](https://adoptium.net/)). The Gradle wrapper downloads everything else.

```bash
cd mods/hit-flash
./gradlew build               # one jar for every 26.x, built against 26.1
# output: build/libs/hit-flash-<version>.jar  → copy to release/
```

Automated in-game tests (start a real client and world):

```bash
./gradlew runClientGameTest -Pmc=26.4.1               # needs a display
xvfb-run -a ./gradlew runClientGameTest -Pmc=26.4.1   # Linux without a display
```

The colours and the choice of lengths are at the top of `src/main/java/mods/hitflash/HitFlash.java`. The mod's code is the same for every Minecraft version; only the test entry point differs (`versioned/`). To test another version, add it to `fabricApis` in `build.gradle`.

## Changelog

- **1.0.0**: First release. Dark red flash on whoever you hit, armour included, for 0.1, 0.2, 0.3 or 0.5 seconds.
