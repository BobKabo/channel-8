"""Zeichnet die Bilder für den Installer-Assistenten: python3 installer/bilder-erzeugen.py (braucht Pillow)."""
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).parent
FONT = HERE.parent / "src/Channel8.App/Fonts/Nozzle-900.ttf"
GROUND, SIGNAL, TEXT = (14, 17, 15), (200, 255, 0), (240, 240, 232)
EIGHT = [(1, 0, 2, 1), (0, 1, 1, 2), (3, 1, 1, 2), (1, 3, 2, 1), (0, 4, 1, 2), (3, 4, 1, 2), (1, 6, 2, 1), (5, 6, 1.5, 1)]


def eight(draw, x, y, unit):
    for left, top, width, height in EIGHT:
        draw.rectangle((x + left * unit, y + top * unit, x + (left + width) * unit - 1, y + (top + height) * unit - 1), fill=SIGNAL)


def side(scale):
    image = Image.new("RGB", (int(164 * scale), int(314 * scale)), GROUND)
    draw = ImageDraw.Draw(image)
    dots = random.Random(8)
    step = 13.7 * scale
    for row in range(23):
        for column in range(12):
            size = dots.choice([1, 1, 1, 2, 2, 3, 4]) * scale
            if 5 <= row <= 16:
                continue
            x, y = (column + 0.5) * step, (row + 0.5) * step
            tone = 0.25 + 0.05 * size / scale
            color = tuple(round(g + (s - g) * tone) for g, s in zip(GROUND, SIGNAL))
            draw.rectangle((x - size, y - size, x + size, y + size), fill=color)
    unit = 14 * scale
    eight(draw, (image.width - 6.5 * unit) / 2, 88 * scale, unit)
    draw.text((image.width / 2, 208 * scale), "CHANNEL 8", font=ImageFont.truetype(str(FONT), 21 * scale), fill=TEXT, anchor="mm")
    return image


def logo(scale):
    image = Image.new("RGB", (int(55 * scale),) * 2, GROUND)
    unit = 5 * scale
    eight(ImageDraw.Draw(image), (image.width - 6.5 * unit) / 2, (image.height - 7 * unit) / 2, unit)
    return image


for percent in (100, 150, 200):
    side(percent / 100).save(HERE / f"seite-{percent}.png")
    logo(percent / 100).save(HERE / f"logo-{percent}.png")
