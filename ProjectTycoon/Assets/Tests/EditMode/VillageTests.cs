using System.Linq;
using System.Numerics;
using GameKit.Tables;
using Newtonsoft.Json;
using NUnit.Framework;
using ZooTycoon.Core;

namespace ZooTycoon.Tests
{
    public sealed class VillageTests
    {
        private static TestGame FirstLetter(string area = PlazaArea.k_Id)
        {
            TestGame game = new TestGame();
            game.Mall.StartNew();
            SaveData save = GameSave.Capture(game.State, game.Mall);
            save.QuestId = "q31";
            save.QuestRevealed = true;
            save.Area = area;
            save.Areas.Single(a => a.Id == BakeryArea.k_Id).Open = true;
            GameSave.Apply(save, game.State, game.Mall, game.Tables);
            return game;
        }

        private static void Step(Mall mall, Vector2 at)
        {
            mall.Wombat.Mover.Place(at);
            mall.Tick(1d / 60d);
        }

        [Test]
        public void WideLane_EachDoorConnectsToStairsAndReturnPoint()
        {
            Village village = new TestGame(wide: true).Mall.Village;
            foreach (VillageArea street in new[] { village.First, village.Second })
            {
                foreach (HomeInteractable door in street.Sites.Take(VillageArea.k_Lots))
                {
                    Vector2 outside = door.Position - new Vector2(0f, 0.55f);
                    Assert.That(street.Nav.IsWalkable(outside), Is.True);
                    Assert.That(street.Nav.FindPath(street.Gate, outside), Is.Not.Null.And.Not.Empty);
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Stairs_UnlockWithQueueAndReturnWithoutLoop(bool stream)
        {
            TableSet tables = TestTables.Load();
            tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).StreamVillage = stream;
            TestGame game = new TestGame(tables, openPlaza: false);
            Mall mall = game.Mall;
            mall.StartNew();
            Vector2 stairs = mall.Plaza.Layout.StairsFloor;
            Step(mall, stairs + new Vector2(0f, 0.35f));
            Assert.That(mall.Active, Is.SameAs(mall.Plaza));
            Assert.That(mall.Village.Open, Is.False);
            SaveData save = GameSave.Capture(game.State, mall);
            save.QuestId = "q31";
            save.QuestRevealed = true;
            GameSave.Apply(save, game.State, mall, game.Tables);
            Assert.That(mall.Quests.Go(), Is.True);
            Assert.That(mall.Guide.Pointed, Is.TypeOf<PassageInteractable>());
            Step(mall, stairs + new Vector2(0f, 0.35f));
            VillageArea village = mall.Village.First;
            Assert.That(mall.Active, Is.SameAs(village));
            Assert.That(mall.Guide.Pointed, Is.SameAs(village.Sites[0]));
            mall.Tick(0.1d);
            Assert.That(mall.Active, Is.SameAs(village));
            Step(mall, village.Gate + new Vector2(0f, 0.35f));
            Assert.That(mall.Active, Is.SameAs(mall.Plaza));
            Assert.That(mall.Wombat.Mover.Position, Is.EqualTo(stairs));
        }

        [Test]
        public void Queue_RevealsLetterAndGuidesToFirstHouseBeforeHiring()
        {
            TestGame game = new TestGame();
            Mall mall = game.Mall;
            mall.StartNew();
            SaveData save = GameSave.Capture(game.State, mall);
            save.QuestId = "q31";
            save.QuestRevealed = false;
            save.Areas.Single(a => a.Id == BakeryArea.k_Id).Open = true;
            GameSave.Apply(save, game.State, mall, game.Tables);
            Assert.That(mall.Village.Open, Is.False);
            Assert.That(mall.Mailbox.Letters.Any(l => l.Id == "l09"), Is.False);
            Assert.That(mall.Quests.PrerequisiteCount, Is.EqualTo(3));
            Assert.That(mall.Quests.Prepared, Is.Zero);
            int longest = 0;
            game.Bus.Subscribe<Events.QuestChanged>(e =>
            {
                if (mall.Quests.Hidden)
                {
                    longest = System.Math.Max(longest, mall.Quests.Prepared);
                }
            });
            VisitorTable look = game.Tables.GetAll<VisitorTable>().First(v => v.Role == VisitorRole.Customer);
            ShelfInteractable shelf = game.Bakery.Shelves[0];
            shelf.Put(game.Bakery.UnlockedBreads[0], shelf.Capacity);
            for (int i = 0; i < 3; i++)
            {
                game.Bakery.Admit(look);
            }

            for (int i = 0; i < 600 && mall.Quests.Hidden; i++)
            {
                mall.Tick(0.05d);
            }

            Assert.That(game.Bakery.Counter.Queue.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(longest, Is.InRange(1, 2), "줄이 차는 중간 단계도 표시한다");
            Assert.That(mall.Quests.Count, Is.Zero, "줄이 차도 아직 고용한 것은 아니다");
            Assert.That(mall.Mailbox.Letters.Count(l => l.Id == "l09"), Is.EqualTo(1));
            Assert.That(mall.Quests.NeedsHome, Is.True);
            Assert.That(mall.Quests.Go(), Is.True);
            Assert.That(mall.Guide.Pointed, Is.TypeOf<PassageInteractable>());
        }

        [Test]
        public void FirstJobAtOven_StillPointsToClerkMenu()
        {
            TestGame game = FirstLetter(VillageArea.k_Id);
            Mall mall = game.Mall;
            Assert.That(mall.Village.TryMoveIn(0, mall.Village.Waiting.First().Id), Is.True);
            Candidate resident = game.Bakery.Candidates.Single();
            OvenInteractable oven = game.Bakery.Ovens.First();
            Assert.That(game.Bakery.TryHire(resident, oven, game.Bakery.WageFor(resident, oven)), Is.True);
            mall.Tick(0.05d);
            Assert.That(mall.Quests.NeedsHome, Is.False);
            Assert.That(mall.Quests.IsDone, Is.False);
            string menu = null;
            game.Bus.Subscribe<Events.MenuPointed>(e => menu = e.Menu);
            Assert.That(mall.Quests.Go(), Is.True);
            Assert.That(menu, Is.EqualTo(QuestTable.k_MenuClerk));
        }

        [Test]
        public void FirstHouse_ChangesGuideToHiringEvenWhileTheHireCountIsZero()
        {
            TestGame game = FirstLetter(VillageArea.k_Id);
            Mall mall = game.Mall;
            mall.Tick(0.05d);
            Assert.That(mall.Quests.Go(), Is.True);
            bool changed = false;
            string menu = null;
            game.Bus.Subscribe<Events.QuestChanged>(_ => changed = !mall.Quests.NeedsHome);
            game.Bus.Subscribe<Events.MenuPointed>(e => menu = e.Menu);
            Assert.That(mall.Village.TryMoveIn(0, mall.Village.Waiting.First().Id), Is.True);
            mall.Tick(0.05d);
            Assert.That(changed, Is.True);
            Assert.That(mall.Guide.Active, Is.False);
            Assert.That(mall.Quests.Count, Is.Zero);
            Assert.That(mall.Quests.Go(), Is.True);
            Assert.That(menu, Is.EqualTo(QuestTable.k_MenuClerk));
            Candidate resident = game.Bakery.Candidates.Single();
            CounterInteractable counter = game.Bakery.Counter;
            Assert.That(game.Bakery.TryHire(resident, counter, game.Bakery.WageFor(resident, counter)), Is.True);
            mall.Tick(0.05d);
            Assert.That(mall.Quests.IsDone, Is.True);
        }

        [Test]
        public void FirstHouse_IsFreeAndWaitingListPersists()
        {
            TestGame game = FirstLetter(VillageArea.k_Id);
            Village village = game.Mall.Village;
            HomeInteractable home = village.First.Sites[0];
            Assert.That(home.Area.TryChoose(ActionTable.k_Settle, home, village.Waiting.First().Id), Is.False);
            Step(game.Mall, home.Position - new Vector2(0f, 0.5f));
            Assert.That(game.Mall.Active.Target, Is.SameAs(home));
            Assert.That(game.Mall.Active.TargetAction.Id, Is.EqualTo(ActionTable.k_Open));
            double coins = game.State.Coins;
            Resident[] waiting = village.Waiting.ToArray();
            Assert.That(waiting.Length, Is.EqualTo(3));
            Assert.That(village.TryMoveIn(1, waiting[1].Id), Is.False);
            Assert.That(village.TryMoveIn(0, village.Roster.Last().Id), Is.False);
            Assert.That(home.Area.TryChoose(ActionTable.k_Settle, home, waiting[1].Id), Is.True);
            Assert.That(home.Area.TryChoose(ActionTable.k_Settle, home, waiting[1].Id), Is.False);
            Assert.That(village.TryMoveIn(1, waiting[1].Id), Is.False);
            Assert.That(game.State.Coins, Is.EqualTo(coins));
            Assert.That(home.Owner, Is.SameAs(waiting[1]));
            Assert.That(village.Waiting.Take(2), Is.EqualTo(new[] { waiting[0], waiting[2] }));
            Assert.That(game.Mall.Quests.NeedsHome, Is.False);
            game.Mall.Tick(village.Config.VisitSeconds);
            Assert.That(home.Owner.IsShopping, Is.False);
            Assert.That(game.Bakery.Candidates.Single().ResidentId, Is.EqualTo(home.Owner.Id));
        }

        private static TestGame Visit(int index)
        {
            TestGame game = FirstLetter(VillageArea.k_Id);
            SaveData save = GameSave.Capture(game.State, game.Mall);
            save.Village.Homes = game.Mall.Village.Roster.Take(index + 1)
                .Select(r => new HomeSave { ResidentId = r.Id, Skill = r.Skill }).ToList();
            save.Area = index < VillageArea.k_Lots ? VillageArea.k_Id : VillageArea.k_Hill;
            TestGame loaded = new TestGame();
            GameSave.Apply(save, loaded.State, loaded.Mall, loaded.Tables);
            HomeInteractable door = ((VillageArea)loaded.Mall.Active).Sites[index % VillageArea.k_Lots];
            Step(loaded.Mall, door.Position - new Vector2(0f, 0.55f));
            Assert.That(door.Area.TryChoose(ActionTable.k_Settle, door, HomeInteractable.k_Visit), Is.True);
            Assert.That(loaded.Mall.Active, Is.SameAs(loaded.Mall.Village.Room));
            return loaded;
        }

        [Test]
        public void Room_EmptyHouseIsClosed()
        {
            TestGame game = FirstLetter(VillageArea.k_Id);
            HomeInteractable door = game.Mall.Village.First.Sites[0];
            Step(game.Mall, door.Position - new Vector2(0f, 0.55f));
            Assert.That(door.Area.TryChoose(ActionTable.k_Settle, door, HomeInteractable.k_Visit), Is.False);
            Assert.That(game.Mall.Active, Is.SameAs(door.Area));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void Room_ReloadAndWalkOutToSameDoor(int index)
        {
            TestGame game = Visit(index);
            game.State.AddCoins(100000d);
            RoomArea room = game.Mall.Village.Room;
            Assert.That(room.IsResting, Is.True);
            for (int i = 0; i < room.Sites.Count; i++)
            {
                FurnitureInteractable site = room.Sites[i];
                Step(game.Mall, site.GuidePoint(Vector2.Zero).Value);
                Assert.That(room.Target, Is.SameAs(site));
                Assert.That(room.TryChoose(ActionTable.k_Settle, site, room.Village.Config.Furniture[i].Id), Is.True);
            }

            string json = JsonConvert.SerializeObject(GameSave.Capture(game.State, game.Mall));
            TestGame restored = new TestGame();
            GameSave.Apply(JsonConvert.DeserializeObject<SaveData>(json), restored.State, restored.Mall, restored.Tables);
            Mall mall = restored.Mall;
            RoomArea inside = mall.Village.Room;
            Assert.That(mall.Active, Is.SameAs(inside));
            Assert.That(inside.Owner.Id, Is.EqualTo(room.Owner.Id));
            Assert.That(inside.FavoritePlaced, Is.True);
            Assert.That(inside.Sites.Select(s => s.Item.Id), Is.EqualTo(room.Sites.Select(s => s.Item.Id)));
            Assert.That(mall.Village.Residents.Where(r => r != inside.Owner).Any(r => r.Owns(inside.Owner.FavoriteFurniture)), Is.False);
            Step(mall, inside.Gate - new Vector2(0f, 0.35f));
            VillageArea street = index < VillageArea.k_Lots ? mall.Village.First : mall.Village.Second;
            Assert.That(mall.Active, Is.SameAs(street));
            Assert.That(mall.Wombat.Mover.Position, Is.EqualTo(street.Sites[index % VillageArea.k_Lots].Position - new Vector2(0f, 0.55f)));
            Assert.That(inside.TryChoose(ActionTable.k_Settle, inside.Sites[0], FurnitureInteractable.k_Store), Is.False);
        }

        [Test]
        public void Room_PreviewStepsAsideWithoutChargingOrSaving()
        {
            TestGame game = Visit(0);
            RoomArea room = game.Mall.Village.Room;
            foreach (FurnitureInteractable site in room.Sites)
            {
                Step(game.Mall, site.GuidePoint(Vector2.Zero).Value);
                double coins = game.State.Coins;
                room.Preview(site, room.Owner.FavoriteFurniture);
                Assert.That(room.Inspecting, Is.SameAs(site));
                for (int tick = 0; tick < 25; tick++)
                {
                    game.Mall.Tick(0.02d);
                }
                Assert.That(room.Target, Is.SameAs(site));
                Assert.That(System.Math.Abs(game.Mall.Wombat.Mover.Position.X - site.Position.X), Is.GreaterThan(0.95f));
                Assert.That(site.Item, Is.Null);
                Assert.That(game.State.Coins, Is.EqualTo(coins));
                Assert.That(GameSave.Capture(game.State, game.Mall).Village.Homes[0].Furniture, Is.Empty);
                room.Preview(null, null);
                Assert.That(room.PreviewId, Is.Null);

                Step(game.Mall, site.Position + new Vector2(0f, 0.81f));
                room.Preview(site, room.Owner.FavoriteFurniture);
                Assert.That(room.Inspecting, Is.SameAs(site));
                Assert.That(game.Mall.Wombat.Guided, Is.False);
                room.Preview(null, null);
            }
        }

        [Test]
        public void Room_ChargesOnlyOnceAndSwapsOrStoresWithoutLosingFurniture()
        {
            TestGame game = Visit(0);
            RoomArea room = game.Mall.Village.Room;
            FurnitureData a = room.Village.Config.Furniture[0];
            FurnitureData b = room.Village.Config.Furniture[1];
            bool Place(int i, string id)
            {
                FurnitureInteractable site = room.Sites[i];
                Step(game.Mall, site.GuidePoint(Vector2.Zero).Value);
                return room.TryChoose(ActionTable.k_Settle, site, id);
            }

            game.State.TrySpendCoins(game.State.Coins);
            Assert.That(Place(0, a.Id), Is.False);
            game.State.AddCoins(a.Cost + b.Cost);
            Assert.That(Place(0, a.Id), Is.True);
            Assert.That(Place(0, a.Id), Is.False);
            Assert.That(Place(1, b.Id), Is.True);
            Assert.That(game.State.Coins, Is.Zero);
            Assert.That(Place(1, a.Id), Is.True);
            Assert.That(room.Sites[0].Item, Is.SameAs(b));
            Assert.That(Place(1, FurnitureInteractable.k_Store), Is.True);
            Assert.That(room.Sites[1].Item, Is.Null);
            Assert.That(room.Owner.Owns(a.Id), Is.True);
            Assert.That(Place(0, a.Id), Is.True);
            Assert.That(room.Owner.Displays(b.Id), Is.False);
            Assert.That(Place(3, b.Id), Is.True);
            Assert.That(game.State.Coins, Is.Zero);
            Assert.That(room.Village.TotalUpgrades, Is.Zero);
            Assert.That(room.Village.DecorCount, Is.Zero);
        }

        [Test]
        public void Wishes_SixthHomeUnlocksGifts_AndEachOwnerKeepsOne()
        {
            TestGame game = FirstLetter(VillageArea.k_Id);
            SaveData save = GameSave.Capture(game.State, game.Mall);
            save.Stars[BakeryArea.k_Id] = 5;
            save.Areas.Single(a => a.Id == RestaurantArea.k_Id).Open = true;
            save.Village.Homes = game.Mall.Village.Roster.Reverse().Take(5)
                .Select(r => new HomeSave { ResidentId = r.Id, Skill = r.Skill }).ToList();
            save.Coins = game.Mall.Village.Config.Lots.Last().Cost;
            TestGame loaded = new TestGame();
            GameSave.Apply(save, loaded.State, loaded.Mall, loaded.Tables);
            Village village = loaded.Mall.Village;
            HomeInteractable home = village.First.Sites[0];
            Step(loaded.Mall, home.Position - new Vector2(0f, 0.5f));
            bool Give() => home.Area.TryChoose(ActionTable.k_Settle, home, HomeInteractable.k_Wish);
            bool HasWish() => home.Area.SheetActions(home).Single().Options(home.Area.Wombat.Worker, home)
                .Any(option => option.Option == HomeInteractable.k_Wish);
            loaded.State.AddCoins(home.Owner.WishCost);
            Assert.That(village.WishesOpen, Is.False);
            Assert.That(HasWish(), Is.False);
            Assert.That(village.TryGrantWish(0), Is.False);
            Assert.That(Give(), Is.False);
            Assert.That(loaded.State.TrySpendCoins(home.Owner.WishCost), Is.True);
            Assert.That(village.TryMoveIn(5, village.Waiting.Single().Id), Is.True);
            Assert.That(HasWish(), Is.True);
            Assert.That(village.WishesOpen, Is.True);
            Assert.That(village.GrantedCount, Is.Zero);
            Assert.That(Give(), Is.False);
            loaded.State.AddCoins(home.Owner.WishCost * 2d);
            Assert.That(Give(), Is.True);
            Assert.That(Give(), Is.False);
            Assert.That(loaded.State.Coins, Is.EqualTo(home.Owner.WishCost));
            Assert.That(village.TotalUpgrades, Is.Zero);
            Assert.That(village.DecorCount, Is.Zero);

            string json = JsonConvert.SerializeObject(GameSave.Capture(loaded.State, loaded.Mall));
            TestGame restored = new TestGame();
            GameSave.Apply(JsonConvert.DeserializeObject<SaveData>(json), restored.State, restored.Mall, restored.Tables);
            Village both = restored.Mall.Village;
            Assert.That(both.Find(home.Owner.Id).WishGranted, Is.True);
            Assert.That(both.TryGrantWish(0), Is.False);
            Assert.That(both.GrantedCount, Is.EqualTo(1));
            restored.State.AddCoins(both.Residents.Sum(r => r.WishCost));
            for (int i = 1; i < both.Count; i++)
            {
                Assert.That(both.TryGrantWish(i), Is.True);
            }

            Assert.That(both.GrantedCount, Is.EqualTo(both.Count));
            Assert.That(both.TryImprove(0), Is.True);
        }

        [Test]
        public void Neighborhoods_KeepTheLaneAndAllSixDoorstepsOpen()
        {
            Village village = FirstLetter().Mall.Village;
            foreach (VillageArea street in new[] { village.First, village.Second })
            {
                bool hill = street == village.Second;
                Vector2 end = hill ? street.Spring - Vector2.UnitY * 0.6f : street.Tunnel;
                Assert.That(street.Nav.FindPath(street.Gate, end), Is.Not.Null);
                Assert.That(street.Nav.IsLineWalkable(street.Gate, new Vector2(0f, street.Sites[2].Position.Y - 0.55f)), Is.True);
                foreach (HomeInteractable site in street.Sites.Where(s => s.Index != HomeInteractable.k_Tunnel))
                {
                    Vector2 door = site.Position - Vector2.UnitY * 0.55f;
                    Assert.That(street.Nav.IsWalkable(door), Is.True, "길에서 집이나 도감 앞까지");
                    Assert.That(street.Nav.IsLineWalkable(new Vector2(0f, door.Y), door), Is.True);
                    Assert.That(street.Nav.FindPath(door, end), Is.Not.Null);
                    Assert.That(street.Nav.FindPath(door, street.Gate), Is.Not.Null);
                    Assert.That(site.DistanceTo(door), Is.LessThan(site.Table.Range));
                }

                Assert.That(street.Nav.IsWalkable(street.Bench), Is.False);
                foreach (Vector2 tree in street.Pines)
                {
                    Assert.That(street.Nav.IsWalkable(tree), Is.False);
                }
            }

            Assert.That(village.Second.Nav.IsWalkable(village.Second.Spring), Is.False);
            Assert.That(village.First.Sites[0].Position.X * village.Second.Sites[0].Position.X, Is.LessThan(0f));
        }

        [Test]
        public void Tunnel_RequiresThreeHomes_ChargesOnce_AndPreservesBothSettlements()
        {
            TestGame game = FirstLetter(VillageArea.k_Id);
            Mall mall = game.Mall;
            Village village = mall.Village;
            game.State.AddCoins(100000d);
            Assert.That(village.TryConnect(), Is.False);
            for (int i = 0; i < 3; i++)
            {
                Assert.That(village.TryMoveIn(i, village.Waiting.First().Id), Is.True);
            }

            Assert.That(village.TryImprove(1), Is.True);
            Assert.That(village.TryImprove(1), Is.True);
            Assert.That(village.TryImprove(1), Is.False);
            Vector2 crossing = village.First.Tunnel - new Vector2(0f, 0.4f);
            Step(mall, crossing);
            Assert.That(mall.Active.Target, Is.SameAs(village.First.Sites.Last()));
            double coins = game.State.Coins;
            Assert.That(mall.Active.TryChoose(ActionTable.k_Settle, mall.Active.Target, null), Is.True);
            Assert.That(village.TryConnect(), Is.False);
            Assert.That(game.State.Coins, Is.EqualTo(coins - village.Config.TunnelCost));
            Step(mall, crossing);
            Assert.That(mall.Active, Is.SameAs(village.Second));
            Assert.That(village.TryMoveIn(3, village.Waiting.First().Id), Is.False);
            SaveData save = GameSave.Capture(game.State, mall);
            save.Stars[BakeryArea.k_Id] = 5;
            TestGame next = new TestGame();
            GameSave.Apply(save, next.State, next.Mall, next.Tables);
            Village hill = next.Mall.Village;
            Assert.That(next.Mall.Active, Is.SameAs(hill.Second));
            Assert.That(hill.TryMoveIn(3, hill.Waiting.Last().Id), Is.True);
            Assert.That(hill.TryMoveIn(4, hill.Waiting.Last().Id), Is.True);
            Assert.That(hill.TryMoveIn(5, hill.Waiting.Last().Id), Is.False);
            save = JsonConvert.DeserializeObject<SaveData>(JsonConvert.SerializeObject(GameSave.Capture(next.State, next.Mall)));
            save.Areas.Single(a => a.Id == RestaurantArea.k_Id).Open = true;
            TestGame loaded = new TestGame();
            GameSave.Apply(save, loaded.State, loaded.Mall, loaded.Tables);
            Village both = loaded.Mall.Village;
            Assert.That(both.TryMoveIn(5, both.Waiting.Single().Id), Is.True);
            Assert.That(both.Waiting, Is.Empty);
            Assert.That(both.TotalUpgrades, Is.EqualTo(2));
            Assert.That(both.Residents.Select(r => r.Id).Distinct().Count(), Is.EqualTo(6));
            Step(loaded.Mall, both.Second.Gate + new Vector2(0f, 0.35f));
            Assert.That(loaded.Mall.Active, Is.SameAs(both.First));
            Assert.That(loaded.Mall.Wombat.Mover.Position, Is.EqualTo(both.First.Tunnel));
        }

        [Test]
        public void OldSave_KeepsClerkAndOffersAFreeHouse()
        {
            TestGame previous = new TestGame();
            previous.Hire(previous.Bakery, previous.Bakery.Counter, 71);
            SaveData save = GameSave.Capture(previous.State, previous.Mall);
            save.Village = null;
            TestGame loaded = new TestGame();
            loaded.Mall.StartNew();
            GameSave.Apply(save, loaded.State, loaded.Mall, loaded.Tables);
            Assert.That(loaded.Bakery.Clerks.Single().Skill, Is.EqualTo(71));
            Assert.That(loaded.Mall.Village.Open, Is.True);
            Assert.That(loaded.Mall.Village.TryMoveIn(0, loaded.Mall.Village.Waiting.First().Id), Is.True);
            Assert.That(loaded.Bakery.Candidates.Count, Is.EqualTo(1));
        }
    }
}
