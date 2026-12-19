using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GameKit.Tables;
using NUnit.Framework;
using ZooTycoon.Core;

namespace ZooTycoon.Tests
{
    public sealed class RegularsTests
    {
        private const double k_Dt = 0.05d;
        private TestGame m_game;
        private Mall Mall => m_game.Mall;
        private Resident Resident => Mall.Village.Residents.Single();

        // 첫 입주 직후의 저장을 연다. 외부 손님은 구경만 하고 납품은 시험 뒤로 미룬다.
        private void Create(string favorite = "b02", bool restaurant = false, int favoriteFish = 1)
        {
            TableSet tables = TestTables.Load();
            PlazaConfigTable plaza = tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main);
            plaza.BrowseChance = 1d;
            plaza.ArrivalSeconds = 1000d;
            plaza.VisitsMin = plaza.VisitsMax = 0;
            VillageTable village = tables.Get<VillageTable>(VillageTable.k_Main);
            village.VisitSeconds = 4d;
            village.DeliverySeconds = 1000d;
            village.Neighbors[0].Favorite = favorite;
            village.Neighbors[0].Skill = 1;
            village.Neighbors[0].Trait = "speed";
            m_game = new TestGame(tables);
            SaveData save = GameSave.Capture(m_game.State, Mall);
            save.Coins = 100000d;
            save.Village.Homes.Add(new HomeSave { ResidentId = village.Neighbors[0].Id });
            save.Areas.Single(a => a.Id == BakeryArea.k_Id).Unlocked.Add("b02");
            AreaSave sushi = save.Areas.Single(a => a.Id == RestaurantArea.k_Id);
            sushi.Open = restaurant;
            sushi.Things.First(t => t.Kind == TankInteractable.k_Id).Fish = new Dictionary<string, int>
            {
                ["dish_minnow"] = 4,
                ["dish_crucian"] = favoriteFish,
            };
            GameSave.Apply(save, m_game.State, Mall, tables);
            Mall.Start(FarmArea.k_Id);
        }

        private double Until(Func<bool> done)
        {
            for (int i = 0; i < 1800; i++)
            {
                if (done())
                {
                    return i * k_Dt;
                }

                Mall.Tick(k_Dt);
            }

            Assert.Fail("제한 시간 안에 손님이나 점원이 도착하지 않았다.");
            return 0d;
        }

        [Test]
        public void FirstVisit_WaitsForHiring_AndSkipsWorkingResident()
        {
            Create();
            int arrivals = 0;
            m_game.Bus.Subscribe<Events.PlazaVisitorArrived>(e =>
            {
                if (e.Visitor.Resident == Resident)
                {
                    arrivals++;
                }
            });

            double interval = Mall.Village.Config.VisitSeconds;
            Mall.Tick(interval - k_Dt);
            Assert.That(Resident.IsShopping, Is.False);
            Candidate candidate = Mall.Bakery.Candidates.Single();
            CounterInteractable counter = Mall.Bakery.Counter;
            Assert.That(Mall.Bakery.TryHire(candidate, counter, Mall.Bakery.WageFor(candidate, counter)), Is.True);
            Mall.Tick(interval);
            Mall.Tick(interval);
            Assert.That(Resident.IsWorking, Is.True);
            Assert.That(arrivals, Is.Zero);
        }

