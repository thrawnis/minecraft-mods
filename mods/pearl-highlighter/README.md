# Pearl Highlighter

When an opponent throws an **Ender Pearl**, it's **bright red with a red glow**, so you can follow where they're going to land.

- Just as bright at night, and drawn larger from far away so it doesn't shrink to a dot.
- **Your own pearls** keep their normal colour, and so do your team-mates' (players on the same scoreboard team).
- Only shows pearls you can actually see. Walls hide them as usual.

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
2. **Download the Pearl Highlighter jar:** `pearl-highlighter-1.0.0.jar` from `release/`. The same file works on every Minecraft 26.x.
3. **Put both jars** (Fabric API and Pearl Highlighter) into your `mods` folder. Don't unzip them. Create the folder if it doesn't exist:
   - **Windows:** press **Win + R**, type `%APPDATA%\.minecraft\mods`, press Enter.
   - **macOS:** in Finder, **Go → Go to Folder…**, type `~/Library/Application Support/minecraft/mods`.
   - **Linux:** `~/.minecraft/mods`

### Step 3: Play

Start the launcher, select the **fabric-loader** profile, click **Play**. Servers don't need the mod, so you can join any server as usual.

### Troubleshooting

- **The game says a mod needs a different Minecraft version, or "Incompatible mods found":** the Pearl Highlighter or Fabric API jar doesn't match your Minecraft version. Download the matching ones and remove the others from `mods`.
- **"requires fabric-api":** Fabric API is missing from `mods`.
- **No fabric-loader profile in the launcher:** run the Fabric installer again and make sure **Create profile** is ticked and the launcher was closed while installing.

## Usage

There's nothing to press: every opponent's pearl is red while it flies.

**Try it out:** you need someone else to throw one. Ask a friend on your server, Realm or LAN world.

**Turn it off / remove it:** pick your normal (not fabric-loader) profile in the launcher, or delete the Pearl Highlighter jar from your `mods` folder.

## Special instructions

- **Who counts as an opponent:** every other player, unless you're on the same scoreboard team (made with the `/team` command or by the server). Many minigame servers use those teams; if yours keeps teams another way, your team-mates' pearls are red too.
- **Throwers out of sight range:** if the thrower is too far away for your game to know who it is, the pearl is red.
- **Resource packs:** opponents' pearls always look like a red ball, also if your resource pack changes Ender Pearls.
- **Server rules:** some servers don't allow mods that highlight things. Check the rules first.

## How it was tested

Automated tests in a real game compared pearls thrown by the player, by someone else, by a team-mate and by an unknown thrower: only the right ones were red, also in flight, at night and from 45 blocks away, and never through a wall. They did this by counting the bright red pixels on the screen. Only one game can run in the tests, so a villager stood in for the opponent; the server sends its pearls to your game the same way as a player's. Screenshots were checked by eye too.

## Building from source

Needs Java 25 (e.g. [Temurin 25](https://adoptium.net/)). The Gradle wrapper downloads everything else.

```bash
cd mods/pearl-highlighter
./gradlew build               # one jar for every 26.x, built against 26.1
# output: build/libs/pearl-highlighter-<version>.jar  → copy to release/
```

Automated in-game tests (start a real client and world):

```bash
./gradlew runClientGameTest -Pmc=26.4.1               # needs a display
xvfb-run -a ./gradlew runClientGameTest -Pmc=26.4.1   # Linux without a display
```

The mod's code is the same for every Minecraft version; only the test entry point differs (`versioned/`). To test another version, add it to `fabricApis` in `build.gradle`. The red pearl is original artwork, drawn by `art/make_pearl.py`.

## Changelog

- **1.0.0**: First release. Opponents' Ender Pearls are bright red with a red glow.
