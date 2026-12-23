"""대기 조이스틱과 유물 결과의 빈 별. python -B make_controls.py [--check] (Pillow)."""
import argparse
from pathlib import Path

from PIL import Image

OUT = Path(__file__).resolve().parent.parent
UI = OUT.parents[2] / 'Sprites' / 'UI'

# make_ui6.controls의 세 겹 원과 네 방향 홈. 가운데 세 색은 RGB 그대로 45%.
IDLE = {
    '674237': '67423773', '442624': '44262473', '825240': '82524073',
    '986348': '986348aa', '84503a': '76412ebf', 'eab982': 'ffd999c8',
    'c39873': 'c39873a8', 'f1cf9e': 'fff5dafa', '875b48': 'e8be8adb',
    '80503d': '653b2ce0', 'edc293': 'fff1cff2',
}

# ui6_icons.status의 금별. 반사광을 낮추고 위쪽을 어둡게 해 빈 홈으로 보이게 한다.
EMPTY = {
    'fff2ab': 'b6ada4ff', 'ffffff': 'd0cac2ff', 'ffcd58': 'b6ada4ff',
    'f9ba35': 'd9d4cdff', 'ce732e': 'f4eee5ff',
}


def variant(source, colors):
    # 원본과 같은 칸에 칠한다. 바깥 투명 칸과 진갈색 외곽선은 그대로 둔다.
    palette = {(0, 0, 0, 0): (0, 0, 0, 0), (52, 32, 32, 255): (52, 32, 32, 255)}
    for src, dst in colors.items():
        palette[tuple(bytes.fromhex(src + 'ff'))] = tuple(bytes.fromhex(dst))
    with Image.open(UI / source) as original:
        result = original.convert('RGBA')
    pixels = result.load()
    for y in range(result.height):
        for x in range(result.width):
            pixels[x, y] = palette[pixels[x, y]]
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='저장하지 않고 픽셀 비교')
    args = parser.parse_args()
    for name, image in [('joystick_idle.png', variant('joystick_base.png', IDLE)),
                        ('star_empty.png', variant('icon_star.png', EMPTY))]:
        if args.check:
            with Image.open(OUT / name) as saved:
                if saved.size != image.size or saved.tobytes() != image.tobytes():
                    raise ValueError(f'{name} 재현 결과가 다름')
        else:
            image.save(OUT / name)
        print(name, image.size)


if __name__ == '__main__':
    main()
