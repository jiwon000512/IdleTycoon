"""설계 79. 2px 한 칸, 앞면이 수평인 주민 방 가구. Pillow로 실행한다."""
from pathlib import Path
import re
from uuid import uuid4
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[1]
DECOR = OUT.parent / "Decor"
# 광장 통나무 벤치, 빵집 선반과 같은 나무색 단계
INK, SEAM, SHADE, WOOD, OAK, HONEY, LIGHT = (
    "#342020", "#613830", "#865242", "#ab6950", "#cf8d68", "#e8b181", "#ffdbab")
MILK, CREAM, LINEN, FOLD = "#fff8df", "#f8e6c5", "#dfbd97", "#a7785e"
PINE, MOSS, SAGE, MINT = "#37554a", "#54806c", "#84aa87", "#b8d29c"
RUST, RED, PEACH, GOLD = "#873e38", "#bf5d46", "#ec9673", "#ffc65c"
BLUE, SKY = "#4a7484", "#87b3bc"


def meta(target, template):
    # 기존 GUID를 유지한다. 단일 스프라이트에는 원본의 분할 기록이 필요 없다.
    if target.exists():
        return
    data = template.read_text(encoding="utf-8")
    data = re.sub(r"(?m)^guid: .*", "guid: " + uuid4().hex, data)
    if "TextureImporter:" in data:
        data = re.sub(r"(?s)  internalIDToNameTable:.*?  externalObjects:",
                      "  internalIDToNameTable: []\n  externalObjects:", data)
        data = re.sub(r"(?s)    sprites:.*?\n    outline:", "    sprites: []\n    outline:", data)
        data = re.sub(r"(?s)    nameFileIdTable:.*?\n  mipmapLimitGroupName:",
                      "    nameFileIdTable: {}\n  mipmapLimitGroupName:", data)
        data = data.replace("textureCompression: 1", "textureCompression: 0")
    target.write_text(data, encoding="utf-8", newline="\n")


class Grid:
    def __init__(self, w, h):
        self.im = Image.new("RGBA", (w, h))
        self.pen = ImageDraw.Draw(self.im)

    def box(self, x, y, x2, y2, fill, edge=None, r=0):
        self.pen.rounded_rectangle((x, y, x2, y2), r, fill, edge)

    def oval(self, x, y, x2, y2, fill, edge=None):
        self.pen.ellipse((x, y, x2, y2), fill, edge)

    def line(self, color, *points):
        self.pen.line(points, fill=color)

    def point(self, x, y, color):
        self.pen.point((x, y), color)

    def shape(self, points, fill, edge=INK):
        self.pen.polygon(points, fill, edge)

    def leg(self, x, y, w=5):
        self.box(x, y, x+w, y+7, SHADE, INK, 1)
        self.box(x+1, y+2, x+2, y+5, WOOD)
        self.line(SEAM, (x+1, y+1), (x+w-1, y+1))

    def export(self, name):
        assert self.im.getbbox() == (0, 0, *self.im.size)
        # 천과 나무가 겹친 맨 바깥 한 칸도 같은 진갈색으로 닫는다.
        mask = self.im.getchannel("A")
        for y in range(self.im.height):
            for x in range(self.im.width):
                if not mask.getpixel((x, y)):
                    continue
                for u, v in ((x-1, y), (x+1, y), (x, y-1), (x, y+1)):
                    if not (0 <= u < self.im.width and 0 <= v < self.im.height) or not mask.getpixel((u, v)):
                        self.point(x, y, INK)
                        break
        px = self.im.resize((self.im.width*2, self.im.height*2), Image.Resampling.NEAREST)
        meta(OUT / (name + ".png.meta"), DECOR / "bench_log.png.meta")
        px.save(OUT / (name + ".png"))
        print(name, *px.size)


