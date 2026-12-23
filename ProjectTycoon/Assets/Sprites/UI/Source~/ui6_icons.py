"""공용 아이콘과 평가 메달 별의 칸 무늬. 흰색은 반사광, 빛은 왼쪽 위."""
import numpy as np
from PIL import ImageColor

INK = '#342020'


def pattern(rows, **colors):
    rows = rows.split()
    palette = {'#': INK, '.': '#00000000', **colors}
    rgba = {key: ImageColor.getcolor(value, 'RGBA') for key, value in palette.items()}
    assert all(len(s) == len(rows[0]) for s in rows), rows
    return np.array([[rgba[c] for c in row] for row in rows], np.uint8)


def outline(a, right=0, bottom=0, left=0):
    # 불투명 칸의 상하좌우에 한 칸만. 원래 있던 메뉴 여백은 바깥에 붙인다.
    a = np.pad(a, ((1, 1), (1, 1), (0, 0)))
    m = a[..., 3] > 0
    ring = np.zeros_like(m)
    for axis in (0, 1):
        ring |= np.roll(m, 1, axis) | np.roll(m, -1, axis)
    a[ring & ~m] = ImageColor.getcolor(INK, 'RGBA')
    return np.pad(a, ((0, bottom), (left, right), (0, 0)))


def release():
    # 줄 놓기. 릴과 같은 20×16칸에 펼친 웜뱃 앞발과 낚싯줄색 위 화살표.
    paw = outline(pattern("""
        .....hl....
        ..hl.lf....
        ..lf.lf.hl.
        ..lf.lf.lf.
        ..ef.ef.ef.
        ..lfffffffd
        hl.fffffffd
        lflffpppffd
        .fffpaaapfd
        .effpppppfd
        ..effpppfed
        ...effffed.
        ...leeeed..
    """, h='#ffebba', l='#f9c47e', f='#df9b5c', e='#b56b3e',
        d='#844733', p='#89483a', a='#b5624a'))
    arrow = outline(pattern("""
        ...l...
        ..lgg..
        .lwggg.
        lgggggg
        gggggdd
        ..lgd..
        ..lgd..
        ..lgd..
        ..lgd..
        ..ddd..
    """, l='#8bf1d2', g='#10b9a4', d='#14787a', w='#fff9de'))
    a = np.zeros((16, 20, 4), np.uint8)
    a[1:, :13] = paw
    mask = arrow[..., 3] > 0
    a[:12, 11:][mask] = arrow[mask]
    return a


def status():
    green = dict(l='#c7ec96', g='#5fa65d', d='#387345')
    yield 'icon_check', outline(pattern("""
        ........lg
        .......lgg
        ......lggd
        .l...lggd.
        lgl.lggd..
        ggglggd...
        .dgggd....
        ..dgd.....
        ...d......
    """, **green))
    yield 'icon_up', outline(pattern("""
        ....l....
        ...lgg...
        ..lgggg..
        .lgggggg.
        lgggggggg
        ggllgggdd
        ..lgggd..
        ..lgggd..
        ..lgggd..
        ..lgggd..
        ..ddddd..
    """, **green))
    yield 'icon_lock', outline(pattern("""
        ..lllll..
        .lwsssdd.
        .ls...sd.
        .ls...sd.
        .ls...sd.
        lhyyyyyyb
        lyyyyyyyb
        lyy###yyb
        lyy###yyb
        lyyy#yyyb
        yyyyyyyyb
        .bbbbbbb.
    """, w='#ffffff', l='#fff4cb', s='#c8bfac', d='#86776e',
        h='#fffbec', y='#e8a947', b='#b86a32'))
    yield 'icon_clock', outline(pattern("""
        ...gggg...
        .gllllllg.
        glww#fffld
        glff#fffld
        glff#fffld
        glff###fld
        glffffffld
        glffffffld
        dgffffffdd
        .dgllllgd.
        ...dddd...
    """, w='#ffffff', l='#ffdb85', f='#fff4db', g='#dc894b', d='#9e532d'))
    yield 'icon_star', outline(pattern("""
        ....ll....
        ....ly....
        ...lyyy...
        llllwyYYYY
        lyyyyyyyyb
        .lyyyyyyb.
        ..yyyyyb..
        ..yyyyyb..
        .lyyyyyyb.
        .yyb..yyb.
        .b......b.
    """, w='#ffffff', l='#fff2ab', Y='#ffcd58', y='#f9ba35', b='#ce732e'))


