"""냇가 골목 두 나루. Python 3 + Pillow. 왼쪽 위부터 한 칸 2px.

판자 길의 중심은 위에서 32칸, 바닥 피벗에서 48px.
말뚝 발 좌표는 왼쪽 아래 기준 px. 파문 피벗은 발보다 5px 아래.
"""
from pathlib import Path
from uuid import uuid4
import re

from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[1]
INK, SEAM, BARK, WOOD, OAK, HONEY, SAND = (
    '#342020', '#59352b', '#794b39', '#a46849', '#c4895c', '#dfa66d', '#f7cf92')
GOLD, LIGHT, CREAM, WHITE = '#f0aa55', '#ffdc83', '#fff5c3', '#fcfcf4'
PINE = (BARK, WOOD, OAK, HONEY, SAND)
CHESTNUT = ('#68382c', '#924e35', '#ae6441', '#d58a50', '#f1b872')


def stamp(d, x, y, rows, **colors):
    colors.update(k=INK, s=SEAM, b=BARK, w=WOOD, o=OAK, h=HONEY, a=SAND, f=WHITE)
    for j, row in enumerate(rows.split('/'), y):
        for i, c in enumerate(row, x):
            if c != '.':
                d.point((i, j), colors[c])


def post(d, x, y, end):
    # 감은 마끈 아래로 물이 밴 짙은 심재가 보인다.
    d.rounded_rectangle((x-4, y+2, x+3, end), 1, BARK, INK)
    d.rectangle((x-3, y+3, x-1, end-2), WOOD)
    d.line((x-3, y+5, x-3, end-4), OAK)
    d.line((x+2, y+4, x+2, end-1), SEAM)
    if end-y > 12:
        stamp(d, x-3, end-5, 'ohwbb./owwbb./bbwwss/uubbuu/buuuuu', u='#543638')
    stamp(d, x-4, y, '..kkkk../.kfaahk./kahhhohk/khhowwok/.kwwwbk./..kkkk..')
    stamp(d, x-5, y+5, '.kk....kk./khhkkkkahk/kbbaaaahbk/kaahbbbohk/kbbhaaahbk/.kkkkkkkk.')


def rope(d, x0, y0, x1, y1, sag):
    # 윗단을 끊지 않고, 아래쪽에 꼬인 실 한 줄을 남긴다.
    for x in range(x0, x1):
        t = (x-x0)/(x1-x0)
        y = round(y0 + (y1-y0)*t + 4*sag*t*(1-t))
        d.line((x, y-1, x, y+2), SEAM)
        d.point((x, y), HONEY if x % 7 == 0 else SAND)
        d.point((x, y+1), WOOD if x % 7 else OAK)


def deck(d, x, right, palette):
    edge, low, mid, high, gleam = palette
    d.rounded_rectangle((x, 15, right, 49), 1, edge, INK)
    d.line((x+1, 47, right-1, 47), low)
    d.line((x+12, 48, x+23, 48), SEAM)
    # 서로 다른 폭의 널. 양끝의 못과 결은 길 가운데를 비운다.
    cuts = (15, 20, 26, 31, 36, 41, 46)
    for n, (y, bottom) in enumerate(zip(cuts, cuts[1:])):
        d.rectangle((x+1, y+1, right-1, bottom-1), mid)
        d.line((x+1, y+1, right-1, y+1), high)
        d.line((x+1, bottom-1, right-1, bottom-1), low)
        d.line((x+1, bottom, right-1, bottom), SEAM)
        for pin in (x+3, right-3):
            d.line((pin, y+2, pin, y+3), edge)
            d.point((pin-1, y+3), high)
        a = x + (19, 8, 25, 13, 6, 21)[n]
        d.line((a, y+2, a+4+n%3, y+2), low)
        d.line((a+3, y+3, a+8, y+3), high)
        p = x + (6, 22, 12, 28, 24, 7)[n]
        d.line((p, y+1, p+3+n%4, y+1), gleam)
        d.line((p+3, bottom-2, p+5, bottom-2), low)
    d.line((x+1, 16, right-1, 16), gleam)


def jetty(d):
    d.rounded_rectangle((0, 21, 60, 46), 1, BARK, INK)
    d.line((1, 44, 59, 44), WOOD)
    d.line((32, 45, 48, 45), SEAM)
    d.rectangle((1, 22, 59, 42), SEAM)
    for n, x in enumerate(range(1, 58, 6)):
        d.rectangle((x, 22, x+4, 41), OAK)
        d.line((x, 22, x, 41), HONEY)
        d.line((x+4, 22, x+4, 41), WOOD)
        d.line((x, 22, x+3, 22), SAND)
        y = 25 + (n*5 % 10) + (n % 4)
        d.line((x+3, y, x+3, y+4), WOOD)
        d.line((x+1, 60-y, x+1, 63-y), HONEY)
        for pin in (24, 39):
            d.point((x+2, pin), SEAM)
            d.point((x+1, pin), HONEY)
    d.line((1, 42, 59, 42), HONEY)
    d.line((1, 43, 59, 43), SEAM)