def bed():
    g = Grid(56, 43)
    for x in (2, 48):
        g.leg(x, 35)
    g.box(0, 2, 7, 37, WOOD, INK, 2)
    g.box(1, 3, 2, 34, OAK)
    g.box(0, 0, 7, 5, OAK, INK, 2)
    g.line(LIGHT, (2, 1), (5, 1))
    g.box(2, 28, 54, 38, SHADE, INK, 2)
    g.box(3, 32, 53, 35, WOOD)
    g.line(OAK, (6, 33), (17, 33))
    g.line(SHADE, (11, 34), (15, 34))
    g.line(OAK, (32, 35), (43, 35))
    g.box(4, 6, 53, 31, LINEN, INK, 4)
    g.box(5, 7, 52, 27, CREAM, None, 3)
    g.box(6, 8, 22, 25, FOLD, None, 3)
    g.box(6, 6, 21, 23, LINEN, SEAM, 4)
    g.box(7, 7, 20, 20, MILK, None, 3)
    g.line(CREAM, (8, 10), (10, 12), (8, 11))
    g.line(CREAM, (8, 18), (11, 17))
    g.line(CREAM, (16, 10), (15, 11))
    g.line(CREAM, (15, 17), (16, 18))
    g.line("#ffffff", (10, 8), (16, 8))
    g.box(18, 4, 53, 33, MOSS, INK, 3)
    g.box(19, 5, 52, 27, SAGE, None, 2)
    g.line(MINT, (22, 5), (49, 5))
    for x in (27, 39, 50):
        g.line(MINT, (x, 6), (x, 25))
        g.line(PINE, (x, 28), (x, 32))
    for y in (9, 22):
        g.line(MINT, (26, y), (51, y))
    for x in (33, 45):
        for y in (12, 19):
            g.point(x, y, CREAM)
        g.line(CREAM, (x-3, 16), (x, 13), (x+3, 16), (x, 19), (x-3, 16))
        g.box(x-1, 15, x+1, 17, MOSS, None, 1)
        g.point(x, 16, LIGHT)
    g.line(MINT, (26, 26), (51, 26))
    g.line(SAGE, (26, 30), (51, 30))
    g.box(17, 4, 25, 33, LINEN, SEAM, 2)
    g.box(18, 5, 24, 27, CREAM, None, 1)
    g.line(MILK, (19, 5), (23, 5))
    g.line(OAK, (22, 5), (22, 32))
    g.line(LIGHT, (19, 29), (23, 29))
    for x in (0, 48):
        g.box(x, 26, x+7, 38, WOOD, INK, 2)
        g.box(x+1, 28, x+2, 36, OAK)
        g.box(x, 25, x+7, 30, OAK, INK, 2)
        g.line(LIGHT, (x+2, 26), (x+5, 26))
        g.box(x+3, 33, x+4, 34, SEAM)
    g.export("bed")


def bookshelf():
    g = Grid(44, 53)
    for x in (2, 36):
        g.leg(x, 45)
    g.box(1, 3, 42, 49, WOOD, INK, 1)
    g.box(4, 6, 39, 37, SEAM, INK)
    for x in (2, 40):
        g.line(OAK, (x, 7), (x, 45))
    g.box(0, 0, 43, 7, SHADE, INK, 2)
    g.box(1, 1, 42, 4, OAK, None, 1)
    g.line(HONEY, (3, 1), (40, 1))
    g.line(LIGHT, (5, 1), (14, 1))
    g.line(WOOD, (11, 3), (20, 3))
    g.line(WOOD, (31, 2), (35, 2))

    def book(x, bottom, w, h, color, shine):
        top = bottom-h+1
        g.box(x, top, x+w-1, bottom, color)
        g.line(shine, (x, top), (x+w-1, top))
        g.line(shine, (x, top+1), (x, bottom-1))
        if h >= 9:
            g.line(LINEN, (x+1, top+2), (x+w-1, top+2))
            g.line(FOLD, (x, bottom-1), (x+w-1, bottom-1))

    for data in [(6, 20, 4, 11, RED, PEACH), (11, 20, 3, 9, OAK, HONEY),
                 (15, 20, 4, 10, MOSS, SAGE), (20, 20, 3, 12, BLUE, SKY),
                 (18, 34, 3, 9, WOOD, HONEY), (22, 34, 4, 10, RED, PEACH),
                 (27, 34, 3, 8, MOSS, MINT), (31, 34, 4, 11, BLUE, SKY),
                 (36, 34, 2, 10, OAK, LIGHT)]:
        book(*data)
    for y, x, color in ((32, 6, MOSS), (29, 7, RED), (26, 6, OAK)):
        g.box(x, y, x+9, y+2, color)
        g.line(CREAM, (x+1, y+1), (x+8, y+1))
    g.box(29, 16, 35, 20, WOOD, SEAM, 1)
    g.box(28, 15, 36, 16, HONEY)
    for x, y, c in ((26, 11, MOSS), (33, 10, SAGE), (29, 9, MINT), (31, 12, MOSS)):
        g.oval(x, y, x+4, y+3, c)
    g.line(SAGE, (35, 13), (37, 13), (37, 17))
    g.line(MOSS, (37, 13), (37, 15))
    g.box(30, 17, 31, 19, OAK)
    for y in (21, 35, 46):
        g.box(2, y, 41, y+2, WOOD, SEAM)
        g.line(OAK, (3, y), (40, y))
    for x in (4, 22):
        g.box(x, 38, x+17, 45, WOOD, SEAM, 1)
        g.line(OAK, (x+2, 39), (x+15, 39))
        g.box(x+7, 40, x+10, 43, GOLD, SEAM, 1)
        g.point(x+8, 41, MILK)
    g.export("bookshelf")


