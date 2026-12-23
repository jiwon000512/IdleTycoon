"""설계 82 광장 그림 간판. Python 3 + Pillow. 38×26칸, 한 칸 2px, 아래 가운데."""
from pathlib import Path
import re
from uuid import uuid4

from PIL import Image, ImageColor, ImageDraw

OUT = Path(__file__).resolve().parents[1]
SIZE = (38, 26)
COLORS = dict(
    k="342020", s="56302a", b="754032", o="a25b3c", a="d88b4b", h="f8bf78",
    w="fffef6", c="fff1bf", t="ebcc98", g="ffd65c", y="f1a137", u="bb602b",
    r="e8463c", R="ae3035", p="ff8b69", P="ffc19c", e="fff1da",
    D="214335", F="40804c", M="78b84e", L="bada64", U="e5f699",
    B="344269", V="52689b", A="86abcb", H="c6ddec", S="8995a4", W="d7e0db",
    n="246980", m="28afd4", l="6fe4ef", f="c6fcf8",
)
C = {key: ImageColor.getrgb("#" + value) for key, value in COLORS.items()}


def meta(target, template):
    # 이미 임포트된 간판은 재생성해도 참조를 유지한다.
    if not target.exists():
        data = template.read_text(encoding="utf-8")
        data = re.sub(r"(?m)^guid: .*", "guid: " + uuid4().hex, data)
        target.write_text(data, encoding="utf-8", newline="\n")


class Grid:
    def __init__(self):
        self.im = Image.new("RGBA", SIZE)
        self.pen = ImageDraw.Draw(self.im)

    def stamp(self, x, y, pattern):
        for j, row in enumerate(pattern.split("/"), y):
            for i, ch in enumerate(row, x):
                if ch != ".":
                    self.pen.point((i, j), C[ch])

    def line(self, color, *pts, width=1):
        self.pen.line(pts, C[color], width)

    def box(self, color, x, y, right, bottom, radius=0):
        self.pen.rounded_rectangle((x, y, right, bottom), radius, C[color])

    def oval(self, color, x, y, right, bottom):
        self.pen.ellipse((x, y, right, bottom), C[color])

    def mount(self, icon):
        # 배경과 맞닿는 상하좌우 한 칸만 진갈색으로 감싼다.
        mask = icon.im.getchannel("A")
        for x, y in ((1, 0), (0, 1), (-1, 0), (0, -1)):
            self.im.paste(C["k"], (x, y, x+SIZE[0], y+SIZE[1]), mask)
        self.im.alpha_composite(icon.im)


def board():
    g = Grid()
    # 깎인 모서리, 위쪽 빛받이와 도톰한 아랫단
    for y in range(5, 26):
        x = max(0, 9-y, y-21)
        g.line("k", (x, y), (37-x, y))
        if 5 < y < 25:
            shade = {6: "#e59b5c", 7: "#b66c42", 8: "#814327",
                     14: "#552c24", 15: "#8f5032", 22: "#985636",
                     23: "#54281f", 24: "#693527"}.get(y, "#713a2a")
            g.pen.line((x+1, y, 36-x, y), shade)
    g.line("h", (5, 6), (13, 6))
    for x in (1, 36):
        g.line("o", (x, 9), (x, 21))
    for x, y, n in ((3, 10, 5), (6, 11, 5), (28, 9, 5), (26, 18, 5), (3, 20, 6), (31, 20, 3)):
        g.pen.line((x, y, x+n, y), "#87472e")
    for x in (2, 32):
        g.stamp(x, 12, ".kk./kwhk/kaok/.kk.")
    return g


def farm(g):
    # 휘어진 줄기와 양쪽으로 벌어진 잎
    g.line("y", (13, 21), (18, 13), (24, 4), width=2)
    g.stamp(6, 9, "LLL/ULMML/.LLMMMF/.LMLLMMF/..FMMMLMF/...FFMMMLF/.....FFFFM")
    g.stamp(15, 13, ".........LLLLL/......LLLMMML/....ULMMMMLF/..LLMLLLMMF/.LMMMLMMFF/MMLMMFFF/FFFF")
    # 비스듬한 밀알을 줄기 양옆으로 엇갈려 붙인다.
    g.stamp(21, 1, "...ggg/.gcwwg/cggggy/ggyyu/yyu")
    for x, y in ((18, 2), (15, 6), (12, 10)):
        g.stamp(x, y, ".c/cgy/wggu/cgyu/.yyu/..u")
        g.stamp(x+3, y+4, "..cgggy/.cwwggy/gggyyu/yyuu")


