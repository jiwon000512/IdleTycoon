using System.Linq;
using System.Numerics;
using Newtonsoft.Json;
using NUnit.Framework;
using ZooTycoon.Core;
using static ZooTycoon.Core.NeighborStories;

namespace ZooTycoon.Tests
{
    public sealed class NeighborStoryTests
    {
        private static TestGame Village(bool unlocked = true)
        {
            TestGame game = new TestGame();
            Mall mall = game.Mall;
            mall.StartNew();
            SaveData save = GameSave.Capture(game.State, mall);
            save.Village.Homes = mall.Village.Roster.Reverse()
                .Select(r => new HomeSave { ResidentId = r.Id, Skill = r.Skill }).ToList();
            save.Village.Connected = true;
            save.Village.StoriesOpen = null;
            save.Area = PlazaArea.k_Id;
            save.Areas.Single(a => a.Id == BakeryArea.k_Id).Open = true;
            if (unlocked)
            {
                save.Areas.Single(a => a.Id == BakeryArea.k_Id).Unlocked.AddRange(new[] { "b02", "b03" });
                save.Areas.Single(a => a.Id == mall.Farm.Id).Unlocked.Add("strawberry");
                save.Areas.Single(a => a.Id == RestaurantArea.k_Id).Open = true;
            }
            GameSave.Apply(save, game.State, mall, game.Tables);
            return game;
        }

        private static void Visit(TestGame game, string id, StoryStage stage, string bread = null)
        {
            Mall mall = game.Mall;
            Resident r = mall.Village.Find(id);
            NeighborStories stories = mall.Stories;
            Assert.That(stories.Track(r), Is.True, id + stage);
            if (stories.Destination(r) == mall.Village.Room)
            {
                SaveData data = GameSave.Capture(game.State, mall);
                data.Area = RoomArea.k_Id;
                data.Village.Visiting = id;
                GameSave.Apply(data, game.State, mall, game.Tables);
                r = mall.Village.Find(id);
            }
            else mall.Start(stories.Destination(r).Id);
            mall.Wombat.Mover.Place(stories.Point(r));
            Assert.That(stories.TryAct(r, stage, bread), Is.True, id + stage);
            Assert.That(stories.TryAct(r, stage, bread), Is.False);
        }

        [Test]
        public void FirstResident_WaitsForCounterAndStaysOpenAfterReload()
        {
            TestGame game = new TestGame();
            Mall mall = game.Mall;
            mall.StartNew();
            SaveData save = GameSave.Capture(game.State, mall);
            save.QuestId = "q31";
            save.QuestRevealed = true;
            save.Areas.Single(a => a.Id == BakeryArea.k_Id).Open = true;
            GameSave.Apply(save, game.State, mall, game.Tables);
            Assert.That(mall.Village.TryMoveIn(0, k_Cloud), Is.True);
            Assert.That(mall.Stories.Available(mall.Village.Find(k_Cloud)), Is.False);
            BakeryArea shop = mall.Bakery;
            var candidate = shop.Candidates.Single();
            Assert.That(shop.TryHire(candidate, shop.Counter, shop.WageFor(candidate, shop.Counter)), Is.True);
            Assert.That(mall.Stories.Open, Is.True);
            GameSave.Apply(GameSave.Capture(game.State, mall), game.State, mall, game.Tables);
            Assert.That(mall.Stories.Available(mall.Village.Find(k_Cloud)), Is.True);
        }

        private static TestGame Reload(TestGame game)
        {
            TestGame loaded = new TestGame();
            GameSave.Apply(JsonConvert.DeserializeObject<SaveData>(game.Json()), loaded.State, loaded.Mall, loaded.Tables);
            return loaded;
        }