def dining_table():
    g = Grid(45, 38)
    g.oval(12, 29, 32, 37, SHADE, INK)
    g.oval(14, 29, 30, 34, WOOD, SEAM)
    g.box(17, 21, 27, 32, SHADE, INK, 2)
    g.box(19, 25, 21, 31, WOOD)
    g.line(OAK, (20, 29), (20, 31))
    g.oval(0, 5, 44, 28, SHADE, INK)
    g.box(0, 12, 44, 17, SHADE, INK)
    g.oval(0, 3, 44, 26, WOOD, INK)
    g.oval(0, 0, 44, 23, HONEY, INK)
    g.oval(2, 1, 42, 21, "#e4b88a", WOOD)
    g.line(LIGHT, (16, 1), (28, 1))
    g.line(LIGHT, (10, 4), (14, 3), (17, 3))
    for x, y, w in ((4, 9, 7), (7, 15, 5), (30, 7, 4), (32, 13, 7), (29, 18, 5)):
        g.line(OAK, (x, y), (x+w, y))
    for y in range(1, 29):
        for x in range(16, 29):
            if y == 1 and x in (16, 28):
                continue
            if x in (16, 28) or y == 28:
                c = SEAM
            elif y in (21, 26) or x in (18, 26):
                c = RED if y < 23 else RUST
            elif y == 24 and x % 2 == 0:
                c = RED
            else:
                c = CREAM if y < 23 else LINEN
            g.point(x, y, c)
    g.oval(12, 9, 32, 17, LINEN, SEAM)
    g.oval(12, 8, 32, 15, MILK, SEAM)
    g.oval(15, 9, 29, 13, CREAM, OAK)
    g.oval(24, 4, 30, 9, CREAM, SEAM)
    g.oval(25, 5, 28, 8, LINEN, FOLD)
    g.box(17, 4, 26, 12, LINEN, SEAM, 3)
    g.box(18, 5, 24, 10, MILK, None, 2)
    g.oval(16, 2, 27, 7, MILK, SEAM)
    g.oval(18, 3, 25, 6, SHADE)
    g.line(HONEY, (19, 4), (21, 4))
    g.export("dining_table")


