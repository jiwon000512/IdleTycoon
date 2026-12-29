"""참나무 굴 주인공 한정 칸 손질. 점원이 공유하는 *_base.png와 파기 원화는 그대로 둔다.
주인공 PNG만 다시 만들기: python -B wombat_cells.py [미리보기 폴더]
"""
from io import BytesIO

from PIL import Image

from anim_parts import boundary, load


# . 원본 유지. 한 글자는 2×2px, (줄, 열)은 왼쪽 위부터 0 기준.
COLORS = {
    '#': (36, 24, 24), 'n': (60, 60, 60), 'g': (113, 96, 92),
    's': (132, 96, 84), 'm': (156, 120, 108), 't': (183, 146, 127),
    'f': (203, 178, 155), 'l': (230, 203, 174), 'w': (252, 252, 252),
    'p': (212, 142, 129), 'r': (168, 108, 96),
    'b': (184, 146, 118), 'h': (199, 164, 132), 'd': (169, 132, 108),
    'u': (192, 155, 125),  # 기울여도 윤곽을 지키는 바깥 털
}


def paint(a, y, x, *rows, mirror=False):
    for dy, row in enumerate(rows):
        for dx, ch in enumerate(row):
            if ch != '.':
                a[y + dy, x + dx, :3] = COLORS[ch]
                if mirror:
                    a[y + dy, -1 - x - dx, :3] = COLORS[ch]


def coat(a, *boxes):
    """귀 사이에서 볼까지 한 색으로 잇는다. 귀 테두리, 주둥이와 몸의 그늘은 제외."""
    for top, bottom, left, right in boxes:
        area = a[top:bottom, left:right, :3]
        for key in 'fw':
            area[(area == COLORS[key]).all(-1)] = COLORS['b']


def grain(a, y, x):
    paint(a, y, x, '....hh', '...h', 'hh....dd')


def restore_head(a, original, bottom):
    """원본의 진한 선을 귀 안쪽까지 복원한다. 두 그림의 선이 같은 칸은 털색과 결을 유지한다."""
    head = a[:bottom, :, :3]
    source = original[:bottom, :, :3]
    changed = (head == COLORS['#']).all(-1) != (source == COLORS['#']).all(-1)
    head[changed] = source[changed]
    for fur in ((192, 168, 144), (204, 168, 156)):
        head[changed & (source == fur).all(-1)] = COLORS['b']


def restore_poses(view, poses, originals):
    # 귀가 한 칸 늦게 움직여도 눈·코·입을 건드리지 않는 범위. 뒤는 꼬리 위까지.
    height = {'front': 18, 'side': 18, 'back': 28}[view]
    for frames, sources in zip(poses, originals, strict=True):
        for frame, source in zip(frames, sources, strict=True):
            top = (source[..., 3] > 0).any(1).argmax()
            restore_head(frame, source, top + height)


def front(a):
    paint(a, 1, 6, '.mfffm', 'mflllft', 'flpppfm', 'fprrppf', 'mprrrm', '.rrs#', mirror=True)
    paint(a, 2, 18, 'ffffff')
    paint(a, 3, 23, 'ffff', '...ff')
    paint(a, 8, 32, 't', 'uu', '.uu', '..uu', '...u', '...uu', '....u', '....uu', '.....u')
    # 코 윗면과 짧은 주둥이. 눈과 깜빡임 자리는 건드리지 않는다.
    paint(a, 19, 17, 'f#nnng#f', '#nnnngg#', '#nnnnnn#f', '#nnnnnn#f', 'l#nnnn#l')
    paint(a, 21, 14, '..l', '.ll', 'llll', '#llll', '#lllll', 'l##lll', '.ll##l#', '..lllll', '....lll', mirror=True)
    # 앞발을 비빌 때 옮기는 15~26열 안에 손등과 발톱을 함께 둔다.
    paint(a, 31, 15, 'mmmmmm', 'mtttms', 'm#fft#', 'sm#tt#', 'ss#mn#', 'ssssss', mirror=True)
    paint(a, 36, 9, 'ssmmss', 'smtttm', '#tffft#', '#msmtm#', mirror=True)
    coat(a, (2, 5, 13, 29), (5, 31, 0, 42))
    grain(a, 5, 18)