        [TestCase("b01")]
        [TestCase("b02")]
        public void GuestCloud_KeepsBagAndInviteWithoutTakingAnotherClerksHome(string bread)
        {
            TestGame game = new TestGame();
            Mall mall = game.Mall;
            mall.StartNew();
            SaveData save = GameSave.Capture(game.State, mall);
            save.QuestId = "q31";
            save.QuestRevealed = true;
            var bakery = save.Areas.Single(a => a.Id == BakeryArea.k_Id);
            bakery.Open = true;
            bakery.Unlocked.Add("b02");
            GameSave.Apply(save, game.State, mall, game.Tables);
            Assert.That(mall.Village.TryMoveIn(0, k_Moss), Is.True);
            Assert.That(mall.Stories.Track(mall.Stories.Cloud), Is.False);
            BakeryArea shop = mall.Bakery;
            var candidate = shop.Candidates.Single();
            Assert.That(shop.TryHire(candidate, shop.Counter, shop.WageFor(candidate, shop.Counter)), Is.True);
            Assert.That(mall.Stories.Track(mall.Stories.Cloud), Is.True);
            game = Reload(game);
            mall = game.Mall;
            Assert.That(mall.Stories.Tracked, Is.SameAs(mall.Stories.Cloud));
            mall.Start(BakeryArea.k_Id);
            mall.Wombat.Mover.Place(mall.Stories.Point(mall.Stories.Cloud));
            Assert.That(mall.Stories.TryAct(mall.Stories.Cloud, StoryStage.First), Is.True);
            game = Reload(game);
            mall = game.Mall;
            NeighborStories stories = mall.Stories;
            Assert.That(stories.Cloud.Story, Is.EqualTo(StoryStage.Second));
            Assert.That(stories.InvitationPending, Is.False);
            mall.Wombat.Mover.Place(stories.Point(stories.Cloud));
            Assert.That(stories.TryAct(stories.Cloud, StoryStage.Second, bread), Is.True);
            Assert.That(stories.Finished, Is.Zero);
            Assert.That(stories.TryInviteDew(), Is.False);
            game = Reload(game);
            mall = game.Mall;
            stories = mall.Stories;
            Assert.That(stories.InvitationPending, Is.True);
            mall.Start(PlazaArea.k_Id);
            mall.Wombat.Mover.Place(stories.InvitationPoint + new Vector2(4f, 0f));
            Assert.That(stories.TryInviteDew(), Is.False);
            mall.Wombat.Mover.Place(mall.Plaza.BakeryDoor.Floor);
            Assert.That(stories.TryInviteDew(), Is.True);
            Assert.That(stories.TryInviteDew(), Is.False);
            game = Reload(game);
            mall = game.Mall;
            Assert.That(mall.Stories.DewInvited, Is.True);
            Assert.That(mall.Stories.InvitationPending, Is.False);
            Assert.That(mall.Stories.Bread, Is.EqualTo(bread));
            Assert.That(mall.Village.Count, Is.EqualTo(1));
            Assert.That(mall.Village.Job(k_Moss), Is.Not.Null);
            game.State.AddCoins(150);
            Assert.That(mall.Village.TryMoveIn(1, k_Cloud), Is.True);
            Assert.That(mall.Stories.Finished, Is.EqualTo(1));
            Assert.That(Reload(game).Mall.Stories.Bread, Is.EqualTo(bread));
        }

        [Test]
        public void FirstSale_RequiresBreadAndOnlyOffersEachReadLessonOnce()
        {
            TestGame game = new TestGame();
            Mall mall = game.Mall;
            mall.StartNew();
            SaveData data = GameSave.Capture(game.State, mall);
            data.Area = BakeryArea.k_Id;
            var bakery = data.Areas.Single(a => a.Id == data.Area);
            bakery.Open = true;
            bakery.Restored = false;
            GameSave.Apply(data, game.State, mall, game.Tables);
            mall.Bakery.Admit(game.Tables.Get<VisitorTable>("v01"));
            Assert.That(mall.Stories.Lesson, Is.EqualTo(CheckoutLesson.None));
            mall.Bakery.Shelves.First().Put(game.Tables.Get<BreadTable>("b01"), 1);
            Assert.That(mall.Stories.TryReadLesson(CheckoutLesson.Hire), Is.False);
            Assert.That(mall.Stories.TryReadLesson(CheckoutLesson.FirstSale), Is.True);
            Assert.That(mall.Stories.Lesson, Is.EqualTo(CheckoutLesson.None));
            mall.Wombat.Mover.Place(mall.Bakery.Counter.WorkerSpot);
            for (int i = 0; i < 1200 && !mall.Bakery.Restored; i++) mall.Tick(0.05);
            Assert.That(mall.Bakery.Restored, Is.True);
            Assert.That(mall.Stories.TryReadLesson(CheckoutLesson.Hire), Is.True);
            mall.Start(PlazaArea.k_Id);
            mall.Start(BakeryArea.k_Id);
            Assert.That(mall.Stories.Lesson, Is.EqualTo(CheckoutLesson.None));
            Assert.That(Reload(game).Mall.Stories.Lesson, Is.EqualTo(CheckoutLesson.None));
        }

