using System.Linq;
using System.Numerics;
using Newtonsoft.Json;
using NUnit.Framework;
using ZooTycoon.Core;

namespace ZooTycoon.Tests
{
    public sealed class BakeryChapterTests
    {
        private static SaveData Start(TestGame game)
        {
            Mall mall = game.Mall;
            mall.StartNew();
            SaveData save = GameSave.Capture(game.State, mall);
            save.Areas.Single(a => a.Id == BakeryArea.k_Id).Open = true;
            save.Village.StoriesOpen = true;
            return save;
        }

        private static void Restore(TestGame game, SaveData data)
        {
            GameSave.Apply(JsonConvert.DeserializeObject<SaveData>(JsonConvert.SerializeObject(data)),
                game.State, game.Mall, game.Tables);
        }

        private static void Visit(Mall mall, BakeryTask task)
        {
            var chapter = mall.Chapter;
            mall.Start(chapter.Area.Id);
            mall.Wombat.Mover.Place(chapter.Point);
            Assert.That(chapter.Task, Is.EqualTo(task));
            Assert.That(mall.Scene.TryAction(StoryAction.Errand), Is.True, task.ToString());
        }

        private static BakeryChapterSave ToWindow(TestGame game, SaveData data)
        {
            BakeryChapterSave log = data.Village.BakeryChapter;
            log.Loaves = log.Sold = game.Mall.Chapter.SaleTarget;
            log.OwnerSale = log.ClerkSale = log.QueueSeen = true;
            data.Stars[BakeryArea.k_Id] = 1;
            return log;
        }

        [Test]
        public void NewGame_GatesBagAndMealButDoesNotRelockEarlierVillages()
        {
            TestGame game = new TestGame();
            SaveData data = Start(game);
            Mall mall = game.Mall;
            Restore(game, data);
            Assert.That(mall.Chapter.Stage, Is.EqualTo(1));
            Assert.That(mall.Stories.Track(mall.Stories.Cloud), Is.False);
            mall.Tick(0.25);
            SaveData first = GameSave.Capture(game.State, mall);
            mall.Tick(0.25);
            Assert.That(first.Village.BakeryChapter.Seconds[0], Is.EqualTo(0.25));
            Restore(game, first);
            Assert.That(mall.Chapter.TotalSeconds, Is.EqualTo(0.25));
            mall.Tick(2d);
            mall.Chapter.RecordInput();
            mall.Tick(0.125);
            var timings = GameSave.Capture(game.State, mall).Village.BakeryChapter;
            Assert.That(timings.HandsOn[0], Is.EqualTo(0.125));
            Assert.That(timings.Seconds[0], Is.EqualTo(2.375));
            data.Village.BakeryChapter = null;
            Restore(game, data);
            Assert.That(mall.Chapter.Enabled, Is.False);
            Assert.That(mall.Stories.Track(mall.Stories.Cloud), Is.True);
        }

        [Test]
        public void ExistingVillage_CanOptInWithoutLockingTheMainStory()
        {
            TestGame game = new TestGame();
            SaveData data = Start(game);
            data.Village.BakeryChapter = null;
            Restore(game, data);
            Mall mall = game.Mall;
            mall.Start(PlazaArea.k_Id);
            mall.Wombat.Mover.Place(mall.Chapter.Hatch);
            Assert.That(mall.Scene.Action, Is.EqualTo(StoryAction.None));
            Assert.That(mall.Scene.TryTap(mall.Chapter.Hatch), Is.True);
            Assert.That(mall.Chapter.ConsumeCheckpoint(), Is.True);
            Assert.That(mall.Chapter.ConsumeCheckpoint(), Is.False);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(mall.Chapter.SideStory, Is.True);
            Assert.That(mall.Chapter.Stage, Is.EqualTo(4));
            Assert.That(mall.Chapter.TryRevisit(), Is.False);
            Assert.That(mall.Stories.Track(mall.Stories.Cloud), Is.True);
        }

