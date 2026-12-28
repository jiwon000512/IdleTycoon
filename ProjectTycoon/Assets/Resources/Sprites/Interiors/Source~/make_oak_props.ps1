# 한 칸 2×2픽셀, 월드 80 PPU, 발밑 중앙 피벗.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$palette = @{
    k='38211e'; s='573024'; b='80412b'; r='a65430'; w='c7743e'; h='eb9c54'
    f='41401d'; d='616320'; g='899229'; l='b1ba35'; t='d6d854'
    a='503733'; c='705046'; e='946e5b'; i='b58a70'; j='d9b394'
    m='b36a31'; o='ec962d'; y='ffcb36'; u='ffed76'; p='ffca89'; n='fff2c5'; v='fffef0'
}
foreach ($key in @($palette.Keys)) {
    $palette[$key] = [Drawing.ColorTranslator]::FromHtml('#' + $palette[$key])
}

function New-Grid([int]$width, [int]$height) {
    $script:grid = [Drawing.Bitmap]::new($width, $height)
    $script:pen = [Drawing.Graphics]::FromImage($grid)
    $pen.SmoothingMode = 'None'
}

function Paint-Shape($color, [int[]]$xy, [int]$stroke = 0) {
    $points = [Drawing.Point[]]::new($xy.Length / 2)
    for ($q = 0; $q -lt $points.Length; $q++) {
        $points[$q] = [Drawing.Point]::new($xy[2*$q], $xy[2*$q+1])
    }
    if ($stroke) {
        $tool = [Drawing.Pen]::new($palette[$color], $stroke)
        $tool.LineJoin = 'Round'
        $pen.DrawLines($tool, $points)
    } else {
        $tool = [Drawing.SolidBrush]::new($palette[$color])
        $pen.FillPolygon($tool, $points)
    }
    $tool.Dispose()
}

function Stamp([int]$x, [int]$y, [string[]]$rows, [bool]$flip = $false) {
    $y += $top
    foreach ($row in $rows) {
        for ($q = 0; $q -lt $row.Length; $q++) {
            $key = [string]$row[$q]
            if ($key -eq '.') { continue }
            $dx = if ($flip) { $row.Length-1-$q } else { $q }
            $grid.SetPixel(($x+$dx), $y, $palette[$key])
        }
        $y++
    }
}

function Save-Grid($name, [bool]$outline = $true) {
    $pen.Dispose()
    $png = [Drawing.Bitmap]::new((2*$grid.Width), (2*$grid.Height))
    for ($y = 0; $y -lt $grid.Height; $y++) {
        for ($x = 0; $x -lt $grid.Width; $x++) {
            $color = $grid.GetPixel($x,$y)
            if (!$color.A -and $outline -and (
                ($x -gt 0 -and $grid.GetPixel(($x-1),$y).A) -or
                ($y -gt 0 -and $grid.GetPixel($x,($y-1)).A) -or
                ($x+1 -lt $grid.Width -and $grid.GetPixel(($x+1),$y).A) -or
                ($y+1 -lt $grid.Height -and $grid.GetPixel($x,($y+1)).A)
            )) { $color = $palette.k }
            if (!$color.A) { continue }
            $png.SetPixel((2*$x),(2*$y),$color)
            $png.SetPixel((2*$x+1),(2*$y),$color)
            $png.SetPixel((2*$x),(2*$y+1),$color)
            $png.SetPixel((2*$x+1),(2*$y+1),$color)
        }
    }
    $png.Save((Join-Path (Split-Path $PSScriptRoot) "$name.png"), [Drawing.Imaging.ImageFormat]::Png)
    Write-Output "$name $($png.Width)x$($png.Height)"
    $png.Dispose()
    $grid.Dispose()
}

# 벽 고리, 황동 뚜껑, 불이 켜진 유리와 아래 테.
New-Grid 15 24
Stamp 0 0 @(
    '......kkk......'
    '.....khmbk.....'
    '.....kwkbk.....'
    '.....kmkbk.....'
    '....kkmbskk....'
    '...kwhmmrbsk...'
    '..khpmwwmrbsk..'
    '.kwwmmbbbbbbsk.'
    'kshnpyyooommbsk'
    'kkmbbbbbbbbbskk'
    '.kbrooooooorbk.'
    '.kmboyyyyyorbk.'
    '.khbyvnunuymbk.'
    '.khbyvvvvnymbk.'
    '.kmbyuvvvnumrk.'
    '.kmbyunvvnumbk.'
    '.kmbyuunnuymbk.'
    '.kmboyuuuyorbk.'
    '.kbbmooyoomrbk.'
    'kshnpyyooommbsk'
    '.kmwwmmmmmmbbk.'
    '..ksbbbbbbbsk..'
    '...kmmwwmbbk...'
    '....kkkkkkk....'
)
Save-Grid oak_lamp $false

