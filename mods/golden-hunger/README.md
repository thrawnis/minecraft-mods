# Golden Hunger

Eat something filling, like a **golden apple**, and a **golden outline** appears on your hunger bar. It shows your *saturation*: extra food the game keeps hidden, which is used up before your hunger goes down.

- **More gold = longer until you get hungry.** When the gold is gone, your hunger bar starts to drop.
- Works with **every food that gives saturation**: golden apples, enchanted golden apples, golden carrots, steak, bread and so on.
- Goes down piece by piece as you run, jump, fight and heal.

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
2. **Download the Golden Hunger jar:** `golden-hunger-1.0.0.jar` from `release/`. The same file works on every Minecraft 26.x.
3. **Put both jars** (Fabric API and Golden Hunger) into your `mods` folder. Don't unzip them. Create the folder if it doesn't exist:
   - **Windows:** press **Win + R**, type `%APPDATA%\.minecraft\mods`, press Enter.
   - **macOS:** in Finder, **Go → Go to Folder…**, type `~/Library/Application Support/minecraft/mods`.
   - **Linux:** `~/.minecraft/mods`

### Step 3: Play

Start the launcher, select the **fabric-loader** profile, click **Play**. Servers don't need the mod, so you can join any server as usual.

### Troubleshooting

- **The game says a mod needs a different Minecraft version, or "Incompatible mods found":** the Golden Hunger or Fabric API jar doesn't match your Minecraft version. Download the matching ones and remove the others from `mods`.
- **"requires fabric-api":** Fabric API is missing from `mods`.
- **No fabric-loader profile in the launcher:** run the Fabric installer again and make sure **Create profile** is ticked and the launcher was closed while installing.

## Usage

There's nothing to press: the gold appears when you eat.

**How to read it:** the gold fills up from the right, like the hunger bar itself. Each golden drumstick is worth 2 saturation, and it can show a quarter, half or three quarters of one.

| Food | Hunger it gives | Gold it gives |
|---|---|---|
| Golden apple, enchanted golden apple | 2 drumsticks | almost 5 drumsticks |
| Steak, cooked porkchop | 4 drumsticks | almost 6½ drumsticks |

Minecraft never lets you have more saturation than hunger, so the gold can't go past your filled drumsticks.

**Try it out:** eat a golden apple in survival mode (you can eat one even when you're full), or in a world with cheats type `/effect give @s saturation 1 10`.

**Hide it for a moment:** press **F1** to hide everything on the screen, and F1 again to bring it back.

**Turn it off / remove it:** pick your normal (not fabric-loader) profile in the launcher, or delete the Golden Hunger jar from your `mods` folder.

## Special instructions

- **On servers and Realms** it works without the server having the mod, but the gold can lag behind while it's going down: the server only tells your game about saturation when your health or hunger changes, or when it runs out. It's right after you eat. In your own world it's always exact.
- **When there's no hunger bar** (creative mode, spectator mode, riding a horse), there's no gold either.
- **AppleSkin** shows saturation too. Use one or the other, or you'll get two outlines on top of each other.
- **Server rules:** check a server's rules on client mods if you're unsure.

## How it was tested

Automated tests really ate golden apples and steak in a real game, both in a singleplayer world and on a separate server without the mod, and compared the gold with the server's own saturation value: after eating, when already full, as it's used up (singleplayer), and when it's gone. They also checked that it's hidden with F1, in creative mode and on a horse. Screenshots were checked by eye.

## Building from source

Needs Java 25 (e.g. [Temurin 25](https://adoptium.net/)). The Gradle wrapper downloads everything else.

```bash
cd mods/golden-hunger
./gradlew build               # one jar for every 26.x, built against 26.1
# output: build/libs/golden-hunger-<version>.jar  → copy to release/
```

Automated in-game tests (start a real client and world):

```bash
./gradlew runClientGameTest -Pmc=26.4.1               # needs a display
xvfb-run -a ./gradlew runClientGameTest -Pmc=26.4.1   # Linux without a display
```

The mod's code is the same for every Minecraft version; only the test entry point differs (`versioned/`). To test another version, add it to `fabricApis` in `build.gradle`. The outline picture is original artwork, drawn by `art/make_outline.py`.

## Changelog

- **1.0.0**: First release. A golden outline on the hunger bar for saturation.
