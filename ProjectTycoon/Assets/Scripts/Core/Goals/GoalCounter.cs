using System;
using System.Linq;
using GameKit.Events;

namespace ZooTycoon.Core
{
    // 설계 54: 할 일 세기(퀘스트 · 오늘의 일이 같이 쓴다). 「무엇을 셀 수 있나」는 표의 kind, 여기는 「어떻게 세나」만.
    // 사건 종류는 사건이 나면 (종류, 대상, 개수)로 알리고(그 걸음이 시작된 뒤부터 센다), 상태 종류는 지금 게임 상태를 읽는다(이미 했으면 바로 다 됨)
    public static class GoalCounter
    {
        // 사건 종류
        public const string k_Bake = "bake";
        public const string k_Stock = "stock";
        public const string k_Sell = "sell";
        public const string k_Till = "till";
        public const string k_Plant = "plant";
        public const string k_Harvest = "harvest";
        public const string k_Dig = "dig";
        public const string k_Clean = "clean";
        public const string k_Wake = "wake";
        public const string k_Bless = "bless";
        public const string k_Draw = "draw";
        public const string k_Evaluate = "evaluate";
        public const string k_Catch = "catch";
        public const string k_Serve = "serve";
        // 상태 종류
        public const string k_Visit = "visit";
        public const string k_Place = "place";
        public const string k_Hire = "hire";
        public const string k_Unlock = "unlock";
        public const string k_Star = "star";
        public const string k_Open = "open";
        public const string k_Seat = "seat";
        // 설계 59: 읽은 편지 수
        public const string k_Letter = "letter";

        private static readonly string[] s_events = { k_Bake, k_Stock, k_Sell, k_Till, k_Plant, k_Harvest, k_Dig, k_Clean, k_Wake, k_Bless, k_Draw, k_Evaluate, k_Catch, k_Serve };
        private static readonly string[] s_states = { k_Visit, k_Place, k_Hire, k_Unlock, k_Star, k_Open, k_Seat, k_Letter };

        public static bool IsKnown(string kind)
        {
            return s_events.Contains(kind) || s_states.Contains(kind);
        }

        // 설계 64: param이 있는 파기 걸음(광장 주머니)은 그 주머니까지 판 만큼이라 상태로 센다
        public static bool IsState(string kind, string param = null)
        {
            return s_states.Contains(kind) || kind == k_Dig && param != null;
        }

        // 사건 종류를 세기 시작한다: 사건이 나면 counted(종류, 대상 id 또는 null, 개수)
        public static void Listen(EventBus bus, Action<string, string, int> counted)
        {
            bus.Subscribe<Events.BakeStarted>(e => counted(k_Bake, e.Bread.Id, 1));
            bus.Subscribe<Events.Stocked>(e => counted(k_Stock, e.Bread.Id, e.Count));
            bus.Subscribe<Events.BakeryVisitorPaid>(e => counted(k_Sell, null, Math.Max(1, e.Visitor?.Quantity ?? 1)));
            bus.Subscribe<Events.Tilled>(_ => counted(k_Till, null, 1));
            bus.Subscribe<Events.Planted>(e => counted(k_Plant, e.Crop.Id, 1));
            bus.Subscribe<Events.Harvested>(e => counted(k_Harvest, e.Crop.Id, e.Count));
            bus.Subscribe<Events.Dug>(_ => counted(k_Dig, null, 1));
            bus.Subscribe<Events.PoopsCleaned>(e => counted(k_Clean, null, e.Count));
            bus.Subscribe<Events.ClerkWoke>(_ => counted(k_Wake, null, 1));
            bus.Subscribe<Events.BlessingChanged>(e =>
            {
                if (e.Prayed)
                {
                    counted(k_Bless, null, 1);
                }
            });
            bus.Subscribe<Events.RelicsChanged>(e =>
            {
                if (e.Change == RelicChange.Drawn)
                {
                    counted(k_Draw, null, 1);
                }
            });
            bus.Subscribe<Events.EvaluationStarted>(_ => counted(k_Evaluate, null, 1));
            bus.Subscribe<Events.FishLanded>(e => counted(k_Catch, e.Fish.Kind.Id, 1));
            bus.Subscribe<Events.DishServed>(_ => counted(k_Serve, null, 1));
        }

        // 상태 종류의 지금 값(사건 종류는 0). count = 걸음 수(주머니 파기는 count에서 남은 칸을 뺀다)
        public static int Current(string kind, string param, Mall mall, int count = 0)
        {
            switch (kind)
            {
                case k_Dig:
                    return param == null ? 0 : count - Math.Min(count, mall.Plaza.DigsTo(param));
                case k_Visit:
                    return mall.Active.Id == param ? 1 : 0;
                // 설계 64: 광장 장식은 사물 목록이 아니라 장식 목록(q37 장식 놓기)
                case k_Place:
                    return mall.Areas.Sum(area => area.Things.Count(thing => thing.Table.Id == param)) + mall.Plaza.Decor.Count(decor => decor.Table.Id == param);
                // 설계 59: param이 역할(ClerkTable id)이면 그 역할 점원 수, 아니면 그 곳의 점원 수
                case k_Hire:
                    return mall.Bakery.Tables.GetAll<ClerkTable>().Any(role => role.Id == param)
                        ? mall.Areas.Sum(area => area.Clerks.Count(clerk => clerk.Role.Id == param))
                        : mall.Areas.Where(area => param == null || area.Id == param).Sum(area => area.Clerks.Count);
                case k_Unlock:
                    return mall.Bakery.UnlockedBreads.Any(bread => bread.Id == param) || mall.Farm.UnlockedCrops.Any(crop => crop.Id == param) ? 1 : 0;
                case k_Star:
                    return mall.Bakery.Wallet.Stars.Count(param);
                // 설계 61: param이 낚시터 섬 id면 그 섬에 닿았나
                case k_Open:
                    FishingIslandTable island = Island(param, mall);
                    return (island != null ? mall.Fishing.Reached.Contains(island.Index) : IsAreaOpen(param, mall)) ? 1 : 0;
                case k_Seat:
                    return mall.Fishing.Seats.Count(seat => seat.Placed);
                case k_Letter:
                    return mall.Mailbox?.ReadCount ?? 0;
                default:
                    return 0;
            }
        }

