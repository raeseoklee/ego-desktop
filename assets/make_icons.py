# Draws the app icon and the tray icon shown during direct control.
# Usage: python make_icons.py [output folder]      (needs Pillow)
#
# Back screen = this PC, front screen = the agent's, cursor = who is driving.
# During direct control the two colors swap: the person's screen color comes to the front.
# The gap between the screens is transparent, so it works on any background.
import io
import os
import struct
import sys

from PIL import Image, ImageChops, ImageDraw

AGENT, YOU, WHITE, INK = '#2457E6', '#FFB224', '#FFFFFF', '#1A1D24'
SIZES = (16, 20, 24, 32, 40, 48, 64, 128, 256)
SS = 8

# 256-unit drawing for 32 px and up: left, top, right, bottom, corner radius
BACK, HOLE, FRONT = (8, 30, 180, 158, 24), (50, 68, 270, 240, 38), (64, 82, 248, 226, 26)
CURSOR = [(0, 0), (0, 84), (21, 65), (36, 98), (52, 91), (38, 59), (66, 57)]
CURSOR_AT, CURSOR_SCALE, CURSOR_ROUND = (126, 107), .98, 9

# 16 to 24 px are placed pixel by pixel, because scaled artwork blurs at that size.
# size: back box, front box (right and bottom exclusive), cursor position, cursor bitmap
SMALL = {
    16: ((0, 1, 11, 9), (4, 5, 16, 15), (8, 6), (
        '#.....',
        '##....',
        '###...',
        '####..',
        '#####.',
        '###...',
        '#.##..',
        '..##..')),
    20: ((0, 2, 14, 12), (5, 7, 20, 18), (9, 8), (
        '#......',
        '##.....',
        '###....',
        '####...',
        '#####..',
        '######.',
        '####...',
        '#..##..',
        '...##..')),
    24: ((0, 2, 17, 14), (6, 8, 24, 22), (11, 9), (
        '#.......',
        '##......',
        '###.....',
        '####....',
        '#####...',
        '######..',
        '#######.',
        '####....',
        '##.##...',
        '#..##...',
        '....##..',
        '....##..')),
}


def box(size, rect, radius, scale):
    mask = Image.new('L', (size, size))
    l, t, r, b = (round(v * scale) for v in rect)
    ImageDraw.Draw(mask).rounded_rectangle((l, t, r - 1, b - 1), round(radius * scale), fill=255)
    return mask


def masks(px):
    """Alpha masks for the back screen, front screen and cursor."""
    if px in SMALL:
        back, front, at, rows = SMALL[px]
        big = px * SS
        radius = px / 11
        hole = (front[0] - 1, front[1] - 1, front[2] + 9, front[3] + 9)
        shapes = [box(big, back, radius, SS), box(big, hole, radius + .5, SS), box(big, front, radius, SS)]
        shapes = [m.resize((px, px), Image.BOX) for m in shapes]
        cursor = Image.new('L', (px, px))
        for y, row in enumerate(rows):
            for x, dot in enumerate(row):
                if dot == '#':
                    cursor.putpixel((at[0] + x, at[1] + y), 255)
    else:
        big, unit = px * SS, px / 256
        # Snap straight edges to whole pixels so they stay sharp.
        snap = lambda rect: tuple(round(v * unit) for v in rect[:4])
        shapes = [box(big, snap(r), r[4] * unit, SS) for r in (BACK, HOLE, FRONT)]
        scale = unit * SS
        r = CURSOR_ROUND * CURSOR_SCALE * scale / 2
        left = round((CURSOR_AT[0] * scale - r) / SS) * SS + r  # straight edge on a pixel boundary
        points = [(left + x * CURSOR_SCALE * scale, (CURSOR_AT[1] + y * CURSOR_SCALE) * scale) for x, y in CURSOR]
        cursor = Image.new('L', (big, big))
        draw = ImageDraw.Draw(cursor)
        draw.polygon(points, fill=255)
        draw.line(points + points[:1], fill=255, width=round(2 * r))
        for x, y in points:
            draw.ellipse((x - r, y - r, x + r, y + r), fill=255)
        shapes = [m.resize((px, px), Image.BOX) for m in shapes]
        cursor = cursor.resize((px, px), Image.BOX)
    back, hole, front = shapes
    return ImageChops.multiply(back, ImageChops.invert(hole)), front, cursor


def draw(px, back_color, front_color, cursor_color):
    back, front, cursor = masks(px)
    image = Image.new('RGBA', (px, px), back_color)
    image.putalpha(back)
    for mask, color in ((front, front_color), (cursor, cursor_color)):
        layer = Image.new('RGBA', (px, px), color)
        layer.putalpha(mask)
        image = Image.alpha_composite(image, layer)
    return image


def bitmap(image):
    """32-bit BMP entry. Small sizes use it because some shell code cannot read PNG entries."""
    px = image.width
    pixels = image.transpose(Image.FLIP_TOP_BOTTOM).tobytes('raw', 'BGRA')
    # Older readers ignore alpha and use this 1-bit mask instead.
    stride = (px + 31) // 32 * 4
    mask = bytearray(stride * px)
    alpha = image.getchannel('A')
    for y in range(px):
        for x in range(px):
            if not alpha.getpixel((x, px - 1 - y)):
                mask[y * stride + x // 8] |= 128 >> x % 8
    return struct.pack('<IiiHHIIiiII', 40, px, px * 2, 1, 32, 0, len(pixels) + len(mask), 0, 0, 0, 0) + pixels + bytes(mask)


def png(image):
    out = io.BytesIO()
    image.save(out, 'PNG', optimize=True)
    return out.getvalue()


def save(path, colors):
    images = [draw(px, *colors) for px in SIZES]
    data = [png(i) if i.width >= 128 else bitmap(i) for i in images]
    offset = 6 + 16 * len(data)
    with open(path, 'wb') as f:
        f.write(struct.pack('<HHH', 0, 1, len(data)))
        for px, d in zip(SIZES, data):
            f.write(struct.pack('<BBBBHHII', px % 256, px % 256, 0, 0, 1, 32, len(d), offset))
            offset += len(d)
        f.writelines(data)


if __name__ == '__main__':
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.abspath(__file__))
    save(os.path.join(folder, 'EgoDesktop.ico'), (YOU, AGENT, WHITE))
    save(os.path.join(folder, 'EgoDesktop.Manual.ico'), (AGENT, YOU, INK))
