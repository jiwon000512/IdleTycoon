using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ZooTycoon.Core;

namespace Balance
{
    // dotnet run -c Release --project Tools/Balance -- chapter Tools/Balance/bin/chapter 1 20 [0.8 또는 0.2]
    // 빠른 입력은 별도 폴더에 저장한다. 같은 씨앗도 새 게임부터 다시 진행한다.
    // 경과는 Sim.Run → Mall.Tick. 직접은 계산만, 자동화는 첫 점원 판매 직후 농장과 첫 오븐까지 맡긴다.
    internal sealed class ChapterBot
    {
        private const int k_MaxFieldSteps = 512;

        private readonly Sim m_sim;
        private readonly List<object> m_trace = new List<object>();
        private readonly BreadTable m_loaf;
        private readonly BreadTable m_croissant;
        private readonly bool m_auto;
        private readonly bool m_bran;
        private readonly bool m_delegate;
        private readonly bool m_fix;
        private readonly int m_picnicRolls;
        private readonly bool m_cloudPacks;
        private readonly int m_answers;
        private readonly double m_tap;
        private readonly double m_start;
        private readonly List<object> m_shortfalls = new List<object>();
        private readonly List<object> m_stages = new List<object>();
        private readonly List<object> m_jobs = new List<object>();
        private readonly List<object> m_orders = new List<object>();
        private readonly List<object> m_millExits = new List<object>();
        private int m_owner;
        private int m_clerk;
        private int m_windowBatches;
        private int m_windowStock;
        private double m_wrapPayment;
        private int m_picnicSales;
        private int m_picnicPackTaps;
        private int m_fieldTaps;
        private bool m_crossedFieldPath;
        private bool m_enteredField;
        private int m_firstCount;
        private double m_firstPay;
        private int m_picnicLoafBatches;
        private int m_picnicRollBatches;
        private double m_shipping;
        private double m_homes;
        private double m_expansion;
        private double m_plaza;
        private double m_firstWages;
        private int m_taps;
        private double m_walk;
        private double m_input;
        private double m_wait;
        private double m_travelWait;
        private double m_story;
        private double m_excluded;
        private double m_millWalk;
        private double m_millInput;
        private double m_millTotalWalk;
        private double m_millTotalInput;
        private double m_marketWalk;
        private double m_marketInput;
        private double m_marketWait;
        private int m_unpaid;
        private double m_lowReserve = double.PositiveInfinity;
        private double m_emptySeconds;
        private double m_wheatSeconds;
        private double m_gaveUp;
        private double m_yielding;
        private double m_quests;
        private double m_letters;
        private string m_action;
        private (double time, double walk, double input, double wait, double story, int taps, double excluded,
            double mill, double millTotal, double travelWait) m_previous;
        private (double walk, double input, int taps)? m_evaluation;

        private Mall Mall => m_sim.Mall;
        private BakeryChapter Chapter => Mall.Chapter;
        private BakeryArea Shop => m_sim.Bakery;
        private FarmArea Farm => m_sim.Farm;
        private QuestLog Quests => Mall.Quests;
        private double Coins => m_sim.State.Coins;
        private int Stars => m_sim.State.Stars.Count(Shop.Id);
        private Vector2 Position => m_sim.Wombat.Mover.Position;

        private ChapterBot(int seed, bool auto, double tap)
        {
            m_auto = auto;
            m_tap = tap;
            // 같은 씨앗은 같은 선택. 1~20은 답 8종을 2~3번, 가루×배송을 5번씩, 1~32는 전 조합 한 번씩.
            int index = (seed - 1) & 31;
            int pair = (index & 3) ^ new[] { 0, 3, 1, 2 }[index >> 3];
            m_bran = (pair & 1) == 0;
            m_delegate = (pair & 2) == 0;
            m_fix = ((index ^ (index >> 1) ^ (index >> 3)) & 1) != 0;
            // 첫 16판은 가루×배송마다 메뉴×포장을 한 번씩, 20판은 메뉴×포장을 다섯 번씩 고른다.
            int picnic = pair ^ ((index >> 2) & 3);
            m_cloudPacks = (picnic & 2) != 0;
            m_answers = index & 7;
            if (index >= 16 && (index % 4 == 1 || index % 4 == 2)) m_answers ^= 4;
            m_sim = new Sim(seed, start: new DateTime(2026, 12, 29, 9, 0, 0));
            m_loaf = m_sim.Tables.Get<BreadTable>("b01");
            m_croissant = m_sim.Tables.Get<BreadTable>("b02");
            m_sim.Bus.Subscribe<Events.BakeryVisitorPaid>(Bus_Paid);
            m_sim.Bus.Subscribe<Events.ClerkFired>(e =>
            {
                if (e.Reason == FireReason.Unpaid) m_unpaid++;
            });
            m_sim.Bus.Subscribe<Events.BakeStarted>(e =>
            {
                if (Chapter.Stage == 4 && e.Bread == m_loaf) m_windowBatches++;
                if (Chapter.Shipped == 0 && Chapter.Done("team"))
                {
                    if (e.Bread == m_loaf) m_picnicLoafBatches++;
                    if (e.Bread == m_croissant) m_picnicRollBatches++;
                }
            });
            m_sim.Bus.Subscribe<Events.Stocked>(e =>
            {
                if (Chapter.Stage == 4 && m_windowBatches > 0 && e.Bread == m_loaf) m_windowStock += e.Count;
            });
            Mall.StartNew();
            m_picnicRolls = Chapter.BagSize * ((picnic & 1) == 0 ? 1 : 2);
            m_start = Coins;
        }

        public static object Run(int first, int count, double tap = Sim.Tap)
        {
            if (count < 1 || (tap != Sim.Tap && tap != 0.2))
                throw new ArgumentException("chapter [출력 폴더] [첫 씨앗] [개수 ≥ 1] [0.8 또는 0.2]");
            return new[] { false, true }.SelectMany(auto => Enumerable.Range(first, count)
                .Select(seed => new ChapterBot(seed, auto, tap).Play(seed))).ToList();
        }

        private object Play(int seed)
        {
            string blocked = null;
            try
            {
                Mark("새 게임");
                Open();
                FirstSales();
                if (m_auto)
                {
                    Hire(Farm, Farm.Barn, NeighborStories.k_Moss);
                    Hire(Shop, Shop.Ovens[0], NeighborStories.k_Pebble);
                }
                FirstStar();
                while (Chapter.Stage == 4) Errand();
                Accept();
                SolveWork();
                Expand();
                while (Chapter.Stage == 6 || Chapter.Stage == 7) Errand();
                SolveWork();
                Invite();
                Check(Chapter.Stage == 9 && Mall.Stories.DewInvited, "초대 미완료");
                Check(Chapter.Repaired && Chapter.Sifted && Chapter.Bran == m_bran, "물레 수리 또는 가루 선택 불일치");
                Check(Chapter.Delegated == m_delegate, "마지막 운반 선택 불일치");
                Check(Chapter.Done("seat") && Chapter.Done("tools") && Chapter.Done("guide") && Answers == m_answers,
                    "세 단골 대답 누락");
                Check(Chapter.WheelDone && Chapter.AwningDone, "두 일행 인계 누락");
                Check(Chapter.RestoredField && Chapter.Done("grind") && Chapter.SpecialBags,
                    "밀밭 복구·제분·맞춤빵 미완료");
                Check(Chapter.Done("launch") && Chapter.Done("land") && MarketActive > 0, "장터 왕복 누락");
                Check(Chapter.ChoseOther("fix") == m_fix, "반죽 조정 선택 불일치");
                foreach (MillWorkData job in Mall.Village.Config.MillOrder.Work)
                {
                    bool required = job.Group != (m_delegate ? "slope" : "sort");
                    Check(Chapter.Done(job.Id) == required, "작업 경로 확인 " + job.Id);
                }
                Check(Math.Abs(Active + m_wait + m_story + m_excluded - m_sim.Time) < 0.001, "시간 합계 불일치");
                Check(Math.Abs(m_taps * m_tap - m_input) < 0.001, "입력 합계 불일치");
                Check(m_stages.Count == 8 && Math.Abs(m_previous.time - m_sim.Time) < 0.001, "장면 합계 불일치");
                Check(m_unpaid == 0, "급여 미지급에 따른 직원 이탈");
                Check(Chapter.Friends == Chapter.RegularTarget && Chapter.Shipped == Chapter.Total && Chapter.Packed == 0,
                    "단골 또는 인계 수량 불일치");
                Check(Chapter.PicnicRolls == m_picnicRolls && Chapter.CloudPacks == m_cloudPacks,
                    "첫 단체 주문 메뉴 또는 포장 담당 불일치");
                Check(Chapter.PicnicSale && m_picnicSales > 0 && m_firstCount == Mall.Village.Config.MillOrder.LoafLoad,
                    "역할 선택 뒤 매장 결제 또는 첫 배송 누락");
                Check(m_shipping == BaseShipping + Chapter.PicnicRolls * (m_croissant.Price - m_loaf.Price),
                    "첫 상자 구성에 따른 납품 대금 불일치");
                List<StallTicketData> tickets = Mall.Village.Config.MillOrder.Tickets;
                Check(Chapter.Done("service") && Chapter.OrdersServed == m_orders.Count &&
                    m_orders.Count == tickets.Count && Chapter.StallCoins == tickets.Sum(t => t.Pay), "노점 주문 정산 불일치");
                Check(Math.Abs(Balance - Coins) < 0.001, "지갑 차이 " + (Coins - Balance));
                Mark("이슬 수령");
            }
            catch (Exception ex)
            {
                // 한 판이 중단돼도 그 판과 나머지 씨앗의 기록을 모두 남긴다.
                blocked = ex is InvalidOperationException ? ex.Message : ex.ToString();
                Mark("중단");
                if (Chapter.Stage <= 8) FinishStage(Chapter.Stage);
                Environment.ExitCode = 1;
            }

