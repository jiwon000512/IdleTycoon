"""냇물 마을 원본 도트. Python 3 + Pillow로 실행하면 Plaza에 14장을 만든다.
도안은 왼쪽 위부터 2px 단위. 출력은 PPU 80, Point, 아래 가운데 피벗.
아래 가운데 기준 부착점(px, 위가 +y)
잎배 발 (0,20), 무역선 발 (0,22), 발판 (0,24), 등불 빛 (0,47)
굴집 아래 계단 (-8,10), 문턱 (-8,22), 굴뚝 구멍 (+46,157)
샘머리는 냇물 상단에서 0.42 유닛 아래에 둔다. 아래 물길은 108px.
가판대 피벗은 행상 발보다 12px 뒤에, 디딤돌 피벗은 길 중심보다 20px 아래에 둔다.
"""
from pathlib import Path

from PIL import Image, ImageColor, ImageDraw

OUT = Path(__file__).resolve().parent.parent
INK, SEAM, WHITE = '#342020', '#59352b', '#fcfcf4'
BARK, WOOD, OAK, HONEY, SAND = '#794b39', '#a46849', '#c4895c', '#dfa66d', '#f7cf92'
DEEP, FERN, MOSS, LIME, BUD = '#42573b', '#63814c', '#8ba65c', '#adbf72', '#d7e490'
RUST, RED, PEACH = '#904939', '#c76a50', '#ee9671'
SLATE, ROCK, CLAY, CHALK = '#655356', '#89797a', '#b4a59c', '#deceb8'
GOLD, LIGHT, CREAM = '#f0aa55', '#ffdc83', '#fff5c3'


class Dots:
    def __init__(self, w, h):
        self.im = Image.new('RGBA', (w, h))
        self.d = ImageDraw.Draw(self.im)

    def band(self, color, y, *rows):
        """한 줄씩 좌우 끝 칸을 포함해 칠한다."""
        for j, (a, b) in enumerate(rows, y):
            self.d.line((a, j, b, j), color)

    def stamp(self, x, y, rows, colors):
        for j, row in enumerate(rows.split('/'), y):
            for i, ch in enumerate(row, x):
                if ch != '.':
                    self.d.point((i, j), colors[ch])

    def outline(self):
        # 상하좌우 인접 칸만 사용해 곡선의 계단도 한 칸 두께로 유지한다.
        edge = Image.new('RGBA', self.im.size)
        mask = self.im.getchannel('A')
        ink = ImageColor.getrgb(INK)
        for x in range(self.im.width):
            for y in range(self.im.height):
                if self.im.getpixel((x, y))[:3] == ink:
                    mask.putpixel((x, y), 0)
        for dx, dy in ((0, -1), (0, 1), (-1, 0), (1, 0)):
            edge.paste(INK, (dx, dy, dx+self.im.width, dy+self.im.height), mask)
        edge.alpha_composite(self.im)
        return edge


def leaf_boat():
    g = Dots(54, 26)
    d = g.d
    # 줄기와 양쪽 잎귀
    g.stamp(24, 0, '....kkkkk/...klmmmlk/..klmfkkmlk/.klmfk..kfk/.klmfk...k/kmlfk/kmlfk',
            dict(k=INK, f=FERN, m=MOSS, l=LIME))
    g.band(FERN, 4, (9, 17), (6, 20), (4, 23))
    g.band(FERN, 4, (36, 43), (33, 46), (30, 48))
    g.band(FERN, 7, (3, 49), (2, 50), (1, 51), (1, 52), (1, 52), (2, 51),
           (2, 51), (3, 50), (4, 49), (6, 47), (8, 45), (10, 43), (13, 40),
           (16, 37), (20, 33), (23, 30), (25, 28), (26, 27))
    # 안쪽의 얕게 팬 자리
    for flip in (False, True):
        def half(color, y, *rows):
            g.band(color, y, *((53-b, 53-a) if flip else (a, b) for a, b in rows))

        half(LIME, 4, (9, 17), (6, 20), (4, 23), (3, 25), (2, 9), (2, 6), (2, 5))
        half(FERN, 6, (10, 17), (7, 21), (6, 25), (5, 26))
        half(MOSS, 8, (12, 18), (8, 22), (6, 26), (4, 26), (4, 26), (5, 26),
             (6, 26), (8, 26), (11, 26), (14, 26), (17, 26), (20, 26), (24, 26))
        half(LIME, 10, (11, 16), (8, 19), (7, 21), (9, 26), (11, 26),
             (14, 26), (17, 26), (20, 26), (23, 26))
        # 가운데 잎맥에서 양쪽으로 작은 잎맥이 뻗는다.
        half(LIME, 9, (17, 19), (19, 21), (21, 23), (23, 25))
        half(MOSS, 12, (13, 15), (16, 17), (18, 19), (20, 21), (22, 23), (24, 25))
        half(BUD, 13, (14, 15), (16, 17), (18, 19), (20, 21), (22, 23), (24, 25))
        half(DEEP, 10, (3, 3), (4, 4), (5, 6), (7, 8), (9, 10),
             (11, 13), (14, 16), (17, 19), (20, 22), (23, 24), (25, 26))
        half(LIME, 8, (2, 3), (1, 3), (1, 2), (1, 3), (2, 4), (3, 6),
             (4, 8), (6, 10), (8, 13), (10, 16), (13, 19), (16, 22), (20, 24),
             (23, 26), (25, 26))
        half('#e3e799', 9, (2, 2), (2, 2), (3, 3), (4, 4), (5, 6), (7, 8),
             (9, 10), (11, 13), (14, 16), (17, 19), (20, 22), (23, 24))
        half(MOSS, 14, (4, 4), (5, 6), (7, 8), (9, 10), (12, 13), (15, 16),
             (18, 20), (22, 23), (24, 25))
    d.rectangle((26, 8, 27, 20), MOSS)
    d.line((26, 9, 26, 22), '#e3e799')
    d.line((27, 18, 27, 23), LIME)
    g.band(WHITE, 5, (10, 14), (7, 9))
    g.band(WHITE, 13, (5, 5), (6, 7))
    g.stamp(8, 10, '.ww./wlbm/.mff', dict(w=WHITE, b=BUD, l=LIME, m=MOSS, f=FERN))
    g.stamp(39, 9, '.ww./wllf/.bff', dict(w=WHITE, b=BUD, l=LIME, f=FERN))
    return g.outline()


