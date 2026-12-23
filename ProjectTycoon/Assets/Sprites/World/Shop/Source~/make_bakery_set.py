"""빵집 · 배달 · 농장. Pillow와 numpy가 있는 Python에서 -B make_bakery_set.py 실행.
내장 imagegen으로 기존 칸 그림을 확대해 참조한 묶음 원본 5장. 한 장에 섞인 소품도
각자 원본 격자로 옮긴다. 도형 표식과 불꽃은 make_oven_idle · make_oven_fx에서 만든다.
"""
from io import BytesIO
from pathlib import Path
import sys

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
SHOP = HERE.parent
WORLD = SHOP.parent
FARM = WORLD / 'Farm'
RES = WORLD.parents[1] / 'Resources' / 'Sprites'
INTERIOR = RES / 'Interiors'
BREAD = RES / 'Shop' / 'Breads'
sys.path.insert(0, str(WORLD / 'Source~'))
from snap_codex import snap

OVENS = HERE / 'raw/bakery_ovens.png'
WOOD = HERE / 'raw/bakery_wood.png'
GOODS = BREAD / 'Source~/raw/bakery_goods.png'
DELIVERY = INTERIOR / 'Source~/raw/delivery.png'
HARVEST = FARM / 'Source~/raw/harvest.png'

# 시트, 원본 구역, 가로 주기·시작점과 세로 주기·시작점. 시작점은 각 구역 왼쪽 위 기준.
PARTS = {
    INTERIOR / 'cart': (DELIVERY, (0, 0, 755, 555), (10.4531, 5.6406, 10.3611, 3.6667)),
    INTERIOR / 'cart_load': (DELIVERY, (755, 0, 1431, 555), (10.5556, 3.1111, 11, 6)),
    SHOP / 'shelf_sign': (DELIVERY, (0, 555, 418, 1099), (13.36, 12, 13.75, 9)),
    INTERIOR / 'bakery_awning': (DELIVERY, (418, 555, 1431, 1099), (12.88, .25, 13.5, 1.75)),
    SHOP / 'oven': (OVENS, (0, 0, 887, 887), (11.34, 10, 11.25, 7.5)),
    SHOP / 'oven_2': (OVENS, (887, 0, 1774, 887), (11.18, 5.2, 11.3, 8.3)),
    SHOP / 'shelf': (WOOD, (0, 0, 751, 523), (11.44, 3.8, 11.65, 3)),
    SHOP / 'bakery_prop_bread_rack': (WOOD, (751, 0, 1502, 523), (11.42, 3.7, 11.57, 4)),
    INTERIOR / 'dough_board': (WOOD, (0, 523, 751, 1047), (11.49, 1.1, 11.66, 7.2)),
    SHOP / 'bakery_prop_chalkboard': (WOOD, (751, 523, 1502, 1047), (11.47, 1.6, 11.57, 3.8)),
    BREAD / 'b01': (GOODS, (0, 0, 512, 512), (16, 15, 16, 15)),
    BREAD / 'b02': (GOODS, (512, 0, 1024, 512), (16, 15, 16, 7)),
    BREAD / 'b03': (GOODS, (1024, 0, 1536, 512), (16, 15, 16, 7)),
    WORLD / 'coin': (GOODS, (0, 512, 512, 1024), (16, 15, 16, 15)),
    SHOP / 'poop_0': (GOODS, (512, 512, 1024, 1024), (16, 7, 16, 7)),
    RES / 'Actions/clean': (GOODS, (1024, 512, 1536, 1024), (18.37246, .9883, 17.7195, 17.658)),
    SHOP / 'bakery_prop_wheat_barrel': (HARVEST, (0, 0, 493, 775), (10.55, 5.7, 13.12, 6.5)),
    SHOP / 'bakery_prop_baker': (HARVEST, (493, 0, 1140, 775), (10.7, 1.5, 12.25, .35)),
    FARM / 'farm_prop_sack': (HARVEST, (0, 775, 640, 1380), (12.07, 10.5, 13.39, 0)),
    FARM / 'farm_prop_tools': (HARVEST, (640, 775, 1140, 1380), (12.1, 2.4, 12.09, 6.75)),
}


def border(mask):
    pad = np.pad(mask, 1)
    return mask & ~(pad[1:-1, :-2] & pad[1:-1, 2:] & pad[:-2, 1:-1] & pad[2:, 1:-1])


def median(rgb, x, y, width, height):
    part = rgb[round(y - height / 4):round(y + height / 4),
               round(x - width / 4):round(x + width / 4)]
    return np.median(part.reshape(-1, 3), axis=0).round().astype(np.uint8)


