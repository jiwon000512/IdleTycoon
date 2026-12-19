using System;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using ZooTycoon.Core;

namespace ZooTycoon.Tests
{
    public sealed class DeliveryTests
    {
        private static TestGame WithHomes(int count = 1, int level = 0, int oven = 0, string blessing = null, double seconds = 0d)
        {
            TestGame game = new TestGame();
            SaveData save = GameSave.Capture(game.State, game.Mall);
            save.Coins = 100000d;
            save.Blessing = blessing;
            save.BlessingLeft = seconds;
            AreaSave bakery = save.Areas.Single(area => area.Id == BakeryArea.k_Id);
            bakery.Upgrades[OvenInteractable.k_Id] = oven;
            bakery.Unlocked.Add("b02");
            foreach (Resident resident in game.Mall.Village.Roster.Take(count))
            {
                save.Village.Homes.Add(new HomeSave { ResidentId = resident.Id, Level = level, Skill = 100 });
            }

            GameSave.Apply(save, game.State, game.Mall, game.Tables);
            return game;
        }

        private static Clerk Hire(WombatArea area, Interactable thing)
        {
            Candidate candidate = area.Candidates.First();
            Assert.That(area.TryHire(candidate, thing, area.WageFor(candidate, thing)), Is.True);
            return area.ClerkOf(thing);
        }

        private static ShelfInteractable AddShelf(BakeryArea bakery)
        {
            Assert.That(bakery.TryFindSpot(ShelfInteractable.k_Id, new Vector2(0f, -3f), out Vector2 spot), Is.True);
            Assert.That(bakery.TryBuy(ShelfInteractable.k_Id, spot), Is.True);
            return bakery.Shelves.Last();
        }

        [Test]
        public void NoHomes_NoDeliveryOrProductionBonus()
        {
            TestGame game = new TestGame();
            BreadTable bread = game.Bakery.UnlockedBreads[0];
            ShelfInteractable shelf = game.Bakery.Shelves[0];
            shelf.Put(bread, shelf.Capacity);
            double coins = game.State.Coins;
            game.Mall.Delivery.Tick(3600d);
            OfflineReport report = Offline.Settle(game.State, game.Mall, game.Tables, 3600d);
            Assert.That(report.Shipped, Is.Zero);
            Assert.That(game.Mall.Delivery.Elapsed, Is.Zero);
            Assert.That(game.State.Coins, Is.EqualTo(coins));
            Assert.That(shelf.Stock, Is.EqualTo(shelf.Capacity));
            Assert.That(game.Bakery.Ovens[0].BatchSize(bread), Is.EqualTo(bread.BatchSize));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Cart_ProtectsEachProductAcrossShelves_AndSharesOneLimit(bool sameBread)
        {
            TestGame game = WithHomes();
            Delivery delivery = game.Mall.Delivery;
            VillageTable config = game.Mall.Village.Config;
            BreadTable first = game.Bakery.UnlockedBreads[0];
            BreadTable second = sameBread ? first : game.Bakery.UnlockedBreads[1];
            ShelfInteractable a = game.Bakery.Shelves[0];
            ShelfInteractable b = AddShelf(game.Bakery);
            a.Put(first, a.Capacity);
            b.Put(second, b.Capacity);
            double before = game.State.Coins;
            delivery.Tick(config.DeliverySeconds - 0.25d);
            Assert.That(delivery.Shipped, Is.Zero);
            delivery.Tick(0.5d);
            Assert.That(delivery.Elapsed, Is.EqualTo(0.25d));
            Assert.That(delivery.LastCount, Is.EqualTo(config.DeliveryLimit));
            Assert.That(delivery.Shipped, Is.EqualTo(a.Capacity + b.Capacity - a.Stock - b.Stock));
            Assert.That(delivery.Revenue, Is.GreaterThan(0d).And.LessThan((a.Capacity - a.Stock) * first.Price + (b.Capacity - b.Stock) * second.Price));
            Assert.That(game.State.Coins, Is.EqualTo(before + delivery.Revenue));
            for (int i = 0; i < 4; i++)
            {
                delivery.Tick(config.DeliverySeconds);
            }

            Assert.That(game.Bakery.StockOf(first), Is.EqualTo(config.Reserve));
            Assert.That(game.Bakery.StockOf(second), Is.EqualTo(config.Reserve));
            Assert.That(delivery.LastCount, Is.Zero);
        }

        [Test]
        public void Evaluation_PausesClock_AndSavePreservesRemainderAndTotals()
        {
            TestGame game = WithHomes();
            Delivery delivery = game.Mall.Delivery;
            VillageTable config = game.Mall.Village.Config;
            ShelfInteractable shelf = game.Bakery.Shelves[0];
            shelf.Put(game.Bakery.UnlockedBreads[0], shelf.Capacity);
            delivery.Tick(config.DeliverySeconds + 0.125d);
            shelf.Put(shelf.Bread, shelf.Capacity);
            Assert.That(game.Bakery.Evaluation.TryStart(), Is.True);
            delivery.Tick(3600d);
            Assert.That(Offline.Settle(game.State, game.Mall, game.Tables, 3600d).Shipped, Is.Zero);
            Assert.That(delivery.Elapsed, Is.EqualTo(0.125d));
            Assert.That(shelf.Stock, Is.EqualTo(shelf.Capacity));

            TestGame loaded = new TestGame();
            GameSave.Apply(GameSave.Capture(game.State, game.Mall), loaded.State, loaded.Mall, loaded.Tables);
            Delivery restored = loaded.Mall.Delivery;
            Assert.That(restored.Elapsed, Is.EqualTo(delivery.Elapsed));
            Assert.That(restored.Revenue, Is.EqualTo(delivery.Revenue));
            Assert.That(restored.Shipped, Is.EqualTo(delivery.Shipped));
            OfflineReport report = Offline.Settle(loaded.State, loaded.Mall, loaded.Tables, config.DeliverySeconds - 0.125d);
            Assert.That(report.Shipped, Is.EqualTo(shelf.Capacity - config.Reserve));
            Assert.That(restored.Shipped, Is.EqualTo(delivery.Shipped + report.Shipped));
            Assert.That(restored.Revenue, Is.EqualTo(delivery.Revenue + report.Revenue));
            Assert.That(restored.Elapsed, Is.Zero);
        }

        [Test]
        public void ShortAbsences_KeepPartOfNextOrderAcrossReload()
        {
            TestGame game = WithHomes();
            Hire(game.Bakery, game.Bakery.Counter);
            PlazaConfigTable plaza = game.Tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main);
            plaza.BrowseChance = 0d;
            plaza.ArrivalSeconds = 6d;
            game.Bakery.Shelves[0].Put(game.Bakery.UnlockedBreads[0], 3);
            Assert.That(Offline.Settle(game.State, game.Mall, game.Tables, 4d).Sales, Is.Zero);
            SaveData save = GameSave.Capture(game.State, game.Mall);
            TestGame next = new TestGame(game.Tables);
            GameSave.Apply(save, next.State, next.Mall, next.Tables);
            Assert.That(Offline.Settle(next.State, next.Mall, next.Tables, 4d).Sales, Is.GreaterThan(0d));
            Assert.That(Offline.Settle(next.State, next.Mall, next.Tables, 4d).Sales, Is.GreaterThan(0d));
            Assert.That(next.Bakery.Shelves[0].Stock, Is.EqualTo(1));
        }

