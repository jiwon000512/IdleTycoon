using System;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using ZooTycoon.Core;

namespace ZooTycoon.Tests
{
    // 설계 43 검증 3 · 4: 오프라인 정산(공식 근사)과 실제 시뮬 대조
    public sealed class OfflineTests
    {
        // 계산대 · 오븐에 점원, 웜뱃은 농장으로(가게는 점원만 돈다)
        private static TestGame Staffed(int skill, int seed = 1)
        {
            TestGame game = new TestGame(seed: seed);
            game.Hire(game.Bakery, game.Bakery.Counter, skill);
            game.Hire(game.Bakery, game.Bakery.Ovens[0], skill);
            game.Bus.Publish(new Events.Passed(game.Bakery, FarmArea.k_Id));
            return game;
        }

        // 빵 셋: 별 1(오븐 · 진열대 셋까지), 오븐마다 다른 빵, 재료는 넉넉히
        private static TestGame ThreeBreads(int skill, int seed = 1)
        {
            TestGame game = new TestGame(seed: seed);
            BakeryArea bakery = game.Bakery;
            SaveData data = GameSave.Capture(game.State, game.Mall);
            data.Stars[bakery.Id] = 1;
            GameSave.Apply(data, game.State, game.Mall, game.Tables);
            game.State.AddCoins(1000000d);
            game.State.AddItem("wheat", 100000);
            game.State.AddItem("strawberry", 100000);
            game.Bus.Publish(new Events.Passed(bakery, FarmArea.k_Id));

            // 입구 구멍 곁은 피해 안쪽 줄부터 놓고, 자리가 없으면 옆 칸을 판다
            foreach (string kind in new[] { OvenInteractable.k_Id, OvenInteractable.k_Id, ShelfInteractable.k_Id, ShelfInteractable.k_Id })
            {
                while (!bakery.Grid.Cells.Where(c => c.Row > 0).OrderByDescending(c => c.Row).ThenBy(c => Math.Abs(c.Col))
                    .Any(c => bakery.TryFindSpot(kind, bakery.Layout.Cells.CellCenter(c), out Vector2 spot) && Vector2.Distance(spot, bakery.Layout.HoleFloor) > 1.8f && bakery.TryBuy(kind, spot)))
                {
                    bakery.Grid.Dig(bakery.Grid.Frontier().OrderBy(c => c.Row).ThenBy(c => Math.Abs(c.Col)).First());
                }
            }

            game.Hire(bakery, bakery.Counter, skill);

            // 크루아상 · 케이크는 그 빵을 구울 오븐에서 연다(굽기 시트의 해금 칩은 그 오븐에 바로 굽는다)
            for (int i = 0; i < 3; i++)
            {
                string bread = "b0" + (i + 1);
                Assert.That(i == 0 || bakery.TryChoose(ActionTable.k_Bake, bakery.Ovens[i], bread), Is.True);
                Assert.That(game.Hire(bakery, bakery.Ovens[i], skill).TrySetProduct(bread), Is.True);
            }

            return game;
        }

        [Test]
        public void MissedRequests_ReliefStartsAfterGraceAndReachesCap()
        {
            double Sales(double seconds, double grace, bool relieve = true, double elapsed = 0d)
            {
                TestGame game = Staffed(60);
                if (elapsed > 0d)
                {
                    SaveData data = GameSave.Capture(game.State, game.Mall);
                    data.OfflineElapsed = elapsed;
                    data.OfflineFirstPayday = data.UntilPayday;
                    game = new TestGame();
                    GameSave.Apply(data, game.State, game.Mall, game.Tables);
                }

                game.Bakery.ClerkConfig.OfflineIdleGraceSeconds = grace;
                if (!relieve)
                {
                    // 유예 길이는 첫 근무의 평균도 바꾸므로, 대조군은 같은 구간에서 상한만 없앤다.
                    game.Bakery.ClerkConfig.OfflineIdleChanceMax = 1d;
                }

                return Offline.Settle(game.State, game.Mall, game.Tables, seconds).Sales;
            }

            ClerkConfigTable config = Staffed(60).Bakery.ClerkConfig;
            double start = config.OfflineIdleGraceSeconds;
            double middle = start + config.OfflineIdleRampSeconds / 2d;
            double end = start + config.OfflineIdleRampSeconds;
            Assert.That(Sales(start, start), Is.EqualTo(Sales(start, start, false)));
            Assert.That(Sales(middle, start), Is.GreaterThan(Sales(middle, start, false)).And.LessThan(Sales(middle, 0d)));
            // 이미 지급한 앞 구간의 매출은 다시 쓰지 않는다. 완화가 끝난 뒤 같은 구간의 매출을 비교한다.
            Assert.That(Sales(start, start, elapsed: end), Is.EqualTo(Sales(start, 0d, elapsed: end)));
            Assert.That(Sales(start, start, elapsed: end), Is.GreaterThan(Sales(start, start, false, end)));
        }

