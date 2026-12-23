"""섬 사이 다리 두 방향. python make_rope_bridge.py [검사용 폴더]

48×48칸, 2px/칸, 가운데 피벗. 기존 9분할 테(좌, 아래, 우, 위)는
세로 (6,8,6,8), 가로 (8,10,8,6)칸. 통로와 양쪽 밧줄이 32칸씩 반복된다.
"""
from pathlib import Path
import sys

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
COLORS = {
    '#': '342020', 'D': '633a2b', 's': '855039', 'm': 'aa6843',
    'b': 'c68455', 'h': 'dfa56d', 'H': 'f4c58d', 'o': '945b40',
    'R': 'ba7441', 'r': 'edac57', 'w': 'ffe4a3', 'W': 'fff3d3',
    'a': '3e5756', 'u': '598583', 't': '86c8bf', 'f': 'cdf3e5',
}
INK = {k: bytes.fromhex(v + 'ff') for k, v in COLORS.items()}
INK[' '] = bytes(4)


def stamp(a, x, y, *pattern):
    for row, line in enumerate(pattern, y):
        a[row, x:x + len(line)] = list(line)


def planks(width):
    """8칸마다 판자 하나. 양쪽 못, 짧은 결, 옹이는 판마다 자리를 달리한다."""
    floor = np.empty((32, width), dtype='U1')
    for i in range(4):
        y = i * 8
        for j, c in enumerate(('hbbbbmsD', 'hbbmmmoD')[i % 2]):
            floor[y + j] = c
        floor[y:y + 7, [0, -1]] = 'o'
        for x in (2, width - 4):
            stamp(floor, x, y + 2, 'hD', 'Ds')
        x = (7, 18, 13, 6)[i]
        stamp(floor, x, y + 2, 'm' * (4 + i))
        stamp(floor, (20, 6, 22, 13)[i], y + 4, 'bbbhh')
        stamp(floor, (4, 15, 8, 21)[i], y, 'HHH')
    stamp(floor, 10, 3, 'boosmb', 'mbbbbm')
    stamp(floor, width - 11, 20, 'osoo', 'mbbm')
    return floor


def rope(n):
    # 두 가닥 밧줄. 4칸 주기라 가로의 마지막 20칸과 세로 24칸도 온전하게 끝난다.
    return np.array([list(s * (n // 4)) for s in ('####', 'rWwR', 'wRRr', '####')])


def vertical():
    a = np.full((48, 48), ' ')
    a[8:40, 6:42] = planks(36)
    # 양 끝 문턱과 가까운 쪽 앞면
    for y, c in enumerate('#Hhbbms', 1):
        a[y, 1:47] = c
    a[7, :] = '#'
    for y, c in enumerate('hhbmDsD#', 40):
        a[y, 1:47] = c
    for x in (0, 42):
        a[8:40, x:x + 6] = np.array(list('DmssoD'))
        a[8:40, x + 1:x + 5] = rope(32).T
        stamp(a, x, 1, ' #####' if x == 0 else '##### ', '#WHhb#', '#bmmD#', '#sosD#', '#wrRr#', '#rwwR#', '######')
        stamp(a, x, 16, 'D####D', '#WHhb#', '#bmoD#', '#wrRr#', '#rwwR#',
              '#bsos#', '#msDs#', '#osDs#', '#sDsD#', 'auuua#', 'tfttua', 'D####D')
        stamp(a, x, 40, '######', '#WHhb#', '#bmoD#', '#wrRr#', '#rwwR#',
              '#bmsD#', '#mosD#', '######')
    for x in (6, 39):
        stamp(a, x, 2, 'mhm', 'mDs', 'sDm')
        stamp(a, x, 41, 'mhm', 'mDs', 'sDm')
    return a


def horizontal():
    a = np.full((48, 48), ' ')
    a[6:38, 8:40] = planks(32).T
    a[5, :] = 'D'
    for y, c in enumerate('DmmsDs#', 38):
        a[y, :] = c
    cord = rope(32)
    for i in range(32):
        # 한 칸 처진 난간. 끝판과 이어지는 0 · 20 · 32칸 지점은 같은 높이.
        drop = 1 if 20 <= i < 29 else 0
        a[1 + drop:5 + drop, i + 8] = cord[:, i]
        a[38 + drop:42 + drop, i + 8] = cord[:, i]
    # 8칸 끝판을 가운데에 맞닿게 한다. 9분할 경계에 빈 열이 없다.
    a[2:42, :8] = np.array(list('#hhbbms#'))
    a[2:42, 40:] = np.array(list('#hbbmos#'))
    for x in (0, 14, 40):
        # 가운데는 물에 잠긴 지지대, 양 끝은 뭍에 걸친 문턱이다.
        base = 'aauuuuaa' if x == 14 else ' ###### '
        stamp(a, x, 0, ' ###### ', '#WHhhhb#', '#bmmmos#', '#wwrRwr#', '#RrrwrR#', '########')
        stamp(a, x, 37, '########', '#WHhhhb#', '#bmmmos#', '#wwrRwr#', '#RrrwrR#',
              '#bmmoss#', '#mosssD#', '#sDsDsD#', base)
    for x in (0, 40):
        stamp(a, x + 3, 7, 'hD', 'Ds')
        stamp(a, x + 3, 33, 'hD', 'Ds')
    stamp(a, 12, 46, 'ftauuauaaatt')
    stamp(a, 12, 47, ' tttffttttt ')
    return a


if __name__ == '__main__':
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else HERE.parent
    for name, cells in [('bridge', vertical()), ('bridge_side', horizontal())]:
        deck = cells[2:] if name == 'bridge' else cells[2:45]
        assert (deck != ' ').all(), name
        data = b''.join(INK[c] for c in cells.flat)
        im = Image.frombytes('RGBA', (48, 48), data).resize((96, 96), Image.Resampling.NEAREST)
        im.save(out / (name + '.png'))
        print(name, im.size)