def menu():
    yield 'icon_bag', outline(pattern("""
        ....dddd....
        ...dl..ld...
        ..dddddddd..
        .llaaaaaaad.
        lwlaaaaaaaad
        laaaaaaaaaad
        laaaagghaaad
        .dddg#ggddd.
        laaagghhaaad
        laddddddddad
        lallllllldad
        laaaaaaaadad
        laaaaaaaadad
        laddddddddad
        daaaaaaaaadd
        .dddddddddd.
    """, l='#f5ae68', a='#c87037', d='#7f402c', g='#ffcf54',
        h='#ba731f', w='#fff2cc'), left=2, right=2)
    yield 'icon_edit', outline(pattern("""
        .......ll.......
        ......looo......
        .....looooo.....
        .......lo.......
        .......lo.......
        ..l....lo....l..
        .lo....lo....ol.
        loolllloollllooo
        oooddddooddddooo
        .do....od....od.
        ..d....od....d..
        .......od.......
        .......od.......
        .....oooood.....
        ......oood......
        .......dd.......
    """, l='#ffc567', o='#e47a37', d='#a3492a'))
    yield 'icon_clerk', outline(pattern("""
        .....hhhh.....
        .....rssr.....
        .oooo####oooo.
        oolllssssllloo
        oddddddddddddo
        hffffffffffffd
        hfbbfbbffffffd
        hfbbbbbfrrrrfd
        hfb#b#bffffffd
        hfbbhbbfrrrffd
        hfbc#cbffffffd
        hffbbbffrrrrfd
        hffffffffffffd
        hffffffffffffd
        .cccccccccccc.
    """, h='#fffcef', s='#9da2aa', r='#735b4f', o='#dc6734', l='#ffad5e', d='#a75230',
        f='#ffefce', c='#e4b887', b='#ae8061'), left=1, right=1, bottom=1)
    yield 'icon_relic', outline(pattern("""
        ....llllllll....
        ....dddddddd....
        .....laaaad.....
        ..gg.laaaad.gg..
        .ldllllaaaaddad.
        la#lwaaaaaaad#ad
        ld#laaaaaaaad#dd
        .dllgggmmgggddd.
        ..lgggmmmmgggd..
        ..lgggmttmgggd..
        ..lddddttddddd..
        ..llaaaaaaaadd..
        ...laaaaaaadd...
        ....daaaaadd....
        .....dddddd.....
        ....gggggggg....
    """, a='#cb673a', l='#fa9d5d', d='#883d2f', g='#ffca55', m='#65dcb3',
        t='#207f73', w='#fff9de'))

    # 15×15칸 너구리. 행상이 없을 때에도 코·눈과 밝은 콧등은 유지한다.
    raccoon = """
        ..bb.......bb..
        .bcbb.....bbcb.
        .bccblllllbccb.
        .bbllwwlllldbb.
        .llddddddddddb.
        .lddddddddddnb.
        ddffffdddffffdb
        dffwfffdfffwffb
        dff#ffhhhff#ffb
        bddfhh###hhfddb
        .bcchhh#hhhccb.
        .bbdhh#h#hhdbb.
        .bbbnhhhhhnbbb.
        ..bbbnnnnnbbb..
        ....bbbbbbb....
    """
    for suffix, tones in [
        ('', ['#8e5840', '#be8261', '#f5b881', '#ee9081', '#624137', '#fff1d4', '#d5aa82']),
        ('_away', ['#8f817c', '#c2b6aa', '#ded5c6', '#c8b1a0', '#756863', '#fff4df', '#dbd1c0'])
    ]:
        face = pattern(raccoon, w='#fffefa', **dict(zip('bdlcfhn', tones)))
        yield 'icon_merchant' + suffix, outline(face, right=1, bottom=1)


def stars():
    # 19×18칸의 마지막 열은 기존 투명 여백. 윤곽은 등급에 따라 움직이지 않는다.
    # 빈 홈, 구리·은·금의 깎인 모서리, 무지개 여섯 색 띠.
    facets = """
        .......hh.......
        .......wf.......
        ......lhfd......
        ......lhfd......
        .....lwhffd.....
        hhhhlhwhhffhhhhh
        llffhwwwhfffffdr
        .llffhwhfffffdr.
        ..llffhfffffdr..
        ...lfffffffdr...
        ...lffffffddr...
        ...lfffddfddr...
        ..lfffdrddfddr..
        ..lffdr..ddfdr..
        ..lfdr....dddr..
        ..dr........rr..
    """
    for tier, tones in [
        ('empty', ['#bcab99', '#ad9681', '#ad9681', '#ad9681', '#d6c5ae', '#ffe8ca']),
        ('brown', ['#c57946', '#ed9e5b', '#ffce89', '#fff6d0', '#9b512f', '#713a2a']),
        ('silver', ['#bed2df', '#def0f5', '#f7ffff', '#ffffff', '#8399b5', '#576484']),
        ('gold', ['#ffc235', '#ffdb55', '#fff091', '#ffffff', '#e78a21', '#b45527']),
    ]:
        star = pattern(facets, **dict(zip('flhwdr', tones)))
        yield 'star_' + tier, outline(star, right=1)

    rows = facets.split()
    rainbow = [
        ('#f77a76', '#dd445c'), ('#ffa34d', '#dc6035'), ('#ffdd55', '#eb982f'),
        ('#83d68c', '#3a9978'), ('#68bfe7', '#4177bc'), ('#c596ee', '#8954b2')
    ]
    bands = []
    for y, row in enumerate(rows):
        face, shadow = rainbow[y * len(rainbow) // len(rows)]
        bands.append(pattern(row, l=face, f=face, h=face, w='#fffdf0',
                             d=shadow, r=shadow))
    yield 'star_rainbow', outline(np.concatenate(bands), right=1)


def icons():
    yield from status()
    yield from menu()
    yield from stars()