        [Test]
        public void LegacyCashier_WithNoHouse_CanKeepTheJob()
        {
            TestGame game = new TestGame();
            BakeryArea bakery = game.Mall.Bakery;
            game.State.AddCoins(10000);
            var candidate = bakery.Candidates.First();
            Assert.That(bakery.TryHire(candidate, bakery.Counter, bakery.WageFor(candidate, bakery.Counter)), Is.True);
            SaveData save = GameSave.Capture(game.State, game.Mall);
            save.Village = null;
            TestGame loaded = new TestGame();
            Mall mall = loaded.Mall;
            mall.StartNew();
            GameSave.Apply(save, loaded.State, mall, loaded.Tables);
            Assert.That(mall.Bakery.ClerkOf(mall.Bakery.Counter).ResidentId, Is.Null);
            Assert.That(mall.Village.Count, Is.Zero);
            Assert.That(mall.Stories.Track(mall.Stories.Cloud), Is.True);
        }

        [Test]
        public void CloudMovingInSecond_StillWaitsForFirstCashier()
        {
            TestGame game = Village();
            SaveData save = GameSave.Capture(game.State, game.Mall);
            save.Village.Homes = save.Village.Homes.Take(1).Concat(save.Village.Homes.Skip(5)).ToList();
            save.Village.StoriesOpen = false;
            GameSave.Apply(save, game.State, game.Mall, game.Tables);
            Assert.That(game.Mall.Village.Residents[1], Is.SameAs(game.Mall.Stories.Cloud));
            Assert.That(game.Mall.Stories.Track(game.Mall.Stories.Cloud), Is.False);
        }

        private static TestGame AfterService()
        {
            TestGame game = Village();
            SaveData data = GameSave.Capture(game.State, game.Mall);
            data.Area = RestaurantArea.k_Id;
            data.Areas.Single(a => a.Id == RestaurantArea.k_Id).Restored = true;
            GameSave.Apply(data, game.State, game.Mall, game.Tables);
            return game;
        }

        [Test]
        public void Closing_RequiresServiceAndDoesNotTakeARealSeat()
        {
            TestGame game = Village();
            game.Mall.Start(RestaurantArea.k_Id);
            Assert.That(game.Mall.Restaurant.TryBeginMeal(), Is.False);
            game = AfterService();
            Mall mall = game.Mall;
            RestaurantArea shop = mall.Restaurant;
            var look = game.Tables.Get<VisitorTable>("v01");
            for (int i = 0; i < shop.Config.MaxCustomers; i++) shop.Admit(look);
            Assert.That(shop.CanAdmit, Is.False);
            var visitors = shop.Visitors.ToArray();
            var points = visitors.Select(v => v.Position).ToArray();
            Assert.That(shop.TryBeginMeal(), Is.True);
            Assert.That(shop.TryBeginMeal(), Is.False);
            mall.Tick(1d);
            CollectionAssert.AreEqual(visitors, shop.Visitors);
            CollectionAssert.AreEqual(points, shop.Visitors.Select(v => v.Position));
            Assert.That(shop.TryAdvanceMeal(MealScene.Knock), Is.False);
            Assert.That(shop.TryAdvanceMeal(MealScene.Guest), Is.True);
            Assert.That(shop.TryAdvanceMeal(MealScene.Sign), Is.True);
            Assert.That(shop.TryAdvanceMeal(MealScene.Chair), Is.True);
            Assert.That(shop.TryAdvanceMeal(MealScene.Knock), Is.True);
            Assert.That(shop.Meal, Is.EqualTo(MealMemory.None));
            shop.EndMeal();
            Assert.That(shop.Knocks, Is.Zero);
            Assert.That(shop.Closing, Is.False);
            mall.Tick(0.25d);
            Assert.That(shop.Visitors.Select(v => v.Position), Is.Not.EqualTo(points));
        }