def side(a):
    paint(a, 1, 21, 'mffm', '.ppf', '.rrp', '..rr')
    paint(a, 2, 15, '.mffft', 'mflllf#', 'fppppf#', 'fprrrf#', 'mprrrf#', '.rrr#', '..rr#')
    # 올려다볼 때 이마 선이 한 칸 패이지 않도록 11행 31열은 원래의 외곽선으로 남긴다.
    paint(a, 7, 24, '.uu', '...uu', '....uu', '.....uu', '......u', '.......u', '.......uu', '........u')
    paint(a, 10, 7, '...t', '..t', '.t', '.t', 'tm', 'm', 'm')
    paint(a, 20, 30, '..####', '.#nngg', 'l#nnnn', 'l#nnnn', 'l##nnn', 'll####', 'lllf', '##l')
    paint(a, 22, 27, '..l', '.ll', 'l#l', 'l#l', '.l#', '..l', '...ll')
    # 등에서 이어지는 둥근 그늘과 작은 꼬리.
    paint(a, 21, 7, 'm', '..m', '..m', '...m', '..mmm', '..mmmm', '..mmmmm',
          'sssmmmmmm', '..ssmmmmmmm', '..ssssmmmmmmmmm', '..ssssssmmmmmmm',
          '..ssssssssmmmmmmm', '..ssssssssssmmmm', '..sssssssssssss')
    paint(a, 29, 3, 'lf#', 'ftm#', 'tmm#', '.ss#')
    paint(a, 28, 22, '.tttt', 'mtfftt', 'mttfftm', 'mm#tffm', 'mm#mtftm', 'ssm#mtm', 'ssss#nn')
    paint(a, 37, 12, 'ssmmmmm', '#mtfftm#', '#mmtmsmt#')
    coat(a, (6, 7, 22, 27), (7, 29, 0, 37), (29, 31, 14, 22), (29, 31, 28, 32))
    paint(a, 8, 21, '..hh', '....h', 'hh', '...dd')


def back(a):
    paint(a, 1, 5, '.mfffm', 'mflllft', 'flpppfm', 'fprrppf', 'mprrrmf', 'mprrrm', '.rrrs#', mirror=True)
    paint(a, 3, 20, 'ffffff', '....fff', '......fff')
    # 등 양옆의 털이 한 덩어리로 읽히도록 밝은 면에서 허리까지 둥글게 잇는다.
    paint(a, 14, 2, '...t', '..t', '..t', '.tt', '.tt', '.tt', 'mtt', 'mtt', 'mmt',
          'mmtt', 'mmmtt', 'mmmmtt', 'mmmmmtt', 'mmmmmmmtt', 'mmmmmmmmmttt',
          'smmmmmmmmmmmttttttt', 'ssmmmmmmmmmmmmmmmm', mirror=True)
    paint(a, 9, 33, 'u', 'uu', '.uu', '..u', '...uu', '....u', '....uu', '.....u', '.....uu', '......u')
    paint(a, 33, 17, 'mmm#', 'mm#l', 'm#tf', 'm#mt', 'ss##', mirror=True)
    paint(a, 35, 31, 'mss')
    paint(a, 38, 17, 'ssssssss', 'ssssssss')
    paint(a, 39, 9, 'ssmmss', '#mtttm', 'mtfftm', '#mtmt#', mirror=True)
    coat(a, (3, 7, 12, 30), (7, 31, 0, 42))
    grain(a, 6, 17)


def fur_color(a):
    for fur in ((192, 168, 144), (204, 168, 156)):
        a[(a[..., :3] == fur).all(-1), :3] = COLORS['f']


def hero_base(path, view, *, for_animation=False):
    """기존 Sprite 조립기가 읽을 독립 원본을 메모리에 만든다."""
    a = load(path)
    original = a.copy()
    fur_color(a)
    {'front': front, 'side': side, 'back': back}[view](a)
    # 애니메이션은 회전 다수결에 털색까지 휘말리지 않도록 조립 후에만 선을 복원한다.
    if not for_animation:
        restore_head(a, original, {'front': 17, 'side': 19, 'back': 30}[view])
    a[boundary(a), :3] = COLORS['#']
    image = Image.fromarray(a)
    png = BytesIO()
    image.resize((image.width * 2, image.height * 2), Image.Resampling.NEAREST).save(png, 'PNG')
    png.seek(0)
    return png


