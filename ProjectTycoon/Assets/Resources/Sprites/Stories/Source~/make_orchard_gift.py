"""3장 묘목 선물과 창가 화분. 기존 칸 무늬 조립, 한 칸 2px. Python 3 + Pillow + numpy."""
import re
import sys

import numpy as np

from make_orchard_market import OUT, farm, plaza, room

sys.path.insert(0, str(OUT.parent / 'Waymarks/Source~'))
from make_waymarks import C


# 상인 간판(merchant)의 과일 한 알. 접붙인 나무처럼 왼쪽은 빨강, 오른쪽은 연두.
APPLE = '..L/.prr/prrrR/.rrR'
GREEN = dict(C, p=C['U'], r=C['L'], R=C['M'], L=C['F'])
# orchard_tree 오른쪽 접가지의 껍질과 냇가 뿌리(root)의 밝은 나뭇결.
BARK = dict(h=plaza.HONEY, a=plaza.OAK, o='#8a5e4f', b='#6e4c46')
CLAY = room.RUST, room.RED, room.PEACH, room.HONEY
JADE = room.PINE, room.MOSS, room.SAGE, room.MINT
CREAM = room.FOLD, room.LINEN, room.CREAM, room.MILK


def pot(g, colors, large):
    # 집 안 책장(bookshelf)의 9칸 테두리, 7칸 몸통. 손에 드는 화분만 양옆 한 칸씩 넓힌다.
    x = g.im.width // 2
    y = g.im.height - 7
    r = 4 + int(large)
    shade, body, light, rim = colors
    d = g.d
    d.rounded_rectangle((x-r+1, y+1, x+r-1, y+5), 1, body, shade)
    d.rectangle((x-r, y, x+r, y+1), rim)
    d.line((x-r, y+1, x+r, y+1), light)
    d.rectangle((x-r+2, y+2, x-r+3, y+4), light)
    d.point((x-r+1, y), plaza.WHITE)


def sapling(w, h, left, right, colors, bush=False, large=False):
    g = plaza.Dots(w, h)
    x = w // 2
    if bush:
        # 바닷가 집(shore_home) 화단의 잎 덩어리.
        plaza.bush(g, x-9, 2 if large else 0)
    if not bush or large:
        plaza.seedling(g, x-5, 0)

    # 줄기 아래 끝을 화분 테 안에 넣고 두 갈래 끝에는 열매를 겹친다.
    if large:
        branch = 'ao.......ao/.ha.....ao/..ha...ao/...ha.ao' + '/....aob' * 6
        plaza.motif(g, x-6, h-18, branch, BARK)
    else:
        plaza.motif(g, x-4, h-13, 'ao...ao/.ha.ao' + '/..aob' * 3, BARK)
    plaza.motif(g, 0, left, APPLE, C)
    plaza.motif(g, w-7, right, APPLE, GREEN, flip=True)
    pot(g, colors, large)
    return g.outline()


if __name__ == '__main__':
    template = (OUT / 'bank_bucket.png.meta').read_text(encoding='utf-8')
    for name, cells, guid in (
        ('gift', sapling(21, 26, 8, 6, CLAY, bush=True, large=True), 'aa91f38ab847403ab6f40dd2d2442f89'),
        ('window_a', sapling(17, 18, 4, 2, CLAY), '2e8ce860094147a8b44a981e63bb09b6'),
        ('window_b', sapling(17, 19, 2, 5, JADE), 'd20fe119c3354cd39af7dd978006ca3c'),
        ('window_c', sapling(19, 20, 5, 5, CREAM, bush=True), 'cfd1a2b362f5416b8c7982a3d341a4e4'),
    ):
        target = OUT / f'orchard_{name}.png'
        meta = target.with_suffix('.png.meta')
        if not meta.exists():
            data = re.sub(r'(?m)^guid: .*', 'guid: ' + guid, template)
            meta.write_text(data, encoding='utf-8', newline='\n')
        farm.save(np.asarray(cells), str(target))
