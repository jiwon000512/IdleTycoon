"""손님 4종과 행상. 한 장의 부위 원본을 옛 정지 그림의 발·눈 좌표에 조립한다.
실행: python make_visitors.py [미리보기 폴더]. 게임용 정지 그림과 11개 시트를 함께 만든다.
전체 make_anim.py도 이 파일의 build를 호출한다. 단독 실행은 손님과 행상만 만든다.
입력: shop_raw/visitor_parts.png와 각 종의 기존 <동물>_<방향>.png(발·눈·앞발 기준).
"""
from io import BytesIO
from pathlib import Path
import sys

import numpy as np
from PIL import Image

from anim_parts import PAD_T, PAD_X, Sprite, boundary, opaque, save, swing_part
from anim_specs import VISITORS
from make_anim import (CELLS, FIDGETS, FOLDERS, REST, SHEETS, flick, idle_frames, look_around,
                       look_up, preview, seq, sheets, shifted, tap, wag, walk_frames)

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / "Source~"))
from snap_codex import snap

ANIMALS = ("rabbit", "penguin", "fox", "hedgehog", "tanuki")
VIEWS = ("front", "back", "side")
# 15개 자세에서 검출한 공통 격자 주기 5.91px. 기준판 60×50칸에서 발끝은 (30, 47).
PITCH = 5.91
ORIGINS = {
    "rabbit": ((16, 5), (16, 8), (16, 5)),
    "penguin": ((12, 9), (12, 9), (13, 9)),
    "fox": ((14, 2), (14, 2), (5, 2)),
    "hedgehog": ((11, 9), (11, 9), (10, 9)),
    "tanuki": ((12, 2), (12, 2), (3, 2)),
}


def snap_tile(tile):
    data = BytesIO()
    tile.save(data, "PNG")
    return snap(data, raw=True, min_hole=40, fixed=(PITCH, -1, PITCH, -1))[0]


def artwork(atlas, animal, view):
    j, i = ANIMALS.index(animal), VIEWS.index(view)
    x, y = int(60 * i * PITCH), int(50 * j * PITCH)
    tile = atlas.crop((x, y, x + 355, y + 296))
    cells = snap_tile(tile)
    out = np.zeros((50, 60, 4), np.uint8)
    x0, y0 = ORIGINS[animal][i]
    h, w = cells.shape[:2]
    out[y0:y0+h, x0:x0+w] = cells
    out[~opaque(out)] = 0
    # 선이 격자 경계에 걸린 칸은 흰 바탕이 섞였다. 같은 칸 안에서 선 중심을 다시 찾는다.
    pixels = np.asarray(tile.convert("RGB"))
    for r, c in zip(*np.nonzero(boundary(out) & (out[:, :, :3].mean(2) >= 80))):
        u, v = round((c + .5) * PITCH), round((r + .5) * PITCH)
        block = pixels[v-2:v+3, u-2:u+3]
        ink = block[block.mean(2) < 80]
        if len(ink) >= 7:
            out[r, c, :3] = np.median(ink, axis=0)
        else:
            out[r, c] = 0
    # 볼의 윤기와 단추 코가 반 칸 위에 걸쳐 이 구간만 시작점을 2px 내린다.
    if view == "front" and animal in ("rabbit", "hedgehog"):
        dx = 1 if animal == "rabbit" else 0
        crop = tile.crop((dx, 2, tile.width, tile.height))
        part = snap_tile(crop)
        if animal == "rabbit":
            out[30:34, 18:24] = part[25:29, 2:8]
            out[30:34, 36:42] = part[25:29, 20:26]
        else:
            out[24:30, 28:33] = part[15:21, 17:22]
    return out


def rabbit(a, original, view):
    # 같은 귀가 접혀 있으므로 뒤에서 보면 화면 왼쪽이다.
    if view == "back":
        a[:23] = a[:23, ::-1]
        a[23:] = original[23:]
    else:
        a[35:] = original[35:]
        if view == "front":
            a[29:32, 24:26] = original[29:32, 24:26]
            a[29:32, 34:36] = original[29:32, 34:36]
            a[28:33, 41:] = original[28:33, 41:]
            a[12:19, 28] = 0
            a[14, 29] = 0
            a[10, 33:38] = 0
        else:
            a[29:31, 37:39] = original[29:31, 37:39]
            a[28:35, 40:] = original[28:35, 40:]
    return a


