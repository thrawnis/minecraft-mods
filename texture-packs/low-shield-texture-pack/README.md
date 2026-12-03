# Low Shield Texture Pack

Makes **your own** shield smaller on your screen, both while you're just holding it and when you raise it to block, and moves it lower so it covers less of your view in PvP. It also looks smaller in third-person (F5) view. **Other players' and mobs' shields stay normal size**, so you can still see clearly when an opponent is blocking.

## Compatibility

| | |
|---|---|
| **Type** | Resource (texture) pack — no mod loader needed |
| **Minecraft version** | Java Edition 26.1 and newer |
| **Pack version** | 1.1.0 |
| **Side** | Client only — works on any server, nothing needed server-side |

## Dependencies

_None._

## Installation

1. Pick one size from `release/`:

   | File | Shield size | Moved lower (first person) |
   |---|---|---|
   | `low-shield-texture-pack-small-1.1.0.zip` | 75% | a little |
   | `low-shield-texture-pack-smaller-1.1.0.zip` | 55% | more |
   | `low-shield-texture-pack-smallest-1.1.0.zip` | 40% | most |

2. Drop the `.zip` (don't unzip it) into your `resourcepacks` folder:
   - **Windows:** `%APPDATA%\.minecraft\resourcepacks`
   - **macOS:** `~/Library/Application Support/minecraft/resourcepacks`
   - **Linux:** `~/.minecraft/resourcepacks`

   Tip: in Minecraft, **Options → Resource Packs → Open Pack Folder** opens this folder for you.
3. In game: **Options → Resource Packs**, move the pack to the **Selected** column, then click **Done**.

## Usage

Once the pack is selected, there's nothing to press: the shield you hold is drawn smaller and lower, and everyone else's shield looks normal.

- **Try it out:** hold a shield (put it in your off hand with **F**), then hold **right-click** to raise it and block. Press **F5** to see it in third person too.
- **Change size:** select a different file in **Options → Resource Packs** and move the old one back to **Available**. You can keep all three files in your `resourcepacks` folder and switch any time.
- **Turn it off:** **Options → Resource Packs**, move it from **Selected** back to **Available**, then **Done**. To remove it completely, delete the `.zip` from your `resourcepacks` folder.
- **Pack order:** if you use other resource packs that change the same thing, put this one **above** them in the **Selected** list.
- **Servers with their own resource pack** may override it while you're on them.

## Special instructions

- **Use only one size at a time.** If more than one is selected, the one highest in the list wins.
- **Works with other packs** such as the Low Fire Texture Pack. It only changes the shield's size and position, not its texture, so banner patterns and shield texture packs still show.
- **Only your shield is smaller.** Opponents, mobs and armor stands holding shields look normal to you. Other players also see your shield at normal size (unless they use this pack, which shrinks only theirs).
- **Size only, not hitbox.** Blocking works exactly the same; only how the shield is drawn changes.
- **Newer Minecraft versions:** the pack declares support for all future formats. If a future version ever shows it as "made for an older version", it will still load. Click through the warning.

## How it works

It adds two smaller copies of the shield's item models (`models/item/low_shield.json` for carrying, `models/item/low_shield_blocking.json` for blocking), with first- and third-person display transforms scaled down and the first-person position lowered. Inventory, dropped-item, item-frame and shelf views are left at vanilla values.

The shield's item definition (`items/shield.json`) picks the small models only when the shield is held by the player you're viewing from (Minecraft's `view_entity` condition). Anyone else's shield uses the normal vanilla models, so the pack doesn't replace those at all.

## How it was tested

In a real 26.1 game, holding a shield with an armor stand holding two shields in front of you, with no pack, the old 1.0.0 pack and 1.1.0 (smallest and small), each in first person, while blocking, and in F5. With 1.1.0 your shield is smaller in all three views, and the armor stand's shields are normal size; with 1.0.0 they were shrunk too.

## Building from source

Needs Python 3 and Pillow (`pip install pillow`):

```bash
cd texture-packs/low-shield-texture-pack
python3 src/generate.py
```

This rebuilds every `.zip` in `release/`. Sizes and how far each one is lowered are set in `VARIANTS` in `src/generate.py`. To release a new version, bump `VERSION` and delete the old zips.

## Changelog

- **1.1.0**: Only your own shield is smaller. Opponents' (and mobs') shields are back to normal size, so you can see them block.

- **1.0.0**: First release. Three sizes (75%, 55%, 40%), lowered in first person, smaller in third person.