def hero_spec(spec, view):
    if view == 'back':
        # 꼬리를 움직인 뒤 복제되는 양 끝 줄에는 선을 남기지 않는다.
        return dict(spec, tail=(32, 38, 17, 24))
    if view != 'side':
        return spec
    near, far = spec['feet']
    # 가까운 발의 새 털색은 먼 발에서 한 톤 낮춘다.
    shade = far['recolor'] + [(COLORS['f'], COLORS['m']), (COLORS['t'], COLORS['s'])]
    return dict(spec, feet=[near, dict(far, recolor=shade)])


def dig_front(low, scoop, throw):
    for a, y in ((low, 20), (scoop, 18)):
        paint(a, y, 14, '.mfffm', 'mflllfm', 'flpppfm', 'fprrppf', 'mprrrm', '.rrs', mirror=True)
        paint(a, y + 7, 42, 'u', 'uu', '.uu', '..u', '..uu', '...u')
    # 두 번 긁는 동안 얼굴 높이만 세 칸 바뀐다.
    for a, y in ((low, 37), (scoop, 34)):
        paint(a, y, 36, '##')
        paint(a, y, 23, '.....####', '....#nnng#', '...#nnnngg#', '..l#nnnnnn#l',
              '.ll#nnnnnn#ll', '#lll#nnnn#lll#', '#llll####llll#', '.##lll##lll##', '..l##l##l##l')
    paint(low, 46, 25, 'fllllllllf')
    paint(scoop, 43, 25, 'ffllllllff')
    paint(low, 45, 18, 'mttt', 'tffftm', 'mnmnm')
    paint(low, 45, 36, 'mttt', 'tffft', 'mnmnm')
    paint(scoop, 43, 19, 'mttm', 'tfftm', 'ffftm', 'mnmnm')
    paint(scoop, 43, 36, 'mttm', 'mtfft', 'mtfff', 'mnmnm')
    paint(throw, 12, 18, 'mflft', 'fpppf', 'mprrpf', '#rrs')
    paint(throw, 13, 39, 'mffm', 'flpf', 'fprrf', '.rrs')
    paint(throw, 21, 24, '.....###', '....#nng#', '...#nnngg#', '..l#nnnnn#l', '.ll#nnnnn#ll',
          'l#ll#nnn#ll#f', 'l#lll###lll#f', '.l##ll#ll##f', '..ll#####ll', '....lllll')
    paint(throw, 19, 13, 'tfft', 'tttm', '.tmm')
    paint(throw, 21, 44, 'tft', 'tfft', 'mttm')
    paint(throw, 28, 17, 'm')
    paint(throw, 44, 21, 'mtmm', 'mttt', 'tfft', 'mtmt', mirror=True)
    for a, y in ((low, 23), (scoop, 21)):
        coat(a, (y, y + 2, 22, 38), (y + 2, y + 4, 19, 40), (y + 4, y + 21, 11, 48))
    coat(throw, (12, 16, 24, 39), (16, 33, 18, 44))
    for a, y in ((low, 23), (scoop, 21), (throw, 12)):
        grain(a, y + 2, 27)


def dig_side(low, scoop, throw):
    for a, y, x in ((low, 17, 40), (scoop, 16, 37)):
        paint(a, y, x, '.mfllfm', 'fppppf', 'fprrrpf', 'mprrrmf', '#rrr#')
        paint(a, 36, 18, 'lf', 'ft', 'tm')
    paint(low, 34, 48, '##', '##')
    paint(low, 35, 48, '.......ng', '...ll#nngg', '..lll#nnnn', '.llll#nnn', 'l#lllll', 'l#lllll', '.l##ll')
    paint(low, 36, 21, 's')
    paint(low, 43, 26, 'mttm', 'tffft', 'mtmtmt')
    paint(low, 42, 37, 'mtttm', 'mtffftm', 'mttttm')
    paint(scoop, 33, 47, '.....ngg', '..ll', '.lll', 'l#lll', 'l#lll', '.l#lll', '..l##l')
    paint(scoop, 43, 25, 'mttm', 'tffft', 'mtmtmt')
    paint(scoop, 41, 35, 'mtttm', 'mtffftm', 'mmttttm')
    paint(throw, 11, 25, 'mfllf', 'fpppf', 'mprrrf', 'mprrrf', '.rrr#')
    paint(throw, 20, 42, '.....ngg', '..ll', 'l#ll', 'l#lll', 'l##lll', '.l#ll')
    paint(throw, 20, 22, 'mft', 'tfft', '.tttm')
    paint(throw, 36, 18, 'lf', 'ft', 'tm')
    paint(throw, 43, 26, 'mttm', 'tffft', 'mtmtmt')
    paint(throw, 44, 36, 'mttm', '.mmm')
    coat(low, (21, 23, 27, 54), (23, 42, 26, 58), (42, 43, 47, 51))
    coat(scoop, (20, 41, 25, 56))
    coat(throw, (11, 14, 31, 48), (14, 33, 27, 49))
    for a, y, x in ((low, 24, 46), (scoop, 23, 43), (throw, 13, 35)):
        paint(a, y, x, '..hh', '....h', 'hh', '...dd')


