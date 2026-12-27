# 농장과 횟집 최종 칸 무늬. pwsh -File make_farm_restaurant.ps1
# make_farm_art.py 및 Restaurant/Source~의 make_board, make_table, make_tank 재생성 뒤 실행.
# 기존 통나무 도마, 찻잔 두 개, 나무 장 수조 시안과 같은 배치. 한 칸 2px, 피벗 아래 가운데.
param([string]$Destination = (Split-Path -Parent $PSScriptRoot))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$colors = [Collections.Generic.Dictionary[char,Drawing.Color]]::new()
$colors['.'] = [Drawing.Color]::FromArgb(0)
$palette = @'
X=352125 D=573032 J=763c31 j=8c4a34 b=a65b39 B=c47a47 W=dc9556 H=f6bb70
w=fff5d9 f=ffe1a0 G=ffca57 g=d68b36 u=96522b
k=302027 m=45404a n=676473 l=97969a L=c8c6bc
T=713a35 t=9b503c R=c06546 r=dd8052 o=f79f65 O=ffca88
q=76514d s=957067 S=b78e77 A=d8ac84 a=f4d099 e=ffebc5
P=893841 p=ba4b44 C=dd6b50 c=ed9b73 v=fbc792 i=fff2ca
z=274047 Z=386061 F=558a80
0=24514b 3=2c9295 4=38abac 5=59c8c5 6=9de5dc 7=e1fff3 8=79bb81 9=469371
h=74442e d=613524 y=935634 E=bd7b49 M=462e27 N=342125 Q=604035 V=8e664a U=2d1b1e
'@
foreach ($entry in $palette.Trim() -split '\s+') {
    $key, $hex = $entry.Split('=')
    $colors[[char]$key] = [Drawing.ColorTranslator]::FromHtml("#$hex")
}