        [Test]
        public void RestoreMill_RequiresWalkingAndReadingOneLetter()
        {
            TestGame game = new TestGame();
            SaveData data = Start(game);
            ToWindow(game, data);
            Restore(game, data);
            Mall mall = game.Mall;
            mall.Start(PlazaArea.k_Id);
            mall.Wombat.Mover.Place(mall.Chapter.Point + Vector2.UnitY * 10);
            Assert.That(mall.Scene.TryAction(StoryAction.Errand), Is.False);
            Visit(mall, BakeryTask.Hinge);
            Visit(mall, BakeryTask.Repair);
            Visit(mall, BakeryTask.Plank);
            Assert.That(mall.Scene.TryTap(mall.Chapter.BoardCenter), Is.True);
            Restore(game, GameSave.Capture(game.State, mall));
            Visit(mall, BakeryTask.Plank);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(mall.Chapter.Plank && mall.Chapter.Repaired, Is.True);
            Visit(mall, BakeryTask.Window);
            Assert.That(mall.Scene.Cloud.Line, Is.EqualTo("mill_fold"));
            Assert.That(mall.Scene.Dew, Is.Not.Null);
            Assert.That(mall.Chapter.WrapPaid || mall.Scene.TryAction(StoryAction.Errand), Is.False);
            SaveData paid = GameSave.Capture(game.State, mall);
            paid.Village.BakeryChapter.Rabbit = 2;
            Restore(game, paid);
            Visit(mall, BakeryTask.Wrap);
            Assert.That(mall.Chapter.Task, Is.EqualTo(BakeryTask.Accept));
            Restore(game, GameSave.Capture(game.State, mall));
            Letter order = mall.Mailbox.Unread.Single(l => l.Id == LetterTable.k_MillOrder);
            Assert.That(mall.Mailbox.TryRead(order), Is.True);
            Assert.That(mall.Mailbox.TryRead(order), Is.False);
            Assert.That(mall.Chapter.Task, Is.EqualTo(BakeryTask.None));
        }

        [Test]
        public void Packing_UsesRealStockAndReturnsOnlyUnsentItems()
        {
            TestGame game = new TestGame();
            SaveData data = Start(game);
            BakeryChapterSave log = ToWindow(game, data);
            log.Window = log.Opened = log.Accepted = log.Equipped = true;
            Restore(game, data);
            Mall mall = game.Mall;
            int count = mall.Chapter.Load;
            ShelfInteractable shelf = mall.Bakery.Shelves.First();
            BreadTable bread = game.Tables.Get<BreadTable>("b01");
            Assert.That(shelf.Put(bread, count), Is.EqualTo(count));
            Visit(mall, BakeryTask.Pack);
            Assert.That(mall.Bakery.StockOf(bread), Is.Zero);
            Assert.That(mall.Chapter.TryUnpack(), Is.True);
            Assert.That(mall.Bakery.StockOf(bread), Is.EqualTo(count));
            Visit(mall, BakeryTask.Pack);
            double wallet = game.State.Coins;
            mall.Chapter.ConsumeCheckpoint();
            Visit(mall, BakeryTask.Dispatch);
            Assert.That(mall.Chapter.ConsumeCheckpoint(), Is.True);
            Assert.That(mall.Chapter.Packed, Is.Zero);
            Assert.That(game.State.Coins - wallet, Is.EqualTo(count * bread.Price));
            Assert.That(mall.Chapter.Sold, Is.EqualTo(log.Sold));
            Assert.That(mall.Chapter.Task, Is.EqualTo(BakeryTask.Grain));
            Visit(mall, BakeryTask.Grain);
            Visit(mall, BakeryTask.Sift);
            Assert.That(mall.Chapter.Sifted, Is.True);
            Assert.That(mall.Chapter.TryUnpack(), Is.False);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TwoStops_PayOnceAndKeepTheLastStampLockedUntilNineVisits(bool wheel)
        {
            TestGame game = new TestGame();
            SaveData data = Start(game);
            BakeryChapterSave log = ToWindow(game, data);
            log.Opened = log.Window = log.Accepted = log.Equipped = log.Bridge = log.Sifted = true;
            Mall mall = game.Mall;
            log.Shipped = mall.Chapter.Halfway;
            log.Packed = game.Mall.Village.Config.MillOrder.RollLoad;
            Restore(game, data);
            mall.Start(PlazaArea.k_Id);
            mall.Wombat.Mover.Place(wheel ? mall.Chapter.Mill : mall.Chapter.Porch);
            double wallet = game.State.Coins;
            Visit(mall, wheel ? BakeryTask.Wheel : BakeryTask.Awning);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(mall.Chapter.Packed, Is.EqualTo(log.Packed / 2));
            Visit(mall, wheel ? BakeryTask.Awning : BakeryTask.Wheel);
            Assert.That(game.State.Coins - wallet, Is.EqualTo(log.Packed * game.Tables.Get<BreadTable>("b02").Price));
            SaveData finale = GameSave.Capture(game.State, mall);
            finale.Village.BakeryChapter.Packed = log.Packed;
            Restore(game, finale);
            Visit(mall, BakeryTask.Cart);
            double paid = game.State.Coins;
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(mall.Chapter.Shipped, Is.EqualTo(mall.Chapter.Total));
            Assert.That(game.State.Coins, Is.EqualTo(paid));
            Assert.That(mall.Chapter.Stage, Is.EqualTo(7));
            Assert.That(mall.Stories.Track(mall.Stories.Cloud), Is.False);
        }
    }
}
