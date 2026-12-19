using System;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using ZooTycoon.Core;

namespace ZooTycoon.Tests
{
    public sealed class ResidentJobsTests
    {
        // 계산대에 줄이 생겨 첫 고용 걸음이 보일 때, 별 없이 첫 이웃을 들인다.
        private static TestGame WithResident()
        {
            TestGame game = new TestGame();
            game.Mall.StartNew();
            SaveData data = GameSave.Capture(game.State, game.Mall);
            data.QuestId = "q31";
            data.QuestRevealed = true;
            data.Area = BakeryArea.k_Id;
            data.Areas.Single(a => a.Id == BakeryArea.k_Id).Open = true;
            GameSave.Apply(data, game.State, game.Mall, game.Tables);
            Village village = game.Mall.Village;
            Resident first = village.Waiting.First(r => game.Tables.GetAll<BreadTable>().Any(b => b.Id == r.Favorite));
            Assert.That(village.TryMoveIn(0, first.Id), Is.True);
            game.State.AddCoins(1_000_000d);
            return game;
        }

        [Test]
        public void StartNew_NoHomes_NoOutsideHireOrPaidRefresh()
        {
            TestGame game = new TestGame();
            BakeryArea shop = game.Bakery;
            Candidate outsider = shop.Candidates[0];
            game.Mall.StartNew();
            double coins = game.State.Coins;

            Assert.That(shop.Candidates, Is.Empty);
            Assert.That(shop.TryRefreshCandidates(), Is.False);
            Assert.That(shop.TryHire(outsider, shop.Counter, shop.WageFor(outsider, shop.Counter)), Is.False);
            Assert.That(game.State.Coins, Is.EqualTo(coins));
        }

        [Test]
        public void OldSave_KeepsClerkAndPayday_WithoutFirstWageOrResident()
        {
            TestGame old = new TestGame();
            Clerk clerk = old.Hire(old.Bakery, old.Bakery.Counter, 50);
            SaveData data = GameSave.Capture(old.State, old.Mall);
            data.Village = null;
            TestGame loaded = new TestGame();
            loaded.Mall.StartNew();
            GameSave.Apply(data, loaded.State, loaded.Mall, loaded.Tables);
            Clerk restored = loaded.Bakery.ClerkOf(loaded.Bakery.Counter);
            Assert.That(restored.ResidentId, Is.Null);
            Assert.That(restored.Skill, Is.EqualTo(clerk.Skill));
            Assert.That(loaded.Bakery.Candidates, Is.Empty);
            Assert.That(loaded.Bakery.TryRefreshCandidates(), Is.False);
            Assert.That(loaded.State.Coins, Is.EqualTo(data.Coins));

            loaded.Mall.Payroll.Tick(loaded.Mall.Payroll.UntilPayday);
            Assert.That(loaded.State.Coins, Is.EqualTo(data.Coins - clerk.Wage));
            int left = 0;
            loaded.Bus.Subscribe<Events.ClerkLeft>(_ => left++);
            loaded.Bakery.Fire(restored, FireReason.Fired);
            Assert.That(restored.Leaving, Is.True);
            Assert.That(left, Is.Zero, "외부 점원은 구멍으로 걸어 나간다");
            for (int i = 0; i < 600 && left == 0; i++)
            {
                loaded.Bakery.Tick(0.05d);
            }

            Assert.That(left, Is.EqualTo(1));
            Assert.That(loaded.Mall.Village.Residents, Is.Empty);
        }