            string mode = m_auto ? "자동화" : "직접";
            Console.WriteLine($"{mode} {seed} · 장면 {Chapter.Stage} · 경과 {m_sim.Time:F2}초 · 활동 {Active:F2}초 · 제분소 {MillActive:F2}초 · " +
                $"제분소 전체 {MillTotalActive:F2}초 · " +
                $"판매 {m_owner + m_clerk} · 첫 상자 크루아상 {Chapter.PicnicRolls}개 · {(Chapter.CloudPacks ? "구름" : "내가")} 포장 · " +
                $"포장 {m_picnicPackTaps}탭 · 납품 {Chapter.Shipped}개 {m_shipping:F0}코인 · 단골 {Chapter.Friends} · " +
                $"노점 주문 {Chapter.OrdersServed}건 {Chapter.StallCoins:F0}코인 · 잔액 {Coins:F0}" +
                (blocked == null ? "" : $" · {m_action} 중단 {blocked}"));
            return new
            {
                seed, mode, blocked, action = m_action, stage = Chapter.Stage,
                gameSeconds = Round(m_sim.Time), active = Round(Active), stages = m_stages,
                tapSeconds = m_tap, excluded = Round(m_excluded), unpaid = m_unpaid,
                mill = new { active = Round(MillActive), walk = Round(m_millWalk), input = Round(m_millInput) },
                millTotal = new { active = Round(MillTotalActive), walk = Round(m_millTotalWalk), input = Round(m_millTotalInput) },
                market = new
                {
                    active = Round(MarketActive), walk = Round(m_marketWalk), input = Round(m_marketInput),
                    wait = Round(m_marketWait), gameSeconds = Round(MarketActive + m_marketWait)
                },
                millExits = m_millExits, fieldTaps = m_fieldTaps,
                crossedFieldPath = m_crossedFieldPath, enteredField = m_enteredField,
                whiteLeft = Chapter.Sacks(false), redLeft = Chapter.Sacks(true), finishStep = Chapter.FinishStep,
                plan = new { answers = m_answers, bran = m_bran, delegated = m_delegate, fix = m_fix,
                    picnicRolls = m_picnicRolls, cloudPacks = m_cloudPacks },
                answers = Answers, delegated = Chapter.Delegated, fix = Chapter.ChoseOther("fix"), work = m_jobs,
                walk = Round(m_walk), input = Round(m_input), taps = m_taps, decision = 0d,
                wait = Round(m_wait), story = Round(m_story), flour = Flour,
                travelWait = Round(m_travelWait), standby = Round(m_wait - m_travelWait),
                windowBatches = m_windowBatches, windowStock = m_windowStock, wrapPayment = m_wrapPayment,
                picnicRolls = Chapter.PicnicRolls, cloudPacks = Chapter.CloudPacks, picnicSale = Chapter.PicnicSale,
                picnicSales = m_picnicSales, firstCount = m_firstCount, firstPay = m_firstPay,
                picnicPackTaps = m_picnicPackTaps, bagSize = Chapter.BagSize,
                picnicLoafBatches = m_picnicLoafBatches, picnicRollBatches = m_picnicRollBatches,
                loafPrice = m_loaf.Price, rollPrice = m_croissant.Price, baseShipping = BaseShipping,
                start = m_start, plaza = m_plaza, homes = m_homes, expansion = m_expansion,
                owner = m_owner, clerk = m_clerk, sales = m_sim["bakery"], tips = m_sim["tips"],
                firstWages = m_firstWages, wages = m_sim["wages"], quests = m_quests, letters = m_letters,
                automaticRewards = m_sim["reward"] - m_quests - m_letters, wholesale = Mall.Delivery.Revenue,
                orders = m_orders, ordersServed = Chapter.OrdersServed, stallCoins = Chapter.StallCoins,
                shipping = m_shipping, coins = Coins, difference = Round(Coins - Balance), shortfalls = m_shortfalls,
                shipped = Chapter.Shipped, friends = Chapter.Friends, stamp = Mall.Stories.Bread,
                failed = m_sim["evalFail"], trace = m_trace
            };
        }

        private double BaseShipping => Chapter.Halfway * m_loaf.Price + (Chapter.Total - Chapter.Halfway) * m_croissant.Price
            + Mall.Village.Config.MillOrder.Bonus;

        private double Balance => m_start + m_sim["bakery"] + m_sim["tips"] + Mall.Delivery.Revenue
            + m_sim["reward"] + m_shipping + Chapter.StallCoins
            - m_plaza - m_homes - m_expansion - m_firstWages - m_sim["wages"];

        private string Flour => !Chapter.Sifted ? null : Chapter.Bran ? "거친 가루" : "고운 가루";
        private double Active => m_walk + m_input;
        private double MillActive => m_millWalk + m_millInput;
        private double MillTotalActive => m_millTotalWalk + m_millTotalInput;
        private double MarketActive => m_marketWalk + m_marketInput;
        private int Answers => (Chapter.ChoseOther("seat") ? 1 : 0) | (Chapter.ChoseOther("tools") ? 2 : 0)
            | (Chapter.ChoseOther("guide") ? 4 : 0);

        private static double Round(double value) => Math.Round(value, 2);

        // 틱이 시작된 장면에 시간을 더한다. 버튼으로 즉시 바뀐 장면도 같은 시계로 끊는다.
        private void FinishStage(int stage)
        {
            double elapsed = m_sim.Time - m_previous.time;
            double waiting = m_wait - m_previous.wait;
            double travelWait = m_travelWait - m_previous.travelWait;
            double active = Active - m_previous.walk - m_previous.input;
            double market = stage == 7 ? MarketActive : 0;
            m_stages.Add(new
            {
                stage, at = Round(m_sim.Time), gameSeconds = Round(elapsed),
                active = Round(active), market = Round(market), nonMarketActive = Round(active - market),
                excluded = Round(m_excluded - m_previous.excluded), mill = Round(MillActive - m_previous.mill),
                millTotal = Round(MillTotalActive - m_previous.millTotal),
                minAfterWages = double.IsPositiveInfinity(m_lowReserve) ? (double?)null : Round(m_lowReserve),
                emptyShelfSeconds = Round(m_emptySeconds), wheatShortSeconds = Round(m_wheatSeconds),
                gaveUp = m_sim["gaveUp"] - m_gaveUp,
                walk = Round(m_walk - m_previous.walk), input = Round(m_input - m_previous.input),
                taps = m_taps - m_previous.taps, decision = 0d,
                travelWait = Round(travelWait), standby = Round(waiting - travelWait),
                story = Round(m_story - m_previous.story), wait = Round(waiting), coins = Coins
            });
            m_previous = (m_sim.Time, m_walk, m_input, m_wait, m_story, m_taps, m_excluded, MillActive, MillTotalActive, m_travelWait);
            m_lowReserve = double.PositiveInfinity;
            m_emptySeconds = m_wheatSeconds = 0;
            m_gaveUp = m_sim["gaveUp"];
        }

