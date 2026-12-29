"""Draws the bright red pearl with its glow (original artwork), 32x32.

Run: python3 art/make_pearl.py   (needs Pillow)"""
from pathlib import Path
from PIL import Image

img = Image.new("RGBA", (32, 32))
for y in range(32):
    for x in range(32):
        r = ((x - 15.5) ** 2 + (y - 15.5) ** 2) ** 0.5
        shine = ((x - 12.5) ** 2 + (y - 12.5) ** 2) ** 0.5
        if r < 9:
            colour = (255, 225, 215, 255) if shine < 1.6 else (255, 100, 80, 255) if shine < 3 else (255, 0, 0, 255)
        elif r < 10.5:
            colour = (255, 0, 0, 255)
        elif r < 16:
            colour = (255, 0, 0, round(190 * (16 - r) / 5.5) + 20)  # the glow fades out
        else:
            continue
        img.putpixel((x, y), colour)
img.save(Path(__file__).parent.parent / "src/main/resources/assets/pearlhighlighter/textures/pearl.png")
