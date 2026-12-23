"""월드 시트의 흰 바탕과 색 경계를 기준으로 격자를 읽어 기존 자리로 옮긴다."""
from io import BytesIO
from pathlib import Path
import sys

import numpy as np
from PIL import Image, ImageOps

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / 'Source~'))
from snap_codex import snap


def clear_fringe(a):
    # 흰 바탕과 외곽선에 걸친 반 칸만 투명 처리한다. 안쪽의 밝은 면과 색은 지킨다.
    mask = a[:, :, 3] != 0
    p = np.pad(mask, 1)
    edge = mask & ~(p[2:, 1:-1] & p[:-2, 1:-1] & p[1:-1, 2:] & p[1:-1, :-2])
    rgb = a[:, :, :3]
    a[edge & (rgb.min(2) > 84) & (np.ptp(rgb, axis=2) < 42)] = 0
    a[~mask] = 0


def piece(sheet, box, size, *, hole=5):
    """box는 원본의 외곽선 바깥 경계, size는 부품의 격자 크기. 반 칸까지 그린 시트는 한 칸 1px."""
    w, h = size
    crop = sheet.crop(box)
    dx, dy = crop.width / w, crop.height / h
    tile = BytesIO()
    pad = 48
    ImageOps.expand(crop, pad, 'white').save(tile, 'PNG')
    a, _ = snap(tile, raw=True, min_hole=hole,
                fixed=(dx, (pad - 1) % dx, dy, (pad - 1) % dy))
    clear_fringe(a)
    assert a.shape[:2] == (h, w), box
    return Image.fromarray(a)


def save(sprite, path, *, canvas=None, offset=(0, 0), px=1):
    if canvas:
        tile = Image.new('RGBA', canvas)
        tile.paste(sprite, offset)
        sprite = tile
    out = sprite.resize((sprite.width * px, sprite.height * px), Image.Resampling.NEAREST)
    out.save(path)
    print(path.name, out.size, out.getbbox())
