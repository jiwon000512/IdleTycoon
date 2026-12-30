"""1장 손일 표식. python3 -B make_handwork.py [--check] (표준 라이브러리).

한 칸 2px. 수조 중심 기준 안쪽 x ±12px, y ±14px. 물은 너비 22px,
아래부터 i=0..N-1, 중심 y=-14+(i+0.5)*28/N px, 높이 28/N px.
"""
import argparse
from pathlib import Path
import re
import struct
from uuid import NAMESPACE_URL, uuid5
import zlib


OUT = Path(__file__).resolve().parents[1]
SAMPLE = OUT.parent / "Waymarks"
# Plaza/make_shore 나무판, Guide/make_guide_arrow 황동, Waymarks의 분수와
# 할 일 체크, Riverside/make_riverside 붓꽃의 세 가지 보라색.
COLORS = dict(
    k="342020", w="fcfcf4", b="794b39", o="a46849", a="c4895c",
    t="dfa66d", c="f7cf92", d="334454",
    h="fff4c8", l="f8d878", m="e8b048", s="c08038", g="ffd65c",
    n="246980", u="28afd4", v="6fe4ef", f="c6fcf8",
    F="40804c", M="78b84e", L="bada64", U="e5f699",
    p="8264a5", i="ae90d9", j="dfc6fa",
)


def outline(rows):
    """간판과 같은 상하좌우 1칸 외곽선. 빈칸은 투명."""
    width = max(map(len, rows))
    edge = [list("." * (width + 2)) for _ in range(len(rows) + 2)]
    for y, row in enumerate(rows, 1):
        for x, ink in enumerate(row, 1):
            if ink == ".":
                continue
            edge[y][x] = ink
            for i, j in ((x-1, y), (x+1, y), (x, y-1), (x, y+1)):
                if edge[j][i] == ".":
                    edge[j][i] = "k"
    return ["".join(row) for row in edge]


def tank():
    # 나무 간판의 윗면, 양옆 기둥과 아래 빗장. 물이 놓이는 12×14칸은 비운다.
    rows = [".ccwwwccctttt.", "thaooooooooaht"]
    for y in range(14):
        left, right = ("c", "t") if y in (1, 12) else ("a", "o")
        if y in (0, 2, 8, 13):
            left, right = "o", "b"
        rows.append(left + "d" * 12 + right)
    rows += ["thatttoaaataht", ".booboaaoboob."]
    return outline(rows)


def wrap():
    # Plaza/make_shore.trader_boat 왼쪽 짐의 매듭과 어깨 무늬.
    # 매듭은 원래 칸 그대로, 아래는 가로로 접은 직사각형 천과 삼각 접힘.
    knot = ["...kkk...kkk", "...kjjkkkjik", "....kiijiik",
            ".....kiiik", "....kccccck"]
    body = outline([
        "....jjjiiii",
        "..jwwjiiijiiip",
        ".jwjijiiijiiiip",
        "jjjijiiiiijiiiip",
        "jjipiiiiiiipiiip",
        "jiipiiiiiiipiipp",
        "jipiiiiiiiiipipp",
        ".ipiiiiiiiiippp",
        "..pppppppppppp",
    ])
    return [("." + row).ljust(18, ".") for row in knot] + body[1:]


# 길잡이 세모 + 아래로 꺾이는 띠. 접을 쪽을 향한 끝은 양쪽 모두 같은 높이.
LEFT = outline([
    "......l",
    ".....hl",
    "....hgl",
    "...hggl",
    "..hggglhhhhhll",
    ".hgggggggggggml",
    "lgggggggggggggml",
    ".mggggmmmmmmgggm",
    "..mgggsssssssggm",
    "...mggs......sgm",
    "....mgs.......gm",
    ".....ms.......sm",
    "......s........m",
    "...............s",
])

SPRITES = {
    "tank": (32, 40, tank()),
    "water": (22, 6, ["vfffvvvvvvv", "vuuuuuuuuuu", "nnnnnnnnnnn"]),
    "mark": (14, 10, ["kkk....", "khlgkk.", "klgggmk", "kmsskk.", "kkk...."]),
    "turn_left": (36, 32, LEFT),
    "turn_right": (36, 32, [row[::-1] for row in LEFT]),
    "wrap": (36, 30, wrap()),
    "ready": (22, 22, outline([
        ".......L", "......ULM", ".....ULMF", ".....LMF", ".U..ULMF",
        "ULMULMF", "FMLMMF", ".FMMF", "..FF",
    ])),
    # 분수의 물줄기 끝 모양을 삼각형과 원으로 확장.
    "drop": (24, 32, outline([
        "....fv", "....fv", "...fvvu", "...vvvu", "..fvvvuu", ".fwwvvuuu",
        ".fwvvvuuu", "vfvvvvuuun", "vvvvvuuuun", "vvvuuuuuun",
        "vuuuuuuunn", ".uuuuuunn", "..uuunnn", "...nnnn",
    ])),
}


def chunk(tag, data):
    return (struct.pack(">I", len(data)) + tag + data
            + struct.pack(">I", zlib.crc32(tag + data)))


def png(width, height, rows):
    assert len(rows)*2 == height and all(len(row)*2 == width for row in rows)
    colors = {ch: bytes.fromhex(rgb + "ff") for ch, rgb in COLORS.items()}
    colors["."] = bytes(4)
    raw = b"".join((b"\0" + b"".join(colors[ch]*2 for ch in row))*2 for row in rows)
    header = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header)
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def meta(path, template, check):
    guid = uuid5(NAMESPACE_URL, "ZooTycoon/Sprites/Handwork/" + path.name).hex
    if not path.exists() and not check:
        data = re.sub(r"(?m)^guid: .*", "guid: " + guid, template.read_text(encoding="utf-8"))
        path.write_text(data, encoding="utf-8", newline="\n")
    settings = path.read_text(encoding="utf-8")
    assert f"guid: {guid}" in settings, path
    if "folderAsset: yes" not in settings:
        for field in ("spritePixelsToUnits: 80", "spriteMode: 1", "filterMode: 0",
                      "spritePivot: {x: 0.5, y: 0.5}", "enableMipMap: 0", "textureType: 8"):
            assert field in settings, (path, field)
        assert set(re.findall(r"textureCompression: (\d+)", settings)) == {"0"}, path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="덮어쓰지 않고 재현 결과 확인")
    check = parser.parse_args().check
    meta(OUT.with_suffix(".meta"), SAMPLE.with_suffix(".meta"), check)
    for name, (width, height, rows) in SPRITES.items():
        path = OUT / (name + ".png")
        data = png(width, height, rows)
        meta(path.with_suffix(".png.meta"), SAMPLE / "portrait.png.meta", check)
        if not check and (not path.exists() or path.read_bytes() != data):
            path.write_bytes(data)
        assert path.read_bytes() == data, path
        print(name, width, height)


if __name__ == "__main__":
    main()