        [Test]
        public void Closing_SaveNeverLocksTheShopAndKeepsTheAnswer()
        {
            TestGame game = AfterService();
            RestaurantArea shop = game.Mall.Restaurant;
            Assert.That(shop.TryBeginMeal(), Is.True);
            Assert.That(shop.CanAdmit, Is.False);
            Assert.That(Reload(game).Mall.Restaurant.CanAdmit, Is.True);
            foreach (var step in new[] { MealScene.Guest, MealScene.Sign, MealScene.Chair, MealScene.Knock, MealScene.Knock })
                Assert.That(shop.TryAdvanceMeal(step), Is.True);
            Assert.That(shop.Meal, Is.EqualTo(MealMemory.Answered));
            game = Reload(game);
            shop = game.Mall.Restaurant;
            Assert.That(shop.CanAdmit, Is.True);
            Assert.That(shop.TryBeginMeal(), Is.True);
            Assert.That(shop.Scene, Is.EqualTo(MealScene.Answer));
            Assert.That(shop.TryAdvanceMeal(MealScene.Answer), Is.True);
            Assert.That(shop.TryAdvanceMeal(MealScene.Orchard), Is.True);
            Assert.That(shop.CanAdmit, Is.True);
            Assert.That(shop.Meal, Is.EqualTo(MealMemory.Shared));
            Assert.That(Reload(game).Mall.Restaurant.TryBeginMeal(), Is.False);
            Assert.That(game.Mall.Stories.Dew.Story, Is.EqualTo(StoryStage.First));
            Assert.That(game.Mall.Stories.SupperSeen, Is.False);
        }

        [Test]
        public void Closing_LeavingRestartsServiceAndDoesNotCompleteTheMeal()
        {
            Mall mall = AfterService().Mall;
            Assert.That(mall.Restaurant.TryBeginMeal(), Is.True);
            mall.Start(PlazaArea.k_Id);
            Assert.That(mall.Restaurant.CanAdmit, Is.True);
            Assert.That(mall.Restaurant.TryAdvanceMeal(MealScene.Guest), Is.False);
            Assert.That(mall.Restaurant.TryBeginMeal(), Is.False);
            mall.Start(RestaurantArea.k_Id);
            Assert.That(mall.Restaurant.TryBeginMeal(), Is.True);
        }

        [Test]
        public void ExistingBag_OffersAnInvitationWithoutReplayingTheTask()
        {
            TestGame game = Village();
            Visit(game, k_Cloud, StoryStage.First);
            Visit(game, k_Cloud, StoryStage.Second, "b01");
            SaveData save = GameSave.Capture(game.State, game.Mall);
            save.Village.StoriesOpen = null;
            GameSave.Apply(save, game.State, game.Mall, game.Tables);
            NeighborStories stories = game.Mall.Stories;
            Assert.That(stories.InvitationPending, Is.True);
            Assert.That(stories.Track(stories.Cloud), Is.False);
            Assert.That(stories.Track(stories.Dew), Is.True);
            game.Mall.Start(PlazaArea.k_Id);
            game.Mall.Wombat.Mover.Place(stories.InvitationPoint);
            Assert.That(stories.TryInviteDew(), Is.True);
            Assert.That(stories.Tracked, Is.SameAs(stories.Dew));
            save.Village.SupperBread = "invalid";
            save.Village.DewInvited = true;
            GameSave.Apply(save, game.State, game.Mall, game.Tables);
            Assert.That(stories.DewInvited, Is.False);
            Assert.That(stories.Cloud.Story, Is.EqualTo(StoryStage.Second));
        }

