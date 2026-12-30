using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using GameKit.Tables;
using ZooTycoon.Core;
using ZooTycoon.Data;

namespace ZooTycoon.Tests
{
    // 데이터-테이블-규칙 7장
    public sealed class TableValidatorTests
    {
        [TestCase("VillageTable", 12)]
        [TestCase("VisitorTable", 16)]
        [TestCase("StringTable", 92)]
        [TestCase("ClerkTable", 6)]
        [TestCase("ClerkConfigTable", 11)]
        [TestCase("BubbleTable", 5)]
        [TestCase("DialogueTable", 7)]
        [TestCase("BreadTable", 4)]
        [TestCase("ActionTable", 32)]
        [TestCase("InteractableTable", 32)]
        [TestCase("DecorationTable", 4)]
        [TestCase("SoundTable", 19)]
        [TestCase("BgmTable", 2)]
        [TestCase("ConfigTable", 7)]
        [TestCase("BakeryConfigTable", 10)]
        [TestCase("PlazaConfigTable", 13)]
        [TestCase("PlazaDecorTable", 2)]
        [TestCase("ItemTable", 11)]
        [TestCase("CropTable", 4)]
        [TestCase("FarmConfigTable", 8)]
        [TestCase("FarmFloorTable", 2)]
        [TestCase("StarConfigTable", 2)]
        [TestCase("StarMilestoneTable", 1)]
        [TestCase("BlessingTable", 1)]
        [TestCase("RelicTable", 2)]
        [TestCase("FishingConfigTable", 13)]
        [TestCase("FishTable", 4)]
        [TestCase("FishingIslandTable", 2)]
        [TestCase("DishTable", 2)]
        [TestCase("RestaurantConfigTable", 2)]
        [TestCase("QuestTable", 9)]
        [TestCase("LetterTable", 6)]
        [TestCase("TraitTable", 1)]
        [TestCase("MissionTable", 1)]
        [TestCase("MissionChestTable", 1)]
        public void Envelope_MatchesFileNameAndVersion(string table, int version)
        {
            TableFile<object> file = TestTables.LoadFile(table);

            Assert.That(file.Table, Is.EqualTo(table));
            Assert.That(file.Version, Is.EqualTo(version));
        }

        [Test]
        public void Validate_VillageRejectsInvalidRows()
        {
            TableSet tables = TestTables.Load();
            VillageTable config = tables.Get<VillageTable>(VillageTable.k_Main);
            config.Neighbors[0].Favorite = "missing";
            config.Lots[0].Cost = 1d;
            config.WholesaleRate = 1d;
            IReadOnlyList<string> errors = TableValidator.Validate(tables);
            foreach (string field in new[] { "neighbors", "lots", "economy" })
            {
                Assert.That(errors.Any(e => e.Contains("VillageTable " + field)), Is.True, field);
            }
        }