        private void Mark(string name)
        {
            Clerk baker = Shop.Ovens.Count == 0 ? null : Shop.ClerkOf(Shop.Ovens[0]);
            m_trace.Add(new
            {
                at = Round(m_sim.Time), name, area = Mall.Active.Id, quest = Quests.Current?.Id,
                coins = Coins, wheat = m_sim.State.Count("wheat"), owner = m_owner, clerk = m_clerk,
                stage = Chapter.Stage, task = Chapter.Task.ToString(), workId = Chapter.WorkId, Chapter.Sold, Chapter.Loaves,
                Chapter.QueueSeen, Chapter.ClerkSale, Chapter.CroissantSold, Chapter.BothDisplayed,
                Chapter.Packed, Chapter.Shipped, Chapter.Friends, Chapter.Reserving, Chapter.OrdersServed, Chapter.StallCoins,
                Chapter.PicnicRolls, Chapter.CloudPacks, Chapter.PicnicSale, Chapter.NeedsSale,
                product = Chapter.Task == BakeryTask.Pack ? Chapter.Product : null,
                Chapter.Repaired, Chapter.WrapPaid, Chapter.Sifted, flour = Flour,
                windowBatches = m_windowBatches, windowStock = m_windowStock,
                salesLeft = Math.Max(0, Chapter.SaleTarget - Chapter.Sold),
                packLeft = Chapter.Task == BakeryTask.Pack ? Chapter.Need - Chapter.Packed : 0,
                shipLeft = Chapter.Total - Chapter.Shipped, friendsLeft = Chapter.RegularTarget - Chapter.Friends,
                queue = Shop.Counter.Queue.Count, hires = Mall.Payroll.Clerks.Count(),
                paydayIn = Round(Mall.Payroll.UntilPayday), afterWages = Coins - Mall.Payroll.Clerks.Sum(c => c.Wage),
                unpaid = m_unpaid, excluded = Round(m_excluded), mill = Round(MillActive),
                millTotal = Round(MillTotalActive),
                plots = Chapter.Farmland, ovens = Shop.Ovens.Count, shelves = Shop.Shelves.Count,
                stock = Shop.StockOf(m_loaf), pastry = Shop.StockOf(m_croissant), stars = Stars,
                hands = m_sim.Wombat.Worker.Hands.Count, ready = Shop.Ovens.Sum(o => o.Ready),
                bakerHands = baker?.Worker.Hands.Count, bakerIdle = baker?.Idle.ToString(),
                bakerYielding = baker?.Yielding, bakerPosition = baker?.Position.ToString(), position = Position.ToString(),
                headYielding = Shop.Counter.Queue.FirstOrDefault()?.Yielding, counterIdle = Shop.ClerkOf(Shop.Counter)?.Idle.ToString(), poops = Shop.Poops.Count,
                walk = Round(m_walk), input = Round(m_input), taps = m_taps, wait = Round(m_wait), story = Round(m_story)
            });
        }

        private void Bus_Paid(Events.BakeryVisitorPaid e)
        {
            int n = e.Visitor.Quantity;
            if (Chapter.Shipped == 0 && Chapter.Done("team")) m_picnicSales++;
            if (Shop.ClerkOf(Shop.Counter)?.Working == true) m_clerk += n;
            else m_owner += n;
            if (Chapter.Stage == 4 && Chapter.Window && Chapter.WrapPaid && e.Visitor.Customer == 1 && e.Visitor.Bread == m_loaf)
                m_wrapPayment = e.Coins;
        }

        // 판단은 즉시 끝난다. 사람의 판단 시간은 추정해 더하지 않는다.
        private enum Activity { Tap, Travel, Wait, Story, Detour }

        // 모든 경로에서 한 틱을 한 번만 센다. 누르면서 걸으면 입력, 출입 순간의 좌표 교체는 이동 대기다.
        private void CountTick(Activity activity, bool moved)
        {
            if (activity == Activity.Story) m_story += Sim.Dt;
            else if (activity == Activity.Tap) m_input += Sim.Dt;
            else if (activity == Activity.Detour && moved) m_excluded += Sim.Dt;
            else if (moved) m_walk += Sim.Dt;
            else
            {
                m_wait += Sim.Dt;
                if (activity == Activity.Travel || activity == Activity.Detour) m_travelWait += Sim.Dt;
            }
        }

        // 손님 이탈 사유는 품절 외에도 있으므로 진열 0초, 재료 부족 시간과 나눠 기록한다.
        private void SampleEconomy()
        {
            int payroll = 0;
            foreach (Clerk clerk in Mall.Payroll.Clerks) payroll += clerk.Wage;
            if (payroll > 0) m_lowReserve = Math.Min(m_lowReserve, Coins - payroll);
            if (!Shop.GateOpen) return;
            if (Shop.StockOf(m_loaf) + Shop.StockOf(m_croissant) == 0) m_emptySeconds += Sim.Dt;
            BreadTable bread = Chapter.Reserving ? m_sim.Tables.Get<BreadTable>(Chapter.Product)
                : Shop.UnlockedBreads.Contains(m_croissant) && Shop.StockOf(m_croissant) == 0 ? m_croissant : m_loaf;
            if (!m_sim.State.Has(bread.Ingredients)) m_wheatSeconds += Sim.Dt;
        }

        // 급여나 매출은 그대로 둔다. 실패한 시도와 길을 잘못 든 구간의 동작만 활동에서 뺀다.
        private void ExcludeSince((double walk, double input, int taps) start)
        {
            m_excluded += Active - start.walk - start.input;
            (m_walk, m_input, m_taps) = start;
        }

        private void Step(IEnumerable<int> ticks, Activity activity)
        {
            foreach (int _ in ticks)
            {
                // 안내 이동은 조이스틱 입력이 없으므로 매 틱 실제 위치와 장소를 비교한다.
                Vector2 before = Position;
                WombatArea area = Mall.Active;
                int stage = Chapter.Stage, sold = Chapter.Sold, stars = Stars, owner = m_owner, loaves = Chapter.Loaves;
                int friends = Chapter.Friends, packed = Chapter.Packed, windowStock = m_windowStock;
                bool queue = Chapter.QueueSeen, clerk = Chapter.ClerkSale, both = Chapter.BothDisplayed;
                bool croissant = Chapter.CroissantSold, wrapped = Chapter.WrapPaid;
                int picnicSales = m_picnicSales;
                double reward = m_sim["reward"], failed = m_sim["evalFail"], wages = m_sim["wages"];
                string quest = Quests.Current?.Id;
                SampleEconomy();
                m_sim.Run(Sim.Dt);
                // 경로는 Core에 맡기고, 동쪽 통로를 거쳐 실제 밭까지 걸어 들어갔는지만 기록한다.
                if (m_action == "irrigate" && Mall.Active == Mall.Mill && activity == Activity.Travel)
                {
                    m_crossedFieldPath |= Position.X is >= 3.375f and <= 6.75f && Position.Y is >= -14f and <= -9.2f;
                    m_enteredField |= m_crossedFieldPath && Position.X is >= 7.38f and <= 11.38f && Position.Y is >= -14.06f and <= -9.54f;
                }
                m_yielding = Mall.Active == Shop && Position == before && Shop.Clerks.Any(c => c.Yielding)
                    ? m_yielding + Sim.Dt : 0;
                CountTick(activity, area == Mall.Active && Position != before && m_sim.Wombat.Walked > 0);

                if (!queue && Chapter.QueueSeen) Mark("줄 확인");
                if (owner == 0 && m_owner > 0) Mark("첫 직접 계산");
                if (loaves < Chapter.FirstTarget && Chapter.Loaves >= Chapter.FirstTarget) Mark("식빵 " + Chapter.FirstTarget + "개");
                if (!clerk && Chapter.ClerkSale) Mark("첫 점원 계산");
                if (sold < Chapter.SaleTarget && Chapter.Sold >= Chapter.SaleTarget) Mark("판매 " + Chapter.SaleTarget + "개");
                if (stars == 0 && Stars > 0) Mark("첫 별");
                if (failed != m_sim["evalFail"])
                {
                    if (m_evaluation.HasValue) ExcludeSince(m_evaluation.Value);
                    m_evaluation = null;
                    Mark("평가 실패");
                }
                Check(m_unpaid == 0, "급여 미지급에 따른 직원 이탈");
                if (reward != m_sim["reward"]) Mark(quest + " 자동 보상 +" + (m_sim["reward"] - reward));
                if (wages != m_sim["wages"]) Mark("급여 -" + (m_sim["wages"] - wages));
                if (!both && Chapter.BothDisplayed) Mark("두 빵 동시 진열");
                if (!croissant && Chapter.CroissantSold) Mark("첫 크루아상 판매");
                if (windowStock == 0 && m_windowStock > 0) Mark("창구 식빵 진열");
                if (!wrapped && Chapter.WrapPaid) Mark("모눈 포장 빵 결제");
                if (picnicSales == 0 && m_picnicSales > 0) Mark("역할 선택 뒤 첫 매장 결제");
                if (friends != Chapter.Friends) Mark("단골 " + Chapter.Friends);
                if (packed != Chapter.Packed) Mark("예약 포장 " + Chapter.Packed);
                if (stage != Chapter.Stage)
                {
                    FinishStage(stage);
                    Mark("장면 " + Chapter.Stage);
                }
                Check(m_sim.Time < 7200, "진행 제한 시간 초과");
            }
        }