def bakery(g):
    # 부풀어 오른 윗면과 갈색으로 구워진 가장자리
    g.oval("u", 9, 9, 28, 20)
    g.oval("y", 10, 9, 27, 18)
    g.oval("h", 11, 9, 26, 15)
    for x, y in ((12, 11), (17, 9), (22, 10)):
        g.stamp(x, y, "..co/.cco/ccu/tu")
    g.line("w", (12, 11), (13, 11))
    g.line("a", (14, 19), (23, 19))
    g.stamp(12, 15, "c.c...e.....cc/.h........c")
    for x in (15, 21):
        g.stamp(x, 1, ".e/w/e/.t")


def fishing(g):
    # 한 줄에 매달린 찌와 은빛 바늘
    g.line("W", (14, 8), (14, 4), (17, 1), (23, 1), (26, 4), (26, 10))
    g.stamp(24, 8, ".WWW/.WkW/.SWS/..WS/..WS/..WS/..WS/..WS/..WS")
    g.stamp(20, 13, ".w....S/wwW...S/wwWW..S/Ww...wS/.ww.wWS/.WwwWS/..SHS")
    g.stamp(8, 4, ".....yy/.....cc/.....yy/...prrrr/..prrrrrR/.pwwrrrrRR/pwwrrrrrrRR/"
            "prrrrrrrrRR/rrrrrrrrRRR/wwwwwwwwwww/wwwwwwwwweH/.weeeeeeHH/..eeeeeHH/...HHHSS/"
            "....SSS/.....h/.....y/.....s")


def restaurant(g):
    # 젓가락 두 짝과 푸른 테를 두른 접시
    for x, y in ((27, 1), (31, 3)):
        g.line("a", (x, y+1), (x-15, y+10))
        g.line("c", (x, y), (x-15, y+9))
    g.oval("V", 6, 11, 31, 21)
    g.oval("H", 6, 10, 31, 19)
    g.oval("w", 7, 10, 30, 18)
    g.oval("V", 9, 11, 28, 17)
    g.oval("H", 10, 12, 27, 16)
    g.stamp(7, 6, "..L...L/..LM.LM/LLLMLM/.LMMFMM/..MFF")
    for x, y in ((9, 10), (15, 8), (21, 9)):
        g.stamp(x, y, "..kkkkk/.kPPePPk/kpppeppk/kppeppRk/kreprrRk/krrerrRk/.kRRRRk/..kkkk")
    g.stamp(16, 19, "ffffff")


def tasks(g):
    g.box("t", 10, 3, 26, 21, 2)
    g.box("e", 10, 3, 25, 19, 1)
    g.stamp(14, 1, "...ggg/..gkkkg/.ggggggg/hccccccch/ooooooooo")
    # 크고 굵은 초록 체크
    check = Grid()
    check.line("F", (11, 12), (16, 17), (28, 5), width=4)
    check.line("M", (11, 11), (16, 16), (28, 4), width=2)
    g.mount(check)


def village(g):
    g.box("h", 8, 9, 29, 21, 3)
    g.box("a", 8, 17, 29, 21, 2)
    g.stamp(23, 1, "RRRRR/ppprR/.rRR/.rRR/.rRR/.rRR")
    # 잔디 지붕의 처마와 둥근 널문
    g.oval("F", 6, 3, 31, 15)
    g.oval("M", 7, 3, 30, 13)
    g.oval("L", 10, 3, 27, 10)
    g.line("U", (13, 5), (17, 4), (21, 4))
    g.stamp(10, 2, "U...L/LL.LM/.MLM/..F")
    g.stamp(25, 7, ".w./wgw/.w")
    g.oval("k", 11, 9, 24, 22)
    g.oval("a", 12, 10, 23, 21)
    g.oval("o", 13, 11, 22, 20)
    for x in (15, 18, 21):
        g.line("s", (x, 12), (x, 19))
    g.stamp(19, 15, "kgk/kwg/kkk")
    g.stamp(25, 14, "kkkk/kcck/kggk/kkkk")