        [Test]
        public void LockedRecipe_PreservesFirstRequestAndOtherStories()
        {
            TestGame game = Village(false);
            Mall mall = game.Mall;
            Resident cloud = mall.Village.Find(k_Cloud);
            Assert.That(mall.Stories.TryAct(cloud, StoryStage.First), Is.False);
            Visit(game, k_Cloud, StoryStage.First);
            Assert.That(mall.Stories.Track(cloud), Is.False);
            Visit(game, k_Pebble, StoryStage.First);
            Assert.That(mall.Stories.Unlocked(mall.Village.Find(k_Pebble)), Is.False);
            Assert.That(cloud.Story, Is.EqualTo(StoryStage.Second));
            Assert.That(mall.Stories.Bread, Is.Null);
        }

        [Test]
        public void SavedGuide_GoesToDewDoorAndStopsInside()
        {
            TestGame game = Village();
            Mall mall = game.Mall;
            Resident dew = mall.Village.Find(k_Dew);
            Assert.That(mall.Stories.Track(dew), Is.True);
            TestGame loaded = new TestGame();
            mall = loaded.Mall;
            GameSave.Apply(JsonConvert.DeserializeObject<SaveData>(game.Json()), loaded.State, mall, loaded.Tables);
            mall.Tick(0.01);
            Assert.That(mall.Stories.Tracked.Id, Is.EqualTo(k_Dew));
            Assert.That(mall.Guide.Pointed, Is.TypeOf<PassageInteractable>());
            HomeInteractable door = mall.Stories.Home(mall.Stories.Tracked);
            mall.Start(door.Area.Id);
            mall.Wombat.Mover.Place(door.Position - new Vector2(0f, 0.55f));
            mall.Tick(0.01);
            Assert.That(mall.Guide.Pointed, Is.SameAs(door));
            Assert.That(door.Area.TryChoose(ActionTable.k_Settle, door, HomeInteractable.k_Visit), Is.True);
            Assert.That(mall.Active, Is.SameAs(mall.Village.Room));
            Assert.That(mall.Guide.Active, Is.False);
        }

        [Test]
        public void EmptyBakery_CannotAttachStepAtExit()
        {
            TestGame game = Village();
            Mall mall = game.Mall;
            Visit(game, k_Pebble, StoryStage.First);
            mall.Start(mall.Bakery.Id);
            foreach (var shelf in mall.Bakery.Shelves.ToArray()) Assert.That(mall.Bakery.TryStore(shelf), Is.True);
            mall.Wombat.Mover.Place(mall.Bakery.Layout.HoleFloor);
            Assert.That(mall.Stories.TryAct(mall.Village.Find(k_Pebble), StoryStage.Second), Is.False);
        }

        [Test]
        public void OfflineClerks_RealHarvestAndSaleFinishWaitingOnlyOnce()
        {
            TestGame game = Village();
            Mall mall = game.Mall;
            game.State.AddCoins(100000d);
            Visit(game, k_Dew, StoryStage.First);
            Visit(game, k_Dew, StoryStage.Second);
            Visit(game, k_Moss, StoryStage.First);
            Visit(game, k_Moss, StoryStage.Second);
            FarmArea farm = mall.Farm;
            var berry = game.Tables.Get<CropTable>("strawberry");
            PlotInteractable plot = farm.Plots.First();
            if (!plot.IsTilled) plot.Till();
            plot.Plant(berry, false);
            plot.Tick(9999);
            var worker = farm.Candidates.First();
            Assert.That(farm.TryHire(worker, farm.Barn, farm.WageFor(worker, farm.Barn)), Is.True);
            mall.Start(mall.Restaurant.Id);
            var tank = mall.Restaurant.Tanks[0];
            var board = mall.Restaurant.Boards[0];
            game.State.AddItem(game.Tables.Get<DishTable>("dish_crucian").Fish, 6);
            mall.Wombat.Mover.Place(tank.Position - Vector2.UnitY * 0.6f);
            mall.Tick(0.05);
            mall.Wombat.Mover.Place(new Vector2(-2.6f, -4f));
            mall.Tick(0.05);
            var cook = mall.Restaurant.Candidates.First();
            Assert.That(mall.Restaurant.TryHire(cook, board, mall.Restaurant.WageFor(cook, board)), Is.True);
            game.Tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).ArrivalSeconds = 4;
            int completed = 0;
            mall.Stories.Completed += _ => completed++;
            Assert.That(Offline.Settle(game.State, mall, game.Tables, 7200d).Dishes, Is.GreaterThan(0));
            Assert.That(completed, Is.EqualTo(2));
            Assert.That(mall.Stories.Finished, Is.EqualTo(2));
        }