        private void Tap()
        {
            m_taps++;
            Chapter.RecordInput();
            Step(m_sim.Wait(m_tap), Activity.Tap);
        }

        private void Wait() => Step(m_sim.Wait(Sim.Dt), Activity.Wait);

        private void Go(WombatArea area)
        {
            if (Mall.Active == area) return;
            if (Mall.Active == Mall.Mill)
            {
                MillArea mill = Mall.Mill;
                float fromY = Position.Y, midpoint = (mill.Gate.Y + mill.Shortcut.Y) / 2f;
                bool open = mill.ShortcutOpen, shortcut = open && fromY < midpoint;
                double walk = m_walk, wait = m_wait;
                // 부두에서 올라올 때는 중앙길로 먼저 출구 높이에 이른 뒤 왼쪽 통과 띠로 들어간다.
                if (shortcut && fromY < mill.Shortcut.Y) Walk(new Vector2(mill.Gate.X, mill.Shortcut.Y));
                Step(shortcut ? m_sim.Pass(mill.Nav, mill.Shortcut, -1f) : m_sim.Pass(mill.Nav, mill.Gate), Activity.Travel);
                Check(Mall.Active == Mall.Plaza, $"제분소 출구 통과 실패 {Position}");
                bool atBakery = Vector2.DistanceSquared(Position, Mall.Plaza.BakeryDoor.Floor)
                    < Vector2.DistanceSquared(Position, Chapter.Entry);
                m_millExits.Add(new
                {
                    stage = Chapter.Stage, fromY, midpoint, open, shortcut, atBakery,
                    at = Round(m_sim.Time), walk = Round(m_walk - walk), wait = Round(m_wait - wait)
                });
                Check(atBakery == shortcut, $"제분소 귀환 위치 확인 {Position}");
                Mark(shortcut ? "제분소 지름길 귀환" : "제분소 정문 귀환");
            }
            if (area == Mall.Mill)
            {
                Go(Mall.Plaza);
                Step(m_sim.Pass(Nav, Chapter.Entry), Activity.Travel);
            }
            else if (Mall.Active != area) Step(m_sim.GoTo(area.Id), Activity.Travel);
            Check(Mall.Active == area, $"이동 실패 {Mall.Active.Id} {Position} → {area.Id}");
        }

        private BurrowNav Nav => Mall.Active == Mall.Mill ? Mall.Mill.Nav : m_sim.NavOf(Mall.Active);

        private void Walk(Vector2 point) => Step(m_sim.Walk(Nav, point), Activity.Travel);

        private void Approach(Vector2 point, float range)
        {
            Walk(Sim.StandNear(Nav, point, range, Array.Empty<Vector2>()));
        }

        private static void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }

        private void Collect()
        {
            while (Quests.IsDone)
            {
                string id = Quests.Current.Id;
                Tap();
                if (Quests.Current?.Id != id) continue;
                double before = Coins;
                Check(Quests.TryClaim(), "안내 수령 실패 " + id);
                m_quests += Coins - before;
                Mark(id + " 보상 +" + (Coins - before));
            }
            foreach (Letter letter in Mall.Mailbox.Unread.Where(l => l.Row.Id != LetterTable.k_MillOrder && l.Clerk == null).ToList())
            {
                Tap();
                double before = Coins;
                Check(Mall.Mailbox.TryRead(letter), "편지 읽기 실패 " + letter.Row.Id);
                m_letters += Coins - before;
                Mark(letter.Row.Id + " 편지 +" + (Coins - before));
            }
        }

        private void Open()
        {
            while (!Shop.GateOpen)
            {
                Collect();
                if (Quests.IsDone) continue;
                QuestTable row = Quests.Current;
                m_action = row.Id;
                switch (row.Kind)
                {
                    case GoalCounter.k_Plant:
                    case GoalCounter.k_Harvest:
                        Grow();
                        continue;
                    case GoalCounter.k_Visit:
                        Go(Farm);
                        break;
                    case GoalCounter.k_Dig:
                        DigPlaza();
                        break;
                    case GoalCounter.k_Open:
                        Go(Mall.Plaza);
                        ShopGateInteractable gate = Mall.Plaza.Gates.First(g => g.Shop == Shop);
                        Walk(gate.Floor);
                        Tap();
                        Check(Mall.Plaza.IsInRange(gate) && Mall.Plaza.TryChoose(ActionTable.k_OpenShop, gate, null), "개업 실패");
                        break;
                    default:
                        throw new InvalidOperationException("개업 안내 확인 " + row.Id);
                }
                Wait();
            }
            Mark("빵집 개업");
            Collect();
            Go(Shop);
        }

        // 기존 복합 동작 안의 누르기만 Tap으로 분리한다. 자동 수확이나 굽기 완료 대기는 입력이 아니다.
        private void DigPlaza()
        {
            PlazaArea plaza = Mall.Plaza;
            Go(plaza);
            Check(Quests.Go(), "광장 안내 실패");
            Interactable target = Mall.Guide.Pointed;
            Check(target is DigInteractable || target is DamInteractable, "광장 파기 대상 확인");
            Approach(target.GuidePoint(Position).Value, (float)target.Table.Range);
            Tap();
            double before = Coins;
            Check(plaza.Target == target && (target is DamInteractable
                ? plaza.TryInteract() : plaza.TryChoose(ActionTable.k_Dig, target, null)), "광장 파기 실패");
            m_plaza += before - Coins;
        }

        private void Grow()
        {
            Go(Farm);
            if (!Farm.Plots.Any(p => p.IsTilled && (p.IsRipe || p.IsEmpty)))
            {
                Wait();
                return;
            }
            while (true)
            {
                PlotInteractable next = Farm.Plots.Where(p => p.IsRipe || p.IsTilled && p.IsEmpty)
                    .OrderBy(p => p.DistanceTo(Position)).FirstOrDefault();
                if (next == null)
                {
                    if (Farm.Poops.Count == 0) return;
                    Clean(Farm);
                    continue;
                }
                Walk(Farm.Layout.Nav.Snap(Farm.Layout.Cells.CellCenter(next.Cell)));
                Wait();
                if (!next.IsEmpty) continue;
                Tap();
                Check(Farm.IsInRange(next) && Farm.TryChoose(ActionTable.k_Plant, next, m_sim.CropFor(Farm)), "밀 심기 실패");
            }
        }

