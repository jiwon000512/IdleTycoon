using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GameKit.Tables;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using ZooTycoon.Core;

namespace ZooTycoon.Tests
{
    // 설계 54 검증 1 · 2 · 4 · 6 · 7 · 8: 퀘스트 사슬 · 「가기」 길잡이 · 오늘의 일 · 저장
    public sealed class GoalsTests
    {
        private const double k_Dt = 0.05;
        private static readonly DateTime k_Noon = new DateTime(2026, 10, 8, 12, 0, 0);

        // 퀘스트를 그 걸음으로 옮긴다(저장 → 불러오기, 공개 길)
        private static void JumpTo(TestGame game, string id)
        {
            SaveData data = GameSave.Capture(game.State, game.Mall);
            data.QuestId = id;
            GameSave.Apply(data, game.State, game.Mall, game.Tables);
        }

        private static List<Events.GoalRewarded> Rewards(TestGame game)
        {
            List<Events.GoalRewarded> rewards = new List<Events.GoalRewarded>();
            game.Bus.Subscribe<Events.GoalRewarded>(rewards.Add);
            return rewards;
        }

        // 1: 설계 59 — 새 게임 첫 걸음은 편지 읽기. 식빵 굽기 걸음은 굽기를 시작하면 다 되고, 받으면 코인 · 다음 걸음(진행은 처음부터)
        [Test]
        public void Quest_FirstStep_CountsBakeAndClaimAdvances()
        {
            TestGame game = new TestGame();
            QuestLog quests = game.Mall.Quests;
            Assert.That(quests.Current.Id, Is.EqualTo("q27"));
            JumpTo(game, "q01");
            Assert.That(quests.TryClaim(), Is.False);

            Assert.That(game.Bakery.Ovens[0].TryStart(game.Tables.Get<BreadTable>("b01")), Is.True);

            Assert.That(quests.IsDone, Is.True);
            double coins = game.State.Coins;
            double reward = quests.Current.Coins;
            Assert.That(quests.TryClaim(), Is.True);
            Assert.That(game.State.Coins, Is.EqualTo(coins + reward));
            Assert.That(quests.Current.Id, Is.EqualTo("q02"));
            Assert.That(quests.Count, Is.EqualTo(0));
        }

        // 다른 빵을 구우면 세지 않는다(param), 사건은 걸음이 시작된 뒤부터
        [Test]
        public void Quest_EventStep_CountsOnlyItsTarget()
        {
            TestGame game = new TestGame();
            game.State.AddCoins(10000d);
            Assert.That(game.Bakery.TryChoose(ActionTable.k_Bake, game.Bakery.Ovens[0], "b02"), Is.True);

            Assert.That(game.Mall.Quests.Count, Is.EqualTo(0), "크루아상은 식빵 굽기가 아니다");
        }

        // 4: 받은 뒤 상태로 이미 된 걸음은 넘기고 보상을 모아 한 번에(2026-10-08 사용자)
        [Test]
        public void Quest_Claim_SkipsStepsAlreadyDoneAndPaysTogether()
        {
            TestGame game = new TestGame();
            QuestLog quests = game.Mall.Quests;
            game.State.AddCoins(10000d);
            Assert.That(game.Bakery.TryChoose(ActionTable.k_Bake, game.Bakery.Ovens[0], "b02"), Is.True);
            SaveData starred = GameSave.Capture(game.State, game.Mall);
            starred.Stars["bakery"] = 5;
            GameSave.Apply(starred, game.State, game.Mall, game.Tables);
            JumpTo(game, "q11");
            List<Events.GoalRewarded> rewards = Rewards(game);
            double coins = game.State.Coins;

            Assert.That(quests.IsDone, Is.True, "별 평가 받기(별 1)는 별 5로 이미 됐다");
            Assert.That(quests.TryClaim(), Is.True);

            Assert.That(quests.Current.Id, Is.EqualTo("q16"), "빵집 별 5(q23) · 크루아상 열기(q15)는 이미 됐다");
            Assert.That(rewards.Count, Is.EqualTo(1));
            Assert.That(rewards[0].Coins, Is.EqualTo(new[] { "q11", "q23", "q15" }.Sum(id => game.Tables.Get<QuestTable>(id).Coins)));
            Assert.That(game.State.Coins, Is.EqualTo(coins + rewards[0].Coins));
        }