$leaf = @(
    '..ff..ff.'
    '.glldglgd'
    'ltllggggd'
    'lllgdgggd'
    '.llgdlgd.'
    '.glldlgd.'
    '..glggd..'
    '...ggd...'
    '....d....'
)
$side = @(
    '..dddd..'
    '.glllgd.'
    'lttllggd'
    'llggdddf'
    'ggddgdf.'
    'd..fff..'
)
$bud = @(
    '.gdgd'
    'llggd'
    'glgdd'
    '.ggd.'
    '..d..'
)

# 흙에서 갈라져 나온 굵은 뿌리는 끝으로 갈수록 가늘고 어두워진다.
$top = 16
New-Grid 78 (42+$top)
$pen.TranslateTransform(0,$top)
Paint-Shape s @(4,1, 1,-3, 2,-7, 8,-9, 19,-8, 27,-3, 31,1, 21,6, 12,3)
Paint-Shape b @(5,1, 1,-4, 8,-6, 14,-5, 17,-2, 22,-5, 27,-2, 30,1)
Paint-Shape r @(12,2, 7,-3, 14,-3, 20,0, 21,-3, 25,-6, 34,-7, 26,-4, 28,1)
Paint-Shape w @(19,2, 15,-1, 10,-2) 1
Paint-Shape s @(57,3, 60,-3, 60,-9, 56,-14, 62,-11, 66,-6, 74,-6, 76,-4, 68,3)
Paint-Shape b @(58,1, 62,-4, 62,-9, 65,-4, 74,-5, 70,1)
Paint-Shape r @(60,2, 65,-3, 71,-4, 66,2)
Paint-Shape d @(26,1, 36,-4, 48,-3, 54,2, 40,6)
Stamp 29 -6 $side
Stamp 37 -4 $leaf
Stamp 47 -4 $bud
Stamp 65 -7 $side
Paint-Shape b @(4,0, 30,0, 35,5, 41,7, 53,5, 59,0, 71,0, 61,8, 51,12, 39,14, 30,10, 23,9, 14,14, 10,21, 5,24, 7,16, 12,9, 12,6)
Paint-Shape s @(4,0, 11,2, 16,6, 14,11, 7,17, 12,9, 12,6)
Paint-Shape r @(12,0, 28,0, 33,6, 42,9, 56,5, 64,0, 68,0, 59,7, 49,11, 39,12, 29,8, 21,7, 11,15, 16,6)
Paint-Shape w @(8,19, 13,13, 19,9, 22,5, 22,3) 2
Paint-Shape w @(17,6, 20,3, 20,1) 1
Paint-Shape w @(24,5, 30,6, 36,10, 41,11) 2
Paint-Shape h @(28,6, 31,7) 1
Paint-Shape b @(26,1, 29,4, 34,6) 1
Paint-Shape w @(52,9, 61,5, 64,2) 1
# 왼쪽 갈래, 잔뿌리와 오른쪽으로 뻗은 부분.
Paint-Shape b @(6,18, 10,17, 9,25, 14,30, 14,34, 6,27, 5,22)
Paint-Shape r @(8,18, 7,25, 12,30) 2
Paint-Shape w @(7,19, 6,23, 7,26) 1
Paint-Shape r @(6,24, 2,29, 2,35) 2
Paint-Shape b @(2,35, 1,37) 1
Paint-Shape b @(11,29, 10,33, 11,36) 1
Paint-Shape b @(21,8, 25,7, 23,15, 26,20, 25,23, 20,16)
Paint-Shape r @(22,9, 21,15, 24,20) 2
Paint-Shape w @(21,11, 21,16) 1
Paint-Shape r @(21,15, 18,18, 17,22) 1
Paint-Shape b @(58,6, 63,5, 67,10, 74,13, 77,18, 72,16, 66,14)
Paint-Shape r @(61,6, 66,11, 73,14, 76,17) 2
Paint-Shape w @(64,9, 68,12, 71,13) 1
Paint-Shape b @(69,13, 69,17, 66,21) 2
Paint-Shape r @(68,14, 68,17, 65,21) 1
Paint-Shape b @(69,17, 71,20, 71,23) 1