def bread_basket():
    g = Grid(30, 23)
    crust, toast, crumb = "#ac5327", "#ea973a", "#ffcd72"
    wicker, weave = "#744332", "#bf7950"
    g.oval(0, 7, 29, 18, SEAM, INK)
    # 바게트의 칼집은 밝은 속살과 구운 껍질을 한 칸씩 맞댄다.
    g.shape([(2, 4), (2, 2), (4, 0), (7, 0), (17, 10), (16, 14), (12, 15)], crust)
    g.shape([(3, 4), (3, 2), (5, 1), (6, 1), (15, 10), (12, 13)], toast, None)
    g.line(crumb, (3, 4), (3, 2), (6, 1), (13, 8))
    g.line(crumb, (4, 4), (6, 2), (13, 9))
    g.line(MILK, (4, 2), (5, 1))
    for x, y in ((5, 4), (8, 7), (11, 10)):
        g.line(crust, (x, y), (x+2, y-2))
        g.line(MILK, (x+1, y), (x+2, y-1))
    g.oval(13, 3, 27, 15, crust, INK)
    g.oval(14, 4, 26, 10, toast)
    g.oval(15, 4, 25, 8, crumb)
    for x in (17, 21):
        g.line(crust, (x, 6), (x+2, 8))
        g.line(MILK, (x+1, 5), (x+3, 7))
    g.oval(6, 7, 18, 16, crust, INK)
    g.oval(7, 8, 17, 13, toast)
    g.oval(9, 8, 15, 11, crumb)
    g.line(MILK, (10, 11), (12, 9), (14, 11))
    g.line(crust, (10, 12), (12, 10), (14, 12))
    # 바구니 안쪽과 밑단은 빵보다 어둡게 둔다.
    g.shape([(0, 12), (29, 12), (27, 19), (24, 22), (5, 22), (2, 19)], wicker)
    for y in (15, 17, 19):
        for x in range(4 + (y // 2 % 2) * 2, 26, 4):
            g.line(weave, (x, y), (x+2, y))
    g.line(SEAM, (5, 21), (24, 21))
    g.box(0, 11, 29, 14, SHADE, INK, 1)
    g.line("#d79460", (2, 12), (27, 12))
    g.box(17, 11, 25, 18, CREAM, SEAM, 1)
    for x in (19, 23):
        g.line(PEACH, (x, 12), (x, 17))
    for y in (13, 16):
        g.line(PEACH, (18, y), (24, y))
        for x in (19, 23):
            g.point(x, y, RED)
    g.export("bread_basket")


def fishbowl():
    g = Grid(32, 31)
    g.box(6, 25, 25, 30, WOOD, INK, 2)
    g.line(HONEY, (8, 28), (23, 28))
    g.oval(0, 2, 31, 28, "#b7ddda", INK)
    g.oval(2, 5, 29, 27, "#438d93")
    g.oval(2, 6, 29, 23, "#5fbbb9")
    g.oval(4, 5, 27, 10, "#97dad0")
    g.line("#e1fff2", (6, 9), (11, 10), (21, 10))
    g.oval(5, 0, 26, 6, "#e2f2e4", INK)
    g.oval(7, 1, 24, 4, SKY, BLUE)
    g.line(MILK, (11, 1), (18, 1))
    g.oval(7, 23, 24, 26, LINEN)
    g.line("#a3d3cd", (11, 27), (20, 27))
    for x, y in ((7, 23), (14, 24), (17, 23), (21, 24)):
        g.box(x, y, x+2, y+1, OAK)
    for x, y in ((9, 17), (6, 19), (12, 20), (23, 19)):
        g.line(PINE, (x, y), (x-1, y+2), (x, 23))
        g.line(SAGE, (x+1, y), (x, y+2), (x+1, 23))
    g.shape([(23, 16), (27, 13), (26, 16), (27, 19)], PEACH, RUST)
    g.oval(12, 12, 23, 19, "#f79950", RUST)
    g.line(GOLD, (15, 13), (19, 13), (21, 15))
    g.line(CREAM, (18, 13), (17, 15), (18, 18))
    g.box(14, 15, 15, 16, INK, None, 1)
    g.point(14, 15, MILK)
    g.point(11, 14, MILK)
    g.oval(8, 11, 10, 13, None, "#cdf8e7")
    g.line("#ffffff", (4, 10), (3, 12), (3, 15))
    g.line("#e2f5ec", (28, 18), (27, 21))
    g.export("fishbowl")


def teapot():
    g = Grid(31, 23)
    g.oval(19, 5, 30, 19, OAK, INK)
    g.oval(21, 8, 28, 16, (0, 0, 0, 0), INK)
    g.line(LIGHT, (25, 6), (28, 8))
    g.shape([(0, 6), (5, 6), (7, 10), (12, 11), (9, 18), (5, 15), (3, 10), (0, 8)], LINEN)
    g.line(CREAM, (2, 7), (4, 7), (6, 12), (9, 14))
    g.line(MOSS, (1, 7), (4, 7))
    g.box(10, 19, 22, 22, MOSS, INK, 1)
    g.oval(6, 4, 25, 21, LINEN, INK)
    g.oval(7, 5, 23, 18, CREAM)
    g.line(MILK, (10, 9), (9, 10), (9, 12))
    g.line(SAGE, (8, 15), (10, 16), (21, 16), (23, 15))
    g.line(MOSS, (8, 16), (10, 17), (21, 17), (23, 16))
    g.box(14, 10, 18, 14, PEACH, None, 2)
    g.box(15, 11, 17, 13, RED, None, 1)
    g.point(16, 12, GOLD)
    g.oval(9, 2, 22, 7, MOSS, INK)
    g.line(MINT, (11, 4), (13, 3), (18, 3))
    g.box(14, 0, 17, 3, OAK, INK, 1)
    g.point(15, 1, LIGHT)
    g.export("teapot")


def watering_can():
    g = Grid(35, 23)
    g.oval(25, 5, 34, 19, MOSS, INK)
    g.oval(26, 8, 32, 16, (0, 0, 0, 0), INK)
    g.oval(13, 0, 27, 14, SAGE, INK)
    g.oval(15, 2, 25, 12, (0, 0, 0, 0), INK)
    g.shape([(3, 7), (5, 5), (15, 13), (14, 20), (9, 16)], MOSS)
    g.line(MINT, (5, 7), (14, 15))
    g.shape([(0, 7), (0, 5), (4, 1), (6, 1), (7, 4), (4, 8)], HONEY)
    g.line(WOOD, (2, 6), (5, 3))
    g.box(12, 8, 28, 22, MOSS, INK, 2)
    g.box(14, 9, 24, 20, SAGE)
    g.oval(11, 6, 29, 11, MINT, INK)
    g.oval(14, 7, 26, 9, PINE)
    g.line(CREAM, (13, 8), (16, 7))
    g.line(MINT, (14, 12), (14, 18))
    g.line(PINE, (13, 19), (27, 19))
    g.line(MINT, (14, 20), (25, 20))
    g.box(18, 14, 22, 15, MILK)
    g.box(19, 12, 20, 17, CREAM)
    g.box(19, 14, 20, 15, GOLD)
    g.export("watering_can")


if __name__ == "__main__":
    meta(OUT.with_suffix(".meta"), DECOR.with_suffix(".meta"))
    bed()
    bookshelf()
    dining_table()
    bread_basket()
    fishbowl()
    teapot()
    watering_can()