def trader_boat():
    g = Dots(64, 32)
    d = g.d
    # 나무 선체, 청록 띠와 뱃머리
    hull = [(1, 12), (3, 19), (5, 22), (9, 25), (14, 27), (24, 29),
            (29, 30), (34, 30), (39, 29), (49, 27), (54, 25), (58, 22), (60, 19), (62, 12)]
    d.polygon(hull, BARK)
    for flip in (False, True):
        def stripe(y, color):
            pts = [(1, y), (2, y+2), (5, y+5), (9, y+7), (14, y+9), (24, y+11), (31, y+12)]
            d.polygon([(63-x if flip else x, v) for x, v in pts+[(31, 11), (1, 11)]], color)

        for start, color in ((17, WOOD), (16, SEAM), (15, '#457977'), (14, '#76aaa0'), (12, SEAM)):
            stripe(start, color)
    d.ellipse((1, 4, 62, 23), SEAM)
    d.ellipse((2, 5, 61, 22), HONEY)
    d.ellipse((4, 7, 59, 20), SEAM)
    d.ellipse((5, 8, 58, 20), BARK)
    d.ellipse((7, 10, 56, 20), WOOD)
    d.rounded_rectangle((12, 9, 51, 12), 1, OAK, SEAM)
    d.line((14, 10, 49, 10), HONEY)
    g.band(SAND, 10, (19, 26))
    g.band(BARK, 14, (6, 57))
    for x, y, n in ((18, 15, 4), (24, 19, 3), (33, 16, 4), (41, 13, 6)):
        d.line((x, y, x+n, y), OAK)
    g.band(BARK, 18, (14, 49))
    g.band(SAND, 21, (18, 45), (24, 39))
    g.band(WHITE, 6, (23, 32))
    # 수평으로 두른 띠와 뱃머리 고정 못
    for x, y in ((8, 18), (17, 20), (45, 20), (54, 18)):
        g.stamp(x, y, 'ss/wb', dict(b=BARK, s=SAND, w=HONEY))
    g.stamp(27, 19, '.kkkkkkkk./kttttttttk/khhhwwhhhk/.kwwhhbbk./.kwwhhbbk./..kwhhbk../'
            '..kwhhbk../..kwhhbk../...khbk.../...khbk.../...khbk.../....kk....',
            dict(k=SEAM, t=SAND, h=WOOD, b=BARK, w=HONEY))
    g.stamp(29, 22, '.kkkk./kgwwgk/khkkgk/khkkhk/.khhk./..kk',
            dict(k=SEAM, h=OAK, g=GOLD, w=CREAM))
    # 왼쪽의 보자기 매듭과 오른쪽의 끈으로 묶은 짐
    g.stamp(2, 0,
            '...kkk...kkk/...kppkkkprk/....krrprrk/.....krrrk/....kgggggk/...kppprrrrk/..kpwwprrprrk/'
            '.kpwprprrrprrk/.kpprprrrrprekk/kpprrrrrrrrreek/kprrrrrrrrreeek/kprrrrrrrrreeek/'
            'kprrrrrrrrreeek/.krrrrrrreeeek/.keerrrrreeeek/..keeeeeeeeek/...kkkkkkkkk',
            dict(k=INK, p=PEACH, e=RUST, r=RED, w=WHITE, g=SAND))
    g.stamp(49, 6, '..kkkkkkkkkk/.ksssggsssshk/khhhsggshhhhk/kwwwwggwwwwwk/kbbbbggbbbbbk/'
            'kooooggoooobk/kooooggoooobk/khhhhgghhhhwk/kooooggoooobk/kbbbbhhbbbbbk/.kkkkkkkkkkk',
            dict(k=INK, w=HONEY, s=SAND, g=CREAM, o=OAK, b=BARK, h=WOOD))
    return g.outline()


def sprig(g, x, y):
    g.stamp(x, y, '....a/..a.ba./a.abaa.b/aaabaaab/.baabab/..bbbb', dict(a=LIME, b=FERN))


def daisy(g, x, y, petals=CREAM):
    g.stamp(x, y, '..pp../..pp../ppggpp/ppbopp/..pp../..ss..',
            dict(p=petals, g=GOLD, b=RUST, o=OAK, s=FERN))


def turf():
    # 한 덩어리로 둥글게 덮인 이끼 지붕. 처마가 문 가운데를 살짝 감싼다.
    g = Dots(99, 82)
    d = g.d
    ridge = [(2, 42), (3, 34), (6, 29), (12, 22), (19, 17), (28, 13),
             (39, 10), (56, 10), (69, 13), (80, 18), (87, 24), (93, 31),
             (96, 40), (95, 47), (90, 48), (80, 39), (66, 36), (56, 31),
             (37, 31), (24, 37), (14, 42), (8, 47)]
    d.polygon(ridge, DEEP)
    scallops = [(2, 37, 13, 51), (9, 34, 20, 44), (16, 33, 24, 40),
                (22, 29, 36, 36), (30, 25, 43, 33), (41, 25, 53, 31),
                (49, 23, 62, 34), (59, 31, 68, 37), (66, 30, 79, 40),
                (76, 32, 86, 40), (83, 35, 94, 45), (88, 39, 96, 51)]
    for box in scallops:
        d.ellipse(box, DEEP)
    for drop, color in ((3, FERN), (7, MOSS)):
        d.polygon([(x, y-min(drop, max(0, y-18))) for x, y in ridge], color)
        for x, y, r, b in scallops:
            d.ellipse((x, y-drop, r, b-drop), color)

    # 햇빛이 닿는 둥근 이끼 덩이와 풀잎
    d.polygon([(6, 32), (13, 22), (20, 17), (31, 13), (42, 10), (55, 10),
               (66, 13), (77, 18), (84, 27), (77, 26), (60, 21), (45, 20),
               (32, 24), (22, 24), (15, 31)], LIME)
    for box in [(8, 24, 18, 33), (14, 21, 27, 28), (21, 16, 39, 26),
                (30, 12, 48, 22), (45, 15, 58, 24), (59, 14, 71, 25),
                (64, 18, 79, 29), (74, 20, 84, 26)]:
        d.ellipse(box, LIME)
    for x, y in [(6, 37), (25, 27), (55, 25), (87, 36)]:
        sprig(g, x, y)
    for x, y in [(17, 30), (34, 19), (69, 25), (81, 35)]:
        g.stamp(x, y, 'a...a/ab.ab/.bbb', dict(a=BUD, b=MOSS))
    g.stamp(50, 12, '...b/..ab..b/baab.ab/.babbb/..bbb', dict(a=BUD, b=MOSS))
    g.band(BUD, 11, (39, 50), (34, 44), (30, 37), (27, 33), (24, 29), (22, 25))
    g.band(WHITE, 12, (36, 41), (32, 36))
    g.stamp(79, 16, '...fk/...flk./.ffflk..ff/.klmlkkflk/..klmmllk/...flmlf',
            dict(k=DEEP, f=FERN, l=LIME, m=MOSS))
    g.stamp(33, 5, '..ff....dd/..flf..dlf/...flfdllf/ff.flfflf/.ffbfblf/...ffbf',
            dict(f=FERN, b=BUD, d=DEEP, l=LIME))
    daisy(g, 15, 21)
    daisy(g, 23, 18, '#ffe3b4')
    daisy(g, 58, 18)
    daisy(g, 82, 29, '#ffe3b4')
    g.band(FERN, 20, (66, 79), (65, 80), (67, 78))
    return g.outline()