def dig_back(low, scoop, throw):
    for a, y in ((low, 19), (scoop, 18)):
        paint(a, y, 15, 'mfllft', 'flpppf', 'fprrpf', 'mprrrm', '.rrs#')
        paint(a, y, 37, 'mfllft', 'fppplf', 'fprrpf', 'mprrrm', '.srr')
        paint(a, y + 7, 41, 'uu', '.uu', '..u', '...u', '...uu', '....u')
    paint(low, 40, 26, 'mmmmmmm', 'mm###mm', 'm#tlf#m', '#tffft#', '#mtttm#', 's#####s', 'sssssss')
    paint(low, 47, 13, 'mtt', 'smm')
    paint(low, 47, 44, 'ttm', 'mms')
    paint(low, 47, 18, 'tft', 'mtm', mirror=True)
    paint(scoop, 41, 27, '#ll#', 'tfft', 'mttm')
    paint(scoop, 45, 18, '.ttt', 'tffft', 'mtmt', 'smsm')
    paint(scoop, 45, 35, '.ttt', 'tffft', 'mtmtm', 'smsm')
    paint(throw, 14, 18, 'mfllf', 'fpppf', 'mprrf', 'mprrm', '..rr')
    paint(throw, 13, 37, 'mflf', 'fppf', 'frrp', 'mrrm')
    paint(throw, 20, 14, 'tft', 'tff#', 'mtt#', mirror=True)
    paint(throw, 40, 27, 'mmmmmm', 'm####m', '#tlfm#', '#tfft#', '#mttm#', 's####s', 'ssssss')
    paint(throw, 46, 21, 'mtmm', 'tfft', 'mtmt', mirror=True)
    for a, y in ((low, 21), (scoop, 20)):
        coat(a, (y - 1, y + 2, 21, 37), (y + 2, y + 4, 19, 39), (y + 4, 39, 12, 48))
    coat(throw, (13, 18, 23, 37), (18, 39, 17, 43))
    for a, y in ((low, 21), (scoop, 19), (throw, 13)):
        grain(a, y + 2, 26)


def dig_cells(view, frames):
    """발끝 정렬 뒤 60칸 폭의 세 자세에만 그린다. 반복 순서와 흙은 원화 그대로."""
    height = {'front': 49, 'side': 47, 'back': 50}[view]
    assert all(a.shape[:2] == (height, 60) for a in frames), f'{view} 파기 원본 칸 좌표 확인 필요'
    # 짚기 · 긁기 · 던지기의 첫 눈 줄(뒤는 꼬리 위). 만세는 던지기에서 그대로 가져간다.
    bottoms = {'front': (36, 33, 20), 'side': (34, 31, 18), 'back': (39, 39, 39)}[view]
    originals = [a.copy() for a in frames]
    for a in frames:
        fur_color(a)
    {'front': dig_front, 'side': dig_side, 'back': dig_back}[view](*frames)
    for a, source, end in zip(frames, originals, bottoms, strict=True):
        restore_head(a, source, end)
        a[boundary(a), :3] = COLORS['#']


if __name__ == '__main__':
    import sys
    import make_anim
    import make_cheer
    import make_dig

    issues = []
    views = make_anim.build_wombat(issues)
    if issues:
        raise ValueError(issues)
    if len(sys.argv) > 1:
        make_anim.preview({'wombat': views}, sys.argv[1])
    make_dig.main()
    make_cheer.main()
    print('wombat checks: ok')