        [Test]
        public void Quest_PlazaSeatPointsBackToPlazaBeforeEdit()
        {
            TestGame game = new TestGame();
            game.Mall.Start(BakeryArea.k_Id);
            JumpTo(game, "q37");
            List<string> menus = new List<string>();
            game.Bus.Subscribe<Events.MenuPointed>(e => menus.Add(e.Menu));

            Assert.That(game.Mall.Quests.Go(), Is.True);
            Assert.That(game.Mall.Guide.Toward, Is.EqualTo(PlazaArea.k_Id));
            Assert.That(menus, Is.Empty);
            game.Mall.Start(PlazaArea.k_Id);
            Assert.That(game.Mall.Guide.Active, Is.False);
            Assert.That(menus, Is.EqualTo(new[] { QuestTable.k_MenuEdit }));
        }

        [Test]
        public void Guide_Stock_WaitsForBreadThenSwitchesToShelf()
        {
            TestGame game = new TestGame();
            Mall mall = game.Mall;
            BakeryArea shop = game.Bakery;
            JumpTo(game, "q01");
            OvenInteractable oven = shop.Ovens[0];
            Assert.That(oven.TryStart(shop.UnlockedBreads[0]), Is.True);
            Assert.That(mall.Quests.TryClaim(), Is.True);
            Assert.That(mall.Quests.Go(), Is.True);
            Assert.That(mall.Guide.Pointed, Is.SameAs(oven), "굽는 중에는 빵을 찾을 오븐");
            mall.Wombat.Mover.Place(Placement.SpotOf(oven, SpotRole.Worker));
            mall.Tick(k_Dt);
            Assert.That(shop.Target, Is.SameAs(oven), "주변 흙 칸이 가로채지 않는다");
            Assert.That(mall.Guide.Arrived, Is.True);
            Assert.That(mall.Guide.PointButton, Is.False, "굽는 중에는 강화 창으로 안내하지 않는다");
            for (int i = 0; i < 300 && mall.Wombat.Worker.Hands.Empty; i++)
            {
                mall.Tick(k_Dt);
            }

            Assert.That(mall.Wombat.Worker.Hands.Count, Is.GreaterThan(0));
            Assert.That(mall.Guide.Pointed, Is.SameAs(shop.Shelves[0]));
            Assert.That(mall.Guide.Arrived, Is.False);
            mall.Wombat.Mover.Place(shop.Shelves[0].Position - Vector2.UnitY * 0.7f);
            mall.Tick(k_Dt);
            Assert.That(mall.Quests.IsDone, Is.True);
            Assert.That(mall.Guide.Active, Is.False);
            Assert.That(shop.Preferred, Is.Null);
        }

        [Test]
        public void Guide_Stock_PrefersMatchingShelfUntilItFills()
        {
            TestGame game = new TestGame();
            SaveData save = GameSave.Capture(game.State, game.Mall);
            save.QuestId = "q02";
            save.Coins = 100000d;
            GameSave.Apply(save, game.State, game.Mall, game.Tables);
            BakeryArea shop = game.Bakery;
            Assert.That(shop.TryFindSpot(ShelfInteractable.k_Id, new Vector2(0f, -3f), out Vector2 spot), Is.True);
            Assert.That(shop.TryBuy(ShelfInteractable.k_Id, spot), Is.True);
            BreadTable bread = shop.UnlockedBreads[0];
            ShelfInteractable matching = shop.Shelves.Last();
            matching.Put(bread, 1);
            shop.Wombat.Worker.Hands.Add(bread, 1, shop.Ovens[0]);
            Assert.That(game.Mall.Quests.Go(), Is.True);
            Assert.That(game.Mall.Guide.Pointed, Is.SameAs(matching));
            matching.Put(bread, matching.Capacity);
            game.Mall.Guide.Tick();
            Assert.That(game.Mall.Guide.Pointed, Is.SameAs(shop.Shelves[0]));
        }

