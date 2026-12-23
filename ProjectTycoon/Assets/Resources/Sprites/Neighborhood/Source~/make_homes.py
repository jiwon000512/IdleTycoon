"""승인 원본 한 장에서 냇물 마을·솔바람 산·호숫가 집을 함께 옮긴다.

Python 3 + Pillow + numpy. 80 PPU, 아래 중앙 기준 계단 (-8,10), 문턱 (-8,22).
원본의 문 중심을 기준으로 양쪽 격자 주기가 달라 두 구간을 따로 읽는다.
"""
from pathlib import Path
from io import BytesIO
import sys

import numpy as np
from PIL import Image

SOURCE = Path(__file__).resolve().parent
WORLD = SOURCE.parents[3] / 'Sprites' / 'World'
sys.path.insert(0, str(WORLD / 'Source~'))
from snap_codex import snap

# 좌우 외곽, 계단 가운데 열, 세로 격자 주기. 아래 계단 끝은 모두 원본 y=647.
HOMES = (
    (SOURCE.parent / 'meadow_home.png', 29, 691, 337, 6.86),
    (SOURCE.parent / 'hill_home.png', 743, 1399, 1058, 7.29),
    (WORLD / 'Plaza/shore_home.png', 1435, 2127, 1749, 7.13),
)


def clear_fringe(a):
    # 흰 바탕과 외곽선에 걸친 반 칸만 투명 처리한다. 안쪽의 밝은 면과 색은 지킨다.
    mask = a[:, :, 3] != 0
    p = np.pad(mask, 1)
    edge = mask & ~(p[2:, 1:-1] & p[:-2, 1:-1] & p[1:-1, 2:] & p[1:-1, :-2])
    rgb = a[:, :, :3]
    a[edge & (rgb.min(2) > 84) & (np.ptp(rgb, axis=2) < 42)] = 0
    a[~mask] = 0


def house(sheet, left, right, door, dy):
    tile = BytesIO()
    sheet.crop((left - 16, 0, right + 16, sheet.height)).save(tile, 'PNG')

    def read(dx, start):
        cells, _ = snap(tile, raw=True, min_hole=40, fixed=(dx, start % dx, dy, 646 % dy))
        return cells

    # 원본의 양쪽 외곽과 계단을 고정. 계단 중심 열은 왼쪽부터 45번째.
    a = read((door - left) / 44.5, 15)
    b = read((right - door) / 52.5, 15 + right - left)
    cells = np.hstack((a[:, :45], b[:, -52:]))
    clear_fringe(cells)
    h, w = cells.shape[:2]
    assert w == 97 and h <= 82
    out = Image.new('RGBA', (198, 164))
    out.paste(Image.fromarray(cells.repeat(2, 0).repeat(2, 1)), (2, 164 - 2*h))
    return out


if __name__ == '__main__':
    image = Image.open(SOURCE / 'raw/three_homes.png')
    for path, *coords in HOMES:
        sprite = house(image, *coords)
        sprite.save(path)
        print(path.name, sprite.size, sprite.getbbox())