def align_edge(a, source, grid):
    # 긴 시트에서 반 칸씩 어긋난 흰 바탕과 선 경계만 원본의 국소 격자로 다시 읽는다.
    # 밝은 번짐 뒤에 외곽선이 이미 있으면 배경. 나머지는 가장 가까운 선의 중앙값 그대로.
    dx, phase_x, dy, phase_y = grid
    ys, xs = np.nonzero(source.mean(2) < 80)
    x0 = phase_x + 1 + round((xs.min() - phase_x - 1) / dx) * dx
    y0 = phase_y + 1 + round((ys.min() - phase_y - 1) / dy) * dy
    lum = a[:, :, :3].mean(2)
    outer = border(a[:, :, 3] > 0)
    for y, x in zip(*np.where(outer & (lum >= 80))):
        if lum[y, x] > 145 and np.ptp(a[y, x, :3]) < 30:
            a[y, x] = 0
    rim = border(a[:, :, 3] > 0)
    for y, x in zip(*np.where(rim & (lum >= 80))):
        cx, cy = x0 + (x + .5) * dx, y0 + (y + .5) * dy
        for j, i in OFFSETS:
            sample = median(source, cx + dx * i / 5, cy + dy * j / 5, dx, dy)
            if sample.mean() < 76:
                a[y, x, :3] = sample
                break


OFFSETS = sorted(((j, i) for j in range(-4, 5) for i in range(-4, 5)),
                 key=lambda p: p[0] ** 2 + p[1] ** 2)


def extract(path):
    sheet, rect, grid = PARTS[path]
    with Image.open(sheet) as im:
        crop = im.crop(rect).convert('RGB')
    buf = BytesIO()
    crop.save(buf, format='PNG')
    a, _ = snap(buf, fixed=grid, raw=True, min_hole=40)
    rgb = np.asarray(crop)
    if path.name == 'farm_prop_tools':
        # 삽 손잡이와 두 자루 사이에 갇힌 바탕. 날에 있는 반사는 보존한다.
        a[4:6, 5:8] = 0
        a[27:32, 10:13][a[27:32, 10:13, :3].min(2) > 200] = 0
    if path.name == 'poop_0':
        a[:5] = 0
    align_edge(a, rgb, grid)
    a[a[:, :, 3] == 0] = 0
    return a, rgb


def detail(rgb, xs, ys, w, h):
    return np.array([[median(rgb, x, y, w, h) for x in xs] for y in ys])


def cart_back(side):
    # 옆면에서 손잡이를 뺀 뒤 적재함과 버팀쇠를 좌우로 조립한다. 원점은 양 바퀴 사이.
    # 뒷면 폭 44칸. 윗단과 앞쪽 턱의 높이는 그대로여서 바구니의 높이도 같다.
    rear = np.zeros_like(side)
    half = side[:25, :22].copy()
    # 바퀴가 가렸던 판자는 온전히 보이는 가운데 띠로 잇는다.
    half[17:22, 3:] = np.tile(side[17:22, 21:25], (1, 5, 1))[:, :19]
    half[17:21, 7:12] = side[10:14, 7:12]
    half[21, 7:12] = side[9, 7:12]
    half[22, 2:] = side[22, 2]
    half[23:25, :3] = 0
    half[23:25, 3:] = side[23:25, 21:22]
    half[23, 3] = side[23, 3]

    # 바퀴는 뒤에서 보이는 철테의 폭만 남긴다. 색은 원본의 철테, 축, 못에서 가져온다.
    colors = {'#': side[0, 4], 's': side[24, 4], 't': side[33, 6], 'l': side[18, 11],
              'g': side[13, 9], 'h': side[26, 11]}
    tread = (
        '..####..',
        '.#llll#.',
        '.#lsss#.',
        '.#lsss#.',
        '.#ssss#.',
        '.#sttt#.',
        '.#ssss#.',
        '.#ssss#.',
        '##ssss#.',
        '#g#stt#.',
        '#h#stt#.',
        '#g#stt#.',
        '##sstt#.',
        '.#ssss#.',
        '.#sstt#.',
        '.#sttt#.',
        '.#sttt#.',
        '.#tttt#.',
        '..####..',
    )
    rear[25:31, 9:32] = side[0, 4]
    rear[26:30, 9:32] = side[[14, 15, 16, 23], 21:22]
    rear[25:30, 16:21] = side[9:14, 7:12]
    for y, row in enumerate(tread, 17):
        for x, key in enumerate(row, 3):
            if key != '.':
                rear[y, x] = colors[key]
    rear[:25, 10:32] = half
    rear[:, 32:] = rear[:, 31::-1]
    return rear


def shelf_cloth(a):
    # 윗판은 꿀빛으로 낮추고 왼쪽 반사광은 남긴다. 빵 밑변은 발끝에서 23칸 위다.
    a[5, 5:49, :3] = a[6:12, 49, :3] = (198, 141, 91)
    top = a[6:12, 5:49, :3]
    top[top[:, :, 2] < 220] = (239, 204, 152)
    a[10, 16:39, :3] = (218, 173, 119)

    # 접힌 모서리 한 줄 아래로 앞천이 늘어진다. 양옆의 주름은 기존 체크 밑단에서 끝낸다.
    a[12, 7:48, :3] = (143, 76, 51)
    cloth, shade = (225, 154, 132), (201, 119, 101)
    a[13:17, 7:48, :3] = cloth
    a[17, 8:47, :3] = cloth
    a[18, 9:46, :3] = cloth
    a[13:17, (7, 47), :3] = a[17, (8, 46), :3] = shade
    a[14:17, (10, 44), :3] = a[17:19, (11, 43), :3] = shade
    a[13:17, (9, 45), :3] = (244, 184, 157)


