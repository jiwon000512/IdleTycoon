"""설계 79. 빵집과 횟집의 실내 소품. 이 폴더에서 python -B make_shop_interiors.py 로 생성."""
from make_interiors import (
    Grid, INK, SEAM, SHADE, WOOD, OAK, HONEY, LIGHT, MILK, CREAM, LINEN, FOLD
)


def bakery_awning():
    # 광장 차양의 아홉 줄과 같은 색. 윗면에서 앞단까지 한 줄씩 이어진다.
    g = Grid(70, 16)
    red = ("#c04854", "#a8303c", "#842934", "#ed8580")
    cream = ("#f0e4d8", "#e4ccb4", "#c39980", "#fff8e9")
    for y, inset in enumerate((4, 3, 3, 2, 2, 1, 1, 0, 0, 0)):
        for x in range(inset, 70 - inset):
            band = (x - inset + 1) * 9 // (72 - 2 * inset)
            base, shade, _, light = cream if band % 2 else red
            g.point(x, y, shade if y == 1 else base)

    for i in range(9):
        left, right = max(0, i*8-1), min(69, i*8+6)
        base, shade, hem, light = cream if i % 2 else red
        # 부채꼴로 늘어진 천 끝과 밝은 접힘선.
        g.box(left, 9, right, 12, shade)
        g.box(left+1, 13, right-1, 14, shade)
        g.line(hem, (left+2, 15), (right-2, 15))
        g.line(hem, (left+1, 13), (left+2, 14), (right-2, 14), (right-1, 13))
        g.line(base, (left+1, 10), (left+1, 12))
        g.line(light, (left+1, 8), (right-2, 8))
    g.export("bakery_awning")


def restaurant_noren():
    # 광장 횟집 문과 같은 남색. 봉과 고리, 천 세 폭, 중앙의 흰 물고기.
    g = Grid(70, 22)
    indigo, fold, edge = "#3a4785", "#283262", "#56679e"
    pearl, wave = "#fff9e7", "#a5bdce"
    g.box(0, 1, 69, 5, SHADE, INK, 1)
    g.line(OAK, (1, 2), (68, 2))
    for x in (1, 66):
        g.box(x, 1, x+2, 5, WOOD, INK)
        g.point(x+1, 2, LIGHT)
    for left, right, bottom in ((2, 22, 20), (24, 45, 21), (47, 67, 20)):
        g.box(left, 4, right, bottom, indigo, INK, 1)
        g.line(edge, (left+1, 5), (right-1, 5))
        g.line(fold, (right-1, 6), (right-1, bottom-1), (left+1, bottom-1))
        for x in (left+3, right-6):
            g.box(x, 0, x+3, 6, fold, INK, 1)
            g.line(edge, (x+1, 1), (x+1, 4))
            g.line(indigo, (x+2, 1), (x+2, 4))
            g.line(fold, (x+1, 7), (x+1, 8))
    # 양쪽 천의 파도 자수는 생선보다 한 톤 낮다.
    for x in (12, 57):
        g.line(wave, (x-8, 15), (x-6, 15), (x-3, 12), (x+1, 12),
               (x+4, 15), (x+8, 15))
        g.line(wave, (x-4, 16), (x-2, 14), (x, 14), (x+2, 16))
        g.line(wave, (x+3, 12), (x+5, 10), (x+7, 10))
        g.line(pearl, (x-3, 12), (x-1, 12))
        g.point(x+6, 13, edge)
    # 등지느러미와 꼬리 사이에 남색 여백을 남긴다.
    fish = (
        "        ###      ",
        "      ######    #",
        "    #########  ##",
        "   ### ####### ##",
        "  ## # ######### ",
        "  #### ######### ",
        "   ## ####### ###",
        "    ########   ##",
        "      ####      #",
    )
    for y, line in enumerate(fish, 9):
        for x, pixel in enumerate(line, 27):
            if pixel == "#":
                g.point(x, y, pearl)
    g.point(27, 12, pearl)
    g.box(28, 9, 29, 10, wave)
    g.export("restaurant_noren")


def dough_board():
    g = Grid(45, 27)
    # 앞면에는 짙은 마구리, 윗면에는 짧은 나뭇결과 밀가루 흔적.
    g.box(0, 4, 44, 26, SHADE, INK, 3)
    g.box(1, 19, 43, 24, WOOD, None, 2)
    g.box(0, 0, 44, 22, "#c38359", INK, 3)
    g.box(1, 1, 43, 20, HONEY, None, 2)
    g.line(LIGHT, (3, 1), (41, 1))
    g.line(FOLD, (14, 23), (30, 23))
    g.line(SHADE, (6, 24), (11, 24))
    g.line(SHADE, (34, 24), (38, 24))
    for x, y, n in ((4, 4, 5), (10, 9, 6), (3, 15, 6), (5, 19, 7),
                    (24, 3, 5), (35, 14, 5), (33, 18, 4)):
        g.line(OAK, (x, y), (x+n, y))
    for x, y in ((5, 11), (14, 5), (16, 4), (18, 13), (23, 12), (24, 6),
                 (29, 4), (35, 12), (36, 16), (39, 14)):
        g.point(x, y, MILK)
    g.line(CREAM, (24, 9), (25, 11), (28, 12))
    g.line(CREAM, (35, 11), (38, 10), (39, 7))
    # 둥글린 반죽 세 덩이
    for x, y in ((6, 6), (13, 7)):
        g.oval(x, y, x+6, y+5, LINEN, FOLD)
        g.oval(x+1, y+1, x+5, y+3, MILK)
    g.oval(25, 3, 37, 11, LINEN, SHADE)
    g.oval(26, 4, 36, 9, CREAM)
    g.line(MILK, (27, 7), (29, 5), (33, 5))
    g.line(LINEN, (34, 6), (32, 8), (30, 8))
    # 손잡이가 달린 밀대
    g.box(6, 15, 37, 18, WOOD, SEAM, 1)
    g.line(OAK, (7, 16), (36, 16))
    g.box(11, 13, 32, 20, OAK, INK, 2)
    g.box(12, 14, 31, 18, "#f0c28a", None, 1)
    g.line(LIGHT, (14, 14), (29, 14))
    g.line(MILK, (15, 14), (20, 14))
    g.line(HONEY, (16, 17), (21, 17))
    g.line(WOOD, (13, 19), (30, 19))
    for x in (13, 30):
        g.line(OAK, (x, 14), (x, 18))
    g.export("dough_board")


if __name__ == "__main__":
    bakery_awning()
    restaurant_noren()
    dough_board()
