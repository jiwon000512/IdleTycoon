"""솔바람 산 주거 골목의 소나무. Codex 이미지 생성 원본을 한 칸 1px로 옮긴다."""
from pathlib import Path
import sys

from PIL import Image

SOURCE = Path(__file__).resolve().parent
sys.path.insert(0, str(SOURCE.parents[3] / 'Sprites' / 'World' / 'Source~'))
from snap_codex import snap


if __name__ == '__main__':
    # 원본에서 측정한 가로·세로 주기와 시작점. 줄기 끝과 잔가지가 격자에 걸리지 않게 고정한다.
    cells, _ = snap(SOURCE / 'raw' / 'pine.png', raw=True, min_hole=40,
                    fixed=(8.57, 3.75, 8.459, 5.0))
    tree = Image.fromarray(cells)
    tree.save(SOURCE.parent / 'pine.png')
    print('pine.png', tree.width, tree.height)
