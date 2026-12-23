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
            string json = JsonConvert.SerializeObject(GameSave.Capture(game.State, mall));
            TestGame loaded = new TestGame();
            GameSave.Apply(JsonConvert.DeserializeObject<SaveData>(json), loaded.State, loaded.Mall, loaded.Tables);
            Assert.That(loaded.Mall.Stories.SupperSeen, Is.True);
            Assert.That(loaded.Mall.Stories.Bread, Is.EqualTo(stamp));
            Assert.That(loaded.Mall.Village.Residents.All(r => !r.WishGranted), Is.True);
        }
    }
}
