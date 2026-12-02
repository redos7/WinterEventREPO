"""Draw the Cabaret's sparse forest and railway silhouette for the native loading UI."""

from pathlib import Path

from PIL import Image, ImageDraw


OUTPUT = Path(__file__).resolve().parents[1] / "Mod/LoadingArt/Midground.png"
SIZE = (1126, 564)


def draw_fir(draw, x, bottom, height, gray):
    """Three pairs of downturned boughs, like the stock forest silhouettes."""
    ink = (gray, gray, gray, 255)
    trunk = max(2, round(height * .055))
    top = bottom - height
    draw.rectangle((x - trunk // 2, top + trunk, x + trunk // 2, bottom), fill=ink)
    for y, span in ((.01, .14), (.20, .20), (.43, .25)):
        root = round(top + height * y)
        radius = round(height * span)
        for side in (-1, 1):
            draw.polygon(
                [(x, root), (x + side * radius, root + radius + 3),
                 (x + side * (radius - 2), root + radius + trunk + 5),
                 (x, root + trunk * 2)],
                fill=ink,
            )


def draw_signal_box(image):
    """Draw the mechanical signal and the timber cabin above the lever frame."""
    scale = 4
    left, top, width, height = 188, 268, 174, 160
    scenery = Image.new("RGBA", (width * scale, height * scale))
    draw = ImageDraw.Draw(scenery)

    def xy(x, y):
        return round((x - left) * scale), round((y - top) * scale)

    def ink(gray):
        return gray, gray, gray, 255

    def polygon(gray, *vertices):
        draw.polygon([xy(*point) for point in vertices], fill=ink(gray))

    def bar(gray, x1, y1, x2, y2):
        draw.rectangle((xy(x1, y1), xy(x2, y2)), fill=ink(gray))

    def line(gray, thickness, *vertices):
        draw.line([xy(*point) for point in vertices], fill=ink(gray),
                  width=round(thickness * scale), joint="curve")

    def disc(gray, x, y, radius):
        draw.ellipse((xy(x - radius, y - radius), xy(x + radius, y + radius)), fill=ink(gray))

    # Brick locking room below the timber cabin and its track-facing window bay.
    bar(61, 275, 377, 333, 416)
    bar(51, 326, 377, 333, 416)
    for y in (388, 400, 412):
        line(71, 1, (275, y), (325, y))
    bar(35, 292, 390, 306, 416)
    bar(50, 294, 393, 304, 416)
    bar(84, 273, 412, 288, 415)
    bar(81, 307, 412, 333, 415)
    bar(45, 271, 416, 335, 418)
    bar(66, 273, 347, 334, 382)
    polygon(68, (270, 346), (278, 342), (278, 375), (270, 379))
    bar(38, 275, 348, 326, 373)
    for x in (277, 289, 301, 313):
        bar(86, x, 349, x + 9, 371)
        bar(108, x, 349, x + 9, 355)
    for x in (287.8, 299.8, 311.8, 323.8):
        line(139, 1.25, (x, 348), (x, 373))
    line(119, 1.5, (275, 356), (326, 356))
    polygon(74, (270, 349), (275, 347), (275, 373), (270, 377))
    line(117, 1.1, (272, 349), (272, 376))
    # The levers sit inside the cabin and cross the lower panes in silhouette.
    for x, tilt in ((286, -3), (294, 2), (302, -3), (310, 3)):
        line(43, 1.5, (x, 371.5), (x + tilt, 364))
        disc(46, x + tilt, 363, 1.6)
    bar(120, 272, 373, 328, 376)
    bar(50, 270, 377, 330, 380)
    bar(48, 328, 349, 333, 377)
    # Hipped slate roof, brick chimney and the snow line along the eaves.
    bar(70, 312, 326, 318, 341)
    bar(123, 311, 325, 319, 328)
    polygon(66, (264, 348), (277, 330), (322, 330), (339, 348))
    polygon(93, (264, 348), (277, 330), (282, 330), (275, 347))
    polygon(152, (263, 347), (276, 328), (322, 328), (339, 346),
            (334, 346), (320, 332), (279, 332), (269, 347))
    bar(51, 264, 347, 338, 350)
    # An exterior stair climbs to the working floor and leaves open space below.
    bar(91, 328, 379, 341, 381)
    line(83, 2.3, (338, 381), (354, 415))
    line(92, 1.8, (331, 380), (331, 370), (339, 370), (356, 406))
    for n in range(5):
        x, y = 338 + n * 3.4, 386 + n * 6.5
        line(109, 1.5, (x - 3, y), (x + 4, y))
    line(75, 1.7, (352, 409), (352, 397))

    # Upper-quadrant semaphore. Its arm, spectacle and counterweight share one mast.
    line(62, 1.6, (232, 419), (232, 310), (229, 306))
    line(55, 1.6, (237, 419), (237, 313), (233, 309))
    for y in range(319, 418, 8):
        line(82, 1.15, (232, y), (237, y))
    polygon(111, (224, 293), (227, 293), (229, 419), (222, 419))
    polygon(79, (226, 294), (228, 294), (231, 419), (228, 419))
    bar(62, 222, 403, 231, 420)
    bar(82, 218, 419, 235, 423)
    polygon(133, (222, 294), (225, 288), (229, 294), (229, 297), (222, 297))
    line(76, 1.4, (229, 311), (229, 390))
    polygon(70, (219, 392), (230, 385), (234, 389), (222, 395))
    disc(58, 219, 394, 3.3)
    # A broad painted stripe and square tip read at native loading-screen size.
    polygon(105, (194, 282), (200, 276), (229, 302), (224, 309))
    polygon(164, (199, 287), (205, 281), (211, 286), (205, 293))
    line(120, 1.5, (200, 277), (227, 301))
    polygon(53, (222, 305), (227, 299), (234, 303), (235, 310), (230, 314))
    disc(86, 225, 304, 4)
    disc(143, 225, 304, 1.8)
    disc(158, 231.5, 308, 2.3)

    image.alpha_composite(scenery.resize((width, height), Image.Resampling.LANCZOS), (left, top))


def make_layer():
    image = Image.new("RGBA", SIZE)
    draw = ImageDraw.Draw(image)
    for x, base, height in ((210, 375, 40), (248, 372, 58), (284, 374, 39),
                            (339, 370, 49), (392, 370, 63), (455, 370, 44),
                            (518, 372, 65), (631, 373, 54), (752, 371, 47),
                            (861, 367, 54), (928, 374, 46)):
        draw_fir(draw, x, base, height, 18)

    # The break between the trees exposes a short section of Glasswater trestle.
    timber = (26, 26, 26, 255)
    draw.rectangle((213, 374, 470, 378), fill=timber)
    for x in range(232, 460, 36):
        draw.line((x, 378, x - 3, 393), fill=timber, width=3)
        draw.line((x, 378, x + 3, 393), fill=timber, width=3)
    for x, base, height in ((195, 373, 46), (270, 369, 69), (311, 372, 90),
                            (375, 373, 64), (483, 369, 76), (574, 373, 48),
                            (700, 371, 67), (892, 373, 65), (951, 374, 38)):
        draw_fir(draw, x, base, height, 29)

    draw_signal_box(image)
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    image.save(OUTPUT, optimize=True)


if __name__ == "__main__":
    make_layer()
