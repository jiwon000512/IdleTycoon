"""4단계 낚시터의 물가 소품, 낚은 물고기와 강화 칩. python make_riverside.py [검사용 폴더]
설치 전 의자만 만들 때는 python make_riverside.py --seat-preview [검사용 폴더]

raw/riverside_*.png는 기존 스프라이트를 같은 간격으로 놓고 그 위에 그린 원본이다.
잘린 그림마다 격자 시작을 따로 잡아 눈, 수염, 매듭과 한 칸짜리 흰 빛을 남긴다.
기존 아이템 세 장만 반 칸, 나머지는 한 칸 2px. 물속 그림자는 별도다.
"""
from argparse import ArgumentParser
from io import BytesIO
from pathlib import Path
import sys

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
WORLD = HERE.parent.parent
RES = WORLD.parents[1] / 'Resources' / 'Sprites'
sys.path.insert(0, str(WORLD / 'Source~'))
from snap_codex import snap


# 시트 안의 여백 포함 영역, 원본 격자(주기와 첫 칸의 좌상단 x, y), 출력 px.
SHEETS = {
    'fish': [
        ('Items/fish_minnow', (40, 30, 410, 300), (6.4373, 73.448, 6.2925, 69), (36, 25)),
        ('Items/fish_crucian', (480, 10, 920, 325), (6.4, 104.688, 6.5002, 47.4515), (45, 36)),
        ('Items/fish_catfish', (980, 15, 1500, 325), (6.5078, 50, 6.4758, 50.4515), (58, 35)),
        ('Bosses/king_catfish', (95, 300, 1450, 1024), (13.0801, 66.249, 13.1734, 35.332), (184, 100)),
    ],
    'props': [
        ('seat', (40, 40, 520, 505), (17.6295, 86.2495, 17.5429, 67.515), (34, 36)),
        ('bank_bucket', (570, 0, 1020, 495), (17.1654, 67.156, 18.3582, 43.281), (36, 44)),
        ('bank_pebbles', (1050, 100, 1520, 400), (18.8805, 66.417, 20.5181, 59.705), (36, 18)),
        ('debris_pot', (185, 505, 775, 1003), (18.5, 98, 18.4, 80), (46, 36)),
        ('debris_log', (795, 545, 1490, 1003), (17.9566, 59.96, 19.318, 77.825), (58, 30)),
    ],
    'rods': [
        ('Rods/bamboo', (0, 0, 450, 809), (17.5, 54.1, 17.6912, 145.529), (40, 60)),
        ('Rods/iron', (450, 0, 860, 809), (15.352, 36.936, 17.591, 141.8575), (42, 60)),
        ('Rods/bait', (860, 0, 1320, 809), (17.7344, 53.508, 17.9383, 141.8225), (38, 60)),
        ('Rods/net', (1320, 0, 1942, 809), (16.8609, 31.38, 16.6, 117.352), (64, 68)),
    ],
}

# 수염과 꼬리지느러미 사이, 두 손잡이 안에 갇힌 흰 바탕. 눈과 광택은 범위 밖이다.
HOLES = {
    'Bosses/king_catfish': [(79, 15, 92, 32), (15, 21, 21, 26)],
    'bank_bucket': [(0, 0, 18, 6)],
    'debris_pot': [(17, 0, 23, 18)],
}


def edge(mask):
    p = np.pad(mask, 1)
    return mask & ~(p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:])


def align_edge(cells, source, grid):
    """선과 흰 바탕을 함께 읽은 경계 칸만 1/4칸 이내에서 다시 맞춘다.
    항상 원본 중앙 절반의 중앙값을 쓴다. 선을 못 찾은 바탕 번짐은 지운다.
    """
    sx, x, sy, y = grid
    shifts = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)]
    mixed = edge(cells[..., 3] > 0) & (cells[..., :3].mean(2) >= 80)
    for row, col in zip(*np.nonzero(mixed)):
        for dx, dy in shifts:
            left = x + (col + dx / 4) * sx
            top = y + (row + dy / 4) * sy
            patch = source[int(top + sy / 4):int(top + sy * .75) + 1,
                           int(left + sx / 4):int(left + sx * .75) + 1]
            rgb = np.median(patch.reshape(-1, 3), axis=0).round()
            if rgb.mean() < 80:
                cells[row, col, :3] = rgb
                break
        else:
            cells[row, col] = 0


def extract(src, name, grid):
    buf = BytesIO()
    src.save(buf, 'PNG')
    sx, x, sy, y = grid
    fixed = sx, (x - 1) % sx, sy, (y - 1) % sy
    cells, _ = snap(buf, raw=True, fixed=fixed, min_hole=40)
    for x0, y0, x1, y1 in HOLES.get(name, ()):
        part = cells[y0:y1, x0:x1]
        part[part[..., :3].min(2) > 220] = 0
    align_edge(cells, np.asarray(src), grid)
    cells[cells[..., 3] == 0] = 0
    assert cells[edge(cells[..., 3] > 0), :3].mean(1).max() < 80, name
    px = 1 if name.startswith('Items/') else 2
    return Image.fromarray(cells.repeat(px, 0).repeat(px, 1))


def save_seat_preview(seat, folder):
    """설치 전 의자는 기존 17×18칸의 색과 모양을 두고 알파만 굽는다. 피벗은 중앙."""
    assert seat.size == (34, 36)
    cells = np.array(seat)[::2, ::2].copy()
    visible = cells[..., 3] > 0
    line = cells[..., :3].mean(2) < 80
    alpha = cells[..., 3]
    alpha[:8] = 150   # 틸 천과 양쪽 기둥
    alpha[8:] = 186   # 교차 다리와 발
    alpha[line] = 220
    alpha[~visible] = 0
    preview = Image.fromarray(cells.repeat(2, 0).repeat(2, 1))
    preview.save((folder or RES / 'Riverside') / 'seat_preview.png')
    print('seat_preview', preview.size)


def build(folder=None):
    for sheet, specs in SHEETS.items():
        src = Image.open(HERE / 'raw' / f'riverside_{sheet}.png').convert('RGB')
        for name, box, grid, size in specs:
            icon = extract(src.crop(box), name, grid)
            assert icon.size == size and icon.getbbox() == (0, 0, *size), name
            base = HERE.parent if sheet == 'props' else RES
            path = (folder / Path(name).name if folder else base / name).with_suffix('.png')
            icon.save(path)
            print(name, icon.size)
            if name == 'seat':
                save_seat_preview(icon, folder)


if __name__ == '__main__':
    parser = ArgumentParser()
    parser.add_argument('folder', nargs='?', type=Path)
    parser.add_argument('--seat-preview', action='store_true')
    args = parser.parse_args()
    if args.seat_preview:
        with Image.open(HERE.parent / 'seat.png') as seat:
            save_seat_preview(seat.convert('RGBA'), args.folder)
    else:
        build(args.folder)