        [Test]
        public void Hire_PaysOnce_BlocksOtherAreas_UntilRest()
        {
            TestGame game = WithResident();
            BakeryArea shop = game.Bakery;
            FarmArea farm = game.Mall.Farm;
            Resident resident = game.Mall.Village.Residents.Single();
            Candidate candidate = shop.Candidates.Single();
            Assert.That(candidate.ResidentId, Is.EqualTo(resident.Id));
            Assert.That(candidate.Name, Is.EqualTo(resident.Name));
            Assert.That(candidate.Look, Is.SameAs(resident.Look));
            Assert.That(candidate.Trait, Is.SameAs(resident.Trait));
            int wage = shop.WageFor(candidate, shop.Counter);
            double coins = game.State.Coins;

            Assert.That(shop.TryRefreshCandidates(), Is.False);
            Assert.That(shop.TryHire(candidate, shop.Counter, wage), Is.True);
            Clerk clerk = shop.ClerkOf(shop.Counter);
            Assert.That(clerk.ResidentId, Is.EqualTo(resident.Id));
            Assert.That(resident.IsWorking, Is.True);
            Assert.That(shop.Candidates, Is.Empty);
            Assert.That(farm.Candidates, Is.Empty);
            Assert.That(farm.TryHire(candidate, farm.Barn, farm.WageFor(candidate, farm.Barn)), Is.False);
            Assert.That(game.State.Coins, Is.EqualTo(coins - wage));

            int left = 0;
            game.Bus.Subscribe<Events.ClerkLeft>(e =>
            {
                Assert.That(e.Clerk, Is.SameAs(clerk));
                left++;
            });
            shop.Fire(clerk, FireReason.Fired);
            Assert.That(left, Is.EqualTo(1), "다른 곳에 고용하기 전에 이전 그림을 지운다");
            Assert.That(clerk.Leaving, Is.True);
            Assert.That(resident.IsWorking, Is.False);
            Assert.That(farm.Candidates.Single().ResidentId, Is.EqualTo(resident.Id));
            Assert.That(farm.TryHire(candidate, farm.Barn, farm.WageFor(candidate, farm.Barn)), Is.True);
            for (int i = 0; i < 200; i++)
            {
                shop.Tick(0.05d);
            }

            Assert.That(left, Is.EqualTo(1), "퇴장을 한 번 더 처리하지 않는다");
        }

        [Test]
        public void RestWhileAway_RemovesPlazaFigureAndWakeTargetBeforeRehire()
        {
            TestGame game = WithResident();
            BakeryArea shop = game.Bakery;
            PlazaArea plaza = game.Mall.Plaza;
            Candidate candidate = shop.Candidates.Single();
            Assert.That(shop.TryHire(candidate, shop.Counter, shop.WageFor(candidate, shop.Counter)), Is.True);
            Clerk clerk = shop.ClerkOf(shop.Counter);
            game.Bus.Publish(new Events.ClerkWentOut(clerk));
            PlazaVisitor figure = plaza.Visitors.Single(v => v.Clerk == clerk);
            Assert.That(plaza.Things, Has.Some.InstanceOf<ClerkInteractable>());
            int removed = 0;
            game.Bus.Subscribe<Events.PlazaVisitorLeft>(e =>
            {
                if (e.Visitor == figure)
                {
                    removed++;
                }
            });

            shop.Fire(clerk, FireReason.Fired);
            Assert.That(removed, Is.EqualTo(1));
            Assert.That(plaza.Visitors.Contains(figure), Is.False);
            Assert.That(plaza.Things, Has.None.InstanceOf<ClerkInteractable>());
            Assert.That(shop.TryHire(candidate, shop.Counter, shop.WageFor(candidate, shop.Counter)), Is.True);
            Assert.That(shop.ClerkOf(shop.Counter), Is.Not.SameAs(clerk));
        }

