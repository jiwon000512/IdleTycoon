"""냇가 꽃과 돌, 붓꽃과 물풀. 한 시트에서 같은 색을 읽고 원래 투명 여백에 놓는다."""
from pathlib import Path

from PIL import Image
from village_sheet import piece, save

HERE = Path(__file__).resolve().parent
RIVER = HERE.parents[3] / 'Resources/Sprites/Riverside'
PARTS = {
    'bank_bloom': ((22, 168, 469, 451), (66, 40)),
    'iris': ((533, 73, 997, 487), (64, 52)),
    'stepping_stones': ((1032, 225, 1526, 390), (116, 34)),
    'moss_stone': ((22, 611, 459, 941), (84, 56)),
    'root': ((515, 636, 1008, 935), (90, 44)),
    'rush': ((1067, 574, 1508, 952), (64, 58)),
}
PADDING = {
    'bank_bloom': ((70, 40), (2, 0)),
    'stepping_stones': ((116, 42), (0, 6)),
    'moss_stone': ((90, 56), (4, 0)),
}


if __name__ == '__main__':
    sheet = Image.open(HERE / 'raw/village_banks.png').convert('RGB')
    for name, (bounds, size) in PARTS.items():
        folder = RIVER if name in ('iris', 'root', 'rush') else HERE.parent
        canvas, offset = PADDING.get(name, (None, (0, 0)))
        save(piece(sheet, bounds, size, hole=2), folder / (name + '.png'),
             canvas=canvas, offset=offset)
