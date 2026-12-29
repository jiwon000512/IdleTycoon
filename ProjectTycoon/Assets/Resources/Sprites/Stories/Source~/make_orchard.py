"""3장 과수원 입구. Codex 원화 한 장을 공통 격자로 읽어 월드 그림 세 장을 만든다."""
from io import BytesIO
from pathlib import Path
import sys

import numpy as np
from PIL import Image

SOURCE = Path(__file__).resolve().parent
sys.path.insert(0, str(SOURCE.parents[3] / 'Sprites' / 'World' / 'Source~'))
from snap_codex import snap

# 원화의 창틀과 가지, 돌 경계에서 잰 공통 주기. 각 조각의 시작점만 따로 잡는다.
PERIOD = 9.54
# 이름, 시트 영역, 가로·세로 시작점
PARTS = (
    ('glass', (0, 0, 1122, 840), 8.9, 1.8),
    ('tree', (0, 840, 560, 1402), 2.0, 5.6),
    ('wall', (560, 840, 1122, 1402), 5.2, 2.8),
)


def sprite(sheet, box, x, y):
    with BytesIO() as buf:
        sheet.crop(box).save(buf, 'PNG')
        # 지붕의 깨진 유리 사이로 보이는 흰 바탕은 뚫고 작은 반사광은 남긴다.
        cells, _ = snap(buf, raw=True, min_hole=4, fixed=(PERIOD, x, PERIOD, y))

    # 같은 산동네 집(make_homes.py)처럼 외곽에 걸친 흰 바탕만 걷어 낸다.
    mask = cells[:, :, 3] != 0
    p = np.pad(mask, 1)
    edge = mask & ~(p[2:, 1:-1] & p[:-2, 1:-1] & p[1:-1, 2:] & p[1:-1, :-2])
    rgb = cells[:, :, :3]
    cells[edge & (rgb.min(2) > 84) & (np.ptp(rgb, axis=2) < 42)] = 0
    cells[~mask] = 0
    image = Image.fromarray(cells.repeat(2, axis=0).repeat(2, axis=1))
    return image.crop(image.getbbox())


if __name__ == '__main__':
    with Image.open(SOURCE / 'raw' / 'orchard.png') as sheet:
        for name, *grid in PARTS:
            result = sprite(sheet, *grid)
            path = SOURCE.parent / f'orchard_{name}.png'
            result.save(path)
            print(path.name, result.width, result.height)
