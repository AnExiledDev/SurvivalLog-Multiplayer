#!/usr/bin/env python3
"""Writes the icons the name plates show, as raw pixels the mod loads straight into a texture.

The game can't read PNG files, so each icon is SIZE x SIZE RGBA bytes, rows from the bottom up the way Unity wants
them. See-through pixels take the color of the pixels next to them, so the icon's edge stays clean when it is scaled.
The pictures are Microsoft's Fluent Emoji (MIT, see src/Multiplayer/Icons/source/LICENSE), drawn with rsvg-convert.

Run: python3 -I tools/plate_icons.py
"""
import pathlib
import subprocess
import sys

from PIL import Image

SIZE = 32
ICONS = ["meat_on_bone", "brain", "high_voltage", "shield", "backpack", "antenna_bars"]
FOLDER = pathlib.Path(__file__).resolve().parent.parent / "src" / "Multiplayer" / "Icons"


def draw(svg):
    png = subprocess.run(["rsvg-convert", "-w", str(SIZE), "-h", str(SIZE), str(svg)], check=True, capture_output=True).stdout
    path = FOLDER / "draw.tmp.png"
    path.write_bytes(png)

    try:
        return Image.open(path).convert("RGBA")
    finally:
        path.unlink()


def fill_edges(image):
    """Gives each see-through pixel the average color of the visible pixels around it, spreading out a few times."""
    pixels = image.load()
    colored = {(x, y) for y in range(SIZE) for x in range(SIZE) if pixels[x, y][3] > 0}

    for _ in range(4):
        filled = {}

        for y in range(SIZE):
            for x in range(SIZE):
                if (x, y) in colored:
                    continue

                around = [pixels[nx, ny] for nx in range(x - 1, x + 2) for ny in range(y - 1, y + 2) if (nx, ny) in colored]

                if around:
                    filled[x, y] = tuple(sum(p[i] for p in around) // len(around) for i in range(3)) + (0,)

        for (x, y), color in filled.items():
            pixels[x, y] = color
            colored.add((x, y))

    return image


def main():
    for name in ICONS:
        image = fill_edges(draw(FOLDER / "source" / f"{name}.svg"))
        raw = image.transpose(Image.FLIP_TOP_BOTTOM).tobytes()
        (FOLDER / f"{name}.rgba").write_bytes(raw)
        print(name, len(raw))

    return 0


if __name__ == "__main__":
    sys.exit(main())
