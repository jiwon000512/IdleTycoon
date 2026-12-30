"""밀밭 원본 칸 무늬. python3 -B make_wheatfield.py [--check] (표준 라이브러리).
위에서 아래로 한 칸 2×2px. PPU 80, 스케일 1, 피벗 아래 가운데.
두둑 1.8×1.2, 수문 1×1, 포대와 빵 0.7×0.7. 수로는 수문 뒤에 배치.
"""
import argparse
from pathlib import Path
import re
import struct
from uuid import NAMESPACE_URL, uuid5
import zlib

OUT = Path(__file__).resolve().parents[1]
INK = "342020"
WHITE = "fffef5"
# 농장 이삭, 제분소 나무, 빵집 구움색. 칸마다 한 색으로만 채운다.
GRAIN = dict(k=INK, w=WHITE, c="fff3bc", h="f0d890", g="f0b547",
             m="cc9030", s="9c6024", b="69371f")


class Grid:
    """양 끝을 포함하는 칸 좌표. 투명한 칸은 None."""
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.rows = [[None] * w for _ in range(h)]

    def bar(self, x, y, end, color):
        assert 0 <= x <= end < self.w and 0 <= y < self.h, (x, y, end)
        self.rows[y][x:end+1] = [color] * (end-x+1)

    def box(self, x, y, end, bottom, color, cuts=()):
        # 위아래 모서리에서 행마다 걷어낼 칸 수
        for j in range(y, bottom+1):
            i = min(j-y, bottom-j)
            inset = cuts[i] if i < len(cuts) else 0
            self.bar(x+inset, j, end-inset, color)

    def stamp(self, x, y, rows, palette, flip=False):
        width = max(map(len, rows))
        for j, row in enumerate(rows, y):
            for i, ch in enumerate(row):
                if ch != ".":
                    u = x + (width-1-i if flip else i)
                    self.bar(u, j, u, palette[ch])

    def rim(self, color=INK):
        # 네 방향에만 한 칸을 두른다. 안쪽 그늘은 유지한다.
        source = [row[:] for row in self.rows]
        for y, row in enumerate(source):
            for x, v in enumerate(row):
                if v is None:
                    continue
                assert 0 < x < self.w-1 and 0 < y < self.h-1, (x, y)
                for i, j in ((x-1, y), (x+1, y), (x, y-1), (x, y+1)):
                    if source[j][i] is None:
                        self.rows[j][i] = color
        return self


# 흙의 앞면, 그늘, 윗면, 양지, 돌, 밝은 모래
DRY = ("76422f", "97583b", "ba8053", "d49a66", "e7b880", "ffe0a0")
DAMP = ("4e2c25", "663827", "87492e", "a96039", "c98954", "e9ab6e")
# 같은 자리의 움푹한 씨앗 자리 → 새싹 뿌리 → 밀대. 홀수 이랑에 한 포기 더 둔다.
ROOTS = (
    ((10, 17), (23, 16), (36, 18), (49, 16), (62, 17)),
    ((16, 28), (29, 27), (42, 28), (55, 27)),
    ((10, 38), (23, 39), (36, 37), (49, 39), (62, 38)),
)


