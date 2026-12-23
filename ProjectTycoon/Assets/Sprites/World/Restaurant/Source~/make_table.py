# 횟집 2인 탁자. 원본의 찻잔과 젓가락 받침은 나뭇결보다 촘촘해 띠별로 격자를 잡는다.
# 접시 밑변은 그림 위에서 26px. 양쪽 찻잔은 그 아래 27번째 줄부터, 가운데 36px은 비운다.
# 출력: ../table.png(PPU 80, 피벗 밑변 가운데 = 기둥 발끝). 다른 곳에 쓰려면 인자로 경로
# 사용: python make_table.py [출력.png]
import os
import sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..', 'Source~'))
sys.path.insert(0, HERE)
import snap_codex  # noqa: E402
from make_tank import clear_fringe  # noqa: E402


def band(period, start):
    path = os.path.join(HERE, 'raw', 'table_tea.png')
    grid = (15, (87 - 1) % 15, period, (start - 1) % period)
    cells, _ = snap_codex.snap(path, raw=True, fixed=grid, min_hole=40)
    return clear_fringe(cells)


def table():
    top = band(13.4, 92)[:27]
    tea = band(12.14, 89.5)[30:45]
    leg = band(16.75, 89)[-24:]
    out = np.vstack([top, tea, leg])
    out[out[..., 3] == 0] = 0
    assert out.shape == (66, 80, 4)
    return Image.fromarray(out)


if __name__ == '__main__':
    out_path = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '..', 'table.png')
    table().save(out_path)
    print('table.png 80 x 66 px')
