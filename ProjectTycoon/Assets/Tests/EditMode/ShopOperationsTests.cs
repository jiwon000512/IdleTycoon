using System;
using System.Linq;
using System.Numerics;
using Newtonsoft.Json;
using NUnit.Framework;
using ZooTycoon.Core;

namespace ZooTycoon.Tests
{
    public sealed class ShopOperationsTests
    {
        private TestGame m_game;
        private Mall Mall => m_game.Mall;
        private RestaurantArea Shop => Mall.Restaurant;
        private CuttingBoardInteractable Board => Shop.Boards[0];
        private TankInteractable Tank => Shop.Tanks[0];
        private ZooState State => m_game.State;
        private Hands Hands => Mall.Wombat.Worker.Hands;
        private DishTable Dish => m_game.Tables.Get<DishTable>("dish_crucian");

        [SetUp]
        public void Create()
        {
            m_game = new TestGame();
            m_game.Tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).ArrivalSeconds = 1000d;
            State.AddCoins(100000d);
            SaveData save = GameSave.Capture(State, Mall);
            save.Areas.Single(area => area.Id == Shop.Id).Open = true;
            GameSave.Apply(save, State, Mall, m_game.Tables);
            Mall.Start(Shop.Id);
            Mall.Wombat.Mover.Place(new Vector2(-2.6f, -4f));
        }

        private void Fill(int count)
        {
            foreach (DishTable kind in Shop.Dishes)
            {
                State.TrySpendItem(kind.Fish, State.Count(kind.Fish));
            }

            State.AddItem(Dish.Fish, count);
            Mall.Wombat.Mover.Place(Tank.Position - Vector2.UnitY * 0.6f);
            Mall.Tick(0.05d);
            Mall.Wombat.Mover.Place(new Vector2(-2.6f, -4f));
            Mall.Tick(0.05d);
            Assert.That(Tank.Stock, Is.EqualTo(count));
        }

        private RestaurantVisitor Order()
        {
            Shop.Admit(m_game.Tables.GetAll<VisitorTable>().First(v => v.Role == VisitorRole.Customer));
            return Shop.Visitors.Last();
        }

        private void Until(Func<bool> done)
        {
            for (int i = 0; i < 1800 && !done(); i++)
            {
                Mall.Tick(0.05d);
            }

            Assert.That(done(), Is.True, "기대하던 주문 단계에 닿지 못했다.");
        }

        private TestGame Reload()
        {
            TestGame loaded = new TestGame();
            GameSave.Apply(JsonConvert.DeserializeObject<SaveData>(m_game.Json()), loaded.State, loaded.Mall, loaded.Tables);
            return loaded;
        }

        [Test]
        public void Rod_PaysOncePerStep_StopsAtMax_AndRestores()
        {
            FishingArea fishing = Mall.Fishing;
            TestGame closed = new TestGame(openPlaza: false);
            closed.State.AddCoins(10000);
            Assert.That(closed.Mall.Fishing.TryUpgradeRod(), Is.False);
            double start = State.Coins;
            double spent = 0d;
            foreach (RodStepData next in fishing.Config.Rod.Steps)
            {
                Assert.That(fishing.TryUpgradeRod(), Is.True);
                spent += next.Cost;
                Assert.That(fishing.ReelSpeed, Is.EqualTo(next.Reel));
                Assert.That(State.Coins, Is.EqualTo(start - spent));
            }

            Assert.That(fishing.TryUpgradeRod(), Is.False);
            Assert.That(State.Coins, Is.EqualTo(start - spent));
            Assert.That(Reload().Mall.Fishing.ReelSpeed, Is.EqualTo(fishing.ReelSpeed));
        }

        [Test]
        public void Rod_RequiresFundsAndIdleLine()
        {
            FishingArea fishing = Mall.Fishing;
            State.TrySpendCoins(State.Coins);
            Assert.That(fishing.TryUpgradeRod(), Is.False);
            Mall.Start(fishing.Id);
            State.AddCoins(fishing.NextRod.Cost);
            Mall.Wombat.Mover.Place(new Vector2(0f, fishing.Layout.LandOf(0).YMin + 0.4f));
            Mall.Tick(0.05d);
            Assert.That(fishing.TryInteract(), Is.True);
            Assert.That(fishing.TryUpgradeRod(), Is.False);
            Assert.That(fishing.RodLevel, Is.Zero);
        }

