"""Zeichnet das Programm-Icon und die Bilder für den Installer-Assistenten: python3 installer/bilder-erzeugen.py (braucht Pillow)."""
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).parent
APP = HERE.parent / "src/Channel8.App"
FONT = APP / "Fonts/Nozzle-900.ttf"
GROUND, SIGNAL, SIGNAL_EDGE, TEXT = (14, 17, 15), (200, 255, 0), (126, 160, 6), (240, 240, 232)

# Der Fernseher in ganzen Bildpunkten, damit die kleinen Icons scharf bleiben. Größe: Rand, Antenne, Gehäuse, Füße (jeweils Höhe),
# dann die 8: Strichstärke, Länge der senkrechten Striche, Breite
TV = {
    16: (1, 3, 11, 2, 1, 2, 4), 20: (1, 4, 13, 3, 1, 3, 5), 24: (2, 5, 16, 3, 2, 2, 6), 32: (3, 7, 22, 3, 2, 4, 8), 48: (4, 10, 33, 5, 3, 5, 12),
    64: (6, 13, 44, 7, 4, 6, 16), 128: (11, 26, 88, 14, 8, 12, 32), 256: (22, 52, 176, 28, 16, 24, 64),
}
FINE = 8  # so viel größer wird gezeichnet, danach verkleinert: glatte Rundungen


def tv(size):
    border, antenna, body, _, stroke, length, width = TV[size]
    image = Image.new("RGBA", (size * FINE,) * 2)
    draw = ImageDraw.Draw(image)

    def box(left, top, right, bottom, color, radius=0):
        draw.rounded_rectangle((left * FINE, top * FINE, right * FINE - 1, bottom * FINE - 1), radius * FINE, fill=color)

    thick, middle, bottom = max(1.3, size / 16), size / 2, antenna + body
    for side in (-1, 1):
        ends = [(middle, antenna + 0.5), (middle + side * size * 0.19, thick / 2 + 0.1)]
        draw.line([(x * FINE, y * FINE) for x, y in ends], fill=SIGNAL_EDGE, width=round(thick * FINE))
        for x, y in ends:
            draw.circle((x * FINE, y * FINE), thick / 2 * FINE, fill=SIGNAL_EDGE)
        foot = round(size / 16) or 1
        left = middle + side * round(size * 0.25) - foot / 2 - side * foot / 2
        box(left, bottom - 1, left + foot, size, SIGNAL_EDGE, foot / 3)
    box(0, antenna, size, bottom, SIGNAL, size * 0.14)
    box(border, antenna + border, size - border, bottom - border, GROUND, max(0.5, size * 0.14 - border))

    x, y = (size - width) // 2, antenna + (body - 3 * stroke - 2 * length) // 2
    for row in range(3):
        box(x + stroke, y + row * (stroke + length), x + width - stroke, y + row * (stroke + length) + stroke, SIGNAL)
    for row in range(2):
        for left in (x, x + width - stroke):
            box(left, y + stroke + row * (stroke + length), left + stroke, y + (row + 1) * (stroke + length), SIGNAL)
    return image.resize((size, size), Image.Resampling.BOX)


def place_tv(image, size, x, y):
    """Setzt den Fernseher ein, in der nächsten gezeichneten Größe oder verkleinert vom großen."""
    picture = tv(size) if size in TV else tv(256).resize((size, size), Image.Resampling.LANCZOS)
    image.paste(picture, (round(x), round(y)), picture)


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
    size = round(104 * scale)
    place_tv(image, size, (image.width - size) / 2, 82 * scale)
    draw.text((image.width / 2, 208 * scale), "CHANNEL 8", font=ImageFont.truetype(str(FONT), 21 * scale), fill=TEXT, anchor="mm")
    return image


def logo(scale):
    image = Image.new("RGB", (int(55 * scale),) * 2, GROUND)
    size = {55: 48, 82: 64, 110: 96}[image.width]
    place_tv(image, size, (image.width - size) / 2, (image.height - size) / 2)
    return image


for percent in (100, 150, 200):
    side(percent / 100).save(HERE / f"seite-{percent}.png")
    logo(percent / 100).save(HERE / f"logo-{percent}.png")

icons = [tv(size) for size in sorted(TV, reverse=True)]
icons[0].save(APP / "channel8.ico", sizes=[icon.size for icon in icons], append_images=icons[1:])
