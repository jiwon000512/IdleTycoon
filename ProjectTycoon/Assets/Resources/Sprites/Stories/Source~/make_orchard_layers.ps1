# PNG는 그대로 복사한다. Unity에서 읽을 사각형만 메타에 지정한다(왼쪽 아래 기준).
$ErrorActionPreference = 'Stop'
$stories = Split-Path $PSScriptRoot
$sprites = Split-Path $stories
$assets = Split-Path (Split-Path $sprites)
$template = [IO.File]::ReadAllText("$stories/orchard_glass.png.meta").Replace("`r`n", "`n")

function Register-OrchardLayer($name, $source, $x, $y, $width, $height, $guid, $spriteId) {
    $target = "$stories/$name.png"
    $id = [Convert]::ToInt64($spriteId.Substring(0, 15), 16)
    $meta = $template -replace '(?m)^guid: \w+$', "guid: $guid"
    $meta = $meta.Replace('spriteMode: 1', 'spriteMode: 2')
    $meta = $meta.Replace('internalIDToNameTable: []', @"
internalIDToNameTable:
  - first:
      213: $id
    second: $name
"@)
    $meta = $meta.Replace('    sprites: []', @"
    sprites:
    - serializedVersion: 2
      name: $name
      rect:
        serializedVersion: 2
        x: $x
        y: $y
        width: $width
        height: $height
      alignment: 7
      pivot: {x: 0.5, y: 0}
      border: {x: 0, y: 0, z: 0, w: 0}
      customData:
      outline: []
      physicsShape: []
      tessellationDetail: 0
      bones: []
      spriteID: $spriteId
      internalID: $id
      vertices: []
      indices:
      edges: []
      weights: []
"@)
    $meta = $meta.Replace('nameFileIdTable: {}', "nameFileIdTable:`n      ${name}: $id")
    if (!(Test-Path -LiteralPath "$target.meta")) {
        [IO.File]::WriteAllText("$target.meta", $meta.Replace("`r`n", "`n"), [Text.UTF8Encoding]::new($false))
    }
    if (!(Test-Path -LiteralPath $target)) { [IO.File]::Copy($source, $target) }
    if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
        throw "원본과 다른 파일이 있습니다. $target"
    }
    Write-Output "$name ${width}x${height}"
}

# 행상배의 보자기 매듭, 밀 이삭 윗부분의 땋은 무늬, 딸기 밭 첫 떡잎.
Register-OrchardLayer orchard_knot_creek "$assets/Sprites/World/Plaza/trader_boat.png" 10 54 18 10 7298a1c6e65d45559529853dd14775fe b6c3aae319924f969e6d48f1a1e3f4a1
Register-OrchardLayer orchard_knot_hill "$sprites/Items/wheat.png" 4 28 18 20 c64ab3f58b9a4f7ca9f3474b685d1922 a0eda46032f04e0686a0c0d9ac357f5f
Register-OrchardLayer orchard_sapling "$sprites/Farm/strawberry_1_0.png" 0 2 36 30 e13fd035aa9846cdad56951309aefceb ce64b596819e49cf9802ca3c9665193c
