using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ZooTycoon.Core;

namespace Balance
{
    // dotnet run -c Release --project Tools/Balance -- chapter Tools/Balance/bin/chapter [첫 씨앗] [개수]
    // 경과는 Sim.Run → Mall.Tick. 직접은 계산만, 자동화는 첫 점원 판매 직후 농장과 첫 오븐까지 맡긴다.
    internal sealed class ChapterBot
    {
        private readonly Sim m_sim;
        private readonly List<object> m_trace = new List<object>();
        private readonly BreadTable m_loaf;
        private readonly BreadTable m_croissant;
        private readonly bool m_auto;
        private readonly bool m_bran;
        private readonly double m_start;
        private readonly List<object> m_shortfalls = new List<object>();
        private readonly List<object> m_stages = new List<object>();
        private int m_owner;
        private int m_clerk;
        private int m_windowBatches;
        private int m_windowStock;
        private double m_wrapPayment;
        private double m_shipping;
        private double m_homes;
        private double m_expansion;
        private double m_plaza;
        private double m_firstWages;
        private int m_taps;
        private double m_walk;
        private double m_input;
        private double m_wait;
        private double m_story;
        private double m_quests;
        private double m_letters;
        private string m_action;
        private (double time, double walk, double input, double wait, double story, int taps) m_previous;

        private Mall Mall => m_sim.Mall;
        private BakeryChapter Chapter => Mall.Chapter;
        private BakeryArea Shop => m_sim.Bakery;
        private FarmArea Farm => m_sim.Farm;
        private QuestLog Quests => Mall.Quests;
        private double Coins => m_sim.State.Coins;
        private int Stars => m_sim.State.Stars.Count(Shop.Id);
        private Vector2 Position => m_sim.Wombat.Mover.Position;

        private ChapterBot(int seed, bool auto)
        {
            m_auto = auto;
            // 같은 씨앗의 두 경로는 같은 가루를 고른다.
            m_bran = seed % 2 != 0;
            m_sim = new Sim(seed, start: new DateTime(2026, 12, 29, 9, 0, 0));
            m_loaf = m_sim.Tables.Get<BreadTable>("b01");
            m_croissant = m_sim.Tables.Get<BreadTable>("b02");
            m_sim.Bus.Subscribe<Events.BakeryVisitorPaid>(Bus_Paid);
            m_sim.Bus.Subscribe<Events.BakeStarted>(e =>
            {
                if (Chapter.Stage == 4 && e.Bread == m_loaf) m_windowBatches++;
            });
            m_sim.Bus.Subscribe<Events.Stocked>(e =>
            {
                if (Chapter.Stage == 4 && m_windowBatches > 0 && e.Bread == m_loaf) m_windowStock += e.Count;
            });
            Mall.StartNew();
            m_start = Coins;
        }

        public static object Run(int first, int count)
        {
            return new[] { false, true }.SelectMany(auto => Enumerable.Range(first, count)
                .Select(seed => new ChapterBot(seed, auto).Play(seed))).ToList();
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
                Expand();
                while (Chapter.Stage == 6 || Chapter.Stage == 7) Errand();
                Invite();
                Check(Chapter.Stage == 9 && Mall.Stories.DewInvited, "초대 미완료");
                Check(Chapter.Repaired && Chapter.Sifted && Chapter.Bran == m_bran, "물레 수리 또는 가루 선택 불일치");
                Check(Math.Abs(m_walk + m_input + m_wait + m_story - m_sim.Time) < 0.001, "시간 합계 불일치");
                Check(Chapter.Friends == Chapter.RegularTarget && Chapter.Shipped == Chapter.Total && Chapter.Packed == 0,
                    "단골 또는 인계 수량 불일치");
                double expected = Chapter.Halfway * m_loaf.Price + (Chapter.Total - Chapter.Halfway) * m_croissant.Price
                    + Mall.Village.Config.MillOrder.Bonus;
                Check(m_shipping == expected, "특별 주문 대금 불일치");
                Check(Math.Abs(Balance - Coins) < 0.001, "지갑 차이 " + (Coins - Balance));
                Mark("이슬 수령");
            }
            catch (InvalidOperationException ex)
            {
                blocked = ex.Message;
                Mark("중단");
                Environment.ExitCode = 1;
            }

