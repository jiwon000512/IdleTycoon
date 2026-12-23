# 석상 · 뽑기 원석 · 유물 시트의 칸 중심을 맞춰 snap_codex 원본 모드로 옮긴다.
from io import BytesIO
from pathlib import Path
import sys

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
STONE_SHEET = HERE / 'raw/statue_ore.png'
sys.path.insert(0, str(HERE.parents[1] / 'Source~'))
import snap_codex


def centers(length, count):
    return (np.arange(count) + 0.5) * length / count


def extract(sheet, rect, xs, ys, pins=(), min_hole=40):
    # 시트 안에서 칸의 주기가 국소적으로 흔들린다. 두 색의 경계에 걸친 칸은
    # 측정 중심 ±3px에서 밝기 변화와 이동량이 가장 작은 중앙 5×5를 쓴다.
    src = np.pad(np.asarray(sheet.crop(rect)), ((6, 6), (6, 6), (0, 0)), constant_values=255)
    w, h = len(xs), len(ys)
    x, y = np.meshgrid(np.rint(xs).astype(int) + 6, np.rint(ys).astype(int) + 6)
    cx, cy = x.copy(), y.copy()
    best = np.full((h, w), np.inf)
    for dy in range(-3, 4):
        for dx in range(-3, 4):
            xx = x[..., None, None] + dx + np.arange(-2, 3)
            yy = y[..., None, None] + dy + np.arange(-2, 3)[:, None]
            block = src[yy, xx].mean(axis=4)
            score = np.ptp(block, axis=(2, 3)) + 3 * (dx * dx + dy * dy)
            better = score < best
            best[better] = score[better]
            cx[better] = x[better] + dx
            cy[better] = y[better] + dy

    # 손잡이 구멍, 문양처럼 칸이 좁은 부분은 원본에서 직접 잰 중심에 고정.
    for i, j, u, v in pins:
        cx[j, i], cy[j, i] = u + 6, v + 6

    # 중앙 5×5가 그대로 들어가도록 8px 간격에 원본 조각을 놓는다. 바깥에 흰 한 칸.
    xx = cx[..., None, None] + np.arange(-4, 4)
    yy = cy[..., None, None] + np.arange(-4, 4)[:, None]
    grid = src[yy, xx].transpose(0, 2, 1, 3, 4).reshape(h * 8, w * 8, 3)
    buf = BytesIO()
    Image.fromarray(np.pad(grid, ((8, 8), (8, 8), (0, 0)), constant_values=255)).save(buf, 'PNG')
    cells, _ = snap_codex.snap(buf, fixed=(8, -1, 8, -1), raw=True, min_hole=min_hole)
    assert cells.shape[:2] == (h, w), rect
    cells[cells[..., 3] == 0] = 0
    return cells