def penguin(a, original, view):
    # 머리깃 세 줄만 옮기고, 뿌리 양옆을 원래 정수리 곡선에 잇는다.
    a[11:14] = a[9:12].copy()
    a[:11] = 0
    left = 23 if view == "side" else 24
    rim = a[13, left:left+13]
    rim[rim[:, 3] == 0] = original[13, left]
    a[14:18] = original[14:18]
    if view == "front":
        a[23:26, 22:39] = original[23:26, 22:39]
        a[25:30, 27:34] = original[25:30, 27:34]
    if view == "side":
        a[14, 25] = original[15, 24]
        a[23:26, 32:39] = original[23:26, 32:39]
        a[23:29, 39:] = original[23:29, 39:]
    a[43:] = original[43:]
    return a


def fox(a, original, view):
    if view == "front":
        # 몸 뒤에 나오는 꼬리만 두 칸 안으로 넣어 바깥으로 흔들릴 여백을 남긴다.
        a[18:44, 47:55] = a[18:44, 49:57]
        a[18:44, 55:] = 0
        a[:21, :46] = original[:21, :46]
        a[21:24, 27:34] = original[21:24, 27:34]
        a[44:] = original[44:]
    elif view == "back":
        a[17:47, 27:55] = a[17:47, 28:56]
        a[17:47, 55:] = 0
        a[:17] = original[:17]
        # 꼬리 끝이 오른발을 덮지 않게 밑동을 올린다.
        a[38:44, 27:] = a[41:47, 27:]
        # 새 꼬리 뒤에 가려진 허리와 발도 걷는 동안 양쪽 모두 보여야 한다.
        a[42:44, 27:36][~opaque(a[42:44, 27:36])] = original[40, 25]
        a[44:, :29] = original[44:, :29]
        a[44:, 29:] = 0
        a[44:, 33:39] = original[44:, 28:22:-1]
    else:
        # 옆모습 꼬리는 등 뒤로 조금 더 겹친다.
        edge = (18, 18, 17, 17, 18, 18, 19, 20, 21, 21, 22, 21, 21, 20) + (19,) * 11 + (20, 21)
        for y, seam in enumerate(edge, 17):
            a[y, 7:seam] = a[y, 5:seam-2]
            a[y, :7] = 0
        a[17:38, 39:43] = a[17:38, 41:45]
        a[17:38, 43:] = 0
        a[18, 35:38] = a[18, 36]
        a[19:22, 35:38] = original[19:22, 35:38]
        a[19, 37] = a[18, 36]
        a[43:] = original[43:]
    return a


def hedgehog(a, original, view):
    # 원래 가시와 그늘 위에 귀·얼굴·배만 얹는다.
    pose = original.copy()
    if view == "front":
        a[28, [28, 32]] = original[28, [28, 32]]
        for x in (25, 35):
            a[25:27, x-1:x+2] = a[24, x]
            a[25:27, x] = original[25:27, x]
        a[32:38, 24:37] = a[31, 30]
        paws = original[32:38, 24:37]
        mask = (paws[:, :, :3] != original[31, 30, :3]).any(2)
        a[32:38, 24:37][mask] = paws[mask]
        pose[17:31, 18:43] = a[17:31, 18:43]
        pose[31:39, 19:42] = a[31:39, 19:42]
        pose[39:42, 20:41] = a[39:42, 20:41]
        pose[42:44, 24:38] = a[42:44, 24:38]
    elif view == "side":
        a[25:27, 38] = original[25:27, 38]
        a[25:27, 39] = a[25:27, 40]
        a[25:30, 42:46] = a[25:30, 43:47]
        a[:, 46:] = 0
        # 옆 귀가 한 칸 아래여서 겹치는 옛 귀 선만 주변 가시색으로 메운다.
        pose[16:22, 27:34] = original[16, 26]
        pose[17, 29:33] = a[17, 29:33]
        pose[18:22, 28:34] = a[18:22, 28:34]
        pose[22, 28:31] = a[22, 28:31]
        pose[20:22, 35:40] = a[20:22, 35:40]
        pose[22:26, 32:] = a[22:26, 32:]
        pose[26:36, 31:] = a[26:36, 31:]
        pose[36:41, 29:] = a[36:41, 29:]
        pose[41:44, 28:] = a[41:44, 28:]
    else:
        # 뒤에서는 원래 귀 테두리 안으로만 양쪽 귀의 따뜻한 색을 옮긴다.
        for x, shift in ((19, 1), (38, -1)):
            ear = pose[18:21, x:x+4]
            inside = (ear == original[18, 20]).all(2)
            ear[inside] = a[18:21, x+shift:x+shift+4][inside]
    return pose