def chimney(g):
    # 17칸 벽돌 굴뚝, 연기가 나올 중심 칸 (72, 3)
    d = g.d
    d.rectangle((66, 5, 78, 20), RED, INK)
    d.rectangle((75, 8, 77, 19), RUST)
    d.line((67, 9, 67, 19), PEACH)
    for y, x in ((8, 70), (12, 73), (16, 70)):
        d.line((67, y, 77, y), BARK)
        d.line((x, y, x, y+3), BARK)
        d.line((x+1, y+1, x+4, y+1), PEACH)
    d.rounded_rectangle((64, 0, 80, 8), 2, BARK, INK)
    d.rounded_rectangle((65, 1, 79, 6), 1, OAK)
    d.rounded_rectangle((65, 1, 79, 5), 2, HONEY)
    d.rounded_rectangle((67, 2, 77, 4), 1, SEAM)
    d.line((68, 2, 76, 2), INK)
    d.line((67, 1, 71, 1), WHITE)
    g.band(SAND, 5, (66, 70))
    g.stamp(64, 18, '..flf......fl/..flf...ffflf/.mffmmmfmlffm/mmlmmmmmmmlmm',
            dict(f=FERN, m=MOSS, l=LIME))


def door(g):
    d = g.d
    # 흙에 묻힌 둥근 나무 틀과 안으로 들어간 널문
    for r, color in ((21, SEAM), (20, BARK), (19, WOOD), (17, SEAM),
                     (16, INK), (15, BARK)):
        d.ellipse((45-r, 54-r, 45+r, 54+r), color)
    d.arc((26, 35, 64, 73), 180, 270, HONEY)
    d.arc((26, 35, 64, 73), 3, 90, BARK)
    for x, y in ((26, 49), (30, 41), (59, 40), (63, 50), (27, 59), (62, 61)):
        g.stamp(x, y, 'ss/bb', dict(s=SAND, b=BARK))
    d.ellipse((31, 41, 59, 68), OAK)
    d.arc((31, 41, 59, 68), 0, 140, WOOD, 2)
    for x, y, b in [(36, 43, 66), (42, 40, 68), (48, 40, 68), (54, 43, 66)]:
        d.line((x, y, x, b), BARK)
        d.line((x+1, y+1, x+1, b-2), HONEY)
    for x, y, n in [(34, 52, 4), (38, 58, 4), (40, 46, 3), (45, 54, 4), (46, 62, 2),
                    (51, 44, 5), (50, 61, 3), (57, 49, 3), (57, 58, 2), (39, 63, 1)]:
        d.line((x, y, x, y+n), WOOD)
    for y in (47, 59):
        g.stamp(30, y, '.kkkkkkk/kassbbbsk/kbbbbbbb/.kkkkkk',
                dict(k=SEAM, a=ROCK, s=CLAY, b=SLATE))
    g.stamp(49, 51, '..kkkk../.kbbbbk./kbgwwgbk/kbgllgbk/kboggobk/.kboobk./..kkkk..',
            dict(k=SEAM, b=BARK, w=WHITE, g=GOLD, l=LIGHT, o=WOOD))


def window(g):
    d = g.d
    for r, color in ((9, SEAM), (8, WOOD), (7, BARK), (6, GOLD), (5, LIGHT)):
        d.ellipse((77-r, 53-r, 77+r, 53+r), color)
    d.ellipse((73, 49, 81, 57), CREAM)
    d.arc((69, 45, 85, 61), 176, 265, HONEY)
    d.line((77, 47, 77, 59), BARK)
    d.line((71, 53, 83, 53), BARK)
    d.line((73, 50, 74, 50), WHITE)
    d.rounded_rectangle((68, 61, 86, 64), 1, BARK, INK)
    d.line((69, 62, 85, 62), HONEY)
    d.line((71, 62, 74, 62), SAND)


def bush(g, x, y):
    g.stamp(x, y, '.......kkk/..kkk.kllmk..kkk/.kllmkklmfkkkllmk/.kblmmkmmfkmlmmfk/..klmmfmffmmfffk/'
            'kkkffmmffflmffkkkk/klllmffmmmffkllmmk/.kllmmfmfflmmlmfk/..kffmffmfmmfffk/....kkkfffkkk/.......kkk',
            dict(k=INK, f=DEEP, m=FERN, l=MOSS, b=LIME))


