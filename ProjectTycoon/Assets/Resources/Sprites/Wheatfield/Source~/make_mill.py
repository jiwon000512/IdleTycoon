"""동쪽 밀밭 제분 소품. python3 -B make_mill.py [--check]
한 칸 2×2px, PPU 80, 아래 가운데 피벗. 밀 두 종류는 같은 매듭을 잡는다.
"""
import argparse

from make_wheatfield import Grid, INK, OUT, WHITE, meta, png


# 돌의 윗면, 깎인 모, 수직면과 두 장 사이의 틈
STONE = dict(k=INK, d="51444a", s="70636a", b="887e80", a="a99d99",
             t="c8bdb1", h="e5d9c5", w=WHITE)
OAK = dict(k=INK, b="743922", o="b55f32", a="df8e40", h="ffc66c",
           l="ffde98", w=WHITE)


def millstone():
    g = Grid(40, 32)
    # 아래짝과 위짝의 타원은 중심축이 같다. 윗면보다 앞면의 명도를 낮춘다.
    def disk(x, top, depth, cuts, face, side):
        bottom = top + 2*len(cuts)
        g.box(x, top, 39-x, bottom+depth, STONE[side], cuts)
        g.box(x, top, 39-x, bottom, STONE[face], cuts)

    # 둘레의 낮은 돌턱과 닳은 부분
    disk(1, 12, 4, (12, 8, 5, 3, 2, 1, 0), "a", "s")
    g.stamp(2, 22, ["bb", "abb", ".abb", "..aabb", "....aabb"], STONE)
    for x, y, n in ((7, 27, 3), (12, 28, 5), (19, 28, 9), (30, 26, 2)):
        g.bar(x, y, x+n, STONE["b"])
    g.bar(14, 30, 25, STONE["d"])
    g.stamp(30, 26, ["...d", ".dd", "d"], STONE)
    # 도는 위짝 밑은 한 칸을 어둡게 남겨 두 돌을 분리한다.
    upper = (11, 7, 4, 2, 1, 0)
    disk(3, 6, 6, upper, "s", "k")
    disk(3, 6, 5, upper, "t", "b")
    g.stamp(3, 14, ["s", "ss", "ssb", "dsba", ".dssba", "..dbbaa", "....sbaa"], STONE)
    g.stamp(29, 14, [".......s", "......ss", ".....sss", "....sssd",
                     "...ssssd", ".bssssd", "bsssd", "ssd"], STONE)
    for x, y, n in ((9, 20, 2), (12, 21, 7), (21, 21, 3), (25, 20, 2)):
        g.bar(x, y, x+n, STONE["a"])
    g.stamp(10, 19, ["sb..h", ".s", ".b"], STONE)
    g.stamp(25, 20, ["..s", ".s", "d"], STONE)
    # 아래짝의 턱에 갓 간 밀가루가 조금 고인다.
    g.stamp(6, 22, ["..h", ".hwwh", "hhwwhhht", "..ttth...h"],
            dict(h="fff0c9", w=WHITE, t="d9b888"))
    # 윗면의 모따기, 중심 구멍으로 모이는 짧은 홈
    g.bar(14, 6, 25, STONE["h"])
    g.bar(10, 7, 16, WHITE)
    g.bar(7, 8, 10, STONE["h"])
    g.stamp(3, 10, [".hh", "hh", "h", "hh", ".hhh", "...hhh", "......hhhh", "..........hh"], STONE)
    g.stamp(6, 11, ["aaaa", "....aaaa"], STONE)
    g.stamp(12, 8, ["aa", "..aa"], STONE)
    g.stamp(9, 14, ["...aaa", ".aa"], STONE)
    g.stamp(19, 15, ["aa", ".aa", "..aa"], STONE)
    g.stamp(23, 7, ["..aa", ".aa", "aa"], STONE)
    g.stamp(24, 13, ["aa", "..aaa"], STONE)
    g.stamp(13, 10, [
        "...bbbbbbbb", ".bssssssssssb", "bsskkkkkkkkssb",
        ".skkkkkkkkkks", "..aakkkkkkaa", "....hhhhh",
    ], STONE)
    # 아가리에 남은 밀알과 한쪽에 박힌 어처구니
    g.stamp(14, 11, ["..wh", "lh.ao..h", ".ab...ha", ".....ab"], OAK)
    g.stamp(11, 10, ["lh", ".o"], OAK)
    g.stamp(26, 10, ["...ssss", ".sdkkkkds", "sdkkkkkkds", ".sdkkkkds", "...hhhh"], STONE)
    g.stamp(27, 1, [
        "..lhhh", ".hwwllh", "hlhhaaao", "oaaaooob", "kohhaobk",
        ".khaobk", ".khaobk", ".khaobk", ".khaobk", ".khaobk",
        "kbhaaobk", "kbooobbk", ".kkkkkk",
    ], OAK)
    return g.rim()


