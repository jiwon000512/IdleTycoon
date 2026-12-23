"""도토리네 참새 원화의 한 칸을 월드 스프라이트의 2×2픽셀로 옮긴다."""
from io import BytesIO
from pathlib import Path
import sys

from PIL import Image

SOURCE = Path(__file__).resolve().parent
sys.path.insert(0, str(SOURCE.parents[3] / 'Sprites' / 'World' / 'Source~'))
from snap_codex import snap


if __name__ == '__main__':
    # snap은 바깥과 이어진 흰 칸을 투명으로 읽으므로 투명 원화를 흰 바탕에 올려 넘긴다.
    with Image.open(SOURCE / 'raw' / 'sparrow.png') as bird:
        sheet = Image.new('RGB', bird.size, 'white')
        sheet.paste(bird, mask=bird.getchannel('A'))

    # 원화에서 측정한 주기와 시작점. 꼬리 틈과 두 발의 아랫선까지 한 칸씩 잡는다.
    with BytesIO() as buf:
        sheet.save(buf, 'PNG')
        cells, _ = snap(buf, raw=True, min_hole=40, fixed=(46.5, 22, 45, 39))

    if cells.shape != (20, 24, 4):
        raise ValueError(f'참새 원화의 격자를 확인하세요. {cells.shape}')
    sprite = Image.fromarray(cells.repeat(2, axis=0).repeat(2, axis=1))
    sprite.save(SOURCE.parent / 'sparrow.png')
    print('sparrow.png', sprite.width, sprite.height)