        [Test]
        public void Chef_ServesOnlyReservedOrdersAndEarnsFirstStar()
        {
            m_game.Hire(Shop, Board, 100);
            Fill(3);
            Assert.That(Shop.Evaluation.TryStart(), Is.True);
            Assert.That(Shop.CanLeave, Is.False);
            RestaurantVisitor[] party = { Order(), Order(), Order() };
            Until(() => party.All(order => order.Paid));
            Assert.That(Shop.CanLeave, Is.True);
            Assert.That(State.Stars.Count(Shop.Id), Is.EqualTo(1));
            Assert.That(State.Stars.Count(Mall.Bakery.Id), Is.Zero);
            Assert.That(Tank.Stock, Is.Zero);
            Assert.That(Tank.Reserved, Is.Zero);
            Assert.That(Board.Orders, Is.Empty);
            Assert.That(Reload().Mall.Restaurant.Clerks.Count, Is.EqualTo(1));
        }

        [Test]
        public void Chef_TwoBoards_ServeDistinctOrdersWhileOwnerIsAway()
        {
            Assert.That(Shop.TryFindSpot(CuttingBoardInteractable.k_Id, new Vector2(-1.8f, -3.6f), out Vector2 spot), Is.True);
            Assert.That(Shop.TryBuy(CuttingBoardInteractable.k_Id, spot), Is.True);
            foreach (CuttingBoardInteractable board in Shop.Boards)
            {
                m_game.Hire(Shop, board, 100);
            }

            Fill(2);
            Mall.Start(Mall.Bakery.Id);
            RestaurantVisitor first = Order();
            RestaurantVisitor second = Order();
            Until(() => first.Dish != null && second.Dish != null);
            Assert.That(Shop.Boards.All(b => b.Orders.Count == 1), Is.True);
            Until(() => first.Paid && second.Paid);
            Assert.That(Tank.Stock, Is.Zero);
            Assert.That(Shop.TryStore(Shop.Boards.Last()), Is.True);
            Assert.That(Shop.Clerks.Count, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Chef_FiringDuringDelivery_HandsOffWithoutCreatingAnotherFish(bool cut)
        {
            Clerk chef = m_game.Hire(Shop, Board, 100);
            Fill(1);
            RestaurantVisitor order = Order();
            Until(() => chef.Worker.Hands.Order == order && order.Cut == cut);
            int before = State.Count(Dish.Fish);
            TestGame loaded = Reload();
            Assert.That(loaded.State.Count(Dish.Fish), Is.EqualTo(before + 1));
            Assert.That(loaded.Mall.Restaurant.Tanks[0].Stock, Is.Zero);
            Assert.That(State.Count(Dish.Fish), Is.EqualTo(before));
            Shop.Fire(chef, FireReason.Fired);
            Assert.That(Board.OnBoard, Is.SameAs(order));
            Assert.That(chef.Worker.Hands.Empty, Is.True);
            Mall.Wombat.Mover.Place(Board.WorkerSpot);
            Until(() => Hands.Order == order && order.Cut);
            Mall.Wombat.Mover.Place(order.Table.Position - Vector2.UnitY * 0.5f);
            Until(() => order.Paid);
            Assert.That(Reload().State.Count(Dish.Fish), Is.EqualTo(before));
        }

        [Test]
        public void Chef_OwnerTakesFishFirst_NoDoubleReservation()
        {
            Clerk chef = m_game.Hire(Shop, Board, 100);
            Fill(1);
            RestaurantVisitor order = Order();
            Until(() => Tank.Reserved == 1);
            Mall.Wombat.Mover.Place(Tank.Position - Vector2.UnitY * 0.6f);
            Until(() => Hands.Order == order);
            Mall.Wombat.Mover.Place(Board.WorkerSpot);
            Until(() => order.Paid);
            Assert.That(chef.Worker.Hands.Order, Is.Null);
            Assert.That(Hands.Order, Is.Null);
            Assert.That(Tank.Stock, Is.Zero);
            Assert.That(Tank.Reserved, Is.Zero);
        }

        [Test]
        public void Kitchen_LeavingWithFishDuringAnotherCut_HandsOverBoth()
        {
            m_game.Hire(Shop, Board, 100);
            Fill(2);
            RestaurantVisitor first = Order();
            RestaurantVisitor second = Order();
            Until(() => Board.OnBoard != null && Tank.Reserved == 1);
            Mall.Wombat.Mover.Place(Tank.Position - Vector2.UnitY * 0.6f);
            Until(() => Hands.Order != null);
            Mall.Start(Mall.Bakery.Id);
            Assert.That(Hands.Empty, Is.True);
            Until(() => first.Paid && second.Paid);
            Assert.That(Tank.Stock, Is.Zero);
        }

        [Test]
        public void Kitchen_SecondChefTakesOverEvenWhileOwnerStaysInside()
        {
            Assert.That(Shop.TryFindSpot(CuttingBoardInteractable.k_Id, new Vector2(-1.8f, -3.6f), out Vector2 spot), Is.True);
            Assert.That(Shop.TryBuy(CuttingBoardInteractable.k_Id, spot), Is.True);
            foreach (CuttingBoardInteractable board in Shop.Boards)
            {
                m_game.Hire(Shop, board, 100);
            }

            Fill(1);
            RestaurantVisitor order = Order();
            Until(() => Shop.Clerks.Any(c => c.Worker.Hands.Order == order && order.Cut));
            Shop.Fire(Shop.Clerks.Single(c => c.Worker.Hands.Order == order), FireReason.Fired);
            Until(() => order.Paid);
            Assert.That(Shop.Clerks.Count, Is.EqualTo(1));
            Assert.That(Shop.Boards.All(b => b.Orders.Count == 0), Is.True);
            Assert.That(Tank.Stock, Is.Zero);
        }

        [Test]
        public void Kitchen_OneChefCoversTwoBoardsAfterHiring()
        {
            Assert.That(Shop.TryFindSpot(CuttingBoardInteractable.k_Id, new Vector2(-1.8f, -3.6f), out Vector2 spot), Is.True);
            Assert.That(Shop.TryBuy(CuttingBoardInteractable.k_Id, spot), Is.True);
            Fill(2);
            RestaurantVisitor first = Order();
            RestaurantVisitor second = Order();
            Until(() => first.Dish != null && second.Dish != null);
            m_game.Hire(Shop, Board, 100);
            Mall.Start(PlazaArea.k_Id);
            Until(() => first.Paid && second.Paid);
            Assert.That(Shop.Boards.All(b => b.Orders.Count == 0), Is.True);
        }

        [Test]
        public void Kitchen_CannotStoreTankWhileACustomerApproaches()
        {
            Assert.That(Shop.TryFindSpot(TankInteractable.k_Id, new Vector2(-1.8f, -3.6f), out Vector2 spot), Is.True);
            Assert.That(Shop.TryBuy(TankInteractable.k_Id, spot), Is.True);
            Fill(2);
            RestaurantVisitor order = Order();
            Until(() => order.Tank != null);
            Assert.That(Shop.CheckStore(order.Tank), Is.EqualTo(StoreCheck.Busy));
            Assert.That(Shop.TryStore(order.Tank), Is.False);
            Assert.That(Tank.Stock, Is.EqualTo(2));
            Assert.That(State.Count(Dish.Fish), Is.Zero);
        }

        [Test]
        public void Kitchen_BreadWaitsAtDoor_EvenAfterSaving()
        {
            Mall.Start(Mall.Bakery.Id);
            BreadTable bread = Mall.Bakery.UnlockedBreads.First();
            Hands.Add(bread, 1, null);
            Mall.Start(Shop.Id);
            Assert.That(Hands.Empty, Is.True);
            TestGame loaded = Reload();
            Assert.That(loaded.Mall.Wombat.Worker.Hands.Empty, Is.True);
            loaded.Mall.Start(PlazaArea.k_Id);
            Assert.That(loaded.Mall.Wombat.Worker.Hands.Bread.Id, Is.EqualTo(bread.Id));
            Assert.That(loaded.Mall.Wombat.Worker.Hands.Count, Is.EqualTo(1));
        }

        [Test]
        public void Offline_ServesOnlyUnreservedStock_StopsChargingEmptyKitchen()
        {
            Fill(6);
            Order();
            Until(() => Tank.Reserved == 1);
            m_game.Tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).ArrivalSeconds = 4d;
            Assert.That(Offline.Settle(State, Mall, m_game.Tables, 180d).Dishes, Is.Zero);
            m_game.Hire(Shop, Board, 100);
            double before = State.Coins;
            OfflineReport report = Offline.Settle(State, Mall, m_game.Tables, 28800d);
            Assert.That(report.Dishes, Is.EqualTo(5));
            Assert.That(report.DishSales, Is.EqualTo(5 * Math.Round(Dish.Price * State.Scale(BlessingTable.k_Price))));
            Assert.That(report.Coins, Is.GreaterThan(0d));
            Assert.That(State.Coins - before, Is.EqualTo(report.Coins));
            Assert.That(Tank.Stock, Is.EqualTo(1));
            Assert.That(Tank.Reserved, Is.EqualTo(1));
            Assert.That(Offline.Settle(State, Mall, m_game.Tables, 28800d).Dishes, Is.Zero);
        }

        [Test]
        public void Offline_PartialProgressSurvivesReload()
        {
            m_game.Hire(Shop, Board, 100);
            Fill(3);
            m_game.Tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).ArrivalSeconds = 4d;
            Assert.That(Offline.Settle(State, Mall, m_game.Tables, 5d).Dishes, Is.Zero);
            TestGame loaded = Reload();
            Assert.That(Offline.Settle(loaded.State, loaded.Mall, loaded.Tables, 10d).Dishes, Is.EqualTo(1));
        }