        [Test]
        public void Guide_Queue_WhenLastBreadIsSold_PointsBackToOven()
        {
            TestGame game = new TestGame();
            JumpTo(game, "q31");
            Mall mall = game.Mall;
            BakeryArea shop = game.Bakery;
            ShelfInteractable shelf = shop.Shelves[0];
            shelf.Put(shop.UnlockedBreads[0], 1);
            Assert.That(mall.Quests.GuidePrerequisite(), Is.True);
            Assert.That(mall.Guide.Pointed, Is.SameAs(shelf));
            Assert.That(shelf.TryPick(), Is.True);
            mall.Tick(k_Dt);
            Assert.That(mall.Guide.Pointed, Is.SameAs(shop.Ovens[0]));
            Assert.That(mall.Wombat.Guided, Is.False);
            Assert.That(mall.Quests.Hidden, Is.True);
            mall.Wombat.Mover.Place(Placement.SpotOf(shop.Ovens[0], SpotRole.Worker));
            mall.Tick(k_Dt);
            Assert.That(mall.Guide.PointButton, Is.True, "빈 오븐에서는 굽기 창을 연다");
            shelf.Put(shop.UnlockedBreads[0], 1);
            mall.Tick(k_Dt);
            Assert.That(mall.Guide.Pointed, Is.SameAs(shelf));
        }

        [Test]
        public void Guide_Queue_WaitsForRoomWithDifferentBreadInHands()
        {
            TestGame game = new TestGame();
            SaveData save = GameSave.Capture(game.State, game.Mall);
            save.QuestId = "q31";
            save.Areas.Single(area => area.Id == BakeryArea.k_Id).Unlocked.Add("b02");
            GameSave.Apply(save, game.State, game.Mall, game.Tables);
            BakeryArea shop = game.Bakery;
            ShelfInteractable shelf = shop.Shelves[0];
            shelf.Put(shop.UnlockedBreads[0], 1);
            Assert.That(game.Mall.Quests.GuidePrerequisite(), Is.True);
            shop.Wombat.Worker.Hands.Add(shop.UnlockedBreads[1], 1, shop.Ovens[0]);
            game.Mall.Guide.Tick();
            Assert.That(game.Mall.Guide.Pointed, Is.SameAs(shelf));
            Assert.That(shelf.TryPick(), Is.True);
            shop.Wombat.Mover.Place(shelf.Position - Vector2.UnitY * 0.7f);
            game.Mall.Tick(k_Dt);
            Assert.That(shelf.Bread, Is.SameAs(shop.UnlockedBreads[1]));
            Assert.That(game.Mall.Guide.Pointed, Is.SameAs(shelf));
            Assert.That(shelf.TryPick(), Is.True);
            game.Mall.Guide.Tick();
            Assert.That(game.Mall.Guide.Pointed, Is.SameAs(shop.Ovens[0]));
        }

        [Test]
        public void Guide_Checkout_DoesNotPointToUpgradeButton()
        {
            TestGame game = new TestGame();
            JumpTo(game, "q03");
            Mall mall = game.Mall;
            Assert.That(mall.Quests.Go(), Is.True);
            mall.Wombat.Mover.Place(game.Bakery.Counter.WorkerSpot);
            mall.Tick(k_Dt);
            Assert.That(mall.Guide.Arrived, Is.True);
            Assert.That(game.Bakery.TargetAction.Id, Is.EqualTo(ActionTable.k_Open));
            Assert.That(mall.Guide.PointButton, Is.False);
        }

