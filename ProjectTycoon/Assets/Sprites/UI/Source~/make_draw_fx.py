# 뽑기 원석(68×66 UI칸)의 금 세 장, ★2 민트 · 나머지 금빛, 파편 일곱 장.
# make_draw_stone.py 실행 뒤 python -B make_draw_fx.py. 공용 빛살 · 반짝임 · 섬광은 --all.
from collections import deque
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..')
INK = (52, 32, 32)
LIGHT = {
    'gold': [(255, 155, 33), (255, 220, 63), (255, 254, 207)],
    'mint': [(13, 191, 158), (72, 255, 213), (226, 255, 246)],
}
RAYS = {'gold': [(244, 224, 160), (232, 196, 104)], 'mint': [(206, 244, 228), (150, 222, 196)]}
SPARK = [['.w.', 'www', '.w.'],
         ['..c..', '..w..', 'cwwwc', '..w..', '..c..'],
         ['...c...', '...c...', '..cwc..', 'ccwwwcc', '..cwc..', '...c...', '...c...']]
CX, CY = 33, 36

# 원석의 결을 따라 결정 무리 사이를 가른다. 충격점부터 시계 방향.
FAULTS = [
    [(37, 34), (39, 31), (40, 28), (38, 26), (35, 23), (36, 20), (31, 17), (33, 13), (31, 9), (35, 6), (30, 4), (30, 0)],
    [(36, 37), (42, 35), (45, 36), (50, 30), (56, 31), (58, 28), (61, 28), (65, 24)],
    [(38, 40), (41, 39), (44, 42), (48, 40), (52, 44), (58, 41), (62, 44), (68, 44)],
    [(34, 39), (33, 42), (36, 45), (35, 47), (39, 53), (38, 58), (33, 61), (35, 66)],
    [(31, 41), (30, 43), (24, 46), (25, 49), (19, 54), (20, 57), (16, 62)],
    [(29, 39), (27, 41), (22, 42), (19, 46), (13, 44), (11, 47), (3, 49)],
    [(29, 34), (28, 30), (22, 27), (19, 22), (13, 21), (8, 16)],
]
# 프리팹 파편 0~6의 순서. 각 자리에서 금에 닿지 않는 한 점.
SEEDS = [(47, 14), (22, 13), (9, 32), (55, 38), (49, 54), (29, 54), (14, 51)]
stone = np.asarray(Image.open(os.path.join(OUT, 'draw_stone.png')).convert('RGBA')).copy()
H, W = stone.shape[:2]
mask = stone[..., 3] > 0


def save(a, name):
    Image.fromarray(a.astype(np.uint8)).save(os.path.join(OUT, name + '.png'))
    print(name, a.shape[1], 'x', a.shape[0])


def walk(points):
    # 8방향 한 줄로 이어 4방향으로는 건널 수 없는 경계를 만든다.
    path = [(CX, CY)]
    for x, y in points:
        x0, y0 = path[-1]
        length = max(abs(x - x0), abs(y - y0))
        for k in range(1, length + 1):
            u = x0 + round(k * (x - x0) / length)
            v = y0 + round(k * (y - y0) / length)
            if not (0 <= u < W and 0 <= v < H and mask[v, u]):
                return path
            path.append((u, v))
    return path


def grow(m):
    p = np.pad(m, 1)
    return (m | p[2:, 1:-1] | p[:-2, 1:-1] | p[1:-1, 2:] | p[1:-1, :-2]) & mask


