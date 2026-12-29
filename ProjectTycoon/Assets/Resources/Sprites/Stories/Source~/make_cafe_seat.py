"""4장 도토리 카페 첫 지정석. 기존 가구·간판·나루의 조각과 칸 무늬. Python 3 + Pillow."""
from pathlib import Path
import re
import sys

from PIL import Image

OUT = Path(__file__).resolve().parents[1]
sys.path[:0] = [str(OUT.parent / folder / 'Source~') for folder in ('Interiors', 'Waymarks', 'Landings')]
sys.path.insert(0, str(OUT.parents[2] / 'Sprites/World/Plaza/Source~'))
import make_interiors as room
import make_landings as pier
import make_shore as shore
from make_waymarks import C

K, SEAM = room.INK, room.SEAM
BARK, WOOD, OAK, HONEY, LIGHT = pier.CHESTNUT
CREAM = shore.CREAM
# 쿠션의 세로실, 가로실, 교차점. 지정석 배지의 리본도 같은 실을 쓴다.
CLOTH = (CREAM, '#a9d68a', '#90c77f', '#4d9663')
FOLD = (room.MINT, '#7eb672', '#69a461', '#397452')


def check(x, y, w, h, colors):
    return colors[(x//w % 2) + 2*(y//h % 2)]


def chair():
    g = room.Grid(44, 56)
    # 방 안 침대의 짧은 다리와 나루 난간의 세로 나뭇결.
    for x in (3, 35):
        g.leg(x, 48)
        g.box(x+1, 50, x+4, 54, WOOD, r=1)
        g.line(OAK, (x+1, 50), (x+1, 53))
    for x, width in ((2, 7), (12, 5), (19, 6), (27, 5), (35, 7)):
        end = x+width-1
        g.box(x, 10, end, 37, WOOD, K, 2)
        g.box(x+1, 15, end-2, 32, HONEY)
        g.line(LIGHT, (x+1, 17), (x+1, 26))
        g.line(OAK, (end-2, 22+x%4), (end-2, 29))
        g.line(SEAM, (x+1, 15), (end-1, 15))
    for x, y in ((5, 19), (37, 24)):
        g.line(OAK, (x, y+3), (x+1, y+2), (x+1, y))
        g.point(x, y+1, LIGHT)
    # 가운데가 높은 등판. 양쪽 기둥이 토끼 얼굴을 벗어나도록 한다.
    for x in range(4, 40):
        u = min(x, 43-x)
        y = 8 - sum(u >= i for i in (9, 12, 14, 16, 19))
        g.line(K, (x, y), (x, 16))
        g.line(WOOD, (x, y+1), (x, 15))
        g.line(HONEY, (x, y+1), (x, 13))
        g.point(x, y+1, LIGHT)
        g.point(x, 14, OAK)
    for x in (1, 35):
        g.box(x, 7, x+7, 13, WOOD, K, 2)
        g.box(x+1, 8, x+6, 11, HONEY, r=1)
        g.line(LIGHT, (x+2, 8), (x+5, 8))
        g.line(CREAM, (x+2, 8), (x+3, 8))
        g.line(BARK, (x+2, 14), (x+5, 14))
    for x in (10, 28):
        g.line(LIGHT, (x, 9), (x+4, 9))
        g.line(OAK, (x+2, 12), (x+5, 12))
    g.line(CREAM, (14, 6), (16, 6))
    g.oval(16, 5, 28, 14, OAK, WOOD)
    g.oval(17, 5, 27, 13, shore.LIGHT)
    shore.seedling(g, 17, 0)
    g.line(WOOD, (20, 11), (24, 11))

    # 상판 아래 널과 두 개의 둥근 못.
    g.box(0, 36, 43, 49, WOOD, K, 3)
    g.box(1, 37, 42, 46, HONEY, r=2)
    g.line(LIGHT, (2, 46), (41, 46))
    g.line(OAK, (7, 47), (15, 47))
    g.line(BARK, (20, 48), (30, 48))
    for x in (3, 39):
        g.line(SEAM, (x, 47), (x+1, 47))
        g.point(x, 46, CREAM)

    # 체크 윗면과 그보다 한 톤 짙은 앞면, 둥근 파이핑.
    g.box(1, 30, 42, 45, room.PINE, K, 4)
    for y in range(31, 44):
        margin = {31: 5, 32: 3, 42: 3, 43: 4}.get(y, 2)
        for x in range(margin, 44-margin):
            g.point(x, y, check(x-4, y-31, 4, 3, CLOTH if y < 41 else FOLD))
    g.line(room.MINT, (4, 41), (39, 41))
    g.line(room.MILK, (6, 31), (12, 31))
    g.line(room.MILK, (3, 33), (3, 34))
    return g.im


# 참새의 갈색 모자와 흰 볼, 날개와 꼬리만 남긴 종이·배지 공용 표식.
BIRD = '...sss/..sooos/.shhhobs/.swwwwbs..s/oywkwbss.sb/.sewwsohbs/.sewwshbs/..seeess/...sss'
TREE = '...FFF/.FMLLMF/.MLrrLMF/FMLLLLMMF/FrrMMrrMF/.MFMFMFF/..FoobF/..bbob/....ob/....ob/..aobbb'


def sketch():
    # 광장 간판 book의 책등, 두 장의 휜 종이와 남색 표지.
    g = shore.Dots(28, 20)
    d = g.d
    d.rounded_rectangle((1, 4, 26, 18), 2, C['B'])
    d.rounded_rectangle((2, 4, 25, 17), 1, C['V'])
    for x, top in enumerate((3, 2, 1, 1, 1, 1, 1, 1, 1, 1, 2, 3)):
        for u in (x+2, 25-x):
            d.line((u, top, u, top+14), C['t'])
            d.line((u, top, u, top+12), C['e'])
            d.line((u, top, u, top+1), C['w'])
    d.line((13, 4, 13, 17), C['a'])
    d.line((14, 4, 14, 17), C['t'])
    g.stamp(3, 3, TREE, C)
    g.stamp(15, 4, BIRD, C)
    g.stamp(17, 13, 'bb.bb', C)
    g.stamp(21, 15, 'pRR/prR/prR/r.R', C)
    return g.outline()


def badge():
    g = room.Grid(18, 21)
    for x in (2, 10):
        g.box(x, 11, x+5, 20, room.PINE, K, 1)
        for u in range(4):
            for y in range(14, 20):
                if y < 19 or u in (0, 3):
                    g.point(x+1+u, y, check(u+1, y, 2, 2, CLOTH))
    g.oval(0, 0, 17, 16, WOOD, K)
    g.oval(1, 1, 16, 14, room.GOLD)
    g.oval(2, 2, 15, 13, CREAM, HONEY)
    g.line(room.MILK, (5, 2), (8, 2))
    g.line(room.MILK, (3, 3), (4, 3))
    for y, row in enumerate(BIRD.split('/'), 3):
        for x, key in enumerate(row, 3):
            if key != '.':
                g.point(x, y, C[key])
    return g.im


def rain():
    g = shore.Dots(3, 10)
    g.stamp(0, 0, '..a/..a/..m/.ma/.ma/.fa/.fa/fma/fma/.a',
            dict(f=shore.SPRAY, m=shore.FOAM, a=shore.SURF))
    return g.im


def splash():
    g = shore.Dots(16, 10)
    g.im.alpha_composite(pier.ripple(), (0, 5))
    g.stamp(1, 0, '.........f/...f.....a/...m........f/ff.........ma/.ma..f...fm/..fa.ma.fm/...ffmffm/....ammma',
            dict(f=shore.SPRAY, m=shore.FOAM, a=shore.SURF))
    return g.im


def pillar(g, x):
    # 다리의 돌 둑처럼 윗면이 밝은 돌을 잇는다. 차양 아래와 물에 잠긴 부분은 어둡다.
    d = g.d
    slate, rock, clay, chalk = shore.SLATE, shore.ROCK, shore.CLAY, shore.CHALK
    for i, (y, bottom, half) in enumerate(((18, 25, 7), (25, 32, 5), (32, 39, 5),
                                            (39, 46, 5), (46, 51, 6), (51, 57, 7))):
        left, right = x-half, x+half-1
        d.rounded_rectangle((left, y, right, bottom), 2, slate, K)
        d.rounded_rectangle((left+1, y+1, right-2, bottom-2), 1, rock)
        d.line((left+2, y+1, right-2, y+1), clay if i < 2 else chalk)
        if i > 1:
            d.rectangle((left+1, y+2, right-4, bottom-3), clay)
            d.point((left+2, y+2), chalk)
        if i%2 == x%2:
            d.line((right-4, y+3, right-3, y+3), slate)
    g.stamp(x-4, 33 if x < 40 else 40, '...r/..r/..rr/...r', dict(r=rock))
    g.stamp(x-5, 43 if x < 40 else 36, '.lmmf/...mff/....d', dict(l=shore.MOSS, m=shore.FERN, f=shore.DEEP, d=slate))


def shelter():
    # 광장 가판대의 차양을 일곱 폭으로 조립한다. 양 끝의 돌기둥 사이에는 벽과 바닥이 없다.
    g = shore.Dots(80, 60)
    d = g.d
    d.rounded_rectangle((6, 11, 73, 22), 2, SEAM, K)
    d.line((8, 21, 71, 21), BARK)
    for x, sign in ((10, 1), (69, -1)):
        for width, color in ((6, K), (4, WOOD), (2, OAK)):
            d.line((x, 32, x+sign*13, 19), color, width)
        pillar(g, x)
    d.rounded_rectangle((3, 1, 76, 8), 2, WOOD, K)
    d.line((6, 2, 73, 2), HONEY)
    for x in (3, 69):
        d.rounded_rectangle((x, 0, x+7, 7), 2, WOOD, K)
        d.line((x+2, 1, x+5, 1), LIGHT)
        d.line((x+1, 3, x+6, 3), OAK)

    teal = (shore.SEA, shore.GLASS, shore.TEAL, shore.PINE)
    faded = ('#83a699', '#b7c9a6', '#638982', '#435f5e')
    left = 1
    for i, width in enumerate((11, 11, 11, 12, 11, 11, 11)):
        top, light, shadow, trim = teal if i%2 == 0 else faded
        right = left+width-1
        y = (6, 4, 4, 5, 5, 4, 6)[i]
        end = (18, 17, 18, 19, 18, 18, 17)[i]
        d.rectangle((left, y, right, 13), top)
        d.line((left, y, right, y), light)
        d.line((left, y+1, left, 12), light)
        d.line((right, y+1, right, 12), shadow)
        d.rounded_rectangle((left-1, 12, right+1, end+1), 3, K)
        d.rounded_rectangle((left, 12, right, end), 3, shadow)
        d.rectangle((left, 12, right, 14), shadow)
        d.line((left, 12, right, 12), light)
        d.line((left+2, end, right-2, end), trim)
        d.line((left+2, end-1, right-2, end-1), shore.HONEY)
        d.point((left+1, end-2), shore.SAND)
        d.line((left+2, y+2, left+2+i%3, y+2), light)
        left += width
    # 해진 천의 덧댄 곳, 처마에 붙은 이끼와 물가의 풀.
    g.stamp(46, 7, 'gggggg/sgssgs/sgssgs/sgssgs/gggggg', dict(g=shore.TEAL, s=shore.GLASS))
    shore.moss_cap(g, 6, 1)
    shore.sprig(g, 64, 1)
    shore.tuft(g, 1, 45, True)
    shore.boulder(g, 1, 51, 1)
    shore.boulder(g, 67, 51, 1, True)
    shore.boulder(g, 72, 53, 0)
    shore.sprig(g, 69, 47)
    frame = g.outline()
    for x in (2, 62):
        frame.alpha_composite(pier.ripple(), (x, 55))
    return frame


PARTS = (
    ('shelter', shelter, 'b559335cb1ad4d48839ba3413157a90f'),
    ('chair', chair, '4ef1546408b94e9596b865301ed5e0dd'),
    ('sketch', sketch, '4b3b02e8aadf4199a950c526cc6a1443'),
    ('badge', badge, '023221f170d543fc8d67e97857fa44ca'),
    ('rain', rain, '050f842b87f042ec8fd09b9b94ff440c'),
    ('splash', splash, '1eeb1e56d925462dab4b06c354dab1bb'),
)


def sprite(build):
    grid = build()
    assert grid.getbbox() == (0, 0, *grid.size)
    return grid.resize((2*grid.width, 2*grid.height), Image.Resampling.NEAREST)


if __name__ == '__main__':
    template = (OUT / 'bank_bucket.png.meta').read_text(encoding='utf-8')
    for name, build, guid in PARTS:
        target = OUT / f'cafe_{name}.png'
        meta = target.with_suffix('.png.meta')
        if not meta.exists():
            data = re.sub(r'(?m)^guid: .*', 'guid: ' + guid, template)
            meta.write_text(data, encoding='utf-8', newline='\n')
        image = sprite(build)
        image.save(target)
        print(target.name, *image.size)