        [Test]
        public void Quest_CounterPreparationTracksLongestQueueAndDropsAfterPayment()
        {
            TableSet tables = TestTables.Load();
            TestTables.LiftStarCaps(tables);
            TestGame game = new TestGame(tables);
            JumpTo(game, "q31");
            BakeryArea shop = game.Bakery;
            QuestLog quests = game.Mall.Quests;
            game.State.AddCoins(100000d);
            Assert.That(shop.TryBuy(CounterInteractable.k_Id, new Vector2(2.3f, -5.6f)), Is.True);
            shop.Wombat.Mover.Place(shop.Layout.HoleFloor);
            shop.Shelves[0].Put(shop.UnlockedBreads[0], shop.Shelves[0].Capacity);
            VisitorTable look = tables.GetAll<VisitorTable>().First(v => v.Role == VisitorRole.Customer);
            for (int i = 0; i < 3; i++)
            {
                shop.Admit(look);
            }

            for (int i = 0; i < 600 && shop.Counters.Sum(c => c.Queue.Count) < 3; i++)
            {
                shop.Tick(k_Dt);
            }

            quests.Tick();
            Assert.That(shop.Counters.Select(c => c.Queue.Count), Is.EquivalentTo(new[] { 2, 1 }));
            Assert.That(quests.Hidden, Is.True);
            Assert.That(quests.Prepared, Is.EqualTo(2));
            shop.Wombat.Mover.Place(shop.Counters.Single(c => c.Queue.Count == 2).WorkerSpot);
            for (int i = 0; i < 600 && quests.Prepared == 2; i++)
            {
                shop.Tick(k_Dt);
                quests.Tick();
            }

            Assert.That(quests.Prepared, Is.EqualTo(1));
            Assert.That(quests.TryClaim(), Is.False);
        }

        [TestCase("q09")]
        [TestCase("q10")]
        public void Quest_OvenEditWaitsForBakeryAcrossPlaza(string step)
        {
            TestGame game = new TestGame();
            Mall mall = game.Mall;
            mall.Start(FarmArea.k_Id);
            JumpTo(game, step);
            List<string> menus = new List<string>();
            game.Bus.Subscribe<Events.MenuPointed>(e => menus.Add(e.Menu));

            Assert.That(mall.Quests.Hidden ? mall.Quests.GuidePrerequisite() : mall.Quests.Go(), Is.True);
            Assert.That(mall.Guide.Toward, Is.EqualTo(BakeryArea.k_Id));
            Assert.That(((PassageInteractable)mall.Guide.Pointed).To, Is.EqualTo(PlazaArea.k_Id));
            Assert.That(mall.Wombat.Guided, Is.False);
            Assert.That(menus, Is.Empty);
            game.Bus.Publish(new Events.Passed(mall.Active, PlazaArea.k_Id));
            Assert.That(mall.Guide.Toward, Is.EqualTo(BakeryArea.k_Id));
            Assert.That(((PassageInteractable)mall.Guide.Pointed).To, Is.EqualTo(BakeryArea.k_Id));
            Assert.That(menus, Is.Empty);

            game.Bus.Publish(new Events.Passed(mall.Active, BakeryArea.k_Id));
            Assert.That(mall.Active, Is.SameAs(game.Bakery));
            Assert.That(mall.Guide.Active, Is.False);
            Assert.That(menus, Is.EqualTo(new[] { QuestTable.k_MenuEdit }));
        }

        // 메뉴가 대상인 걸음의 「가기」는 그 메뉴를 가리키고 웜뱃은 그대로(2026-10-08 사용자)
        [Test]
        public void Quest_Go_MenuStepPointsTheMenu()
        {
            TestGame game = new TestGame();
            JumpTo(game, "q09");
            List<string> menus = new List<string>();
            game.Bus.Subscribe<Events.MenuPointed>(e => menus.Add(e.Menu));

            Assert.That(game.Mall.Quests.Go(), Is.True);

            Assert.That(menus, Is.EqualTo(new[] { QuestTable.k_MenuEdit }));
            Assert.That(game.Mall.Guide.Active, Is.False);
            Assert.That(game.Mall.Wombat.Guided, Is.False);
        }

