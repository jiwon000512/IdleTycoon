# 바닥과 단면은 40칸/유닛. 입구와 화덕 빛은 투명한 타원 띠로 나눈다.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$dir = Split-Path $PSScriptRoot
$n = 160
$soil = [Drawing.Bitmap]::new($n,$n)
$clay = [Drawing.Bitmap]::new($n,$n)
$rng = [Random]::new(239)
function Get-DabColor($r,$g,$b,$v) {
    [Drawing.Color]::FromArgb(($r+$v),($g+$v),($b+$v))
}
# 한 주기 길이가 타일에 나누어떨어지는 물결 위에 퇴적층을 쌓는다.
$tau = 2*[Math]::PI/$n
for ($x=0;$x -lt $n;$x++){
    $a=$x*$tau
    $bend=4*[Math]::Sin(2*$a)+2*[Math]::Cos(4*$a)+[Math]::Sin(9*$a)
    for ($y=0;$y -lt $n;$y++){
        $f=$y*$tau
        $v=[Math]::Floor($y+$bend+6*[Math]::Sin($a+2*$f)+2*[Math]::Sin(3*$a-3*$f)+160)
        $ridge=$v%32
        $band=[Math]::Floor($v/32)%5
        $tone=@(2,-6,3,-4,0)[$band]
        $rake=[Math]::Sin(3*$a+2*$f)+[Math]::Cos(5*$a-3*$f)
        $tone+=if($ridge -lt 3){-14}elseif($ridge -lt 6 -and $rake -gt -0.4){8}elseif($ridge -gt 24){-7}else{0}
        $tone+=if($rake -gt 0.4){4}elseif($rake -lt -0.7){-4}else{0}
        $soil.SetPixel($x,$y,(Get-DabColor 92 53 40 $tone))
        $d=[Math]::Sin(3*$f+2*$a)+[Math]::Cos(5*$f-3*$a)+0.34*[Math]::Sin(9*$a+7*$f)
        $clay.SetPixel($x,$y,(Get-DabColor 183 133 99 ([Math]::Floor($d+0.4)*3)))
    }
}
# 크고 부드러운 흙 얼룩과 작은 돌 부스러기. 좌표를 감아 경계를 잇는다.
foreach ($tile in @($clay,$soil)){
    for($i=0;$i -lt 182;$i++){
        $cx=$rng.Next($n); $cy=$rng.Next($n)
        $w=if($i -lt 26){$rng.Next(4,10)}else{$rng.Next(1,4)}
        $h=[Math]::Floor($w*0.57)
        $v=if($rng.Next(3) -eq 0){-8}else{9}
        $p=$tile.GetPixel($cx,$cy)
        $c=Get-DabColor $p.R $p.G $p.B $v
        for($dy=-$h;$dy -le $h;$dy++){
            $span=$w-[Math]::Abs($dy)-$rng.Next(2)
            for($dx=-$span;$dx -le $span;$dx++){
                $tile.SetPixel((($cx+$dx+$n)%$n),(($cy+$dy+$n)%$n),$c)
            }
        }
    }
}
function Save-OakPattern($image,$name) {
    $image.Save((Join-Path $dir "oak_$name.png"),[Drawing.Imaging.ImageFormat]::Png)
    $image.Dispose()
}
Save-OakPattern $soil earth
Save-OakPattern $clay clay
foreach($name in @('light','ember')){
    $height=if($name -eq 'light'){66}else{36}
    $light=[Drawing.Bitmap]::new(96,$height)
    for($y=0;$y -lt $height;$y++){
        for($x=0;$x -lt 96;$x++){
            $u=($x-47.5)/48; $v=($y+0.5)*2/$height-1
            $dist=[Math]::Sqrt($u*$u+$v*$v)
            $i=[Math]::Min(8,[Math]::Floor($dist*8))
            $alpha=@(210,172,130,89,63,43,25,12,0)[$i]
            $light.SetPixel($x,$y,[Drawing.Color]::FromArgb($alpha,255,(221-10*$i),(112-7*$i)))
        }
    }
    Save-OakPattern $light $name
}