        private void Clean(WombatArea area)
        {
            PoopInteractable nearest = area.Poops.OrderBy(p => Vector2.Distance(p.Position, Position)).First();
            Vector2 stand = nearest.Position;
            if (stand.Y > area.HoleFloor.Y && stand.Y - area.HoleFloor.Y < nearest.Table.Range)
                stand.Y = area.HoleFloor.Y;
            var start = (m_walk, m_input, m_taps);
            Walk(stand);
            // 설비를 돌아가다 출입구를 넘었으면 다시 들어와 바닥선에서 출발한다.
            if (Mall.Active != area)
            {
                Go(area);
                ExcludeSince(start);
                if (!area.IsInRange(nearest)) Walk(stand);
                Mark("청소 위치 재접근");
            }
            Tap();
            Check(Mall.Active == area && area.IsInRange(nearest) && area.TryDo(ActionTable.k_Clean, m_sim.Wombat.Worker, nearest),
                $"청소 실패 {nearest.Position} · 입구 {area.HoleFloor} · 목표 {stand} · 도착 {Mall.Active.Id} {Position}");
        }

        private void FirstSales()
        {
            m_action = "첫 계산과 식빵 판매";
            while (Chapter.Stage == 1)
            {
                if (Chapter.Task == BakeryTask.Work)
                {
                    SolveWork();
                    continue;
                }
                Collect();
                if (Shop.Counter.Queue.Count > 0)
                {
                    Go(Shop);
                    Walk(Shop.Counter.WorkerSpot);
                    Wait();
                }
                else Work();
            }

            m_action = "손님 줄";
            Collect();
            while (Quests.Hidden || !Chapter.QueueSeen)
            {
                Go(Shop);
                Walk(Sim.OvenSpot(Shop.Ovens[0]));
                if (Shop.StockOf(m_loaf) == 0 && !Chapter.QueueSeen) Work();
                else Wait();
            }
            Collect();
            Check(Quests.Current?.Param == CounterInteractable.k_Id, "계산대 안내 확인");
            m_action = "첫 집과 계산 고용";
            Hire(Shop, Shop.Counter, NeighborStories.k_Cloud);
            Collect();
            while (!Chapter.ClerkSale)
            {
                if (Shop.Counter.Queue.Count == 0 && Shop.StockOf(m_loaf) == 0) Work();
                else Wait();
            }
            SolveWork();
        }

        private void Work()
        {
            // 점원 목적지에 주인이 서 있으면 무한히 양보한다. 가게 안 입구로 비키는 시간은 활동에서 뺀다.
            if (m_yielding >= 1 && Vector2.Distance(Position, Shop.HoleFloor) > 0.2f)
            {
                Mark("점원 길 비우기");
                Step(m_sim.Walk(Nav, Shop.HoleFloor), Activity.Detour);
                return;
            }
            ClerkInteractable idle = Shop.Things.OfType<ClerkInteractable>().FirstOrDefault(c => c.Clerk.Idling);
            if (idle != null)
            {
                Go(Shop);
                Walk(idle.Clerk.Position);
                Tap();
                if (Shop.IsInRange(idle) && Shop.TryDo(ActionTable.k_Wake, m_sim.Wombat.Worker, idle)) Mark("점원 깨움");
                return;
            }
            bool two = Shop.UnlockedBreads.Contains(m_croissant);
            if (!Shop.Evaluation.Running && Farm.ClerkOf(Farm.Barn) == null &&
                Shop.Ovens.All(o => o.IsEmpty) && m_sim.Wombat.Worker.Hands.Count == 0 &&
                !m_sim.State.Has(two ? m_croissant.Ingredients : m_loaf.Ingredients))
            {
                Grow();
                return;
            }
            Go(Shop);
            if (two && Shop.Poops.Count == 0 && StockBoth()) return;
            if (Shop.ClerkOf(Shop.Counter) != null && Shop.Ovens.All(o => !o.IsEmpty && o.Ready == 0)
                && m_sim.Wombat.Worker.Hands.Count == 0 && Shop.Poops.Count == 0)
            {
                Wait();
                return;
            }
            bool did = (!two || Shop.Poops.Count > 0) && BakeryChore();
            if (!did && Shop.Counter.Queue.Count > 0 && Shop.ClerkOf(Shop.Counter)?.Working == false)
                Walk(Shop.Counter.WorkerSpot);
            Wait();
        }

        private bool BakeryChore()
        {
            Hands hands = m_sim.Wombat.Worker.Hands;
            ShelfInteractable shelf = hands.Count > 0 ? m_sim.FillTarget(hands.Bread) : null;
            if (shelf != null)
            {
                Walk(Sim.ShelfStand(Shop.Layout.WombatNav, shelf));
                Wait();
                return true;
            }
            if (Shop.Poops.Count > 0)
            {
                Clean(Shop);
                return true;
            }
            OvenInteractable ready = Shop.Ovens.FirstOrDefault(o => Shop.ClerkOf(o) == null &&
                o.Ready > 0 && hands.SpaceFor(o.Bread) > 0 && m_sim.FillTarget(o.Bread) != null);
            if (ready != null)
            {
                Walk(Sim.OvenSpot(ready));
                Wait();
                return true;
            }
            OvenInteractable empty = Shop.Ovens.FirstOrDefault(o => Shop.ClerkOf(o) == null && o.IsEmpty);
            BreadTable want = empty == null ? null : m_sim.Wanted();
            if (want != null)
            {
                Walk(Sim.OvenSpot(empty));
                Tap();
                Check(Shop.IsInRange(empty) && Shop.TryChoose(ActionTable.k_Bake, empty, want.Id), "식빵 굽기 실패");
                return true;
            }
            if (Shop.ClerkOf(Shop.Counter) != null || Shop.Counter.Queue.Count == 0) return false;
            Walk(Shop.Counter.WorkerSpot);
            Step(m_sim.Wait(0.5), Activity.Wait);
            return true;
        }

        private bool StockBoth()
        {
            // 식빵이 진열대 두 곳을 채우면 다른 빵을 놓을 수 없다. 빈 진열대는 빠진 빵에 남긴다.
            if (m_auto && Shop.Shelves.All(s => s.Stock > 0))
            {
                Clerk baker = Shop.ClerkOf(Shop.Ovens[0]);
                // 마지막 단골을 부를 때도 한 종류로 두 진열대가 차면 점원이 빈 칸을 다시 채우기 전에 전환한다.
                string missing = Chapter.Reserving && Chapter.Stock == 0 ? Chapter.Product
                    : Chapter.Task != BakeryTask.Call ? null
                    : Shop.StockOf(m_croissant) == 0 ? m_croissant.Id : Shop.StockOf(m_loaf) == 0 ? m_loaf.Id : null;
                if (missing != null && baker != null && baker.Product != missing)
                {
                    Tap();
                    if ((Chapter.Task == BakeryTask.Call || Chapter.Reserving && Chapter.Product == missing)
                        && baker.TrySetProduct(missing)) Mark("진열대 만석 · " + missing + " 전환");
                    return true;
                }
            }
            Hands hands = m_sim.Wombat.Worker.Hands;
            BurrowNav nav = Shop.Layout.WombatNav;
            if (hands.Count > 0)
            {
                ShelfInteractable target = m_sim.FillTarget(hands.Bread);
                if (target == null || target.Bread == null && Shop.StockOf(hands.Bread) > 0) return false;
                Walk(Sim.ShelfStand(nav, target));
                Wait();
                return true;
            }

            BreadTable first = Chapter.Reserving ? m_sim.Tables.Get<BreadTable>(Chapter.Product)
                : Shop.StockOf(m_croissant) == 0 ? m_croissant : m_loaf;
            BreadTable second = first == m_loaf ? m_croissant : m_loaf;
            foreach (BreadTable bread in new[] { first, second })
            {
                if (Shop.Shelves.All(s => s.Bread == bread)) continue;
                ShelfInteractable shelf = m_sim.FillTarget(bread);
                if (shelf == null || shelf.Bread == null && Shop.StockOf(bread) > 0) continue;
                OvenInteractable oven = Shop.Ovens.FirstOrDefault(o => Shop.ClerkOf(o) == null && o.Bread == bread && o.Ready > 0);
                if (oven != null)
                {
                    Walk(Sim.OvenSpot(oven));
                    Wait();
                    return true;
                }
                if (Shop.Ovens.Any(o => o.Bread == bread || Shop.ClerkOf(o)?.Product == bread.Id) ||
                    !m_sim.State.Has(bread.Ingredients) || shelf.Stock >= bread.BatchSize) continue;
                oven = Shop.Ovens.FirstOrDefault(o => Shop.ClerkOf(o) == null && o.IsEmpty);
                if (oven == null) continue;
                Walk(Sim.OvenSpot(oven));
                Tap();
                Check(Shop.IsInRange(oven) && Shop.TryChoose(ActionTable.k_Bake, oven, bread.Id), "굽기 실패 " + bread.Id);
                return true;
            }
            return false;
        }