        [TestCase(5, 2)]
        [TestCase(1, 1)]
        public void FavoriteBread_OneBagOneCheckout_ThenAvailableAtHome(int stock, int expected)
        {
            Create();
            Mall.Village.Config.BagSize = 2;
            BreadTable bread = m_game.Tables.Get<BreadTable>(Resident.Favorite);
            bread.Weight = 0;
            ShelfInteractable shelf = Mall.Bakery.Shelves[0];
            shelf.Put(bread, stock);
            Candidate candidate = Mall.Bakery.Candidates.Single();
            CounterInteractable counter = Mall.Bakery.Counter;

            Until(() => Resident.IsShopping);
            PlazaVisitor outside = Mall.Plaza.Visitors.Single(v => v.Resident == Resident);
            Assert.That(outside.ArrivesByBoat, Is.False);
            Assert.That(outside.Look, Is.SameAs(Resident.Look));
            Assert.That(Mall.Bakery.TryHire(candidate, counter, Mall.Bakery.WageFor(candidate, counter)), Is.False);
            Until(() => counter.Queue.Count > 0);
            BakeryVisitor visitor = counter.Queue.Single();
            Assert.That(visitor.Resident, Is.SameAs(Resident));
            Assert.That(visitor.Bread, Is.SameAs(bread));
            Assert.That(visitor.Quantity, Is.EqualTo(expected));
            Assert.That(shelf.Stock, Is.EqualTo(stock - expected));
            Assert.That(Mall.Bakery.Candidates, Is.Empty);
            double paid = 0d;
            m_game.Bus.Subscribe<Events.BakeryVisitorPaid>(e => paid = e.Coins);
            int pieces = 0;
            GoalCounter.Listen(m_game.Bus, (kind, _, count) =>
            {
                if (kind == GoalCounter.k_Sell)
                {
                    pieces += count;
                }
            });
            counter.Serve();
            Until(() => Mall.Bakery.Visitors.Count == 0);
            Assert.That(pieces, Is.EqualTo(expected));
            Assert.That(Resident.IsShopping, Is.True);
            Until(() => !Resident.IsShopping);
            Assert.That(Mall.Bakery.Candidates.Single().ResidentId, Is.EqualTo(Resident.Id));
            Assert.That(paid, Is.EqualTo(bread.Price * expected));
        }

        [Test]
        public void OutsideCustomer_StillPicksOneBread()
        {
            Create();
            Mall.Village.Config.VisitSeconds = 1000d;
            ShelfInteractable shelf = Mall.Bakery.Shelves[0];
            shelf.Put(m_game.Tables.Get<BreadTable>("b01"), 3);
            Mall.Bakery.Admit(m_game.Tables.GetAll<VisitorTable>().First(v => v.Role == VisitorRole.Customer));
            Until(() => Mall.Bakery.Counter.Queue.Count == 1);
            Assert.That(Mall.Bakery.Counter.Queue[0].Quantity, Is.EqualTo(1));
            Assert.That(shelf.Stock, Is.EqualTo(2));
        }

        [Test]
        public void ClosedRestaurant_FishLoverRemainsAvailableToHire()
        {
            Create("dish_minnow");
            Mall.Tick(Mall.Village.Config.VisitSeconds);
            Assert.That(Resident.IsShopping, Is.False);
            Assert.That(Mall.Bakery.Candidates.Single().ResidentId, Is.EqualTo(Resident.Id));
        }

        [TestCase(1, "dish_crucian")]
        [TestCase(0, "dish_minnow")]
        public void Restaurant_SelectsFavoriteFishOrAvailableAlternative(int count, string expected)
        {
            Create("dish_crucian", true, count);
            Until(() => Mall.Restaurant.Visitors.Any(v => v.Dish != null));
            RestaurantVisitor order = Mall.Restaurant.Visitors.Single();
            Assert.That(order.Resident, Is.SameAs(Resident));
            Assert.That(order.Dish.Id, Is.EqualTo(expected));
            Assert.That(order.Tank.Reserved, Is.EqualTo(1));
            Assert.That(order.Tank.FreeOf(order.Dish), Is.EqualTo(count == 1 ? 0 : 3));
            Mall.Tick(Mall.Village.Config.VisitSeconds);
            Assert.That(Mall.Plaza.Visitors.Any(v => v.Resident == Resident), Is.False);
            Assert.That(Mall.Restaurant.Visitors.Count, Is.EqualTo(1));
        }

        [Test]
        public void LastSlotTakenDuringHop_ResidentReturnsWithoutOverfilling()
        {
            Create();
            Mall.Bakery.Config.MaxCustomers = 1;
            Until(() => Mall.Plaza.Visitors.Any(v => v.Resident == Resident && v.Phase == VisitorPhase.Exiting));
            Mall.Bakery.Admit(m_game.Tables.GetAll<VisitorTable>().First(v => v.Role == VisitorRole.Customer));
            Until(() =>
            {
                Assert.That(Mall.Bakery.Visitors.Count, Is.LessThanOrEqualTo(1));
                return !Resident.IsShopping;
            });
        }