        [Test]
        public void Return_ReloadAndPassiveVisitKeepShift_DirectWorkAfterCareTimeRestartsIt()
        {
            TestGame game = Staffed(60);
            double care = game.Bakery.ClerkConfig.OfflineCareSeconds;
            Offline.Settle(game.State, game.Mall, game.Tables, 600d);
            FarmArea farm = game.Mall.Farm;
            PlotInteractable plot = farm.Plots.First(p => p.IsTilled);
            Assert.That(farm.TryChoose(ActionTable.k_Plant, plot, farm.UnlockedCrops.First().Id), Is.True);
            game.Mall.Tick(1d);
            SaveData data = GameSave.Capture(game.State, game.Mall);
            Assert.That(data.OfflineElapsed, Is.EqualTo(600d));

            TestGame next = new TestGame();
            GameSave.Apply(data, next.State, next.Mall, next.Tables);
            Offline.Settle(next.State, next.Mall, next.Tables, 300d);
            for (int i = 0; i < care + 1d; i++)
            {
                next.Mall.Tick(1d);
            }

            Assert.That(GameSave.Capture(next.State, next.Mall).OfflineElapsed, Is.EqualTo(900d));
            next.Bus.Publish(new Events.OwnerWorked(automatic: true));
            Assert.That(GameSave.Capture(next.State, next.Mall).OfflineElapsed, Is.EqualTo(900d));
            FarmArea field = next.Mall.Farm;
            PlotInteractable empty = field.Plots.First(p => p.IsTilled && p.IsEmpty);
            Assert.That(field.TryChoose(ActionTable.k_Plant, empty, field.UnlockedCrops.First().Id), Is.True);
            Assert.That(GameSave.Capture(next.State, next.Mall).OfflineElapsed, Is.Zero);

            Offline.Settle(next.State, next.Mall, next.Tables, 60d);
            next.Bus.Publish(new Events.OwnerWorked());
            for (int i = 0; i < care; i++)
            {
                next.Mall.Tick(1d);
            }

            Assert.That(GameSave.Capture(next.State, next.Mall).OfflineElapsed, Is.Zero);
        }

        [Test]
        public void Return_UnlockAloneDoesNotStartNewShift_BakingDoes()
        {
            TestGame game = new TestGame();
            game.State.AddCoins(100000d);
            game.Hire(game.Bakery, game.Bakery.Counter, 100);
            game.State.TrySpendItem("wheat", game.State.Count("wheat"));
            Offline.Settle(game.State, game.Mall, game.Tables, 600d);
            for (int i = 0; i <= game.Bakery.ClerkConfig.OfflineCareSeconds; i++)
            {
                game.Mall.Tick(1d);
            }

            OvenInteractable oven = game.Bakery.Ovens.First();
            Assert.That(game.Bakery.TryChoose(ActionTable.k_Bake, oven, game.Bakery.NextBread.Id), Is.True);
            Assert.That(oven.IsEmpty, Is.True);
            Assert.That(GameSave.Capture(game.State, game.Mall).OfflineElapsed, Is.EqualTo(600d));
            game.State.AddItem("wheat", 10);
            Assert.That(game.Bakery.TryChoose(ActionTable.k_Bake, oven, "b01"), Is.True);
            Assert.That(GameSave.Capture(game.State, game.Mall).OfflineElapsed, Is.Zero);
        }