def earth(dry):
    g = Grid(72, 48)
    deep, shade, soil, light, pebble, sand = DRY if dry else DAMP
    # 양 귀가 무딘 흙덩이. 이랑 끝을 한두 칸씩 어긋나게 한다.
    ends = ([8, 4, 3, 2, 2, 1] + [0]*6 + [1, 1, 2, 1] + [0]*9
            + [1, 2, 1] + [0]*11 + [1, 1, 2, 3, 4, 7, 10])
    for y, a in enumerate(ends, 1):
        b = ends[min(len(ends)-1, y)] if 6 < y < 36 else a
        g.bar(1+a, y, 70-b, deep)
        if y <= 43:
            g.bar(2+a, y, 69-b, shade)
        if y <= 40:
            g.bar(3+a, y, 68-b, soil)
    # 세 줄의 둔덕과 고랑. 뒤쪽도 앞과 같은 폭.
    for j, (y, bottom) in enumerate(((3, 17), (18, 28), (29, 40))):
        g.box(4, y, 67, bottom, shade, (4, 1))
        g.box(4, y, 67, bottom-2, soil, (4, 1))
        g.bar(9-j, y, 62+j, light)
        for a, n in ((5, 7), (17, 4), (30, 8), (43, 8), (57, 9)):
            g.bar(a+j, y+1, a+n, light)
        for a, n in ((8, 6), (23, 8), (38, 5), (51, 10)):
            g.bar(a+j, bottom, a+n, deep)
    for x, y, n in ((5, 41, 8), (19, 42, 5), (32, 41, 8), (47, 42, 3), (57, 41, 8)):
        g.bar(x, y, x+n, soil)
        g.bar(x+2, y+1, x+n, shade)
        g.bar(x+2, y+2, x+3, deep)
    for x, n in ((11, 5), (22, 7), (33, 2), (38, 6), (50, 6)):
        g.bar(x, 44, x+n, shade)
        g.bar(x+1, 45, x+2, shade)
    # 2~4칸 단위의 흙 부스러기. 상태를 바꿔도 같은 돌이 남는다.
    for x, y in ((6, 6), (18, 2), (39, 5), (52, 3), (62, 7), (3, 19),
                 (22, 21), (35, 25), (59, 21), (65, 26), (14, 31),
                 (30, 34), (44, 31), (56, 36), (5, 39), (25, 40), (50, 40)):
        g.stamp(x, y, ["aa..l", "ss"], dict(a=light, s=shade, l=pebble))
    for x, y in ((12, 4), (32, 2), (64, 13), (6, 24), (60, 30), (16, 39), (41, 41)):
        g.stamp(x, y, [".pa", "appl", ".ss"], dict(p=pebble, a=sand, l=light, s=shade))
    return g.rim()


def drought(g):
    # 갈래가 다른 균열. 가벼운 쪽에만 밝은 흙 단면을 남긴다.
    fault = ["...a..", "....ab", "....aab.....a", ".....ab...aa", "....aa..aa",
             "....aaaa", "..aaaab", "aa...aab", "......ab", ".......aa", ".........a"]
    cracks = dict(a=DRY[0], b=DRY[4])
    for x, y, flip in ((4, 4, False), (29, 5, True), (51, 5, False),
                       (14, 18, True), (39, 17, False), (5, 29, False),
                       (26, 29, False), (51, 29, True)):
        g.stamp(x, y, fault, cracks, flip)
    wilt = ["....hhg", "...gs.gms", ".ggms..ms", "gs.ms...s", "s...m..ggm",
            "....s.m..s", "....sm", "..bbbsbb"]
    for x, y, flip in ((20, 8, False), (44, 7, True), (6, 18, True),
                       (30, 19, False), (54, 18, False), (19, 31, True), (43, 31, False)):
        g.stamp(x, y, wilt, dict(GRAIN, g="e3ae49", h="ffe99a", m="83522b",
                                 s="693d27", b="75402b"), flip)


SEED = [".bbb...h", "b..bb.chg", "bhgbb.gms", ".gmbbbsb", "..ssbbb"]
LEAVES = [
    "........lhh", "........Lll", "hll....Lmmd", "lLll..Lmmd", ".Lmmm.Lmd",
    "..ddmmmd", "....dMd", ".....md", ".....md",
]
LEAF_COLORS = dict(h="e7f7a2", l="b7db59", L="91bc42", M="aace43",
                   m="62933b", d="355a33")
# 양쪽에 엇갈린 낟알과 줄기. 맨 아래 이랑까지 이삭이 이어진다.
EAR = [
    ".......h", "....h.ch", "....g.hg..g", "...chmm..hg", "....ggschgm",
    "...h.sgmms", "...chgmsch", "....ggmhgm", ".....smms",
    "..g...gs..hg", "..hg..gs.gm", "...gm.gsmm", "....mgmgm", ".....sgs", "......ms",
]