        // 2: 「가기」는 빵집 → 광장 문 → 농장 문 → 빈 밭을 차례로 가리킨다(곳이 바뀌면 다음을). 웜뱃은 데려가지 않는다(2026-10-12 사용자)
        [Test]
        public void Guide_PointsThroughPlazaToFarmPlot()
        {
            TestGame game = new TestGame();
            JumpTo(game, "q05");
            Mall mall = game.Mall;
            Assert.That(mall.Active, Is.SameAs(game.Bakery));

            Assert.That(mall.Quests.Go(), Is.True);
            mall.Tick(k_Dt);
            Assert.That(mall.Wombat.Guided, Is.False, "걷지 않는다");
            Assert.That(mall.Guide.Pointed, Is.InstanceOf<PassageInteractable>());
            Assert.That(mall.Guide.Toward, Is.EqualTo(FarmArea.k_Id), "다른 곳이면 화면 끝 이름표");

            game.Bus.Publish(new Events.Passed(mall.Active, PlazaArea.k_Id));
            Assert.That(mall.Active, Is.SameAs(mall.Plaza));
            Assert.That(mall.Guide.Pointed, Is.InstanceOf<PassageInteractable>());
            Assert.That(mall.Guide.Toward, Is.EqualTo(FarmArea.k_Id));

            game.Bus.Publish(new Events.Passed(mall.Active, FarmArea.k_Id));
            Assert.That(mall.Active, Is.SameAs(mall.Farm));
            Assert.That(mall.Guide.Active, Is.True, "화살표는 걸음이 끝날 때까지");
            PlotInteractable plot = mall.Guide.Pointed as PlotInteractable;
            Assert.That(plot, Is.Not.Null);
            Assert.That(plot.IsTilled && plot.IsEmpty, Is.True, "심기 걸음은 빈 밭으로");
            Assert.That(mall.Guide.Toward, Is.Null);
        }

        // 2026-10-09 리뷰 · 2026-10-12 사용자: 가리키는 오븐 곁에 서면 행동 버튼의 대상은 오븐(곁의 흙 칸이 가로채지 않는다)이고 Arrived — 눌러야 할 행동 단추를 가리킨다. 멀어지면 풀린다
        [Test]
        public void Guide_Arrived_WhenPointedThingIsTheTarget()
        {
            TestGame game = new TestGame();
            JumpTo(game, "q01");
            Mall mall = game.Mall;
            OvenInteractable oven = game.Bakery.Ovens[0];
            Assert.That(mall.Quests.Go(), Is.True);
            Assert.That(mall.Guide.Pointed, Is.SameAs(oven));
            Assert.That(mall.Guide.Arrived, Is.False);

            mall.Wombat.Mover.Place(Placement.SpotOf(oven, SpotRole.Worker));
            mall.Tick(k_Dt);

            Assert.That(game.Bakery.Target, Is.SameAs(oven));
            Assert.That(mall.Guide.Arrived, Is.True);

            mall.Wombat.Mover.Place(game.Bakery.Layout.HoleFloor);
            mall.Tick(k_Dt);

            Assert.That(mall.Guide.Arrived, Is.False);
            Assert.That(mall.Guide.Active, Is.True);
        }

        // 2026-10-12 사용자: 「가기」는 점원 없는 사물 먼저(가까운 점원 계산대로 데려가 계산을 못 하던 것)
        [Test]
        public void Guide_PrefersThingWithoutClerk()
        {
            TableSet tables = TestTables.Load();
            TestTables.LiftStarCaps(tables);
            TestGame game = new TestGame(tables);
            JumpTo(game, "q03");
            BakeryArea shop = game.Bakery;
            game.State.AddCoins(100000d);
            Assert.That(shop.TryBuy(CounterInteractable.k_Id, new Vector2(2.3f, -5.6f)), Is.True);
            Candidate candidate = shop.Candidates[0];
            Assert.That(shop.TryHire(candidate, shop.Counter, shop.WageFor(candidate, shop.Counter)), Is.True);
            Assert.That(shop.Counter.DistanceTo(game.Mall.Wombat.Mover.Position), Is.LessThan(shop.Counters[1].DistanceTo(game.Mall.Wombat.Mover.Position)));

            Assert.That(game.Mall.Quests.Go(), Is.True);

            Assert.That(game.Mall.Guide.Pointed, Is.SameAs(shop.Counters[1]));
        }

