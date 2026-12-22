using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using GameKit.Events;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.Tests
{
    // 설계 31 · 34 · 36 · 68: 광장 행상, 유물 조각과 반짝돌로 뽑기, 유물의 별과 장착 효과.
    public sealed class RelicsTests
    {
        private const double k_Dt = 0.02;

        private TableSet m_tables;
        private EventBus m_bus;
        private ZooState m_state;
        private Wombat m_wombat;
        private BakeryArea m_shop;
        private PlazaArea m_plaza;
        private FarmArea m_farm;
        private Mall m_mall;

        private Relics Relics => m_state.Relics;
        private PlazaConfigTable Config => m_tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main);
        private FishingConfigTable Fishing => m_tables.Get<FishingConfigTable>(FishingConfigTable.k_Main);
        private int Gems => m_state.Count(Config.RelicItem);
        private int Shards => m_state.Count(Fishing.ShardItem);

        [SetUp]
        public void Create()
        {
            Build(null);
        }

        // plaza: 광장 숫자를 곳을 만들기 전에 고친다(행상 시간표 등)
        private void Build(System.Action<PlazaConfigTable> plaza)
        {
            m_tables = TestTables.Load();
            // TestTables는 모든 재료를 넉넉히 주므로 조각만 비워 반짝돌 뽑기도 검증한다.
            m_tables.Get<ItemTable>(Fishing.ShardItem).Start = 0;
            m_tables.Get<BakeryConfigTable>(BakeryConfigTable.k_Bakery).MaxCustomers = 0;
            plaza?.Invoke(m_tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main));
            m_bus = new EventBus();
            m_state = ZooState.CreateNew(m_tables, m_bus);
            m_wombat = new Wombat(m_tables, m_state);
            m_shop = new BakeryArea(m_state, m_tables, new SequenceRandom(new double[2000]), m_wombat, m_bus);
            m_plaza = new PlazaArea(m_tables, m_shop, new SequenceRandom(Enumerable.Repeat(0.5, 4000).ToArray()), m_wombat, m_bus);
            m_plaza.DigAll();
            m_farm = new FarmArea(m_tables, new SequenceRandom(Enumerable.Repeat(0.99, 200).ToArray()), m_wombat, m_bus);
            m_mall = new Mall(m_shop, m_plaza, m_farm, m_bus);
        }

        // 그 유물을 뽑는다(비중이 모두 같다고 보고 후보 순서의 가운데 난수)
        internal static void Grant(ZooState state, string id)
        {
            Relics relics = state.Relics;
            List<RelicTable> pool = relics.All.Where(r => relics.Stars(r) < r.Values.Length).ToList();
            RelicTable relic = pool.Single(r => r.Id == id);
            int stars = relics.Stars(relic);
            Assert.That(relics.TryDraw(new SequenceRandom((pool.IndexOf(relic) + 0.5d) / pool.Count)), Is.True);
            Assert.That(relics.Stars(relic), Is.EqualTo(stars + 1));
        }

        private RelicTable Relic(string id)
        {
            return m_tables.Get<RelicTable>(id);
        }

        // 설계 36: 반짝돌을 내면 유물 하나가 바로 들어온다(★1 · 빈 칸에 끼움), 사건은 그 유물을 싣는다
        [Test]
        public void Draw_SpendsGems_AndGivesOneRelic()
        {
            int gems = Gems;
            List<Events.RelicsChanged> drawn = new List<Events.RelicsChanged>();
            m_bus.Subscribe<Events.RelicsChanged>(e => drawn.Add(e));

            Assert.That(Relics.TryDraw(new SequenceRandom(0.1d)), Is.True);

            Assert.That(Gems, Is.EqualTo(gems - Config.RelicCost));
            Assert.That(Relics.All.Count(r => Relics.Stars(r) > 0), Is.EqualTo(1));
            Assert.That(drawn.Single().Change, Is.EqualTo(RelicChange.Drawn));
            RelicTable relic = drawn.Single().Relic;
            Assert.That(Relics.Stars(relic), Is.EqualTo(1));
            Assert.That(Relics.Slots[0], Is.EqualTo(relic));
        }

        [Test]
        public void Draw_FailsWithoutGems()
        {
            m_state.TrySpendItem(Config.RelicItem, Gems - (Config.RelicCost - 1));
            m_state.AddItem(Fishing.ShardItem, Fishing.ShardCost - 1);
            int gems = Gems;

            Assert.That(Relics.TryDraw(new SequenceRandom(0.1d)), Is.False);
            Assert.That(Gems, Is.EqualTo(gems));
            Assert.That(Shards, Is.EqualTo(Fishing.ShardCost - 1));
            Assert.That(Relics.All.All(r => Relics.Stars(r) == 0), Is.True);
        }

        [Test]
        public void Draw_PaysWithShardsFirst_ThenGemsAndKeepsRemainingShards()
        {
            int gems = Gems;
            m_state.AddItem(Fishing.ShardItem, 2 * Fishing.ShardCost - 1);
            Assert.That(Relics.UsesShards, Is.True);
            Assert.That(Relics.Item, Is.EqualTo(Fishing.ShardItem));
            Assert.That(Relics.Cost, Is.EqualTo(Fishing.ShardCost));

            Assert.That(Relics.TryDraw(new SequenceRandom(0.1d)), Is.True);
            Assert.That(Shards, Is.EqualTo(Fishing.ShardCost - 1));
            Assert.That(Gems, Is.EqualTo(gems));
            Assert.That(Relics.UsesShards, Is.False);
            Assert.That(Relics.Item, Is.EqualTo(Config.RelicItem));
            Assert.That(Relics.Cost, Is.EqualTo(Config.RelicCost));

            Assert.That(Relics.TryDraw(new SequenceRandom(0.1d)), Is.True);
            Assert.That(Shards, Is.EqualTo(Fishing.ShardCost - 1));
            Assert.That(Gems, Is.EqualTo(gems - Config.RelicCost));
        }

        [Test]
        public void Shards_SaveInInventory_AndBuyOneDrawWithoutGems()
        {
            double coins = m_state.Coins;
            m_state.TrySpendItem(Config.RelicItem, Gems);
            for (int i = 0; i < Fishing.ShardCost; i++)
            {
                Assert.That(Relics.TryAddShard(), Is.True);
                Assert.That(Shards, Is.EqualTo(i + 1));
            }

            Assert.That(m_state.Coins, Is.EqualTo(coins));
            SaveData save = GameSave.Capture(m_state, m_mall);
            Build(null);
            GameSave.Apply(save, m_state, m_mall, m_tables);
            Assert.That(Shards, Is.EqualTo(Fishing.ShardCost));
            Assert.That(Gems, Is.Zero);

            int draws = 0;
            m_bus.Subscribe<Events.RelicsChanged>(_ => draws++);
            Assert.That(Relics.TryDraw(new SequenceRandom(0.1d)), Is.True);
            Assert.That(Relics.TryDraw(new SequenceRandom(0.1d)), Is.False);
            Assert.That(Shards, Is.Zero);
            Assert.That(Gems, Is.Zero);
            Assert.That(draws, Is.EqualTo(1));
            Assert.That(Relics.All.Sum(r => Relics.Stars(r)), Is.EqualTo(1));
        }

        // 새 유물은 ★1로 빈 칸에 들고, 또 뽑히면 ★2(칸은 그대로 하나)
        [Test]
        public void Draw_GivesStar_AndEquipsIntoFreeSlot_ThenRaisesStar()
        {
            RelicTable bellows = Relic("bellows");

            Grant(m_state, "bellows");
            Assert.That(Relics.Stars(bellows), Is.EqualTo(1));
            Assert.That(Relics.Slots[0], Is.EqualTo(bellows));

            Grant(m_state, "bellows");
            Assert.That(Relics.Stars(bellows), Is.EqualTo(2));
            Assert.That(Relics.Slots.Count(r => r == bellows), Is.EqualTo(1));
            Assert.That(Relics.Value(BlessingTable.k_Bake), Is.EqualTo(bellows.Values[1]));
        }

        // ★3이 된 유물은 뽑히지 않고(남은 둘 중에서만), 다 모으면 뽑기가 없다
        [Test]
        public void MaxedRelics_AreNotDrawn_UntilComplete()
        {
            foreach (RelicTable relic in Relics.All.Skip(2))
            {
                for (int star = 0; star < relic.Values.Length; star++)
                {
                    Grant(m_state, relic.Id);
                }
            }

            Assert.That(Relics.TryDraw(new SequenceRandom(0.99d)), Is.True);
            Assert.That(Relics.All.Take(2).Sum(r => Relics.Stars(r)), Is.EqualTo(1));

            foreach (RelicTable relic in Relics.All.Take(2))
            {
                while (Relics.Stars(relic) < relic.Values.Length)
                {
                    Grant(m_state, relic.Id);
                }
            }

            Assert.That(Relics.Complete, Is.True);
            int gems = Gems;
            m_state.AddItem(Fishing.ShardItem, Fishing.ShardCost);
            Assert.That(Relics.TryAddShard(), Is.False);
            Assert.That(Relics.TryDraw(new SequenceRandom(0.1d)), Is.False);
            Assert.That(Shards, Is.EqualTo(Fishing.ShardCost));
            Assert.That(Gems, Is.EqualTo(gems));
        }

        // 칸이 차면 새로 고른 유물은 모음에만 들고, 하나를 빼면 끼울 수 있다. 끼운 것만 값이 난다
        [Test]
        public void FullSlots_KeepNewRelicInCollection_UntilOneIsRemoved()
        {
            Grant(m_state, "bellows");
            Grant(m_state, "bell");
            Grant(m_state, "chime");
            RelicTable can = Relic("watering_can");

            Grant(m_state, can.Id);
            Assert.That(Relics.IsEquipped(can), Is.False);
            Assert.That(Relics.Value(BlessingTable.k_Grow), Is.EqualTo(0d));
            Assert.That(Relics.TryEquip(can), Is.False);

            Relics.Unequip(Relic("bell"));
            Assert.That(Relics.Value(BlessingTable.k_Checkout), Is.EqualTo(0d));
            Assert.That(Relics.TryEquip(can), Is.True);
            Assert.That(Relics.Value(BlessingTable.k_Grow), Is.EqualTo(can.Values[0]));
            Assert.That(Relics.TryEquip(Relic("abacus")), Is.False);
        }

        // 축복과 유물이 같은 효과면 곱한다
        [Test]
        public void Scale_MultipliesBlessingAndRelic()
        {
            Grant(m_state, "bellows");
            BlessingTable bake = m_tables.Get<BlessingTable>(BlessingTable.k_Bake);
            List<BlessingTable> blessings = m_tables.GetAll<BlessingTable>().ToList();
            double roll = (blessings.IndexOf(bake) + 0.5d) / blessings.Count;
            Assert.That(m_state.Blessing.TryPray(new SequenceRandom(roll)), Is.True);

            Assert.That(m_state.Scale(BlessingTable.k_Bake), Is.EqualTo((1d + bake.Value) * (1d + Relic("bellows").Values[0])).Within(1e-9));
            Assert.That(m_state.Scale(BlessingTable.k_Grow), Is.EqualTo(1d));
        }

        // 낡은 주판: 끼운 동안 N번째 계산마다 true, 빼면 세지 않는다
        [Test]
        public void Abacus_DoublesEveryNthSale()
        {
            Assert.That(Relics.CountSale(), Is.False);
            Grant(m_state, "abacus");
            int every = (int)Relic("abacus").Values[0];

            for (int round = 0; round < 2; round++)
            {
                for (int i = 1; i < every; i++)
                {
                    Assert.That(Relics.CountSale(), Is.False);
                }

                Assert.That(Relics.CountSale(), Is.True);
            }
        }

        // 거름 국자: 치운 똥 하나마다 코인(거름도 그대로)
        [Test]
        public void Scoop_CleaningPoopGivesCoins()
        {
            Grant(m_state, "scoop");
            Vector2 at = new Vector2(2f, -3f);
            m_wombat.Mover.Place(at);
            m_shop.TryDropPoop(at + new Vector2(0.3f, 0f));
            m_shop.TryDropPoop(at + new Vector2(-0.4f, 0f));
            m_mall.Tick(k_Dt);
            double coins = m_state.Coins;
            List<double> popped = new List<double>();
            m_bus.Subscribe<Events.PoopCleaned>(e => popped.Add(e.Coins));

            Assert.That(m_shop.TargetAction.Id, Is.EqualTo(ActionTable.k_Clean));
            Assert.That(m_shop.TryInteract(), Is.True);

            Assert.That(m_state.Coins, Is.EqualTo(coins + 2 * Relic("scoop").Values[0]));
            Assert.That(popped, Is.EqualTo(new[] { Relic("scoop").Values[0], Relic("scoop").Values[0] }));
        }

        // 이삭 바구니: 거둘 때 그 확률로 작물 +1(덤 난수 다음 난수)
        [Test]
        public void Basket_HarvestSometimesGivesOneMore()
        {
            PlotInteractable plot = m_farm.Plots.First(p => p.IsTilled);
            string wheat = m_farm.UnlockedCrops[0].Item;
            plot.Plant(m_farm.UnlockedCrops[0], false);
            int before = m_state.Count(wheat);
            plot.Harvest(m_state, new SequenceRandom(0.99d));
            Assert.That(m_state.Count(wheat), Is.EqualTo(before + m_farm.UnlockedCrops[0].Yield));

            Grant(m_state, "basket");
            double chance = Relic("basket").Values[0];
            plot.Plant(m_farm.UnlockedCrops[0], false);
            before = m_state.Count(wheat);
            plot.Harvest(m_state, new SequenceRandom(0.99d, chance * 0.5d));
            Assert.That(m_state.Count(wheat), Is.EqualTo(before + m_farm.UnlockedCrops[0].Yield + 1));

            plot.Plant(m_farm.UnlockedCrops[0], false);
            before = m_state.Count(wheat);
            plot.Harvest(m_state, new SequenceRandom(0.99d, (chance + 1d) * 0.5d));
            Assert.That(m_state.Count(wheat), Is.EqualTo(before + m_farm.UnlockedCrops[0].Yield));
        }

        // 풍경: 손님 간격이 ÷ (1 + 값)
        [Test]
        public void Chime_CustomersArriveSooner()
        {
            Grant(m_state, "chime");
            int arrived = 0;
            m_bus.Subscribe<Events.PlazaVisitorArrived>(_ => arrived++);
            double boosted = Config.ArrivalSeconds / (1d + Relic("chime").Values[0]);

            for (double t = 0d; t < k_Dt + (boosted + Config.ArrivalSeconds) * 0.5d; t += k_Dt)
            {
                m_mall.Tick(k_Dt);
            }

            Assert.That(arrived, Is.EqualTo(2));
        }

        private bool RunUntil(System.Func<bool> done, double maxSeconds)
        {
            for (double t = 0d; t < maxSeconds; t += k_Dt)
            {
                if (done())
                {
                    return true;
                }

                m_mall.Tick(k_Dt);
            }

            return done();
        }

        // 행상이 없으면 말 걸 대상이 없다(좌판 자리는 그냥 바닥)
        [Test]
        public void Merchant_WhileAway_CannotBeTalkedTo()
        {
            Vector2 stall = m_plaza.Layout.MerchantStall;
            m_bus.Publish(new Events.Passed(m_shop, PlazaArea.k_Id));
            m_wombat.Mover.Place(stall + new Vector2(0f, -0.5f));
            m_mall.Tick(k_Dt);

            Assert.That(m_plaza.Merchant.Phase, Is.EqualTo(MerchantPhase.Away));
            Assert.That(m_plaza.Layout.Nav.IsWalkable(stall), Is.True);
            Assert.That(m_plaza.Target, Is.Not.EqualTo(m_plaza.MerchantThing));
        }

        // 설계 34: 행상은 처음 시간이 되면 계단에서 내려와 좌판 자리에 서고, 머무는 동안 말을 걸면 인사 한 줄(merchant_hello) 뒤 뽑기 팝업,
        // 시간이 다 되면 계단으로 나간다. 뽑은 후보는 떠나도 남고, 다음은 오는 때부터 merchantEvery 뒤에 온다
        [Test]
        public void Merchant_ComesTalksAndLeaves_OnSchedule()
        {
            Build(c =>
            {
                c.MaxVisitors = 0;
                c.MerchantFirst = 1d;
                c.MerchantStay = 5d;
                c.MerchantEvery = 60d;
            });
            MerchantInteractable merchant = m_plaza.MerchantThing;
            Vector2 stall = m_plaza.Layout.MerchantStall;
            List<MerchantPhase> phases = new List<MerchantPhase>();
            m_bus.Subscribe<Events.MerchantChanged>(e => phases.Add(e.Merchant.Phase));
            List<string> said = new List<string>();
            m_bus.Subscribe<Events.MerchantTalked>(e => said.Add(e.TextId));
            m_bus.Publish(new Events.Passed(m_shop, PlazaArea.k_Id));
            m_wombat.Mover.Place(stall + new Vector2(0f, -0.7f));

            Assert.That(RunUntil(() => m_plaza.Merchant.IsOpen, 40d), Is.True);
            m_mall.Tick(k_Dt);
            Assert.That(phases, Is.EqualTo(new[] { MerchantPhase.Coming, MerchantPhase.Open }));
            Assert.That(Vector2.Distance(m_plaza.Merchant.Figure.Position, stall), Is.LessThan(0.3f));
            Assert.That(m_plaza.Target, Is.EqualTo(merchant));
            Assert.That(m_plaza.TargetAction.Id, Is.EqualTo(ActionTable.k_Talk));
            Assert.That(m_plaza.TryInteract(), Is.True);
            Assert.That(said.Count, Is.EqualTo(1));
            Assert.That(m_tables.Get<DialogueTable>(DialogueTable.k_MerchantHello).Lines[0].Texts, Does.Contain(said[0]));
            Assert.That(m_plaza.Merchant.Figure.Facing, Is.EqualTo(Facing.Down));
            m_wombat.Mover.Place(m_plaza.Merchant.Figure.Position);
            m_mall.Tick(k_Dt);
            Assert.That(m_plaza.TryInteract(), Is.True);
            Assert.That(m_plaza.Merchant.Figure.Facing, Is.EqualTo(Facing.Down), "행상과 겹친 채 말을 걸어도 방향을 유지한다");
            m_wombat.Mover.Place(stall + new Vector2(0f, -0.7f));
            Assert.That(merchant.TryDraw(), Is.True);

            Assert.That(RunUntil(() => m_plaza.Merchant.Phase == MerchantPhase.Away, 40d), Is.True);
            Assert.That(phases, Is.EqualTo(new[] { MerchantPhase.Coming, MerchantPhase.Open, MerchantPhase.Leaving, MerchantPhase.Away }));
            Assert.That(m_plaza.Visitors, Is.Empty);
            Assert.That(m_plaza.TargetAction, Is.Null);
            Assert.That(Relics.All.Sum(r => Relics.Stars(r)), Is.EqualTo(1));
            Assert.That(m_plaza.Merchant.UntilNext, Is.GreaterThan(0d).And.LessThan(60d));

            Assert.That(RunUntil(() => m_plaza.Merchant.Phase == MerchantPhase.Coming, 60d), Is.True);
        }
    }
}