def shore_home():
    g = Dots(99, 82)
    d = g.d
    # 흙담. 짙은 부분은 처마 안쪽이며 바닥 그림자는 없다.
    d.polygon([(4, 41), (16, 28), (46, 17), (84, 31), (94, 42), (94, 65),
               (90, 70), (79, 74), (62, 75), (27, 75), (10, 71), (4, 65)], BARK)
    d.ellipse((7, 23, 91, 74), WOOD)
    d.ellipse((11, 24, 88, 72), '#c18d63')
    d.rounded_rectangle((14, 34, 85, 68), 12, '#d7a675')
    d.polygon([(7, 48), (31, 27), (67, 28), (91, 44), (92, 57), (82, 44),
               (71, 43), (58, 37), (37, 36), (23, 43), (17, 47), (7, 58)], WOOD)
    for x, y, n in [(13, 52, 4), (19, 47, 3), (15, 55, 5), (8, 59, 6),
                    (22, 60, 3), (67, 43, 3), (87, 54, 3), (84, 57, 3), (65, 64, 4)]:
        d.line((x, y, x+n, y), WOOD)
        d.line((x, y-1, x+n-1, y-1), HONEY)
    g.im.alpha_composite(turf())
    chimney(g)
    door(g)
    window(g)
    # 양쪽 풀숲, 야생화, 낮은 돌
    bush(g, 3, 57)
    bush(g, 74, 61)
    bush(g, 80, 57)
    bush(g, 10, 62)
    daisy(g, 7, 57)
    daisy(g, 14, 60, PEACH)
    daisy(g, 21, 62)
    daisy(g, 86, 57)
    for x, y, w in [(1, 65, 10), (6, 68, 8), (85, 68, 8), (91, 66, 6)]:
        d.rounded_rectangle((x, y, x+w, y+5), 2, ROCK, INK)
        d.rounded_rectangle((x+1, y+1, x+w-2, y+3), 1, CLAY)
        d.line((x+2, y+1, x+4, y+1), CHALK)
    # 앞마당 돌계단은 위아래 폭이 같다.
    for y in (69, 75):
        d.rounded_rectangle((28, y, 62, y+6), 2, ROCK, INK)
        d.rounded_rectangle((29, y+1, 61, y+3), 1, CHALK)
        d.line((30, y+4, 60, y+4), CLAY)
        d.line((32, y+1, 41, y+1), WHITE)
        d.line((55, y+2, 58, y+2), CLAY)
        d.line((33, y+5, 36, y+5), SLATE)
    return g.outline()


def bollard(g, x, y):
    d = g.d
    d.rounded_rectangle((x, y+1, x+8, y+13), 2, BARK, INK)
    d.rectangle((x+1, y+3, x+5, y+11), WOOD)
    d.line((x+2, y+4, x+2, y+10), OAK)
    d.line((x+5, y+9, x+5, y+12), BARK)
    g.stamp(x, y, '..kkkkk./.ksshhhk/khswoohhk/khhwwwhbk/.kbooobk/..kkkkk',
            dict(k=INK, s=WHITE, h=HONEY, w=WOOD, o=OAK, b=BARK))
    g.stamp(x, y+6, 'khs....sk/kbbshssbk/kssbbbbhk/kbbssssbk/..bbbbb',
            dict(k=INK, s=SAND, h=HONEY, b=BARK))


def mooring():
    g = Dots(48, 31)
    d = g.d
    # 오른쪽 끝은 육지에 걸치고 왼쪽으로 배가 닿는다.
    d.rounded_rectangle((37, 22, 44, 29), 1, BARK, INK)
    d.line((39, 26, 39, 28), WOOD)
    d.rounded_rectangle((2, 13, 46, 27), 2, BARK)
    for i, y in enumerate((13, 17, 21)):
        d.rounded_rectangle((2, y, 46, y+4), 1, OAK, SEAM)
        d.line((4, y+1, 44, y+1), HONEY)
        d.line((3, y+3, 45, y+3), WOOD)
        for x in (5, 43):
            d.point((x, y+2), SEAM)
        start = (24, 16, 29)[i]
        d.line((start, y+2, start+6, y+2), WOOD)
        d.line((start-5, y+2, start-1, y+2), HONEY)
    g.band(SAND, 18, (10, 15))
    d.line((15, 26, 19, 26), SEAM)
    # 뒷줄의 늘어진 밧줄
    for dy, c in ((-1, INK), (2, SEAM), (1, OAK), (0, SAND)):
        d.line([(7, 4+dy), (14, 6+dy), (20, 7+dy), (26, 7+dy),
                (32, 6+dy), (39, 4+dy)], c)
    bollard(g, 2, 0)
    bollard(g, 35, 0)
    bollard(g, 1, 17)
    return g.outline()


def shore_lamp():
    g = Dots(20, 39)
    d = g.d
    # 둥근 목재 기둥과 밧줄
    d.rounded_rectangle((5, 21, 14, 37), 2, BARK)
    d.rectangle((6, 22, 11, 36), WOOD)
    d.line((7, 25, 7, 34), OAK)
    d.line((10, 31, 10, 34), BARK)
    d.rounded_rectangle((3, 34, 16, 37), 1, SEAM)
    d.line((4, 35, 15, 35), OAK)
    g.stamp(4, 25, 'kkk......kkk/khhkkkkkkshk/kbbshhhhssbk/khhsbbbbbbhk/kbbsshhhssbk/.kkbbbbbbkk',
            dict(k=INK, s=SAND, h=HONEY, b=BARK))
    # 유리 안의 불빛
    d.rounded_rectangle((2, 8, 17, 23), 2, SEAM)
    d.rectangle((3, 10, 16, 20), WOOD)
    d.rectangle((4, 10, 15, 20), GOLD)
    d.rounded_rectangle((5, 11, 14, 19), 2, LIGHT)
    d.rounded_rectangle((6, 12, 13, 18), 2, CREAM)
    g.band(WHITE, 12, (6, 8), (5, 6))
    for x in (3, 15):
        d.line((x, 15, x+1, 15), BARK)
    d.line((4, 22, 15, 22), OAK)
    d.line((5, 23, 14, 23), BARK)
    # 작은 청동 지붕
    g.stamp(1, 0, '.......kkkk/......kshhgk/......kgoogk/.......kbbk/.....kttllttk/...kttlmmmmdttk/'
            '..ktllmmmmmdddtk/.ktllmmmmmmddddtk/ktllmmmmmmmdddddtk/kttttttttttttttttk/.kkkkkkkkkkkkkkkk',
            dict(k=INK, s=WHITE, g=GOLD, h=HONEY, o=OAK, b=BARK,
                 t='#426065', m='#598786', l='#91b9a0', d='#42696a'))
    g.band(WHITE, 5, (7, 9))
    return g.outline()


# 광장 자갈샘과 같은 팔레트. 수직으로 떨어지며 공기가 섞이는 부분만 밝아진다.
POOL, WATER, JADE, AQUA, SURF, MINT, FOAM = (
    '#337f8a', '#398995', '#45949a', '#59a6ac', '#76c3c0', '#9addcd', '#c0f1df')
