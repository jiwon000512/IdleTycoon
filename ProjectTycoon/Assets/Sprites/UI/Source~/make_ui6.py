"""6단계 공용 UI와 전용 UI를 기존 PNG 자리에 굽는다.

실행: python -B make_ui6.py (Pillow, numpy). --check는 파일을 쓰지 않고 비교만 한다.
표·메타는 읽기 전용. 행동 그림은 낚시 넷, 할 일은 뽑기를 제외한 열다섯만 만든다.
"""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageColor

from ui6_artwork import artwork
from ui6_icons import icons, pattern, release, INK

UI = Path(__file__).resolve().parent.parent
SHOP = UI.parent / 'World' / 'Shop'
RES = UI.parents[1] / 'Resources' / 'Sprites'
CREAM = '#fbf4e6'
PAPER = '#f0e4d8'
LIGHT = '#fff9e9'
SHADE = '#d9c8b4'
CARAMEL = '#d87848'
HONEY = '#ffc586'
CHESTNUT = '#91482e'


def paint(a, mask, color):
    a[mask] = ImageColor.getcolor(color, 'RGBA')


def canvas(w, h):
    return np.zeros((h, w, 4), np.uint8)


def box(a, inset, r, face, light=None, shadow=None, bottom=0, top=0):
    # 둥근 네모 한 겹. 왼쪽·위와 오른쪽·아래의 한 칸에만 빛과 그늘을 넣는다.
    h, w = a.shape[:2]
    y, x = np.mgrid[:h, :w] + .5
    dx = np.minimum(x, w - x) - inset
    dy = np.minimum(y - top, h - y - bottom) - inset
    inside = (np.minimum(dx - r, 0)**2 + np.minimum(dy - r, 0)**2 <= r*r)
    inside &= (dx > 0) & (dy > 0)
    paint(a, inside, face)
    p = np.pad(inside, 1)
    if light:
        paint(a, inside & ~(p[:-2, 1:-1] & p[1:-1, :-2]), light)
    if shadow:
        paint(a, inside & ~(p[2:, 1:-1] & p[1:-1, 2:]), shadow)


def window():
    # 패널 8칸 안에 황동 못, 박음 테와 위쪽 반사광을 모두 가둔다.
    a = canvas(103, 68)
    box(a, 0, 6, INK)
    box(a, 1, 5, CHESTNUT)
    box(a, 1, 5, CARAMEL, HONEY, '#ad542e', bottom=1)
    box(a, 4, 3, '#83432f')
    box(a, 5, 2, PAPER, LIGHT, SHADE)
    for sy in (1, -1):
        for sx in (1, -1):
            corner = a[::sy, ::sx]
            paint(corner, (slice(2, 5), slice(2, 5)), '#783d29')
            paint(corner, (slice(2, 4), slice(2, 4)), '#efae54')
            paint(corner, (2 if sy == 1 else 3, 2 if sx == 1 else 3), LIGHT)
    return a


def tile(kind):
    # 목록 줄은 밝고 납작하게, 일반 칩은 오목하게, 선택 칩은 주황 테가 솟게.
    w, h = {'row': (96, 18), 'chip': (28, 27), 'chip_selected': (30, 29)}[kind]
    a = canvas(w, h)
    box(a, 0, 4, INK)
    if kind == 'row':
        box(a, 1, 3, '#f9efdf', '#fffdf3', '#dbc4ac')
    elif kind == 'chip':
        box(a, 1, 3, '#ecdeca', '#b89175', LIGHT)
        box(a, 2, 2, '#ecdeca', '#d8c2a9')
    else:
        box(a, 1, 3, CARAMEL, '#ffad59', '#a94827')
        box(a, 3, 2, '#ffe4b4', LIGHT, '#f4b771')
    return a


def button(primary, state):
    down = state == '_pressed'
    a = canvas(36 if down else 38, 14)
    box(a, 0, 4, INK)
    if state == '_disabled':
        if primary:
            box(a, 1, 3, '#8f796c', '#ad9889', '#6a584f')
        else:
            box(a, 1, 3, '#bfb1a3', '#d3c6b6', '#a08b7a')
    elif down:
        if primary:
            box(a, 1, 3, '#bb5d37', '#8d3e28', '#f3975d')
        else:
            box(a, 1, 3, '#e1c5a5', '#a47759', '#f9e9d2')
    else:
        if primary:
            box(a, 1, 3, CHESTNUT)
            box(a, 1, 3, '#ca6739', '#ffac6b', '#b3552e', bottom=1)
        else:
            box(a, 1, 3, '#a67c5a')
            box(a, 1, 3, '#faead3', LIGHT, '#dbb695', bottom=1)
    return a


