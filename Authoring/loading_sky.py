"""Draw the distant silhouette for the Starlight Cabaret loading screen."""

from pathlib import Path

from PIL import Image, ImageDraw


OUTPUT = Path(__file__).resolve().parents[1] / "Mod" / "LoadingArt" / "Background.png"
SIZE = (1126, 564)
SCALE = 4


def main():
    sky = Image.new("RGBA", (SIZE[0] * SCALE, SIZE[1] * SCALE))
    draw = ImageDraw.Draw(sky)

    # The low shoulders taper into the black around the native truck and title.
    ridge = [
        (153, 365), (190, 350), (206, 348), (237, 324), (250, 325),
        (290, 293), (305, 299), (313, 298), (343, 317), (368, 326),
        (403, 311), (414, 312), (448, 285), (459, 287), (484, 268),
        (492, 267), (523, 292), (539, 297), (560, 316), (589, 307),
        (615, 287), (626, 288), (647, 277), (670, 296), (686, 300),
        (712, 318), (732, 319), (755, 329), (781, 314), (796, 314),
        (821, 295), (832, 298), (851, 315), (865, 318), (890, 338),
        (919, 347), (946, 362), (889, 359), (822, 368), (725, 372),
        (598, 369), (518, 377), (425, 374), (358, 377), (269, 367),
        (218, 369), (183, 365),
    ]
    draw.polygon([(x * SCALE, y * SCALE) for x, y in ridge], fill="#1b1b1b")

    def ellipse(bounds, color):
        draw.ellipse(tuple(value * SCALE for value in bounds), fill=color)

    ellipse((333, 179, 364, 210), "#999999")
    ellipse((340, 175, 371, 206), (0, 0, 0, 0))

    OUTPUT.parent.mkdir(exist_ok=True)
    sky.resize(SIZE, Image.Resampling.LANCZOS).save(OUTPUT, optimize=True)


if __name__ == "__main__":
    main()