def tanuki(a, original, view):
    # 두루마리·보따리·침낭·물통은 한 벌. 얼굴과 귀는 원래 탈 그대로.
    if view == "front":
        a[:11] = original[:11]
        a[11:24, :46] = original[11:24, :46]
        a[19, 25] = original[18, 25]
        a[11:38, 48:57] = a[11:38, 47:56]
    elif view == "back":
        a[18:24, 46:50] = a[18:24, 45:49]
    else:
        # 짐과 지도를 원래 옆모습의 경계 안에 넣는다. 얼굴과 발은 제자리.
        a[10:43, 9:24] = a[10:43, 3:18]
        a[:, :9] = 0
        a[18:41, 38:44] = a[18:41, 40:46]
        a[18:41, 44:] = 0
        a[17:20, 36:39] = original[17:20, 36:39]
        a[43, :21] = 0
    a[44:] = original[44:]
    return a


BUILD = dict(rabbit=rabbit, penguin=penguin, fox=fox, hedgehog=hedgehog, tanuki=tanuki)


def assemble(atlas, animal, view, source):
    base = source.base
    h, w = base.shape[:2]
    x, y = 30 - w // 2, 47 - h
    old = np.zeros((50, 60, 4), np.uint8)
    old[y:47, x:x+w] = base
    pose = BUILD[animal](artwork(atlas, animal, view), old, view)
    assert Image.fromarray(pose).getbbox() == Image.fromarray(old).getbbox(), (animal, view)
    # 부위 접합으로 드러난 가장자리를 기존 동물의 선으로 닫는다.
    pose[boundary(pose) & (pose[:, :, :3].mean(-1) >= 80)] = (*source.outline, 255)
    return pose


# 부위 좌표도 원본 시트의 60×50칸 안에서 잡는다. 발/눈 좌표는 종별 기존 리그를 옮긴다.
def rig(animal, view, old):
    h, w = old.base.shape[:2]
    x, y = 30 - w // 2, 47 - h
    s = shifted(old.s, y, [(l+x, r+x) for l, r in old.s["ears"]], x)
    s["parts"] = {}
    if animal == "rabbit":
        s["ear"] = 16
        if view == "side":
            s["ears"] = [(21, 42)]
            s["parts"]["ears"] = dict(rect=(5, 20, 21, 42), axis=21)
        else:
            split = 28 if view == "front" else 30
            s["ears"] = [(16, split), (split+1, 43)]
            s["parts"]["ear_l"] = dict(rect=(5, 18, 16, split), axis=19)
            s["parts"]["ear_r"] = dict(rect=(5, 18, split+1, 43), axis=19)
    if animal == "penguin":
        if view == "side":
            s["paw"] = (29, 38, 21, 30)
        else:
            s["parts"]["fl_l"] = dict(rect=(27, 36, 12, 17), axis=28)
            s["parts"]["fl_r"] = dict(rect=(27, 36, 43, 48), axis=28)
    if animal == "fox":
        if view == "front":
            s["parts"]["tail"] = dict(rect=(19, 37, 47, 54), axis=38)
        elif view == "back":
            s["parts"]["tail"] = dict(rect=(17, 36, 45, 54), axis=37)
        else:
            s["parts"]["tail"] = dict(rect=(17, 34, 7, 16), axis=35)
    if animal == "hedgehog" and view == "front":
        s["paw"] = (31, 37, 24, 36)
    if animal == "tanuki":
        if view == "front":
            s["parts"]["knot"] = dict(rect=(11, 17, 47, 56), axis=18)
            s["paw"] = (28, 35, 32, 38)
        elif view == "back":
            s["tail"] = (11, 18, 20, 37)
        else:
            s["parts"]["knot"] = dict(rect=(10, 16, 9, 20), axis=17)
    return s


def motions(animal, view):
    idle = idle_frames()
    walk, lifted = walk_frames(view, False)
    steps = FIDGETS[animal][view]
    if animal == "fox" and view == "back":
        steps = wag("tail", right=1, n=3) + steps[-4:]
    if animal == "penguin":
        if view == "side":
            steps = [(dict(paw=-1, tilt_cells=1), 2), REST, (dict(paw=1), 1)] + tap(1)
        else:
            # 반대 발을 들 때 날개도 따라 벌어진다. 발을 짚으면 잠깐 접는다.
            for f in walk:
                lean = f["tilt_cells"]
                if lean:
                    f["swing"] = {"fl_l": 1} if lean > 0 else {"fl_r": -1}
    elif animal == "hedgehog" and view == "front":
        steps = [(dict(paw=-1), 2), REST] * 2 + [REST] + look_around()
    elif animal == "tanuki":
        if view == "front":
            steps = flick({"knot": 1}) + [(dict(paw=-1), 2), REST] * 3 + look_around()
        elif view == "back":
            steps = [(dict(tail=-1), 2), REST] * 2 + tap(0) + tap(1)
        else:
            steps = wag("knot", right=1, left=1) + look_up()
    return idle, walk, lifted, seq(steps)