        [Test]
        public void CoincidentCheckoutAndDelivery_SellFirst_AndPayExactlyOnce()
        {
            TestGame game = WithHomes();
            Clerk clerk = Hire(game.Bakery, game.Bakery.Counter);
            PlazaConfigTable plaza = game.Tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main);
            plaza.BrowseChance = 0d;
            plaza.ArrivalSeconds = game.Mall.Village.Config.DeliverySeconds;
            ShelfInteractable shelf = game.Bakery.Shelves[0];
            shelf.Put(game.Bakery.UnlockedBreads[0], shelf.Capacity);
            double before = game.State.Coins;
            OfflineReport report = Offline.Settle(game.State, game.Mall, game.Tables, plaza.ArrivalSeconds);
            Assert.That(report.Shipped, Is.EqualTo(1));
            Assert.That(shelf.Stock, Is.EqualTo(game.Mall.Village.Config.Reserve));
            Assert.That(report.Sales - report.Revenue, Is.EqualTo(11d));
            Assert.That(report.Wages, Is.EqualTo(Math.Min(clerk.Wage, report.Sales)));
            Assert.That(game.State.Coins, Is.EqualTo(before + report.Sales - report.Wages));
            Assert.That(game.Mall.Payroll.UntilPayday, Is.EqualTo(plaza.ArrivalSeconds));
            game.Mall.Payroll.Tick(0.125d);
            Assert.That(game.State.Coins, Is.EqualTo(before + report.Coins));
        }

        [Test]
        public void SameQualityAndBlessing_InShopAndOffline_OnlyForRemainingTime()
        {
            TestGame game = WithHomes(3, 2, blessing: BlessingTable.k_Price, seconds: 10.25d);
            Hire(game.Bakery, game.Bakery.Counter);
            PlazaConfigTable plaza = game.Tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main);
            plaza.BrowseChance = 0d;
            plaza.ArrivalSeconds = 10.25d;
            BreadTable bread = game.Bakery.UnlockedBreads[1];
            game.Bakery.Shelves[0].Put(bread, 2);
            SaveData save = GameSave.Capture(game.State, game.Mall);
            OfflineReport report = Offline.Settle(game.State, game.Mall, game.Tables, 20.5d);
            double quality = 1d + 3d * game.Mall.Village.Config.QualityStep;
            double normal = Math.Round(bread.Price * quality, MidpointRounding.AwayFromZero);
            Assert.That(report.Sales, Is.EqualTo(Math.Round(bread.Price * quality * 1.5d) + normal));
            Assert.That(game.State.Blessing.Active, Is.Null);

