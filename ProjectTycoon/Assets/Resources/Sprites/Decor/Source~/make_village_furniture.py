"""마을 벤치·가로등·화분. 그림은 반 칸 단위로 옮기고 가로등 기둥만 늘인다."""
from pathlib import Path
import sys

from PIL import Image

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[3] / 'Sprites/World/Plaza/Source~'))
from village_sheet import piece, save

PARTS = {
    'bench_log': ((23, 180, 479, 432), (102, 38)),
    'bench_iron': ((530, 135, 1016, 455), (98, 64)),
    'lamp_lantern': ((1134, 31, 1459, 462), (52, 88)),
    'lamp_globe': ((174, 536, 311, 983), (32, 108)),
    'plant_pot': ((549, 607, 871, 974), (50, 58)),
    'plant_box': ((959, 649, 1513, 972), (88, 60)),
}


def lantern(lamp):
    # 불빛의 중심이 기존 (38, 72)에 오도록 등 아래 곧은 나무 기둥을 22줄 연장.
    result = Image.new('RGBA', (52, 110))
    result.paste(lamp.crop((0, 0, 52, 62)), (0, 0))
    for y in range(62, 84):
        row = 62 + (y - 62) % 4
        result.paste(lamp.crop((0, row, 52, row+1)), (0, y))
    result.paste(lamp.crop((0, 62, 52, 88)), (0, 84))
    return result


if __name__ == '__main__':
    sheet = Image.open(HERE / 'raw/village_furniture.png').convert('RGB')
    for name, (bounds, size) in PARTS.items():
        p = piece(sheet, bounds, size, hole=40 if name == 'lamp_globe' else 5)
        if name == 'lamp_lantern':
            p = lantern(p)
        save(p, HERE.parent / (name + '.png'))
