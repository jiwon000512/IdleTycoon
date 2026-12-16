"""광장 청록 자갈샘. 고정된 자갈 위로 네 장의 물결이 흐른다."""
from math import cos, sin, tau
from pathlib import Path

from PIL import Image


OUT = Path(__file__).resolve().parent.parent
SIZE = 32
PALETTE = bytes.fromhex("337f8a 398995 45949a 2f7482 609d9e 59a6ac 76c3c0 9addcd c0f1df")
PEBBLES = (
    (30, 8, ".444./42220/20003/.333"), (5, 10, "42/03"),
    (13, 26, ".44/4200/.033"), (11, 24, "22/0"),
    (23, 17, "442/003"), (18, 3, "22/03"),
)
# 왼쪽 위 x, y, 시작 박자, 무늬 번호
WAVES = (
    (7, 1, 0, 0), (21, 5, 2, 1), (30, 12, 3, 0), (11, 15, 1, 1),
    (4, 23, 2, 1), (20, 26, 0, 0), (25, 18, 1, 2), (14, 8, 3, 2),
)
SHAPES = (
    ("..xx", "x....x/.xxxx", "xx...xx/..xxx..x", "..xx..x"),
    (".xx", "...xx/xxx", "..xxx/xx...x", "..xx"),
    ("x", "xx", "xxx", ".x"),
)


def draw(frame):
    grid = Image.new("P", (SIZE, SIZE))
    grid.putpalette(PALETTE)
    for y in range(SIZE):
        for x in range(SIZE):
            u, v = tau * x / SIZE, tau * y / SIZE
            z = sin(u + 2*v) + .7*cos(2*u - v) + .45*sin(3*v - 3*u + 1)
            grid.putpixel((x, y), 0 if z < -.88 else 2 if z > .97 else 1)

    def stamp(x, y, rows, ink=5):
        for j, row in enumerate(rows.split("/")):
            for i, ch in enumerate(row):
                if ch != ".":
                    grid.putpixel(((x+i) % SIZE, (y+j) % SIZE), ink if ch == "x" else int(ch))

    for pebble in PEBBLES:
        stamp(*pebble)
    for x, y, offset, shape in WAVES:
        p = (frame + offset) % 4
        ink = ((2, 5, 6, 5) if shape == 2 else (2, 6, 6, 5))[p]
        stamp(x, y + 2*p, SHAPES[shape][p], ink)
        if p == 2 and shape == 0:
            stamp(x + 3, y + 2*p + 1, "7")
    for x, y, offset in ((1, 3, 1), (18, 14, 0), (9, 28, 3), (27, 23, 2)):
        p = (frame + offset) % 4
        stamp(x, y + p, ("2", "6", "8", "5")[p])
    return grid.convert("RGBA")


if __name__ == "__main__":
    for frame in range(4):
        draw(frame).save(OUT / f"water_tile_{frame}.png")
