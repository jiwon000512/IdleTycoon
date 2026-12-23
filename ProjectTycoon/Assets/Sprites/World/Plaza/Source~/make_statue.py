# 광장 석상과 축복 문양. 둘 다 126×130, 아래 가운데, PPU 80.
# python -B make_statue.py  (기존 행동 버튼도 다시 만들 때만 --icon)
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from relic_grid import STONE_SHEET, centers, extract

HERE = Path(__file__).resolve().parent
RES = HERE.parents[3] / 'Resources/Sprites'


def statue():
    # 왼쪽 석상. 이마 발도장, 제단의 양쪽 나선과 그릇의 얇은 테를 원본에 맞춘다.
    xs, ys = centers(779, 63), centers(807, 65)
    xs[18:20] = 229, 240
    ys[29:31] = 361, 374
    ys[52], ys[57], ys[58] = 654, 714, 733
    pins = [
        (38, 2, 485, 22), (30, 9, 381, 125), (30, 10, 381, 134),
        (32, 9, 398, 123), (32, 10, 398, 136), (31, 11, 390, 155), (32, 11, 402, 155),
        (24, 53, 297, 672), (25, 53, 315, 664), (37, 53, 465, 666), (38, 53, 479, 664),
        (27, 56, 332, 706), (35, 56, 441, 706), (4, 57, 48, 721), (59, 57, 736, 719),
        (14, 58, 189, 733),
    ]
    for j, v in enumerate((651, 664, 680, 692, 706, 718, 732), 52):
        pins.extend([(18, j, 238, v), (19, j, 253, v)])
    with Image.open(STONE_SHEET) as sheet:
        return extract(sheet.convert('RGB'), (58, 46, 837, 853), xs, ys, pins)


def grow(mask):
    p = np.pad(mask, 1)
    return mask | p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]


def rune(cells):
    # 원본 음각에만 불이 들어온다. 받침 좌우 나선과 발도장을 같은 금빛으로 잇는다.
    dark = cells[..., :3].mean(2) < 90
    mark = np.zeros_like(dark)
    for x, y, w, h in ((28, 9, 7, 8), (12, 52, 7, 7), (44, 52, 7, 7)):
        mark[y:y+h, x:x+w] = dark[y:y+h, x:x+w]
    assert np.array_equal(mark[52:59, 12:19], mark[52:59, 44:51][:, ::-1])
    glow = np.zeros_like(cells)
    halo = grow(mark)
    glow[grow(halo) & ~dark] = (255, 157, 50, 50)
    glow[halo & ~dark] = (255, 183, 48, 119)
    glow[mark] = (255, 219, 86, 255)
    glow[mark & ~np.roll(mark, 1, axis=0)] = (255, 252, 208, 255)
    return glow


def action_icon():
    LINE = (52, 32, 32)
    STONE = [(88, 80, 78), (122, 114, 108), (156, 148, 138), (190, 182, 170), (222, 216, 204)]
    # 석상 버튼 아이콘(2026-09-30 사용자 선택 A 「돌 웜뱃 얼굴」): 행동 아이콘(UI/Source~/make_act_button.py)처럼 도형 + 바깥 1칸 진갈색 외곽선. 돌 색은 옛 석상과 같다
    im = Image.new('RGBA', (18, 18))
    d = ImageDraw.Draw(im)
    d.ellipse([2, 1, 6, 5], fill=STONE[1] + (255,))
    d.ellipse([11, 1, 15, 5], fill=STONE[1] + (255,))
    d.ellipse([2, 2, 15, 13], fill=STONE[2] + (255,))
    d.rectangle([4, 4, 6, 5], fill=STONE[4] + (255,))            # 머리 위 하이라이트 한 획
    d.rectangle([3, 11, 14, 12], fill=STONE[1] + (255,))         # 턱 그늘
    for x, y in ((5, 8), (12, 8), (8, 10), (9, 10)):              # 눈 · 코 끝
        d.point((x, y), fill=LINE + (255,))
    d.rectangle([7, 8, 10, 9], fill=LINE + (255,))               # 코
    d.rectangle([1, 14, 16, 16], fill=STONE[3] + (255,))         # 받침 판
    d.rectangle([1, 16, 16, 16], fill=STONE[1] + (255,))
    icon = np.asarray(im).copy()
    filled = icon[..., 3] > 0
    grown = filled.copy()
    grown[1:] |= filled[:-1]; grown[:-1] |= filled[1:]; grown[:, 1:] |= filled[:, :-1]; grown[:, :-1] |= filled[:, 1:]
    icon[grown & ~filled] = LINE + (255,)
    Image.fromarray(icon, 'RGBA').save(RES / 'Actions/statue.png')
    print('icon', icon.shape)


if __name__ == '__main__':
    base = statue()
    for path, cells in [(HERE.parent / 'statue.png', base), (RES / 'Relics/statue_rune.png', rune(base))]:
        Image.fromarray(cells.repeat(2, 0).repeat(2, 1)).save(path)
        print(path.name, '126 x 130')
    if '--icon' in sys.argv:
        action_icon()