            TestGame live = new TestGame();
            GameSave.Apply(save, live.State, live.Mall, live.Tables);
            double paid = 0d;
            live.Bus.Subscribe<Events.BakeryVisitorPaid>(e => paid += e.Coins);
            live.Bakery.Admit(live.Tables.GetAll<VisitorTable>().First(v => v.Role == VisitorRole.Customer));
            for (int i = 0; i < 600 && paid == 0d; i++)
            {
                live.Bakery.Tick(0.05d);
            }

            Assert.That(paid, Is.EqualTo(report.Sales - normal));
        }

        [Test]
        public void LargerBatch_OnlyUsesOneRecipe_ForOnlineAndOfflineProduction()
        {
            TestGame game = WithHomes(1, 1, 2);
            OvenInteractable oven = game.Bakery.Ovens[0];
            BreadTable bread = game.Bakery.UnlockedBreads[0];
            IngredientData ingredient = bread.Ingredients.Single();
            game.State.TrySpendItem(ingredient.Item, game.State.Count(ingredient.Item) - ingredient.Count);
            Assert.That(oven.TryStart(bread), Is.True);
            SaveData baking = GameSave.Capture(game.State, game.Mall);
            oven.Tick(bread.BakeSeconds);
            Assert.That(oven.Ready, Is.EqualTo(bread.BatchSize + 2 * game.Mall.Village.Config.BatchStep));

            TestGame away = new TestGame();
            GameSave.Apply(baking, away.State, away.Mall, away.Tables);
            Hire(away.Bakery, away.Bakery.Ovens[0]);
            OfflineReport report = Offline.Settle(away.State, away.Mall, away.Tables, 3600d);
            Assert.That(report.Shipped + away.Bakery.Shelves.Sum(s => s.Stock), Is.EqualTo(oven.Ready));
            Assert.That(report.Shipped, Is.GreaterThan(0));
            Assert.That(away.Mall.Delivery.LastCount, Is.EqualTo(report.Shipped));
            Assert.That(report.Revenue, Is.EqualTo(report.Sales));
            Assert.That(away.State.Count(ingredient.Item), Is.Zero);
            Assert.That(away.Bakery.Ovens[0].IsEmpty, Is.True);
        }

        [Test]
        public void HouseUpgrade_ImprovesBothHarvestPaths()
        {
            TestGame game = WithHomes(1, 1);
            FarmArea farm = game.Mall.Farm;
            PlotInteractable plot = farm.Plots.First(p => p.IsTilled);
            CropTable crop = farm.UnlockedCrops[0];
            plot.Plant(crop, true);
            plot.Tick(crop.GrowSeconds);
            SaveData ripe = GameSave.Capture(game.State, game.Mall);
            int before = game.State.Count(crop.Item);
            plot.Harvest(game.State, new SequenceRandom(0.9d));
            int gained = game.State.Count(crop.Item) - before;
            Assert.That(gained, Is.EqualTo(crop.Yield + game.Mall.Village.Config.HarvestStep));

            TestGame away = new TestGame();
            GameSave.Apply(ripe, away.State, away.Mall, away.Tables);
            Hire(away.Mall.Farm, away.Mall.Farm.Barn);
            double trip = away.Tables.Get<ConfigTable>(ConfigTable.k_OfflineTripSeconds).Value;
            OfflineReport report = Offline.Settle(away.State, away.Mall, away.Tables, trip);
            Assert.That(report.Items[crop.Item], Is.EqualTo(gained));
        }

        [TestCase(BlessingTable.k_Visitors, 0.1d)]
        [TestCase(BlessingTable.k_Grow, 59.99999999999999d)]
        [TestCase(BlessingTable.k_Bake, 120.125d)]
        [TestCase(BlessingTable.k_Checkout, 300d)]
        [Timeout(10000)]
        public void EightHours_FractionalBoundaries_SettleOnce(string effect, double seconds)
        {
            TestGame game = WithHomes(3, 1, 2, effect, seconds);
            Hire(game.Bakery, game.Bakery.Counter);
            Hire(game.Bakery, game.Bakery.Ovens[0]);
            Hire(game.Mall.Farm, game.Mall.Farm.Barn);
            game.Mall.Delivery.Tick(0.125d);
            double coins = game.State.Coins;
            OfflineReport report = Offline.Settle(game.State, game.Mall, game.Tables, 28800.125d);
            Assert.That(report.Seconds, Is.EqualTo(28800d));
            Assert.That(report.Sales, Is.GreaterThan(report.Revenue));
            Assert.That(report.Shipped, Is.GreaterThan(0).And.LessThanOrEqualTo(480 * game.Mall.Village.Config.DeliveryLimit));
            Assert.That(report.Revenue, Is.EqualTo(game.Mall.Delivery.Revenue));
            Assert.That(report.Wages, Is.EqualTo(Math.Min(report.Sales, 480 * game.Mall.Payroll.Clerks.Sum(c => c.Wage))));
            Assert.That(game.State.Coins, Is.EqualTo(coins + report.Coins));
            Assert.That(game.State.Blessing.Active, Is.Null);
            Assert.That(game.Mall.Delivery.Elapsed, Is.EqualTo(0.125d));
        }
    }
}