def bed(state):
    g = earth(state == "dry")
    if state == "dry":
        drought(g)
        return g
    for j, row in enumerate(ROOTS):
        for i, (x, y) in enumerate(row):
            flip = (i + 2*j) % 3 == 1
            g.stamp(x-5, y-2, ["..sssss", "sdddddddds", ".sdssddss", "...lll"],
                    dict(s=DAMP[1], d=DAMP[0], l=DAMP[3]))
            if state == "sown":
                g.stamp(x-4, y-5, SEED, dict(GRAIN, b=DAMP[0]), flip)
            elif state == "green":
                leaves = LEAVES[1:] if (i+j) % 3 == 2 else LEAVES
                g.stamp(x-5, y-len(leaves), leaves, LEAF_COLORS, flip)
                if (i+j) % 3 == 0:
                    g.stamp(x-1, y-8, ["h", "Ll", "Lm", ".d"], LEAF_COLORS)
            else:
                # 첫 줄 이삭도 두둑 실루엣 안에 둔다.
                g.stamp(x-6, y-15, EAR, GRAIN, flip)
    return g



# 제분소 취수구의 나무와 푸른 쇠띠
SEAM, BARK, WOOD, OAK, HONEY, LIGHT = "603124", "874629", "ab5c35", "c67b40", "f0ab63", "ffdc92"
IRON, STEEL, GLINT = "34424a", "537582", "94b5b0"
BRASS = dict(k=SEAM, a="e49834", h="ffd16a", w=WHITE, s="a75728")


def bolt(g, x, y):
    g.stamp(x, y, [".kk.", "kwhk", "khak", ".ks."], BRASS)


def gate(opened):
    g = Grid(40, 40)
    # 들어 올린 판의 위쪽은 들보 뒤에 숨고 밑은 투명하게 비운다.
    bottom = 25 if opened else 37
    g.box(7, 13, 32, bottom, SEAM)
    for j, y in enumerate(range(14, bottom, 6)):
        g.box(8, y, 31, y+4, WOOD)
        g.box(9, y, 30, y+2, OAK)
        g.bar(10, y, 29, HONEY)
        for a, b in ((11, 16), (22, 26)):
            g.bar(a+j%2, y+2, b-1, WOOD)
        g.bar(14+j, y+4, 18+j, BARK)
    for x in (9, 27):
        g.box(x, 14, x+3, bottom-1, SEAM)
        g.box(x+1, 14, x+2, bottom-2, STEEL)
        g.bar(x+1, bottom-3, x+2, GLINT)
        for y in (15, bottom-5):
            bolt(g, x, y)
    # 물방울 문장은 마지막 두 장에 붙어 문짝과 함께 올라간다.
    g.stamp(15, bottom-10, [
        "..kkkkkk", ".kllllllk", "klttvvttlk", "klttvvttlk", "kltfwvatlk",
        "klfwvvvalk", "klfvvvaalk", "kmtvaaatmk", ".kmmmmmmk", "..kkkkkk",
    ], dict(k=SEAM, l=LIGHT, m="dc9137", t="244b54", a="398995", f="adf6ea", v="66d9d7", w=WHITE))
    if not opened:
        g.bar(7, 38, 32, BARK)
    # 좌우 문기둥, 쇠띠와 돌받침
    for x in (2, 32):
        g.box(x, 11, x+5, 36, SEAM)
        g.box(x+1, 13, x+4, 33, WOOD)
        g.box(x+1, 15, x+2, 32, OAK)
        g.box(x+1, 18, x+1, 26, HONEY)
        g.box(x+3, 21, x+3, 29, BARK)
        for y in (15, 28):
            g.box(x-1, y, x+6, y+4, IRON, (1,))
            g.box(x, y+1, x+5, y+3, STEEL)
            g.bar(x, y+1, x+5, GLINT)
            g.bar(x+1, y+1, x+2, WHITE)
            g.bar(x+2, y+3, x+3, IRON)
        g.box(x-1, 33, x+6, 38, "74605a", (1,))
        g.box(x-1, 33, x+6, 36, "ab9380", (1,))
        g.bar(x, 33, x+5, "dfc7a5")
        g.bar(x, 34, x+2, "f9e3c2")
        g.bar(x+4, 36, x+5, "897266")
    # 윗보와 양 끝 못
    g.box(1, 8, 38, 14, SEAM, (1,))
    g.box(1, 8, 38, 12, OAK, (1,))
    g.bar(2, 8, 37, LIGHT)
    g.bar(4, 8, 11, WHITE)
    g.bar(2, 13, 37, BARK)
    g.bar(9, 11, 13, WOOD)
    g.bar(25, 10, 29, HONEY)
    for x in (3, 33):
        bolt(g, x, 9)
    # 나사축과 붉은 손잡이
    g.box(17, 2, 22, 10, IRON)
    for y in range(4, 9):
        g.bar(18, y, 21, GLINT if y % 2 else STEEL)
    g.box(9, 2, 30, 3, STEEL)
    g.bar(10, 2, 29, GLINT)
    for x in (8, 26):
        g.box(x, 1, x+5, 4, "983e2d", (1,))
        g.box(x, 1, x+5, 3, "d85d3f", (1,))
        g.bar(x+1, 1, x+4, "ffac72")
        g.bar(x+1, 1, x+2, WHITE)
    g.stamp(17, 1, [".hhhh.", "hwwhaa", "ahhaas", ".asss."], BRASS)
    g.box(15, 8, 24, 14, IRON, (1,))
    g.box(16, 9, 23, 13, STEEL)
    g.bar(16, 9, 23, GLINT)
    bolt(g, 18, 10)
    return g.rim()


