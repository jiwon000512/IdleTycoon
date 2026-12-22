# dotnet build Tools/Balance -c Release
# ./Tools/Balance/diagnose.ps1 early -Count 5 | Select-Object -ExpandProperty runs
# pwsh -File Tools/Balance/diagnose.ps1 week -Days 12 -First 1 -Count 1
using namespace ZooTycoon.Core
using namespace System.Numerics
using namespace Newtonsoft.Json
param(
    [Parameter(Mandatory)][ValidateSet('early','week')] [string]$Mode,
    [int]$First = 1, [ValidateRange('Positive')] [int]$Count = 1, [ValidateRange('Positive')] [int]$Days = 12
)
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot/bin/Release/net10.0/Balance.dll").Path)
$simType = $assembly.GetType('Balance.Sim')
$playerType = $assembly.GetType('Balance.Player')
$weekType = $assembly.GetType('Balance.Week')
$work = $playerType.GetMethod('BakeryWork', [Reflection.BindingFlags]'NonPublic,Instance')
$surplus = $weekType.GetMethod('SpendSurplus', [Reflection.BindingFlags]'NonPublic,Static')
$noLog = [Action[string,double]]{}

function New-Simulation($seed, $save, $date) {
    $sim = [Activator]::CreateInstance($simType, @([int]$seed, $null, $date))
    if ($save) {
        [GameSave]::Apply([JsonConvert]::DeserializeObject($save, [SaveData]), $sim.State, $sim.Mall, $sim.Tables)
    } else {
        $sim.Mall.StartNew()
    }
    return $sim
}

function Measure-Early($seed) {
    $sim = New-Simulation $seed
    $progress = [Activator]::CreateInstance($assembly.GetType('Balance.Player+Progress'))
    $trace = [ordered]@{ seed = $seed }
    $player = [Activator]::CreateInstance($playerType, @($sim, [Action[string,double]]{
        param($name, $cost)
        $trace[$name] = [math]::Round($sim.Time, 1)
        if ($sim.Mall.Quests.Current.Id -eq 'q10') {
            $trace.beforeHome = [math]::Round($progress.Waits['코인'], 2)
            $trace.homeBalance = $sim.State.Coins
        }
    }))
    $sim.Brain($player.FollowQuests($progress, [Action[string,QuestTable]]{
        param($kind, $row)
        if ($kind -eq 'begin') { return }
        $trace[$row.Id] = [math]::Round($sim.Time, 1)
        if ($row.Id -eq 'q09') { $trace.afterOven = $sim.State.Coins + $row.Coins }
        if ($row.Id -eq 'q10') {
            $trace.waits = $progress.Waits
            $trace.beforeReward = $sim.State.Coins
        }
    }, $true))
    $price = $sim.Mall.Village.Config.Lots[[VillageArea]::k_Lots-1].Cost
    $sim.Run(900, [Func[bool]]{
        if ($trace.q09 -and !$trace.affordable -and $sim.State.Coins -ge $price) {
            $trace.affordable = [math]::Round($sim.Time,1)
        }
        $sim['hires'] -ge [VillageArea]::k_Lots
    })
    if (!$trace.q10 -or $sim.Mall.Village.Count -ne [VillageArea]::k_Lots) { throw "세 번째 고용 실패 $seed" }
    $trace.coins = $sim.State.Coins
    $trace.wage = ($sim.Mall.Payroll.Clerks.Wage | Measure-Object -Sum).Sum
    $trace.cost = $sim.Bakery.Counter.Table.Upgrade.Cost(0)
    $save = [JsonConvert]::SerializeObject([GameSave]::Capture($sim.State, $sim.Mall))
    $duration = $sim.Bakery.ClerkConfig.OfflineIdleGraceSeconds
    $trace.runs = foreach ($level in 0,1) {
        foreach ($style in '직접','계산대 대기','점원','부재') {
            $s = New-Simulation $seed $save
            $s.Mall.Start($s.Bakery.Id)
            $s.Wombat.Mover.Place($s.Bakery.Counter.WorkerSpot)
            $s.Mall.Tick(0)
            if ($level -and !$s.Bakery.TryChoose([ActionTable]::k_Upgrade, $s.Bakery.Counter, $null)) { throw '강화 실패' }
            $start = $s.State.Coins
            if ($start -ne $trace.coins - $trace.cost * $level) { throw '강화 비용 불일치' }
            # 주인이 계산대에 서 있기만 해도 쉬는 점원을 대신한다.
            if ($style -ne '계산대 대기') { $s.Mall.Start($s.Mall.Village.First.Id) }
            $s.ResetCounts()
            $shortNet = $null
            if ($style -eq '부재') {
                $report = [Offline]::Settle($s.State, $s.Mall, $s.Tables, $duration)
                $wages = $report.Wages
            } else {
                if ($style -eq '직접') {
                    # 퀘스트 보상, 추가 투자 없이 제빵과 딴짓 깨우기만 반복한다.
                    $hand = [Activator]::CreateInstance($playerType, @($s, $noLog))
                    while ($s.Time -lt $duration - 1e-8) {
                        $before = $s.Time
                        foreach ($step in $work.Invoke($hand, $null)) {
                            $s.Run($simType::Dt)
                            if ($null -eq $shortNet -and $s.Time -ge 180 - 1e-8) { $shortNet = $s.State.Coins-$start }
                            if ($s.Time -ge $duration - 1e-8) { break }
                        }
                        if ($s.Time -eq $before) { $s.Run($simType::Dt) }
                    }
                } else {
                    $s.Run(180)
                    $shortNet = $s.State.Coins-$start
                    $s.Run($duration-180)
                }
                $wages = $s['wages']
            }
            [pscustomobject]@{ seed=$seed; level=$level; style=$style; seconds=$duration; net=$s.State.Coins-$start
                net3min=$shortNet; wages=$wages; staff=@($s.Mall.Payroll.Clerks).Count; served=$s['served']; wake=$s['wake'] }
        }
    }
    [pscustomobject]$trace
}