        [Test]
        public void MillWork_RequiresRoutesSitesDistinctAnswersAndDialogue()
        {
            foreach (System.Action<List<MillWorkData>> change in new System.Action<List<MillWorkData>>[]
            {
                jobs => jobs.RemoveAll(j => j.Group == "shift"),
                jobs => jobs.RemoveAll(j => j.Id == "grind"),
                jobs => jobs.First(j => j.Id == "irrigate").Site = "oven",
                jobs => jobs.First(j => j.Id == "specialty").Slide = true,
                jobs => jobs.Reverse(jobs.FindIndex(j => j.Id == "share_pack"), 2),
                jobs => jobs[1].Id = jobs[0].Id,
                jobs => jobs[0].Site = "9z",
                jobs => jobs[0].Actor = -1,
                jobs => jobs[0].Actor = 7,
                jobs => jobs[0].Icon = null,
                jobs => jobs[0].Puzzle = true,
                jobs => jobs.First(j => j.Id == "seat").Other = null,
                jobs => jobs.First(j => j.Id == "picture").Recall = "later"
            })
            {
                TableSet tables = TestTables.Load();
                change(tables.Get<VillageTable>(VillageTable.k_Main).MillOrder.Work);
                Assert.That(TableValidator.Validate(tables).Any(e => e.Contains("millOrder.work")), Is.True);
            }
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "mill_say_seat_b")), Is.Not.Empty);
            TableSet invalidTrader = TestTables.Load();
            invalidTrader.Get<VillageTable>(VillageTable.k_Main).MillOrder.Traders[0] = "missing";
            Assert.That(TableValidator.Validate(invalidTrader).Any(e => e.Contains("millOrder")), Is.True);
        }

        [Test]
        public void MillOrder_RequiresDistinctVisitorsEvenPortionsAndStoryLetter()
        {
            TableSet tables = TestTables.Load();
            MillOrderData order = tables.Get<VillageTable>(VillageTable.k_Main).MillOrder;
            order.Guests[0] = order.Guests[1];
            Assert.That(TableValidator.Validate(tables).Any(e => e.Contains("millOrder")), Is.True);
            tables = TestTables.Load();
            tables.Get<VillageTable>(VillageTable.k_Main).MillOrder.RollLoad++;
            tables.Get<LetterTable>(LetterTable.k_MillOrder).When = "start:q27";
            IReadOnlyList<string> errors = TableValidator.Validate(tables);
            Assert.That(errors.Any(e => e.Contains("millOrder")), Is.True);
            Assert.That(errors.Any(e => e.Contains("mill_order")), Is.True);
        }

        [Test]
        public void Validate_WithShippedTables_ReportsNoError()
        {
            IReadOnlyList<string> errors = TableValidator.Validate(TestTables.Load());

            Assert.That(errors, Is.Empty);
        }

        // 문자열 enum 칸(mode·target·carryAt·face)에 모르는 값이 있으면 읽을 때 실패한다
        [Test]
        public void Load_WhenEnumValueUnknown_Throws()
        {
            TableSet tables = TestTables.Load("ActionTable", rows => rows[0]["mode"] = "sometimes");

            Assert.Throws<JsonSerializationException>(() => tables.GetAll<ActionTable>());
        }

        [Test]
        public void Load_WhenIdDuplicated_Throws()
        {
            TableSet tables = TestTables.Load("BreadTable", rows => rows.Add(rows[0].DeepClone()));

            Assert.Throws<System.InvalidOperationException>(() => tables.GetAll<BreadTable>());
        }

        [Test]
        public void Validate_WhenLookSecondsNotPositive_ReportsError()
        {
            TableSet tables = TestTables.Load();
            tables.Get<BakeryConfigTable>(BakeryConfigTable.k_Bakery).LookSeconds = 0d;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 설계 24 · 37: 똥 확률은 0~1(ConfigTable)
        [TestCase(1.5)]
        [TestCase(-0.1)]
        public void Validate_WhenPoopChanceOutOfRange_ReportsError(double chance)
        {
            TableSet tables = TestTables.Load();
            tables.Get<ConfigTable>(ConfigTable.k_PoopChance).Value = chance;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 곳마다 다른 점원: area는 clerk 행에만 · 곳 종류 id만, area 없는 기본 clerk 행이 하나는 있어야 한다
        [TestCase("market")]
        [TestCase("farm")]
        public void Validate_WhenClerkLookAreaWrongOrNoDefault_ReportsError(string area)
        {
            TableSet tables = TestTables.Load();
            tables.GetAll<VisitorTable>().First(v => v.Role == VisitorRole.Clerk).Area = area;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 설계 52 강가 낚시: 입질 시간은 min ≤ max · 줄 힘 · 긴장 오름 > 0. 설계 61: 던지는 거리 > 0 · 찌 비율 ≤ 1 · 상자 무게 > 0 · 그림자 간격 > 0 · 손님 초 min ≤ max
        [Test]
        public void Validate_WhenWellConfigBroken_ReportsError()
        {
            System.Action<FishingConfigTable>[] breaks =
            {
                c => c.CastReach = 0d,
                c => c.BobberIn = 2d,
                c => c.BiteWaitMax = c.BiteWaitMin - 1d,
                c => c.Rod.Line = 0d,
                c => c.Rod.Steps = null,
                c => c.Rod.Steps[0].Reel = c.Rod.Reel,
                c => c.Rod.Steps[0].Cost = -1d,
                c => c.Rod.Steps[1].BiteWaitScale = 1d,
                c => c.Rod.Steps[0].Icon = null,
                c => c.TensionRise = 0d,
                c => c.CrateWeight = 0d,
                c => c.ShardItem = "no_such_item",
                c => c.ShardCost = 0,
                c => c.AnglerSeconds = 0d,
                c => c.AnglerFish = "gold_koi",
                c => c.AnglerX = 0d,
                c => c.ShadowEvery = 0d,
                c => c.LakeMargin = 1d,
                c => c.SeatBack = 10d,
                c => c.CustomerSecondsMax = c.CustomerSecondsMin - 1d,
            };

            foreach (System.Action<FishingConfigTable> broken in breaks)
            {
                TableSet tables = TestTables.Load();
                broken(tables.Get<FishingConfigTable>(FishingConfigTable.k_Main));
                Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
            }
        }

        // 설계 61 섬 표: index 0부터 이어짐 · 물고기 · 명물은 FishTable에 · 0이 아닌 섬은 다리가 있고 앞 섬 뭍과 겹침 · 좌대는 뭍 안 · 섬 이름 글이 StringTable에
        [Test]
        public void Validate_WhenIslandBroken_ReportsError()
        {
            System.Action<TableSet>[] breaks =
            {
                t => t.GetAll<FishingIslandTable>().First(s => s.Index == 0).Index = 5,
                t => t.GetAll<FishingIslandTable>().First(s => s.Index == 1).Fish[0].Id = "no_such_fish",
                t => t.GetAll<FishingIslandTable>().First(s => s.Index == 1).Bridge = null,
                t => t.GetAll<FishingIslandTable>().First(s => s.Index == 1).Bridge.X0 = 20d,
                t => t.GetAll<FishingIslandTable>().First(s => s.Index == 1).Boss = "no_such_fish",
                t => t.GetAll<FishingIslandTable>().First(s => s.Index == 1).Seats[0].Dx = 50d,
                t => t.Get<FishTable>("gold_koi").SwimItem = "no_such_fish",
                t => t.Get<FishingIslandTable>("spring_island").Spot = null,
                t => t.Get<FishingIslandTable>("spring_island").Spot.Reach = 0d,
                t => t.Get<FishingIslandTable>("lantern_island").Boss = "no_such_fish",
                t => t.Get<FishingIslandTable>("lantern_island").Spot.Every = 1d,
                t => t.Get<FishingIslandTable>("lantern_island").Spot.MoveSeconds = 0d,
            };

            foreach (System.Action<TableSet> broken in breaks)
            {
                TableSet tables = TestTables.Load();
                broken(tables);
                Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
            }

            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "island_rock_island")), Is.Not.Empty, "섬 이름 글");
        }

        // 설계 54: 퀘스트 · 오늘의 일 · 상자 표
        [Test]
        public void Validate_WhenGoalTablesBroken_ReportsError()
        {
            System.Action<TableSet>[] breaks =
            {
                t => t.Get<QuestTable>("q01").Kind = "no_such_kind",
                t => t.Get<QuestTable>("q02").Chapter = 0,
                t => t.Get<QuestTable>("q01").Area = "no_such_area",
                t => t.Get<QuestTable>("q09").Area = BakeryArea.k_Id,
                t => t.Get<QuestTable>("q01").Text = "no_such_text",
                t => t.Get<QuestTable>("q32").Param = "no_such_pocket",
                t => t.Get<MissionTable>("m_sell").Kind = GoalCounter.k_Star,
                t => t.Get<MissionTable>("m_sell").Needs = "sell:",
                t => t.Get<MissionChestTable>("c2_1").Points = 10,
                t => t.Get<MissionChestTable>("c1_3").Chest = 2,
                t => t.Get<ConfigTable>(ConfigTable.k_MissionResetHour).Value = 24d,
            };

            foreach (System.Action<TableSet> broken in breaks)
            {
                TableSet tables = TestTables.Load();
                broken(tables);
                Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
            }
        }

        [TestCase("start:q28", "no_such_step")]
        [TestCase("start:q28", "q28")]
        [TestCase("start:q28", "q01")]
        [TestCase("done:q28", "q33")]
        [TestCase("area:plaza", "q33")]
        [TestCase("clerk", "q33")]
        public void Validate_InvalidLetterEarlyStep_ReportsError(string when, string earlyStep)
        {
            TableSet tables = TestTables.Load();
            LetterTable letter = tables.Get<LetterTable>("l02");
            letter.When = when;
            letter.EarlyStep = earlyStep;

            Assert.That(TableValidator.Validate(tables).Any(error => error.Contains("l02") && error.Contains("earlyStep")), Is.True);
        }

        [Test]
        public void Validate_LetterEarlyStepBeforeStartInQuestOrder_ReportsNoError()
        {
            TableSet tables = TestTables.Load();
            tables.Get<LetterTable>("l02").EarlyStep = "q32";

            Assert.That(TableValidator.Validate(tables), Is.Empty, "q32는 표에서 q28보다 앞서며 바로 전 걸음일 필요는 없다");
        }

        [Test]
        public void Validate_WhenFishItemMissing_ReportsError()
        {
            TableSet tables = TestTables.Load();
            tables.GetAll<FishTable>()[0].Item = "no_such_item";

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 설계 64: 주머니는 굴길 옆 열 · 줄 1 ~ rows−1 · 서로 다른 칸, 문은 서로 다른 곳 · bakery 있음, 석상 하나, after는 가게 id, 문 위 칸에 주머니 없음
        [TestCase(0, 2, "door", "fishing2", null)]
        [TestCase(1, 0, "door", "fishing2", null)]
        [TestCase(1, 1, "door", "fishing2", null)]
        [TestCase(-2, 3, "door", "bakery", null)]
        [TestCase(-2, 5, "statue", null, null)]
        [TestCase(-2, 5, "door", "fishing2", "nowhere")]
        [TestCase(-2, 3, "merchant", null, "restaurant")]
        public void Validate_WhenPlazaPocketBad_ReportsError(int col, int row, string use, string to, string after)
        {
            TableSet tables = TestTables.Load();
            PlazaConfigTable plaza = tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main);
            plaza.Pockets = plaza.Pockets.Append(new PlazaPocketData { Col = col, Row = row, Use = use, To = to, After = after }).ToArray();

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 설계 65 냇물 · 둑
        [Test]
        public void Validate_WhenPlazaStreamBad_ReportsError()
        {
            TableSet noHits = TestTables.Load();
            noHits.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).DamHits = 0;
            Assert.That(TableValidator.Validate(noHits), Is.Not.Empty);

            TableSet noWidth = TestTables.Load();
            noWidth.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).StreamWidth = 0d;
            Assert.That(TableValidator.Validate(noWidth), Is.Not.Empty);

            TableSet tooShort = TestTables.Load();
            tooShort.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).StreamVillage = true;
            tooShort.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).ShoreRows = 1;
            Assert.That(TableValidator.Validate(tooShort), Is.Not.Empty);
        }

        [Test]
        public void Validate_WhenPlazaDecorAfterUnknown_ReportsError()
        {
            TableSet tables = TestTables.Load();
            tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).DecorAfter = "nowhere";

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        [Test]
        public void Validate_WhenStartCoinsNegative_ReportsError()
        {
            TableSet tables = TestTables.Load();
            tables.Get<ConfigTable>(ConfigTable.k_StartCoins).Value = -1d;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        [TestCase("ConfigTable", ConfigTable.k_WalkSpeed)]
        [TestCase("BakeryConfigTable", BakeryConfigTable.k_Bakery)]
        [TestCase("PlazaConfigTable", PlazaConfigTable.k_Main)]
        [TestCase("FarmConfigTable", FarmConfigTable.k_Main)]
        public void Validate_WhenConfigRowMissing_ReportsError(string table, string id)
        {
            Assert.That(TableValidator.Validate(TestTables.LoadWithout(table, id)), Is.Not.Empty);
        }

        [Test]
        public void Validate_WhenVisitorScaleZero_ReportsError()
        {
            TableSet tables = TestTables.Load();
            tables.GetAll<VisitorTable>()[0].Scale = 0d;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 리뷰 R2: 드는 빵 수는 ConfigTable, 정수
        [Test]
        public void Validate_WhenCarryCapacityFraction_ReportsError()
        {
            TableSet tables = TestTables.Load();
            tables.Get<ConfigTable>(ConfigTable.k_CarryCapacity).Value = 2.5d;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 설계 13 v0.6: upgrade 행동이 있는 사물은 업그레이드 데이터가 있어야 한다
        [Test]
        public void Validate_WhenUpgradeActionWithoutData_ReportsError()
        {
            TableSet tables = TestTables.Load();
            tables.Get<InteractableTable>("oven").Upgrade = null;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        [Test]
        public void Validate_WhenUpgradeLookLevelExceedsMax_ReportsError()
        {
            TableSet tables = TestTables.Load();
            UpgradeInfo upgrade = tables.Get<InteractableTable>("oven").Upgrade;
            upgrade.LookLevel = upgrade.MaxLevel + 1;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 설계 18: 살 수 있는 사물은 바닥 사각형과 자리가 있어야 한다
        [Test]
        public void Validate_WhenPlacedKindHasNoSpots_ReportsError()
        {
            TableSet tables = TestTables.Load();
            tables.Get<InteractableTable>("shelf").Spots.Clear();

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        [Test]
        public void Validate_WhenVisitorsEmpty_ReportsError()
        {
            Assert.That(TableValidator.Validate(TestTables.Load("VisitorTable", rows => rows.Clear())), Is.Not.Empty);
        }

        [Test]
        public void Validate_WhenStringTextEmpty_ReportsError()
        {
            TableSet tables = TestTables.Load();
            tables.GetAll<StringTable>()[0].Ko = string.Empty;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 설계 09 v0.4: 행동 표 — manual인데 아이콘 없음, 시트 여는 행동을 auto
        [TestCase("take_out", ActionMode.Manual, null)]
        [TestCase("open", ActionMode.Auto, "Sprites/Actions/open")]
        [TestCase("exit", ActionMode.Manual, null)]
        [TestCase("bake", ActionMode.Manual, "Sprites/Actions/open")]
        [TestCase("take_out", ActionMode.Sheet, null)]
        public void Validate_WhenActionRowInvalid_ReportsError(string id, ActionMode mode, string icon)
        {
            TableSet tables = TestTables.Load();
            ActionTable row = tables.Get<ActionTable>(id);
            row.Mode = mode;
            row.Icon = icon;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 설계 10: 효과음 표 — 음량 범위 밖, 피치 상한 1 미만
        [TestCase("pay", 1.5, 1.3)]
        [TestCase("pay", 0.6, 0.9)]
        public void Validate_WhenSoundRowInvalid_ReportsError(string id, double volume, double pitchMax)
        {
            TableSet tables = TestTables.Load();
            SoundTable row = tables.Get<SoundTable>(id);
            row.Volume = volume;
            row.PitchMax = pitchMax;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 설계 23: 배경음악 표 — 음량 범위 밖
        [TestCase(1.5)]
        [TestCase(-0.1)]
        public void Validate_WhenBgmVolumeOutOfRange_ReportsError(double volume)
        {
            TableSet tables = TestTables.Load();
            tables.Get<BgmTable>(BgmTable.k_Bakery).Volume = volume;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 코드가 Id로 부르는 행이 빠짐
        [TestCase("SoundTable", "pay")]
        [TestCase("BgmTable", "bakery")]
        [TestCase("ActionTable", "serve")]
        [TestCase("InteractableTable", "dig")]
        [TestCase("InteractableTable", "poop")]
        [TestCase("BubbleTable", "yuck")]
        [TestCase("InteractableTable", "plot")]
        [TestCase("ActionTable", "harvest")]
        [TestCase("ActionTable", "till")]
        [TestCase("SoundTable", "plant")]
        [TestCase("StringTable", "edit_both")]
        [TestCase("StringTable", "clerk_rest_first")]
        public void Validate_WhenRequiredRowMissing_ReportsError(string table, string id)
        {
            Assert.That(TableValidator.Validate(TestTables.LoadWithout(table, id)), Is.Not.Empty);
        }

        // 설계 25 · 27: 레시피가 없는 재료를 가리킴, 작물 그림 단계 1, 작물 없음, 시작 줄이 층보다 많음, 갈기 값 0
        [Test]
        public void Validate_WhenFarmDataInvalid_ReportsError()
        {
            TableSet unknownItem = TestTables.Load();
            unknownItem.GetAll<BreadTable>()[0].Ingredients[0].Item = "milk";
            TableSet oneStage = TestTables.Load();
            oneStage.GetAll<CropTable>()[0].Stages = 1;
            // 설계 35: 해금 값이 음수, 다 익음 표시 없음
            TableSet negativeUnlock = TestTables.Load();
            negativeUnlock.GetAll<CropTable>()[1].UnlockCost = -1d;
            TableSet noReadyMark = TestTables.Load();
            noReadyMark.GetAll<CropTable>()[0].ReadyMark = null;
            TableSet tallStart = TestTables.Load();
            FarmFloorTable farm = tallStart.Get<FarmFloorTable>(FarmArea.k_Id);
            farm.StartRows = farm.FloorRows + 1;
            TableSet freeTill = TestTables.Load();
            freeTill.Get<FarmFloorTable>(FarmArea.k_Id).TillCost = 0d;
            TableSet wideInset = TestTables.Load();
            wideInset.Get<FarmConfigTable>(FarmConfigTable.k_Main).FieldInset = 1d;
            // 설계 28: 거름 재료가 표에 없음, 덤 확률 1 초과, 거름 배율 0, 획득처 글 없음
            TableSet noManure = TestTables.Load();
            noManure.Get<FarmConfigTable>(FarmConfigTable.k_Main).ManureItem = "milk";
            TableSet sureBonus = TestTables.Load();
            sureBonus.Get<FarmConfigTable>(FarmConfigTable.k_Main).BonusChance = 1.5d;
            TableSet frozenManure = TestTables.Load();
            frozenManure.Get<FarmConfigTable>(FarmConfigTable.k_Main).ManureGrowScale = 0d;
            TableSet noSourceText = TestTables.Load();
            noSourceText.GetAll<ItemTable>()[0].Source = "inventory_nowhere";

            Assert.That(TableValidator.Validate(noManure), Is.Not.Empty);
            Assert.That(TableValidator.Validate(sureBonus), Is.Not.Empty);
            Assert.That(TableValidator.Validate(frozenManure), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noSourceText), Is.Not.Empty);
            Assert.That(TableValidator.Validate(wideInset), Is.Not.Empty);
            Assert.That(TableValidator.Validate(unknownItem), Is.Not.Empty);
            Assert.That(TableValidator.Validate(oneStage), Is.Not.Empty);
            Assert.That(TableValidator.Validate(negativeUnlock), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noReadyMark), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.Load("CropTable", rows => rows.Clear())), Is.Not.Empty);
            Assert.That(TableValidator.Validate(tallStart), Is.Not.Empty);
            Assert.That(TableValidator.Validate(freeTill), Is.Not.Empty);
        }

        // 설계 39: 첫 층이 농장이 아님 · 첫 층에 여는 값 · 아래층이 공짜 · 점원 탭 글 없음 · 흙 바뀌는 층 간격 0
        [Test]
        public void Validate_WhenFarmFloorDataInvalid_ReportsError()
        {
            TableSet paidFirst = TestTables.Load();
            paidFirst.Get<FarmFloorTable>(FarmArea.k_Id).OpenCost = 10d;
            TableSet freeLower = TestTables.Load();
            freeLower.GetAll<FarmFloorTable>()[1].OpenCost = 0d;
            TableSet noEvery = TestTables.Load();
            noEvery.Get<FarmConfigTable>(FarmConfigTable.k_Main).EarthEvery = 0;
            TableSet noTab = TestTables.Load();
            noTab.GetAll<FarmFloorTable>()[1].Id = "farm9";

            Assert.That(TableValidator.Validate(TestTables.LoadWithout("FarmFloorTable", FarmArea.k_Id)), Is.Not.Empty);
            Assert.That(TableValidator.Validate(paidFirst), Is.Not.Empty);
            Assert.That(TableValidator.Validate(freeLower), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noEvery), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noTab), Is.Not.Empty);
        }

        // 설계 40: 가게 별 설정이 없음 · 몰림 1 미만 · 평가단장이 judge 행이 아님 · star 0 마일스톤 없음 · 마일스톤 글이 없는 키
        [Test]
        public void Validate_WhenStarDataInvalid_ReportsError()
        {
            TableSet slowRush = TestTables.Load();
            slowRush.Get<StarConfigTable>(BakeryArea.k_Id).Rush = 0.5d;
            TableSet customerJudge = TestTables.Load();
            customerJudge.Get<StarConfigTable>(BakeryArea.k_Id).JudgeLook = "v01";
            TableSet badText = TestTables.Load();
            badText.Get<StarMilestoneTable>("bakery_3").Text = "no_such_key";

            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StarConfigTable", BakeryArea.k_Id)), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StarConfigTable", RestaurantArea.k_Id)), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("ClerkTable", CuttingBoardInteractable.k_Id)), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "rod_coin")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "clerk_guide_slot")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "s_trade_line")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "s_call")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "s_kitchen")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "s_orchard_branch")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "s_orchard_drag")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "s_fruit_taste")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "s_gift_give")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "s_cafe_keep")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "v_give")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StringTable", "neighbor_cloud_wish")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(slowRush), Is.Not.Empty);
            Assert.That(TableValidator.Validate(customerJudge), Is.Not.Empty);
            Assert.That(TableValidator.Validate(TestTables.LoadWithout("StarMilestoneTable", "bakery_0")), Is.Not.Empty);
            Assert.That(TableValidator.Validate(badText), Is.Not.Empty);
        }

        [Test]
        public void Validate_BrokenKitchenOrLayout_ReportsError()
        {
            foreach (System.Action<TableSet> change in new System.Action<TableSet>[]
            {
                t => t.Get<StarConfigTable>(RestaurantArea.k_Id).Menus.Clear(),
                t => t.Get<StarConfigTable>(RestaurantArea.k_Id).Menus[0].Dishes["missing"] = 1,
                t => t.Get<StarConfigTable>(RestaurantArea.k_Id).Menus[0].Serve = 0,
                t => t.Get<StarConfigTable>(BakeryArea.k_Id).Menus = new List<MenuGoalData>(),
                t => t.Get<RestaurantConfigTable>(RestaurantArea.k_Id).CutSpeed = 0d,
                t => t.Get<RestaurantConfigTable>(RestaurantArea.k_Id).CutSpeedMax = 0d,
                t => t.Get<RestaurantConfigTable>(RestaurantArea.k_Id).TripSeconds = -1d,
                t => t.Get<VillageTable>(VillageTable.k_Main).MillOrder.Work.Find(w => w.Id == "intake_float").Gate.Large = 4,
                t => t.Get<VillageTable>(VillageTable.k_Main).MillOrder.Work.Find(w => w.Id == "dough").BranFolds = "up",
                t => t.Get<VillageTable>(VillageTable.k_Main).MillOrder.Work.Find(w => w.Id == "fold").Folds = "LRL\n",
                t => t.Get<VillageTable>(VillageTable.k_Main).MillOrder.LunchSize = 3,
                t => t.Get<VillageTable>(VillageTable.k_Main).MillOrder.GrainBeds = "WWRW",
                t => t.Get<VillageTable>(VillageTable.k_Main).MillOrder.GrainBeds = "XXRR",
                t => t.Get<VillageTable>(VillageTable.k_Main).MillOrder.LoafFinish = "RLR",
                t => t.Get<VillageTable>(VillageTable.k_Main).MillOrder.RollFinish = "RLX",
                t => t.Get<VillageTable>(VillageTable.k_Main).MillOrder.Tickets[0].Pay = 0,
                t => t.Get<VillageTable>(VillageTable.k_Main).MillOrder.Tickets[1].Trader = 7,
                t => t.Get<VillageTable>(VillageTable.k_Main).LineSeconds = 0,
                t => t.Get<VillageTable>(VillageTable.k_Main).FirstFruitPrice = 0,
                t => t.Get<VillageTable>(VillageTable.k_Main).FirstFruitPrice = double.PositiveInfinity,
                t => t.Get<VillageTable>(VillageTable.k_Main).KnockGap = double.NaN,
                t => t.Get<VillageTable>(VillageTable.k_Main).ReplyDelay = double.PositiveInfinity,
                t => t.Get<VillageTable>(VillageTable.k_Main).PointsPerTip = 0,
                t => t.Get<VillageTable>(VillageTable.k_Main).RouteThresholds.Reverse(),
                t => t.Get<VillageTable>(VillageTable.k_Main).TipStep = -1d,
                t => t.Get<ClerkConfigTable>(ClerkConfigTable.k_Main).OfflineIdleChanceMax = 1.2d,
                t => t.Get<ClerkConfigTable>(ClerkConfigTable.k_Main).OfflineIdleGraceSeconds = -1d,
                t => t.Get<ClerkConfigTable>(ClerkConfigTable.k_Main).OfflineIdleRampSeconds = 0d,
                t => t.Get<ClerkConfigTable>(ClerkConfigTable.k_Main).OfflineCareSeconds = 0d,
                t => t.Get<ClerkConfigTable>(ClerkConfigTable.k_Main).OfflineCounterGraceSeconds = -1d,
                t => t.Get<ClerkConfigTable>(ClerkConfigTable.k_Main).OfflineCounterGraceSeconds = double.PositiveInfinity,
                t => t.Get<VillageTable>(VillageTable.k_Main).Neighbors[0].WishSprite = "",
                t => t.Get<VillageTable>(VillageTable.k_Main).Furniture[0].Cost = double.NaN,
                t => t.Get<VillageTable>(VillageTable.k_Main).Furniture[0].Cost = 0d,
                t => t.Get<VillageTable>(VillageTable.k_Main).Furniture[0].Sprite = "",
                t => t.Get<VillageTable>(VillageTable.k_Main).Furniture[0].Id = FurnitureInteractable.k_Store,
                t => t.Get<VillageTable>(VillageTable.k_Main).Furniture.RemoveAt(0),
                t => t.Get<VillageTable>(VillageTable.k_Main).Neighbors[0].FavoriteFurniture = "bad_id",
                t => t.Get<VillageTable>(VillageTable.k_Main).Neighbors[0].FavoriteFurniture = t.Get<VillageTable>(VillageTable.k_Main).Neighbors[1].FavoriteFurniture,
                t => t.Get<VillageTable>(VillageTable.k_Main).Neighbors[0].WishCost = 0d,
                t => t.Get<VillageTable>(VillageTable.k_Main).Neighbors[0].WishCost = double.NaN,
                t => t.Get<VillageTable>(VillageTable.k_Main).Neighbors[0].WishCost = double.PositiveInfinity,
                t => t.Get<VillageTable>(VillageTable.k_Main).Neighbors[0].WishSprite = t.Get<VillageTable>(VillageTable.k_Main).Neighbors[1].WishSprite,
                t => t.Get<FarmConfigTable>(FarmConfigTable.k_Main).OfflineBonusChance = -0.1d,
            })
            {
                TableSet tables = TestTables.Load();
                change(tables);
                Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
            }
        }

        // 설계 30: 코드가 거는 축복이 표에 없음, 시간이 0, 효과 글이 없음, 쉬는 시간이 0
        [Test]
        public void Validate_WhenBlessingDataInvalid_ReportsError()
        {
            TableSet noTime = TestTables.Load();
            noTime.Get<BlessingTable>(BlessingTable.k_Bake).Seconds = 0d;
            TableSet noText = TestTables.Load();
            noText.Get<BlessingTable>(BlessingTable.k_Bake).Format = "no_such_key";
            TableSet noRest = TestTables.Load();
            noRest.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).BlessingCooldown = 0d;

            Assert.That(TableValidator.Validate(TestTables.LoadWithout("BlessingTable", BlessingTable.k_Grow)), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noTime), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noText), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noRest), Is.Not.Empty);
        }

        // 설계 31: 코드에 없는 효과, 별마다 세지지 않는 값, 없는 뽑기 재료, 칸 0, 행상이 간격보다 오래 머묾 · 손님 외형 · 좌판 뒤 자리 없음
        [Test]
        public void Validate_WhenRelicDataInvalid_ReportsError()
        {
            TableSet noEffect = TestTables.Load();
            noEffect.Get<RelicTable>("bellows").Effect = "fly";
            TableSet flat = TestTables.Load();
            flat.Get<RelicTable>("bellows").Values = new[] { 0.2d, 0.2d, 0.6d };
            TableSet clockUp = TestTables.Load();
            clockUp.Get<RelicTable>("clock").Values = new[] { 10d, 20d, 30d };
            TableSet noItem = TestTables.Load();
            noItem.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).RelicItem = "no_such_item";
            TableSet noSlots = TestTables.Load();
            noSlots.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).RelicSlots = 0;
            TableSet longStay = TestTables.Load();
            longStay.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).MerchantStay = 900d;
            TableSet customerMerchant = TestTables.Load();
            customerMerchant.Get<PlazaConfigTable>(PlazaConfigTable.k_Main).MerchantLook = "v01";

            Assert.That(TableValidator.Validate(TestTables.Load()), Is.Empty);
            Assert.That(TableValidator.Validate(noEffect), Is.Not.Empty);
            Assert.That(TableValidator.Validate(flat), Is.Not.Empty);
            Assert.That(TableValidator.Validate(clockUp), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noItem), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noSlots), Is.Not.Empty);
            Assert.That(TableValidator.Validate(longStay), Is.Not.Empty);
            Assert.That(TableValidator.Validate(customerMerchant), Is.Not.Empty);
        }

        // 설계 11: 장식 그림 경로 없음, 광장에 없는 장식
        [Test]
        public void Validate_WhenDecorationSpriteEmpty_ReportsError()
        {
            TableSet tables = TestTables.Load();
            tables.GetAll<DecorationTable>()[1].Sprite = string.Empty;

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        [Test]
        public void Validate_WhenPlacedDecorUnknown_ReportsError()
        {
            TableSet tables = TestTables.Load("PlazaDecorTable", rows => rows.Add(JObject.Parse("{\"id\": 1, \"decoration\": \"statue\", \"x\": 0, \"y\": -3}")));

            Assert.That(TableValidator.Validate(tables), Is.Not.Empty);
        }

        // 설계 09 v0.4: 사물 표 — 없는 행동 참조, range 0
        [Test]
        public void Validate_WhenInteractableInvalid_ReportsError()
        {
            TableSet unknownAction = TestTables.Load();
            unknownAction.GetAll<InteractableTable>()[0].Actions.Add("juggle");
            TableSet zeroRange = TestTables.Load();
            zeroRange.GetAll<InteractableTable>()[1].Range = 0d;

            Assert.That(TableValidator.Validate(unknownAction), Is.Not.Empty);
            Assert.That(TableValidator.Validate(zeroRange), Is.Not.Empty);
        }

        [Test]
        public void Validate_FishBookShortNameCannotBeBlank()
        {
            TableSet tables = TestTables.Load();
            tables.Get<ItemTable>("fish_gold_koi").ShortName = " ";
            Assert.That(TableValidator.Validate(tables), Has.Some.Contains("shortName"));
        }

        [Test]
        public void Validate_ShiftLeadCallMustExpire()
        {
            TableSet tables = TestTables.Load();
            tables.Get<BubbleTable>(BubbleTable.k_LeadCall).Seconds = 0d;
            Assert.That(TableValidator.Validate(tables), Has.Some.Contains("lead_call"));
        }

        [Test]
        public void Validate_ShiftLeadRequiresCoworkersAndPositiveWorkTime()
        {
            TableSet tables = TestTables.Load();
            ClerkConfigTable config = tables.Get<ClerkConfigTable>(ClerkConfigTable.k_Main);
            int min = config.LeadMinResidents;
            config.LeadMinResidents = 1;
            Assert.That(TableValidator.Validate(tables), Has.Some.Contains("leadMinResidents"));
            config.LeadMinResidents = min;
            config.LeadSeconds = 0d;
            Assert.That(TableValidator.Validate(tables), Has.Some.Contains("leadSeconds"));
        }

        // 설계 59 ⓒ · 8.16 · 8.39: 부탁 숫자(월급 횟수 ≥ 1 · 기분 ≥ 1), 점원 편지 행 r_upgrade 필수, 걸음 편지는 sender 글 필수(clerk 편지는 빼고)
        [Test]
        public void Validate_WhenClerkRequestDataInvalid_ReportsError()
        {
            TableSet zeroPaydays = TestTables.Load();
            zeroPaydays.Get<ClerkConfigTable>(ClerkConfigTable.k_Main).RequestAfterPaydays = 0;
            TableSet cheerSulk = TestTables.Load();
            cheerSulk.Get<ClerkConfigTable>(ClerkConfigTable.k_Main).RequestSulk = 0.5d;
            TableSet noRequestLetter = TestTables.Load();
            noRequestLetter.Get<LetterTable>(ClerkRequests.k_Upgrade).When = "start:q27";
            TableSet noSender = TestTables.Load();
            noSender.Get<LetterTable>("l01").From = "clerk";

            Assert.That(TableValidator.Validate(TestTables.Load()), Is.Empty);
            Assert.That(TableValidator.Validate(zeroPaydays), Is.Not.Empty);
            Assert.That(TableValidator.Validate(cheerSulk), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noRequestLetter), Is.Not.Empty);
            Assert.That(TableValidator.Validate(noSender), Is.Not.Empty);
        }
    }
}