        // 실제 오븐에서 크루아상을 꺼낸 순간 저장한다. 다음 빵은 식빵이고 밀은 남아 있지 않다.
        private static TestGame LoadCarryingBread()
        {
            TestGame game = WithResident();
            BakeryArea shop = game.Bakery;
            OvenInteractable oven = shop.Ovens[0];
            Candidate candidate = shop.Candidates.Single();
            Assert.That(shop.TryChoose(ActionTable.k_Bake, oven, "b02"), Is.True);
            Assert.That(shop.TryHire(candidate, oven, shop.WageFor(candidate, oven)), Is.True);
            Clerk clerk = shop.ClerkOf(oven);
            Assert.That(clerk.TrySetProduct("b01"), Is.True);
            game.State.TrySpendItem("wheat", game.State.Count("wheat"));
            game.Mall.Start(FarmArea.k_Id);
            for (int i = 0; i < 600 && clerk.Worker.Hands.Empty; i++)
            {
                shop.Tick(0.05d);
            }

            Hands hands = clerk.Worker.Hands;
            Assert.That(hands.Bread?.Id, Is.EqualTo("b02"));
            Assert.That(hands.Count, Is.GreaterThan(1));
            Assert.That(oven.IsEmpty, Is.True);
            TestGame loaded = new TestGame();
            GameSave.Apply(JsonConvert.DeserializeObject<SaveData>(game.Json()), loaded.State, loaded.Mall, loaded.Tables);
            Clerk restored = loaded.Bakery.Clerks.Single();
            Assert.That(restored.Product, Is.EqualTo("b01"));
            Assert.That(restored.Worker.Hands.Bread, Is.SameAs(loaded.Tables.Get<BreadTable>("b02")));
            Assert.That(restored.Worker.Hands.Count, Is.EqualTo(hands.Count));
            return loaded;
        }

        [Test]
        public void LoadCarriedBread_StocksItEvenWhenNextBatchCannotStart()
        {
            TestGame game = LoadCarryingBread();
            BakeryArea shop = game.Bakery;
            Hands hands = shop.Clerks.Single().Worker.Hands;
            int count = hands.Count;
            for (int i = 0; i < 600 && !hands.Empty; i++)
            {
                shop.Tick(0.05d);
            }

            Assert.That(hands.Empty, Is.True);
            Assert.That(shop.StockOf(game.Tables.Get<BreadTable>("b02")), Is.EqualTo(count));
            Assert.That(shop.Ovens[0].IsEmpty, Is.True);
        }

        [Test]
        public void FirstOfflineSettlement_StocksCarriedBreadOnce_AndKeepsOverflow()
        {
            TestGame game = LoadCarryingBread();
            Hands hands = game.Bakery.Clerks.Single().Worker.Hands;
            BreadTable bread = hands.Bread;
            int count = hands.Count;
            ShelfInteractable shelf = game.Bakery.Shelves.Single();
            shelf.Put(bread, shelf.Capacity - 1);

            Offline.Settle(game.State, game.Mall, game.Tables, 1d);
            Assert.That(shelf.Stock, Is.EqualTo(shelf.Capacity));
            Assert.That(hands.Count, Is.EqualTo(count - 1));
            Offline.Settle(game.State, game.Mall, game.Tables, 1d);
            Assert.That(hands.Count, Is.EqualTo(count - 1), "진열대가 가득 차면 그대로 든다");

            for (int i = 0; i < count; i++)
            {
                shelf.TryPick();
            }

            Offline.Settle(game.State, game.Mall, game.Tables, 1d);
            Assert.That(hands.Empty, Is.True);
            Assert.That(shelf.Bread, Is.SameAs(bread));
            Assert.That(shelf.Stock, Is.EqualTo(shelf.Capacity - 1));
        }

        [Test]
        public void Shopping_DuringNegotiation_RejectsStaleCandidateBeforeCharging()
        {
            TestGame game = WithResident();
            game.Mall.Quests.Skip();
            BakeryArea shop = game.Bakery;
            Candidate candidate = shop.Candidates.Single();
            Negotiation offer = shop.Negotiate(candidate, shop.Counter);
            game.Mall.Tick(game.Mall.Village.Config.VisitSeconds);
            Assert.That(game.Mall.Village.Residents.Single().IsShopping, Is.True);
            Assert.That(shop.Candidates, Is.Empty);

            double coins = game.State.Coins;
            offer.Stop();
            Assert.That(shop.TryHire(candidate, shop.Counter, offer.Wage), Is.False);
            Assert.That(game.State.Coins, Is.EqualTo(coins));
        }

