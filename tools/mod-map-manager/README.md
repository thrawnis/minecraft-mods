# Mod & Map Manager

A Windows app that shows the Minecraft mods, resource packs and worlds on this GitHub profile next to what's installed on your PC, and installs, updates, backs up and removes them for you.

![Mods and maps on one page](docs/get.png)

## Compatibility

| | |
|---|---|
| **Works on** | Windows 10 and 11 (64-bit) |
| **Type** | Windows app (one `.exe`) |
| **Minecraft** | Java Edition, any version your projects support |
| **Launchers found by itself** | Minecraft Launcher, CurseForge, Modrinth App, Prism Launcher; any other folder can be added |
| **Mod loader** | Fabric (set up for you in the Minecraft Launcher) |
| **App version** | 1.7.0 |

## Dependencies

- _None._ Fabric and Fabric API are downloaded from Fabric's own servers when a mod needs them.

## Installation

1. Start Minecraft once from its launcher if you never have, so its folder exists. Then close the game and the launcher.
2. Open this repository's **Releases** page, find **Mod & Map Manager** and download `ModMapManager-1.7.0.exe`.
3. Move it to a place where it can stay, such as your Documents folder or desktop, and double-click it. There is no installer.
4. If Windows says it protected your PC, choose **More info**, then **Run anyway** (see [Special instructions](#special-instructions)).
5. It opens with your projects straight away. No sign-in is needed; only public projects are read.

## Usage

Mods (green) and resource packs (purple) are on the left, maps and worlds (blue) on the right.

| Page | What it does |
|---|---|
| **Mods & maps** | Everything on your GitHub and everything installed, in one place. Choose **On this PC** at the top to see only what's installed. |
| **Backups** | Every change, with **Undo** or **Restore**. |
| **Settings** | Updating this app by itself, notifications and Minecraft folders. |

On **Mods & maps**, each card has the buttons that fit:

- **Not installed:** **Install**.
- **Installed:** an *On this PC* label, a switch to turn mods and packs on or off, **Back up** for worlds, and **Remove**. **Update** appears when there's a newer version, and **Update all** does every mod and resource pack at once.
- **From elsewhere:** things you installed yourself are listed below your own, without updates.

Each card also says **what it needs**: a ✓ marks what you already have, and what's missing is added for you when you install. Worlds and resource packs need only Minecraft.

**Details on GitHub** on a card opens that project's own page. **View on GitHub** at the top opens the page with all of them.

Problems are listed at the top with a **Fix** button. Links next to the headings open the mods, resource packs and worlds folders.

At the top right, choose which Minecraft to manage and which **Version** you play with mods. The app picks the matching files.

**Doing several things:** keep clicking while something is running. Each click lines up and shows **Waiting…**; the bar at the bottom lists what's next. **✕** takes one out, **Cancel** stops the running one, and **Cancel all** stops everything. If one fails, the rest still goes on. Things are done one after another on purpose: they change the same Minecraft folder, and side by side they could get in each other's way.

![Several installs in the queue](docs/queue.png)

**Play** opens your launcher once everything in the queue is done. With the Minecraft Launcher, check that the Fabric entry is chosen and press Play there: only the launcher can sign you in. Prism Launcher starts the chosen instance straight away. CurseForge and Modrinth App open, and you press Play there.

If something is wrong that could keep your mods or Minecraft from working, **Play** says so first. Choose **Fix and play**, **Play anyway** or **Not now**.

**To try it:** install any mod, press **Play** at the top right, choose the **Fabric** entry in the Minecraft Launcher, and press Play there.

![With the On this PC filter](docs/on-this-pc.png)

### Updating the app

The app keeps itself up to date. When you open it, press **Check again** or start Windows (with notifications on), it looks for a new version, downloads it, checks it, and replaces itself. If its window is open, it finishes what's in the queue first, then closes and opens again.

- Your settings, backups, mods and worlds stay as they are.
- The file keeps its name, so shortcuts still work. `ModMapManager-1.7.0.exe` can therefore hold a newer version; **Settings** shows the real one at the bottom.
- If it doesn't work, for example without internet, the version you have keeps working and **Update the app** appears at the top.
- To decide yourself, untick **Update this app by itself** in **Settings**.

This is only about the app. Your mods and resource packs are updated when you press **Update** or **Update all**.

### If you don't see your mods in the game

Mods aren't part of a map. They're installed once and work in **every** world and map, but only when Minecraft is started **with Fabric**, in the version the mods were installed for. Resource packs don't need Fabric.

1. In the Minecraft Launcher, open the list next to the **Play** button and choose **Fabric 26.x** (the version chosen at the top of this app). Entries such as "Latest release" play without mods.
2. Press Play. The title screen says **(Modded)** at the bottom left when it worked.
3. Fabric has no list of mods inside the game, so look for what the mod does. **Details on GitHub** on its card shows its keys.

The **On this PC** filter says above your mods whether they were loaded the last time you played, and if not, why. It reads that from Minecraft's own log.

### What it takes care of

- **Nothing is overwritten or deleted.** Whatever an update or removal replaces goes to **Backups**. If something fails halfway, or the PC turns off, everything is put back as it was.
- **Updating a world never touches the one you play.** The new version is added next to it.
- **Every download is checked** against the checksum GitHub or Fabric publishes before it's used.
- **It won't change anything while Minecraft is running.**
- **Fabric and Fabric API** are set up when a mod needs them, and your launcher's own entries stay as they were.
- **Problems it finds:** a mod for another Minecraft version, the same mod twice, a missing Fabric API or other mod, one that's there but not in the version another mod needs, two mods that can't be used together, a mod for another loader, a damaged file, and Fabric not being set up.
- **Mods from elsewhere** can be turned off, backed up and removed, but not updated.

### Turning it off or removing it

- Notifications: untick them in **Settings**. The app then never runs unless you open it.
- To remove the app, untick notifications, then delete the `.exe`. Your mods and worlds stay. Backups and settings are in `%LOCALAPPDATA%\ModMapManager`; delete that folder too if you don't need the backups.

## Special instructions

- **"Windows protected your PC":** Windows shows this for apps without a paid signing certificate, which this one doesn't have. The code is in this folder, and the `.exe` is built from it by this repository's `publish-mod-map-manager` workflow.
- **Close the Minecraft Launcher** when you install your first mod: it would overwrite the new Fabric entry. The app tells you if it's open.
- **Large worlds** can be several hundred megabytes, and each world backup takes about as much space as the world. The Backups page shows the total.
- **CurseForge, Modrinth App and Prism:** Fabric itself is set up in those apps. This app handles the mods inside.
- GitHub allows about 60 checks an hour without signing in. If that runs out, the app shows the last list it read.

### How the app finds projects

It reads the public repositories of one GitHub profile, set by `GitHubUser` in `src/App/Platform.cs`. It goes through all of them except forks and lists `.jar` and `.zip` files in `mods/<name>/release/`, `texture-packs/<name>/release/` or `worlds/<name>/release/`, and files attached to GitHub Releases. Names, descriptions and what a project needs come from the table in the repository's README: the **Needs** column has a list such as "Fabric, Fabric API" or "Nothing else", and optionally a note after a semicolon. Files are named `<name>[-<style>]-<version>[+mc<Minecraft version>]`. A mod with one file for several versions leaves `+mc…` out and says so in the table's Minecraft column, for example "Any 26.x".

## Building from source

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet test tests/CoreTests
dotnet test tests/UiTests
dotnet publish src/App -c Release -r win-x64 -o out
# output: out/ModMapManager.exe
```

- `src/Core`: everything that touches files and the internet. `src/App`: the windows.
- `tests/CoreTests` and `tests/UiTests` use a pretend PC in a temporary folder; the second one clicks through the real windows. `tests/smoke-windows.ps1` operates the finished `.exe` on the build machine, and `tests/smoke-update.ps1` lets an old version update itself there.
- To release a new version, change `Version` in `Directory.Build.props` and this README, and push to `main`. The workflow tests, builds and publishes it, and deletes the older release.

## Changelog

- **1.7.0** — Cards say what a mod, map or pack needs and whether you have it. Clearer links to GitHub: one for everything and one on each card.
- **1.6.0** — The app updates itself. You can turn that off in Settings.
- **1.5.0** — **Play** warns when there are problems. Finds mods that need another version of a mod, and mods that can't be used together. Tries again by itself when GitHub or Fabric is briefly too busy.
- **1.4.0** — One page for everything, with an **On this PC** filter, instead of separate Get and On this PC pages.
- **1.3.0** — **On this PC** says whether your mods were loaded the last time you played, and if not, why. Links on **On this PC** to the mods, resource packs and worlds folders. Results appear at the bottom, so the cards stay where they are.
- **1.2.0** — A colour for each kind: mods green, resource packs purple, maps blue. Explains how mods work, and tells you when Minecraft was last started without Fabric.
- **1.1.1** — The GitHub username is built in, so there is nothing to type at the first start.
- **1.1.0** — Two columns: mods on the left, maps and worlds on the right. Clicks line up while something is running. A **Play** button opens your launcher.
- **1.0.1** — Understands mods that have one file for every Minecraft 26.x.
- **1.0.0** — Initial release.
