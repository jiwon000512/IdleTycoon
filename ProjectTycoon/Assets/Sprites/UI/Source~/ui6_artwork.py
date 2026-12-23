"""6단계 협상 배경과 할 일·낚시·편지·보관 그림. make_ui6.py에서 호출한다.

raw/nego_bakery.png와 raw/ui_objects.png는 내장 imagegen 원본.
기존 UI 격자의 고정 폭·높이와 여백은 그대로 둔다. 시트에는 칸마다 간격 차이가 있어
색 경계의 누적 세기가 가장 큰 격자를 찾고, snap_codex raw처럼 각 칸 가운데
50%의 중앙값을 쓴다. 색 합치기, 외곽선 덧칠, 보간 없음.
"""
from pathlib import Path

import numpy as np
from PIL import Image

RAW = Path(__file__).resolve().parent / "raw"

# 이름, 시트 안 사각형(오른쪽·아래 제외), 기존 그림 칸 수(빈칸 제외)
OBJECTS = [
    ('bake', 18, 33, 242, 264, 31, 30),
    ('serve', 300, 68, 540, 229, 27, 22),
    ('checkout', 582, 46, 809, 246, 27, 26),
    ('go', 882, 30, 1075, 255, 25, 29),
    ('plant', 1137, 39, 1378, 246, 29, 27),
    ('harvest', 18, 303, 254, 547, 31, 32),
    ('dig', 302, 312, 535, 540, 30, 30),
    ('till', 578, 303, 815, 541, 31, 31),
    ('place', 852, 330, 1099, 533, 31, 24),
    ('hire', 1130, 323, 1386, 518, 31, 25),
    ('rate', 54, 588, 225, 817, 23, 30),
    ('pray', 314, 580, 527, 818, 28, 31),
    ('clean', 592, 586, 806, 826, 27, 32),
    ('unlock', 883, 594, 1067, 817, 23, 29),
    ('fish', 1141, 590, 1364, 820, 29, 30),
    ('cast', 50, 914, 224, 1052, 23, 19),
    ('strike', 353, 911, 480, 1054, 15, 20),
    ('reel', 621, 927, 776, 1044, 20, 16),
    ('icon_mail', 892, 903, 1062, 1056, 23, 21),
    ('icon_storage', 1199, 926, 1323, 1053, 14, 16),
]


def grid(rgb, axis, count):
    # 선이 가장 많이 겹치는 경계를 우선한다. 평면에서는 앞뒤 칸 간격이 고르게.
    length = rgb.shape[axis]
    pitch = length / count
    diff = np.abs(np.diff(rgb.astype(float), axis=axis)).sum((1 - axis, 2))
    edges = np.convolve(np.r_[0, diff, 0], [.25, .5, .25], mode='same')
    edges /= max(np.percentile(edges, 95), 1)
    widths = np.arange(5, 13)
    prev = np.arange(length + 1)[:, None] - widths
    cost = .03 * (widths - pitch) ** 2
    scores = np.full(length + 1, -np.inf)
    scores[0] = 0
    steps = []
    for _ in range(count):
        options = np.where(prev >= 0, scores[prev] - cost, -np.inf)
        steps.append(widths[options.argmax(axis=1)])
        scores = edges + options.max(axis=1)
    at = [length]
    for step in reversed(steps):
        at.append(at[-1] - step[at[-1]])
    assert at[-1] == 0
    return at[::-1]


def cells(rgb, w, h):
    xs, ys = grid(rgb, 1, w), grid(rgb, 0, h)
    out = np.full((h, w, 4), 255, np.uint8)
    for j, (y, end_y) in enumerate(zip(ys, ys[1:])):
        qy = (end_y - y + 2) // 4
        for i, (x, end_x) in enumerate(zip(xs, xs[1:])):
            qx = (end_x - x + 2) // 4
            mid = rgb[y + qy:end_y - qy, x + qx:end_x - qx]
            pixels = mid.reshape(-1, 3)
            # 시트 흰 여백과 갈색 선이 한 칸을 나눠 갖는 곳은
            # 가운데에 더 많이 걸린 쪽에서만 중앙값을 구한다.
            white = pixels.min(1) > 220
            ink = pixels.sum(1) < 240
            if white.any() and ink.any():
                pixels = pixels[ink if ink.sum() >= white.sum() else white]
            out[j, i, :3] = np.median(pixels, axis=0).round()
    return out


def clear_bg(a, name):
    # 배경과 연결된 흰 칸만 투명. 빵과 도구의 흰 반짝임을 보존한다.
    rgb = a[:, :, :3].astype(int)
    bg = (rgb.min(2) > 72) & (np.ptp(rgb, axis=2) < 40)
    h, w = bg.shape
    stack = [(y, x) for y in range(h) for x in (0, w - 1)]
    stack.extend((y, x) for x in range(w) for y in (0, h - 1))
    # 낫과 밀단 사이에 갇힌 바탕 두 곳.
    if name == 'harvest':
        stack.extend([(7, 12), (23, 13)])
    while stack:
        y, x = stack.pop()
        if 0 <= y < h and 0 <= x < w and bg[y, x]:
            bg[y, x] = False
            a[y, x] = 0
            stack.extend([(y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)])
    return a