        private void FirstStar()
        {
            SolveWork();
            m_action = "평가 준비";
            while (Chapter.Stage == 3)
            {
                if (Stars == 0 && Shop.Evaluation.CanStart && Shop.StockOf(m_loaf) >= m_loaf.BatchSize - 1)
                {
                    m_evaluation = (m_walk, m_input, m_taps);
                    Go(Shop);
                    StarConfigTable config = Shop.Evaluation.Config;
                    Approach(new Vector2((float)config.BoardX, (float)config.BoardY), 0.8f);
                    Tap();
                    Check(Shop.Evaluation.TryStart(), "첫 평가 시작 실패");
                    Mark("첫 별 도전");
                }
                Work();
            }
            Collect();
        }

        private void Accept()
        {
            m_action = "주문 수락";
            Collect();
            Letter order = Mall.Mailbox.Unread.SingleOrDefault(l => l.Row.Id == LetterTable.k_MillOrder);
            Tap();
            Check(Chapter.Task == BakeryTask.Accept && order != null && Mall.Mailbox.TryRead(order), "주문서 수락 실패");
            Mark("주문 수락");
        }

        private static bool FieldJob(string id) => id is "irrigate" or "grind" or "specialty";

        private static bool MillJob(string id)
        {
            return id == "flow" || id == "wheel" || id == "lift" || id == "mesh" ||
                id.StartsWith("intake_", StringComparison.Ordinal) || id.StartsWith("wheel_", StringComparison.Ordinal) ||
                id.StartsWith("lift_", StringComparison.Ordinal) || id.StartsWith("loft_", StringComparison.Ordinal);
        }

        // (큰 통, 작은 통)을 처음 방문한 경로만 남긴다. 탐색 중에는 게임 시간을 보내지 않는다.
        private static IEnumerable<int> GateSteps(int large, int small, int target)
        {
            var queue = new Queue<(int big, int little)>();
            var previous = new Dictionary<(int, int), ((int big, int little) from, int station)>();
            queue.Enqueue((0, 0));
            previous.Add((0, 0), default);
            while (queue.TryDequeue(out var state))
            {
                if (state.big == target)
                {
                    var path = new Stack<int>();
                    while (state != (0, 0))
                    {
                        var step = previous[state];
                        path.Push(step.station);
                        state = step.from;
                    }
                    return path;
                }
                int pour = Math.Min(state.big, small - state.little);
                var moves = new[] { (large, state.little), (state.big - pour, state.little + pour), (state.big, 0) };
                for (int i = 0; i < moves.Length; i++)
                    if (previous.TryAdd(moves[i], (state, i))) queue.Enqueue(moves[i]);
            }
            throw new InvalidOperationException($"수로 해답 없음 {large}/{small} → {target}");
        }

        private void PressWork(string id, WombatArea area, Vector2 target, bool other, int station = -1, double pay = 0)
        {
            bool CanAnswer()
            {
                if (Chapter.WorkId != id || !Chapter.Ready || m_sim.Wombat.Busy) return false;
                if (station >= 0) return Chapter.Station == station;
                // 창구 위에서 멈추면 다음 목적지로 갈 때 입장 띠를 가로지른다.
                return Chapter.AtOther == other &&
                    (area != Mall.Plaza || target != Chapter.Hatch || Position.Y <= Mall.Plaza.BakeryDoor.Floor.Y);
            }

            if (m_tap == 0.2)
            {
                if (!CanAnswer()) Step(m_sim.Walk(Nav, target).TakeWhile(_ => !CanAnswer()), Activity.Travel);
                Mover mover = m_sim.Wombat.Mover;
                if (mover.Moving) mover.Follow(Array.Empty<Vector2>(), mover.Facing);
            }
            else Walk(target);
            if (!CanAnswer() || Mall.Active != area)
                throw new InvalidOperationException($"작업 위치 확인 {id} · 지점 {station} · {Mall.Active.Id} {Position} → {target}" +
                    $" · 현재 {Chapter.WorkId} · 목표 보행 가능 {Nav.IsWalkable(target)}");
            Tap();
            // 걷거나 누르는 동안 매장 매출·급여가 발생할 수 있어 실제 행동 직전에 지갑을 읽는다.
            double before = Coins;
            bool touch = station >= 0 || other;
            Check(Chapter.WorkId == id && (touch ? Mall.Scene.TryTap(target) : Mall.Scene.TryAction(StoryAction.Errand)),
                $"작업 실패 {id} · {Mall.Active.Id} {Position} → {target}");
            if (station >= 0) Check(Coins - before == pay, $"작업 대금 불일치 {id} · 지점 {station}");
        }

        private List<int> SolveStations(MillWorkData job, WombatArea area)
        {
            var steps = new List<int>();
            void Press(int station, double pay = 0)
            {
                Check(Chapter.WorkId == job.Id && !Chapter.Done(job.Id) && station >= 0 && station < Chapter.StationCount,
                    $"작업 순서 확인 {job.Id} · {steps.Count + 1}번째 지점 {station}");
                PressWork(job.Id, area, Chapter.StationPoint(station), false, station, pay);
                steps.Add(station);
            }

            if (FieldJob(job.Id))
            {
                int packed = Chapter.Packed, rolls = Chapter.PicnicRolls, taps = m_taps;
                // 한 지점을 여러 번 누를 수도 있다. 다음 지점은 매번 Core에서 다시 읽는다.
                while (Chapter.WorkId == job.Id)
                {
                    if (steps.Count >= k_MaxFieldSteps)
                        throw new InvalidOperationException(
                            $"작업 반복 한도 초과 {job.Id} · {steps.Count}탭 · 다음 지점 {Chapter.FieldNext} · 위치 {Position}");
                    Press(Chapter.FieldNext);
                }
                Check(steps.Count > 0 && Chapter.Done(job.Id), "작업 미완료 " + job.Id);
                MillOrderData order = Mall.Village.Config.MillOrder;
                if (job.Id == "irrigate")
                    Check(m_enteredField && Enumerable.Range(0, order.GrainBeds.Length).All(i => Chapter.BedPhase(i) == 4),
                        "밀밭 통로 진입 또는 수확 누락");
                if (job.Id == "grind")
                    Check(Chapter.Hopper == 0 && Chapter.Sacks(false) == order.GrainBeds.Count(c => c == 'W') &&
                        Chapter.Sacks(true) == order.GrainBeds.Count(c => c == 'R'), "제분 후 밀가루 수량 불일치");
                if (job.Id == "specialty")
                {
                    Check(packed == order.LoafLoad && Chapter.Packed == packed && Chapter.PicnicRolls == rolls && Chapter.Shipped == 0,
                        "맞춤빵 완성 중 첫 상자 구성 또는 인계 상태 변경");
                    int red = rolls / Chapter.BagSize, white = (packed - rolls) / Chapter.BagSize;
                    Check(Chapter.FinishStep == white * order.LoafFinish.Length + red * order.RollFinish.Length &&
                        Chapter.Sacks(false) == order.GrainBeds.Count(c => c == 'W') - white &&
                        Chapter.Sacks(true) == order.GrainBeds.Count(c => c == 'R') - red, "맞춤빵 완성 또는 남은 가루 불일치");
                }
                m_fieldTaps += m_taps - taps;
            }
            else if (job.Gate != null)
            {
                foreach (int station in GateSteps(job.Gate.Large, job.Gate.Small, job.Gate.Target)) Press(station);
            }
            else if (job.Folds != null)
            {
                string pattern = Chapter.FoldPattern;
                Check(!string.IsNullOrEmpty(pattern), "접기 순서 누락 " + job.Id);
                foreach (char side in pattern) Press(side switch { 'L' => 0, 'R' => 1, _ => -1 });
            }
            else
            {
                Check(job.Id == "service" && Chapter.Done("trade_apple") && !Chapter.Done("sail"), "노점 주문 순서 확인 " + job.Id);
                while (!Chapter.Done(job.Id))
                {
                    StallTicketData ticket = Chapter.Ticket;
                    Check(ticket != null && ticket.Count > 0, "노점 주문 누락 " + (m_orders.Count + 1));
                    int taps = m_taps;
                    double paid = Chapter.StallCoins;
                    int bread = ticket.Bread switch { "b01" => 0, "b02" => 1, _ => -1 };
                    for (int i = 0; i < ticket.Count; i++) Press(bread);
                    if (ticket.Apple)
                    {
                        Press(2);
                        Press(3);
                    }
                    Press(ticket.Cloth ? 4 : 5);
                    Check(Chapter.OrdersServed == m_orders.Count && Chapter.StallCoins == paid, "노점 주문 전달 전 결제");
                    Press(6, ticket.Pay);
                    Check(Chapter.OrdersServed == m_orders.Count + 1 && Chapter.StallCoins - paid == ticket.Pay,
                        $"노점 주문 결제 불일치 {m_orders.Count + 1}번째 · 상인 {ticket.Trader}");
                    m_orders.Add(new
                    {
                        trader = ticket.Trader, bread = ticket.Bread, apple = ticket.Apple, cloth = ticket.Cloth,
                        count = ticket.Count, pay = ticket.Pay, taps = m_taps - taps
                    });
                }
            }
            return steps;
        }