# 시설·소원 뒤에 세션 종료마다 가구와 광장 장식까지 결제한다.
# 집 왕복 시간은 제외한다. 장식은 보관해서 기존 배치를 유지한다.
function Buy-Collection($s) {
    $v = $s.Mall.Village
    $room = $v.Room
    $returnTo = $s.Mall.Active.Id
    $reserve = 2 * ($s.Mall.Payroll.Clerks.Wage | Measure-Object -Sum).Sum
    $action = [ActionTable]::k_Settle
    try {
        foreach ($piece in $v.Config.Furniture | Sort-Object Cost) {
            foreach ($street in $v.First, $v.Second) {
                foreach ($door in $street.Sites | Select-Object -First ([VillageArea]::k_Lots)) {
                    if ($door.Owner.Owns($piece.Id)) { continue }
                    if ($s.State.Coins -lt $piece.Cost + $reserve) { return }
                    $s.Mall.Start($street.Id)
                    $s.Wombat.Mover.Place($door.GuidePoint([Vector2]::Zero))
                    $s.Mall.Tick(0)
                    if (!$street.TryChoose($action, $door, [HomeInteractable]::k_Visit)) { throw '방 입장 실패' }
                    $site = $room.Sites[$v.Config.Furniture.IndexOf($piece)]
                    $s.Wombat.Mover.Place($site.GuidePoint([Vector2]::Zero))
                    $s.Mall.Tick(0)
                    if (!$room.TryChoose($action, $site, $piece.Id)) { throw "가구 구매 실패 $($piece.Id)" }
                }
            }
        }
        $plaza = $s.Plaza
        foreach ($kind in $plaza.ShopKinds) {
            while (!$plaza.IsMaxed($kind.Id)) {
                if ($s.State.Coins -lt $plaza.PriceOf($kind.Id) + $reserve) { return }
                $pos = [Vector2]::Zero
                if (!$plaza.TryFindSpot($kind.Id, $plaza.Layout.StairsFloor, [ref]$pos) -or
                    !$plaza.TryBuy($kind.Id, $pos) -or !$plaza.TryStore($plaza.ThingAt($pos))) {
                    throw "광장 장식 구매 실패 $($kind.Id)"
                }
            }
        }
    } finally {
        if ($s.Mall.Active.Id -ne $returnTo) { $s.Mall.Start($returnTo) }
    }
}