        // 2026-10-09 리뷰: 「횟집 열기」는 광장의 닫힌 횟집 문을 가리킨다
        [Test]
        public void Guide_ShopGateStep_PointsTheGate()
        {
            TestGame game = new TestGame();
            JumpTo(game, "q24");
            Mall mall = game.Mall;
            Assert.That(mall.Quests.Go(), Is.True);
            game.Bus.Publish(new Events.Passed(mall.Active, PlazaArea.k_Id));

            Assert.That(mall.Active, Is.SameAs(mall.Plaza));
            Assert.That(mall.Guide.Pointed, Is.InstanceOf<ShopGateInteractable>());
            Assert.That(mall.Guide.Toward, Is.Null);
        }

        // 2026-10-09 리뷰 · 설계 61: 「다리 놓기」(rock_island)는 그 걸음의 섬으로 가는 다리 자리를 가리킨다
        [Test]
        public void Guide_BridgeStep_PointsTheStepsIsland()
        {
            TestGame game = new TestGame();
            JumpTo(game, "q20");
            Mall mall = game.Mall;
            QuestTable step = mall.Quests.Current;
            game.Bus.Publish(new Events.Passed(mall.Active, FishingArea.k_Id));
            Assert.That(mall.Active, Is.SameAs(mall.Fishing));

            Assert.That(mall.Quests.Go(), Is.True);

            BridgeInteractable bridge = mall.Guide.Pointed as BridgeInteractable;
            Assert.That(bridge, Is.Not.Null);
            Assert.That(bridge.Island.Id, Is.EqualTo(step.Param));
        }

        // 조이스틱을 건드리면 걷기만 멈추고 가리키기는 남는다. 걸음이 다 되면 꺼진다
        [Test]
        public void Guide_StepDoneStopsGuide()
        {
            TestGame game = new TestGame();
            JumpTo(game, "q01");
            Mall mall = game.Mall;
            mall.Wombat.Mover.Place(game.Bakery.Layout.HoleFloor);
            Assert.That(mall.Quests.Go(), Is.True);
            mall.Tick(k_Dt);

            Assert.That(mall.Guide.Active, Is.True);
            Assert.That(mall.Guide.Pointed, Is.InstanceOf<OvenInteractable>());
            Assert.That(mall.Wombat.Guided, Is.False, "데려가지 않는다");
            Assert.That(mall.Wombat.Mover.Position, Is.EqualTo(game.Bakery.Layout.HoleFloor));

            Assert.That(game.Bakery.Ovens[0].TryStart(game.Tables.Get<BreadTable>("b01")), Is.True);
            mall.Tick(k_Dt);

            Assert.That(mall.Guide.Active, Is.False);
            Assert.That(game.Bakery.Preferred, Is.Null);
        }

        // 6: 오늘의 일은 열린 곳에서만 다섯, 같은 곳은 둘까지(횟집이 닫혀 있으면 회 미션은 없다)
        [Test]
        public void Daily_PicksOpenAreasOnly_SameAreaCapped()
        {
            TestGame game = new TestGame(clock: () => k_Noon);
            game.Mall.Tick(k_Dt);
            IReadOnlyList<DailyBoard.Mission> missions = game.Mall.Missions.Missions;

            Assert.That(missions.Count, Is.EqualTo(5));
            Assert.That(missions.Select(m => m.Row.Id).Distinct().Count(), Is.EqualTo(5));
            Assert.That(missions.Any(m => m.Row.Area == RestaurantArea.k_Id), Is.False);
            Assert.That(missions.Where(m => m.Row.Area != null).GroupBy(m => m.Row.Area).Max(g => g.Count()), Is.LessThanOrEqualTo(2));
            Assert.That(game.Mall.Missions.Day, Is.EqualTo("2026-10-08"));
        }

