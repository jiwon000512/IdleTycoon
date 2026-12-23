"""계단, 굴 아치, 빵집·낚시터·횟집 출입구. 장식만 굽고 표지 아이콘은 게임이 얹는다."""
from pathlib import Path

from PIL import Image
from village_sheet import piece, save

HERE = Path(__file__).resolve().parent


def entrances(arches, signs):
    stairs = piece(arches, (38, 39, 923, 769), (64, 52), hole=40)

    # 중앙 통로 폭(92px)을 유지하고 양옆 문설주를 따로 읽는다.
    arch = Image.new('RGBA', (120, 98))
    arch.paste(piece(arches, (1041, 140, 1200, 769), (14, 84), hole=40), (0, 14))
    arch.paste(piece(arches, (1200, 39, 1768, 769), (92, 98), hole=40), (14, 0))
    arch.paste(piece(arches, (1768, 140, 1927, 769), (14, 84), hole=40), (106, 14))

    awning = piece(signs, (103, 96, 983, 369), (136, 30), hole=40)
    # 낚시터 표지는 왼쪽으로 5px 치우친다. 찌와 바늘 사이의 판만 넓힌다.
    fishing = Image.new('RGBA', (130, 66))
    fishing.paste(piece(signs, (119, 458, 310, 861), (22, 66)), (0, 0))
    fishing.paste(piece(signs, (310, 458, 760, 830), (76, 61)), (22, 0))
    fishing.paste(piece(signs, (760, 458, 968, 861), (32, 66)), (98, 0))

    # 아이콘 하단은 천 위에서 35px. 생선 두 마리의 등은 이보다 낮게 둔다.
    seafood = Image.new('RGBA', (134, 58))
    seafood.paste(piece(signs, (94, 954, 992, 1140), (134, 32), hole=40), (0, 0))
    seafood.paste(piece(signs, (143, 1140, 943, 1364), (120, 26), hole=40), (7, 32))
    # 예전 광장에서 쓰는 글자 판도 표지 밑에 둔다.
    plate = piece(signs, (310, 458, 760, 830), (74, 28))
    seafood.alpha_composite(plate, (30, 0))
    return stairs, arch, awning, fishing, seafood


if __name__ == '__main__':
    stairs, arch, awning, fishing, seafood = entrances(
        Image.open(HERE / 'raw/village_arches.png').convert('RGB'),
        Image.open(HERE / 'raw/village_headers.png').convert('RGB'))
    save(stairs, HERE.parent / 'stairs.png', px=2)
    save(arch, HERE.parents[1] / 'Shop/arch.png')
    save(awning, HERE.parent / 'awning.png')
    save(fishing, HERE.parent / 'fishing_door.png')
    save(seafood, HERE.parent / 'restaurant_door.png')
