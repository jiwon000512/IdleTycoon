"""웜뱃의 네모난 똥 · 냄새 김 두 프레임. 15×19칸, 아래 중앙 피벗."""


def frames(body):
    # 원본 시트와 같이 올리브색 두 가닥이 서로 엇갈려 위로 흐른다.
    for phase in range(2):
        out = body.copy()
        for i, start in enumerate((3, 9)):
            for y in range(4):
                x = start + (y + phase + i + 1) % 2
                out[2*y:2*y+2, 2*x:2*x+2] = (136, 157, 69, 255)
        yield out


if __name__ == '__main__':
    from make_bakery_set import SHOP, assemble, save

    for index, pixels in enumerate(frames(assemble(SHOP / 'poop_0'))):
        save(SHOP / f'poop_{index}', pixels)
