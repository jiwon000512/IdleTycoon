# 제분소 설비. 원본은 제 크기로 얹고 고리·격자·봉은 월드 한 칸(2px) 단위로 조립한다.
# 한 구역 268×240칸, 중앙 x=134, 좌우 손잡이 x=58/210, 상하 작업점 y=68/172.
# 입구를 뺀 모든 구역에서 x=94..173은 비운다. 굴 바닥과 그림자는 월드에서 그린다.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$outDir = Split-Path $PSScriptRoot
$sprites = Split-Path $outDir
$world = Join-Path (Split-Path (Split-Path $sprites)) 'Sprites/World'
$ink = @{
    edge='342020'; dark='603124'; brown='874629'; bark='A85E35'; wood='C67B40'; sand='F0AB63'
    white='FFF5CF'; brass='E8A12C'; glint='FFDB79'; steel='756066'; iron='51424D'; rim='BDA59A'
    aqua='64B9B2'; blue='306D78'; deep='244B54'; foam='C0F1DF'; red='C65542'
    flour='FFF1CD'; husk='D69B52'; grain='F4CC86'; rope='D6934E'; stone='92705F'
}
foreach ($key in @($ink.Keys)) {
    $ink[$key] = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#' + $ink[$key]))
}
$images = @{}
function Get-Art([string]$name) {
    if (!$images.ContainsKey($name)) {
        $base = if ($name.StartsWith('@')) { $world } else { $sprites }
        $images[$name] = [Drawing.Bitmap]::new((Join-Path $base ($name.TrimStart('@') + '.png')))
    }
    return $images[$name]
}
function New-Layer([int]$w=268, [int]$h=240) {
    $script:canvas = [Drawing.Bitmap]::new(($w*2),($h*2))
    $script:draw = [Drawing.Graphics]::FromImage($canvas)
    $draw.SmoothingMode = 'None'
    $draw.InterpolationMode = 'NearestNeighbor'
    $draw.PixelOffsetMode = 'Half'
}
function Save-Layer([string]$name) {
    $draw.Dispose()
    $bytes = [IO.MemoryStream]::new()
    $canvas.Save($bytes,[Drawing.Imaging.ImageFormat]::Png)
    $file = Join-Path $outDir "$name.png"
    if (!(Test-Path -LiteralPath $file) -or
        [Convert]::ToBase64String([IO.File]::ReadAllBytes($file)) -cne [Convert]::ToBase64String($bytes.ToArray())) {
        [IO.File]::WriteAllBytes($file,$bytes.ToArray())
    }
    $bytes.Dispose()
    $canvas.Dispose()
}
# x는 가운데, y는 발밑이다. 그림마다 여백까지 원본과 같다.
function Add-Prop([string]$name,[int]$x,[int]$y) {
    $img = Get-Art $name
    $draw.DrawImageUnscaled($img,[int](2*$x-$img.Width/2),[int](2*$y-$img.Height))
}
function Add-Bar([int]$x,[int]$y,[int]$w,[int]$h,[string]$color) {
    $draw.FillRectangle($ink[$color],($x*2),($y*2),($w*2),($h*2))
}
function Add-Frame($x,$y,$w,$h,$color='wood') {
    Add-Bar $x $y $w $h edge
    Add-Bar ($x+1) ($y+1) ($w-2) ($h-2) $color
    Add-Bar ($x+1) ($y+1) ($w-2) 1 sand
    Add-Bar ($x+1) ($y+$h-2) ($w-2) 1 dark
}
function Add-Rivet($x,$y) {
    Add-Bar ($x-2) ($y-1) 5 3 edge
    Add-Bar ($x-1) ($y-2) 3 5 edge
    Add-Bar ($x-1) ($y-1) 3 3 brass
    Add-Bar ($x-1) ($y-1) 2 1 white
}
function Add-Ring($x,$y,$radius,$thickness,$color) {
    for ($j=-$radius; $j -lt $radius; $j++) {
        $outer = [int][Math]::Round([Math]::Sqrt($radius*$radius-($j+0.5)*($j+0.5)))
        $hole = ($radius-$thickness)*($radius-$thickness)-($j+0.5)*($j+0.5)
        $inner = if ($hole -gt 0) { [int][Math]::Round([Math]::Sqrt($hole)) } else { 0 }
        Add-Bar ($x-$outer) ($y+$j) ($outer-$inner) 1 $color
        Add-Bar ($x+$inner) ($y+$j) ($outer-$inner) 1 $color
    }
}
function Add-Hub($x,$y) {
    Add-Ring $x $y 7 7 edge
    Add-Ring $x $y 6 6 dark
    Add-Ring $x $y 5 4 brass
    Add-Ring $x ($y-1) 4 2 glint
    Add-Rivet $x $y
}
function Add-Pin($x,$y) {
    Add-Bar ($x-2) ($y-6) 5 15 edge
    Add-Bar ($x-1) ($y-4) 3 12 steel
    Add-Bar ($x-1) ($y-4) 1 10 rim
    Add-Frame ($x-5) ($y-8) 11 6 brass
    Add-Bar ($x-2) ($y-6) 5 1 white
}
function Add-Rail($x,$y,$length) {
    Add-Bar $x $y 4 $length dark
    Add-Bar ($x+1) $y 2 $length rope
    for ($i=$y; $i -lt $y+$length-1; $i+=4) {
        Add-Bar ($x+1) $i 1 1 sand
        Add-Bar ($x+2) ($i+1) 1 1 brown
    }
}
# 수면의 원본은 40 PPU라 한 텍셀이 한 칸이다. 강둑 가장자리는 흙바닥을 남긴다.
function Add-Water($x,$y,$w,$h) {
    $tile = Get-Art '@Plaza/water_tile_0'
    Add-Bar $x $y $w $h dark
    Add-Bar ($x+1) $y ($w-2) $h deep
    $draw.SetClip([Drawing.Rectangle]::new((2*$x+4),(2*$y),(2*$w-8),(2*$h)))
    for ($j=$y; $j -lt $y+$h; $j+=$tile.Height) {
        for ($i=$x; $i -lt $x+$w; $i+=$tile.Width) {
            $draw.DrawImage($tile,[Drawing.Rectangle]::new((2*$i),(2*$j),(2*$tile.Width),(2*$tile.Height)))
        }
    }
    $draw.ResetClip()
    Add-Bar ($x+2) $y 1 $h aqua
    Add-Bar ($x+$w-3) $y 1 $h blue
    if ($w -gt 25) {
        # 양쪽 긴 수로에 닿는 부분만 열고 터진 둑은 가로 들보로 받친다.
        $left = if ($x -lt 25) { 22 } else { $x }
        $right = if ($x -lt 25) { $x+$w } else { 246 }
        Add-Frame $left ($y-3) ($right-$left) 5 brown
        Add-Bar ($left+2) ($y+2) ($right-$left-4) 1 foam
        Add-Frame $left ($y+$h-1) ($right-$left) 4 bark
        foreach ($post in $left,($right-2)) {
            Add-Rivet $post ($y-1)
            Add-Rivet $post ($y+$h)
        }
    }
}
function Add-Shaft($x,$y) {
    Add-Frame ($x-23) ($y-4) 46 9 steel
    foreach ($dx in -18,12) {
        Add-Frame ($x+$dx) ($y-6) 7 13 brass
    }
    Add-Hub $x $y
}
function Add-Track($x,$y,$h) {
    foreach ($offset in -12,12) {
        Add-Bar ($x+$offset) $y 2 $h stone
        Add-Bar ($x+$offset+2) $y 1 $h sand
        for ($i=$y+4; $i -lt $y+$h-3; $i+=10) {
            Add-Bar ($x+$offset) $i 3 2 stone
        }
    }
}
try {
    # 출구의 계단 아래 끝이 Gate. 문 위의 분수 그림으로 광장 방향을 알린다.
    New-Layer 88 68
    Add-Prop '@Plaza/stairs' 44 68
    Add-Prop 'Waymarks/plaza' 44 26
    Add-Prop 'Riverside/wash' 16 68
    Save-Layer 'exit'

    # 물가 작업뜰. 쌓아 둔 판자 아래에 떼어 낸 경첩 한 쌍.
    New-Layer
    Add-Water 0 50 25 190
    Add-Prop '@Plaza/moss_stone' 23 58
    Add-Prop '@Farm/farm_prop_tools' 77 54
    Add-Prop '@Farm/farm_prop_bench' 57 68
    Add-Prop 'Riverside/rush' 18 79
    Add-Prop 'Riverside/lily' 12 116
    Add-Prop '@Fishing/bank_pebbles' 30 151
    Add-Prop 'Stories/bank_bucket' 58 182
    Add-Prop 'Riverside/duckweed' 13 192
    Add-Prop 'Riverside/iris' 25 227
    Add-Prop 'Stories/orchard_wall' 234 50
    Add-Prop 'Decor/lamp_lantern' 247 63
    foreach ($x in 189,226) { Add-Frame $x 24 6 43 brown }
    foreach ($y in 43,55,67) { Add-Prop 'Stories/plank' 210 $y }
    foreach ($x in 192,228) { Add-Rivet $x 34; Add-Rivet $x 58 }
    Add-Prop 'Stories/stool' 210 182
    foreach ($x in 199,214) {
        Add-Frame $x 163 8 13 brass
        Add-Bar ($x-1) 168 10 3 dark
        Add-Bar $x 168 8 1 glint
        Add-Bar ($x+3) 165 2 2 dark
        Add-Bar ($x+3) 172 2 2 dark
    }
    Add-Prop '@Fishing/bank_driftwood' 242 213
    Add-Prop '@Fishing/bank_pebbles' 251 224
    Save-Layer 'yard'

    # 2개 수로를 잇는 수문과 수위 눈금. 빗장과 물이 빠진 뒤의 징검은 따로 얹는다.
    New-Layer
    Add-Water 0 0 25 240
    Add-Water 243 54 25 186
    Add-Water 0 31 81 39
    Add-Water 183 42 85 28
    Add-Water 179 150 89 42
    Add-Prop 'Stories/orchard_wall' 57 37
    Add-Prop '@Plaza/spring_fall_0' 58 62
    foreach ($x in 36,80) {
        Add-Frame ($x-3) 15 7 52 brown
        Add-Prop '@Fishing/stake' $x 72
    }
    Add-Frame 30 14 57 9
    Add-Rivet 36 18
    Add-Rivet 80 18
    Add-Rail 56 22 21
    Add-Prop 'Landings/ripple' 58 68
    Add-Prop 'Riverside/root' 22 106
    Add-Prop '@Fishing/water_rock' 10 190
    Add-Prop 'Stories/plank' 58 180
    Add-Pin 58 170
    Add-Prop '@Fishing/bank_rock' 235 55
    Add-Prop 'Riverside/rush' 246 59
    Add-Frame 205 18 11 47 brown
    Add-Bar 207 20 7 39 white
    for ($i=0;$i -lt 9;$i++) {
        $mark = if ($i -lt 3) { 'red' } else { 'blue' }
        Add-Bar 207 (22+4*$i) (3+2*($i%2)) 2 $mark
    }
    Add-Prop 'Landings/ripple' 210 65
    Add-Prop 'Riverside/duckweed' 256 116
    Add-Prop '@Fishing/water_rock' 246 193
    Add-Prop 'Landings/ripple' 210 174
    Add-Prop '@Fishing/bank_pebbles' 230 213
    Save-Layer 'intake'
    New-Layer 58 21
    Add-Prop '@Plaza/stepping_stones' 29 21
    Save-Layer 'stones'

    # 축 받침과 물레. 오른쪽 수로를 물레 뒤로 접고 아래로 갈수록 바위 틈으로 물이 빠진다.
    New-Layer
    Add-Water 0 0 25 170
    Add-Water 243 0 25 153
    Add-Water 0 45 83 24
    Add-Water 180 36 88 42
    Add-Prop '@Fishing/bank_rock' 24 42
    Add-Prop '@Fishing/bank_rock' 13 176
    Add-Prop 'Interiors/oak_moss' 31 193
    foreach ($x in 37,78) {
        Add-Prop '@Fishing/stake' $x 67
        Add-Frame ($x-4) 35 9 20 brown
        Add-Frame ($x-6) 32 13 7 steel
    }
    Add-Prop '@Plaza/spring_fall_0' 210 63
    Add-Prop 'Stories/orchard_wall' 210 76
    Add-Prop 'Landings/ripple' 223 78
    Add-Prop 'Riverside/duckweed' 256 91
    Add-Prop '@Fishing/water_rock' 255 157
    Add-Prop 'Riverside/root' 240 158
    Add-Prop '@Fishing/bank_pebbles' 247 169
    Add-Prop 'Stories/plank' 58 180
    Add-Frame 43 165 5 14 steel
    Add-Frame 68 165 5 14 steel
    Add-Prop 'Stories/stool' 210 181
    Add-Hub 208 167
    Add-Pin 219 168
    foreach ($x in 16,248) { Add-Rail $x 212 28; Add-Prop '@Fishing/stake' ($x+2) 224 }
    Save-Layer 'wheelroom'
    New-Layer 48 16
    Add-Shaft 24 8
    Save-Layer 'shaft'

    # 물레의 회전축은 64칸 정중앙. 수리 전에는 오른쪽 위의 날개가 빠져 있다.
    foreach ($whole in $false,$true) {
        New-Layer 64 64
        foreach ($band in 0,1) {
            for ($i=0;$i -lt 8;$i++) {
                if (!$whole -and $i -eq 7) {continue}
                $t = $i*[Math]::PI/4
                $c = [Math]::Cos($t)
                $s = [Math]::Sin($t)
                $half = if ($band) {2} else {3}
                $paint = if (!$band) {'edge'} elseif ($i%2) {'bark'} else {'wood'}
                for ($d=0;$d -le 28;$d++) {
                    $px = [int](32+$c*$d)
                    $py = [int](32+$s*$d)
                    Add-Bar ($px-$half) ($py-$half) ($half*2) ($half*2) $paint
                }
            }
        }
        Add-Ring 32 32 26 7 edge
        Add-Ring 32 32 25 5 brown
        Add-Ring 32 32 24 3 wood
        Add-Ring 32 32 24 1 sand
        for ($i=0;$i -lt 8;$i++) {
            if (!$whole -and $i -eq 7) {continue}
            $t = $i*[Math]::PI/4
            $c = [Math]::Cos($t)
            $s = [Math]::Sin($t)
            for ($u=-6;$u -le 6;$u++) {
                for ($v=0;$v -le 4;$v++) {
                    $px = [int](31.5+(26+$v)*$c-$u*$s)
                    $py = [int](31.5+(26+$v)*$s+$u*$c)
                    $paint = if ($v -eq 4 -or [Math]::Abs($u) -eq 6) {'edge'} elseif ($v -eq 3) {'sand'} else {'bark'}
                    Add-Bar ($px-1) ($py-1) 2 2 $paint
                }
            }
            Add-Rivet ([int](32+22*$c)) ([int](32+22*$s))
        }
        Add-Hub 32 32
        if ($whole) { Save-Layer 'wheel' } else { Save-Layer 'wheel_off' }
    }

    # 옛 승강기. 구동 바퀴와 축, 감은 밧줄, 이동하는 짐칸.
    New-Layer
    foreach ($x in 16,248) {
        Add-Rail $x 0 208
        Add-Prop '@Fishing/stake' ($x+2) 112
        Add-Prop '@Fishing/stake' ($x+2) 218
    }
    Add-Prop 'Stories/orchard_wall' 58 66
    Add-Prop '@Plaza/mooring' 58 71
    Add-Frame 35 29 46 9 brown
    Add-Rail 56 6 40
    Add-Frame 44 5 28 8
    Add-Rivet 48 9
    Add-Rivet 67 9
    Add-Ring 58 35 19 19 edge
    Add-Ring 58 35 18 18 dark
    foreach ($radius in 17,13,9) {
        Add-Ring 58 35 $radius 3 rope
        Add-Ring 58 35 $radius 1 glint
    }
    Add-Hub 58 35
    Add-Frame 57 32 22 6 steel
    Add-Rivet 58 35
    Add-Rivet 76 35
    Add-Prop '@Shop/arch' 210 68
    foreach ($x in 188,228) { Add-Rail $x 15 50 }
    Add-Frame 182 12 56 8
    Add-Rivet 190 16
    Add-Rivet 230 16
    Add-Prop '@Plaza/shore_lamp' 255 94
    Add-Prop '@Fishing/bank_pebbles' 31 185
    Add-Bar 58 179 16 4 dark
    Add-Bar 58 180 15 2 rope
    Add-Bar 71 180 5 3 sand
    foreach ($radius in 11,7,3) {
        Add-Ring 58 172 $radius 4 dark
        Add-Ring 58 172 ($radius-1) 2 rope
    }
    Add-Prop 'Stories/stool' 210 180
    Add-Prop 'Items/wheat' 224 178
    Add-Prop '@Fishing/bank_driftwood' 245 232
    Save-Layer 'hoist'
    New-Layer 50 30
    Add-Prop '@Plaza/mooring' 25 30
    Add-Ring 25 15 10 10 edge
    Add-Ring 25 15 9 9 steel
    Add-Ring 25 14 8 8 rim
    Add-Ring 25 14 3 3 iron
    Add-Bar 21 8 5 1 white
    Save-Layer 'lift'

    # 체 다락의 칸이 보이도록 받침 위에 체를 얹고 아래 두 쟁반은 나란히 비워 둔다.
    New-Layer
    Add-Prop '@Shop/bakery_prop_wheat_barrel' 18 57
    Add-Prop 'Stories/plank' 58 64
    Add-Prop 'Stories/stool' 58 72
    Add-Frame 33 32 50 26 brown
    Add-Bar 36 35 44 20 dark
    Add-Frame 27 40 8 10
    Add-Frame 81 40 8 10
    Add-Prop 'Waymarks/farm' 235 30
    Add-Frame 182 26 6 41 brown
    Add-Frame 233 26 6 41 brown
    Add-Frame 179 22 64 8
    foreach ($x in 193,225) { Add-Rail $x 30 17 }
    Add-Prop 'Stories/farm_prop_sack' 210 70
    Add-Prop 'Items/wheat' 232 64
    Add-Prop '@Plaza/shore_lamp' 18 117
    Add-Prop '@Shop/bakery_prop_wheat_barrel' 248 139
    foreach ($x in 58,210) {
        Add-Prop 'Stories/plank' $x 181
        Add-Prop 'Stories/bowl' $x 176
    }
    Add-Prop 'Items/wheat' 228 178
    Add-Prop '@Fishing/bank_pebbles' 25 219
    Save-Layer 'loft'
    New-Layer 44 20
    Add-Bar 0 0 44 20 iron
    for ($i=0;$i -lt 44;$i+=4) { Add-Bar $i 0 1 20 rim }
    for ($i=0;$i -lt 20;$i+=4) { Add-Bar 0 $i 44 1 rim }
    Add-Bar 6 5 3 2 grain
    Add-Bar 22 12 4 2 sand
    Add-Bar 34 6 2 2 white
    Save-Layer 'mesh'
    New-Layer 268 64
    foreach ($x in 58,210) {
        $powder = if ($x -eq 58) {'flour'} else {'grain'}
        Add-Bar ($x-6) 29 12 3 $powder
        Add-Bar ($x-4) 27 8 3 $powder
        Add-Bar ($x-2) 26 4 2 $powder
        Add-Bar ($x-2) 27 3 1 white
        if ($x -eq 210) {
            foreach ($i in -5,0,3) { Add-Bar ($x+$i) 30 2 1 husk }
        }
        foreach ($i in -13,-10,10,14) { Add-Bar ($x+$i) (33+$i%3) 2 1 $powder }
    }
    for ($i=0;$i -lt 4;$i++) {
        $x=194-($i%2)*7
        $y=39+$i*7
        Add-Bar $x $y 4 2 flour
        foreach ($j in -1,1,3) { Add-Bar ($x+$j) ($y+3) 1 1 flour }
    }
    Save-Layer 'flour'

    # 시험 화덕. 화덕 원본과 불꽃의 캔버스 크기가 같아 아래 끝을 맞춰 겹친다.
    New-Layer
    Add-Prop '@Shop/oven' 58 68
    Add-Prop 'Stories/orchard_wall' 234 39
    Add-Prop 'Stories/orchard_stall' 210 68
    Add-Prop 'Interiors/bakery_awning' 210 36
    Add-Prop 'Stories/paper' 228 57
    Add-Prop '@Shop/bakery_prop_chalkboard' 18 93
    Add-Prop '@Fishing/bank_driftwood' 23 124
    Add-Prop 'Interiors/dough_board' 58 185
    Add-Prop 'Stories/stool' 210 180
    Add-Rivet 197 170
    Add-Rivet 223 170
    Add-Track 250 126 114
    Add-Prop '@Fishing/stake' 235 179
    Save-Layer 'trial'
    New-Layer 66 59
    Add-Prop '@Shop/oven_fire_0' 33 59
    Save-Layer 'fire'

    # 하역장은 마지막 구역이라 위쪽의 수레와 인계대만 사용한다. 경사로는 오른쪽 바퀴 자국 위.
    New-Layer
    Add-Track 250 40 25
    Add-Prop '@Plaza/shore_lamp' 17 70
    Add-Prop 'Interiors/cart' 58 68
    Add-Prop 'Waymarks/merchant' 199 46
    Add-Prop '@Plaza/mooring' 210 69
    Add-Prop 'Stories/paper' 210 58
    Save-Layer 'dock'
    New-Layer 48 48
    Add-Prop '@Fishing/bridge' 24 48
    Save-Layer 'ramp'
}
finally {
    foreach ($img in $images.Values) { $img.Dispose() }
    foreach ($brush in $ink.Values) { $brush.Dispose() }
}