        [Test]
        public void MissingFirstWage_RejectsHire_MissingPayday_ReturnsResident()
        {
            TestGame game = WithResident();
            BakeryArea shop = game.Bakery;
            Candidate candidate = shop.Candidates.Single();
            int wage = shop.WageFor(candidate, shop.Counter);
            game.State.TrySpendCoins(game.State.Coins);
            Assert.That(shop.TryHire(candidate, shop.Counter, wage), Is.False);
            Assert.That(shop.Candidates.Single().ResidentId, Is.EqualTo(candidate.ResidentId));

            game.State.AddCoins(wage);
            Assert.That(shop.TryHire(candidate, shop.Counter, wage), Is.True);
            FireReason? reason = null;
            game.Bus.Subscribe<Events.ClerkFired>(e => reason = e.Reason);
            game.Mall.Payroll.Tick(game.Mall.Payroll.UntilPayday);
            Assert.That(reason, Is.EqualTo(FireReason.Unpaid));
            Assert.That(shop.Clerks, Is.Empty);
            Assert.That(shop.Candidates.Single().ResidentId, Is.EqualTo(candidate.ResidentId));
            Assert.That(game.State.Coins, Is.Zero);
        }

        [Test]
        public void ImprovementAndRequest_KeepEarnedSkill_AddHouseBonusOnlyOnceAfterLoadAndRehire()
        {
            TestGame game = WithResident();
            BakeryArea shop = game.Bakery;
            OvenInteractable oven = shop.Ovens[0];
            Resident resident = game.Mall.Village.Residents.Single();
            Candidate candidate = shop.Candidates.Single();
            int wage = shop.WageFor(candidate, oven);
            Assert.That(shop.TryHire(candidate, oven, wage), Is.True);
            Clerk clerk = shop.ClerkOf(oven);
            Assert.That(game.Mall.Village.TryImprove(0), Is.True);
            Assert.That(clerk.Skill, Is.EqualTo(Math.Min(100, candidate.Skill + resident.Bonus)));
            Assert.That(shop.SkillFor(candidate), Is.EqualTo(clerk.Skill));
            Assert.That(clerk.Wage, Is.EqualTo(wage));

            for (int i = 0; i < shop.ClerkConfig.RequestAfterPaydays; i++)
            {
                game.Mall.Payroll.Tick(game.Mall.Payroll.UntilPayday);
            }

            Assert.That(game.Mall.Requests.Of(clerk), Is.Not.Null);
            Assert.That(shop.TryChoose(ActionTable.k_Upgrade, oven, null), Is.True);
            game.Mall.Requests.Tick(0d);
            int earned = Math.Min(100, candidate.Skill + shop.ClerkConfig.RequestSkill);
            int effective = Math.Min(100, earned + resident.Bonus);
            Assert.That(resident.Skill, Is.EqualTo(earned));
            Assert.That(clerk.BaseSkill, Is.EqualTo(earned));
            Assert.That(clerk.Skill, Is.EqualTo(effective));

            TestGame loaded = new TestGame();
            GameSave.Apply(GameSave.Capture(game.State, game.Mall), loaded.State, loaded.Mall, loaded.Tables);
            Clerk restored = loaded.Bakery.Clerks.Single();
            Assert.That(restored.ResidentId, Is.EqualTo(resident.Id));
            Assert.That(restored.Skill, Is.EqualTo(effective));
            Assert.That(loaded.Mall.Farm.Candidates, Is.Empty);
            loaded.Bakery.Fire(restored, FireReason.Fired);
            Candidate again = loaded.Bakery.Candidates.Single();
            Assert.That(again.Skill, Is.EqualTo(earned));
            CounterInteractable counter = loaded.Bakery.Counter;
            Assert.That(loaded.Bakery.TryHire(again, counter, loaded.Bakery.WageFor(again, counter)), Is.True);
            Assert.That(loaded.Bakery.ClerkOf(counter).Skill, Is.EqualTo(effective));
        }
    }
}