# 흰밀은 아이보리, 붉은밀은 햇빛을 받은 주홍과 녹슨 적갈색
CREAM = dict(w=WHITE, h="fff5d7", a="f4dfae", m="dbb879", s="ad754a", d="794632")
RUSSET = dict(w="ffe6ab", h="ffb477", a="ed7246", m="cc4d30", s="9e3926", d="712b26")
CORD = dict(k=INK, b="235055", s="307378", t="53aea9", h="9ce4c9", w=WHITE)


def sheaf(red):
    g = Grid(28, 28)
    p = RUSSET if red else CREAM
    # 줄기와 묶인 뒤 부채꼴로 퍼진 밑동
    straw = dict(h="f8d986", a="de9d49", m="ad622f", s="794429")
    g.stamp(6, 12, [
        "ha.....ha.....am", ".ha....ha....am", "..ha...ha...am",
        "...ha..ha..am", "....haahamam", "....ahmaham", "....amamamsm",
        "....msmsmsms", "....msmsmsms", "....ssssssss", "...ahmahamams",
        "..ahamhamhamms", "..ham.hamhamms", ".hams.hams.sams", ".aa...ams...mm",
    ], straw)
    # 양쪽 이삭은 바깥으로 기울인다. 수염과 낟알을 한 칸씩 살린다.
    side = [
        ".h", ".wh", ".ham.h", ".amsah", "hhddham", "ahasams",
        ".hamdsh", "..mshha", ".hhdaam", ".ahamms", "..hams", "...ams", "....ms",
    ]
    for flip in (False, True):
        for j, row in enumerate(side):
            x = 1 + j//4
            g.stamp(28-x-len(row) if flip else x, 3+j, [row], p, flip)
        g.stamp(1 if not flip else 17, 14, [
            "hha", ".ahham", "..mmaaa", "....mmhaa", "......mmam",
        ], straw, flip)
    # 가운데 이삭의 어두운 골을 따라 두 줄로 달린 낟알.
    g.stamp(9, 1, [
        "....h", "....wh", "...hhha", "....am", ".wh.sm.hh", ".hhadaham",
        "..aamham", "..ssmms", ".hhasdhha", ".ahamhams", "..amsams",
        "..whdshh", "..hahham", "...amms", "....ms",
    ], p)
    # 청록 끈을 두 번 감고 오른쪽에 짧은 매듭을 낸다.
    g.stamp(8, 18, [
        ".kkkkkkkkkk", "khhhtttthhtk", "kttssssshttsbk", ".kbbbbbksbbstsb",
        "..kkkkkkbtsb..sb", ".........sb",
    ], CORD)
    return g.rim()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="저장 없이 세 장을 재현해 대조")
    check = parser.parse_args().check
    white, red = sheaf(False), sheaf(True)
    assert white.rows[18:] == red.rows[18:]  # 매듭과 손잡는 자리
    for name, g in (("millstone", millstone()), ("grain_white", white), ("grain_red", red)):
        assert all(any(row) for row in g.rows) and all(any(col) for col in zip(*g.rows))
        path = OUT / (name + ".png")
        meta(path.with_suffix(".png.meta"), OUT / "bed_dry.png.meta", check)
        data = png(g)
        if not check and (not path.exists() or path.read_bytes() != data):
            path.write_bytes(data)
        assert path.read_bytes() == data, path
        print(name, g.w * 2, g.h * 2)


if __name__ == "__main__":
    main()