def artwork():
    sheet = np.asarray(Image.open(RAW / 'ui_objects.png').convert('RGB'))
    for name, left, top, right, bottom, w, h in OBJECTS:
        obj = clear_bg(cells(sheet[top:bottom, left:right], w, h), name)
        if name == 'icon_storage':
            obj = np.pad(obj, ((2, 0), (2, 2), (0, 0)))
        yield name, Image.fromarray(obj)

    rgb = np.asarray(Image.open(RAW / 'nego_bakery.png').convert('RGB'))
    scene = np.full((125, 175, 4), (52, 32, 32, 255), np.uint8)
    scene[1:-1, 1:-1] = cells(rgb, 173, 123)
    for y in (0, -1):
        for x in (0, -1):
            scene[y, x] = 0
            scene[1 if y == 0 else -2, 1 if x == 0 else -2] = (52, 32, 32, 255)
    yield 'nego_scene', Image.fromarray(scene)


# 원본 생성 프롬프트. 참조는 교체 전 그림을 정수 배로 놓은 것.
# nego_bakery.png (nego_scene 5배)
# Use case: style-transfer, game background.
# Use your IMAGE GENERATION tool to paint a brand-new crisp low resolution pixel art BACKGROUND for a cozy wombat bakery negotiation.
# Use the reference as strict layout and exact pixel-grid scale.
# Landscape exactly 175x125 logical pixels.
# Every logical pixel about the same big size as in the input, dark espresso brown outlines precisely ONE chunky pixel.
# Strictly orthographic parallel front view with a sliver of top planes, no perspective, every vertical stays vertical, horizontal shelves.
# NO characters or animals, NO text, NO UI, NO letters, NO numbers, NO border.
# Fill frame to edges.
# Same proportions and placements required for game.
# Background only.
# Upgrade craftsmanship, warmth and clarity.
# Light vanilla plaster wall.
# Upper left edge has a small cropped arched wooden window with four panes of sky blue and leafy green outside, little sage plant on sill.
# Upper center has two wooden floating shelves as shown, fresh round scored breads golden with white flour marks, a rye loaf, baguette and a tiny cream flour jar; dry wheat sprigs as accent.
# Far right edge warm glint of a glowing brick bread oven with flame mostly cropped off as shown.
# Lower third low chestnut wood wainscoting.
# Preserve completely empty central wall space between shelves and table.
# A small empty oak negotiating table with square legs in exact bottom center, width 44% from x 28% to 72%, top at y 70%, feet at 95%, little back of chair behind as pictured, nothing atop table, crisp wood joinery, slightly visible top surface.
# Keep left and right lower sides empty for character layers added by game.
# Cohesive caramel, warm golden honey, cream, and dark cocoa, muted pastel colors.
# Expert hand-pixeled retro 16bit game art.
# Deliberately simple and CHUNKY.
# Flat solid pixel clusters, one shade of shadow, single white highlight, very limited palette.
# No dithering, no gradients, no blur or atmospheric lighting, no speckle, no texture noise, no smooth edges, no anti-alias, no inset or mat.
# Preserve the large pixel scale exactly.

# ui_objects.png (OBJECTS 순서로 한 자리 38×38칸, 5열, 8배)
# Use case: style-transfer.
# Game sprite sheet asset.
# Use the IMAGE GENERATION tool to paint a brand-new coherent sprite sheet, reference image is an EXACT pixel grid scale, positions and relative sizes guide.
# Same layout, pure white background full bleed, 5 columns x 4 rows of 20 ISOLATED objects.
# Real 16-bit chunky retro pixel art for cozy wombat tycoon.
# Strictly square fat grid pixels, one full pixel unbroken very dark cocoa #342020 outline on ALL edges including pale parts, delightful bold readable silhouettes.
# Rich but warm, honey and caramel and vanilla with teal and leafy fresh accents, 5 to 7 solid colors per icon, one shadow shade, one tiny solid white glint at upper left.
# No black, shadows on ground, gradient, noise, lettering, labels, frames, grids, no smoothing or anti-alias.
# Each icon floats separately.
# Front-aligned orthographic view slightly from above, vertical edges vertical, top visible.
# Maintain PRECISE composition of the reference.
# Each square slot is 38 logical pixels, each grid pixel about 8x8.
# The objects in bottom row are SMALLER than above as shown.
# Redesign and polish each object, extra legible, lovely handcrafted clean details.
# Row 1: rustic domed stone oven with flame and loaf, fresh scored bread on a serving tray, old wooden cash register open drawer with yellow token, wooden signpost arrow right, big seed dropping into soil.
# Row 2: sickle with tied golden wheat, pickaxe hitting gray rock chips, hoe over tilled furrows, wooden packing crate landing with puffs of dust, two soft brown furry animal paws shaking under a red heart.
# Row 3: clipboard with a single golden star, two brown furry paws praying with one golden sparkle, broom sweeping dust, shiny golden OPEN padlock, rod with blue fish.
# Row 4: small fishing rod CASTING a red-white bobber to the right (23x19 pixels), matching red-white bobber splashing up from turquoise water (15x20), simple wooden and brass fishing reel with wound turquoise line and crank (20x16), vanilla love letter with red heart seal (23x21), small tied cream canvas sack with visible drawstring (14x16 pixels).
# Preserve all white gutters.
# No added sparkles except as specified.