            string mode = m_auto ? "자동화" : "직접";
            Console.WriteLine($"{mode} {seed} · 장면 {Chapter.Stage} · 경과 {m_sim.Time:F2}초 · 활동 {m_sim.Time - m_wait:F2}초 · " +
                $"판매 {m_owner + m_clerk} · 납품 {Chapter.Shipped} · 단골 {Chapter.Friends} · 잔액 {Coins:F0}" +
                (blocked == null ? "" : $" · {m_action} 중단 {blocked}"));
            return new
            {
                seed, mode, blocked, action = m_action, stage = Chapter.Stage,
                gameSeconds = Round(m_sim.Time), active = Round(m_walk + m_input + m_story), stages = m_stages,
                walk = Round(m_walk), input = Round(m_input), taps = m_taps, decision = 0d,
                wait = Round(m_wait), story = Round(m_story), flour = Flour,
                windowBatches = m_windowBatches, windowStock = m_windowStock, wrapPayment = m_wrapPayment,
                start = m_start, plaza = m_plaza, homes = m_homes, expansion = m_expansion,
                owner = m_owner, clerk = m_clerk, sales = m_sim["bakery"], tips = m_sim["tips"],
                firstWages = m_firstWages, wages = m_sim["wages"], quests = m_quests, letters = m_letters,
                automaticRewards = m_sim["reward"] - m_quests - m_letters, wholesale = Mall.Delivery.Revenue,
                shipping = m_shipping, coins = Coins, difference = Round(Coins - Balance), shortfalls = m_shortfalls,
                shipped = Chapter.Shipped, friends = Chapter.Friends, stamp = Mall.Stories.Bread,
                failed = m_sim["evalFail"], trace = m_trace
            };
        }

        private double Balance => m_start + m_sim["bakery"] + m_sim["tips"] + Mall.Delivery.Revenue
            + m_sim["reward"] + m_shipping - m_plaza - m_homes - m_expansion - m_firstWages - m_sim["wages"];

        private string Flour => !Chapter.Sifted ? null : Chapter.Bran ? "거친 가루" : "고운 가루";

        private static double Round(double value) => Math.Round(value, 2);

        // 틱이 시작된 장면에 시간을 더한다. 버튼으로 즉시 바뀐 장면도 같은 시계로 끊는다.
        private void FinishStage(int stage)
        {
            double elapsed = m_sim.Time - m_previous.time;
            double waiting = m_wait - m_previous.wait;
            m_stages.Add(new
            {
                stage, at = Round(m_sim.Time), gameSeconds = Round(elapsed), active = Round(elapsed - waiting),
                walk = Round(m_walk - m_previous.walk), input = Round(m_input - m_previous.input),
                taps = m_taps - m_previous.taps, decision = 0d,
                story = Round(m_story - m_previous.story), wait = Round(waiting), coins = Coins
            });
            m_previous = (m_sim.Time, m_walk, m_input, m_wait, m_story, m_taps);
        }

        private void Mark(string name)
        {
            m_trace.Add(new
            {
                at = Round(m_sim.Time), name, area = Mall.Active.Id, quest = Quests.Current?.Id,
                coins = Coins, wheat = m_sim.State.Count("wheat"), owner = m_owner, clerk = m_clerk,
                stage = Chapter.Stage, task = Chapter.Task.ToString(), Chapter.Sold, Chapter.Loaves,
                Chapter.QueueSeen, Chapter.ClerkSale, Chapter.CroissantSold, Chapter.BothDisplayed,
                Chapter.Packed, Chapter.Shipped, Chapter.Friends, Chapter.Reserving,
                Chapter.Repaired, Chapter.WrapPaid, Chapter.Sifted, flour = Flour,
                windowBatches = m_windowBatches, windowStock = m_windowStock,
                salesLeft = Math.Max(0, Chapter.SaleTarget - Chapter.Sold),
                packLeft = Chapter.Task == BakeryTask.Pack ? Chapter.Need - Chapter.Packed : 0,
                shipLeft = Chapter.Total - Chapter.Shipped, friendsLeft = Chapter.RegularTarget - Chapter.Friends,
                queue = Shop.Counter.Queue.Count, hires = Mall.Payroll.Clerks.Count(),
                paydayIn = Round(Mall.Payroll.UntilPayday),
                plots = Chapter.Farmland, ovens = Shop.Ovens.Count, shelves = Shop.Shelves.Count,
                stock = Shop.StockOf(m_loaf), pastry = Shop.StockOf(m_croissant), stars = Stars,
                walk = Round(m_walk), input = Round(m_input), taps = m_taps, wait = Round(m_wait), story = Round(m_story)
            });
        }

        private void Bus_Paid(Events.BakeryVisitorPaid e)
        {
            int n = e.Visitor.Quantity;
            if (Shop.ClerkOf(Shop.Counter)?.Working == true) m_clerk += n;
            else m_owner += n;
            if (Chapter.Stage == 4 && Chapter.Window && Chapter.WrapPaid && e.Visitor.Customer == 1 && e.Visitor.Bread == m_loaf)
                m_wrapPayment = e.Coins;
        }