        private void SolveWork()
        {
            int stage = Chapter.Stage;
            while (Chapter.Stage == stage && Chapter.Task == BakeryTask.Work)
            {
                MillWorkData job = Chapter.Work;
                string id = job.Id;
                m_action = id;
                Check(!string.IsNullOrEmpty(id) && !Chapter.Done(id), "작업 진행 확인 " + id);
                int bit = id switch { "seat" => 1, "tools" => 2, "guide" => 4, _ => 0 };
                bool other = id switch
                {
                    "fix" => m_fix,
                    "picnic" => m_picnicRolls > Chapter.BagSize,
                    "team" => m_cloudPacks,
                    _ => (m_answers & bit) != 0
                };
                if (bit != 0 || id is "fix" or "picnic" or "team")
                    Check(Chapter.Alternative, "두 번째 선택지 없음 " + id);
                bool mill = MillJob(id);
                // 이전 판과 비교할 mill은 그대로 두고 밀밭과 제분만 더한다. 맞춤빵은 빵집 작업이다.
                bool millTotal = mill || id is "irrigate" or "grind";
                bool market = job.Group == "market";
                if (market) Check(stage == 7 && !millTotal && Chapter.Shipped == Chapter.Total && Chapter.Area == Mall.Mill,
                    "장터 진입 조건 확인 " + id);
                double travel = m_walk;
                // 첫 수령처는 현재 위치에 따라 바뀐다. 문 앞에서 잠시 다른 쪽이 가까워져도 목적지는 유지한다.
                WombatArea area = Chapter.Area;
                Vector2 target = other ? Chapter.OtherPoint : Chapter.Point;
                Go(area);
                double walk = m_walk, input = m_input, wait = m_wait, start = m_sim.Time;
                int taps = m_taps;
                bool remembered = Chapter.Remember(job);
                List<int> stations = null;
                if (Chapter.StationCount > 0)
                {
                    stations = SolveStations(job, area);
                }
                else
                {
                    Check(!FieldJob(id), "작업 지점 누락 " + id);
                    if (market && Position.Y > Mall.Mill.Shortcut.Y && target.Y < Mall.Mill.Shortcut.Y)
                    {
                        Walk(new Vector2(Mall.Mill.Gate.X, Mall.Mill.Shortcut.Y));
                        Check(Mall.Active == area, "장터 가는 중 지름길 이탈");
                    }
                    PressWork(id, area, target, other);
                }
                Check(Chapter.Done(id) && Chapter.ChoseOther(id) == other, "작업 또는 답 저장 불일치 " + id);
                // 입장 전 다른 장소에서 문까지 걷는 시간은 전체 활동에만 반영한다.
                if (mill)
                {
                    m_millWalk += m_walk - walk;
                    m_millInput += m_input - input;
                }
                if (millTotal)
                {
                    m_millTotalWalk += m_walk - walk;
                    m_millTotalInput += m_input - input;
                }
                else if (market)
                {
                    m_marketWalk += m_walk - walk;
                    m_marketInput += m_input - input;
                    m_marketWait += m_wait - wait;
                }
                m_jobs.Add(new
                {
                    stage, id, group = job.Group, area = Mall.Active.Id, mill, millTotal, other, recall = job.Recall, remembered,
                    at = Round(m_sim.Time), taps = m_taps - taps, stations,
                    travel = Round(walk - travel), walk = Round(m_walk - walk), input = Round(m_input - input),
                    active = Round(Active - walk - input), gameSeconds = Round(m_sim.Time - start),
                    wait = Round(m_wait - wait)
                });
                if (Chapter.Stage != stage) FinishStage(stage);
                Mark(id + (other ? " 두 번째 답" : ""));
            }
        }

        private void Errand()
        {
            BakeryTask task = Chapter.Task;
            if (task == BakeryTask.None && Chapter.NeedsSale)
            {
                m_action = "역할 선택 뒤 매장 결제";
                Work();
                return;
            }
            if (task == BakeryTask.Work)
            {
                SolveWork();
                return;
            }
            Check(task != BakeryTask.None, "장면 " + Chapter.Stage + "의 다음 심부름 없음");
            m_action = task.ToString();
            // 물레를 고친 뒤 판자를 들기 전에 식빵을 채운다. 새 판을 진열한 점원이 있으면 바로 이어간다.
            if (task == BakeryTask.Plank && m_windowStock == 0)
            {
                Work();
                return;
            }
            // Ready에는 창구와의 거리도 들어간다. 매장에서는 모눈의 실제 결제를 기다린다.
            if (task == BakeryTask.Wrap && !Chapter.WrapPaid)
            {
                if (Mall.Active == Mall.Plaza) Go(Shop);
                if (Chapter.WrapPaid) return;
                if (Shop.StockOf(m_loaf) == 0 || Shop.Poops.Count > 0 || Shop.ClerkOf(Shop.Counter)?.Working != true)
                    Work();
                else
                {
                    Go(Shop);
                    Wait();
                }
                return;
            }
            // 예약한 채 빈 포장대를 다시 누르면 취소된다. 걸어가고 누르는 사이에도 점원이 채울 수 있다.
            bool waitingForStock() => task == BakeryTask.Pack && Chapter.Reserving && Chapter.Stock == 0;
            bool counterNeedsHelp = Shop.Counter.Queue.Count > 0 && Shop.ClerkOf(Shop.Counter)?.Working != true;
            if (waitingForStock() ||
                task == BakeryTask.Call && (Shop.StockOf(m_loaf) == 0 || Shop.StockOf(m_croissant) == 0 || counterNeedsHelp))
            {
                Work();
                return;
            }
            Go(Chapter.Area);
            if (Chapter.Task != task) return;
            float range = Mall.Village.Config.StoryRange;
            Vector2 point = Chapter.Point;
            if (task == BakeryTask.Sift || task == BakeryTask.Cart)
            {
                bool left = task == BakeryTask.Sift ? m_bran : m_delegate;
                point += Vector2.UnitX * (left ? -0.5f : 0.5f) * range;
            }
            // 체와 수레는 터치한 쪽과 상호작용 버튼이 가리키는 쪽을 일치시킨다.
            Approach(point, range);
            if (Chapter.Task != task) return;
            Check(Chapter.Here, "도착 실패 " + task);
            if (task == BakeryTask.Call && !Chapter.Ready)
            {
                Wait();
                return;
            }
            Tap();
            if (Chapter.Task != task || waitingForStock()) return;
            if (task == BakeryTask.Call && !Chapter.Ready) return;
            if (task == BakeryTask.Wrap) Check(m_wrapPayment > 0, "모눈 창구 식빵 결제 누락");
            if (task == BakeryTask.Wheel) Check(Mall.Active == Mall.Mill, "물레실 밖에서 인계 시도");
            if (task == BakeryTask.Cart) Check(Chapter.PushCart == !m_delegate, $"운반 버튼 위치 확인 {Position}");
            double before = Coins;
            int stage = Chapter.Stage;
            int packed = Chapter.Packed;
            if (task == BakeryTask.Pack && Chapter.PackingLunch)
            {
                // 구름은 인사 직후 자동으로 시작한다. 직접 포장은 새 봉투를 시작할 때만 누른다.
                Check(!Chapter.CloudPacks && packed == m_picnicPackTaps * Chapter.BagSize,
                    $"첫 상자 포장 중복 입력 · {packed}개 · {m_picnicPackTaps}탭");
                m_picnicPackTaps++;
            }
            bool touch = task == BakeryTask.Sift || (task == BakeryTask.Cart && m_tap == 0.2);
            Check(Chapter.Ready && (touch ? Mall.Scene.TryTap(point) : Mall.Scene.TryAction(StoryAction.Errand)),
                "현장 행동 실패 " + task);
            if (task == BakeryTask.Sift) Check(Chapter.Sifted && Chapter.Bran == m_bran, "가루 선택 실패");
            if (task == BakeryTask.Dispatch)
            {
                m_firstCount = Chapter.Shipped;
                m_firstPay = Coins - before;
                Check(Chapter.PicnicSale && m_picnicSales > 0, "매장 결제 전 첫 배송");
                Check(packed == Mall.Village.Config.MillOrder.LoafLoad && m_firstCount == packed && Chapter.Packed == 0,
                    "첫 상자 포장 또는 인계 수량 불일치");
                Check(m_picnicPackTaps == (m_cloudPacks ? 0 : packed / Chapter.BagSize), "첫 상자 포장 탭 수 불일치");
                Check(Enumerable.Range(0, packed).Count(i => Chapter.LunchBread(i) == m_croissant.Id) == m_picnicRolls,
                    "첫 상자 빵 구성 불일치");
                Check(Chapter.PicnicRolls == m_picnicRolls && m_firstPay ==
                    (packed - m_picnicRolls) * m_loaf.Price + m_picnicRolls * m_croissant.Price, "첫 상자 혼합 납품액 불일치");
            }
            m_shipping += Coins - before;
            if (stage != Chapter.Stage) FinishStage(stage);
            Mark(task + (Coins > before ? " +" + (Coins - before) : ""));
        }

