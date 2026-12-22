"""냇가 골목 소품 원본. Python 3 + Pillow로 실행. 한 칸 2px, PPU 80, 아래 가운데."""
from pathlib import Path
import re
from uuid import uuid4

from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[1]
# 광장의 나무, 새순과 몽돌 색. 물에 가까운 잎과 젖은 돌에는 청록색이 비친다.
COLORS = dict(
    k="#342020", w="#fcfcf4", s="#59352b", b="#794b39", o="#a46849",
    a="#c4895c", h="#dfa66d", t="#f7cf92", c="#fff5c3", g="#f0aa55",
    d="#384e39", f="#55784a", m="#80a557", l="#adbf72", u="#d7e490",
    D="#355951", F="#48806a", M="#74a66a", L="#a5c777",
    p="#8264a5", i="#ae90d9", j="#dfc6fa",
    R="#9e4340", r="#d96150", e="#ff9b7c",
    B="#544652", A="#756875", G="#998e90", H="#c7bbad", W="#e5dacc",
    n="#334454", q="#4e6773", y="#78969b", z="#adc7bb",
    P="#bc5b71", x="#ec8f99", X="#ffbdc2", T="#ffe5dc",
)


def meta(target, sample):
    # 재생성 때 이미 부여한 GUID를 유지한다.
    if not target.exists():
        data = sample.read_text(encoding="utf-8")
        data = re.sub(r"(?m)^guid: .*", "guid: " + uuid4().hex, data)
        target.write_text(data, encoding="utf-8", newline="\n")


class Grid:
    def __init__(self, width, height):
        self.im = Image.new("RGBA", (width, height))
        self.pen = ImageDraw.Draw(self.im)

    def stamp(self, x, y, *rows):
        for j, row in enumerate(rows, y):
            for i, ch in enumerate(row, x):
                if ch != ".":
                    assert 0 <= i < self.im.width and 0 <= j < self.im.height, (i, j)
                    self.pen.point((i, j), COLORS[ch])

    def line(self, ch, *points):
        self.pen.line(points, COLORS[ch])

    def save(self, name, edge="k"):
        # 상하좌우 한 칸만 두른다. 부유하는 개구리밥은 잎 자체의 짙은 아랫면만 남긴다.
        if edge:
            framed = Image.new("RGBA", self.im.size)
            alpha = self.im.getchannel("A")
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                framed.paste(COLORS[edge], (dx, dy, dx+self.im.width, dy+self.im.height), alpha)
            framed.alpha_composite(self.im)
        else:
            framed = self.im
        assert framed.getbbox() == (0, 0, *framed.size), (name, framed.getbbox())
        tile = framed.resize((framed.width*2, framed.height*2), Image.Resampling.NEAREST)
        path = OUT / (name + ".png")
        meta(path.with_suffix(".png.meta"), OUT.parent / "Interiors/bread_basket.png.meta")
        if path.exists():
            with Image.open(path) as saved:
                if saved.mode == tile.mode and saved.size == tile.size and saved.tobytes() == tile.tobytes():
                    return
        tile.save(path)
        print(name, *tile.size)


def iris():
    g = Grid(32, 26)
    # 세 송이의 꽃대와 뒤쪽 칼잎
    g.line("f", (8, 13), (11, 21))
    g.line("l", (7, 13), (10, 21))
    g.line("m", (15, 8), (15, 17), (16, 21))
    g.line("f", (16, 8), (16, 17))
    g.line("l", (24, 10), (22, 19))
    g.stamp(18, 6, "..l", "..m", ".lm", ".mf", ".mf", "lf", "mf", "mf", "ff")
    g.stamp(11, 11, "l", "um", "lm", "lmf....l", ".mf...lm", ".mfd..mf", ".mfdfmf",
            "..ffdff", "..dfdfd", "...dfd")
    # 위쪽 꽃잎과 금색 무늬, 좌우로 처진 아래 꽃잎
    g.stamp(10, 1, "....jj", ".ji.wji.ij", ".wijjippji", "..iippipi",
            "...pjgcp", ".jjicggijj", "wiiipgpiiii", "iip.ijip.pi", "pp..iip..pp", ".....p")
    g.stamp(2, 7, "...jj", "ji.wji.ii", "ijiiipii", ".picgpi", "jjipgpii", "ii.jip.pi", "p..ip..p")
    g.stamp(22, 6, "....i", ".jj.ji", ".wijiip", "..jcgijj", ".jipgpip", "ii.ip..p", "p..p")
    # 앞 잎은 한쪽으로 휘거나 밑동에서 부채처럼 펼쳐진다.
    g.stamp(1, 15, "ul", ".lm....l", "..lm...lm", "...lm..mf", "....mm.mf", "l...lmfmfd",
            ".lm..lmffm", "..mmmfmmffd", "....ffffdd")
    g.stamp(10, 15, "......u", "l.....l", "lm...lm", ".lm..mf..ul", "..mflmf.lm", "..lmfmflm",
            "...mfmfmf", ".lmfmfffmm", "..ffmffddf", "....dddd")
    g.stamp(19, 12, "...........l", "..........lm", ".......l.lm", ".l....lm.lf", ".lm...mflf",
            "..m..lmff", "..fmlmf..ul", "..lmff..lm", ".lmff.mmf", "lmffmmff",
            "mfmfff", "ffd")
    g.save("iris")