def plaza(g):
    # 두 단의 돌 수반과 양쪽으로 휘어지는 물줄기
    g.box("S", 16, 10, 21, 18, 1)
    g.line("W", (17, 11), (17, 17))
    g.oval("S", 6, 14, 31, 21)
    g.oval("W", 6, 13, 31, 19)
    g.oval("n", 8, 14, 29, 18)
    g.oval("l", 9, 15, 28, 18)
    g.line("w", (14, 19), (23, 19))
    g.oval("S", 12, 8, 25, 13)
    g.oval("W", 12, 8, 25, 11)
    g.oval("l", 13, 8, 24, 10)
    for flip in (False, True):
        for x, y, dx in ((18, 9, 6), (15, 10, 6)):
            arc = [(x, y), (x-2, y-4), (x-4, y-4), (x-dx, y-2), (x-dx, y+1)]
            if y == 10:
                arc = [(x, y), (x-3, y), (x-dx, 13), (x-dx, 16)]
            if flip:
                arc = [(37-a, b) for a, b in arc]
            g.line("m", *arc, width=2)
            g.line("f", *arc)
    g.stamp(17, 1, ".ff/fwwl/fllm/.lm/.fl/.fl/.lm/.lm/.lm")
    g.stamp(6, 9, "f.......................f/.l....................l")
    g.stamp(12, 15, "w...ww....w")


def book(g):
    # 펼친 책의 양쪽 페이지와 오른쪽의 주홍 책갈피
    g.box("B", 6, 6, 31, 21, 2)
    g.box("V", 7, 6, 30, 20, 1)
    for flip in (False, True):
        for x, top in enumerate((5, 4, 3, 3, 3, 3, 3, 3, 4, 4, 5)):
            xx = 30-x if flip else 7+x
            g.line("t", (xx, top), (xx, top+14))
            g.line("e", (xx, top), (xx, top+12))
            g.line("w", (xx, top), (xx, top+1))
    g.line("a", (18, 6), (18, 19))
    g.line("t", (19, 6), (19, 19))
    g.stamp(9, 7, "....FF/..FLMF/.FLMFF/FMFMF./FFMF/DF")
    g.stamp(23, 3, "prrrR/prrrR/prrrR/prrrR/prrrR/prrrR/prrrR/prrrR/pr.rR/r...R")


