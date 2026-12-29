"""Draws the golden outlines (original artwork): four 9x9 pictures side by side, for a quarter,
half, three quarters and a whole piece. Like the hunger bar itself, they fill up from the right.

Run: python3 art/make_outline.py   (needs Pillow)"""
from pathlib import Path
from PIL import Image

SHAPE = """
..11.....
.1..2....
1....2...
1.....2..
.2....2..
..2...3..
...333.33
......3.3
......33.
""".split()
COLOURS = {"1": (255, 240, 130, 255), "2": (255, 205, 40, 255), "3": (240, 165, 10, 255)}

sheet = Image.new("RGBA", (36, 9))
for i, first_column in enumerate((6, 4, 2, 0)):
    for y, row in enumerate(SHAPE):
        for x, c in enumerate(row):
            if c != "." and x >= first_column:
                sheet.putpixel((i * 9 + x, y), COLOURS[c])
sheet.save(Path(__file__).parent.parent / "src/main/resources/assets/goldenhunger/textures/outline.png")