def flour(soft):
    g = Grid(28, 28)
    # 밝은 면포는 잔꽃, 황마 포대는 밀 이삭. 접힌 천 위에 열린 입구가 겹친다.
    if soft:
        shadow, fold, cloth, shine = "aa7a58", "dfbb90", "f8e4bf", "fff7e1"
        dark, dye, pale = "295553", "458e87", "a0d8c2"
    else:
        shadow, fold, cloth, shine = "824829", "bc7542", "e19c5b", "f8ca83"
        dark, dye, pale = "81332c", "bb4e32", "fc9a56"
    g.box(2, 8, 25, 26, shadow, (4, 2, 1))
    g.box(2, 9, 25, 24, fold, (5, 2, 1))
    g.box(3, 10, 23, 23, cloth, (4, 2, 1))
    g.box(4, 12, 6, 20, shine, (1,))
    for x, flip in ((1, False), (22, True)):
        g.stamp(x, 19, ["..sf", "..fc", ".fcc", "ffccs", "fcfs", "sfs"],
                dict(f=fold, s=shadow, c=cloth), flip)
    g.bar(9, 24, 16, fold)
    g.bar(14, 25, 20, shadow)
    # 포대 앞의 무늬와 가로 띠
    g.box(3, 14, 24, 16, dark)
    g.box(4, 14, 23, 15, dye)
    g.bar(5, 14, 21, pale)
    g.box(8, 12, 19, 22, dark, (3, 1, 1))
    g.box(9, 12, 18, 21, dye, (3, 1))
    if soft:
        g.stamp(10, 13, ["...ww", "..wwww", "ww.ww.ww", "wwwggwww",
                         "cwwgmwwc", "..cwwc", ".wwwwww", ".cc..cc"],
                dict(w=WHITE, c="d0f4dc", g="ffe18a", m="ed983e"))
    else:
        g.stamp(10, 13, ["....ch", ".ch.hg", ".hgh..c", "..mgchg", "ch.hgm",
                         ".ghg..h", "...ghhg", "...gm", "...g"], GRAIN)
    # 두 번 접은 입구와 수북한 가루
    g.box(2, 4, 25, 12, SEAM, (6, 3, 1))
    g.box(2, 3, 25, 11, fold, (6, 2, 1))
    g.box(3, 3, 24, 10, shine, (5, 2, 1))
    g.box(4, 4, 23, 9, shadow, (4, 1))
    g.bar(8, 10, 19, cloth)
    g.bar(6, 10, 10, WHITE)
    g.stamp(5, 1, [
        ".......hhhh", ".....hhwwwwh", "....hwwwwwwwhh", "..hhwwwwwwwhhhh",
        ".hwwwwwwwwhhhhlhh", "hwwwwwwwhhhhlllhhh", "hhwwwwwhhhhhlllhhl", "..hhhhhhhhhhllll",
    ], dict(w=WHITE, h="fff3cf", l="efd59b") if soft
        else dict(w="ffdd8b", h="f1b851", l="d28638"))
    if not soft:
        for x, y in ((9, 5), (12, 2), (17, 4), (14, 6), (19, 6), (6, 6)):
            g.stamp(x, y, ["ch", ".s"], GRAIN)
    else:
        g.bar(8, 6, 11, "fff3cf")
    return g.rim()