function Measure-Week($seed) {
    # Week.Run(quests:true, gifts:true)의 세션, 보상과 구매 순서를 그대로 쓴다.
    $day1 = $weekType.GetField('s_day1', [Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
    $progress = [Activator]::CreateInstance($assembly.GetType('Balance.Player+Progress'))
    $save = $null
    $index = 0
    $lastEnd = 0
    $paid = 0
    $waits = @{}
    $events = @{}
    foreach ($session in $weekType::Sessions($Days)) {
        $start = $session.Item1
        $minutes = $session.Item2
        $s = New-Simulation ($seed * 1000 + $index) $save ($day1.AddMinutes($start))
        $offline = if ($save) { [Offline]::Settle($s.State, $s.Mall, $s.Tables, ($start-$lastEnd)*60) }
        $player = [Activator]::CreateInstance($playerType, @($s, $noLog))
        $player.LeaveAt = ($minutes-1)*60
        $s.Brain($player.FollowQuests($progress, [Action[string,QuestTable]]{
            param($kind,$q)
            if ($kind -eq 'end' -and $progress.Waits.Count) { $waits[$q.Id] = $progress.Waits }
        }, $true))
        $board = $s.Mall.Missions
        $next = $null
        for ($t=0; $t -lt $minutes*60; $t+=30) {
            $s.Run(30)
            foreach ($letter in @($s.Mall.Mailbox.Unread)) { [void]$s.Mall.Mailbox.TryRead($letter) }
            for ($i=0; $i -lt $board.Missions.Count; $i++) { [void]$board.TryClaim($i) }
            foreach ($chest in $board.Chests) { [void]$board.TryOpen($chest.Chest) }
            [void]$player.NextGoal([ref]$next)
            if (!$next -and !$s.Mall.Quests.Current) {
                [void]$surplus.Invoke($null, @($s, [Action[string,double]]{
                    param($name,$cost)
                    $events[$name] = [math]::Round($start+$s.Time/60,1)
                }))
            }
        }
        $v = $s.Mall.Village
        $finished = !$next -and !$s.Mall.Quests.Current -and $v.WishesOpen -and !$s.Fishing.NextRod -and
            !($v.Residents | Where-Object { !$_.WishGranted -or $_.Level -lt $v.Config.Improvements.Count })
        $before = $s.State.Coins
        if ($finished) { Buy-Collection $s }
        $paid += $before-$s.State.Coins
        $furniture = 0
        foreach ($resident in $v.Residents) {
            foreach ($piece in $v.Config.Furniture) {
                if ($resident.Owns($piece.Id)) { $furniture++ }
            }
        }
        $decor = 0
        foreach ($kind in $s.Plaza.ShopKinds) { $decor += $s.Plaza.CountOf($kind.Id) }
        $plazaOpen = @($s.Plaza.Grid.Frontier()).Count
        $complete = $finished -and !$plazaOpen -and $s.State.Relics.Complete -and $furniture -eq $v.Count*$v.Config.Furniture.Count -and
            !($s.Plaza.ShopKinds | Where-Object { !$s.Plaza.IsMaxed($_.Id) })
        $lastEnd = $start+$minutes
        [pscustomobject]@{ seed=$seed; index=$index; day=[math]::Floor($start/1440)+1; hour=($start%1440)/60
            coins=$s.State.Coins; offline=$offline.Coins; extraPaid=$paid; gifts=$finished; furniture=$furniture
            decor=$decor; complete=$complete; wheat=$s.State.Count('wheat'); gems=$s.State.Count('gem')
            staff=@($s.Mall.Payroll.Clerks).Count; seats=$s['seats']; wages=$s['wages']; bakery=$s['bakery']
            rod=$s.Fishing.RodLevel; relics=$s.State.Relics.Complete; plazaOpen=$plazaOpen
            manure=$s.State.Count($s.Farm.Config.ManureItem); berry=$s.State.Count('strawberry')
            next=$next.Name; step=$s.Mall.Quests.Current.Id; waits=$waits.Clone(); events=$events.Clone() }
        $save = [JsonConvert]::SerializeObject([GameSave]::Capture($s.State, $s.Mall))
        $index++
    }
}

foreach ($seed in $First..($First+$Count-1)) {
    if ($Mode -eq 'early') { Measure-Early $seed }
    else { Measure-Week $seed }
}