# 몸을 기울일 때 원본의 미세한 색차 때문에 다수결 회전으로는 하이라이트가 빠진다.
# 팔과 얼굴 사이를 축으로 한 줄 밀기(swing_part)를 쓰고, 눈·코·볼은 함께 이동한다.
LEAN_ROW = {"rabbit": 34, "penguin": 30, "fox": 26, "hedgehog": 31, "tanuki": 24}


def render(sprite, animal, args):
    spec = args.copy()
    lean = spec.pop("tilt_cells", 0)
    swings = spec.pop("swing", {}) if animal in ("fox", "penguin") else {}
    frame = sprite.frame(**spec)
    for name, swing in swings.items():
        # 날개와 꼬리가 몸에 붙은 선은 고정하고, 드러난 1~2열은 원래 칸으로 잇는다.
        p = sprite.s["parts"][name]
        r, end, left, right = p["rect"]
        dy = PAD_T - spec.get("body_y", 0)
        rect = (r + dy, end + dy, left + PAD_X, right + PAD_X)
        moved = swing_part(frame, dict(rect=rect, axis=p["axis"] + dy), swing, sprite.outline)
        seam = left + PAD_X if left > 30 else right + PAD_X - 1
        join = np.s_[:, seam:seam+2]
        gap = ~opaque(moved[join])
        moved[join][gap] = frame[join][gap]
        frame = moved
    if lean:
        top = np.nonzero(opaque(frame))[0].min()
        middle = PAD_T + LEAN_ROW[animal] - spec.get("body_y", 0)
        axis = 2 * middle - top
        part = dict(rect=(0, middle, 0, frame.shape[1]-1), axis=axis)
        frame = swing_part(frame, part, lean, sprite.outline)
    if swings or lean:
        frame = sprite.close_outline(frame)
    # 발 기준선(47) 아래 기준판 여백 3줄을 제거한다.
    assert not opaque(frame[-3:]).any()
    return frame[:-3]


def animate_pose(atlas, animal, view, issues):
    old = Sprite(HERE / f"{animal}_{view}.png", VISITORS[animal][view])
    pose = assemble(atlas, animal, view, old)
    buf = BytesIO()
    Image.fromarray(pose).resize((120, 100), Image.Resampling.NEAREST).save(buf, "PNG")
    sprite = Sprite(buf, rig(animal, view, old))
    sprite.outline = old.outline
    idle, walk, lifted, fidget = motions(animal, view)
    blink = [dict(blink=True, **f) for f in idle] if "eyes" in sprite.s else []
    result = []
    for key, specs in (("idle", idle), ("walk", walk), ("blink", blink), ("fidget", fidget)):
        frames = [render(sprite, animal, spec) for spec in specs]
        skip = lifted if key == "walk" else [i for i, f in enumerate(specs) if any(f.get("lifts", ()))]
        issues.extend(sprite.check(frames, f"{animal} {view} {key}", skip))
        result.append(frames)
    if sprite.look_bad:
        issues.append(f"{animal} {view}: look covers {sprite.look_bad}")
    if not np.array_equal(result[0][0], result[3][-1]):
        issues.append(f"{animal} {view}: 딴짓 끝 자세")
    for opened, closed in zip(result[0], result[2]):
        if not np.array_equal(opaque(opened), opaque(closed)) or np.array_equal(opened, closed):
            issues.append(f"{animal} {view}: 눈 감기")
    return result


def build():
    atlas = Image.open(HERE / "shop_raw" / "visitor_parts.png").convert("RGB")
    issues = []
    made = {}
    for animal in ANIMALS:
        made[animal] = {view: animate_pose(atlas, animal, view, issues) for view in VIEWS}
    if issues:
        raise ValueError("\n".join(issues))
    for animal, views in made.items():
        folder = FOLDERS[animal]
        # 정지 그림은 원래의 캔버스 크기와 여백으로 첫 숨쉬기 프레임을 잘라 쓴다.
        frame = views["front"][0][0]
        with Image.open(HERE / f"{animal}_front.png") as source:
            width = CELLS.get(folder, source.width // 2)
        x = frame.shape[1] // 2 - width // 2
        top = np.nonzero(opaque(frame))[0].min()
        sheets(folder, views)
        save(frame[top:, x:x+width], Path(SHEETS) / folder / f"{folder}.png")
        print(folder, sum(len(fs) for pose in views.values() for fs in pose), "frames, checks ok")
    return made


if __name__ == "__main__":
    visitors = build()
    if len(sys.argv) > 1:
        preview(visitors, sys.argv[1])