        // 같은 날은 같은 다섯(그날의 씨앗)
        [Test]
        public void Daily_SameDay_PicksSameMissions()
        {
            TestGame a = new TestGame(clock: () => k_Noon);
            TestGame b = new TestGame(seed: 7, clock: () => k_Noon.AddHours(3));
            a.Mall.Tick(k_Dt);
            b.Mall.Tick(k_Dt);

            Assert.That(b.Mall.Missions.Missions.Select(m => m.Row.Id), Is.EqualTo(a.Mall.Missions.Missions.Select(m => m.Row.Id)));
        }

        // 하나 다 하면 받기로 점수, 점수가 닿은 상자만 열린다(코인 = 분어치 × 그 장의 1분 수입)
        [Test]
        public void Daily_ClaimGivesPoints_ChestOpensAtThreshold()
        {
            // 후보를 똥 치우기 하나로
            TestGame game = new TestGame(TestTables.Load("MissionTable", rows =>
            {
                foreach (JToken row in rows.Where(r => (string)r["id"] != "m_clean").ToList())
                {
                    row.Remove();
                }

                rows[0]["count"] = 1;
            }), clock: () => k_Noon);
            DailyBoard board = game.Mall.Missions;
            game.Mall.Tick(k_Dt);
            Assert.That(board.Missions.Count, Is.EqualTo(1));
            MissionChestTable first = board.Chests[0];
            Assert.That(board.TryOpen(first.Chest), Is.False, "점수가 모자라다");
            Assert.That(board.TryClaim(0), Is.False, "아직 안 했다");

            game.Bus.Publish(new Events.PoopsCleaned(game.Bakery, "manure", 1));
            Assert.That(board.ClaimableCount, Is.EqualTo(1));
            Assert.That(board.TryClaim(0), Is.True);
            Assert.That(board.TryClaim(0), Is.False, "한 번만");
            // 설계 57: 상자를 열 수 있어도 레드닷은 받을 미션이 있을 때만
            Assert.That(board.ClaimableCount, Is.EqualTo(0));
            Assert.That(board.Points, Is.EqualTo(game.Tables.Get<MissionTable>("m_clean").Points));

            double coins = game.State.Coins;
            Assert.That(board.TryOpen(first.Chest), Is.EqualTo(board.Points >= first.Points));
            Assert.That(game.State.Coins, Is.EqualTo(coins + first.Minutes * first.CoinsPerMinute));
            Assert.That(board.TryOpen(first.Chest), Is.False, "한 번만");
            Assert.That(board.TryOpen(board.Chests[1].Chest), Is.False);
        }

        // 7: 새벽 5시(missionResetHour)를 넘기면 새로 뽑고 점수 · 상자가 처음부터
        [Test]
        public void Daily_NewDayAtResetHour_RollsAgain()
        {
            DateTime now = new DateTime(2026, 10, 9, 4, 59, 0);
            TestGame game = new TestGame(clock: () => now);
            DailyBoard board = game.Mall.Missions;
            game.Mall.Tick(k_Dt);
            Assert.That(board.Day, Is.EqualTo("2026-10-08"), "5시 전은 전날");
            Assert.That(board.SecondsLeft, Is.EqualTo(60d).Within(1e-6));
            game.Bus.Publish(new Events.PoopsCleaned(game.Bakery, "manure", 100));
            game.Bus.Publish(new Events.BlessingChanged(game.State.Blessing, true));

            now = now.AddMinutes(1);
            game.Mall.Tick(k_Dt);

            Assert.That(board.Day, Is.EqualTo("2026-10-09"));
            Assert.That(board.Points, Is.EqualTo(0));
            Assert.That(board.Opened, Is.Empty);
            Assert.That(board.Missions.All(m => m.Progress == 0 && !m.Claimed), Is.True);
        }