def hill(g):
    # 높이가 다른 두 설산 앞의 솔나무
    for x, y, half, face, side in ((25, 5, 7, "A", "V"), (14, 2, 9, "n", "B")):
        top = Grid()
        for row in range(21-y):
            radius = min(half, (row+1)*2//3)
            top.line(face, (x-radius, y+row), (x+radius, y+row))
            top.line(side, (x+row//4, y+row), (x+radius, y+row))
        top.stamp(x-4, y, "....w/...www/...wwH/..wwwHH/.wwwwHHH/.ww.w.HH/w...H...H")
        g.mount(top)
    g.line("a", (20, 16), (20, 21), width=2)
    pine = Grid()
    for i in range(3):
        y = 9+3*i
        for row in range(4+i):
            pine.line("M", (20-row, y+row), (20+row, y+row))
            pine.line("F", (20, y+row), (20+row, y+row))
        pine.line("L", (20, y), (18, y+2))
    g.mount(pine)


def merchant(g):
    # 줄무늬 차양과 두 칸의 과일 상자
    for x in (9, 27):
        g.box("a", x, 8, x+1, 19)
    g.box("o", 8, 16, 29, 21, 1)
    g.line("h", (8, 17), (29, 17))
    g.line("s", (19, 17), (19, 21))
    for x in (10, 21):
        g.line("a", (x, 19), (x+6, 19))
    for x, y in ((10, 13), (14, 12), (17, 13)):
        g.stamp(x, y, "..L/.prr/prrrR/.rrR")
    g.stamp(21, 11, "...M.L/..MLM/.gggMg/ggcgggg/yygygyy")
    for i in range(6):
        x = 7+i*4
        fill, edge, shine = ("r", "R", "p") if i%2 == 0 else ("e", "t", "w")
        g.box(fill, x, 3, x+3, 9)
        g.line(shine, (x, 3), (x+3, 3))
        g.box(edge, x, 9, x+3, 10)
        g.line(edge, (x+1, 11), (x+2, 11))
    g.line("a", (9, 2), (28, 2))
    g.line("h", (11, 1), (26, 1))


def export(icon):
    sign = board()
    drawing = Grid()
    icon(drawing)
    left, top, right, bottom = drawing.im.getbbox()
    assert left >= 1 and top >= 1 and right < SIZE[0] and bottom < SIZE[1], icon.__name__
    sign.mount(drawing)
    tile = sign.im.resize((76, 52), Image.Resampling.NEAREST)
    path = OUT / (icon.__name__ + ".png")
    meta(path.with_suffix(".png.meta"), OUT.parent / "Riverside/iris.png.meta")
    if path.exists():
        with Image.open(path) as old:
            if old.mode == tile.mode and old.size == tile.size and old.tobytes() == tile.tobytes():
                return
    tile.save(path)
    print(path.name, *tile.size)


def post():
    # 판자 뒤로 윗부분 12칸을 가린다. 바로 아래에 두 번 감은 밧줄과 세로 나뭇결.
    rows = (
        "...kkkk...", "..khtthk..", ".khtaathk.", ".kaahhaok.",
        ".kobbbobk.", ".khaaobsk.", ".khaooobk.", ".kaaobobk.",
        ".kaoobobk.", ".kaoaoobk.", ".khaoobsk.", ".kaaooobk.",
        ".koobbbsk.", ".kssskkkk.", "kkkttcctak", "kccthaobbk",
        "kaobbtctak", "kctthaobkk", ".kbbssssk.", ".kaaooobk.",
        ".khaoobsk.", ".kaooobsk.", "..kbbbsk..", "...kkkk...",
    )
    assert len(rows) == 24 and all(len(row) == 10 for row in rows)
    g = Grid()
    g.stamp(0, 0, "/".join(rows))
    tile = g.im.crop((0, 0, 10, 24)).resize((20, 48), Image.Resampling.NEAREST)
    path = OUT / "post.png"
    meta(path.with_suffix(".png.meta"), OUT / "farm.png.meta")
    tile.save(path)
    print(path.name, *tile.size)


def portrait():
    # 집 문 옆 명패. 주민 얼굴은 게임에서 미색 속판 가운데에 얹는다.
    frame = Image.new("RGBA", (28, 28))
    pen = ImageDraw.Draw(frame)
    pen.rounded_rectangle((0, 0, 27, 27), 5, C["k"])
    pen.rounded_rectangle((1, 1, 26, 26), 4, C["b"])
    pen.rounded_rectangle((1, 1, 26, 25), 4, C["o"])
    pen.rounded_rectangle((1, 1, 26, 24), 4, C["a"])
    pen.line((4, 1, 12, 1), C["h"])
    pen.line((5, 1, 7, 1), C["c"])
    pen.line((17, 2, 21, 2), C["o"])
    pen.line((1, 6, 1, 9), C["h"])
    pen.line((2, 14, 2, 18), C["o"])
    pen.line((25, 7, 25, 12), C["o"])
    pen.line((26, 17, 26, 22), C["o"])
    pen.line((9, 25, 14, 25), C["b"])
    pen.rounded_rectangle((3, 3, 24, 24), 2, C["s"])
    pen.rounded_rectangle((4, 4, 23, 23), 1, C["e"])

    tile = frame.resize((56, 56), Image.Resampling.NEAREST)
    path = OUT / "portrait.png"
    target = path.with_suffix(".png.meta")
    if not target.exists():
        data = (OUT / "village.png.meta").read_text(encoding="utf-8")
        data = re.sub(r"(?m)^guid: .*", "guid: " + uuid4().hex, data)
        data = data.replace("spritePivot: {x: 0.5, y: 0}", "spritePivot: {x: 0.5, y: 0.5}")
        data = re.sub(r"(?m) +$", "", data)
        target.write_text(data, encoding="utf-8", newline="\n")
    tile.save(path)
    print(path.name, *tile.size)


if __name__ == "__main__":
    meta(OUT.with_suffix(".meta"), OUT.parent / "Riverside.meta")
    for mark in (farm, bakery, fishing, restaurant, tasks, village, plaza, book, hill, merchant):
        export(mark)
    post()
    portrait()