def menu(close):
    w = 19 if close else 26
    a = canvas(w, w)
    r = 5 if close else 7
    box(a, 0, r, INK)
    box(a, 1, r - 1, CHESTNUT)
    box(a, 1, r - 1, '#db8850', HONEY, '#b96436', bottom=1)
    box(a, 3, r - 3, '#faead3', LIGHT, '#dfb58b', bottom=1)
    paint(a, (1, slice(r, r + 4)), LIGHT)
    if close:
        y, x = np.mgrid[-4:5, -4:5]
        cross = np.abs(np.abs(x) - np.abs(y)) <= 1
        paint(a[5:14, 5:14], cross, '#dcab80')
        paint(a[4:13, 5:14], cross, INK)
    return a


def disc(a, r, face, light=None, shadow=None, cy=0):
    y, x = np.mgrid[:len(a), :len(a)] - (len(a) - 1) / 2
    y -= cy
    inside = x*x + y*y <= r*r
    paint(a, inside, face)
    if light:
        paint(a, inside & ((x - 1)**2 + (y - 1)**2 > r*r), light)
    if shadow:
        paint(a, inside & ((x + 1)**2 + (y + 1)**2 > r*r), shadow)


def controls():
    # 돌 테와 굴 입구는 같은 반지름. 바깥 선은 상하좌우 한 칸으로 잇는다.
    for name in ('joystick_base', 'btn_act'):
        a = canvas(44, 44)
        if name == 'joystick_base':
            disc(a, 20.8, '#c39873', '#f1cf9e', '#875b48')
            disc(a, 16.7, '#986348', '#84503a', '#eab982')
            disc(a, 15.4, '#674237', '#442624', '#825240')
            # 엄지를 움직일 네 방향의 작은 음각 홈
            for i in range(4):
                rim = np.rot90(a, i)
                paint(rim, (4, slice(20, 24)), '#80503d')
                paint(rim, (3, slice(21, 23)), '#80503d')
                paint(rim, (5, slice(20, 24)), '#edc293')
        else:
            # 석상 돌색에 맞춘 여덟 개의 마름돌. 못 대신 이음새에 밝은 면 한 칸.
            disc(a, 20.8, '#ada194', '#e3daca', '#716360')
            for i in range(4):
                rim = np.rot90(a, i)
                for x, y in [(14, 3), (14, 4), (15, 5), (15, 6),
                             (28, 5), (28, 6), (29, 3), (29, 4)]:
                    paint(rim, (y, x), '#736661')
                    paint(rim, (y, x + 1), '#ddd3c1')
            disc(a, 17.5, '#61514d')
            disc(a, 16.4, '#c9a27b')
            disc(a, 15.8, '#f7e7ce', LIGHT, '#e6c39e', cy=-.6)
        body = a[..., 3] > 0
        edge = np.zeros_like(body)
        for axis in (0, 1):
            edge |= np.roll(body, 1, axis) | np.roll(body, -1, axis)
        paint(a, edge & ~body, INK)
        yield name, a

    a = canvas(20, 20)
    disc(a, 9.8, INK)
    disc(a, 8.8, '#cb8e5a', '#ffdfa3', '#935439')
    disc(a, 7.7, '#f6ca93', '#ffe5b2', '#e6ac75', cy=-.5)
    paw = pattern("""
        ...pp..pp...
        ...pp..pp...
        .p.dd..dd.p.
        ppp......ppp
        .dd......dd.
        .....pp.....
        ....pppp....
        ...plpppp...
        ..pppppppp..
        ..dppppppd..
        ...dd..dd...
    """, p='#774135', d='#512d29', l='#b66c4a')
    a[4:15, 4:16][paw[..., 3] > 0] = paw[paw[..., 3] > 0]
    yield 'joystick_knob', a


def dot(n):
    a = canvas(n, n)
    disc(a, n / 2 - .3, INK)
    disc(a, n / 2 - 1.25, '#bb3434', '#e65c43', '#8b2c2c')
    return a


def clerk():
    # 배지는 아래 흰 채움에 Image.color, 위 선은 독립. 배지 글자 뒤는 순백을 유지한다.
    mask = canvas(11, 11)
    box(mask, 0, 4, '#ffffff')
    line = canvas(11, 11)
    box(line, 0, 4, INK)
    box(line, 1, 3, '#00000000')
    box(mask, 1, 3, '#ffffff', shadow='#e5dbd6')
    yield 'clerk_badge_fill', mask
    yield 'clerk_badge_line', line

    yield 'clerk_gauge', pattern("""
        .#####.
        #ddddd#
        #mfffm#
        #mfffm#
        #mfffm#
        #lllll#
        .#####.
    """, d='#ad896d', m='#dcc4aa', f='#efdfc8', l=CREAM)
    for suffix, colors in (('', ('#ffbb6d', '#e87534', '#ac4626')),
                           ('_green', ('#a7dc88', '#529b58', '#32613d'))):
        # 채움 왼쪽 두 칸만 고정, 오른쪽은 진행량에 따라 자르는 수직 단면.
        yield 'clerk_gauge_fill' + suffix, pattern("""
            .ll
            dff
            .dd
        """, l=colors[0], f=colors[1], d=colors[2])