def rush():
    g = Grid(32, 29)
    # 가늘고 긴 줄기에 기울기가 다른 부들 세 대
    g.line("m", (6, 13), (10, 24))
    g.line("l", (14, 9), (14, 23))
    g.line("f", (15, 9), (15, 23))
    g.line("m", (24, 12), (20, 23))
    g.stamp(3, 6, "b", "th", "wob", "hob", ".aob", ".aob", ".aob", "..ob", "..b")
    g.stamp(13, 1, ".b", ".h", "thb", "wob", "hob", "aob", "aob", "oob", "obb", ".b")
    g.stamp(23, 4, "....a", "...tb", "..whb", "..hob", ".aob", ".aob", ".oob", "abb", "bb")
    # 가느다란 낟알과 휜 갈댓잎
    g.stamp(17, 7, "...t", ".ht", ".ta", "tho", "ha", "h", "l", "m", "m", "m", "f")
    g.stamp(1, 16, "lll", "...lm", "....lm", ".....lm", "......mm", "......lmf",
            ".......mf", ".......lmf", "........mf")
    g.stamp(9, 10, "l", "lm", "lm", ".mf", ".lm", "..mf", "..mf", "..lmf", "...mf",
            "...lmf", "....mf", "....mf")
    g.stamp(18, 13, "....l", "...lm", "..lm", "..mf", ".lmf", ".mf", ".mf", "lmf", "mf", "ff")
    g.stamp(21, 14, ".......mml", "......lm", ".....lm", "....lm", "...lmf", "..lmf",
            "..mf..l", ".lmf.lm", ".mflmf", "lmfmf", "mfff", "fff")
    g.stamp(4, 18, "............l", "....u......ul", "l...lm.....lm...l", "lm..lm...l.mf..lm",
            ".lm..mf..lmff.lm..ul", "..mm.mfd.lmfflmf.lm", ".u.mmfmlfdmfmmf.lmf", "..lmffmlffmfmflmmf",
            "....ffdmfmfffmffd", "......ddddffdd")
    g.save("rush")


def wash():
    g = Grid(31, 12)
    # 서로 다른 크기의 몽돌 사이로 수면이 보이게 띄운다.
    g.stamp(8, 1, "...l", "l..m", "um.mf.l", ".lmfmlm", "..mfmf", "...ffd")
    g.stamp(4, 4, "..HHHH", ".HwwHHG", "WHHHHGGA", "HGGGGAAB", ".AAGABB", "..BBB")
    g.stamp(1, 7, ".WH", "HGA", ".AB")
    g.stamp(11, 7, ".zWGG", "zHGGAA", "GGAAAB", ".BBBB")
    g.stamp(17, 3, ".WwH", "HGGGA", ".AAB")
    g.stamp(20, 8, "zG", "AB")
    g.stamp(25, 5, "..m.l", "l.ml", ".mf", "zHG", "AA")
    g.save("wash")