        [TestCase("b01")]
        [TestCase("b02")]
        public void Supper_RequiresAllSixRealActionsAndKeepsStampThroughSave(string stamp)
        {
            TestGame game = Village();
            Mall mall = game.Mall;
            NeighborStories stories = mall.Stories;
            foreach (string id in Ids) Visit(game, id, StoryStage.First);
            Visit(game, k_Cloud, StoryStage.Second, stamp);
            Visit(game, k_Pebble, StoryStage.Second);
            Visit(game, k_Moss, StoryStage.Second);
            Visit(game, k_Dew, StoryStage.Second);
            Visit(game, k_Mist, StoryStage.Second);
            Visit(game, k_Acorn, StoryStage.Second);
            game.Bus.Publish(new Events.CastThrown(mall.Fishing));
            game.Bus.Publish(new Events.Harvested(null, game.Tables.Get<CropTable>("wheat"), 2));
            Assert.That(stories.Finished, Is.EqualTo(2));
            mall.Wombat.Mover.Place(mall.Wombat.Mover.Position - new Vector2(0f, 0.9f));
            mall.Tick(0.01d);
            Assert.That(stories.Finished, Is.EqualTo(3));
            game.Bus.Publish(new Events.DishServed(null, null));
            game.Bus.Publish(new Events.Harvested(null, game.Tables.Get<CropTable>("strawberry"), 2));
            Assert.That(stories.Finished, Is.EqualTo(5));
            Assert.That(stories.SupperReady, Is.False);
            mall.Start(mall.Fishing.Id);
            mall.Wombat.Mover.Place(stories.ReedBank - new Vector2(0.1f, 0f));
            mall.Tick(0.01d);
            Assert.That(mall.Fishing.TryInteract(), Is.True);
            Assert.That(stories.SupperReady, Is.True);
            Assert.That(stories.TryFinishSupper(), Is.False);
            mall.Start(mall.Plaza.Id);
            mall.Wombat.Mover.Place(stories.Table);
            Assert.That(stories.TryFinishSupper(), Is.True);
            Assert.That(stories.TryFinishSupper(), Is.False);
            SaveData legacy = GameSave.Capture(game.State, mall);
            Assert.That(stories.InvitationPending, Is.True);
            Assert.That(Reload(game).Mall.Stories.InvitationPending, Is.True);
            legacy.Village.DewInvited = null;
            string json = JsonConvert.SerializeObject(legacy);
            TestGame loaded = new TestGame();
            GameSave.Apply(JsonConvert.DeserializeObject<SaveData>(json), loaded.State, loaded.Mall, loaded.Tables);
            Assert.That(loaded.Mall.Stories.SupperSeen, Is.True);
            Assert.That(loaded.Mall.Stories.DewInvited, Is.True);
            Assert.That(loaded.Mall.Stories.InvitationPending, Is.False);
            Assert.That(loaded.Mall.Stories.Bread, Is.EqualTo(stamp));
            Assert.That(loaded.Mall.Village.Residents.All(r => !r.WishGranted), Is.True);
        }
    }
}