# 뒤집어도 윤곽이 보이게 덩굴을 엇갈려 둔다.
Paint-Shape f @(27,0, 35,5, 36,14, 41,19, 40,24) 2
Paint-Shape f @(46,0, 50,8, 48,14, 55,21, 53,31, 56,37) 2
Paint-Shape d @(49,10, 51,17, 55,22, 53,29, 55,35) 1
Stamp 29 2 $side
Stamp 36 3 $side $true
Stamp 32 6 $leaf
Stamp 24 1 $bud
Stamp 42 1 $bud $true
Stamp 58 2 $side $true
Stamp 46 6 $side
Stamp 54 5 $side $true
Stamp 50 9 $leaf $true
Stamp 60 10 $bud
Stamp 35 15 $side
Stamp 41 16 $bud $true
Stamp 38 20 $bud
Stamp 54 18 $side $true
Stamp 47 22 $side
Stamp 52 25 $leaf
Stamp 49 31 $bud
Stamp 55 36 $bud $true
Save-Grid oak_canopy
$top = 0

New-Grid 56 28
# 이끼 아래 쪼개진 바위 면.
Paint-Shape a @(13,21, 19,12, 28,8, 42,9, 49,14, 51,21, 45,25, 34,27, 22,26)
Paint-Shape c @(15,20, 21,11, 40,8, 48,14, 47,20, 39,24, 32,26, 22,24)
Paint-Shape e @(16,19, 24,10, 39,11, 36,19, 29,20, 27,23, 22,22)
Paint-Shape i @(18,18, 25,11, 32,13, 28,17, 24,17, 22,19)
Paint-Shape e @(36,20, 41,13, 47,14, 47,17, 42,17, 40,20)
Paint-Shape a @(30,26, 31,23, 34,22, 35,20, 34,24)
Stamp 21 17 @('jj..i','...i.','.....','..cc.')
Stamp 40 17 @('..iie','...e.','cc...')
Stamp 17 5 @(
    '............dddddddd..............'
    '........ddggllllllggddddd.........'
    '......dggllttttllllllggggdd.......'
    '....dgglltlllglllgllllllgggdd.....'
    '...ggllllllggggglgggglltllgggd....'
    '..dgglgllggdddggggddgggllgllggd...'
    '.dgggggdggdfddgggdffddgggggggggd..'
    '.dgddgdfdgf..dgggd..fdggddgddgggd.'
    'dgdf.dgffd...fdggd...fdgfddfdgdgd.'
    'df...fd.......dgd.....fd.f..fd.dg.'
    '..............fd...............fd.'
)
# 큰 돌에 기대 놓은 작은 돌과 새순.
Stamp 39 20 @(
    '....kkkkkkk.....'
    '...kiiiiieekk...'
    '..kieeeeeeecck..'
    '.keeeeccceeccck.'
    'keeecccccccccca.'
    'accccccaaaaaaa..'
    '.aaaaaaaaaaa....'
)
Stamp 46 15 $side $true
Stamp 50 18 $bud
Stamp 1 20 @(
    '...........ddgggd......'
    '.....ddgggdggllgggddd..'
    '..dggglttllggggdllgggd.'
    '.ggllggggdddgdffddggggd'
    'ggggddggdf.dgf...fddgdf'
    'ddff..fd...ff......fd..'
)
# 꿀색 줄기와 크림색 갓.
Stamp 8 1 @(
    '...kkkkkk...'
    '..knvvvnnk..'
    '.knvvvvnnpk.'
    'knnnnnnpnppk'
    'knppppppppmk'
    '.kmmmmmmmrk.'
    '..kkkrrkkk..'
    '....kppk....'
    '....knpk....'
    '....knpk....'
    '....knpk....'
    '....kpmk....'
    '....kpmk....'
    '....kpmk....'
    '....kmmk....'
    '....kmmk....'
    '....kmmk....'
    '....krrk....'
    '....krrk....'
    '....krrk....'
)
Stamp 1 12 @(
    '..kkkkk..'
    '.knvvnnk.'
    'knnnnnppk'
    'kpppppmmk'
    '.kkmmrkk.'
    '...knpk..'
    '...knpk..'
    '...kpmk..'
    '...kpmk..'
    '...kmrk..'
    '...kmrk..'
)
Stamp 12 15 @(
    '..kkk..'
    '.knnnk.'
    'knnpppk'
    'kkmmmkk'
    '..knpk.'
    '..kpmk.'
    '..kmmk.'
)
Stamp 7 19 $bud
Stamp 16 20 $side $true
Save-Grid oak_moss