        [Test]
        public void Return_UnpaidWagesCarryOnlyWithinTheShift_NeverSpendWallet()
        {
            TestGame game = new TestGame();
            game.Hire(game.Bakery, game.Bakery.Counter, 100);
            double wallet = game.State.Coins;
            double period = game.Bakery.ClerkConfig.WagePeriodSeconds;
            Offline.Settle(game.State, game.Mall, game.Tables, period);
            SaveData save = GameSave.Capture(game.State, game.Mall);
            Assert.That(save.OfflineUnpaid, Is.Positive);
            Assert.That(game.State.Coins, Is.EqualTo(wallet));

            TestGame next = new TestGame();
            GameSave.Apply(save, next.State, next.Mall, next.Tables);
            next.Bakery.Shelves[0].Put(next.Tables.Get<BreadTable>("b01"), 6);
            OfflineReport report = Offline.Settle(next.State, next.Mall, next.Tables, period / 2d);
            Assert.That(report.Sales, Is.Positive);
            Assert.That(report.Wages, Is.EqualTo(Math.Min(report.Sales, save.OfflineUnpaid)));
            Assert.That(next.State.Coins, Is.EqualTo(wallet + report.Coins));
        }

        [Test]
        public void Return_UpgradedCounterAndSplitVisitsKeepLongShift()
        {
            TestGame game = Staffed(60);
            game.State.AddItem("wheat", 100000);
            SaveData start = GameSave.Capture(game.State, game.Mall);
            double Sales(int level, double duration, double step)
            {
                start.Areas.Single(a => a.Id == BakeryArea.k_Id).Upgrades[CounterInteractable.k_Id] = level;
                TestGame next = new TestGame();
                GameSave.Apply(start, next.State, next.Mall, next.Tables);
                double total = 0d;
                for (double t = 0d; t < duration; t += step)
                {
                    total += Offline.Settle(next.State, next.Mall, next.Tables, Math.Min(step, duration - t)).Sales;
                }

                return total;
            }

            double grace = game.Bakery.ClerkConfig.OfflineIdleGraceSeconds;
            double end = grace + game.Bakery.ClerkConfig.OfflineIdleRampSeconds;
            double night = game.Tables.Get<ConfigTable>(ConfigTable.k_OfflineMaxSeconds).Value;
            double basic = Sales(0, night, night);
            double upgraded = Sales(1, night, night);
            Assert.That(upgraded, Is.GreaterThan(basic).And.LessThan(basic * 2d));
            Assert.That(Sales(0, night, grace), Is.EqualTo(basic).Within(10).Percent);
            Assert.That(Sales(1, night, grace), Is.EqualTo(upgraded).Within(10).Percent);
            Assert.That(Sales(0, grace, grace / 8d), Is.EqualTo(Sales(0, grace, grace)));
            Assert.That(Sales(1, end, grace), Is.EqualTo(Sales(1, end, end)));
        }

        [Test]
        public void FarmBonus_UsesSeparateChanceOnReturn()
        {
            TestGame game = new TestGame();
            FarmArea farm = game.Mall.Farm;
            farm.Config.BonusChance = 1d;
            farm.Config.OfflineBonusChance = 0d;
            PlotInteractable plot = farm.Plots.First(p => p.IsTilled);
            int initial = game.State.Count(farm.Config.BonusItem);
            plot.Plant(farm.UnlockedCrops[0], false);
            plot.Tick(3600d);
            plot.Harvest(game.State, new SequenceRandom(new[] { 0.5d }));
            Assert.That(game.State.Count(farm.Config.BonusItem), Is.EqualTo(initial + 1));

            game.Hire(farm, farm.Barn, 100);
            Offline.Settle(game.State, game.Mall, game.Tables, 600d);
            Assert.That(game.State.Count(farm.Config.BonusItem), Is.EqualTo(initial + 1));
            farm.Config.OfflineBonusChance = 1d;
            Offline.Settle(game.State, game.Mall, game.Tables, 600d);
            Assert.That(game.State.Count(farm.Config.BonusItem), Is.GreaterThan(initial + 1));
        }

