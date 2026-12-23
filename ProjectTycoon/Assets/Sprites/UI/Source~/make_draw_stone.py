# 석상과 한 시트로 그린 반짝돌 원석. python -B make_draw_stone.py 다음에 make_draw_fx.py 실행.
from pathlib import Path
import sys

from PIL import Image

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / 'World/Plaza/Source~'))
from relic_grid import STONE_SHEET, centers, extract


if __name__ == '__main__':
    with Image.open(STONE_SHEET) as sheet:
        cells = extract(sheet.convert('RGB'), (918, 60, 1724, 840),
                        centers(806, 68), centers(780, 66), [(35, 31, 428, 372)])
    Image.fromarray(cells).save(HERE.parent / 'draw_stone.png')
    print('draw_stone', cells.shape[1], 'x', cells.shape[0])