def lamp(d, x):
    d.rounded_rectangle((x-5, 11, x+4, 18), 1, BARK, INK)
    d.line((x-4, 17, x+3, 17), WOOD)
    d.rectangle((x-3, 12, x+2, 16), WOOD, SEAM)
    d.line((x-2, 13, x-2, 15), HONEY)
    d.rounded_rectangle((x-7, 4, x+6, 13), 2, BARK, INK)
    d.rectangle((x-5, 6, x+4, 11), GOLD)
    d.rounded_rectangle((x-4, 6, x+3, 10), 1, LIGHT)
    d.rounded_rectangle((x-3, 7, x+2, 10), 1, CREAM)
    d.line((x-3, 7, x-1, 7), WHITE)
    d.line((x-4, 12, x+3, 12), OAK)
    stamp(d, x-7, 0, '.....kkkk...../....kahohk..../...kkkkkkkk.../..kffttttmmk../'
          '.klltttttmmmk./kmmmmmmmmmmmmk/kkkkkkkkkkkkkk',
          l='#91b9a0', t='#598786', m='#355758')


def fishing():
    im = Image.new('RGBA', (100, 56))
    d = ImageDraw.Draw(im)
    jetty(d)
    deck(d, 58, 99, PINE)
    for y, end, rise in ((12, 22, -4), (36, 52, 3)):
        rope(d, 6, y+6, 31, y+6, 3)
        rope(d, 31, y+6, 63, y+6+rise, 4)
        for x in (6, 31):
            post(d, x, y, end)
    for y, end in ((8, 18), (39, 55)):
        rope(d, 63, y+6, 95, y+6, 3)
        for x in (63, 95):
            post(d, x, y, end)
    lamp(d, 74)
    return im


def steps(d):
    for n, (x, right) in enumerate(((47, 55), (55, 64), (64, 72), (72, 81))):
        top, base = 19-n, 44+n
        d.rounded_rectangle((x, top, right, base+3), 1, '#78625a', INK)
        d.rectangle((x+1, top+1, right-1, base), '#c6a889')
        d.rectangle((x+1, top+1, x+2, base-1), '#f1d5ab')
        d.line((x+1, top+1, right-1, top+1), '#ffe5b8')
        d.line((right-1, top+2, right-1, base), '#ae8d76')
        seam = (30, 28, 31, 34)[n]
        d.line((x+1, seam, right-1, seam), '#896956')
        d.line((x+1, seam+1, right-2, seam+1), '#ffe5b8')
        d.line((x+1, base, right-1, base), '#a18470')
        d.line((x+2, base+1, right-1, base+1), '#8e7466')


def sign(d):
    # 뒷말뚝 옆의 짧은 가로대에 등과 감색 물고기 기를 건다.
    d.rounded_rectangle((9, 14, 18, 19), 1, BARK, INK)
    d.line((10, 15, 17, 15), HONEY)
    d.rectangle((11, 0, 15, 16), BARK, INK)
    d.line((12, 1, 12, 15), WOOD)
    d.rectangle((13, 2, 39, 5), BARK, INK)
    d.line((14, 3, 38, 3), OAK)
    d.line((12, 1, 14, 1), SAND)
    d.point((14, 4), SEAM)
    d.line((21, 5, 21, 8), INK)
    stamp(d, 16, 6, '...kkk.../.kkbbbkk./kboaaaobk/kaglllghk/kglfflcgk/kglccclgk/kglccclgk/'
          'kglccclgk/kaglllghk/kbhaaahbk/.kkbbbkk./...kkk...', g=GOLD, l=LIGHT, c=CREAM)
    stamp(d, 26, 5, '.kk......kk../.khk....khk../kkkkkkkkkkkkk/ktttttttttttk/'
          'knnnfffnnnnfk/knnfffffnnffk/knffnffffffnk/knnfffffnnffk/knnnfffnnnnfk/'
          'kmmnnnnnnmmmk/kkkmmmmmmkkkk/...kkkkkk....',
          t='#526598', n='#35497a', m='#293555')


def restaurant():
    im = Image.new('RGBA', (82, 56))
    d = ImageDraw.Draw(im)
    deck(d, 0, 47, CHESTNUT)
    steps(d)
    for y, end in ((8, 18), (39, 55)):
        rope(d, 5, y+6, 43, y+6, 3)
        for x in (5, 43):
            post(d, x, y, end)
    sign(d)
    return im


def ripple():
    im = Image.new('RGBA', (16, 5))
    stamp(ImageDraw.Draw(im), 0, 0,
          '....mttt..mm..../.mff........tt../tt............mm/..mm.......mfft./.....tmmffm.....',
          t='#76c3c0', m='#9addcd')
    return im


def metadata(target, template):
    if not target.exists():
        src = template.read_text(encoding='utf-8')
        src = re.sub(r'(?m)^guid: .*', 'guid: ' + uuid4().hex, src)
        target.write_text(src, encoding='utf-8', newline='\n')


if __name__ == '__main__':
    metadata(OUT.with_suffix('.meta'), OUT.parent / 'Interiors.meta')
    for name, grid in [('fishing_pier', fishing()), ('restaurant_pier', restaurant()), ('ripple', ripple())]:
        assert grid.getbbox() == (0, 0, *grid.size)
        target = OUT / (name + '.png')
        image = grid.resize((grid.width*2, grid.height*2), Image.Resampling.NEAREST)
        image.save(target)
        metadata(target.with_suffix('.png.meta'), OUT.parent / 'Interiors/bed.png.meta')
        print(target.name, *image.size)
