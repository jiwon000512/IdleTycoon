# 강 건너 장터. PowerShell 7 + System.Drawing, 이 파일 단독 실행.
# 좌표는 왼쪽 위부터 2px 한 칸. 강과 나루는 가로 270칸, 물은 160칸마다 반복된다.
# 모든 저장 위치는 Market 안이다. 원본은 읽기 전용으로 불러온다.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$dest = Split-Path $PSScriptRoot
$sprites = Split-Path $dest
$world = Join-Path (Split-Path (Split-Path $sprites)) 'Sprites/World'
$images = @{}
$brushes = @{}
$ids = @{
    Market='047ea431449345b9bfa19cb594ce193b'
    river='191b374337774ae1b47699a45682fb3e'
    dock_north='811a6df45da2428190d16864d2eb13c0'
    dock_south='c64da34138bb4c4abc8835020aab2ae5'
    market_lane='63b346e48f4b4f87a83e64c515940f43'
    boat='4dc980ca377e40bb8efd73fc82405fd9'
    boat_front='6dfcf1101b754994bd85b3fa308c5201'
    obstacle='84bfcda08b0b40e5b27bfe3585b1e2d6'
    stall_cloth='f61d3db3d96a4339968f1eea443a921f'
    stall_pottery='dece7ed6caa945e490eec3f8193edb61'
    stall_apple='f6dfb367000a4ff9a75081c71b6936b2'
}
function Add-MarketMeta($name,$path,$template) {
    $guid = $ids[$name]
    if (!$guid) { throw "미등록 이름 $name" }
    if (Test-Path -LiteralPath "$path.meta") {
        if (![IO.File]::ReadAllText("$path.meta").Contains("guid: $guid")) {throw "다른 작업 파일 $path.meta"}
        return
    }
    if (Test-Path -LiteralPath $path -PathType Leaf) {throw "메타 없는 기존 파일 $path"}
    $data = [IO.File]::ReadAllText($template) -replace '(?m)^guid: \w+', "guid: $guid"
    if ($name -like 'stall_*') { $data=$data.Replace('spritePivot: {x: 0.5, y: 0.5}','spritePivot: {x: 0.5, y: 0}') }
    $stream=[IO.File]::Open("$path.meta",[IO.FileMode]::CreateNew)
    try {
        $bytes=[Text.Encoding]::UTF8.GetBytes($data)
        $stream.Write($bytes,0,$bytes.Length)
    } finally { $stream.Dispose() }
}
function New-Sheet([int]$w,[int]$h) {
    $script:sheet=[Drawing.Bitmap]::new((2*$w),(2*$h))
    $script:g=[Drawing.Graphics]::FromImage($sheet)
    $g.InterpolationMode='NearestNeighbor'
    $g.PixelOffsetMode='Half'
    $g.SmoothingMode='None'
}
function Save-Sheet($name) {
    $path=Join-Path $dest "$name.png"
    Add-MarketMeta $name $path "$sprites/Stories/plank.png.meta"
    $g.Dispose()
    $buf=[IO.MemoryStream]::new()
    $sheet.Save($buf,[Drawing.Imaging.ImageFormat]::Png)
    $data=$buf.ToArray()
    if (!(Test-Path -LiteralPath $path) -or
        [Convert]::ToBase64String([IO.File]::ReadAllBytes($path)) -cne [Convert]::ToBase64String($data)) {
        [IO.File]::WriteAllBytes($path,$data)
    }
    Write-Output "$name $($sheet.Width)x$($sheet.Height)"
    $buf.Dispose()
    $sheet.Dispose()
}
function Get-Piece([string]$name) {
    if (!$images.ContainsKey($name)) {
        $root=if ($name.StartsWith('@')) { $world } else { $sprites }
        $images[$name]=[Drawing.Bitmap]::new((Join-Path $root ($name.TrimStart('@')+'.png')))
    }
    return $images[$name]
}
function Place-Piece($name,[int]$cx,[int]$bottom) {
    $im=Get-Piece $name
    $g.DrawImageUnscaled($im,[int]($cx*2-$im.Width/2),[int]($bottom*2-$im.Height))
}
function Place-Part($name,$x,$y,$w,$h,$u,$v) {
    $g.SetClip([Drawing.Rectangle]::new(($x*2),($y*2),($w*2),($h*2)))
    $g.DrawImageUnscaled((Get-Piece $name),[int](2*($x-$u)),[int](2*($y-$v)))
    $g.ResetClip()
}
function Add-Block([int]$x,[int]$y,[int]$w,[int]$h,$hex) {
    if (!$brushes.ContainsKey($hex)) {
        $brushes[$hex]=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#'+$hex))
    }
    $g.FillRectangle($brushes[$hex],(2*$x),(2*$y),(2*$w),(2*$h))
}
function Add-Texture($name,$height,$offset) {
    # 기존 40 PPU 지형의 텍셀 하나가 월드 2px다.
    $im=Get-Piece $name
    for ($y=-$offset; $y -lt $height; $y+=$im.Height) {
        for ($x=0;$x -lt 270;$x+=$im.Width) {
            $g.DrawImage($im,[Drawing.Rectangle]::new((2*$x),(2*$y),(2*$im.Width),(2*$im.Height)))
        }
    }
}
function Add-Banks($height,$start) {
    # 상하단이 같은 주기에서 잘리도록 강 전체의 세로 좌표로 흙과 얕은 물의 경계를 결정한다.
    for ($y=0;$y -lt $height;$y++) {
        $a=($y+$start)*[Math]::PI/80
        foreach ($side in 0,1) {
            $p=$a+2.3*$side
            $n=[int](9+3*[Math]::Sin(2*$p)+2*[Math]::Cos(5*$p)+[Math]::Sin(11*$p))
            $silt=$n+3+[int](2+2*[Math]::Cos(3*$p))
            $foam=$silt+2+[int](2+1.8*[Math]::Sin(5*$p))
            $lip=if ([Math]::Sin(4*$p) -gt 0.28) {'B8E4C7'} else {'84CFC0'}
            foreach ($strip in @(@($foam,'53A4A2'),@(($silt+1),$lip),@($silt,'327B83'),@(($n+2),'5C493D'),@($n,'AA7452'),@(($n-2),'D29E6B'),@(($n-3),'B58055'))) {
                $w=$strip[0]
                $x=if($side){270-$w}else{0}
                if ($w -gt 0) {Add-Block $x $y $w 1 $strip[1]}
            }
        }
    }
}
function Add-Deck([int]$bottom) {
    # 낚시 다리의 양쪽 끝과 가운데 마루판을 이어 부두 폭에 맞춘다.
    foreach ($x in 112,158) { Place-Piece '@Fishing/bridge' $x $bottom }
    Place-Part '@Fishing/bridge' 125 ($bottom-48) 20 48 14 0
    Add-Block 134 ($bottom-46) 1 43 '874F35'
    Add-Block 135 ($bottom-46) 1 43 'E2AB74'
}
function Add-Landing([bool]$north) {
    New-Sheet 270 80
    $off=if($north){-80}else{0}
    Add-Texture '@Plaza/water_tile_0' 80 (-$off%32)
    Add-Banks 80 $off
    # 부두 뒤쪽은 굴 흙바닥이 비쳐 연결된다.
    $g.CompositingMode='SourceCopy'
    for ($x=0;$x -lt 270;$x++) {
        $bend=2.6*[Math]::Cos($x*0.11)+1.7*[Math]::Sin($x*0.27)
        $dist=if ($north -and $x -ge 91 -and $x -lt 179) {28} else {
            [int](28+$bend+[Math]::Pow([Math]::Abs($x-135)/135,4)*26)
        }
        $y=if($north){0}else{80-$dist}
        $g.FillRectangle([Drawing.Brushes]::Transparent,(2*$x),(2*$y),2,(2*$dist))
        $shade=if($north){@('E4B87C','BC845A','9D684A','9D684A','724933','503B35','306979','4F9997','ACDFCD')}else{@('D6A774','E2BC85','5BA9A4','B5E8D2')}
        for($k=0;$k -lt $shade.Count;$k++) {
            $row=if($north){$dist+$k}else{79-$dist-$k}
            Add-Block $x $row 1 1 $shade[$k]
        }
    }
    $g.CompositingMode='SourceOver'
    if($north) {
        Place-Piece '@Plaza/moss_stone' 26 42
        Place-Piece 'Riverside/rush' 47 38
        Place-Piece '@Fishing/bank_pebbles' 68 28
        Place-Piece 'Riverside/lily' 28 66
        Place-Piece 'Riverside/root' 233 44
        Place-Piece 'Riverside/iris' 246 42
        Place-Piece 'Riverside/duckweed' 227 60
        $base=74
    } else {
        Place-Piece 'Riverside/root' 34 62
        Place-Piece 'Riverside/iris' 53 54
        Place-Piece 'Riverside/duckweed' 33 31
        Place-Piece '@Plaza/bank_bloom' 218 59
        Place-Piece '@Plaza/moss_stone' 245 56
        Place-Piece 'Riverside/lily' 238 27
        $base=54
    }
    Add-Deck $base
    if (!$north) { Add-Deck ($base+18) }
    foreach ($x in 90,180) {
        Place-Piece '@Fishing/stake' $x ($base+4)
        Place-Piece '@Plaza/shore_lamp' $x $(if($north){43}else{72})
    }
    if ($north) {Save-Sheet 'dock_north'} else {Save-Sheet 'dock_south'}
}
try {
    Add-MarketMeta 'Market' $dest "$sprites/Interiors.meta"
    New-Sheet 270 160
    Add-Texture '@Plaza/water_tile_0' 160 0
    Add-Banks 160 0
    Place-Piece '@Fishing/bank_pebbles' 10 27
    Place-Piece 'Riverside/lily' 18 57
    Place-Piece 'Riverside/duckweed' 17 75
    Place-Piece '@Fishing/bank_reeds' 12 124
    Place-Piece 'Riverside/duckweed' 249 28
    Place-Piece 'Riverside/iris' 258 67
    Place-Piece '@Fishing/bank_pebbles' 260 88
    Place-Piece '@Fishing/water_lily' 253 130
    Save-Sheet 'river'
    Add-Landing $true
    Add-Landing $false
    # 장터 흙길
    New-Sheet 270 320
    Add-Texture 'Interiors/oak_clay' 320 0
    $g.CompositingMode='SourceCopy'
    for($y=0;$y -lt 320;$y++){
        # 나루 앞 좁은 입구에서 양쪽 천막 앞까지 넓어지는 흙길.
        $spread=[Math]::Min(1.0,$y/105.0)
        $neck=[Math]::Max(0,18-$y)*1.05
        $fade=[Math]::Max(0,$y-294)*3.8
        foreach($side in 0,1){
            $p=$y/15.0+2.72*$side
            $margin=[int](70-54*$spread+$neck+$fade+5*[Math]::Sin($p)+2*[Math]::Cos($p*3)+[Math]::Sin($p*11))
            $x=if($side){270-$margin}else{0}
            $g.FillRectangle([Drawing.Brushes]::Transparent,(2*$x),(2*$y),(2*$margin),2)
            $edge=if($side){269-$margin}else{$margin}
            if (($y%9) -lt 6) {Add-Block $edge $y 2 1 'C59570'}
        }
    }
    $g.CompositingMode='SourceOver'
    foreach($xy in @(@(73,35),@(184,57),@(28,147),@(222,196),@(64,240),@(218,267),@(92,300))) {
        Place-Piece '@Fishing/bank_pebbles' $xy[0] $xy[1]
    }
    Place-Piece '@Plaza/bank_bloom' 45 53
    Place-Piece 'Interiors/oak_moss' 235 56
    Place-Piece 'Decor/lamp_lantern' 23 100
    Place-Piece 'Decor/lamp_lantern' 247 100
    Place-Piece 'Riverside/iris' 16 108
    Place-Piece '@Plaza/bank_bloom' 251 111
    Place-Piece 'Stories/orchard_wall' 30 210
    Place-Piece 'Stories/orchard_wall' 240 210
    Place-Piece '@Plaza/bank_bloom' 27 201
    Place-Piece '@Plaza/shore_lamp' 251 202
    Place-Piece '@Plaza/moss_stone' 237 286
    Place-Piece 'Riverside/iris' 216 284
    Place-Piece 'Decor/bench_log' 45 282
    Place-Piece '@Plaza/bank_bloom' 23 292
    # 양쪽 천막 위 구석에 짧은 깃발만 건다. 손님이 서는 중앙과 길에는 물건을 놓지 않는다.
    $flags=@('C45049','F6C367','399489','7283B0')
    foreach($side in 0,1){
        for($i=0;$i -lt 56;$i++){
            $x=if ($side){269-$i}else{$i}
            $y=13+[int](8*[Math]::Sin($i*[Math]::PI/56))
            Add-Block $x $y 1 1 '57352C'
            $s=$i%14
            if ($s -gt 1 -and $s -lt 12) {
                $depth=[int](11-[Math]::Abs($s-6.5)*1.7)
                Add-Block $x ($y+1) 1 $depth '633632'
                Add-Block $x ($y+1) 1 ($depth-1) $flags[([Math]::Floor($i/14)+$side)%4]
                Add-Block $x ($y+1) 1 1 'FFE7AC'
            }
        }
    }
    Save-Sheet 'market_lane'

    # 갑판 중심이 주인공 발끝. 중간 가로널부터 앞쪽만 한 번 더 위에 놓는다.
    New-Sheet 64 32
    Place-Piece '@Plaza/trader_boat' 32 32
    Save-Sheet 'boat'
    New-Sheet 64 32
    Place-Part '@Plaza/trader_boat' 0 12 64 20 0 12
    Save-Sheet 'boat_front'

    New-Sheet 40 24
    Place-Piece 'Landings/ripple' 12 22
    Place-Piece '@Fishing/water_rock' 20 21
    Place-Piece '@Fishing/bank_pebbles' 30 22
    Place-Piece 'Riverside/duckweed' 14 10
    Save-Sheet 'obstacle'

    # 노점 3종. 바닥·기둥은 같은 행상대 원본의 좌우 부품이다. 모양이 다른 지붕과 상품을 얹는다.
    foreach ($kind in 'cloth','pottery','apple') {
        New-Sheet 80 60
        Place-Part '@Plaza/trader_stall' 0 19 13 18 0 19
        Place-Part '@Plaza/trader_stall' 67 19 13 18 83 19
        foreach ($p in 7,69) {
            Add-Block $p 7 4 14 '342020'
            Add-Block ($p+1) 7 2 13 'AD6B49'
        }
        Place-Part '@Plaza/trader_stall' 0 36 40 24 0 36
        Place-Part '@Plaza/trader_stall' 40 36 40 24 56 36
        Place-Part '@Plaza/trader_stall' 29 36 22 24 37 36
        Add-Block 29 36 22 1 '342020'
        if($kind -eq 'cloth') {
            # 세로 줄무늬가 보이는 비단 세 필과 접어 둔 천.
            Place-Part '@Plaza/trader_stall' 0 0 41 20 0 0
            Place-Part '@Plaza/trader_stall' 41 0 39 20 57 0
            Place-Part '@Plaza/trader_stall' 35 0 11 20 23 0
            $hues=@(@('943A42','CE5760','FFAEA0'),@('423B74','7167A3','C6BAED'),@('B3672D','E99D40','FFE396'))
            for($i=0;$i -lt 3;$i++){
                $x=11+8*$i
                $y=19+($i%2)*3
                $c=$hues[$i]
                Add-Block $x ($y+1) 9 (20-($y-19)) '342020'
                Add-Block ($x+1) $y 7 5 '342020'
                Add-Block ($x+1) ($y+2) 7 (18-($y-19)) $c[0]
                Add-Block ($x+1) ($y+3) 5 (16-($y-19)) $c[1]
                Add-Block ($x+2) ($y+5) 1 (13-($y-19)) $c[2]
                Add-Block ($x+2) ($y+1) 5 3 $c[2]
                Add-Block ($x+3) ($y+2) 3 1 $c[0]
                Add-Block ($x+1) 33 7 2 'FFE4A3'
            }
            for($i=0;$i -lt 3;$i++) {
                $x=42+2*$i
                $y=34-5*$i
                $c=$hues[2-$i]
                Add-Block $x $y 23 6 '342020'
                Add-Block ($x+1) ($y+1) 21 4 $c[1]
                Add-Block ($x+2) ($y+1) 19 1 $c[2]
                Add-Block ($x+3) ($y+3) 19 1 $c[0]
                Add-Block ($x+8) ($y+1) 3 4 'FFF1C7'
            }
            Add-Block 31 36 18 20 '513C74'
            Add-Block 32 36 16 19 '7563A4'
            foreach ($x in 33,38,43) {
                Add-Block $x 36 2 18 'C9ADDA'
                Add-Block $x 54 2 3 'FFF1C7'
            }
        } elseif ($kind -eq 'pottery') {
            # 물고기 문양 대신 무늬가 없는 쪽을 이은 남색 휘장.
            Place-Part 'Interiors/restaurant_noren' 5 0 23 22 0 0
            Place-Part 'Interiors/restaurant_noren' 28 0 24 22 0 0
            Place-Part 'Interiors/restaurant_noren' 52 0 23 22 47 0
            Place-Piece 'Interiors/teapot' 27 41
            foreach ($y in 41,37,33) { Place-Piece 'Stories/bowl' 55 $y }
            Add-Block 35 44 12 11 '417D79'
            Place-Piece 'Stories/bowl' 40 55
        } else {
            Place-Piece 'Interiors/bakery_awning' 40 17
            Place-Piece 'Stories/orchard_basket' 20 43
            Place-Piece 'Stories/orchard_juice' 61 41
            # 온실의 열매와 같은 둥근 칸과 잎. 서너 알의 높이를 다르게 쌓는다.
            foreach ($xy in @(@(34,25),@(44,25),@(39,19),@(39,31),@(49,31),@(29,31),@(35,44))) {
                $x=$xy[0]; $y=$xy[1]
                Add-Block ($x+4) ($y-2) 1 4 '4D3020'
                Add-Block ($x+5) ($y-2) 4 2 '46632D'
                Add-Block ($x+6) ($y-2) 3 1 'B4D85C'
                Add-Block ($x+2) $y 6 10 '432224'
                Add-Block $x ($y+2) 10 6 '432224'
                Add-Block ($x+1) ($y+1) 8 8 '432224'
                Add-Block ($x+2) ($y+1) 6 8 'AF3435'
                Add-Block ($x+1) ($y+2) 8 5 'DB4F40'
                Add-Block ($x+2) ($y+1) 5 5 'ED6850'
                Add-Block ($x+2) ($y+2) 2 2 'FFF2CF'
            }
        }
        Save-Sheet "stall_$kind"
    }
} finally {
    foreach($im in $images.Values){$im.Dispose()}
    foreach($b in $brushes.Values){$b.Dispose()}
}