SPRAY = '#effff2'


def spring_fall(frame):
    g = Dots(54, 28)
    d = g.d
    # 양옆에 붙는 작은 바위. 물줄기는 54칸 너비로 끝까지 연결한다.
    d.rectangle((0, 2, 53, 21), AQUA)
    g.band(SEAM, 0, (4, 49))
    g.band(POOL, 1, (3, 50))
    g.band(WATER, 2, (3, 50))
    g.band(JADE, 3, (4, 50))
    for x, w, y, bottom, color in (
        (0, 4, 6, 19, JADE), (7, 3, 4, 17, SURF), (12, 2, 6, 16, JADE),
        (16, 5, 5, 18, SURF), (22, 2, 8, 21, JADE), (26, 2, 6, 21, SURF),
        (31, 3, 7, 19, JADE), (37, 4, 4, 18, SURF), (44, 2, 7, 21, JADE),
        (48, 2, 4, 15, SURF), (51, 3, 5, 19, JADE),
    ):
        d.rectangle((x, y, x+w-1, bottom), color)
        d.line((x, bottom, x, bottom+2), color)
    g.band(SURF, 3, (6, 47), (5, 48))
    g.band(MINT, 4, (7, 20), (19, 32))
    g.band(MINT, 4, (33, 48))
    g.band(FOAM, 4, (10, 15), (23, 26))
    g.band(FOAM, 4, (39, 44))
    # 4프레임 × 4칸의 주기로 줄기마다 길이가 다른 반사광이 내려간다.
    for x, phase, length, light in (
        (4, 9, 5, SURF), (8, 2, 7, MINT), (11, 13, 4, FOAM),
        (15, 4, 4, SURF), (18, 11, 7, MINT), (20, 8, 3, FOAM),
        (25, 1, 4, SURF), (27, 6, 6, MINT), (30, 13, 5, SURF),
        (35, 3, 8, SURF), (38, 7, 5, FOAM), (40, 15, 6, MINT),
        (43, 8, 3, MINT), (47, 0, 6, SURF), (50, 9, 3, MINT)
    ):
        for y in range(4, 20):
            t = (y - 4 - phase - 4*frame) % 16
            if t < length:
                d.point((x, y), light)
                if 1 <= t < length-2:
                    d.point((x+1, y), light)
                if t == length-1 and light == MINT:
                    d.point((x, y), FOAM)

    rocks = dict(k=INK, d=SLATE, r=ROCK, s=CLAY, h=CHALK, w=WHITE)
    g.stamp(0, 0, '..kkkkk./.khhsssk/kwhsssssk/ksssssrrk/krssrrrrk/krrrrrdk./kddrrdk../.kkkkk', rocks)
    g.stamp(0, 5, '.kkk./khssk/krsrrk/krrrdk/.kddk/..kk', rocks)
    g.stamp(45, 0, '....kkk/..kkhssk/.khwhsssk/.ksssssrk/kssrrrrrk/krrrddddk/.kddkkkk/..kk', rocks)
    g.stamp(48, 5, '..kkk/.khssk/ksssrk/krrrdk/.kddk/..kk', rocks)
    # 서로 다른 박자로 부풀고 꺼지는 포말, 아래로 번지는 잔물결
    lobes = [(0, 7, 1), (5, 13, 3), (12, 19, 0), (18, 24, 2),
             (22, 30, 1), (29, 34, 3), (33, 41, 0), (39, 48, 2), (46, 53, 3)]
    for dy, c in ((3, SURF), (2, MINT), (0, FOAM)):
        for i, (a, b, off) in enumerate(lobes):
            beat = (frame+off) % 4
            y = 18 + (0, -2, -1, 0)[beat] + (i % 3 == 0)
            bottom = 21 + (1, 0, 0, 1)[beat]
            d.ellipse((a, y+dy, b, bottom+dy), c)
            if dy == 0:
                d.ellipse((a+1, y, b-1, y+2), SPRAY)
                d.line((a+2, bottom, b-2, bottom), MINT)
    for x, offset in ((7, 1), (16, 2), (25, 3), (36, 1), (44, 0)):
        p = (frame+offset) % 4
        g.stamp(x, 19+p%2, ('.ww/www', 'www/..ww', '...w/.ww', '..w')[p], dict(w=SPRAY))
    for x, off in ((3, 0), (13, 2), (22, 1), (34, 0), (42, 3), (49, 2)):
        beat = (off+frame) % 4
        if beat < 3:
            d.point((x+beat, (16, 13, 15)[beat]), SPRAY)
            if beat == 0:
                d.point((x+1, 16), FOAM)
        wave = ('..mm', '.m..mmm/.mmm', 'mm....mm/..mmmm', '...mm')
        g.stamp(x-2, 24+beat, wave[beat], dict(m=FOAM if beat == 1 else SURF))
    return g.im


def motif(g, x, y, rows, colors, flip=False):
    """겹쳐 놓을 수 있는 한 칸 윤곽의 작은 도안. (x, y)는 윤곽을 포함한다."""
    lines = rows.split('/')
    part = Dots(max(map(len, lines))+2, len(lines)+2)
    part.stamp(1, 1, rows, colors)
    sprite = part.outline()
    if flip:
        sprite = sprite.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    g.im.alpha_composite(sprite, (x, y))


def boulder(g, x, y, size, flip=False):
    # 돌의 옆면은 짙게, 살짝 내려다본 윗면은 둥글고 넓게.
    stones = (
        '..hh../.hsss./ssrrrd/.rrdd',
        '...hhss../.hwwsssr./hsssssrrr/ssssrrrrr/rrrrrrrdd/.rrdddd',
        '....hhhhsss../..hhwwsssssrr/.hssssssssssrr/.sssssssssrrrr/sssssrrssrrrdr/'
        'ssrrrrrrrrrddr/rrrrrrrrrrrddd/rrrrdrrrrddddd/.dddddddddddd',
        '.......hhhhhsss/.....hhwwsssssrrr/...hhsssssssssssrr/..hsssssssssssssrrr/'
        '..sssssssssssssssrrr/.sssssssssssssssrrrr/.ssrrssssssssssrrrrrr/ssrrrsssssssrrrrrrrdr/'
        'srrrrssssssrrrrrrrddr/rrrrrrrrrrrrrrrrrrddr/rrrrrrrrrrrrrrrrrdddd/'
        'rrrrrrdrrrrrrrssrrddd/.rrrrrddrrrrrrrrrdddd/..rrrdddddrrrddddddd/...ddddddddddddddd',
    )
    motif(g, x, y, stones[size], dict(h=CHALK, s=CLAY, r=ROCK, w=WHITE, d=SLATE), flip)