        private void Invite()
        {
            m_action = "이슬 초대";
            NeighborStories stories = Mall.Stories;
            Go(Shop);
            Check(stories.Track(stories.Cloud), "구름 추적 실패");
            foreach (StoryAction action in new[] { StoryAction.Unfold, StoryAction.Stamp, StoryAction.Wave })
            {
                if (action == StoryAction.Wave) Go(Mall.Plaza);
                Approach(action == StoryAction.Wave ? stories.InvitationPoint : stories.Point(stories.Cloud),
                    Mall.Village.Config.StoryRange);
                Tap();
                Check(Mall.Scene.TryAction(action), "초대 행동 실패 " + action);
                Mark(action.ToString());
            }
            while (!stories.DewInvited)
            {
                Check(Mall.Scene.Outside, "이슬 초대 중단");
                Step(m_sim.Wait(Sim.Dt), Activity.Story);
            }
        }

        private void Expand()
        {
            m_action = "밭 확장";
            Collect();
            while (Chapter.Farmland < Chapter.Plots)
            {
                SaveFor(Farm.Grid.DigCost + Farm.Floor.TillCost);
                Go(Farm);
                DigInteractable soil = Farm.Things.OfType<DigInteractable>().OrderBy(d => d.DistanceTo(Position)).First();
                Approach(soil.ClosestPoint(Position), (float)soil.Table.Range);
                Tap();
                double before = Coins;
                Check(Farm.IsInRange(soil) && Farm.TryChoose(ActionTable.k_Dig, soil, null), "밭 파기 실패");
                m_expansion += before - Coins;
                Collect();
                PlotInteractable plot = Farm.Plots.First(p => p.Cell.Equals(soil.Cell));
                Walk(Farm.Layout.Nav.Snap(Farm.Layout.Cells.CellCenter(plot.Cell)));
                Tap();
                before = Coins;
                Check(Farm.Target == plot && Farm.TryInteract() && plot.IsTilled, "밭 갈기 실패");
                m_expansion += before - Coins;
                Mark("밭 " + Farm.Plots.Count(p => p.IsTilled) + "칸");
                Collect();
            }
            if (!m_auto) Grow();
            while (Shop.Ovens.Count < Chapter.Ovens) Buy(OvenInteractable.k_Id);
            while (Shop.Shelves.Count < Chapter.Shelves) Buy(ShelfInteractable.k_Id);
            m_action = "크루아상";
            OvenInteractable oven = Shop.Ovens.Last();
            // 걸어가는 중과 해금 직후 안내 보상을 누르는 동안 모두 급여가 나갈 수 있다.
            while (true)
            {
                SaveFor(m_croissant.UnlockCost);
                Go(Shop);
                Walk(Sim.OvenSpot(oven));
                Tap();
                double left = Coins - m_croissant.UnlockCost;
                if (left < 0) continue;
                if (Mall.Payroll.UntilPayday > m_tap + Sim.Dt || left >= Mall.Payroll.Clerks.Sum(c => c.Wage)) break;
                Mark("급여 지급 후 해금");
                Step(m_sim.Wait(Mall.Payroll.UntilPayday + Sim.Dt), Activity.Wait);
            }
            double wallet = Coins;
            Check(Shop.IsInRange(oven) && Shop.TryChoose(ActionTable.k_Bake, oven, m_croissant.Id), "크루아상 해금 실패");
            m_expansion += wallet - Coins;
            Mark("크루아상 해금");
            Collect();
            if (m_auto)
            {
                Tap();
                Check(Shop.ClerkOf(Shop.Ovens[0])?.TrySetProduct(m_croissant.Id) == true, "점원 생산 전환 실패");
                Mark("점원 크루아상 전환");
            }
            while (Chapter.Stage == 5)
            {
                if (Chapter.Task == BakeryTask.None && !Chapter.NeedsSale) Work();
                else Errand();
            }
            Mark("두 빵 완료");
        }

        private void SaveFor(double cost)
        {
            if (Coins >= cost) return;
            double start = m_sim.Time, shortage = cost - Coins;
            int sold = Chapter.Sold;
            Mark("부족 " + shortage);
            while (Coins < cost) Work();
            m_shortfalls.Add(new { goal = m_action, shortage, seconds = Round(m_sim.Time - start), units = Chapter.Sold - sold });
            Mark("구매 가능");
        }

        private void Buy(string kind)
        {
            m_action = kind;
            SaveFor(Shop.PriceOf(kind));
            Go(Shop);
            Tap();
            Tap();
            double before = Coins;
            foreach (Cell cell in Shop.Grid.Cells.OrderByDescending(c => c.Row).ThenBy(c => Math.Abs(c.Col)))
            {
                if (Shop.TryFindSpot(kind, Shop.Layout.Cells.CellCenter(cell), out Vector2 spot) &&
                    Vector2.Distance(spot, Shop.HoleFloor) > 1.8f && Shop.TryBuy(kind, spot))
                {
                    m_expansion += before - Coins;
                    Mark(kind + " 구매");
                    Wait();
                    Collect();
                    return;
                }
            }
            throw new InvalidOperationException("배치 실패 " + kind);
        }

        private void Hire(WombatArea area, Interactable slot, string resident)
        {
            m_action = slot.Table.Id + " 고용";
            Village village = Mall.Village;
            SaveFor(village.Config.Lots[village.Count].Cost);
            Go(village.First);
            HomeInteractable home = village.First.Sites.First(h => h.Index == village.Count);
            Walk(home.GuidePoint(Position).Value);
            Tap();
            Tap();
            double before = Coins;
            Check(village.First.Target == home && village.First.TryChoose(ActionTable.k_Settle, home, resident), "입주 실패 " + resident);
            m_homes += before - Coins;
            Mark("입주 " + resident);
            Tap();
            Tap();
            Candidate candidate = area.Candidates.First(c => c.ResidentId == resident);
            int wage = area.WageFor(candidate, slot);
            Check(area.TryHire(candidate, slot, wage), "고용 실패 " + resident);
            m_firstWages += wage;
            Mark(slot.Table.Id + " 맡김 -" + wage);
            Wait();
        }
    }
}
