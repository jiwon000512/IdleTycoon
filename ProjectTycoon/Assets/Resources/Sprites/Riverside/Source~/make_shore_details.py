"""설계 81 냇가 단면. Python 3 + Pillow. 한 문자 = 바닥 1텍셀 = 월드 1/40유닛.

각 도안은 위에서 아래로 읽는다. 공백은 투명하고, 왼쪽부터 0~7번이다.
24×18칸의 아래 가운데가 붙는 자리다. 스프라이트 배율을 적용하지 않는다.
"""
from pathlib import Path

from PIL import Image, ImageColor

OUT = Path(__file__).resolve().parents[1] / "shore_details.png"
W, H = 24, 18
# 회갈색 돌과 젖은 밑단, 풀과 흙, 얕은 물속 돌, 모래와 조개
COLORS = {
    "w": "fff9e5", "h": "e1d4bc", "t": "bca99b", "r": "998580",
    "s": "796567", "d": "56474d", "a": "426264", "b": "2c4d54",
    "k": "352329", "g": "82b6aa",
    "U": "d6e490", "L": "adbf72", "M": "89a459", "F": "627e49", "D": "415638",
    "Y": "e2b375", "O": "bb8156", "B": "8d5741", "K": "633a32", "S": "482c2b",
    "q": "78b9ac", "v": "589c96", "m": "3e8587", "n": "306d78", "z": "275866",
    "C": "ffe8b6", "H": "ecbf89", "T": "c4926b", "R": "93634f",
    "P": "f4ab82", "p": "c47860",
}
INK = {key: ImageColor.getrgb("#" + value) + (255,) for key, value in COLORS.items()}

PATTERNS = (
    # k는 진한 옆선과 밑선, d는 햇빛이 닿는 윗선, g는 젖은 면의 반사광이다.
    # 0  둥글고 높게 솟은 돌, 왼쪽의 납작한 돌과 앞쪽의 조약돌
    (
        "          ddddd",
        "        ddhwwhhdd",
        "       dhttthtttrd",
        "      dhttttttttrrd",
        "      ktttttttrrrsk",
        "     krttrrrrrrrsssk",
        "  dddkrrrrrrrrssssdk",
        " dhhhtrdssrrrsssddak",
        "khttttrsdddddssdaagk",
        "krtrrssdkhhttddgaabk",
        " ksggaakttttrrskkkk",
        "  kkkkkkkraggaak",
        "         kkkkkk",
    ),
    # 1  한쪽으로 길게 내려앉은 덩이. 모서리를 따라 감긴 이끼
    (
        "     DDD   DD",
        "     DLMDDDLD",
        "   DDLMMFMLFD",
        "  DULMMMMFFFDdd",
        " dMMFFDFDFDrttrd",
        " khDFttDttttttrrd",
        "kthtttttrrrrrrsskddd",
        "ktttrrrrddddsssdkhhrdk",
        "krrrsssdthhtdddktrrrsk",
        " kssssdkhttttrskssagk",
        "  kagaakrtrrssakkkkk",
        "   kkkkkkkagabk",
        "          kkkk",
    ),
    # 2  둥근 몽돌 세 알
    (
        "         dddd",
        "  ddddd dthhrk",
        " dthhtrdktrrsk",
        "khttttrkkgaakk",
        "krrrssdkdkkk",
        " kgaakthhtrk",
        "  kkkkkragak",
        "       kkkk",
    ),
    # 3  모래색 납작돌과 작은 돌
    (
        "   ddd   dddd",
        "  dHTTk dHHHTdd",
        "  kTRRkdHCHHHTTk",
        " ddkkskHTTTTTRRk",
        "dHHTskkRRdddkkk",
        "kTTRk dHHTTTk",
        " kkk  kTTRRRk",
        "       kkkkk",
    ),
    # 4  잎이 겹친 흙 윗단, 아래쪽으로 늘어진 이끼 줄기
    (
        "      DDD",
        "   DDDDLF   DDDD",
        "   DULDMF DDMLFD DD",
        " DDDFMMDFDLMFDDDLMLD",
        "DULLMLLMLLLMFMMLMFD",
        "DMMMMFFMMFFMMMMFFDS",
        " DFFDBDFMDDFMFDDKS",
        "  SKKOBFMDSFMFBKS",
        "   SKKSMFSKDFDKS",
        "     D FM  DFK",
        "     F  D  MF",
        "        D  FD",
        "          MF",
        "          D",
    ),
    # 5  짧은 잔디와 물가로 드러난 마른 뿌리
    (
        "           DD",
        "  DD DD  DDLMDDDD",
        "  DULMD DLMFDDLUF",
        "DDLMFMMMLMFFDFMFD",
        "DMMFDFMFFDDOBDFDFS",
        " SKBKDOOBBYOKKOBK",
        "  SKOKBKSYBKSBS",
        "   SOB  OOB  SBY",
        "   K   OB O    B",
        "       K  YB",
        "         B",
    ),
    # 6  물에 비친 푸른색만 남긴 자갈
    (
        "  qv",
        "  mn    vqqv",
        "       qvvvmm",
        " vvm   vmmnnz",
        "qmnn    nnzz",
        " nz  qvv     v",
        "     vmn     n",
        "      nz",
    ),
    # 7  물결에 밀려온 조개, 잘게 부서진 껍질과 모래알
    (
        "      dd dd d",
        "     dCHdCHdPd dd",
        " dddkHPCHCHCPkdTTk",
        "dHHTkPHpHPpHPkkRRk",
        "kTTRkkpPHPHPkk kk",
        " kkk  kpHPpk ddd",
        "       kTTk kTTrk",
        "       kkkk  kkk",
    ),
)


def make_sheet():
    assert len(PATTERNS) == 8
    image = Image.new("RGBA", (W * len(PATTERNS), H))
    for index, rows in enumerate(PATTERNS):
        width = max(map(len, rows))
        assert width <= W and len(rows) <= H
        left = index * W + (W - width) // 2
        for y, row in enumerate(rows, H - len(rows)):
            for x, key in enumerate(row, left):
                if key != " ":
                    image.putpixel((x, y), INK[key])
    return image


if __name__ == "__main__":
    sheet = make_sheet()
    sheet.save(OUT)
    print(OUT.name, sheet.size, sheet.mode)