def tuft(g, x, y, flip=False):
    motif(g, x, y, '.......l/......lm...l/..l...lm..lm/..ml.lmm.lmf/...ml.lmmlmm./'
          'll.mmfmmfmf/.lmlmfmmfmf/..mlmffmff/....fffff',
          dict(l=LIME, m=MOSS, f=FERN), flip)


def seedling(g, x, y):
    motif(g, x, y, '.......lll/......lbmm/lll..lmmf/lbbm.mff/.mmmfmf/..ffmf/....fm/....fm',
          dict(b=BUD, l=LIME, m=MOSS, f=FERN))


def blossom(g, x, y, petals, shade):
    motif(g, x, y, '..pp../..pp../ppggpp/psoosp/..pp../..ss..',
          dict(p=petals, s=shade, g=GOLD, o=OAK))


def bank_bloom():
    g = Dots(35, 20)
    tuft(g, 8, 1, True)
    tuft(g, 18, 4)
    bush(g, 1, 6)
    bush(g, 11, 8)
    g.band(DEEP, 16, (11, 13))
    blossom(g, 4, 4, CREAM, SAND)
    blossom(g, 13, 0, '#ffb396', RED)
    blossom(g, 19, 7, LIGHT, '#ed9859')
    g.stamp(12, 9, '.l..mlm/.ml.mm/..mfm/..fm', dict(l=LIME, m=MOSS, f=FERN))
    boulder(g, 23, 12, 1)
    boulder(g, 5, 14, 0, True)
    return g.outline()


def moss_cap(g, x, y, flip=False):
    motif(g, x, y,
          '......llllllm/....lllblllmmm/..llbblllllmmmf/.lllllllmmmmmmff/.llmmmllmmffmfffd/'
          'lmmmffmmfffdffddd/fmfffdffffd.dd..d/fffd..ddff......d/dfd.....dd/.d',
          dict(l=LIME, m=MOSS, f=FERN, d=DEEP, b=BUD), flip)


def moss_stone():
    g = Dots(45, 28)
    tuft(g, 7, 9, True)
    tuft(g, 30, 10)
    boulder(g, 14, 6, 3)
    moss_cap(g, 15, 4)
    seedling(g, 22, 0)
    boulder(g, 2, 14, 2)
    motif(g, 3, 13, '....lllm/..llbbllmm/.llllllmmmf/lmmmfmmmfff/mmfffffd..d/ffd...d',
          dict(l=LIME, m=MOSS, b=BUD, f=FERN, d=DEEP))
    g.band(SLATE, 23, (23, 33), (24, 29))
    boulder(g, 31, 17, 1, True)
    boulder(g, 14, 20, 1)
    boulder(g, 25, 22, 0, True)
    g.stamp(5, 15, '...bb/bb', dict(b=BUD))
    return g.outline()


def spring_head():
    g = Dots(72, 32)
    d = g.d
    # 밑변 좌우 각 9칸은 둑, 가운데 54칸은 냇물이다.
    d.rectangle((9, 14, 62, 31), WATER)
    # WaterPainter가 둑 바로 안쪽에 넣는 2px의 짙은 물빛
    for edge in (9, 62):
        d.line((edge, 25, edge, 31), '#1e485a')
    d.rectangle((9, 14, 62, 24), POOL)
    d.ellipse((13, 16, 58, 29), JADE)
    d.ellipse((20, 20, 51, 28), AQUA)
    d.polygon([(8, 13), (17, 7), (30, 5), (48, 6), (60, 9),
               (64, 15), (59, 21), (16, 21)], INK)
    # 샘 뒤의 젖은 바위, 좌우 이끼와 싹
    boulder(g, 25, 3, 3)
    tuft(g, 4, 8)
    tuft(g, 55, 7, True)
    boulder(g, 9, 5, 3)
    moss_cap(g, 10, 4)
    boulder(g, 40, 6, 3, True)
    moss_cap(g, 44, 5, True)
    seedling(g, 47, 0)
    blossom(g, 14, 3, CREAM, SAND)
    blossom(g, 55, 9, '#ffb396', RED)
    # 물이 솟는 가운데의 낮은 홈
    d.ellipse((23, 10, 48, 21), SLATE, INK)
    d.ellipse((24, 11, 47, 19), POOL)
    d.ellipse((26, 11, 45, 17), AQUA)
    d.ellipse((27, 12, 44, 16), SURF)
    g.band(MINT, 13, (28, 43), (26, 45))
    # 가장자리의 작은 돌을 앞에 겹친다.
    for x, y, size, flip in ((4, 13, 2, False), (15, 14, 2, True),
                              (42, 13, 2, False), (53, 15, 2, True)):
        boulder(g, x, y, size, flip)
    bush(g, 1, 12)
    tuft(g, 57, 13)
    boulder(g, 1, 19, 1)
    boulder(g, 60, 20, 1, True)
    boulder(g, 10, 22, 0, True)
    boulder(g, 54, 23, 0)
    blossom(g, 5, 12, LIGHT, '#ed9859')
    g.stamp(45, 15, '..bblll/blllllll./llmmmfmmf/mmfffdff/.dfd..d',
            dict(b=BUD, l=LIME, m=MOSS, f=FERN, d=DEEP))
    # 샘 위로 솟는 짧은 물줄기와 두 갈래로 갈라졌다 만나는 낙수
    g.stamp(25, 11,
            '...aammmssssssmmmaa/..assffffffmmffmsssa/.wmmsssssssmmsssssfsma/'
            'amsaasmmffffffmssaaasm/..aawfmsssssmasmfma/....fmssasmmmaassm/...amssaamsmmaassms/'
            '...smssaassmsaassmsa/..amsmaaasmasaaasmsa/..smssaasmmmaaasssma/'
            '.smmsaassmmmaaasssmsa/.smssaaasmmmaaaasssmsa',
            dict(w=WATER, a=AQUA, s=SURF, m=MINT, f=FOAM))
    g.stamp(27, 3,
            '........ff/.......fwwfa/....m..wffms...f/..mwwmmfmssm..mfma/.sfsffmmsasm..msfma/'
            '.maaasmssasmmmsasm/....asmsasasmmas..../....smmsasaaasm/....msasmsaassma/'
            '...ssaasmssassms/...sammmsmmmaass',
            dict(w=SPRAY, f=FOAM, m=MINT, s=SURF, a=WATER))
    g.stamp(30, 14, '...wwwwffm/..mf.....m/.mf......s/.f.......m/.m..ww...m/.m..fm...m/....m....mf',
            dict(w=SPRAY, f=FOAM, m=MINT, s=SURF))
    for x, y in ((25, 6), (41, 3), (31, 0)):
        g.stamp(x, y, '.w/wm/.s', dict(w=SPRAY, m=MINT, s=SURF))
    # 앞으로 퍼지는 흰 거품과 물결
    for dy, c in ((2, SURF), (1, MINT), (0, FOAM)):
        for x, y, w in ((22, 23, 7), (27, 21, 6), (31, 22, 7), (36, 21, 7), (42, 23, 7)):
            d.ellipse((x, y+dy, x+w, 25+dy), c)
    for x, y in ((24, 23), (28, 21), (33, 23), (39, 21), (44, 23)):
        g.stamp(x, y, '.ww./wwww', dict(w=SPRAY))
    waves = dict(m=MINT, f=FOAM, s=SURF, a=AQUA)
    for x, y, pattern in ((13, 25, '...ss..f/..mmmss'), (47, 25, 'fs..mmm/.ssmm'),
                          (21, 27, 'm....m/.mmms'), (41, 28, '.....m/.mmss'),
                          (29, 28, 's.....ss/.ssmmms'), (12, 29, 'a..s/.aa'),
                          (52, 29, '.s/aaa'), (24, 19, 'm/.f'), (46, 20, '.m/f')):
        g.stamp(x, y, pattern, waves)
    return g.im


