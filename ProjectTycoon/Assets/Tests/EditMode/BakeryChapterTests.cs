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

        private static bool Press(Mall mall, int station)
        {
            Vector2 point = mall.Chapter.StationPoint(station);
            mall.Wombat.Mover.Place(point);
            return mall.Scene.TryTap(point);
        }

        private static void FinishStation(Mall mall)
        {
            BakeryChapter c = mall.Chapter;
            string id = c.WorkId;
            int steps = 0;
            while (c.WorkId == id)
            {
                int index;
                if (c.Work.Gate is MillGateData gate)
                    index = c.SmallWater == gate.Small ? 2 : c.LargeWater == 0 ? 0 : 1;
                else if (c.FoldPattern != null) index = c.FoldPattern[c.Folded] == 'L' ? 0 : 1;
                else index = c.AtFieldJob ? c.FieldNext : c.NextIngredient;
                Assert.That(Press(mall, index), Is.True, id);
                Assert.That(++steps, Is.LessThan(50), id);
            }
        }

        private static void FinishWork(Mall mall, bool other = false)
        {
            var chapter = mall.Chapter;
            int count = 0;
            while (chapter.Task == BakeryTask.Work)
            {
                string id = chapter.WorkId;
                WombatArea destination = chapter.Area;
                Vector2 point = other && chapter.Alternative ? chapter.OtherPoint : chapter.Point;
                mall.Start(destination.Id);
                mall.Wombat.Mover.Place(point);
                Assert.That(chapter.WorkId, Is.EqualTo(id));
                if (chapter.StationCount > 0) FinishStation(mall);
                else Assert.That(mall.Scene.TryTap(point), Is.True, id);
                Assert.That(chapter.Done(id), Is.True, id);
                Assert.That(++count, Is.LessThanOrEqualTo(mall.Village.Config.MillOrder.Work.Count));
            }
        }

        private static BakeryChapterSave ToWindow(TestGame game, SaveData data)
        {
            BakeryChapterSave log = data.Village.BakeryChapter;
            log.Loaves = log.Sold = game.Mall.Chapter.SaleTarget;
            log.OwnerSale = log.ClerkSale = log.QueueSeen = true;
            data.Stars[BakeryArea.k_Id] = 1;
            // 구 버전에서 첫 별을 얻은 파일을 불러온다.
            log.Finished = null;
            return log;
        }

        [Test]
        public void Ferry_RequiresCastingOffAndMooringBeforeOpeningTheStall()
        {
            var game = new TestGame();
            var start = Start(game);
            var log = ToWindow(game, start);
            Mall mall = game.Mall;
            log.Shipped = mall.Chapter.Total;
            log.Window = log.Accepted = log.Opened = log.Equipped = true;
            Restore(game, start);
            var chapter = mall.Chapter;
            mall.Start(mall.Mill.Id);
            var player = mall.Wombat.Mover;
            Assert.That(chapter.WorkId, Is.EqualTo("launch"));
            player.Place(MillArea.Pier - Vector2.UnitY);
            mall.Tick(0.05);
            Assert.That(player.Position, Is.EqualTo(MillArea.Pier));
            Visit(mall, BakeryTask.Work);
            var next = chapter.Point;
            Assert.That(mall.Mill.Nav.FindPath(player.Position, next), Is.Not.Empty);
            foreach (Vector2 rock in MillArea.Rocks)
                Assert.That(mall.Mill.Nav.IsWalkable(rock), Is.False);
            player.Place(next);
            Assert.That(mall.Mill.Sailing, Is.True);
            mall.Tick(0.05);
            Assert.That(chapter.Companion?.Line, Is.EqualTo("mill_ask_buoy1"));
            var seat = chapter.Companion.Position - player.Position;
            player.Place(next + Vector2.UnitX * 0.25f);
            mall.Tick(0.05);
            Assert.That(Vector2.Distance(chapter.Companion.Position - player.Position, seat), Is.LessThan(0.001f));
            Visit(mall, BakeryTask.Work);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(chapter.WorkId, Is.EqualTo("buoy2"));
            Visit(mall, BakeryTask.Work);
            player.Place(MillArea.Quay - Vector2.UnitY);
            mall.Tick(0.05);
            Assert.That(player.Position, Is.EqualTo(MillArea.Quay));
            Assert.That(chapter.WorkId, Is.EqualTo("dock"));
            player.Place(MillArea.Quay + Vector2.UnitY * 0.18f);
            Assert.That(chapter.GrabWork(chapter.Point), Is.True);
            mall.Tick(0.05);
            mall.Tick(0.05);
            chapter.DragWork(chapter.SlideEnd, true);
            Assert.That(chapter.WorkId, Is.EqualTo("stall"));
            double before = game.State.Coins;
            for (int i = 0; chapter.WorkId != "service" && i < 20; i++) Visit(mall, BakeryTask.Work);
            Assert.That(chapter.WorkId, Is.EqualTo("service"));
            Assert.That(Press(mall, 2), Is.False);
            mall.Tick(0.05);
            Assert.That(chapter.Partner?.Line, Is.EqualTo("mill_need_loaf"));
            Assert.That(chapter.Prepared, Is.Zero);
            Assert.That(Press(mall, 6), Is.False);
            Assert.That(Press(mall, 1), Is.False);
            Assert.That(Press(mall, 0), Is.True);
            Assert.That(Press(mall, 4), Is.True);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(chapter.NextIngredient, Is.EqualTo(6));
            Assert.That(game.State.Coins, Is.EqualTo(before));
            Assert.That(Press(mall, 6), Is.True);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(Press(mall, 6), Is.False);
            Assert.That(chapter.OrdersServed, Is.EqualTo(1));
            Assert.That(chapter.Ticket.Trader, Is.EqualTo(5));
            Assert.That(game.State.Coins - before, Is.EqualTo(mall.Village.Config.MillOrder.Tickets[0].Pay));
            FinishStation(mall);
            Assert.That(chapter.OrdersServed, Is.EqualTo(6));
            Assert.That(chapter.WorkId, Is.EqualTo("sail"));
            for (int i = 0; chapter.WorkId != "land" && i < 5; i++) Visit(mall, BakeryTask.Work);
            Assert.That(chapter.WorkId, Is.EqualTo("land"));
            var saved = GameSave.Capture(game.State, mall);
            var old = saved.Village.BakeryChapter;
            old.Finished.Remove("service");
            old.OrdersServed = 0;
            old.StallCoins = 0;
            mall.Start(PlazaArea.k_Id);
            Restore(game, saved);
            Assert.That(chapter.WorkId, Is.EqualTo("land"));
            Assert.That(chapter.Done("service"), Is.True);
            Assert.That(player.Position, Is.EqualTo(MillArea.Quay));
            Assert.That(mall.Scene.TryAction(StoryAction.Errand), Is.False);
            FinishWork(mall);
            Assert.That(chapter.Done("land"), Is.True);
            Assert.That(chapter.Shipped, Is.EqualTo(chapter.Total));
            Assert.That(game.State.Coins - before, Is.EqualTo(mall.Village.Config.MillOrder.Tickets.Sum(t => t.Pay)));
        }

        [Test]
        public void StampedBag_ReturnsToTheInvitationAtTheBakeryDoor()
        {
            var game = new TestGame();
            var save = Start(game);
            save.Village.GuestCloudStory = StoryStage.Done;
            save.Village.SupperBread = "b01";
            save.Area = BakeryArea.k_Id;
            Restore(game, save);
            Assert.That(game.Mall.Stories.CanInviteDew, Is.True);
            Assert.That(game.Mall.Wombat.Mover.Position, Is.EqualTo(game.Mall.Stories.InvitationPoint));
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
        public void ThreeAnswers_SurviveEachHandoffAndChangeTheNextMeeting()
        {
            TestGame game = new TestGame();
            SaveData start = Start(game);
            Mall mall = game.Mall;
            var chapter = mall.Chapter;
            var log = start.Village.BakeryChapter;
            log.Loaves = log.Sold = chapter.SaleTarget;
            log.OwnerSale = log.ClerkSale = log.QueueSeen = true;
            start.Stars[BakeryArea.k_Id] = 1;
            foreach (int mask in Enumerable.Range(0, 8))
            {
                Restore(game, start);
                while (chapter.Stage < 4)
                {
                    var job = chapter.Work;
                    Assert.That(job, Is.Not.Null);
                    int bit = job.Id == "seat" ? 1 : job.Id == "tools" ? 2 : job.Id == "guide" ? 4 : 0;
                    bool second = (mask & bit) != 0;
                    mall.Start(chapter.Area.Id);
                    mall.Wombat.Mover.Place(second ? chapter.OtherPoint : chapter.Point);
                    Assert.That(chapter.AtOther, Is.EqualTo(second), job.Id);
                    Assert.That(mall.Scene.TryAction(StoryAction.Errand), Is.True, job.Id);
                    Assert.That(chapter.ChoseOther(job.Id), Is.EqualTo(second));
                    if (bit != 0) Restore(game, GameSave.Capture(game.State, mall));
                }
                Assert.That(chapter.MillOpen, Is.True);
                foreach (MillWorkData job in mall.Village.Config.MillOrder.Work.Where(w => w.Recall != null))
                {
                    int bit = job.Recall == "seat" ? 1 : job.Recall == "tools" ? 2 : job.Recall == "guide" ? 4 : 0;
                    Assert.That(chapter.Remember(job), Is.EqualTo((mask & bit) != 0), job.Id);
                }
            }
        }

        [Test]
        public void Intake_CancelWrongSideAndReloadKeepThePinnedWaterway()
        {
            TestGame game = new TestGame();
            SaveData start = Start(game);
            ToWindow(game, start);
            Mall mall = game.Mall;
            BakeryChapter chapter = mall.Chapter;
            Restore(game, start);
            mall.Start(mall.Mill.Id);
            Visit(mall, BakeryTask.Work);
            Visit(mall, BakeryTask.Work);
            Assert.That(chapter.WorkId, Is.EqualTo("intake_low"));
            mall.Wombat.Mover.Place(chapter.Point);
            Assert.That(chapter.GrabWork(chapter.Point), Is.True);
            chapter.DragWork(chapter.SlideEnd, false);
            chapter.DragWork(null, true);
            Assert.That(chapter.WaterLevel, Is.Zero);
            Assert.That(chapter.DragPosition, Is.Null);
            Assert.That(chapter.GrabWork(chapter.Point), Is.True);
            chapter.DragWork(chapter.SlideEnd, true);
            Assert.That(chapter.WaterLevel, Is.EqualTo(-1));
            Visit(mall, BakeryTask.Work);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(mall.Active, Is.SameAs(mall.Mill));
            Assert.That(chapter.Done("intake_pin"), Is.True);
            Assert.That(chapter.WaterLevel, Is.EqualTo(-1));
            Visit(mall, BakeryTask.Work);
            Assert.That(chapter.WorkId, Is.EqualTo("intake_float"));
            Assert.That(Press(mall, 1), Is.False);
            Assert.That(Press(mall, 0), Is.True);
            Assert.That(Press(mall, 0), Is.False);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(chapter.LargeWater, Is.EqualTo(3));
            Assert.That(chapter.SmallWater, Is.Zero);
            Assert.That(Press(mall, 1), Is.True);
            Assert.That(chapter.LargeWater, Is.Zero);
            Assert.That(chapter.WaterLevel, Is.EqualTo(1));
            mall.Wombat.Mover.Place(chapter.OtherPoint);
            Assert.That(mall.Scene.TryTap(chapter.OtherPoint), Is.False);
            mall.Tick(0.02);
            Assert.That(chapter.Companion?.Line, Is.EqualTo("mill_miss_flow"));
            Assert.That(chapter.WorkId, Is.EqualTo("flow"));
            Visit(mall, BakeryTask.Work);
            Assert.That(chapter.WaterLevel, Is.Zero);
            Assert.That(chapter.WorkId, Is.EqualTo("irrigate"));
            FinishStation(mall);
            Assert.That(chapter.Task, Is.EqualTo(BakeryTask.Hinge));
        }

        private static Mall BeginFieldJob(TestGame game, string id, bool rolls = false)
        {
            SaveData save = Start(game);
            var log = ToWindow(game, save);
            log.Finished = BakeryChapterSave.NewVillage().Finished;
            log.Field = new WheatfieldSave();
            foreach (var job in game.Mall.Village.Config.MillOrder.Work)
            {
                if (job.Id == id) break;
                log.Finished.Add(job.Id);
            }
            log.Hinge = log.Window = log.Opened = log.Accepted = id != "irrigate";
            if (id == "specialty")
            {
                log.Equipped = log.PicnicSale = true;
                log.Packed = game.Mall.Chapter.Load;
                if (rolls) log.Answers.Add("picnic");
            }
            Restore(game, save);
            Mall mall = game.Mall;
            mall.Start(mall.Chapter.Area.Id);
            Assert.That(mall.Chapter.WorkId, Is.EqualTo(id));
            return mall;
        }

        [Test]
        public void Field_SowOutOfOrderDivertDrainAndHarvestAfterReload()
        {
            var game = new TestGame();
            Mall mall = BeginFieldJob(game, "irrigate");
            BakeryChapter c = mall.Chapter;
            for (int i = 0; i < c.StationCount; i++)
                Assert.That(mall.Mill.Nav.IsWalkable(c.StationPoint(i)), Is.True, i.ToString());
            Assert.That(c.TryFieldStep(), Is.False);
            Assert.That(mall.Scene.TryTap(c.StationPoint(3)), Is.False);
            Assert.That(Press(mall, 3), Is.True);
            Assert.That(Press(mall, 3), Is.False);
            Assert.That(Press(mall, 6), Is.True);
            Assert.That(c.WetBed, Is.Zero);
            Assert.That(Press(mall, 4), Is.True);
            Assert.That(c.WetBed, Is.EqualTo(3));
            Assert.That(Press(mall, 3), Is.True);
            Assert.That(Press(mall, 3), Is.False);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(c.BedPhase(3), Is.EqualTo(2));
            Assert.That(Press(mall, 6), Is.True);
            Assert.That(c.BedPhase(3), Is.EqualTo(3));
            mall.Wombat.Mover.Place(c.StationPoint(3));
            Assert.That(c.TryFieldStep(), Is.True);
            Assert.That(Press(mall, 3), Is.False);
            FinishStation(mall);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(c.RestoredField, Is.True);
            Assert.That(c.Task, Is.EqualTo(BakeryTask.Hinge));
        }

        [Test]
        public void Field_GuideBypassesBothPillarsAndLeadsBackToTheWorkshop()
        {
            var game = new TestGame();
            var mall = BeginFieldJob(game, "irrigate");
            foreach (Vector2 start in new[] { new Vector2(-1.9f, -5.34f), new Vector2(1.9f, -17.34f),
                new Vector2(3f, -9.2f), new Vector2(11.38f, -14.06f), new Vector2(7.62f, -9.54f) })
            {
                Vector2 at = start;
                bool enter = start.X < 3.4f;
                for (int i = 0; i < 90 && (enter ? at.X < 7.3f : at.X > 3.5f); i++)
                {
                    at += mall.Mill.FieldDirection(at, enter) * 0.2f;
                    Assert.That(mall.Mill.Nav.IsWalkable(at), Is.True, at.ToString());
                }
                Assert.That(enter ? at.X >= 7.3f : at.X <= 3.5f, Is.True, start.ToString());
            }
        }

        [Test]
        public void Field_MovedShelfAndBagMarkerNeverUnpackDuringFinishing()
        {
            var game = new TestGame();
            var mall = BeginFieldJob(game, "specialty");
            var data = GameSave.Capture(game.State, mall);
            var shelf = data.Areas.Single(a => a.Id == BakeryArea.k_Id).Things.First(t => t.Kind == ShelfInteractable.k_Id);
            shelf.X = 1.4f;
            shelf.Y = -3.4f;
            Restore(game, data);
            var c = mall.Chapter;
            Assert.That(Press(mall, 0), Is.True);
            Assert.That(Press(mall, 1), Is.True);
            Assert.That(Press(mall, 0), Is.True);
            Assert.That(c.FinishStep, Is.EqualTo(3));
            mall.Wombat.Mover.Place(c.StationPoint(1));
            Assert.That(mall.Scene.TryTap(c.Bench + Vector2.UnitY * 0.46f), Is.False);
            Assert.That(c.Packed, Is.EqualTo(c.Load));
            Assert.That(c.FinishStep, Is.EqualTo(3));
            Assert.That(Press(mall, 1), Is.True);
        }

        [Test]
        public void Field_RedGrainFirstWrongSieveAndBagPreserveTheHopper()
        {
            var game = new TestGame();
            Mall mall = BeginFieldJob(game, "grind");
            var c = mall.Chapter;
            Assert.That(Press(mall, 1), Is.True);
            Assert.That(Press(mall, 2), Is.False);
            Assert.That(Press(mall, 3), Is.True);
            Assert.That(Press(mall, 4), Is.False);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(c.FieldNext, Is.EqualTo(5));
            Assert.That(Press(mall, 5), Is.True);
            Assert.That(c.Sacks(true), Is.EqualTo(1));
            Assert.That(Press(mall, 1) && Press(mall, 3) && Press(mall, 5), Is.True);
            Assert.That(Press(mall, 1), Is.False);
            FinishStation(mall);
            Assert.That(c.Sacks(true), Is.EqualTo(2));
            Assert.That(c.Sacks(false), Is.EqualTo(2));
            Assert.That(c.WorkId, Is.EqualTo("fine"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Field_ThreeRecipesUseTheirOwnFlourAndKeepOneSack(bool rolls)
        {
            var game = new TestGame();
            Mall mall = BeginFieldJob(game, "specialty", rolls);
            var c = mall.Chapter;
            string choices = rolls ? "LRLRLRRLR" : "LRLRLRLRL";
            for (int i = 0; i < choices.Length; i++)
            {
                int side = choices[i] == 'L' ? 0 : 1;
                Assert.That(Press(mall, 1 - side), Is.False);
                Assert.That(c.FinishStep, Is.EqualTo(i));
                Assert.That(Press(mall, side), Is.True);
                if (i == 2)
                {
                    mall.Wombat.Mover.Place(c.StationPoint(1));
                    Assert.That(mall.Scene.TryTap(c.Bench + Vector2.UnitY * 0.46f), Is.False);
                    Assert.That(c.FinishStep, Is.EqualTo(3));
                }
                if (i == 3) Restore(game, GameSave.Capture(game.State, mall));
            }
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(c.Packed, Is.EqualTo(c.Load));
            Assert.That(c.SpecialBags, Is.True);
            Assert.That(c.Sacks(rolls), Is.Zero);
            Assert.That(c.Sacks(!rolls), Is.EqualTo(1));
            Assert.That(c.WorkId, Is.EqualTo("separate"));
            double balance = game.State.Coins;
            FinishWork(mall);
            Visit(mall, BakeryTask.Dispatch);
            Assert.That(c.Shipped, Is.EqualTo(6));
            Assert.That(game.State.Coins - balance, Is.EqualTo(rolls ? 120 : 90));
        }

        [Test]
        public void Fold_WrongDirectionAndCancelledDragKeepTheLastCorrectCrease()
        {
            var game = new TestGame();
            var data = Start(game);
            Mall mall = game.Mall;
            var log = ToWindow(game, data);
            log.Window = log.Opened = log.Accepted = true;
            Restore(game, data);
            var c = mall.Chapter;
            for (int i = 0; c.WorkId != "fold" && i < 30; i++) Visit(mall, BakeryTask.Work);
            Assert.That(c.WorkId, Is.EqualTo("fold"));
            mall.Wombat.Mover.Place(c.FoldCenter);
            Assert.That(mall.Scene.TryAction(StoryAction.Errand), Is.False);
            Assert.That(c.GrabWork(c.FoldCenter), Is.True);
            c.DragWork(null, true);
            Assert.That(c.Folded, Is.Zero);
            Assert.That(c.GrabWork(c.FoldCenter), Is.True);
            c.DragWork(c.FoldCenter - Vector2.UnitX, true);
            Assert.That(Press(mall, 0), Is.False);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(c.Folded, Is.EqualTo(1));
            mall.Wombat.Mover.Place(c.StationPoint(1));
            Assert.That(mall.Scene.TryAction(StoryAction.Errand), Is.True);
            Assert.That(Press(mall, 0), Is.True);
            Assert.That(c.Done("fold"), Is.True);
        }

        [Test]
        public void EarlyOvens_KeepTheMillLockedUntilTheBakeryIsReady()
        {
            var game = new TestGame();
            SaveData start = Start(game);
            var log = start.Village.BakeryChapter;
            log.Equipped = true;
            log.Finished = null;
            Restore(game, start);
            Assert.That(game.Mall.Chapter.MillOpen, Is.False);
            Assert.That(game.Mall.Chapter.Done("wheel"), Is.False);
            Assert.That(game.Mall.Chapter.Done("bake"), Is.False);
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
            FinishWork(mall);
            Visit(mall, BakeryTask.Hinge);
            FinishWork(mall);
            Visit(mall, BakeryTask.Repair);
            FinishWork(mall);
            Visit(mall, BakeryTask.Plank);
            Assert.That(mall.Scene.TryTap(mall.Chapter.BoardCenter), Is.True);
            Restore(game, GameSave.Capture(game.State, mall));
            Visit(mall, BakeryTask.Plank);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(mall.Chapter.Plank && mall.Chapter.Repaired, Is.True);
            FinishWork(mall);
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
            FinishWork(mall);
            Assert.That(mall.Chapter.Task, Is.EqualTo(BakeryTask.None));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Picnic_RealBreadFillsThreeBagsAndNeedsACustomer(bool rolls, bool cloud)
        {
            var game = new TestGame();
            var data = Start(game);
            BakeryChapterSave log = ToWindow(game, data);
            log.Window = log.Opened = log.Accepted = log.Equipped = true;
            Mall mall = game.Mall;
            log.Finished = BakeryChapterSave.NewVillage().Finished;
            foreach (MillWorkData job in mall.Village.Config.MillOrder.Work)
            {
                if (job.Id == "sketch_lunch") break;
                log.Finished.Add(job.Id);
            }
            Restore(game, data);
            BakeryChapter c = mall.Chapter;
            Assert.That(c.WorkId, Is.EqualTo("sketch_lunch"));
            for (int i = 0; i < 3; i++) Visit(mall, BakeryTask.Work);
            foreach (bool other in new[] { rolls, cloud })
            {
                mall.Start(c.Area.Id);
                Vector2 point = other ? c.OtherPoint : c.Point;
                mall.Wombat.Mover.Place(point);
                Assert.That(mall.Scene.TryTap(point), Is.True);
            }
            Assert.That(c.WorkId, Is.EqualTo("greet_line"));
            Assert.That(c.CloudPacks, Is.EqualTo(cloud));
            Assert.That(c.PicnicRolls, Is.EqualTo(rolls ? 4 : 2));
            BreadTable loaf = game.Tables.Get<BreadTable>("b01");
            BreadTable roll = game.Tables.Get<BreadTable>("b02");
            var shelf = mall.Bakery.Shelves.First();
            shelf.Put(loaf, 2);
            Visit(mall, BakeryTask.Work);
            if (!cloud) Visit(mall, BakeryTask.Pack);
            Assert.That(c.Packed, Is.EqualTo(2));
            Assert.That(c.Reserving, Is.EqualTo(cloud));
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(c.Product, Is.EqualTo(roll.Id));
            shelf = mall.Bakery.Shelves.First();
            shelf.Put(roll, 2);
            if (cloud) mall.Tick(0.05);
            else Visit(mall, BakeryTask.Pack);
            Assert.That(c.Packed, Is.EqualTo(4));
            // 구름이 포장한 경우 주인은 아직 광장에 있다. 풀 때는 직접 빵집에 들어간다.
            mall.Start(mall.Bakery.Id);
            mall.Wombat.Mover.Place(c.Bench);
            Assert.That(c.TryUnpack(), Is.True);
            Assert.That(mall.Bakery.StockOf(roll), Is.EqualTo(2));
            Assert.That(c.Packed, Is.EqualTo(2));
            Assert.That(mall.Scene.TryTap(c.Bench + Vector2.UnitY), Is.False);
            Assert.That(c.Packed, Is.EqualTo(2));
            Visit(mall, BakeryTask.Pack);
            shelf.Put(rolls ? roll : loaf, 2);
            Visit(mall, BakeryTask.Pack);
            Assert.That(c.Packed, Is.EqualTo(6));
            Assert.That(c.NeedsSale, Is.True);
            Assert.That(c.Task, Is.EqualTo(BakeryTask.None));
            var saved = GameSave.Capture(game.State, mall);
            saved.Village.BakeryChapter.PicnicSale = true;
            Restore(game, saved);
            Assert.That(c.NeedsSale, Is.False);
            Assert.That(c.WorkId, Is.EqualTo("share_pack"));
            mall.Start(mall.Bakery.Id);
            mall.Wombat.Mover.Place(c.Bench);
            Assert.That(mall.Scene.TryTap(c.Bench + Vector2.UnitY), Is.True);
            Assert.That(c.Packed, Is.LessThan(6));
            for (int i = 0; c.Packed < 6 && i < 3; i++) Visit(mall, BakeryTask.Pack);
            Assert.That(c.Packed, Is.EqualTo(6));
            double before = game.State.Coins;
            FinishWork(mall);
            Visit(mall, BakeryTask.Dispatch);
            Assert.That(c.Shipped, Is.EqualTo(6));
            Assert.That(c.Packed, Is.Zero);
            Assert.That(game.State.Coins - before, Is.EqualTo((6 - c.PicnicRolls) * loaf.Price + c.PicnicRolls * roll.Price));
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(c.Task, Is.EqualTo(BakeryTask.Grain));
        }

        [Test]
        public void OldMill_InProgressLoadKeepsItsFoldAndNeverCreatesHarvest()
        {
            var game = new TestGame();
            var save = Start(game);
            var log = ToWindow(game, save);
            log.Field = null;
            log.Finished = BakeryChapterSave.NewVillage().Finished;
            log.Window = log.Opened = log.Accepted = true;
            foreach (var job in game.Mall.Village.Config.MillOrder.Work)
            {
                if (job.Id == "fold") break;
                if (job.Id != "irrigate" && job.Id != "grind") log.Finished.Add(job.Id);
            }
            log.StationJob = "fold";
            log.Folded = 1;
            Restore(game, save);
            Restore(game, GameSave.Capture(game.State, game.Mall));
            var c = game.Mall.Chapter;
            Assert.That(c.WorkId, Is.EqualTo("fold"));
            Assert.That(c.Folded, Is.EqualTo(1));
            Assert.That(c.SpecialBags || c.RestoredField, Is.False);
            Assert.That(c.Sacks(false) + c.Sacks(true), Is.Zero);
        }

        [Test]
        public void OldLunch_OnlyStartedBoxesRetainThePreviousMenu()
        {
            var game = new TestGame();
            SaveData data = Start(game);
            BakeryChapterSave log = ToWindow(game, data);
            log.Window = log.Opened = log.Accepted = log.Equipped = true;
            Restore(game, data);
            Assert.That(game.Mall.Chapter.WorkId, Is.EqualTo("sketch_lunch"));
            var previous = GameSave.Capture(game.State, game.Mall);
            log = previous.Village.BakeryChapter;
            log.Packed = game.Mall.Chapter.Load;
            log.Finished.Add("separate");
            log.Finished.Add("strap");
            Restore(game, previous);
            Assert.That(game.Mall.Chapter.Task, Is.EqualTo(BakeryTask.Dispatch));
            Assert.That(game.Mall.Chapter.Product, Is.EqualTo("b01"));
        }

        [Test]
        public void Packing_UsesRealStockAndReturnsOnlyUnsentItems()
        {
            TestGame game = new TestGame();
            SaveData data = Start(game);
            BakeryChapterSave log = ToWindow(game, data);
            log.Window = log.Opened = log.Accepted = log.Equipped = true;
            log.Reserving = true;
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
            FinishWork(mall);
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
            FinishWork(mall);
            Visit(mall, wheel ? BakeryTask.Wheel : BakeryTask.Awning);
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(mall.Chapter.Packed, Is.EqualTo(log.Packed / 2));
            FinishWork(mall);
            Visit(mall, wheel ? BakeryTask.Awning : BakeryTask.Wheel);
            Assert.That(game.State.Coins - wallet, Is.EqualTo(log.Packed * game.Tables.Get<BreadTable>("b02").Price));
            SaveData finale = GameSave.Capture(game.State, mall);
            finale.Village.BakeryChapter.Packed = log.Packed;
            Restore(game, finale);
            Visit(mall, BakeryTask.Cart);
            Assert.That(mall.Chapter.Delegated, Is.True);
            Assert.That(mall.Chapter.Shipped, Is.LessThan(mall.Chapter.Total));
            FinishWork(mall);
            Visit(mall, BakeryTask.Mill);
            FinishWork(mall);
            double paid = game.State.Coins;
            Restore(game, GameSave.Capture(game.State, mall));
            Assert.That(mall.Chapter.Shipped, Is.EqualTo(mall.Chapter.Total));
            Assert.That(game.State.Coins, Is.EqualTo(paid));
            Assert.That(mall.Chapter.Stage, Is.EqualTo(7));
            Assert.That(mall.Stories.Track(mall.Stories.Cloud), Is.False);
        }
    }
}