        [Test]
        public void Settle_WithoutClerks_EarnsNothing()
        {
            TestGame game = new TestGame();
            double coins = game.State.Coins;

            OfflineReport report = Offline.Settle(game.State, game.Mall, game.Tables, 3600d);

            Assert.That(report.Sales, Is.EqualTo(0d));
            Assert.That(report.Items, Is.Empty);
            Assert.That(game.State.Coins, Is.EqualTo(coins));
        }

        // 오븐 점원이 없으면 진열 재고까지만 팔고, 월급은 판 돈 안에서만 낸다(D3)
        [Test]
        public void Settle_CounterClerkOnly_SellsShelfStockAndPaysWithinSales()
        {
            TestGame game = new TestGame();
            BakeryArea bakery = game.Bakery;
            bakery.Shelves[0].Put(game.Tables.Get<BreadTable>("b01"), 6);
            game.Hire(bakery, bakery.Counter, 100);
            double coins = game.State.Coins;

            OfflineReport report = Offline.Settle(game.State, game.Mall, game.Tables, 3600d);

            Assert.That(report.Sales, Is.EqualTo(60d));
            Assert.That(report.Wages, Is.EqualTo(60d));
            Assert.That(bakery.Shelves[0].Stock, Is.EqualTo(0));
            Assert.That(game.State.Coins, Is.EqualTo(coins));
        }

        // 밀이 바닥나면 거기서 굽기가 멈춘다(밀 10개 = 식빵 30개)
        [Test]
        public void Settle_RunsOutOfWheat_StopsBaking()
        {
            TestGame game = Staffed(100);
            game.State.TrySpendItem("wheat", game.State.Count("wheat") - 10);

            OfflineReport report = Offline.Settle(game.State, game.Mall, game.Tables, 28800d);

            Assert.That(game.State.Count("wheat"), Is.EqualTo(0));
            Assert.That(report.Items["wheat"], Is.EqualTo(-10));
            Assert.That(report.Sales, Is.EqualTo(300d).Within(10d));
        }

        // 2026-10-08 밸런스방: 딸기가 0이면 케이크 오븐만 멈추고 식빵 오븐은 그대로 판다(전에는 재료 하나가 모든 빵을 0으로 만들었다)
        [Test]
        public void Settle_LackingIngredient_StopsOnlyItsBread()
        {
            double Sales(bool cake)
            {
                TestGame game = Staffed(100);
                BakeryArea bakery = game.Bakery;
                game.State.AddCoins(10000d);
                game.State.TrySpendItem("strawberry", game.State.Count("strawberry"));
                Assert.That(bakery.TryBuy(OvenInteractable.k_Id, bakery.Layout.OvenBase(new Cell(-1, 3))), Is.True);
                OvenInteractable second = bakery.Ovens[1];
                // 크루아상 · 케이크를 연다(굽기 시트의 해금 칩)
                Assert.That(bakery.TryChoose(ActionTable.k_Bake, second, "b02"), Is.True);
                Assert.That(bakery.TryChoose(ActionTable.k_Bake, second, "b03"), Is.True);

                if (cake)
                {
                    Assert.That(game.Hire(bakery, second, 100).TrySetProduct("b03"), Is.True);
                }

                Assert.That(game.State.Count("strawberry"), Is.EqualTo(0));
                return Offline.Settle(game.State, game.Mall, game.Tables, 3600d).Sales;
            }

            double bread = Sales(false);
            double withCake = Sales(true);

            Assert.That(bread, Is.GreaterThan(1000d));
            Assert.That(withCake, Is.GreaterThan(bread * 0.5));
        }

        [Test]
        public void Settle_ClampsToMaxAndIgnoresNegative()
        {
            TestGame game = Staffed(100);

            Assert.That(Offline.Settle(game.State, game.Mall, game.Tables, -50d).Seconds, Is.EqualTo(0d));
            Assert.That(Offline.Settle(game.State, game.Mall, game.Tables, 100000d).Seconds, Is.EqualTo(28800d));
        }