def cracks(paths):
    # 첫 타는 세 갈래, 다음 타에 잔금이 합류하고 마지막에 틈이 열린다.
    for stage, lengths in enumerate(((0, 10, 0, 8, 0, 0, 10), (14, 20, 10, 20, 9, 13, 20), tuple(map(len, paths)))):
        wall = np.zeros_like(mask)
        for path, length in zip(paths, lengths):
            for x, y in path[:length]:
                wall[y, x] = True
        edge = grow(wall)
        face = np.zeros_like(stone)
        face[edge & np.roll(wall, -1, 0)] = (255, 216, 159, 255)
        face[edge & np.roll(wall, 1, 0)] = (115, 70, 55, 255)
        face[wall] = (*INK, 255)
        save(face, 'draw_crack_%d' % stage)

    # 석상과 같은 발도장도 마지막 타에 함께 빛난다.
    paw = np.zeros_like(mask)
    paw[27:35, 30:38] = stone[27:35, 30:38, :3].mean(2) < 90
    inner = np.zeros_like(wall)
    for path in paths:
        for x, y in path[:len(path) * 2 // 3]:
            inner[y, x] = True
    for name, (rim, light, core) in LIGHT.items():
        glow = np.zeros_like(stone)
        glow[grow(edge)] = (*rim, 65)
        glow[edge] = (*rim, 186)
        glow[wall] = (*light, 255)
        glow[grow(inner)] = (*light, 213)
        glow[inner] = (*core, 255)
        glow[grow(paw) & ~paw & ~inner] = (*rim, 110)
        glow[paw] = (*core, 255)
        save(glow, 'draw_crack_glow_' + name)
    return wall


def pieces(wall):
    # 각 파편 안쪽에서부터 채우고 마지막에 금 위를 가장 가까운 이웃에 배정한다.
    labels = np.full(mask.shape, -1)
    queue = deque()
    for i, (x, y) in enumerate(SEEDS):
        assert mask[y, x] and not wall[y, x]
        labels[y, x] = i
        queue.append((x, y))

    def fill(area):
        while queue:
            x, y = queue.popleft()
            for u, v in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= u < W and 0 <= v < H and area[v, u] and labels[v, u] < 0:
                    labels[v, u] = labels[y, x]
                    queue.append((u, v))
        assert np.array_equal(labels >= 0, area)

    fill(mask & ~wall)
    queue.extend((x, y) for y, x in zip(*np.nonzero(grow(wall) & ~wall)))
    fill(mask)
    for i in range(len(SEEDS)):
        part = labels == i
        out = np.zeros_like(stone)
        out[part] = stone[part]
        out[part & grow(mask & ~part)] = (*INK, 255)
        save(out, 'draw_piece_%d' % i)
        ys, xs = np.nonzero(part)
        print('  dir', round(xs.mean() - CX, 1), round(ys.mean() - CY, 1))


def rays():
    n = 120
    c = (n - 1) / 2
    y, x = np.mgrid[0:n, 0:n]
    r = np.hypot(x - c, y - c)
    for col, (ci, co) in RAYS.items():
        for i, ph in enumerate((0, 7.5)):
            ang = (np.degrees(np.arctan2(y - c, x - c)) + 360 + ph) % 30
            wedge = (ang < 15) & (r <= 58) & (r >= 6)
            a = np.zeros((n, n, 4), np.uint8)
            a[wedge & (r < 38)] = ci + (255,)
            a[wedge & (r >= 38)] = co + (255,)
            save(a, 'draw_rays_%s_%d' % (col, i))


def sparks():
    for col, (ci, co) in RAYS.items():
        for i, rows in enumerate(SPARK):
            n = len(rows)
            a = np.zeros((n, n, 4), np.uint8)
            for y, row in enumerate(rows):
                for x, ch in enumerate(row):
                    if ch == 'w':
                        a[y, x] = (255, 255, 250, 255)
                    elif ch == 'c':
                        a[y, x] = co + (255,)
            save(a, 'draw_spark_%s_%d' % (col, i))


def flash():
    n = 61
    yy, xx = np.mgrid[0:n, 0:n] - 30
    a = np.zeros((n, n, 4), np.uint8)
    a[xx ** 2 + yy ** 2 <= 30.3 ** 2] = (255, 253, 246, 255)
    save(a, 'draw_flash')


if __name__ == '__main__':
    pieces(cracks([walk(points) for points in FAULTS]))
    if '--all' in sys.argv:
        rays()
        sparks()
        flash()