# 유물 가판대의 청록 천과 반짝돌
PINE, TEAL, SEA, GLASS = '#285452', '#326f70', '#438e89', '#6db1a1'
GEM = dict(d='#337263', g='#499c8d', a='#72cdb2', m='#c5f2d4', w=WHITE)


def canopy(g):
    # 칸마다 폭이 일정한 천. 앞자락의 아랫단만 둥글게 늘어진다.
    d = g.d
    d.rounded_rectangle((2, 2, 93, 8), 2, WOOD, INK)
    d.line((4, 3, 91, 3), HONEY)
    for x in (2, 85):
        d.rounded_rectangle((x, 0, x+8, 7), 2, WOOD, INK)
        d.rounded_rectangle((x+1, 1, x+7, 4), 1, HONEY)
        d.line((x+2, 1, x+4, 1), WHITE)
        d.line((x+1, 5, x+7, 5), BARK)

    x = 1
    for i, width in enumerate((11, 11, 10, 7, 16, 7, 10, 11, 11)):
        top, light, shadow, trim = ((SEA, GLASS, TEAL, PINE) if i % 2 == 0
                                    else ('#efba6e', '#ffdc95', '#cf8650', '#945132'))
        right = x + width-1
        y = (6, 4, 4, 4, 3, 4, 4, 4, 6)[i]
        end = (17, 18, 18, 17, 19, 17, 18, 18, 17)[i]
        d.rectangle((x, y, right, 12), top)
        d.line((x, y, right, y), light)
        d.line((x, y+1, x, 12), light)
        d.line((right, y+1, right, 12), shadow)
        d.rounded_rectangle((x-1, 12, right+1, end+1), 3, INK)
        d.rounded_rectangle((x, 11, right, end), 3, shadow)
        d.rectangle((x, 11, right, 13), shadow)
        d.line((x, 11, right, 11), light)
        d.line((x+2, end, right-2, end), trim)
        d.line((x+2, end-1, right-2, end-1), SAND)
        d.point((x+1, end-2), HONEY)
        d.point((right-1, end-2), HONEY)
        x += width

    # 행상의 귀 위에 남는 금테 마름모
    motif(g, 40, 2, '......ll/.....lwwl/....lwmmhl/...lwmmmahl/..lwmwmmmahl/.lhmwwmmmaahl/'
          'lhmaammmmaaghl/hhmaaggggaagho/.ohggmaagddho/..ohgmaagdho/...ohmagdho/....ohagho/'
          '.....ohho/......oo', dict(**GEM, l=LIGHT, h=GOLD, o=WOOD))
    g.band(WHITE, 5, (14, 18))
    g.band(SAND, 6, (75, 77))

    # 처마 끝의 작은 노리개
    for x in (0, 88):
        motif(g, x, 18, '..hh/..ss/.shhs./whhhho/hlbbho/ohhhho/.oooo./..rr/.arrb/.rrrb/rrrbbb/.r..b',
              dict(h=GOLD, l=LIGHT, s=SAND, w=WHITE, b=RUST, o=WOOD, r=RED, a=PEACH))