        // 8: 퀘스트 걸음 · 진행과 오늘의 일(하루 · 진행 · 받음 · 점수 · 연 상자)이 저장되고 같은 날 다시 열면 이어진다
        [Test]
        public void Save_RoundTrip_KeepsQuestAndMissions()
        {
            TestGame game = new TestGame(clock: () => k_Noon);
            game.Mall.Tick(k_Dt);
            JumpTo(game, "q03");
            game.Bus.Publish(new Events.BakeryVisitorPaid(null, 10d, false));
            DailyBoard board = game.Mall.Missions;
            game.Bus.Publish(new Events.PoopsCleaned(game.Bakery, "manure", 100));
            int claimed = board.Missions.ToList().FindIndex(m => m.IsDone);

            if (claimed >= 0)
            {
                Assert.That(board.TryClaim(claimed), Is.True);
            }

            SaveData data = GameSave.Capture(game.State, game.Mall);
            TestGame loaded = new TestGame(clock: () => k_Noon.AddHours(2));
            GameSave.Apply(data, loaded.State, loaded.Mall, loaded.Tables);
            loaded.Mall.Tick(k_Dt);

            Assert.That(loaded.Mall.Quests.Current.Id, Is.EqualTo("q03"));
            Assert.That(loaded.Mall.Quests.Count, Is.EqualTo(1));
            DailyBoard back = loaded.Mall.Missions;
            Assert.That(back.Day, Is.EqualTo(board.Day));
            Assert.That(back.Missions.Select(m => (m.Row.Id, m.Progress, m.Claimed)), Is.EqualTo(board.Missions.Select(m => (m.Row.Id, m.Progress, m.Claimed))));
            Assert.That(back.Points, Is.EqualTo(board.Points));
        }

        // 2026-10-09: 걸음은 id로 돌아온다(행 번호가 어긋나도 — 표 순서를 바꾼 뒤의 저장)
        [Test]
        public void Save_RestoresQuestById_EvenIfIndexMoved()
        {
            TestGame game = new TestGame();
            SaveData data = GameSave.Capture(game.State, game.Mall);
            data.QuestId = "q23";
            data.QuestIndex = 3;

            GameSave.Apply(data, game.State, game.Mall, game.Tables);

            Assert.That(game.Mall.Quests.Current.Id, Is.EqualTo("q23"));
        }

        // 2026-10-09 리뷰: 유물을 다 모았으면 「유물 뽑기」 걸음은 할 수 없으니 다 된 것(옛 저장이 막히지 않게)
        [Test]
        public void Quest_ImpossibleStep_CountsAsDone()
        {
            TestGame game = new TestGame();
            JumpTo(game, "q13");
            Assert.That(game.Mall.Quests.IsDone, Is.False);

            SaveData data = GameSave.Capture(game.State, game.Mall);
            data.Relics = game.Tables.GetAll<RelicTable>().ToDictionary(relic => relic.Id, relic => relic.Values.Length);
            GameSave.Apply(data, game.State, game.Mall, game.Tables);

            Assert.That(game.State.Relics.Complete, Is.True);
            Assert.That(game.Mall.Quests.IsDone, Is.True);
        }

        // 옛 저장(퀘스트 · 오늘의 일 칸 없음)은 사슬 처음부터, 오늘의 일은 새로 뽑는다
        [Test]
        public void Save_OldFileWithoutGoals_StartsChainAndRolls()
        {
            TestGame game = new TestGame(clock: () => k_Noon);
            SaveData data = GameSave.Capture(game.State, game.Mall);
            data.QuestId = null;
            data.QuestIndex = 0;
            data.QuestProgress = 0;
            data.Missions = null;

            GameSave.Apply(data, game.State, game.Mall, game.Tables);
            game.Mall.Tick(k_Dt);

            Assert.That(game.Mall.Quests.Current.Id, Is.EqualTo("q27"));
            Assert.That(game.Mall.Missions.Missions.Count, Is.EqualTo(5));
        }
    }
}