        [Test]
        public void PlazaFull_NoArrivalAndNoStuckResidentAfterGivingUp()
        {
            Create();
            PlazaConfigTable plaza = m_game.Tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main);
            plaza.MaxVisitors = 0;
            Mall.Tick(Mall.Village.Config.VisitSeconds);
            Assert.That(Resident.IsShopping, Is.False);
            plaza.MaxVisitors = 1;
            Until(() => Mall.Bakery.Visitors.Count == 1);
            plaza.MaxVisitors = 0;
            Until(() => Mall.Bakery.Visitors.Count == 0);
            Assert.That(Resident.IsShopping, Is.False);
            Assert.That(Mall.Plaza.Visitors, Is.Empty);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AfterCheckout_OnlyDecoratedPlazaLeadsToAnotherShop(bool decorate)
        {
            Create(restaurant: true);
            Mall.Village.Config.ExtraVisitChance = 1d;
            if (decorate)
            {
                Assert.That(Mall.Plaza.TryBuy("bench_log", new Vector2(2f, -6.2f)), Is.True);
            }

            Mall.Bakery.Shelves[0].Put(m_game.Tables.Get<BreadTable>(Resident.Favorite), 1);
            Until(() => Mall.Bakery.Counter.Queue.Count == 1);
            Mall.Village.Config.VisitSeconds = 1000d;
            Mall.Bakery.Counter.Serve();
            Until(() => Mall.Bakery.Visitors.Count == 0);
            double elapsed = Until(() => !Resident.IsShopping || Mall.Restaurant.Visitors.Count > 0);
            Assert.That(Resident.IsShopping, Is.EqualTo(decorate));
            if (decorate)
            {
                Assert.That(elapsed, Is.GreaterThanOrEqualTo(m_game.Tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).VisitSecondsMin));
                RestaurantVisitor order = Mall.Restaurant.Visitors.Single();
                Assert.That(order.Resident, Is.SameAs(Resident));
                Until(() => order.Dish != null);
                Mall.Start(RestaurantArea.k_Id);
                Mall.Wombat.Mover.Place(order.Tank.Position + new Vector2(0f, -0.6f));
                Until(() => order.FishTaken);
                Mall.Wombat.Mover.Place(Mall.Restaurant.Boards[0].WorkerSpot);
                Until(() => order.Cut && Mall.Wombat.Worker.Hands.Order == order);
                Mall.Wombat.Mover.Place(order.Table.Position + new Vector2(0f, -0.5f));
                Until(() => order.Paid);
                Until(() => !Resident.IsShopping || Mall.Bakery.Visitors.Count > 0);
                Assert.That(Resident.IsShopping, Is.False, "두 번째 가게에서 다시 첫 가게로 가지 않는다");
            }
        }

        [Test]
        public void Outing_RecoversFasterWithDecor()
        {
            double normal = TimeToReturn(false);
            double decorated = TimeToReturn(true);
            Assert.That(decorated, Is.LessThan(normal));
        }

        private double TimeToReturn(bool decorate)
        {
            Create();
            ClerkConfigTable config = Mall.Bakery.ClerkConfig;
            config.IdleSecondsMin = config.IdleSecondsMax = 40d;
            config.ChatChance = 0d;
            config.OutingChance = 1d;
            Candidate candidate = Mall.Bakery.Candidates.Single();
            OvenInteractable oven = Mall.Bakery.Ovens[0];
            Assert.That(Mall.Bakery.TryHire(candidate, oven, Mall.Bakery.WageFor(candidate, oven)), Is.True);
            Clerk clerk = Mall.Bakery.ClerkOf(oven);
            Until(() => clerk.Away);
            if (decorate)
            {
                Assert.That(Mall.Plaza.TryBuy("bench_log", new Vector2(2f, -6.2f)), Is.True);
            }

            return Until(() => !clerk.Idling);
        }
    }
}