        // 판단은 즉시 끝난다. 사람의 판단 시간은 추정해 더하지 않는다.
        private enum Activity { Tap, Wait, Story }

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
                double reward = m_sim["reward"], failed = m_sim["evalFail"];
                string quest = Quests.Current?.Id;
                m_sim.Run(Sim.Dt);
                if (activity == Activity.Tap) m_input += Sim.Dt;
                else if (area != Mall.Active || Position != before) m_walk += Sim.Dt;
                else if (activity == Activity.Story) m_story += Sim.Dt;
                else m_wait += Sim.Dt;

                if (!queue && Chapter.QueueSeen) Mark("줄 확인");
                if (owner == 0 && m_owner > 0) Mark("첫 직접 계산");
                if (loaves < Chapter.FirstTarget && Chapter.Loaves >= Chapter.FirstTarget) Mark("식빵 " + Chapter.FirstTarget + "개");
                if (!clerk && Chapter.ClerkSale) Mark("첫 점원 계산");
                if (sold < Chapter.SaleTarget && Chapter.Sold >= Chapter.SaleTarget) Mark("판매 " + Chapter.SaleTarget + "개");
                if (stars == 0 && Stars > 0) Mark("첫 별");
                if (failed != m_sim["evalFail"]) Mark("평가 실패");
                if (reward != m_sim["reward"]) Mark(quest + " 자동 보상 +" + (m_sim["reward"] - reward));
                if (!both && Chapter.BothDisplayed) Mark("두 빵 동시 진열");
                if (!croissant && Chapter.CroissantSold) Mark("첫 크루아상 판매");
                if (windowStock == 0 && m_windowStock > 0) Mark("창구 식빵 진열");
                if (!wrapped && Chapter.WrapPaid) Mark("모눈 포장 빵 결제");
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
            Step(m_sim.Wait(Sim.Tap), Activity.Tap);
        }

        private void Wait() => Step(m_sim.Wait(Sim.Dt), Activity.Wait);

        private void Go(WombatArea area)
        {
            if (Mall.Active == area) return;
            Step(m_sim.GoTo(area.Id), Activity.Wait);
            Check(Mall.Active == area, "이동 실패 " + area.Id);
        }

        private void Walk(Vector2 point) => Step(m_sim.Walk(m_sim.NavOf(Mall.Active), point), Activity.Wait);

        private void Approach(Vector2 point, float range)
        {
            Walk(Sim.StandNear(m_sim.NavOf(Mall.Active), point, range, Array.Empty<Vector2>()));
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
            Walk(stand);
            // 설비를 돌아가다 출입구를 넘었으면 다시 들어와 바닥선에서 출발한다.
            if (Mall.Active != area)
            {
                Go(area);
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
        }

        private void Work()
        {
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
            if (m_auto && Chapter.Reserving && Chapter.Stock == 0 && Shop.Shelves.All(s => s.Stock > 0))
            {
                Clerk baker = Shop.ClerkOf(Shop.Ovens[0]);
                if (baker != null && baker.Product != Chapter.Product)
                {
                    string product = Chapter.Product;
                    Tap();
                    if (Chapter.Reserving && Chapter.Product == product && baker.TrySetProduct(product))
                        Mark("진열대 만석 · 포장 빵으로 전환");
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
            m_action = "평가 준비";
            while (Chapter.Stage == 3)
            {
                if (Stars == 0 && Shop.Evaluation.CanStart && Shop.StockOf(m_loaf) >= m_loaf.BatchSize - 1)
                {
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

        private void Errand()
        {
            BakeryTask task = Chapter.Task;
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
            if (task == BakeryTask.Sift)
                point += Vector2.UnitX * (m_bran ? -0.5f : 0.5f) * range;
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
            double before = Coins;
            int stage = Chapter.Stage;
            Check(Chapter.Ready && (task == BakeryTask.Sift ? Mall.Scene.TryTap(point)
                : Mall.Scene.TryAction(StoryAction.Errand)), "현장 행동 실패 " + task);
            if (task == BakeryTask.Sift) Check(Chapter.Sifted && Chapter.Bran == m_bran, "가루 선택 실패");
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
                if (Mall.Payroll.UntilPayday > Sim.Tap + Sim.Dt || left >= Mall.Payroll.Clerks.Sum(c => c.Wage)) break;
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
            while (Chapter.Stage == 5) Work();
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