def root():
    g = Grid(45, 22)
    # 굵은 왼쪽 그루터기. 물을 향한 오른쪽 뿌리는 갈라지고 낮아진다.
    g.stamp(3, 3, ".l......u", ".lm..l.lm", "..lm.m.mf..l", "l..mmfmff.lm",
            "lm.lmffmflm", ".lmfmffdmf", "..ffffddd", "...dddd")
    g.stamp(11, 1, ".thh", "httha..ah", ".haao.bao", "..haabao", "...haaoob",
            "...haaoobo", "...hahaaobb", "..ahaahaaoobb", ".ohaaooohaaoo", "aohaobboooo")
    g.stamp(24, 5, ".......h", "......ha", "....tha", ".aahao", "haaoob", "aoobb", "oob")
    g.stamp(3, 8, "............haaaoo", ".........thhaaaahaaooa",
            ".......thhaoooobbhhaahha", "......haaaoobbssboohhaahhhaa",
            ".....haaobbbsaaoooobooaaaahhhhaaa......h",
            "...thaaoobbooaobbbboooobboooaaaahhhhhhhaa",
            "..haaoobohaobbs...ssbbboooobbbboooooobb",
            ".haobbohhaobb.......sssbbooooobbbbbss",
            "haob..haobbs............sssboooaaao",
            "bb...haobs..................sbbbooaaha",
            "....haobs.......................ssbbboa",
            "....oobs............................ssb", "....bb")
    # 옹이와 한쪽으로 흘러내리는 이끼
    g.stamp(17, 10, ".haaha", "haobbao", "aosssob", "boasobb", ".booob")
    g.stamp(6, 6, "........lluml", "......ulllmlmm..ll", "....lllmmlmmmflllm",
            "...lumlmfffmmffmmff", ".llmmfffd.ffdfd.ffd", "lmfffmd....d.f", "ffd.fm.......d", ".d..df")
    g.stamp(23, 9, "..ull", ".lllmm", "lmfmmff", "fd.ff.d", "....d")
    g.stamp(1, 14, "..WHH", ".HwwHG", "HHHHGGA", "HGGGAAB", ".AAAAB")
    g.stamp(11, 16, "..WHH", ".WWHHG", "HGGGGA", ".AAAB")
    g.stamp(18, 17, ".HHG", "GGAA", ".BB")
    g.stamp(24, 16, "WG", "AA")
    g.save("root")


def lily():
    g = Grid(28, 16)
    # 둥근 잎의 패인 곳을 서로 다른 방향으로 연다.
    g.stamp(2, 2, "..LLL..L", ".uLLL.MML", "uLLMMMMLLM", "LMMMLLMMMF",
            ".MMMMMFFF", "..FFFFDD")
    g.stamp(1, 10, ".uLLM", "LMMFM", ".FFF")
    g.stamp(9, 7, ".....LLLLLLL", "..LLLMMMLLLLLLM", ".LLMMLLLLMMMMMLM",
            "uLLLLLLMMMMLLLLLMM", "LMMMMMLLLLMFMMMMMF", ".MMMLLMMMF.FMMMFF",
            "..MMMMMMF..FFFFD", "....FFFF....DD")
    g.stamp(14, 1, ".....T", "..T.TTX..T", "..TTTwX.TX", "T.TXccgXXT.T",
            "TXTxgggxTTXT", ".XTXXTXXTTx", "..xxTXTxxP", "....xPxP")
    g.save("lily")


def duckweed():
    g = Grid(20, 9)
    g.stamp(0, 3, ".L", "uMF", "FD")
    g.stamp(4, 1, ".LL..uM", "uLMF.FD", "FMFD", ".D")
    g.stamp(6, 5, "...l", "uM.MF", "FD..uLM", "....FFD")
    g.stamp(12, 2, ".MuM", "LFFD..uM", "D.....D")
    g.stamp(17, 0, "L", "D")
    g.stamp(2, 7, "M", "D")
    g.stamp(16, 6, "uM", "FD")
    g.save("duckweed", edge=None)