        // 점원 없는 오븐 · 밭은 시간만큼 흐르고, 축복 · 행상 · 월급날도 흐른다
        [Test]
        public void Settle_AdvancesTimers()
        {
            TestGame game = new TestGame();
            BakeryArea bakery = game.Bakery;
            BreadTable bread = game.Tables.Get<BreadTable>("b01");
            Assert.That(bakery.Ovens[0].TryStart(bread), Is.True);
            PlotInteractable plot = game.Mall.Farm.Plots.First(p => p.IsTilled);
            plot.Plant(game.Tables.GetAll<CropTable>()[0], false);
            Assert.That(game.Mall.Plaza.Statue.TryPray(), Is.True);
            double until = game.Mall.Plaza.Merchant.UntilNext;

            Offline.Settle(game.State, game.Mall, game.Tables, 1000d);

            Assert.That(bakery.Ovens[0].Ready, Is.EqualTo(bread.BatchSize));
            Assert.That(plot.IsRipe, Is.True);
            Assert.That(game.State.Blessing.Active, Is.Null);
            Assert.That(game.Mall.Plaza.Merchant.UntilNext, Is.EqualTo(900d - (1000d - until) % 900d).Within(1e-6));
        }

        // 검증 4: 같은 배치로 실제 시뮬 20분(씨앗 여섯의 평균)과 Settle(20분)의 판 돈이 ±10% 안.
        // 씨앗 하나는 딴짓 난수로 ±13%쯤 흔들린다(일머리 60, 2026-10-04: 시뮬 720~1030 · 평균 877, 공식 885)
        // 빵 셋: 2026-10-09 밸런스방 — 굽는 몫대로 나누던 공식은 시뮬보다 24% 적었다(손님은 빵을 비중으로 고른다)
        [TestCase(100, false)]
        [TestCase(60, false)]
        [TestCase(30, false)]
        [TestCase(100, true)]
        [TestCase(60, false, true)]
        public void Settle_MatchesSimulation(int skill, bool threeBreads, bool upgraded = false)
        {
            const double seconds = 1200d;
            const double dt = 0.05;
            // 강화 계산대는 기존 여섯 판과 추가 표본을 포함한 서른 판을 모두 검사한다.
            int seeds = upgraded ? 30 : 6;
            double sales = 0d;
            double firstSix = 0d;

            for (int seed = 1; seed <= seeds; seed++)
            {
                TestGame sim = Create(seed);
                sim.Bus.Subscribe<Events.BakeryVisitorPaid>(e => sales += e.Coins);
                sim.Bus.Subscribe<Events.Tipped>(e => sales += e.Coins);

                for (double t = 0d; t < seconds; t += dt)
                {
                    sim.Mall.Tick(dt);
                }

                if (seed == 6)
                {
                    firstSix = sales / seed;
                }
            }

            TestGame Create(int seed)
            {
                TestGame game = threeBreads ? ThreeBreads(skill, seed) : Staffed(skill, seed);
                if (!upgraded)
                {
                    return game;
                }

                SaveData data = GameSave.Capture(game.State, game.Mall);
                data.Areas.Single(a => a.Id == BakeryArea.k_Id).Upgrades[CounterInteractable.k_Id] = 1;
                TestGame next = new TestGame(seed: seed);
                GameSave.Apply(data, next.State, next.Mall, next.Tables);
                return next;
            }

            TestGame model = Create(1);
            OfflineReport report = Offline.Settle(model.State, model.Mall, model.Tables, seconds);

            TestContext.WriteLine($"씨앗 {seeds}개 평균 매출 {sales / seeds:F1}, 정산 {report.Sales:F1}");
            Assert.That(report.Sales, Is.EqualTo(firstSix).Within(10).Percent);
            if (upgraded)
            {
                Assert.That(report.Sales, Is.EqualTo(sales / seeds).Within(10).Percent);
            }
        }
    }
}
