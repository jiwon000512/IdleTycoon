"""돌·타일 분수. 본체는 고정하고 물줄기와 수면에서만 4프레임 반복한다."""
from pathlib import Path
import sys

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[3] / 'Sprites/World/Plaza/Source~'))
from village_sheet import piece, save

PARTS = {
    'fountain_stone': ((62, 304, 813, 797), (60, 49)),
    'fountain_tile': ((929, 84, 1721, 812), (64, 59)),
}


def fountain(image, tile):
    base = np.array(image)
    y, x = np.indices(base.shape[:2])
    red, green, blue, alpha = base.astype(int).transpose(2, 0, 1)
    if tile:
        # 흰 돌 테두리와 물거품은 불투명. 두 물줄기 안쪽의 배경만 비운다.
        holes = ((y <= 10) | ((y > 19) & (y < 27))) & (base[:, :, :3].min(2) > 235)
        base[holes] = 0

    # 원본 물빛과 포말을 그대로 가져온다. 타일과 돌에 물무늬가 번지지 않도록 분리.
    if tile:
        pool = (x >= 14) & (x <= 49) & (y >= 35) & (y <= 40)
        water, glint = base[38, 32], base[37, 24]
        cx, cy, rx, ry = 31.5, 34, 12, 3
    else:
        pool = (x >= 15) & (x <= 45) & (y >= 20) & (y <= 30)
        water, glint = base[27, 29], base[24, 25]
        cx, cy, rx, ry = 30, 21, 10, 4
    pool &= (green > 110) & (blue > 115) & (alpha > 0)
    blank = base.copy()
    blank[pool & (red > 75)] = water
    stream = (blue > red + 30) & (green > 155) & (alpha > 0)

    frames = []
    for t in range(4):
        frame = blank.copy()

        # 포말 두 줄이 타원으로 퍼져 앞줄이 빠질 때 뒤쪽에서 다음 줄이 올라온다.
        for ring in range(2):
            radius = rx + ring * 5 + t * 1.25
            depth = ry + ring * 2 + t * 0.5
            side = np.abs(x - cx)
            wave = np.hypot(side / radius, (y - cy) / depth)
            gradient = np.hypot(side / radius**2, (y - cy) / depth**2)
            arc = (np.abs(wave - 1) < 0.51 * gradient) & (side >= 3) & (side <= radius - 0.1)
            arc &= (y > cy) & (y >= cy + 1 + ring)
            # 바깥쪽 물결은 양끝부터 옅어지고, 생기는 물결은 가운데로 자란다.
            if ring == 0:
                arc &= (side > 6 - t)
            else:
                arc &= (side < radius - t * 3) & (side > 2 + t)
            frame[pool & arc] = glint

        def light(px, py, w=1, h=1):
            area = (x >= px) & (x < px + w) & (y >= py) & (y < py + h)
            frame[stream & area] = glint

        if tile:
            # 꼭짓점에서 옆으로 벌어졌다가 떨어지는 양쪽 물줄기.
            for sign in (-1, 1):
                sx, sy = ((4, 4), (7, 1), (10, 3), (12, 7))[t]
                light(31 + sign * sx, sy, 2)
            # 아래로 흐르는 반사광은 왼쪽과 오른쪽의 박자를 한 칸 어긋나게 한다.
            for px, phase in ((12, t), (51, (t + 1) % 4)):
                light(px, 21 + phase * 2, 1, 3)
                light(px, 29 + phase * 2, 1, 2)
                light(px - 2 + phase % 2, 34, 2)
                light(px + phase - 3, 36, 3)
        else:
            light(30, 13 - t * 3, 1, 2)
            for sign in (-1, 1):
                sx, sy = ((1, 4), (3, 2), (5, 4), (6, 7))[t]
                light(30 + sign * sx - (sign > 0), sy, 2)
        frames.append(Image.fromarray(frame))
    return frames


if __name__ == '__main__':
    sheet = Image.open(HERE / 'raw/village_fountains.png').convert('RGB')
    for name, (box, size) in PARTS.items():
        frames = fountain(piece(sheet, box, size, hole=40), name == 'fountain_tile')
        for index, frame in enumerate(frames):
            save(frame, HERE.parent / f'{name}_{index}.png', px=2)
        save(frames[0], HERE.parent / (name + '.png'), px=2)
