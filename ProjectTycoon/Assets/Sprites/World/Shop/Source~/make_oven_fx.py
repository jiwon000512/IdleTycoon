"""화덕 불꽃 4프레임(8fps)과 굴뚝 연기 12프레임. 한 칸 2px, 피벗은 아래 중앙.
몸체는 make_bakery_set.py에서 생성한다. 불꽃은 몸체와 같은 캔버스에 그린다.
"""
import math
from pathlib import Path

import numpy as np
from PIL import Image

SHOP = Path(__file__).resolve().parents[1]
# 기존 불꽃의 투명 여백을 유지한다. 화구 한 칸 테두리까지 포함한 범위.
OVENS = {'oven': (22, 34, 44, 50), 'oven_2': (21, 43, 47, 60)}
GRAY, GRAY_D, GRAY_LINE = (0xB8, 0xB0, 0xAC), (0x98, 0x90, 0x8C), (0x70, 0x66, 0x62)
WHITE, WHITE_D, WHITE_LINE = (0xF8, 0xF2, 0xEA), (0xDC, 0xD2, 0xC8), (0x9C, 0x8C, 0x84)
GLOW = (107, 43, 34)
RED = (194, 61, 36)
ORANGE = (246, 115, 38)
GOLD = (255, 189, 55)
LIGHT = (255, 240, 160)


def up(a):
    return Image.fromarray(a).resize((a.shape[1] * 2, a.shape[0] * 2), Image.NEAREST)


def mouth(name, box):
    with Image.open(SHOP / f'{name}.png') as body:
        rgb = np.array(body.convert('RGB'))[::2, ::2]
    x0, y0, x1, y1 = box
    mask = np.zeros(rgb.shape[:2], bool)
    mask[y0:y1+1, x0:x1+1] = rgb[y0:y1+1, x0:x1+1].mean(2) < 60
    # 테두리 한 칸을 남겨 밝은 면이 문틀과 붙지 않게 한다.
    return mask & np.roll(mask, 1, 0) & np.roll(mask, -1, 0) & np.roll(mask, 1, 1) & np.roll(mask, -1, 1)


def fire(mask, t):
    out = np.zeros(mask.shape + (4,), np.uint8)
    ys, xs = np.nonzero(mask)
    floor, height = ys.max(), ys.max() - ys.min() + 1
    mid = (xs.min() + xs.max()) / 2
    width = xs.max() - xs.min() + 1
    # 왼쪽 · 가운데 · 오른쪽이 번갈아 솟고 끝이 가늘게 휜다.
    tips = ((.57, .85, .48), (.45, .93, .64), (.55, .74, .70), (.68, .80, .58))
    wind = (1, 0, -1, 0)
    for y, x in zip(ys, xs):
        h = floor - y
        heat = .24 - h / height - .12 * abs(x - mid) / width
        for i, peak in enumerate(tips[t]):
            u = h / (peak * height)
            bend = wind[(t + i) % 4] * 2 * u + math.sin(u * 6 + i + t * math.pi / 2)
            center = mid + (i - 1) * width * .31 + bend
            radius = (.20 if i == 1 else .16) * width
            heat = max(heat, 1 - u - (abs(x - center) / radius) ** 1.55)
        if heat > -.43:
            color = (LIGHT if heat > .76 else GOLD if heat > .43 else
                     ORANGE if heat > .12 else RED if heat > -.15 else GLOW)
            out[y, x] = color + (255,)
    for side, phase in ((-1, t), (1, (t + 2) % 4)):
        x = round(mid + side * (width * .31 - phase))
        y = floor - round(height * .67) - phase
        if mask[y, x]:
            out[y, x] = (GOLD if phase < 2 else ORANGE) + (255,)
    return out


def make_fire():
    for name, box in OVENS.items():
        mask = mouth(name, box)
        for t in range(4):
            up(fire(mask, t)).save(SHOP / f'{name}_fire_{t}.png')


def smoke(t, count, rmax, col, col_d, line, early=1.0):
    # 12프레임 한 바퀴. 퍼프가 굴뚝 입구에서 오른쪽 위로 커지며 올라간다
    L = np.zeros((28, 40, 4), np.uint8)
    for i in range(count):
        p = ((t + i * 12 / count) % 12) / 12
        y = 26 - p * 24
        x = 19.5 + 15 * p ** early + math.sin(p * 5)    # early < 1이면 먼저 옆으로 빠진 뒤 오른다
        r = 1 + p * (rmax - 1)
        for yy in range(28):
            for xx in range(40):
                if (yy - y) ** 2 + (xx - x) ** 2 <= r * r + .5:
                    L[yy, xx] = (col if yy < y + r / 3 else col_d) + (255,)
    f = L[..., 3] > 0
    g = f.copy(); g[1:] |= f[:-1]; g[:-1] |= f[1:]; g[:, 1:] |= f[:, :-1]; g[:, :-1] |= f[:, 1:]
    L[g & ~f] = line + (255,)
    return L


if __name__ == '__main__':
    make_fire()
    for t in range(12):
        # 회색은 타이머를 비켜 가도록 먼저 옆으로 빠진다.
        up(smoke(t, 2, 3.5, GRAY, GRAY_D, GRAY_LINE, .45)).save(SHOP / f'smoke_gray_{t:02d}.png')
        up(smoke(t, 3, 4.5, WHITE, WHITE_D, WHITE_LINE)).save(SHOP / f'smoke_white_{t:02d}.png')
