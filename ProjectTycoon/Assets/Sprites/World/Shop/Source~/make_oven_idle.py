"""화덕 상태 표식. 밭에서도 쓰는 아래 화살표와 공용 타이머 원판 위의 체크."""
from pathlib import Path

import numpy as np
from PIL import Image

SHOP = Path(__file__).resolve().parents[1]
PALETTE = {
    '#': (52, 32, 32), 'w': (255, 250, 226), 'y': (255, 215, 104), 's': (221, 130, 55),
    'd': (37, 74, 49), 'g': (83, 167, 88), 'h': (161, 217, 99),
}
ARROW = (
    '...#####...',
    '...#www#...',
    '...#wyy#...',
    '####wyy####',
    '#wwyyyyyyy#',
    '.#yyyyyys#.',
    '..#yyyys#..',
    '...#yss#...',
    '....#s#....',
    '.....#.....',
)
CHECK = (
    '..........dd.',
    '.........dhgd',
    '........dhggd',
    '.......dhggd.',
    '.dd...dhggd..',
    'dhgd.dhggd...',
    'dhggdhggd....',
    '.dhggggd.....',
    '..dgggd......',
    '...dgd.......',
    '....d........',
)


def stamp(canvas, rows, x0, y0):
    for y, row in enumerate(rows, y0):
        for x, key in enumerate(row, x0):
            if key in PALETTE:
                canvas[y, x] = PALETTE[key] + (255,)
    return Image.fromarray(np.repeat(np.repeat(canvas, 2, 0), 2, 1))


def make_marks():
    stamp(np.zeros((10, 11, 4), np.uint8), ARROW, 0, 0).save(SHOP / 'oven_empty_mark.png')
    with Image.open(SHOP / 'oven_timer_00.png') as dial:
        plate = np.array(dial.convert('RGBA'))[::2, ::2]
    # 타이머의 축을 주변의 크림색으로 메운다. 실제 빵은 화덕 앞에 따로 얹는다.
    plate[9:11, 9:11] = plate[8, 8]
    stamp(plate, CHECK, 4, 5).save(SHOP / 'oven_ready_mark.png')


if __name__ == '__main__':
    make_marks()