# 우윳빛 속살과 꿀빛 껍질, 진하게 구운 꼬임의 접힌 면
BAKED = dict(k="6b321e", b="984323", s="c55e24", o="e48933",
             g="ffb745", h="ffda83", c="fff2bd", w=WHITE)


def cloud_loaf():
    g = Grid(28, 28)
    # 멀리 보이는 세 봉우리. 윗면에 얇게 남은 덧가루.
    for x, y in ((1, 4), (15, 4), (8, 1)):
        g.stamp(x, y, [
            "...ggggg", "..ghhhhgg", ".ghwwhhggo", "ghwwhhgggoo",
            "ghhhgggggoo", "ghgggggggoo", "ggggggoooos", "oooooooossb",
            "sooooosssbb", ".ssssssbbb",
        ], BAKED)
    g.bar(26, 8, 26, BAKED["o"])
    g.bar(26, 9, 26, BAKED["s"])
    # 모서리가 둥근 식빵. 단면의 윗선에도 같은 세 봉우리가 이어진다.
    g.box(2, 12, 25, 26, BAKED["b"], (3, 1))
    g.box(3, 12, 24, 25, BAKED["s"], (2, 1))
    g.box(3, 12, 23, 24, BAKED["o"], (2,))
    g.stamp(1, 7, [
        "..........sssss",
        "....sss.ssoooooss..sss",
        "..ssoossosghhhgosssgooss",
        ".soggggoohccccchoogggggos",
        "soghchhghccccccchghhhchgos",
        "oghcccccccccccccccccccchgo",
        "ohccccccccccccccccccccccho",
        ".hcccccccccccccccccccccch",
        "..hcccccccccccccccccccch",
    ], dict(BAKED, c="fff2d1", h="ffdb94"))
    g.box(4, 14, 23, 23, "ffdc9d", (1,))
    g.box(4, 13, 22, 22, "fff2d1", (1,))
    for x, y in ((6, 15), (7, 20), (20, 14), (18, 21), (21, 19), (10, 12)):
        g.bar(x, y, x, "eeb874")
    # 꽃 모양 속살
    g.stamp(9, 13, [
        "....gg", "...ghhg", ".gg.hh.gg", "ghhhgghhhg", "ghhgooghhg",
        ".gggooggg", "..ghgghg", ".ghhgghhg", "..gg..gg",
    ], dict(BAKED, h="ffcb68", g="ef943d", o="b95728"))
    return g.rim()


def twist():
    g = Grid(28, 28)
    # 양끝의 뿔은 안쪽으로 감고, 가운데 손잡이 자리는 투명하게 둔다.
    for flip in (False, True):
        for x, y, pattern in (
            (2, 18, [
                "ssbb", "oggosb", "ohgggsb", ".ghhggos", ".sogggosb", "..ssoooos",
                "...bbsssss", ".....bbbbb", "........bb",
            ]),
            (1, 12, [
                "...ssb", "..oghggs", ".oghghhgs", ".ghghhhggs", "ghghgggosb",
                "ghhgggosb", "ghgggosb", "ogggosb", "soossbb", ".sbb",
            ]),
            (2, 6, [
                "....soog", "...ohhhhgb", "..ghwwhhgos", ".ghwhhhggos", ".hhggggggos",
                "ogggggoossb", "sgoooossbb", "soossbbb", ".sbb",
            ]),
            (5, 3, [
                "...gggg", "..ghhhhhg", ".ghwwcccho", "ghhhhhhggos", "ogggggggoos",
                ".soooosssb", "..bbssbb",
            ]),
        ):
            g.stamp(28-x-max(map(len, pattern)) if flip else x, y, pattern, BAKED, flip)
    # 가운데 겹친 띠. 반죽이 겹친 자리에 짙은 구움색을 남긴다.
    g.stamp(7, 1, [
        "....gggggg", "..gghhhhhggs", ".ghhwwhhggogs", "ghwwhhhggoshho",
        "ghhhhggooshwhg", "ogggoossshwhgo", "ssoossbghchhgo", ".bbbgghhchggo",
        ".shhwwwhhggos", "..oghhhhggos", "...oggggoos", "...sgoooss",
        "...bsssssb",
    ], BAKED)
    return g.rim()