        // 설계 59: 숨는 걸음의 조건 "종류:수" — queue 빵집 계산대 줄 · ovens 빵집 오븐 수 · plots 농장 간 밭 수. 모르는 종류는 바로 보인다
        public static (string Kind, int Need) ParseAfter(string after)
        {
            string[] parts = (after ?? "").Split(':');

            if (parts.Length != 2 || !int.TryParse(parts[1], out int need) || need < 1)
            {
                return default;
            }

            return parts[0] == "queue" || parts[0] == "ovens" || parts[0] == "plots" ? (parts[0], need) : default;
        }

        public static int Prepared(string kind, Mall mall)
        {
            switch (kind)
            {
                case "queue":
                    // 계산대 한 줄이 기준이다. 서로 다른 줄의 손님은 더하지 않는다.
                    int longest = 0;
                    foreach (CounterInteractable counter in mall.Bakery.Counters)
                    {
                        longest = Math.Max(longest, counter.Queue.Count);
                    }

                    return longest;
                case "ovens":
                    return mall.Bakery.Ovens.Count;
                case "plots":
                    // 닫힌 아래층의 시작 밭은 안 센다(2026-10-28 플레이: 1층 밭 셋에 「농장 점원」이 보였다)
                    return mall.Farms.Where(farm => farm.IsOpen).Sum(farm => farm.Plots.Count(plot => plot.IsTilled));
                default:
                    return 0;
            }
        }

        public static bool IsAfterKnown(string after)
        {
            return ParseAfter(after).Need > 0;
        }

        // 웜뱃이 그 곳에 들어갈 수 있나(농장 아래층 · 횟집 · 낚시터는 열어야)
        public static bool IsAreaOpen(string area, Mall mall)
        {
            switch (mall.Areas.FirstOrDefault(a => a.Id == area))
            {
                case null:
                    return false;
                case FarmArea farm:
                    return farm.IsOpen;
                case IGated gated:
                    return gated.GateOpen;
                default:
                    return true;
            }
        }

        // 할 수 있는 일인가(오늘의 일로 내나 · 퀘스트 걸음을 다 된 것으로 넘기나): 유물을 다 모았으면 뽑기는 못 한다
        // 설계 64: 파기 걸음은 그 곳(area)에 팔 칸이 남아 있어야 한다. 먼저 다 파서 없으면 바로 된 것으로(「마당 파기」가 남은 칸보다 많아 막히던 것, 2026-10-28 플레이)
        public static bool IsPossible(string kind, Mall mall, string area = null)
        {
            if (kind == k_Dig && area != null)
            {
                WombatArea at = mall.Areas.FirstOrDefault(a => a.Id == area);
                return at == null || at.Things.Any(thing => thing is DigInteractable || thing is DamInteractable);
            }

            return kind != k_Draw || !mall.Bakery.Wallet.Relics.Complete;
        }

        // 「가기」가 데려갈 사물로 알맞나: 갈기는 안 간 밭, 심기 · 작물 열기는 빈 밭(밭 시트), 거두기는 심은 밭,
        // 다리 자리는 그 걸음의 섬(param) 것(2026-10-09 리뷰: 「바위 뚫기」가 반대쪽 바위로 데려갔다)
        public static bool Suits(string kind, string param, Interactable thing)
        {
            switch (thing)
            {
                case BridgeInteractable bridge:
                    return param == null || bridge.Island.Id == param;
                // 설계 64: 주머니 파기 걸음은 그 주머니로 가는 칸만 가리킨다
                case DigInteractable dig when kind == k_Dig && param != null:
                    return dig.Area is PlazaArea plaza && plaza.OnWayTo(param, dig.Cell);
                // 설계 65: 굴길 줄은 둑을 터야 열린다
                case DamInteractable dam:
                    return kind == k_Dig && (param == null || ((PlazaArea)dam.Area).DamOnWayTo(param));
                // 설계 59: 광장 문은 가게마다 하나(빵집 · 횟집 · 낚시터)
                case HomeInteractable home:
                    return home.Index == (home.Village.Count == VillageArea.k_Lots && !home.Village.Connected
                        ? HomeInteractable.k_Tunnel : home.Village.Count);
                case ShopGateInteractable gate:
                    return param == null || gate.Shop.Id == param;
                case PlotInteractable plot:
                    switch (kind)
                    {
                        case k_Till:
                            return !plot.IsTilled;
                        case k_Plant:
                        case k_Unlock:
                            return plot.IsTilled && plot.IsEmpty;
                        case k_Harvest:
                            return !plot.IsEmpty;
                        default:
                            return true;
                    }
                default:
                    return true;
            }
        }

        private static FishingIslandTable Island(string id, Mall mall)
        {
            return mall.Bakery.Tables.GetAll<FishingIslandTable>().FirstOrDefault(island => island.Id == id);
        }
    }
}