def counter(g):
    d = g.d
    # 기둥, 지붕 아래 가로대, 기둥을 감은 마끈
    d.rectangle((9, 12, 86, 22), BARK, INK)
    d.line((12, 21, 83, 21), WOOD)
    for x in (6, 82):
        d.rounded_rectangle((x, 1, x+7, 59), 1, BARK, INK)
        d.rectangle((x+1, 4, x+4, 57), WOOD)
        d.line((x+1, 18, x+1, 53), OAK)
        d.line((x+3, 23, x+3, 29), BARK)
        g.stamp(x-1, 21, 'kkk....kkk/kshkkkkhsk/kbbssssbbk/kshbbbbhsk/kbbssssbbk/.kkbbbbkk',
                dict(k=INK, b=BARK, h=HONEY, s=SAND))
        d.rounded_rectangle((x-1, 55, x+8, 59), 1, BARK, INK)
        d.line((x, 56, x+7, 56), OAK)

    # 평평한 원목 널판과 앞쪽 서랍
    d.rounded_rectangle((8, 42, 87, 56), 2, BARK, INK)
    d.rounded_rectangle((4, 35, 91, 48), 2, WOOD, INK)
    d.rectangle((5, 36, 90, 43), OAK)
    for y in (36, 40, 44):
        d.line((6, y, 89, y), HONEY)
        d.line((5, y+3, 90, y+3), BARK)
    for x, y, w in ((13, 42, 5), (30, 37, 8), (47, 42, 9), (59, 38, 6), (76, 43, 6)):
        d.line((x, y, x+w, y), WOOD)
    d.line((8, 44, 26, 44), SAND)
    for x in (12, 60):
        d.rounded_rectangle((x, 49, x+23, 55), 1, WOOD, SEAM)
        d.line((x+2, 50, x+21, 50), OAK)
        g.stamp(x+9, 51, '.bbbb./bhsshb/.bbbb.', dict(b=SEAM, s=SAND, h=HONEY))
    for x in (6, 85):
        g.stamp(x, 44, 'bbbbb/bshhb/bohob/bwwwb/bbbbb', dict(b=SEAM, s=WHITE, o=OAK, h=HONEY, w=WOOD))
    # 가운데에만 드리운 짧은 천
    d.rectangle((37, 36, 58, 56), TEAL, INK)
    d.rectangle((38, 36, 57, 43), SEA)
    d.rectangle((40, 36, 41, 55), SAND)
    d.rectangle((54, 36, 55, 55), SAND)
    d.line((38, 44, 57, 44), GLASS)
    g.stamp(44, 46, '...ll/..lhhl/.lhmmhl/lhmaamhl/hhgaagho/.ohggho/..ohho/...oo',
            dict(**GEM, l=LIGHT, h=GOLD, o=WOOD))


def wares(g):
    d = g.d
    # 천 방석에 올린 커다란 반짝돌
    d.rounded_rectangle((10, 36, 30, 41), 2, RUST, INK)
    d.rounded_rectangle((11, 37, 29, 39), 1, RED)
    d.line((11, 39, 29, 39), SAND)
    motif(g, 13, 23, '.....mmm/....mwwwm/...mwwwmma/..mmwmmmmma/.mmmammmaaag/'
          'mwmmaggggaagg/mwmmmmaaaaggg/.mmmaaaaggag/.agamaaaggdd/..gaaaaggdd/'
          '...gmaaggd/....gaagd/.....agg', GEM)
    g.stamp(15, 36, '.l.......l/.hhoohoohh/bhohhhhhohb',
            dict(l=LIGHT, h=HONEY, o=WOOD, b=BARK))
    g.stamp(25, 23, '..s../..w../swwws/..w../..s..', dict(s=LIGHT, w=WHITE))
    # 오른쪽은 꼬리 바깥으로 매듭과 동전이 보인다.
    motif(g, 71, 24, '..ppp....ppp/..prrp..prrp/...rrrprrrr/....prrrr/....hhhhhh/...oossooo/'
          '...pprrrprr/..pwprprrprr/.pwprprrrrprr/.pprrrrrrrrre/prrrrrrrrrrree/'
          'prrrrrrrrrrree/prrrrrrrrrreee/.rrrrrrrrreee/..rrrrrreeee/...eeeeeeee',
          dict(p=PEACH, r=RED, e=RUST, h=HONEY, s=SAND, o=OAK, w=WHITE))
    motif(g, 68, 34, '.slls./lhhhoo/.ooohh/slllhh/looooh/.hhhoo',
          dict(s=WHITE, l=LIGHT, h=GOLD, o=WOOD))
    motif(g, 81, 35, '.slll./lhhhho/lhbbho/hhbbho/hhhhho/.oooo.',
          dict(s=WHITE, l=LIGHT, h=GOLD, o=WOOD, b=BARK))


def trader_stall():
    g = Dots(96, 60)
    counter(g)
    wares(g)
    canopy(g)
    return g.outline()


def stepping_stones():
    # 얕게 박힌 디딤돌은 윗면을 넓게, 앞쪽 돌 두께만 한 칸으로 둔다.
    g = Dots(58, 21)
    stone = dict(b='#8f604d', s='#bf906d', t='#dbaf89', h='#f0c99b', w='#ffe3b8')
    grass = dict(b='#76523e', a=DEEP, m=FERN, h=LIME)
    g.stamp(2, 5, '....h/..h.hm/h.m.hm.h/mhammamh/.mmaaab/..bbb', grass)
    g.stamp(0, 10, '....shhhhshhh/...hhwwtttstthh/..htttttttttttths/..htttttttttttttsb/'
            '.httttthhtttttsssb/bstttttttttsssssbb/.bsssssssssbbbbb/...bbbbbbbb', stone)
    g.stamp(19, 3, '...shhhhhhhh/...hwwwwtttthhhhs/..httttttttttttthhb/.httttttttttttttttsb/'
            'hsttttttthhhttttttsb/bstttttttttttttttssb/.bsssttttttttttssbb/..bbbssssssssssbb/'
            '......bbbbbbbbb', stone)
    g.stamp(41, 9, '.....shhhhhhh/..shhhwwttttthh/.httttttttttttth/htttttttttttttths/'
            'bstttthhtttttttsb/bstttttttttttsssb/.bsssssssssssbbb/...bbbbbbbbbb', stone)
    g.stamp(35, 15, '..h....h/h.hm..hm/mhmmhhma/.mmaama/..baab', grass)
    return g.im


def sprites():
    yield 'leaf_boat', leaf_boat()
    yield 'trader_boat', trader_boat()
    yield 'shore_home', shore_home()
    for frame in range(4):
        yield f'spring_fall_{frame}', spring_fall(frame)
    yield 'mooring', mooring()
    yield 'shore_lamp', shore_lamp()
    yield 'spring_head', spring_head()
    yield 'bank_bloom', bank_bloom()
    yield 'moss_stone', moss_stone()
    yield 'trader_stall', trader_stall()
    yield 'stepping_stones', stepping_stones()


if __name__ == '__main__':
    for name, grid in sprites():
        image = grid.resize((grid.width*2, grid.height*2), Image.Resampling.NEAREST)
        target = OUT / f'{name}.png'
        if target.exists():
            with Image.open(target) as old:
                if old.mode == image.mode and old.size == image.size and old.tobytes() == image.tobytes():
                    continue
        image.save(target)
        print(name, image.width, image.height)