def creel():
    g = Grid(28, 23)
    # 어깨끈은 바구니 뒤로 넘어가고 앞쪽에 잠금 고리가 걸린다.
    g.stamp(4, 1, "....ooaaaaaaaoo", "..oahhhhhtthhhaao", ".ahobbbbbbbbbooaho",
            "ahb............boha", "ab..............boa", "ob...............ob", "ob...............bo")
    g.stamp(1, 8, "....ahhhhhhhhhhhhaa", "..hhttttttttttttthhaa",
            ".aaaooaaaaaaaaaaoooaao", "haaaaaaaaaaaaaaaaaaaaao",
            "aooooooooooooooooooooob", "ahhhhhhhhhhhhhhhhhhhhho", "aooooooooooooooooooooob",
            ".hhhhhhhhhhhhhhhhhhhha", ".aooooooooooooooooooob", ".ahhhhhhhhhhhhhhhhhhaa",
            "..aooooooooooooooooob", "...oaaahhhhhhhhhhaao", ".....booooooooooob", ".......bbbbbbbbb")
    # 대나무를 한 줄씩 번갈아 엮은 무늬
    for y, x0 in ((11, 2), (13, 4), (15, 3), (17, 5)):
        for x in range(x0, 21, 4):
            g.stamp(x, y, "tt", "ao")
    for x in (4, 19):
        g.line("b", (x, 11), (x, 18))
        g.line("a", (x+1, 11), (x+1, 18))
    g.stamp(3, 4, "......hhhhhhh", "...httccctttttth", "..tccaaaaaaaaaatth",
            ".thhaahhhhhhhhaaaho", "ttaaaaaaaaaaaaaaahh", "ohttthhhhhhhhhhhhao",
            ".boaaatttttttaaaob", "...bbbbooooobbbb", "......sssssss")
    g.stamp(10, 6, ".sssss", "stwwths", "sbsssbs")
    g.line("s", (5, 11), (8, 12), (17, 12), (20, 11))
    g.stamp(10, 11, "sshhss", "bahhas", ".btts", ".sggs", "..ss")
    # 흰 줄이 있는 빨간 찌
    g.stamp(20, 9, "....s", "....b", "...kkk", "..kerRk", ".kewrrR", ".krrrRR",
            ".kwwTTT", ".kTTTHH", "..kHHA", "...kb", "...ks")
    g.save("creel")


def net():
    g = Grid(35, 21)
    # 푸른 그물을 포갠 뒤 금빛 줄을 위에 놓는다. 접힌 면을 따라 그물코 방향이 바뀐다.
    for y, (left, right) in enumerate(((12, 17), (9, 21), (7, 24), (6, 25), (5, 26),
                                       (4, 26), (4, 27), (3, 28), (2, 29), (2, 31),
                                       (1, 32), (1, 33), (2, 33), (3, 32), (5, 31),
                                       (6, 29), (9, 26), (12, 22), (14, 19)), 1):
        for x in range(left, right+1):
            layer = y - x//6
            base, cord = ("q", "z") if layer < 8 else ("n", "y")
            if layer >= 12:
                base, cord = "n", "q"
            crossing = (x + y) % 6 == 0 or (x - y) % 6 == 0
            g.stamp(x, y, cord if crossing else base)
    g.line("n", (3, 8), (7, 8), (18, 11), (26, 11), (29, 10))
    g.line("z", (3, 9), (7, 9), (18, 12), (26, 12), (29, 11))
    # 오른쪽에 타원으로 감아 겹쳐 둔 밧줄. 안쪽으로 그물코가 보인다.
    g.stamp(17, 2, ".....oaaaaaao", "...ahtttttthha", "..htabbbbbbaath", ".habbahtthhabbao",
            ".tbahabbbbbaahbh", "htbhb.......bahh", "hbhab.......bahb", "aabohhttttthhob",
            "ohaabbbbbbbbbah", ".bahhtttttthhao", "..obaahhhhhaabo", "...bboooooobb")
    g.stamp(24, 10, "sbhs", "sths", "sths", "bahb", ".booa", "..bohahhh", "....boooo")
    g.line("b", (2, 10), (8, 13), (16, 15), (24, 16), (31, 14))
    g.line("t", (2, 9), (8, 12), (16, 14), (24, 15), (31, 13))
    for x, y, cap, shade in ((2, 6, "r", "R"), (9, 10, "h", "o"), (16, 12, "r", "R")):
        g.stamp(x, y, "..kkk", ".kw" + cap*2 + "k", "kw" + cap*3 + shade + "k",
                "kwwTTTk", "kTHHHGk", ".k" + shade*3 + "k", "..kkk")
    g.save("net")


if __name__ == "__main__":
    meta(OUT.with_suffix(".meta"), OUT.parent / "Interiors.meta")
    iris()
    rush()
    root()
    lily()
    duckweed()
    creel()
    net()
    wash()