def negotiation():
    # 홈의 시작은 왼쪽 5, 위 7칸. 타이밍 색 띠와 분리되는 진한 선.
    yield 'nego_bar', pattern("""
        ..#######..
        .#hhhhhhh#.
        #hngpppgnp#
        #hppppppps#
        #hppppppps#
        #hppssspps#
        #hps###sps#
        #hps#d#sps#
        #hpp###pps#
        #hpphhhpps#
        #hppppppps#
        #hngpppgns#
        .#sssssss#.
        ..#######..
    """, h='#f5bb7c', p='#cb8754', s='#89502e', n='#52302a', g='#ffd488', d='#5f372c')
    yield 'nego_bar_tick', pattern("""
        ..........#.........
        ..........#.........
        ..........d.........
    """, d='#63331e')
    yield 'nego_arrow', pattern("""
        ...#####...
        ...#hhs#...
        ...#hfs#...
        ...#hfs#...
        .###hfs###.
        .#hhfffss#.
        ..#hffss#..
        ...#hfs#...
        ....#s#....
        .....#.....
    """, h='#fff6ca', f='#ffcd4c', s='#e27a30')
    # 리본의 접힌 면은 좌우 5칸 안에 둔다.
    end = ['..###', '.#hhh'] + ['.#fff'] * 12 + ['.#sss', '#dd##', '###..']
    mid = '#h' + 'f' * 12 + 's#.'
    rows = [side + m * 87 + side[::-1] for side, m in zip(end, mid)]
    yield 'nego_ribbon', pattern('\n'.join(rows), h='#ffcf8a', f='#ee9556', s='#ca6034', d=CHESTNUT)

    # 꼬리 첫 줄이 몸통 아래 한 줄을 덮는다. 오른쪽으로 뒤집어도 이어지는 색.
    paper = dict(f='#fff3db', h='#fffdf5', s='#e8caa4')
    yield 'bubble', pattern("""
        ..###..
        .#hhh#.
        #hfffs#
        #hfffs#
        #hfffs#
        .#ffs#.
        ..###..
    """, **paper)
    yield 'bubble_tail', pattern("""
        #ffffs#
        #fffs#.
        #ffs#..
        #fs#...
        #s#....
        ##.....
    """, **paper)


def pieces():
    yield 'panel', window()
    for kind in ('row', 'chip', 'chip_selected'):
        yield kind, tile(kind)
    for role in ('primary', 'secondary'):
        for state in ('', '_pressed', '_disabled'):
            yield 'btn_' + role + state, button(role == 'primary', state)
    yield 'btn_menu', menu(False)
    yield 'btn_close', menu(True)
    yield 'red_dot', dot(7)
    yield 'red_dot_count', dot(14)
    yield from controls()
    yield from clerk()
    yield from negotiation()
    yield from icons()


def sprites():
    for name, a in pieces():
        im = Image.fromarray(a)
        yield UI / (name + '.png'), im
        if name in ('bubble', 'bubble_tail'):
            yield SHOP / (name + '.png'), im
    yield RES / 'Actions' / 'release.png', Image.fromarray(release())
    for name, im in artwork():
        if name.startswith(('icon_', 'nego_')):
            folder = UI
        elif name in ('cast', 'strike', 'reel'):
            folder = RES / 'Actions'
        else:
            folder = RES / 'Quests'
        yield folder / (name + '.png'), im


def verify(path, im, spec):
    if path.exists():
        with Image.open(path) as old:
            if im.size != old.size or im.getbbox() != old.getbbox():
                raise ValueError(f'{path}: 크기 또는 투명 여백 변경')
    if path.parent != UI:
        return
    item = spec[path.stem]
    assert im.size == (item['w'], item['h']), path
    if item['border']:
        left, bottom, right, top = item['border']
        a = np.asarray(im)
        mid_x = a[:, left:im.width - right]
        mid_y = a[top:im.height - bottom]
        assert (mid_x == mid_x[:, :1]).all(), path
        assert (mid_y == mid_y[:1]).all(), path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='원본에서 다시 만들어 픽셀 비교')
    args = parser.parse_args()
    spec = json.loads((UI / 'ui_slices.json').read_text(encoding='utf-8'))
    outputs = dict(sprites())
    for path, im in outputs.items():
        verify(path, im, spec)
    for path, im in outputs.items():
        if path.exists():
            with Image.open(path) as prev:
                if np.array_equal(np.asarray(prev.convert('RGBA')), np.asarray(im)):
                    continue
        if args.check:
            raise ValueError(f'{path}: 파일이 없거나 생성 결과와 다름')
        im.save(path)
    print('검증 완료' if args.check else '생성 완료', len(outputs))


if __name__ == '__main__':
    main()