def make_sprites():
    sprites = {"bed_" + s: bed(s) for s in ("dry", "sown", "green", "gold")}
    sprites.update(gate_closed=gate(False), gate_open=gate(True),
                   flour_soft=flour(True), flour_rough=flour(False),
                   cloud_loaf=cloud_loaf(), twist=twist())
    return sprites


def validate(sprites):
    # 밭은 윤곽과 발끝, 수문은 양 기둥과 수로의 빈자리를 대조한다.
    def mask(g):
        return [[v is not None for v in row] for row in g.rows]

    for name, g in sprites.items():
        if name.startswith("bed_"):
            assert mask(g) == mask(sprites["bed_dry"]), name
        assert all(any(row) for row in g.rows), name
        assert all(any(column) for column in zip(*g.rows)), name
        for y, row in enumerate(g.rows):
            for x, ink in enumerate(row):
                if ink and ink != INK:
                    assert 0 < x < g.w-1 and 0 < y < g.h-1, name
                    assert all((row[x-1], row[x+1], g.rows[y-1][x], g.rows[y+1][x])), name
    for y, (shut, lifted) in enumerate(zip(sprites["gate_closed"].rows, sprites["gate_open"].rows)):
        assert shut[:8] == lifted[:8] and shut[32:] == lifted[32:]
        if y >= 27:
            assert all(shut[10:30]) and not any(lifted[10:30])


def png(grid):
    """칸을 그대로 2×2 RGBA로 기록한다. 필터와 중간 알파는 없다."""
    def chunk(tag, data):
        return (struct.pack(">I", len(data)) + tag + data
                + struct.pack(">I", zlib.crc32(tag + data)))

    pixels = {v: bytes.fromhex(v + "ff") if v else bytes(4)
              for row in grid.rows for v in row}
    raw = b"".join((b"\0" + b"".join(pixels[v]*2 for v in row))*2 for row in grid.rows)
    header = struct.pack(">IIBBBBB", grid.w*2, grid.h*2, 8, 6, 0, 0, 0)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header)
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def meta(path, template, check):
    # 제자리에 메타가 있으면 다시 쓰지 않는다.
    guid = uuid5(NAMESPACE_URL, "ZooTycoon/Sprites/Wheatfield/" + path.name).hex
    if not path.exists() and not check:
        text = re.sub(r"(?m)^guid: .*", "guid: " + guid, template.read_text(encoding="utf-8"))
        path.write_text(text, encoding="utf-8", newline="\n")
    settings = path.read_text(encoding="utf-8")
    assert f"guid: {guid}" in settings, path
    if path == OUT.with_suffix(".meta"):
        assert "folderAsset: yes" in settings
        return
    fields = {line.strip() for line in settings.splitlines()}
    for field in ("spritePixelsToUnits: 80", "spriteMode: 1", "filterMode: 0",
                  "spritePivot: {x: 0.5, y: 0}", "enableMipMap: 0", "textureType: 8"):
        assert field in fields, (path, field)
    assert set(re.findall(r"textureCompression: (\d+)", settings)) == {"0"}, path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="저장 없이 PNG와 메타를 확인")
    check = parser.parse_args().check
    sprites = make_sprites()
    validate(sprites)
    sample = OUT.parent / "Stories"
    meta(OUT.with_suffix(".meta"), sample.with_suffix(".meta"), check)
    for name, grid in sprites.items():
        path = OUT / (name + ".png")
        meta(path.with_suffix(".png.meta"), sample / "bank_bucket.png.meta", check)
        data = png(grid)
        if not check and (not path.exists() or path.read_bytes() != data):
            path.write_bytes(data)
        assert path.read_bytes() == data, path
        print(name, grid.w*2, grid.h*2)


if __name__ == "__main__":
    main()