function Write-WorldSprite([string]$Name, [int]$Width, [int]$Height, [string]$Cells) {
    $rows = $Cells.Trim() -split '\r?\n'
    if ($rows.Length * 2 -ne $Height) { throw "$Name height" }
    $bitmap = [Drawing.Bitmap]::new($Width, $Height)
    try {
        for ($y = 0; $y -lt $rows.Length; $y++) {
            $row = $rows[$y]
            if ($row.Length * 2 -ne $Width) { throw "$Name row $y width" }
            for ($x = 0; $x -lt $row.Length; $x++) {
                if (!$colors.ContainsKey($row[$x])) { throw "$Name ($x, $y)" }
                $color = $colors[$row[$x]]
                $bitmap.SetPixel(2*$x,   2*$y,   $color)
                $bitmap.SetPixel(2*$x+1, 2*$y,   $color)
                $bitmap.SetPixel(2*$x,   2*$y+1, $color)
                $bitmap.SetPixel(2*$x+1, 2*$y+1, $color)
            }
        }
        if ($Name -eq 'Restaurant/table') {
            # 기존 탁자는 윗판·찻잔·다리가 1px 단위로 이어진다. 바깥 두 픽셀까지 윤곽을 맞춘다.
            $edge = @(23,23,16,13,12,8,7,6,4,4,3,3,3,2,2,1) + (@(0) * 26) +
                    @(1,1,3,3,4,6,9,14,14) + (@(26) * 12) + @(28,29,29)
            for ($y = 0; $y -lt $Height; $y++) {
                for ($x = 0; $x -lt $Width; $x++) {
                    $right = if ($y -eq 3) { 67 } elseif ($y -eq 8) { 74 } else { $Width-1-$edge[$y] }
                    $depth = [Math]::Min(($x-$edge[$y]), ($right-$x))
                    if ($depth -lt 0) { $bitmap.SetPixel($x, $y, $colors['.']) }
                    elseif ($depth -lt 2 -or !$bitmap.GetPixel($x, $y).A) {
                        $bitmap.SetPixel($x, $y, $colors['X'])
                    }
                }
            }
        }
        $bitmap.Save((Join-Path $Destination "$Name.png"), [Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $bitmap.Dispose()
    }
}

# 투명 여백 10칸, 테두리 2칸. 이랑은 35, 59번째 줄, 작물 밑변은 30, 54, 78.
# 거름을 뿌릴 때 무늬가 움직이지 않도록 같은 흙에 다른 색을 입힌다.
$soil = [char[,]]::new(96,135)
function Set-Furrow([int]$Y, [int]$Start, [int]$End, [char]$Key) {
    for ($x = $Start; $x -le $End; $x++) { $soil[$Y,$x] = $Key }
}
foreach ($top in 12,36,60) {
    for ($y = $top; $y -lt $top+24; $y++) {
        Set-Furrow $y 12 122 'h'
        $soil[$y,12] = 'd'
        $soil[$y,122] = 'd'
    }
    Set-Furrow $top 12 122 'd'
    Set-Furrow ($top+1) 12 122 'd'
    Set-Furrow ($top+21) 12 122 'd'
    Set-Furrow ($top+22) 12 122 'k'
    Set-Furrow ($top+23) 12 122 'd'
    # 3~5칸짜리 흙덩이를 불규칙하게 이어 이랑 모서리에만 빛을 둔다.
    $rng = [Random]::new($top)
    for ($x = 13; $x -lt 117; $x += $rng.Next(6,11)) {
        $offset = $rng.Next(2,4)
        Set-Furrow ($top+$offset) $x ($x+$rng.Next(3,6)) 'y'
        Set-Furrow ($top+$offset+1) ($x+1) ($x+3) 'y'
        Set-Furrow ($top+$rng.Next(19,21)) $x ($x+$rng.Next(3,6)) 'd'
    }
    foreach ($i in 1..36) {
        $x = $rng.Next(14,119)
        $y = $top+$rng.Next(5,19)
        $soil[$y,$x] = 'y'
        if ($i % 3) {
            $soil[$y,($x+1)] = 'y'
            $soil[($y+1),$x] = 'd'
            $soil[($y+1),($x+1)] = 'd'
        }
        if ($i % 6 -eq 0) { $soil[$y,$x] = 'E' }
    }
}
foreach ($name in 'plot','plot_manure') {
    $rows = for ($y = 0; $y -lt 96; $y++) {
        $row = ('.' * 135).ToCharArray()
        if ($y -ge 10 -and $y -le 85) {
            for ($x = 10; $x -le 124; $x++) {
                if ($x -ge 12 -and $x -le 122 -and $y -ge 12 -and $y -le 83 -and $y -notin 35,59) {
                    $cell = $soil[$y,$x]
                    if ($name -eq 'plot_manure') { $cell = 'MNQVU'['hdyEk'.IndexOf($cell)] }
                    $row[$x] = $cell
                } elseif ($name -eq 'plot') {
                    $row[$x] = 'b'
                    if ($y -in 10,85 -or $x -in 10,124) { $row[$x] = 'D' }
                    elseif ($y -eq 11 -or $x -eq 11) { $row[$x] = 'B' }
                    elseif ($y -eq 84) { $row[$x] = 'j' }
                    elseif ($y -in 35,59) { $row[$x] = 'y' }
                }
            }
        }
        # 낡은 나무 틀은 두 칸 안에서만 칠해 거름과 작물 영역을 비운다.
        if ($name -eq 'plot') {
            if ($y -eq 11 -or $y -eq 84) {
                foreach ($x in 12,13,14,120,121,122) { $row[$x] = 's' }
                foreach ($x in 11,123) { $row[$x] = 'H' }
                foreach ($x in 15,44,89,119) { $row[$x] = 'D' }
                foreach ($x in 16,17,18,19,45,46,90,91,92) { $row[$x] = 'W' }
            }
            if ($y -in 12,13,34,36,58,60,82,83) {
                $row[11] = $row[123] = 's'
            }
            if ($y -in 35,59) {
                $row[11] = $row[123] = 'H'
            }
        }
        -join $row
    }
    Write-WorldSprite "Farm/$name" 270 192 ($rows -join "`n")
}

Write-WorldSprite Restaurant/board 122 80 @'
.....................XXXXXXXXXXXXXXXXXXX.....................
.................XXXXaaaaaaaaaaaaaaaaaaaXXXXX................
.............XXXXaaaaaaaaaaaaaaaaaaaaaaaaaaaAXXXX............
..........XXXaaaeeaaaaaAAAAAAAAAAAAAAAaaaaaaAWaaaXX..........
.........XWaaeewaaAAAAAaaaaaaaaaaaaaaaAAAAAaaWAaaaWXX........
......XXXaaee.aAAAaaaaaaaaaaaaaaaaaaaaaaaaaAAAWWaaaaaXX......
.....XWaaae.eAAaaaaaaaaaAAAAAAAAAAAAAaaaaaaaaaAAWaaaaaWXX....
...XXaaaee.AaaaaaaaAAAAAaaaaaaaaaaaaaAAAAAaaaaaaaAAaaaaaWX...
..XWaaaeaAaaaaaaaAAaaaaaaaaaaaaaaaaaaaaaaaAAaaaaaaaAaaaaaWX..
..XWaaaaAaaaaaaAAaaaaaaaaAAAAAAAAAAAaaaaaaaaAAaaaaaaAaaaaWJX.
.XWaaaaAaaaaaaAaaaaaaaAAAaaaaaaaaaaaAAAaaaaaaaAaaaaaaaaaaaWJX
XWaaaaaaaaaaaAaaaaaaaAaaaaaAAAAAAAaaaaaAaaaaaaaaaaaaaaaaaaaWX
.XWaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaWJX
XHaaaaAaaaaaAaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaWX
XHaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaWX
XHaaaaaaaaaaaAaaaaaaaAaaaaaAAAAAAAaaaaaAaaaaaaaaaaaaaaaaaaaWX
XWHaaaaAaaaaaaAaaaaaaaAAAaaaaaaaaaaaAAAaaaaaaaAaaaaaaaaaaaaWX
XJWHHaaaAaHaaaaAAaaaaaaaaAAAAAAAAAXXaaaaaaaaAAaaaaaaAaaaaaWJX
XbJWaHHaaAaHHaaaXXXXXXXXXXXXXXXXXXXDXXXXXXXXXXaaaaaAaaaaaWJDX
XbjDJWaHHaAAaHaaXwwwwwwwwwwwwwwwwwXgXbbBbbbbbjXaaAAaaaaWJDjDX
XbjDbJWaaHHaAAAHHXLLLLLLLLLLLLLLLLXGXjGjjjjGjjXAAaaaaaWJJDjDX
XbjDbjjJWaaHHHaAAAXlLLLLLLLLLLLLLLXgXJJJJJJJJJXaaaaaWJjJJDjDX
XbjDbjjDbJWaaaHHHaAXXwwwwwwwwwwwwwXXXXXXXXXXXXaaaaWJJDjJJDjDX
XbjDbjjDbjjjJWaaaHHHHXXXXXXXXXXXXXXAAAaaaaaaaaaWJDjJJDjJJDjDX
XbjDbjjDbjjjDbjjJWaaaaaaaaaaaaaaaaaaaaaaaaaWJjJJJDjJJDjJJDjDX
XbjDBjjDbjjjDbjjDbjjJWaaaaaaaaaaaaaaaaaWJjjjDjJJJDjJJDjJJDjDX
XbJDBjJDbbjJDbjJDbjjjJDbjJDbjjjjJDbjjjJDbjjJDjJJJDjJJDjJJDJDX
.XJDbjJDbbjJDbjJDbjjjJDbjJDbjjjjJDbjjjJDbjjJDjJJJDjJJDjJJDJDX
.XJDbjJDbjbJDbjJDbbjjJDbjJbbjjBjJDbjjJJDbjjJDjJJJDjJJDjJJDJDX
.XJDbjJDDjjJDbjJDbbjjJDbjJDbjjbjJDbjjJJDbbjJDjJJJDjJJDjJJDJDX
.XJDbjJDDjjJDbjJDbjjJJDbjJDbjjbjJDbjjjJDbbjJDjJJJDjJJDjJJDJX.
..XDbjJDbDjJDbjJDbjJjJDbjJDbjjjjJDbjjjDDbjjJDjJJJDjJJDjJJDXX.
...XbjJDbjjJDbjJDbjJjJDbjJDJjjjjJDbjjjJDJjjJDjJJJDjJJDjJJX...
...XXjJDjjjJDjjJDjDjjJDjjJDJjjjjJDjjjjJJjjjJDJJJJDJJJDJJX....
.....XXDjjjJDjjJDjjjjJDjjJDDjjjjDDjjjjJDjjjJDJJJJDJJJDJX.....
.......XjJJJDjJJDjJJJJDjJJDjJJJJJDjJJJJDjJJJDJJJJDJJJDX......
........XJJJJJJXDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDXJJJJJJX.......
........XbbjjjjXXXDDDDDDDDDDDDDDDDDDDDDDDDDXXXXbbjjjjX.......
........XjJJJJDX..XXXXXXXXXXXXXXXXXXXXXXXXX...XjJJJJDX.......
.........XXXXXX...............................XXXXXXX........
'@

Write-WorldSprite Restaurant/table 80 66 @'
............XXXXXXXXXXXXXXXXX...........
........XXXXHHHHHHHHHHHHHHHHHXXX........
......XXffeeHHZFZZZZZZZZFZHHHHHHXX......
....XXfewwHHHHZFZZZZZZZZFZHHHHHHHHXXX...
..XXHewwHHHHHHZFZZZZZZZZFZWWHHHHHHHHWX..
..XWeeHHHHHHHHZFZZZZZZZZFZHHHHHHHHHHWjX.
..XWHHHHHHHHHHZFZZZZZZZZFZHHHHHHHHHHWjX.
.XWHHWWWWWWHHHZFZZZZZZZZFZWWWWWWWWHHHWX.
XWHHHHHHHHWWWWZFZZZZZZZZFZHHHHHHHHHHHHWX
XWHHHHHHHHHHHHZFZZZZZZZZFZHHHHHHHHHHHHWX
XWHHHHHHHHHHHHZFZZZZZZZZFZHHHHHHHHHHHHWX
XWHHHHHHHHHHHHZFZZZZZZZZFZHHHHHHHHHHHHWX
XWWWWWWWWWWWWWZFZZZZZZZZFZWWWWWWWWWWWWWX
XWHXXXHHHHHHHHZFZZZZZZZZFZHHHHHHHHXXXHWX
XWXeeaXHHHHHHHZFZZZZZZZZFZHHHHHHHXaeeXWX
XWX9F8XHHHHHHHZFZZZZZZZZFZHHHHHHHX8F9XWX
XWXwiLXHHHHHHWZFZZZZZZZZFZWWWWHHHXLiwXWX
XWHXnXHHHHHHHHZFZZZZZZZZFZHHHHHHHHXnXHWX
XjzXXXzzzzHHHHZFZZZZZZZZFZHHHHzzzzXXXzjX
XbzppppppzHHHHZFFZZZZZZFFZHHHHzppppppzDX
XbzDDDDDDzHHHHZFFaaaaaaFFZHHHHzDDDDDDzDX
.XjjDbjjjWHHHHZFFFFFFFFFFZHHHHWjDbjjDDDX
..XjDbjjDbjjjWzzzzzzzzzzzzWjDbjjDbjjDDX.
..XXXbjjDbjjDbjjDbjjDbjjDbjjDbjjDbjjXX..
.....XXjDjjjDjjjDjjjDjjjDjjjDjjjDXXX....
.......XXXXXXDDDDDDDDDDDDDDXXXXXX.......
.............XjjjDzzzzDjjjX.............
.............XjbjDZggZDjJjX.............
.............XjbjDgffgDjJjX.............
.............XjbjDZGGZDjJjX.............
.............XjbjDZZZZDjJjX.............
.............XXjjDDDDDDjjjX.............
...............XXXXXXXXXXX..............
'@

Write-WorldSprite Restaurant/tank 174 142 @'
......XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX.....
....XXWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWBX....
...XBBBBWWWWWWWWWBBBBBBBBBBBjjjjjjjjjjjjBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBX...
...XBBBBBBBBBBBBBBBbbbbbbbbbBBBBBBBBBBBBbbbbbbbbbbbbbbbbBBBBbbbbbbbbbbbbbbbbbbBBBBBBX..
..XBBBBBbbbbbbbbbbbBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBbbbBBBBBBBBBBBBBBBBBBBBBBBBX..
XXDgggggDHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHDgggggDXX
XbDffGGgDbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbDffGGgDbX
XjDggXXXDjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjDgguggDjX
XjDgfXnXDjjjjjjjjbbbbbbjjjjjjjjjjjjjjjjjjjjjjJjjjjjjjjjjjjjjjjjbbbbbbjjjjjjjjjDgfGggDjX
XjDgguXgDjjjjjjjjjjjjjjbbbbbbbjjjjjjjJJJJJJJJjJJJJjjjjjbbbbbbbbjjjjjjjjjjjjjjjDgguggDjX
XjDuuuXuDjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjDuuuuuDjX
XDDDDXgXDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDX
XDjjXnlnXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXjjjDX
XDjXgggggXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXjjjDX
.XjXXXXXXX33333333333333333333333333333333333333333333333333333333333333333333333XjjjX.
.XjXGfffGX66666666666666666666666666666666666666666666666666666666666666666666666XBjjX.
.XjXfwfffX55555577777777775555555555555555577777755555555555555555557777777555555XBjjX.
.XjXfwfffX66666666666666677777776666666666666666666666666666666667776666666666666XBjjX.
.XjXfwwffX55555555555555555555555555555555555555555555555555555555555555555555555XBjjX.
.XjXfffffX44444444777744444444444455544444444444444444555554444444444444477744443XBjjX.
.XjXGfffGX44444446444444444444444444444444444444444444444444444444444444644444443XBjjX.
.XjXgggggX44444464444444444444444444444444444444444444444444444444464446444444443XBjjX.
.XjXXXXXXX44444644444444444444444444444444444444444444444444444444546464444444443XBjjX.
.XjBjXgX4444444444444444444444444444444444444444444444444444444444454444444444443XBjjX.
.XjBjXX44444444444444444644444444444444444444444444444444444444444444444446444443XBjjX.
.XjBjX544444444444444444544444444444444444444444444444444444444444446444444444443XBjjX.
.XbBjX544444444444444444444444444444444444444444444444444444444444444444444444443bBjjX.
.XbBjX544444444544444444444444444444444444444444444444444444445444444444444444443bBjjX.
.XbBjX544444446464444444444444444444444444444444444444444444464444444444444444443bBjjX.
.XbBjX544444444544444444444444444444444444444444444444444444444444444444444444443bBjjX.
.XbBjX544444444444444444444444444444444444444444444444444444444444444444444444443bBjjX.
.XbBjX544444464444444444444644444444444444444444444444444444444444444444444444443bBjjX.
.XbBjX544444444444444444444444444444444444444444444444444444444444444444444444443bBjjX.
.XjBjX544444448444444444444445444444444444444444444444444444444444444444444444443jBjjX.
.XbbjX544444489444444444444444444444444444444444444444444444444444444444484444443bbjjX.
.XbbjX544844489444444444444444444444444444444444444444444444444444444444484448443bbjjX.
.XbbjX544984489444F4444444444444444444444444444444444444444444444444F444384489443bbjjX.
.XbBjX54409838933FZ3444444444444444444444444444444444444444444444483ZF3338389Z443bBjjX.
.XbBjX5443093893FZ338333333334444444444444444443333333333333333333893ZF33889Z3343bBjjX.
.XbBjX538330989FZ33893333333333333333333333333333333333333333333339893ZF389033833bBjjX.
.XbBjX539033099Z33893333333333333333333333333333333333333333333333398938890330933bBjjX.
.XbBjX533900309338933333333333333333333333333333333333333333333333339989903009333bBjjX.
.XbBjX5333Z9009Z893333333333333333333333333333333333333333333333333339999009Z3333bBjjX.
.XbBjX533AAA3Z90933ASA3333333AAAS33333aaa33333333333333AaAA3333333SA33909ZAAAA333bBjjX.
.XbBjX4SAaASSSZ9AAASssSSSAAAASSSSaaaaaAAAAAAASSSSSSSSAAAASSsAAAAAssSAAA9ZSSSAaAS4bBjjX.
.XjjjX4AAASsssSSAASsssAASSSAAASSSAAAAAAAAAAAAAAAASSSSAAAAAAAAAAASsssSAASSsssSAAA4XjjjDX
XDDgggggDsssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssDgggggDDX
XDDffGGgDXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXDffGGgDDX
XDDgguggDHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHDgguggDDX
XDDgfGggDbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbDgfGggDDX
XDDgguggDbbbbbbbbjjjjjjjjjjjjjjbbbbbbbbbbbbbjjjjjjjjjjjjjjjjjjjbbbbbbbbbbbbbbbDgguggDDX
XDDuuuuuDbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbDuuuuuDDX
XDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDX
XjjjjDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDjDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDjjjjX
XjjjjDBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBDjDBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBDjjjjX
XjjjjDBJJJJJJJJJJJJJJJJJJJJJJJJJJJJJXXXJJBDjDBJJXXXJJJJJJJJJJJJJJJJJJJJJJJJJJJJJBDjjjjX
XjjjjDBJjbbbbbbbbbbbbbjjjjjjjjjjjjjXgguXJBDjDBJXgguXbbbbbbbbbjjjjjjjjjjjjjjjjjjJBDjjjjX
XjjjjDBJjjjjjjjjjjjjjjjjjjjjjjjjjjjXffGXJBDjDBJXffGXjjjjjjjjjjjjjjjjjjjjjjjjjjjJBDjjjjX
XjjjjDBJjjjjjjJJJJJJJJJJJJJJjjjjjjjXgguXJBDjDBJXgguXjJJJJJJJJJJJJJJjjjjjjjjjjjjJBDjjjjX
XjjjjDBJjjjjjjjjjjjjjjjjjjJJJJJJJJJXuuDXJBDjDBJXuuDXjjjjjjjjjjjjjJJJJJJJJJJJjjjJBDjjjjX
XjjjjDBJjjjjjjjjjjjjjjjjjjjjjjjjjjjjXXXjJBDjDBJjXXXjjjjjjjjjjjjjjjjjjjjjjjjjjjjJBDjjjjX
XjjjjDBJjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjJBDjDBJjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjjJBDjjjjX
XjjjjDBJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJBDjDBJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJBDjjjjX
XjjjjDbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbDjDbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbDjjjjX
XjjjjDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDjDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDjjjjX
XbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbX
XDuuuuDJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJJDuuuuDX
.XGGggDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDGGggDX
.XJJJJDXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXDJJJJX.
.XjjjjX.........................................................................XjjjjX.
..XXXXX.........................................................................XXXXX..
'@
