"""Generate Join menu graphics. prepare_audio.py exports the Unity AI chime."""

from math import cos, pi, sin
from pathlib import Path

from PIL import Image, ImageDraw


OUTPUT = Path(__file__).resolve().parents[1] / "Mod" / "JoinArt"
SCALE = 4


def xy(points):
    return [(round(x * SCALE), round(y * SCALE)) for x, y in points]


def save_art(image, name):
    image.resize((image.width // 2, image.height // 2), Image.Resampling.LANCZOS).save(
        OUTPUT / (name + ".png"), optimize=True
    )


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


if __name__ == "__main__":
    OUTPUT.mkdir(exist_ok=True)
    make_snowflake()
