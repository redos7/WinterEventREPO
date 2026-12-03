"""Generate Join menu graphics. prepare_audio.py exports the Unity AI chime."""

from math import cos, pi, sin
from pathlib import Path
from random import Random

from PIL import Image, ImageDraw


OUTPUT = Path(__file__).resolve().parents[1] / "Mod" / "JoinArt"
SCALE = 4


def xy(points):
    return [(round(x * SCALE), round(y * SCALE)) for x, y in points]


def save_art(image, name):
    image.resize((image.width // 2, image.height // 2), Image.Resampling.LANCZOS).save(
        OUTPUT / (name + ".png"), optimize=True
    )


def make_plate():
    width, height = 212, 41
    plate = Image.new("RGBA", (width * SCALE, height * SCALE))
    pixels = plate.load()
    grit = Random(25)
    for y in range(plate.height):
        shade = 23 + 16 * (1 - y / (plate.height - 1)) ** 1.5
        for x in range(plate.width):
            value = round(shade + grit.uniform(-1.2, 1.2))
            pixels[x, y] = (value, value + 3, value + 5, 242)

    shape = xy([(4, 1), (208, 1), (211, 4), (211, 37), (208, 40),
                (4, 40), (1, 37), (1, 4)])
    alpha = Image.new("L", plate.size)
    ImageDraw.Draw(alpha).polygon(shape, fill=242)
    plate.putalpha(alpha)
    draw = ImageDraw.Draw(plate)
    draw.line(shape + shape[:1], fill="#454d51", width=3)
    draw.line(xy([(5, 1), (207, 1)]), fill="#6d777b", width=3)
    draw.line(xy([(1.8, 13), (1.8, 28)]), fill="#d18b3c", width=5)
    for x in (36, 176):
        draw.line(xy([(x, 9), (x, 32)]), fill="#41484b", width=3)
    save_art(plate, "Plate")


def make_snowflake():
    icon = Image.new("RGBA", (32 * SCALE, 32 * SCALE))
    draw = ImageDraw.Draw(icon)
    center = (16, 16)

    for index in range(6):
        angle = index * pi / 3 - pi / 2
        dx, dy = cos(angle), sin(angle)
        tip = (center[0] + 12 * dx, center[1] + 12 * dy)
        branch = (center[0] + 7 * dx, center[1] + 7 * dy)
        draw.line(xy([center, tip]), fill="white", width=8)
        for direction in (-1, 1):
            end = (branch[0] + 3 * dx - direction * 3.5 * dy,
                   branch[1] + 3 * dy + direction * 3.5 * dx)
            draw.line(xy([branch, end]), fill="white", width=7)

    save_art(icon, "Snowflake")


def make_chevron():
    icon = Image.new("RGBA", (16 * SCALE, 16 * SCALE))
    ImageDraw.Draw(icon).line(xy([(5.5, 3), (10.5, 8), (5.5, 13)]), fill="white", width=8, joint="curve")
    save_art(icon, "Chevron")


if __name__ == "__main__":
    OUTPUT.mkdir(exist_ok=True)
    make_plate()
    make_snowflake()
    make_chevron()