def basket_load(a):
    # 진갈색 선과 체크 냅킨은 그대로 둔다. 빵은 윗면과 칼집만 밝게, 아래쪽은 구운 색.
    bread = a[:13, :, :3]
    g = bread[:, :, 1].copy()
    bread[g >= 100] = (173, 81, 37)
    bread[g >= 125] = (229, 132, 46)
    bread[g >= 144] = (252, 178, 67)
    bread[g >= 152] = (255, 206, 104)
    bread[g >= 184] = (255, 242, 190)

    # 테 위에 한 줄만 볕을 남기고, 두 바구니가 겹쳐도 앞쪽 테가 보이도록 한다.
    a[13, 8:21, :3] = a[13, 31:33, :3] = (88, 40, 29)
    for span in (slice(1, 20), slice(31, 35)):
        a[14, span, :3] = (222, 156, 99)
        a[15, span, :3] = (139, 70, 45)
        a[16, span, :3] = (91, 44, 37)

    # 바구니의 갈색 결은 짐칸 널빤지보다 한 단계 낮게 둔다.
    weave = a[18:27, :, :3]
    g = weave[:, :, 1].copy()
    g[:4, 20:31] = 0
    weave[g >= 66] = (102, 54, 40)
    weave[g >= 95] = (125, 68, 46)
    weave[g >= 110] = (174, 102, 62)
    weave[g >= 143] = (208, 135, 79)


def assemble(path):
    a, rgb = extract(path)
    if path.name == 'cart_load':
        basket_load(a)
    if path.name == 'shelf':
        shelf_cloth(a)
    if path.name == 'clean':
        # 행동 단추는 한 칸 1px. 기존 왼쪽 여백 한 칸을 둔다.
        return np.pad(a, ((0, 0), (1, 0), (0, 0)))
    if path.name == 'cart':
        # 양쪽 바퀴의 살 · 축이 같은 격자에 놓이도록 왼쪽 바퀴를 복제한다.
        y, x = np.ogrid[:36, :64]
        wheel = (x - 34.5) ** 2 + (y - 26) ** 2 < 9.6 ** 2
        a[wheel] = np.roll(a, 23, axis=1)[wheel]
    if path.name == 'shelf_sign':
        # 재고 숫자 중심(발끝에서 31px)이 칠판 중간에 오도록 다리 두 칸을 늘린다.
        a[4:24] = a[6:26]
        a[20:24] = a[[20, 21, 21, 22]]
    out = np.repeat(np.repeat(a, 2, axis=0), 2, axis=1)
    if path.name == 'shelf_sign':
        # 빵 무늬의 칼집은 반 칸 격자.
        out[2:8, 14:30, :3] = detail(rgb, range(188, 295, 7), (131, 137, 144, 151, 159, 168), 7, 7)
        for start, x in ((112, 3), (336, 37)):
            out[5:9, x:x+4, :3] = detail(rgb, range(start + 6, start + 33, 7), (170, 178, 185, 193), 6, 6)
    if path.name == 'bakery_awning':
        # 윗단 금실과 바느질 자국.
        out[2:6, 8:132, :3] = detail(rgb, np.linspace(71, 883, 124), (205, 212, 221, 231), 6, 6)
    if path.name == 'coin':
        # 귀 · 콧등 · 미소가 새겨진 안쪽은 반 칸이다. 가장자리는 주화의 큰 격자를 유지.
        rows = [164, 173, 181, 190, 199, 207, 215, 223, 231, 239, 249,
                259, 267, 275, 283, 290, 299, 308, 316, 325, 331, 340]
        out[10:32, 8:32, :3] = detail(rgb, range(164, 352, 8), rows, 8, 8)
    return out


def save(path, pixels):
    target = path.with_suffix('.png')
    image = Image.fromarray(pixels)
    if target.exists():
        with Image.open(target) as before:
            assert image.size == before.size, (target, before.size, image.size)
    image.save(target)


if __name__ == '__main__':
    from make_oven_fx import make_fire
    from make_oven_idle import make_marks
    from make_poop import frames

    for name in PARTS:
        pixels = assemble(name)
        if name.name == 'poop_0':
            for i, frame in enumerate(frames(pixels)):
                save(SHOP / f'poop_{i}', frame)
        else:
            save(name, pixels)
    rear = cart_back(extract(INTERIOR / 'cart')[0])
    save(INTERIOR / 'cart_back', np.repeat(np.repeat(rear, 2, 0), 2, 1))
    make_fire()
    make_marks()
