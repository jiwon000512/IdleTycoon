"""v1.43 초대와 마감. Pillow로 이 파일을 실행하면 같은 폴더 위에 PNG 네 장을 만든다."""
from pathlib import Path

from PIL import Image


OUT = Path(__file__).resolve().parent.parent
SIDE = OUT.parents[2] / "Sprites/World/Shop/wombat_side.png"


def cells(rows, colors):
    """원본 한 칸은 2×2px. 공백은 투명."""
    width = max(map(len, rows))
    grid = Image.new("RGBA", (width, len(rows)))
    for y, row in enumerate(rows):
        for x, key in enumerate(row):
            if key != " ":
                grid.putpixel((x, y), colors[key])
    return grid.resize((2 * width, 2 * len(rows)), Image.Resampling.NEAREST)


def bowl():
    # 청록빛 반사광은 그릇 안쪽과 아래쪽에만 둔다.
    return cells([
        "    ########    ",
        "  ##WWWWWWWW##  ",
        " #WWssssssssWW# ",
        "#WWsppppppppsWW#",
        "#pWWWWWWWWWWWWp#",
        " #spWWWWWWWWps# ",
        "  #spWWWWWWps#  ",
        "   ##spppps##   ",
        "     #pppp#     ",
        "     ######     ",
    ], {"#": (35, 43, 69, 255), "W": (255, 253, 243, 255),
        "p": (209, 231, 231, 255), "s": (137, 180, 181, 255)})


def stool():
    # 시안의 통나무 벤치 양 끝과 다리는 그대로 두고 가운데 30px만 뺀다.
    bench = Image.open(OUT.parent / "Decor/bench_log.png").convert("RGBA")
    seat = Image.new("RGBA", (72, 30))
    seat.paste(bench.crop((0, 8, 32, 38)))
    seat.paste(bench.crop((62, 8, 102, 38)), (32, 0))
    # 새싹이 붙었던 윗선은 바로 옆 나뭇결로 잇는다.
    seat.paste(bench.crop((24, 8, 30, 10)), (15, 0))
    return seat


def wave(side, raised):
    # 원본 발 피벗은 (46, 0). 왼쪽에만 2px 여백을 더해 (48, 0)으로 맞춘다.
    frame = Image.new("RGBA", (96, 94))
    frame.paste(side, (2, 0))
    # 팔을 이루는 원본 칸에서 털, 밝은 털, 그림자, 발톱, 선을 가져온다.
    samples = {"c": (28, 34), "f": (29, 35), "b": (27, 36),
               "a": (27, 40), "e": (32, 40), "#": (31, 40)}
    colors = {key: side.getpixel((2*x, 2*y)) for key, (x, y) in samples.items()}
    # 팔을 들어 드러난 배. 원본의 27열 37행에서 시작한다.
    belly = cells(["bbbbbb## ", "bbbbbb## ", "aabbbb## ",
                   "aaaaaa#  ", "aaaaa##  "], colors)
    frame.paste(belly, (56, 74))
    # 같은 어깨에 앞발 끝을 두 칸 차이로 붙인다. 첫 행은 원본 34행.
    if raised:
        arm = [
            " cccc        ###",
            "bcffcc      #ffe#",
            "bccffcc#####cffb#",
            " b#bcccfffcccb##",
            "   ##bbbbbbb##",
            "     #######",
        ]
    else:
        arm = [
            " cccc",
            "bcffcc",
            "bccffcc####",
            " b#ccffffcc###",
            "   #bcccccfce#",
            "    ##bbbbbe#",
            "      ######",
        ]
    frame.alpha_composite(cells(arm, colors), (56, 68))
    return frame


if __name__ == "__main__":
    bowl().save(OUT / "bowl.png")
    stool().save(OUT / "stool.png")
    original = Image.open(SIDE).convert("RGBA")
    for index in range(2):
        wave(original, index).save(OUT / f"wave_{index}.png")
