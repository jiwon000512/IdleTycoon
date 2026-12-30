"""동쪽 밀밭 수로. python3 -B make_channels.py [--check]
한 칸 2px, 80×32px, 피벗 아래 가운데. 수로 중심은 피벗에서 위로 0.2유닛.
회전한 타일도 길이 방향으로 1유닛마다 반복한다.
"""
import argparse

from make_wheatfield import DAMP, DRY, Grid, OUT, meta, png


# 흙둑은 두 상태에 공통. 제분소 취수구 물빛, 광장 자갈샘의 물결.
BANK = dict(d=DAMP[1], b=DRY[0], o=DRY[1], a=DRY[2], h=DRY[3],
            t=DRY[4], c=DRY[5], f="68703e", l="a6ad55", g="d2c66c")
WATER = dict(n="285e68", d="306d78", b="398995", a="45949a", s="64b9b2",
             m="9addcd", w="c0f1df")
SILT = dict(n=DAMP[1], d="864831", b="ae6c42", a="b9794c",
            s="cf905b", m="dfa768", w="f1c587")


def channel(wet):
    g = Grid(40, 16)
    # 두 둑의 굴곡은 서로 다른 자리에서 바뀐다. 양 끝에 걸친 굴곡은 다음 장까지 잇는다.
    far = [4]*6 + [5]*6 + [4]*5 + [3]*7 + [4]*8 + [5]*4 + [4]*4
    near = [12]*3 + [13]*7 + [12]*4 + [11]*6 + [12]*9 + [13]*5 + [12]*6
    fill = WATER if wet else SILT
    for x, (top, bottom) in enumerate(zip(far, near)):
        # 멀리 보이는 둑의 안쪽 턱과 가까운 둑의 밝은 윗면
        for y, key in enumerate("ahood"[:top-1] + "d"):
            g.rows[y][x] = BANK[key]
        for y in range(top, bottom):
            key = "d" if y == top else "a" if y == bottom-1 else "b"
            g.rows[y][x] = fill[key]
        for y, key in enumerate("thaoo"[:16-bottom], bottom):
            g.rows[y][x] = BANK[key]

    def run(y, start, length, color):
        for i in range(length):
            g.rows[y][(start+i) % g.w] = color

    # 흙 덩어리, 짧은 풀과 모래알. 가장자리에는 타일을 끊는 세로선을 두지 않는다.
    for y, x, n, key in ((0, 37, 7, "h"), (0, 8, 5, "o"), (0, 18, 4, "h"),
                         (1, 5, 4, "a"), (1, 13, 3, "t"), (1, 27, 5, "a"),
                         (2, 7, 4, "a"), (2, 23, 4, "b"), (3, 33, 3, "b"),
                         (11, 15, 3, "h"), (12, 23, 6, "h"), (12, 37, 7, "a"),
                         (13, 2, 4, "a"), (13, 19, 3, "a"), (13, 30, 4, "h"),
                         (14, 37, 5, "o"), (15, 6, 5, "a"), (15, 25, 6, "a")):
        run(y, x, n, BANK[key])
    g.stamp(9, 0, [".ct", "thab", ".oo"], BANK)
    g.stamp(25, 0, ["l..g", ".lf", "..f"], BANK)
    g.stamp(5, 13, ["..g.", "l.lg", ".ff"], BANK)
    g.stamp(19, 12, [".tt..c", "hhao", ".oo"], BANK)
    g.stamp(34, 13, ["ct", "ao"], BANK)
    if wet:
        # 수면 반사 한 줄이 양끝으로 나뉘어 이어진다.
        run(7, 37, 6, WATER["s"])
        run(8, 38, 4, WATER["a"])
        g.stamp(5, 9, ["..ssmms", "aaa....sa"], WATER)
        g.stamp(15, 6, ["aaass", "...swwms..s"], WATER)
        g.stamp(26, 9, ["...ssa", "asm...a"], WATER)
        g.stamp(30, 6, ["ass..a"], WATER)
        g.stamp(8, 5, ["nnn", ".d"], WATER)
        g.stamp(21, 10, ["..ssm", "aaa"], WATER)
    else:
        # 드러난 바닥의 작은 균열과 둥근 자갈
        run(8, 36, 7, SILT["a"])
        g.stamp(3, 6, ["..d....d", "...d..d", "...ndd", ".dd..d", "d.....dd"], SILT)
        g.stamp(13, 7, [".mw..s", "msad", ".dd"], SILT)
        g.stamp(20, 5, ["..d", "d..d", ".ddd..dd", "....dd", ".....d"], SILT)
        g.stamp(29, 8, ["s...sm", "...mad", ".s..d"], SILT)
        g.stamp(9, 10, ["aa.ssm", ".aa"], SILT)
        g.stamp(34, 6, ["as", "..s"], SILT)
    return g


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="파일을 쓰지 않고 재현 결과 확인")
    check = parser.parse_args().check
    for name, wet in (("channel_dry", False), ("channel_wet", True)):
        grid = channel(wet)
        assert (grid.w, grid.h) == (40, 16)
        assert all(all(row) and row[0] == row[-1] for row in grid.rows), name
        path = OUT / (name + ".png")
        data = png(grid)
        meta(path.with_suffix(".png.meta"), OUT / "bed_dry.png.meta", check)
        if not check and (not path.exists() or path.read_bytes() != data):
            path.write_bytes(data)
        assert data == path.read_bytes(), path
        print(name, "80x32")


if __name__ == "__main__":
    main()