        [Test]
        public void Menu_TimeoutPersistsAndFinalStarStopsFurtherRewards()
        {
            Evaluation evaluation = Shop.Evaluation;
            Assert.That(evaluation.TryStart(), Is.True);
            evaluation.Tick(evaluation.Seconds);
            Assert.That(Reload().Mall.Restaurant.Evaluation.Cooldown, Is.GreaterThan(0d));
            foreach (MenuGoalData menu in evaluation.Config.Menus)
            {
                Assert.That(evaluation.NextGoals.First().Target, Is.EqualTo(menu.Serve));
                Assert.That(evaluation.NextGoals.Count(g => g.Dish != null), Is.EqualTo(menu.Dishes.Count));
                evaluation.PassNow();
            }
            Assert.That(evaluation.Maxed, Is.True);
            Assert.That(evaluation.TryStart(), Is.False);
            Assert.That(evaluation.NextGoals, Is.Empty);
        }

        [Test]
        public void Rating_DecorAndRouteRaiseTipsOnlyAfterUnlock()
        {
            Assert.That(Shop.TipChance, Is.Zero);
            Assert.That(Shop.RoutePoints, Is.Positive);
            Assert.That(Mall.Bakery.RoutePoints, Is.Positive);
            while (State.Stars.Count(Shop.Id) < Shop.Evaluation.Config.TipFrom)
            {
                Shop.Evaluation.PassNow();
            }

            Assert.That(Shop.TipChance, Is.GreaterThan(State.Stars.TipChance(Shop.Id)));
            double before = Shop.TipChance;
            Assert.That(Mall.Plaza.TryBuy("bench_log", new Vector2(2f, -6.2f)), Is.True);
            Assert.That(Mall.Plaza.TryBuy("plant_pot", new Vector2(-2.2f, -8.6f)), Is.True);
            Assert.That(Shop.DecorPoints, Is.EqualTo(2 * Mall.Village.Config.DecorPoints));
            Assert.That(Shop.TipChance, Is.GreaterThan(before));
            Assert.That(Shop.LayoutPoints, Is.EqualTo(Shop.RoutePoints + Shop.DecorPoints));
            Assert.That(Reload().Mall.Restaurant.LayoutPoints, Is.EqualTo(Shop.LayoutPoints));
            foreach (DiningTableInteractable table in Shop.DiningTables.ToArray())
            {
                Assert.That(Shop.TryStore(table), Is.True);
            }

            Assert.That(Shop.RoutePoints, Is.Zero);
            Assert.That(Shop.TipChance, Is.LessThanOrEqualTo(Shop.Evaluation.Config.TipMax));
        }
    }
}
