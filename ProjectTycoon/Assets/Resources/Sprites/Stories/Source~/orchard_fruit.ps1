# 사과와 접가지. 원본 파일은 통째로 복사하고 메타에서 읽을 영역만 지정한다.
# 좌표는 왼쪽 아래 기준. 색은 열매에만 런타임에서 입히고 잎은 원색으로 얹는다.
$ErrorActionPreference = 'Stop'
$stories = Split-Path $PSScriptRoot
$sprites = Split-Path $stories
$template = [IO.File]::ReadAllText("$stories/orchard_sapling.png.meta").Replace("`r`n", "`n")

function Register-FruitSlice($name, $original, $x, $y, $width, $height, $guid, $spriteId) {
    $source = "$sprites/$original.png"
    $target = "$stories/$name.png"
    $fileId = [Convert]::ToInt64($spriteId.Substring(0, 15), 16)
    $meta = $template.Replace('orchard_sapling', $name)
    $meta = $meta -replace '(?m)^guid: \w+$', "guid: $guid"
    $meta = $meta -replace '(?m)^      spriteID: \w+$', "      spriteID: $spriteId"
    $oldId = [regex]::Match($template, '(?m)^      213: (-?\d+)$').Groups[1].Value
    $meta = $meta.Replace($oldId, [string]$fileId)
    $rect = "        x: $x`n        y: $y`n        width: $width`n        height: $height"
    $meta = $meta -replace '(?m)^        x: \d+\n        y: \d+\n        width: \d+\n        height: \d+$', $rect
    if (!$meta.Contains($rect)) { throw "메타 형식을 확인하세요. $name" }
    if (!(Test-Path -LiteralPath "$target.meta")) {
        [IO.File]::WriteAllText("$target.meta", $meta, [Text.UTF8Encoding]::new($false))
    }
    if (!(Test-Path -LiteralPath $target)) { [IO.File]::Copy($source, $target) }
    if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
        throw "원본과 다른 파일이 있습니다. $target"
    }
    Write-Output "$name ${width}x${height}"
}

Register-FruitSlice orchard_fruit Decor/lamp_globe 0 78 32 30 5c0f1c40550548f988be58fcb533ef5e 4425633a662a4c6aa65560da1b937053
Register-FruitSlice orchard_fruit_leaf Riverside/root 35 33 16 11 6867f062b6c643b4b041029cf744be40 493d990227414d2c97c4b33fbedbfa4c
Register-FruitSlice orchard_fruit_scion Stories/orchard_tree 62 56 32 24 68883bc2619d4afaaed6e4b9f8f98c00 b29bd9f3b65c44428185e80f85f1dd8c
Register-FruitSlice orchard_fruit_crown Farm/strawberry_2_1 70 4 68 40 cb5857a5160e4382ba744f79c033089d 567898f45e2b4a7186c75b51a4031fa1
