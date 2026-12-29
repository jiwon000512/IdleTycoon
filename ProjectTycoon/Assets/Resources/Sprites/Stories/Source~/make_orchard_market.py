"""3장 첫 판매. 기존 원본의 칸 무늬를 조립한다. Python 3 + Pillow + numpy."""
from pathlib import Path
import re
from shutil import copyfile
import sys

import numpy as np

OUT = Path(__file__).resolve().parents[1]
WORLD = OUT.parents[2] / 'Sprites/World'
sys.path[:0] = [str(WORLD / 'Farm/Source~'), str(WORLD / 'Plaza/Source~'),
                str(OUT.parent / 'Interiors/Source~'), str(OUT.parent / 'Riverside/Source~')]
import make_farm_art as farm
import make_interiors as room
import make_shore as plaza
from make_riverside import COLORS


def berry(grid, x, y):
    # 농장 수확 표시의 한 알. 원판을 제외한 9×11칸을 그대로 공유한다.
    grid.stamp(x, y, '/'.join(farm.BERRY_ROWS), farm.BERRY)


def strawberry():
    g = plaza.Dots(9, 11)
    berry(g, 0, 0)
    return g.im


def basket():
    # make_riverside.creel의 어깨끈 원본. 뒤쪽에 놓고 딸기를 두 알 담는다.
    g = plaza.Dots(22, 22)
    g.stamp(1, 1, '....ooaaaaaaaoo/..oahhhhhtthhhaao/.ahobbbbbbbbbooaho/'
            'ahb............boha/ab..............boa/ob...............ob/ob...............bo', COLORS)
    berry(g, 2, 5)
    berry(g, 11, 4)

    # make_interiors.bread_basket의 아래 짜임과 체크 천. 손에 맞게 가운데 8칸만 뺀다.
    d = g.d
    d.polygon([(1, 11), (20, 11), (19, 18), (16, 20), (5, 20), (2, 18)], '#744332')
    for y in (14, 16, 18):
        for x in range(4 + ((y+1)//2 % 2)*2, 18, 4):
            d.line((x, y, x+2, y), '#bf7950')
    d.line((5, 20, 16, 20), room.SEAM)
    d.rounded_rectangle((1, 10, 20, 13), 1, room.SHADE, room.INK)
    d.line((2, 11, 19, 11), '#d79460')
    d.rounded_rectangle((9, 10, 17, 17), 1, room.CREAM, room.SEAM)
    for x in (11, 15):
        d.line((x, 11, x, 16), room.PEACH)
    for y in (12, 15):
        d.line((10, y, 16, y), room.PEACH)
        for x in (11, 15):
            d.point((x, y), room.RED)
    return g.outline()


def juice():
    # make_shore.shore_lamp의 윗마개와 유리 몸통. 목과 유리 테에는 찻주전자 색을 쓴다.
    g = plaza.Dots(16, 22)
    d = g.d
    d.rounded_rectangle((5, 2, 10, 8), 1, room.SKY, plaza.INK)
    g.stamp(5, 0, '.kkkk./kshhgk/kgoogk/.kbbk.',
            dict(k=plaza.INK, s=plaza.WHITE, h=plaza.HONEY, g=plaza.GOLD, o=plaza.OAK, b=plaza.BARK))
    g.band(room.MILK, 4, (6, 6), (6, 6))
    d.rounded_rectangle((0, 6, 15, 21), 3, room.SKY, plaza.INK)
    d.rounded_rectangle((1, 7, 14, 20), 2, room.MILK)
    d.rounded_rectangle((1, 9, 14, 20), 2, farm.BERRY['d'])
    d.rounded_rectangle((1, 9, 13, 19), 2, farm.BERRY['r'])
    d.rounded_rectangle((3, 9, 13, 18), 2, plaza.CREAM)
    g.band(plaza.WHITE, 7, (3, 5), (2, 3), (1, 1), (1, 1))
    berry(g, 4, 8)
    return g.im


if __name__ == '__main__':
    # 기존 PNG를 읽어 편집하지 않는다. 판매대는 파일 복사, 나머지는 원본 칸에서 바로 출력한다.
    template = (OUT / 'bank_bucket.png.meta').read_text(encoding='utf-8')
    for name, build, guid in (
        ('stall', None, 'bf5b4967dd7a4da3a1bcf3766a738cd1'),
        ('basket', basket, 'dbff2386fdb749b8bbf2da46cb9187c4'),
        ('juice', juice, '07a72f1897794527bf538ee574dcf1e0'),
        ('strawberry', strawberry, '2ac0b5642fe14b2c963d2cee7e54f5fb'),
    ):
        target = OUT / f'orchard_{name}.png'
        meta = target.with_suffix('.png.meta')
        if not meta.exists():
            data = re.sub(r'(?m)^guid: .*', 'guid: ' + guid, template)
            meta.write_text(data, encoding='utf-8', newline='\n')
        if build is None:
            copyfile(WORLD / 'Shop/shelf.png', target)
        else:
            farm.save(np.asarray(build()), str(target))
