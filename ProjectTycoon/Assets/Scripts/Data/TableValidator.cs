using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.Data
{
    // 데이터-테이블-규칙 7장: 테이블마다 칸 값 규칙. 봉투(table·version)는 EditMode 테스트가, Id 빈 값·중복과 table 이름은 TableSet이 읽을 때 검사한다.
    public static class TableValidator
    {
        private static readonly Regex k_IdPattern = new Regex("^[a-z][a-z0-9_]*$");
        private static readonly Regex k_VisitorIdPattern = new Regex("^v[0-9]{2}$");
        private static readonly Regex k_BreadIdPattern = new Regex("^b[0-9]{2}$");
        // 코드에 클래스가 있는 사물(행동은 ActionFactory.Ids)
        private static readonly string[] k_InteractableIds =
        {
            ShelfInteractable.k_Id, OvenInteractable.k_Id, CounterInteractable.k_Id,
            DigInteractable.k_Id, PassageInteractable.k_Exit, PassageInteractable.k_Door, ClerkInteractable.k_Id, PoopInteractable.k_Id,
            PlotInteractable.k_Id, StatueInteractable.k_Id, MerchantInteractable.k_Id, BarnInteractable.k_Id, StairInteractable.k_Id,
            WaterInteractable.k_Id, AnglerInteractable.k_Id,
            TankInteractable.k_Id, CuttingBoardInteractable.k_Id, DiningTableInteractable.k_Id, ShopGateInteractable.k_Id, DamInteractable.k_Id,
            ShoreInteractable.k_Home, ShoreInteractable.k_Jetty, HomeInteractable.k_Id,
        };
        // 설계 22: 코드가 부르는 말풍선·대화
        private static readonly string[] k_BubbleIds =
        {
            BubbleTable.k_Wait, BubbleTable.k_Note, BubbleTable.k_Question, BubbleTable.k_Alert, BubbleTable.k_Heart, BubbleTable.k_Angry, BubbleTable.k_Chat,
            BubbleTable.k_Yuck, BubbleTable.k_Wow, BubbleTable.k_LeadCall,
        };
        // 시트를 열거나 곳을 옮기는 행동은 버튼으로만
        private static readonly string[] k_ManualOnlyActionIds = { ActionTable.k_Open, ActionTable.k_OpenDig, ActionTable.k_OpenPlant, ActionTable.k_CheckMissions, ActionTable.k_VisitFishing };
        private static readonly string[] k_ConfigIds =
        {
            ConfigTable.k_StartCoins, ConfigTable.k_CellWidth, ConfigTable.k_CellHeight, ConfigTable.k_EntranceHeight,
            ConfigTable.k_WalkSpeed, ConfigTable.k_WombatSpeed, ConfigTable.k_HopSeconds, ConfigTable.k_CarryCapacity, ConfigTable.k_WombatDigSeconds, ConfigTable.k_PlaceCell,
            ConfigTable.k_PoopEvery, ConfigTable.k_PoopChance, ConfigTable.k_PoopMax, ConfigTable.k_PoopGap, ConfigTable.k_PoopAvoidRadius,
            ConfigTable.k_AutosaveSeconds, ConfigTable.k_OfflineMaxSeconds, ConfigTable.k_OfflineMinSeconds, ConfigTable.k_OfflineTripSeconds,
            ConfigTable.k_MissionsPerDay, ConfigTable.k_MissionResetHour, ConfigTable.k_MissionSameAreaMax,
        };
        private static readonly string[] k_Menus = { QuestTable.k_MenuEdit, QuestTable.k_MenuClerk, QuestTable.k_MenuStorage, QuestTable.k_MenuRelic, QuestTable.k_MenuMission, QuestTable.k_MenuMail };

        public static IReadOnlyList<string> Validate(TableSet tables)
        {
            List<string> errors = new List<string>();

            ValidateVisitors(tables, errors);
            ValidateVillage(tables, errors);
            ValidateClerks(tables, errors);
            ValidateClerkConfig(tables, errors);
            ValidateBubbles(tables, errors);
            ValidateDialogues(tables, errors);
            ValidateItems(tables, errors);
            ValidateBreads(tables, errors);
            ValidateCrops(tables, errors);
            ValidateActions(tables, errors);
            ValidateInteractables(tables, errors);
            ValidateSounds(tables, errors);
            ValidateBgms(tables, errors);
            ValidateDecorations(tables, errors);
            ValidateStrings(tables, errors);
            ValidateConfig(tables, errors);
            ValidateBakeryConfig(tables, errors);
            ValidatePlazaConfig(tables, errors);
            ValidateBlessings(tables, errors);
            ValidateRelics(tables, errors);
            ValidateFarmConfig(tables, errors);
            ValidateStars(tables, errors);
            ValidateFishing(tables, errors);
            ValidateRestaurant(tables, errors);
            ValidateGoals(tables, errors);
            ValidateLetters(tables, errors);
            ValidateTraits(tables, errors);

            return errors;
        }

        private static bool ValidGate(MillGateData gate)
        {
            if (gate == null || gate.Small < 2 || gate.Large <= gate.Small || gate.Large > 7 ||
                gate.Target < 1 || gate.Target >= gate.Large) return false;
            int a = gate.Large;
            int b = gate.Small;
            while (b != 0) (a, b) = (b, a % b);
            return gate.Target % a == 0;
        }

        private static bool ValidStations(MillWorkData w)
        {
            bool gate = w.Id == "intake_float" || w.Id == "wheel_mark" || w.Id == "lift_split";
            bool dough = w.Id == "dough";
            bool fold = dough || w.Id == "fold" || w.Id == "patch";
            bool service = w.Id == "service";
            if (w.Id == "irrigate" || w.Id == "grind" || w.Id == "specialty")
                return !w.Slide && w.Other == null && w.Gate == null && w.Folds == null && w.BranFolds == null &&
                    (w.Id == "irrigate" ? w.Group == "intake" && w.Site == "1b" :
                    w.Id == "grind" ? w.Group == "recipe" && w.Site == "4b" : w.Group == "first" && w.Site == "bench");
            bool Pattern(string pattern) => pattern != null && Regex.IsMatch(pattern, @"\A[LR]{2,6}\z");
            if (gate != (w.Gate != null) || fold != (w.Folds != null) || dough != (w.BranFolds != null)) return false;
            if (!gate && !fold && !service) return true;
            if (w.Slide || w.Other != null || w.Site == null) return false;
            if (service) return w.Group == "market" && w.Site == "booth";
            if (dough) return w.Site == "bench" && Pattern(w.Folds) && Pattern(w.BranFolds) && w.Folds != w.BranFolds;
            return Regex.IsMatch(w.Site, "^[1-5][a-d]$") && (gate ? ValidGate(w.Gate) : Pattern(w.Folds));
        }

        private static void ValidateWork(List<MillWorkData> jobs, HashSet<string> labels, List<string> errors)
        {
            string[] groups = { "window", "shift", "map", "intake", "axle", "board", "turn", "recipe", "outing",
                "first", "wrap", "bridge", "second", "shelf", "dry", "sort", "slope", "market", "returns", "table" };
            if (jobs == null || jobs.Any(w => w == null) || !new HashSet<string>(jobs.Select(w => w.Group)).SetEquals(groups))
            {
                errors.Add("VillageTable millOrder.work 구간 누락");
                return;
            }
            var known = new HashSet<string>();
            var choices = new HashSet<string> { "bran" };
            foreach (MillWorkData w in jobs)
            {
                bool other = w.Other != null;
                bool recall = w.Recall != null;
                bool Text(string purpose, string extra = "") => labels.Contains("mill_" + purpose + "_" + w.Id + extra);
                bool Site(string name) => name != null && Regex.IsMatch(name,
                    "^(greeting|bench|counter|shelf|oven|hatch|stone|root|porch|water|axle|cart|path|bridge|east|pier|red|blue|quay|booth|serve|cloth|clay|apple|[0-5][a-d]|6[ab])$");
                if (!ValidStations(w) || string.IsNullOrEmpty(w.Id) || !known.Add(w.Id) || !Site(w.Site) || string.IsNullOrEmpty(w.Icon)
                    || w.Actor < 0 || w.Actor > 6 || w.Reply < 0 || w.Reply > 6
                    || !Text("do") || !Text("ask") || !Text("say")
                    || recall && (!choices.Contains(w.Recall) || !Text("ask", "_b") || !Text("say", "_b"))
                    || w.Puzzle && !other || other && (w.Slide || recall || !Site(w.Other) || w.Other == w.Site ||
                        string.IsNullOrEmpty(w.OtherIcon) || !Text("do", "_b") ||
                        !(w.Puzzle ? Text("miss") : Text("say", "_b"))))
                    errors.Add("VillageTable millOrder.work 현장 행동과 대화 확인 " + w.Id);
                if (other && !w.Puzzle) choices.Add(w.Id);
            }
            bool Follows(string id, string previous)
            {
                int index = jobs.FindIndex(w => w.Id == id);
                return index > 0 && jobs[index - 1].Id == previous && jobs[index - 1].Group == jobs[index].Group;
            }
            if (!Follows("irrigate", "flow") || !Follows("grind", "mesh") || !Follows("specialty", "share_pack"))
                errors.Add("VillageTable millOrder.work 밀밭과 맞춤 빵 순서 확인");
            if (!jobs.Where(w => w.Group == "outing").Select(w => w.Id)
                .SequenceEqual(new[] { "sketch_lunch", "tool_lunch", "cart_lunch", "picnic", "team", "greet_line" }))
                errors.Add("VillageTable millOrder.work 단체 주문 순서 확인");
            if (!new[] { "seat", "tools", "guide", "fix", "picnic", "team" }.All(choices.Contains)
                || !new[] { "flow", "wheel", "lift", "mesh", "bake", "intake_low", "intake_fill", "boots",
                    "drawing", "extend", "third", "towel", "launch", "dock", "stall", "shade", "bowl", "trade_apple", "service", "sail", "land",
                    "intake_float", "wheel_mark", "lift_split", "fold", "patch", "dough" }.All(known.Contains)
                || jobs.FindIndex(w => w.Id == "service") <= jobs.FindIndex(w => w.Id == "trade_apple")
                || jobs.FindIndex(w => w.Id == "sail") <= jobs.FindIndex(w => w.Id == "service"))
                errors.Add("VillageTable millOrder.work 기억과 복구 단계 누락");
        }

        private static void ValidateVillage(TableSet tables, List<string> errors)
        {
            CheckRequired<LetterTable>(tables, new[] { LetterTable.k_MillOrder }, errors);
            CheckRequired<VillageTable>(tables, new[] { VillageTable.k_Main }, errors);
            HashSet<string> looks = new HashSet<string>(tables.GetAll<VisitorTable>().Where(v => v.Role == VisitorRole.Clerk).Select(v => v.Id));
            HashSet<string> foods = Ids<BreadTable>(tables);
            foods.UnionWith(Ids<DishTable>(tables));
            HashSet<string> traits = Ids<TraitTable>(tables);
            HashSet<string> labels = Ids<StringTable>(tables);
            foreach (VillageTable row in tables.GetAll<VillageTable>())
            {
                MillOrderData order = row.MillOrder;
                ValidateWork(order?.Work, labels, errors);
                if (order?.Tickets?.Count != 6 || order.Tickets.Any(t => t == null || t.Trader < 4 || t.Trader > 6 ||
                    t.Bread != "b01" && t.Bread != "b02" || !foods.Contains(t.Bread) || t.Count < 1 || t.Count > 3 || t.Pay < 1)
                    || order.Tickets.Select(t => t.Trader).Distinct().Count() != 3)
                    errors.Add("VillageTable millOrder.tickets 상인, 품목, 수량, 품삯 확인");
                if (order?.GrainBeds?.Length != 4 || order.GrainBeds.Count(c => c == 'W') != 2 ||
                    order.GrainBeds.Count(c => c == 'R') != 2 || order.LoafFinish != "LRL" || order.RollFinish != "RLR")
                    errors.Add("VillageTable millOrder 밀 두 종류와 모양·굽기 확인");
                if (order == null || order.First <= 0 || order.Sales < order.First || order.Plots < 1
                    || order.Ovens < 1 || order.Shelves < 2 || order.LoafLoad < 1 || order.RollLoad < 2
                    || order.LunchSize <= 0 || order.LoafLoad % 3 != 0 || order.LoafLoad / 3 != order.LunchSize
                    || order.RollLoad % 2 != 0 || order.Visits != 3 || !(order.Bonus >= 0) || double.IsInfinity(order.Bonus)
                    || order.Traders?.Count != 3 || order.Traders.Distinct().Count() != 3
                    || order.Traders.Any(id => !tables.GetAll<VisitorTable>().Any(v => v.Id == id))
                    || order.Guests?.Count != 3 || order.Guests.Distinct().Count() != 3
                    || order.Guests.Any(id => !tables.GetAll<VisitorTable>().Any(v => v.Id == id && v.Role == VisitorRole.Customer)))
                    errors.Add("VillageTable millOrder 판매량·설비·빵 상자·단골과 보너스를 확인하세요.");
                if (row.DecorPoints <= 0 || row.RouteStep <= 0 || row.PointsPerTip <= 0 || row.TipStep <= 0d || row.TipStep > 1d
                    || row.RouteThresholds == null || row.RouteThresholds.Count == 0
                    || row.RouteThresholds.Any(n => n <= 0d || n > 1d)
                    || !row.RouteThresholds.SequenceEqual(row.RouteThresholds.Distinct().OrderBy(n => n)))
                {
                    errors.Add("VillageTable 배치 점수와 팁은 양수, 동선 기준은 0 초과 1 이하 오름차순이어야 한다.");
                }

                HashSet<string> ids = new HashSet<string>();
                int capacity = VillageArea.k_Lots * 2;
                if (row.Neighbors?.Count != capacity || row.Neighbors.Any(n => n == null || !labels.Contains(n.Id)
                    || !ids.Add(n.Id) || !looks.Contains(n.Look) || !foods.Contains(n.Favorite) || !traits.Contains(n.Trait)
                    || n.Skill < 1 || n.Skill > 100))
                {
                    errors.Add("VillageTable neighbors 주민 수와 이름·외형·메뉴·특기·일머리를 확인하세요.");
                }

                HashSet<string> furniture = new HashSet<string>();
                if (row.Furniture?.Count != RoomArea.k_Spots || row.Furniture.Any(f => f == null || string.IsNullOrWhiteSpace(f.Id)
                    || f.Id == FurnitureInteractable.k_Store || !furniture.Add(f.Id) || !labels.Contains("item_" + f.Id)
                    || string.IsNullOrWhiteSpace(f.Sprite) || !double.IsFinite(f.Cost) || f.Cost <= 0d)
                    || row.Neighbors == null || row.Neighbors.Any(n => n == null || !furniture.Contains(n.FavoriteFurniture) || !labels.Contains(n.Id + "_happy"))
                    || row.Neighbors.Select(n => n.FavoriteFurniture).Distinct().Count() != capacity)
                {
                    errors.Add("VillageTable furniture 가구 이름·그림·비용과 주민별 선호 가구·대사를 확인하세요.");
                }

                if (!(row.FirstFruitPrice > 0 && double.IsFinite(row.FirstFruitPrice)))
                    errors.Add("VillageTable firstFruitPrice는 양수여야 합니다.");
                if (!(row.StoryRange > 0 && row.StepBack > 0 && row.StepBack < row.StoryRange)
                    || !float.IsFinite(row.StoryRange) || row.GrainCount <= 0 || row.Knocks <= 0
                    || !(row.LineSeconds > 0 && row.ReplyDelay > 0 && row.KnockGap > 0)
                    || !double.IsFinite(row.LineSeconds + row.ReplyDelay + row.KnockGap))
                {
                    errors.Add("VillageTable story 쪽지 범위와 거리, 밀알과 두드리는 횟수, 대화 시간를 확인하세요.");
                }
                string[] storyLabels = { "_title", "_line", "_arrival", "_first", "_where1", "_second", "_where2", "_unlock", "_act1", "_act2", "_reply", "_habit", "_extra" };
                if (row.Neighbors == null || !new HashSet<string>(row.Neighbors.Where(r => r != null).Select(r => r.Id))
                    .SetEquals(NeighborStories.Ids) || row.Neighbors.Any(n => n == null || storyLabels.Any(s => !labels.Contains(n.Id + s))))
                {
                    errors.Add("VillageTable story 이웃 여섯 명의 이야기와 부탁 문구를 확인하세요.");
                }

                HashSet<string> gifts = new HashSet<string>();
                if (row.Neighbors != null && row.Neighbors.Any(n => n == null || string.IsNullOrWhiteSpace(n.WishSprite)
                    || !gifts.Add(n.WishSprite) || !double.IsFinite(n.WishCost)
                    || n.WishCost <= 0d || !labels.Contains(n.Id + "_gift") || !labels.Contains(n.Id + "_wish") || !labels.Contains(n.Id + "_thanks")))
                {
                    errors.Add("VillageTable wish 주민마다 서로 다른 소품 그림, 유한한 양수 비용, 선물 이름과 소원·감사 문구가 필요합니다.");
                }

                if (row.Lots?.Count != capacity || row.Lots.Any(l => l == null || l.Cost < 0 || l.Stars < 0
                    || !tables.GetAll<StarMilestoneTable>().Any(s => s.Shop == BakeryArea.k_Id && s.Star == l.Stars))
                    || row.Lots[0].Cost != 0d || row.Lots[0].Stars != 0 || row.Lots[0].Restaurant
                    || row.Improvements == null || row.Improvements.Count == 0 || row.Improvements.Any(c => c <= 0d)
                    || row.SkillStep <= 0 || row.TunnelCost <= 0d)
                {
                    errors.Add("VillageTable lots 첫 집은 조건 없이 무료이며 집터와 개선 비용, 입주 조건이 필요합니다.");
                }

                if (row.DecorLimit < 1 || row.DeliveryLimit < 1 || row.VisitSeconds <= 0d || row.BagSize < 1 || row.RestBonus < 0d || row.RestBonus > 1d
                    || row.ExtraVisitChance < 0d || row.ExtraVisitChance > 1d || row.Reserve < 1
                    || row.DeliverySeconds <= 0d || row.WholesaleRate <= 0d || row.WholesaleRate >= 1d
                    || row.QualityStep <= 0d || row.BatchStep < 1 || row.HarvestStep < 1)
                {
                    errors.Add("VillageTable economy 방문·휴식·생산 수치와 진열 보호량, 납품 간격·단가를 확인하세요.");
                }
            }
        }

        private static void ValidateVisitors(TableSet tables, List<string> errors)
        {
            if (tables.GetAll<VisitorTable>().Count == 0)
            {
                errors.Add("VisitorTable: 행이 하나도 없다.");
            }

            bool customer = false;
            bool clerk = false;
            string[] lookAreas = { BakeryArea.k_Id, FarmArea.k_Id, FishingArea.k_Id, RestaurantArea.k_Id };

            foreach (VisitorTable visitor in tables.GetAll<VisitorTable>())
            {
                customer |= visitor.Role == VisitorRole.Customer;
                // 곳 전용 점원 외형이 없는 곳이 쓰는 기본(area 없는 clerk 행)이 하나는 있어야 한다
                clerk |= visitor.Role == VisitorRole.Clerk && visitor.Area == null;

                if (visitor.Area != null && (visitor.Role != VisitorRole.Clerk || !lookAreas.Contains(visitor.Area)))
                {
                    errors.Add($"VisitorTable '{visitor.Id}': area는 clerk 행에만, 곳 종류 id({string.Join(" · ", lookAreas)}) 중 하나여야 한다.");
                }

                if (!k_VisitorIdPattern.IsMatch(visitor.Id))
                {
                    errors.Add($"VisitorTable '{visitor.Id}': 관광객 ID는 v + 두 자리 번호여야 한다.");
                }

                if (string.IsNullOrEmpty(visitor.Sprite))
                {
                    errors.Add($"VisitorTable '{visitor.Id}': sprite 경로가 비어 있다.");
                }

                if (visitor.Scale <= 0d || visitor.HandRatio <= 0d)
                {
                    errors.Add($"VisitorTable '{visitor.Id}': scale·handRatio는 0보다 커야 한다.");
                }
            }

            // 설계 21: 손님 외형과 (area 없는) 점원 외형이 하나씩은 있어야 한다
            if (tables.GetAll<VisitorTable>().Count > 0 && (!customer || !clerk))
            {
                errors.Add("VisitorTable: role customer 행과 area 없는 clerk 행이 하나씩은 있어야 한다.");
            }
        }

        // 설계 21 · 38: 점원 역할은 worker 자리가 있는 사물(오븐·계산대·농장 작업대)마다 하나, baseWage > 0
        private static void ValidateClerks(TableSet tables, List<string> errors)
        {
            Dictionary<string, InteractableTable> things = tables.GetAll<InteractableTable>().ToDictionary(t => t.Id);

            foreach (ClerkTable role in tables.GetAll<ClerkTable>())
            {
                CheckId("ClerkTable", role.Id, errors);

                if (string.IsNullOrEmpty(role.Name) || role.BaseWage <= 0d)
                {
                    errors.Add($"ClerkTable '{role.Id}': name이 있고 baseWage는 0보다 커야 한다.");
                }

                if (!things.TryGetValue(role.Id, out InteractableTable thing) || !HasWorkerSpot(thing))
                {
                    errors.Add($"ClerkTable '{role.Id}': InteractableTable에 같은 id의 사물이 없거나 그 사물에 worker 자리가 없다.");
                }
            }

            CheckRequired<ClerkTable>(tables, new[] { OvenInteractable.k_Id, CounterInteractable.k_Id, BarnInteractable.k_Id, AnglerInteractable.k_Id, CuttingBoardInteractable.k_Id }, errors);
        }

        private static bool HasWorkerSpot(InteractableTable thing)
        {
            return thing.Spots != null && thing.Spots.Any(spot => spot.Role == SpotRole.Worker);
        }

        private static void ValidateClerkConfig(TableSet tables, List<string> errors)
        {
            foreach (ClerkConfigTable config in tables.GetAll<ClerkConfigTable>())
            {
                if (config.WagePeriodSeconds <= 0d || config.CandidateCount < 1 || config.RefreshCost < 0d || config.SkillSkew <= 0d || config.WagePerSkill < 0d)
                {
                    errors.Add($"ClerkConfigTable '{config.Id}': wagePeriodSeconds·skillSkew는 0보다, candidateCount는 1 이상, refreshCost·wagePerSkill은 0 이상이어야 한다.");
                }

                if (config.IdleSecondsMin < 0d || config.IdleSecondsMax < config.IdleSecondsMin || config.MarkerSpeedMin <= 0d || config.MarkerSpeedMax < config.MarkerSpeedMin
                    || config.NegotiateSeconds <= 0d || config.ChangeMin < 0d || config.ChangeMax < config.ChangeMin)
                {
                    errors.Add($"ClerkConfigTable '{config.Id}': idleSeconds·markerSpeed·change는 Min 0 이상(markerSpeedMin은 0보다) Max ≥ Min, negotiateSeconds는 0보다 커야 한다.");
                }

                bool red = false;

                foreach (NegotiationZone zone in config.Zones ?? new List<NegotiationZone>())
                {
                    red |= zone.Color == ZoneColor.Red;

                    if (zone.HalfWidth <= 0d || zone.Keep < 0 || zone.Down < 0 || zone.Up < 0 || zone.Keep + zone.Down + zone.Up == 0)
                    {
                        errors.Add($"ClerkConfigTable '{config.Id}': zones의 halfWidth는 0보다, keep·down·up은 0 이상이고 합이 0보다 커야 한다.");
                    }
                }

                if (!red)
                {
                    errors.Add($"ClerkConfigTable '{config.Id}': zones에 red가 있어야 한다(못 맞췄을 때·시간 초과).");
                }

                if (config.Names == null || config.Names.Count < config.CandidateCount)
                {
                    errors.Add($"ClerkConfigTable '{config.Id}': names는 candidateCount 이상이어야 한다.");
                }

                // 설계 22
                if (config.TraitChance < 0d || config.TraitChance > 1d)
                {
                    errors.Add($"ClerkConfigTable '{config.Id}': traitChance는 0~1이어야 한다.");
                }

                // 설계 59 ⓒ
                if (config.LeadMinResidents < 2 || !(config.LeadSeconds > 0d) || double.IsInfinity(config.LeadSeconds))
                {
                    errors.Add($"ClerkConfigTable '{config.Id}': leadMinResidents는 2 이상, leadSeconds는 0보다 큰 유한한 값이어야 한다.");
                }

                if (config.RequestAfterPaydays < 1 || config.RequestSeconds <= 0d || config.RequestSkill < 0 || config.RequestSulk < 1d
                    || config.OfflineIdleChanceMax <= 0d || config.OfflineIdleChanceMax > 1d
                    || config.OfflineIdleGraceSeconds < 0d || config.OfflineIdleRampSeconds <= 0d
                    || !double.IsFinite(config.OfflineCareSeconds) || config.OfflineCareSeconds <= 0d
                    || !(config.OfflineCounterGraceSeconds >= 0d && config.OfflineCounterGraceSeconds <= config.OfflineIdleGraceSeconds))
                {
                    errors.Add($"ClerkConfigTable '{config.Id}': requestAfterPaydays ≥ 1, requestSeconds > 0, requestSkill ≥ 0, requestSulk ≥ 1, 0 < offlineIdleChanceMax ≤ 1, offlineIdleGraceSeconds ≥ 0, offlineIdleRampSeconds > 0, offlineCareSeconds > 0, 0 ≤ offlineCounterGraceSeconds ≤ offlineIdleGraceSeconds이어야 한다.");
                }

                if (config.StrollRadius <= 0d || config.StrollChance < 0d || config.OutingChance < 0d || config.ChatChance < 0d
                    || config.StrollChance + config.OutingChance + config.ChatChance > 1d || config.ChatOffset <= 0d || config.WakeSkips < 0 || config.QuestionHoldSeconds < 0d)
                {
                    errors.Add($"ClerkConfigTable '{config.Id}': strollRadius·chatOffset은 0보다, strollChance·outingChance·chatChance는 0 이상이고 합이 1 이하, wakeSkips·questionHoldSeconds는 0 이상이어야 한다.");
                }

                // 수다: 대화가 DialogueTable에 있고 상대(partner) 줄이 있어야 주고받는다
                if (config.ChatChance > 0d && (config.ChatDialogues == null || config.ChatDialogues.Count == 0))
                {
                    errors.Add($"ClerkConfigTable '{config.Id}': chatChance가 0보다 크면 chatDialogues가 있어야 한다.");
                }

                foreach (string id in config.ChatDialogues ?? new List<string>())
                {
                    DialogueTable dialogue = System.Linq.Enumerable.FirstOrDefault(tables.GetAll<DialogueTable>(), d => d.Id == id);

                    if (dialogue == null || dialogue.Lines == null || !dialogue.Lines.Exists(l => l.Speaker == DialogueSpeaker.Partner))
                    {
                        errors.Add($"ClerkConfigTable '{config.Id}': 수다 대화 '{id}'가 DialogueTable에 없거나 partner 줄이 없다.");
                    }
                }
            }

            CheckRequired<ClerkConfigTable>(tables, new[] { ClerkConfigTable.k_Main }, errors);
        }

        // 설계 22: 말풍선 칸 번호·프레임·시간, 코드가 부르는 id 전부
        private static void ValidateBubbles(TableSet tables, List<string> errors)
        {
            foreach (BubbleTable bubble in tables.GetAll<BubbleTable>())
            {
                if (bubble.Id == BubbleTable.k_LeadCall && !(bubble.Seconds > 0d))
                {
                    errors.Add("BubbleTable 'lead_call': seconds는 0보다 커야 한다.");
                }

                CheckId("BubbleTable", bubble.Id, errors);

                if (bubble.Frame < 0 || bubble.Frames < 1 || bubble.Seconds < 0d || bubble.Frames > 1 && bubble.FrameSeconds <= 0d)
                {
                    errors.Add($"BubbleTable '{bubble.Id}': frame·seconds는 0 이상, frames는 1 이상, 프레임이 여럿이면 frameSeconds는 0보다 커야 한다.");
                }
            }

            CheckRequired<BubbleTable>(tables, k_BubbleIds, errors);
        }

        // 설계 22: 대화 줄의 문구는 StringTable에, 이모지는 BubbleTable에 있어야 한다
        private static void ValidateDialogues(TableSet tables, List<string> errors)
        {
            HashSet<string> strings = Ids<StringTable>(tables);
            HashSet<string> bubbles = Ids<BubbleTable>(tables);

            foreach (DialogueTable dialogue in tables.GetAll<DialogueTable>())
            {
                CheckId("DialogueTable", dialogue.Id, errors);

                if (dialogue.LineSeconds <= 0d || dialogue.Lines == null || dialogue.Lines.Count == 0)
                {
                    errors.Add($"DialogueTable '{dialogue.Id}': lineSeconds는 0보다 크고 lines가 있어야 한다.");
                    continue;
                }

                foreach (DialogueLineData line in dialogue.Lines)
                {
                    if (line.Texts == null || line.Texts.Count == 0)
                    {
                        errors.Add($"DialogueTable '{dialogue.Id}': 줄의 texts가 비어 있다.");
                        continue;
                    }

                    foreach (string text in line.Texts)
                    {
                        if (!strings.Contains(text))
                        {
                            errors.Add($"DialogueTable '{dialogue.Id}': 문구 '{text}'가 StringTable에 없다.");
                        }
                    }

                    if (line.Bubble != null && !bubbles.Contains(line.Bubble))
                    {
                        errors.Add($"DialogueTable '{dialogue.Id}': 말풍선 '{line.Bubble}'이 BubbleTable에 없다.");
                    }
                }
            }

            CheckRequired<DialogueTable>(tables, new[] { DialogueTable.k_ClerkWake, DialogueTable.k_MerchantHello, DialogueTable.k_JudgePass, DialogueTable.k_JudgeFail }, errors);
        }

        // 설계 08 v0.5
        private static void ValidateBreads(TableSet tables, List<string> errors)
        {
            HashSet<string> itemIds = Ids<ItemTable>(tables);

            if (tables.GetAll<BreadTable>().Count == 0)
            {
                errors.Add("BreadTable: 행이 하나도 없다.");
            }

            foreach (BreadTable bread in tables.GetAll<BreadTable>())
            {
                if (!k_BreadIdPattern.IsMatch(bread.Id))
                {
                    errors.Add($"BreadTable '{bread.Id}': 빵 ID는 b + 두 자리 번호여야 한다.");
                }

                if (string.IsNullOrEmpty(bread.Sprite))
                {
                    errors.Add($"BreadTable '{bread.Id}': sprite 경로가 비어 있다.");
                }

                if (bread.BakeSeconds <= 0d || bread.BatchSize < 1 || bread.Price <= 0d || bread.Weight < 1 || bread.UnlockCost < 0d)
                {
                    errors.Add($"BreadTable '{bread.Id}': bakeSeconds·price는 0보다, batchSize·weight는 1 이상, unlockCost는 0 이상이어야 한다.");
                }

                // 설계 25: 레시피는 있는 재료를 1개 이상씩(재료 없는 빵은 빈 목록)
                if (bread.Ingredients == null)
                {
                    errors.Add($"BreadTable '{bread.Id}': ingredients가 없다.");
                    continue;
                }

                foreach (IngredientData ingredient in bread.Ingredients)
                {
                    if (!itemIds.Contains(ingredient.Item) || ingredient.Count < 1)
                    {
                        errors.Add($"BreadTable '{bread.Id}': 재료 '{ingredient.Item}'이 ItemTable에 없거나 count가 1보다 작다.");
                    }
                }
            }
        }

        // 설계 25 · 26: 재료는 이름·설명·아이콘이 있고 시작 개수는 0 이상
        private static void ValidateItems(TableSet tables, List<string> errors)
        {
            HashSet<string> strings = Ids<StringTable>(tables);

            foreach (ItemTable item in tables.GetAll<ItemTable>())
            {
                CheckId("ItemTable", item.Id, errors);

                if (string.IsNullOrEmpty(item.Name) || string.IsNullOrEmpty(item.Desc) || string.IsNullOrEmpty(item.Icon) || item.Start < 0)
                {
                    errors.Add($"ItemTable '{item.Id}': name·desc·icon이 있고 start는 0 이상이어야 한다.");
                }

                if (item.ShortName != null && string.IsNullOrWhiteSpace(item.ShortName))
                {
                    errors.Add($"ItemTable '{item.Id}': shortName을 지정하면 비울 수 없다.");
                }

                // 설계 28: 획득처 · 사용처 글은 있으면 StringTable에
                if ((item.Source != null && !strings.Contains(item.Source)) || (item.Use != null && !strings.Contains(item.Use)))
                {
                    errors.Add($"ItemTable '{item.Id}': source·use 글이 StringTable에 없다.");
                }
            }
        }

        // 설계 25: 작물은 하나 이상(첫 행은 처음부터 열림), 거두는 재료가 ItemTable에 있고, 자라는 그림은 2단계 이상. 설계 35: 해금 값은 0 이상
        private static void ValidateCrops(TableSet tables, List<string> errors)
        {
            HashSet<string> itemIds = Ids<ItemTable>(tables);

            if (tables.GetAll<CropTable>().Count == 0)
            {
                errors.Add("CropTable: 행이 하나도 없다.");
            }

            foreach (CropTable crop in tables.GetAll<CropTable>())
            {
                CheckId("CropTable", crop.Id, errors);

                if (!itemIds.Contains(crop.Item))
                {
                    errors.Add($"CropTable '{crop.Id}': 재료 '{crop.Item}'이 ItemTable에 없다.");
                }

                if (crop.GrowSeconds <= 0d || crop.Yield < 1 || string.IsNullOrEmpty(crop.Sprite) || crop.Stages < 2 || crop.UnlockCost < 0d || string.IsNullOrEmpty(crop.ReadyMark))
                {
                    errors.Add($"CropTable '{crop.Id}': growSeconds는 0보다, yield는 1 이상, sprite · readyMark가 있고 stages는 2 이상, unlockCost는 0 이상이어야 한다.");
                }
            }
        }

        // 설계 09 v0.4 · 설계 13 v0.5: 코드가 아는 행동이 모두 있고, manual이면 아이콘, 시트 열기는 manual만, 시트 줄 행동은 sheet만
        private static void ValidateActions(TableSet tables, List<string> errors)
        {
            foreach (ActionTable action in tables.GetAll<ActionTable>())
            {
                CheckId("ActionTable", action.Id, errors);

                if (action.Mode == ActionMode.Manual && string.IsNullOrEmpty(action.Icon))
                {
                    errors.Add($"ActionTable '{action.Id}': manual 행동은 icon이 있어야 한다.");
                }

                if (action.Mode != ActionMode.Manual && System.Array.IndexOf(k_ManualOnlyActionIds, action.Id) >= 0)
                {
                    errors.Add($"ActionTable '{action.Id}': 시트를 여는 행동은 manual만 된다.");
                }

                // 설계 13 v0.5: 행동 클래스가 있어야 하고, 시트 줄을 내놓는 클래스(SheetAction)면 mode sheet
                if (System.Array.IndexOf(ActionFactory.Ids, action.Id) < 0)
                {
                    errors.Add($"ActionTable '{action.Id}': 코드에 행동 클래스가 없다.");
                }
                else if (ActionFactory.Create(action) is SheetAction != (action.Mode == ActionMode.Sheet))
                {
                    errors.Add($"ActionTable '{action.Id}': 시트 행동은 mode sheet, 나머지는 auto·manual이어야 한다.");
                }
            }

            CheckRequired<ActionTable>(tables, ActionFactory.Ids, errors);
        }

        // 설계 10·23: 코드가 아는 효과음(SoundTable.Ids)이 모두 있고, volume 0~1, 간격·피치 증가 ≥ 0, pitchMax ≥ 1
        private static void ValidateSounds(TableSet tables, List<string> errors)
        {
            foreach (SoundTable sound in tables.GetAll<SoundTable>())
            {
                CheckId("SoundTable", sound.Id, errors);

                if (string.IsNullOrEmpty(sound.Clip))
                {
                    errors.Add($"SoundTable '{sound.Id}': clip이 있어야 한다.");
                }

                if (sound.Volume < 0d || sound.Volume > 1d)
                {
                    errors.Add($"SoundTable '{sound.Id}': volume은 0~1이어야 한다.");
                }

                if (sound.MinGap < 0d || sound.ComboSeconds < 0d || sound.PitchStep < 0d)
                {
                    errors.Add($"SoundTable '{sound.Id}': minGap·comboSeconds·pitchStep은 0 이상이어야 한다.");
                }

                if (sound.PitchMax < 1d)
                {
                    errors.Add($"SoundTable '{sound.Id}': pitchMax는 1 이상이어야 한다.");
                }
            }

            CheckRequired<SoundTable>(tables, SoundTable.Ids, errors);
        }

        // 설계 23: 곳 배경음악 — 빵집 행은 꼭 있고, clip이 있고, volume 0~1
        private static void ValidateBgms(TableSet tables, List<string> errors)
        {
            foreach (BgmTable bgm in tables.GetAll<BgmTable>())
            {
                CheckId("BgmTable", bgm.Id, errors);

                if (string.IsNullOrEmpty(bgm.Clip))
                {
                    errors.Add($"BgmTable '{bgm.Id}': clip이 있어야 한다.");
                }

                if (bgm.Volume < 0d || bgm.Volume > 1d)
                {
                    errors.Add($"BgmTable '{bgm.Id}': volume은 0~1이어야 한다.");
                }
            }

            CheckRequired<BgmTable>(tables, new[] { BgmTable.k_Bakery }, errors);
        }

        // 설계 09 v0.4: 코드의 사물 종류(k_InteractableIds)가 모두 있고, range > 0, actions가 1개 이상이며 모두 ActionTable에 있다.
        // 설계 38: 점원 자리 전용 사물(농장 작업대)은 웜뱃이 다루지 않아 actions가 비고 worker 자리만 있다
        private static void ValidateInteractables(TableSet tables, List<string> errors)
        {
            HashSet<string> actionIds = Ids<ActionTable>(tables);

            foreach (InteractableTable element in tables.GetAll<InteractableTable>())
            {
                CheckId("InteractableTable", element.Id, errors);

                if (element.Range <= 0d)
                {
                    errors.Add($"InteractableTable '{element.Id}': range는 0보다 커야 한다.");
                }

                if (element.Actions == null || element.Actions.Count == 0)
                {
                    if (!HasWorkerSpot(element))
                    {
                        errors.Add($"InteractableTable '{element.Id}': actions가 비어 있다(점원 자리 전용이면 worker 자리가 있어야 한다).");
                    }

                    continue;
                }

                foreach (string action in element.Actions)
                {
                    if (!actionIds.Contains(action))
                    {
                        errors.Add($"InteractableTable '{element.Id}': 행동 '{action}'이 ActionTable에 없다.");
                    }
                }

                ValidateUpgrade(element, errors);
                ValidatePlaced("InteractableTable", element, errors);
            }

            CheckRequired<InteractableTable>(tables, k_InteractableIds, errors);
        }

        // 설계 18: 살 수 있는(price가 있는) 사물은 바닥 사각형이 있고 자리 오프셋이 있으며 가격이 성립한다. 장식은 모두 살 수 있다
        private static void ValidatePlaced(string table, IPlacedKind kind, List<string> errors)
        {
            PriceInfo price = kind.Price;

            if (price == null)
            {
                return;
            }

            if (kind.HalfWidth <= 0d || kind.Depth <= 0d || kind.Spots == null || kind.Spots.Count == 0)
            {
                errors.Add($"{table} '{kind.Id}': 살 수 있는 사물은 halfWidth·depth가 0보다 크고 spots가 있어야 한다.");
            }

            if (price.BaseCost < 0d || price.Growth < 1d || price.Max < 1 || price.Start < 0)
            {
                errors.Add($"{table} '{kind.Id}': price의 baseCost·start는 0 이상, growth·max는 1 이상이어야 한다.");
            }
        }

        // 설계 11: 장식 그림·막는 자리·들를 곳, 놓인 장식(PlazaDecorTable)은 있는 장식만
        private static void ValidateDecorations(TableSet tables, List<string> errors)
        {
            foreach (DecorationTable decor in tables.GetAll<DecorationTable>())
            {
                CheckId("DecorationTable", decor.Id, errors);

                if (string.IsNullOrEmpty(decor.Sprite))
                {
                    errors.Add($"DecorationTable '{decor.Id}': sprite 경로가 비어 있다.");
                }

                if (decor.HalfWidth < 0d || decor.Depth < 0d)
                {
                    errors.Add($"DecorationTable '{decor.Id}': halfWidth·depth는 0 이상이어야 한다.");
                }

                if (decor.Frames < 0 || (decor.Frames > 0 && decor.FrameRate <= 0d))
                {
                    errors.Add($"DecorationTable '{decor.Id}': frames는 0 이상, frames가 있으면 frameRate는 0보다 커야 한다.");
                }

                if (decor.Spots == null)
                {
                    errors.Add($"DecorationTable '{decor.Id}': spots가 없다.");
                }

                if (decor.Price == null)
                {
                    errors.Add($"DecorationTable '{decor.Id}': price가 없다.");
                }
                else
                {
                    ValidatePlaced("DecorationTable", decor, errors);
                }
            }

            HashSet<string> decorIds = Ids<DecorationTable>(tables);

            foreach (PlazaDecorTable placed in tables.GetAll<PlazaDecorTable>())
            {
                if (!decorIds.Contains(placed.Decoration))
                {
                    errors.Add($"PlazaDecorTable '{placed.Id}': 장식 '{placed.Decoration}'이 DecorationTable에 없다.");
                }
            }
        }

        private static void ValidateStrings(TableSet tables, List<string> errors)
        {
            CheckRequired<StringTable>(tables, new[]
            {
                "mill_field_plant", "mill_hint_plant", "mill_field_water", "mill_hint_water",
                "mill_field_north", "mill_hint_north", "mill_field_south", "mill_hint_south",
                "mill_field_east", "mill_hint_east", "mill_field_west", "mill_hint_west",
                "mill_field_dry", "mill_field_drain", "mill_field_stubble", "mill_field_cut",
                "mill_hint_cut", "mill_field_white", "mill_hint_white", "mill_field_red",
                "mill_hint_red", "mill_field_fine", "mill_hint_fine", "mill_field_crack",
                "mill_hint_crack", "mill_field_soft", "mill_hint_soft", "mill_field_rough",
                "mill_hint_rough", "mill_field_twist", "mill_hint_twist", "mill_field_flower",
                "mill_hint_flower", "mill_field_steam", "mill_hint_steam", "mill_field_crisp",
                "mill_hint_crisp", "mill_flower_done", "mill_twist_done", "mill_seed_white",
                "mill_seed_red",
                "mill_picnic_sale", "mill_picnic_pack", "mill_picnic_cloud", "mill_picnic_done", "mill_picnic_loaf", "mill_picnic_roll",
                "mill_fill", "mill_pour", "mill_empty", "mill_no_fill", "mill_no_pour",
                "mill_no_empty", "mill_drain", "mill_gauge", "mill_left", "mill_right",
                "mill_fold_swipe", "mill_fold_l", "mill_fold_r", "mill_loaf_pick", "mill_roll_pick", "mill_fruit_pick",
                "mill_slice", "mill_cloth", "mill_plate", "mill_hand", "mill_want_loaf",
                "mill_want_roll", "mill_want_apple", "mill_want_slice", "mill_want_cloth", "mill_want_plate",
                "mill_want_hand", "mill_paid", "mill_need_loaf", "mill_need_roll",
                "mill_need_apple", "mill_need_slice", "mill_need_cloth", "mill_need_plate", "mill_need_hand",
                "edit_bread", "edit_clerk", "edit_both", "edit_keep", "edit_store",
                "edit_counter", "edit_board", "edit_tank", "edit_busy", "edit_space",
                "edit_failed", "edit_floor", "edit_overlap", "edit_path", "clerk_counter_first",
                "clerk_switch", "clerk_move_hint", "clerk_shopping", "clerk_pay_now", "clerk_rest_first", "v_first",
                "v_lot",
                "bag_settings", "music_volume", "effects_volume", "phone_vibration", "vibration_on", "vibration_off",
                "clerk_tab_restaurant", "eval_restaurant", "eval_max", "news_restaurant", "judge_fresh", "offline_dishes",
                "rod_level", "rod_reel", "rod_wait", "rod_cost", "rod_need", "rod_max", "rod_locked", "rod_busy", "v_give", "v_given", "v_wait_gift", "v_wishes", "rod_coin",
                "loc_mill", "mill_enter", "mill_back", "mill_return", "loc_room", "room_visit", "room_likes", "room_work", "room_displayed", "room_stored", "room_store", "room_favorite",
                "room_buy", "room_place", "room_move", "room_swap", "room_replace", "room_spot", "room_exit", "room_rest",
                "layout_total", "layout_decor", "layout_route", "layout_tip", "layout_locked",
                "quest_wait_queue", "quest_wait_plots", "quest_wait_ovens",
                "clerk_hello", "clerk_guide_slot", "clerk_guide_pick", "quest_move_in",
                "quest_done", "mission_claim", "letter_button", "letter_box",
                "s_trade", "s_trade_line", "s_trade_hint", "s_sold", "s_sold_line", "s_sold_hint",
                "s_bag", "s_door", "s_share_bread", "s_call", "s_shy", "s_together", "s_answer", "s_two_bowls",
                "s_close_shop", "s_last_guest", "s_bye", "s_after_hours", "s_flip", "s_chair_dew", "s_sit_dew",
                "s_knock_dew", "s_quiet", "s_kitchen", "s_together_dew", "s_seed", "s_resume_shop",
                "s_fruit_picnic", "s_fruit_apple", "s_fruit_berry", "s_fruit_sample",
                "s_fruit_sour", "s_fruit_sweet", "s_fruit_again", "s_fruit_good",
                "s_fruit_pack", "s_fruit_thanks", "s_fruit_add_apple", "s_fruit_add_berry",
                "s_fruit_press", "s_fruit_mix", "s_fruit_taste", "s_fruit_give",
                "s_fruit_first", "s_fruit_last",
                "s_gift_map", "s_gift_first", "s_gift_give", "s_gift_call",
                "s_gift_cloud", "s_gift_pebble", "s_gift_dew", "s_gift_acorn",
                "s_gift_mist", "s_gift_home",
                "s_cafe_ask", "s_cafe_draw", "s_cafe_rain", "s_cafe_dry",
                "s_cafe_mine", "s_cafe_shade", "s_cafe_place", "s_cafe_carry",
                "s_cafe_pier", "s_cafe_dam", "s_cafe_keep",
                "s_orchard_follow", "s_orchard_tree", "s_orchard_mark", "s_orchard_branch",
                "s_orchard_open", "s_orchard_light",
                "s_orchard_take", "s_orchard_carry", "s_orchard_tie", "s_orchard_graft", "s_orchard_drag",
                "s_orchard_one", "s_orchard_two", "s_orchard_hint", "s_orchard_bird",
                "s_story", "s_help", "s_all", "s_supper", "s_invite", "s_watch",
                "s_near", "s_go", "s_later", "s_note", "s_next", "s_stay",
                "s_rest", "s_b01", "s_b02", "s_stop", "s_chair", "s_envelope",
                "s_take", "s_sit", "s_dinner0", "s_dinner1", "s_dinner2", "s_dinner3",
                "s_done", "s_soon", "s_tap", "s_last", "s_cup", "s_meal",
                "s_walk", "s_cast", "s_done_hint", "s_exit", "s_first", "s_left",
                "s_right", "s_retry", "s_wait_harvest", "s_wait_serve", "s_wait_walk", "s_wait_cast",
                "s_just", "s_guest", "s_shelf", "s_album", "s_pocket",
                "pc_pause", "pc_resume", "pc_quit", "pc_full", "pc_window",
                "pc_menu", "pc_move", "pc_action", "pc_controls",
            }, errors);

            foreach (StringTable row in tables.GetAll<StringTable>())
            {
                CheckId("StringTable", row.Id, errors);

                if (string.IsNullOrEmpty(row.Ko))
                {
                    errors.Add($"StringTable '{row.Id}': ko가 비어 있다.");
                }
            }
        }

        // 전역 값은 전부 0보다 크다(시작 코인만 0 이상). 드는 빵 수는 정수
        private static void ValidateConfig(TableSet tables, List<string> errors)
        {
            foreach (ConfigTable row in tables.GetAll<ConfigTable>())
            {
                if (row.Id == ConfigTable.k_StartCoins || row.Id == ConfigTable.k_MissionResetHour ? row.Value < 0d : row.Value <= 0d)
                {
                    errors.Add($"ConfigTable '{row.Id}': value가 너무 작다(startCoins · missionResetHour는 0 이상, 나머지는 0보다 커야 한다).");
                }

                // 설계 54: 오늘의 일 개수 · 같은 곳 상한은 정수, 새로 나오는 시는 0~23 정수
                if ((row.Id == ConfigTable.k_MissionsPerDay || row.Id == ConfigTable.k_MissionSameAreaMax || row.Id == ConfigTable.k_MissionResetHour) && row.Value != System.Math.Floor(row.Value)
                    || row.Id == ConfigTable.k_MissionResetHour && row.Value > 23d)
                {
                    errors.Add($"ConfigTable '{row.Id}': missionsPerDay · missionSameAreaMax는 정수, missionResetHour는 0~23 정수여야 한다.");
                }

                if ((row.Id == ConfigTable.k_CarryCapacity || row.Id == ConfigTable.k_PoopMax) && row.Value != System.Math.Floor(row.Value))
                {
                    errors.Add($"ConfigTable '{row.Id}': carryCapacity · poopMax는 정수여야 한다.");
                }

                // 설계 24 · 37: 똥 확률은 1 이하
                if (row.Id == ConfigTable.k_PoopChance && row.Value > 1d)
                {
                    errors.Add($"ConfigTable '{row.Id}': poopChance는 0~1이어야 한다.");
                }
            }

            CheckRequired<ConfigTable>(tables, k_ConfigIds, errors);
        }

        // 설계 13 v0.6: upgrade 행동이 있는 사물만 업그레이드 데이터를 갖고, 숫자는 비용·단계·효과가 성립해야 한다
        private static void ValidateUpgrade(InteractableTable element, List<string> errors)
        {
            UpgradeInfo upgrade = element.Upgrade;

            if (element.Actions.Contains(ActionTable.k_Upgrade) != (upgrade != null))
            {
                errors.Add($"InteractableTable '{element.Id}': upgrade 행동과 upgrade 데이터는 함께 있어야 한다.");
            }

            if (upgrade == null)
            {
                return;
            }

            if (upgrade.BaseCost <= 0d || upgrade.CostGrowth < 1d || upgrade.MaxLevel < 1 || upgrade.EffectPerLevel <= 0d)
            {
                errors.Add($"InteractableTable '{element.Id}': upgrade의 baseCost·effectPerLevel은 0보다, costGrowth·maxLevel은 1 이상이어야 한다.");
            }

            if (upgrade.LookLevel < 0 || upgrade.LookLevel > upgrade.MaxLevel)
            {
                errors.Add($"InteractableTable '{element.Id}': upgrade의 lookLevel은 0 이상 maxLevel 이하여야 한다.");
            }

            if (string.IsNullOrEmpty(upgrade.Name) || string.IsNullOrEmpty(upgrade.EffectFormat))
            {
                errors.Add($"InteractableTable '{element.Id}': upgrade의 name·effectFormat이 비어 있다.");
            }
        }

        private static void ValidateBakeryConfig(TableSet tables, List<string> errors)
        {
            foreach (BakeryConfigTable bakery in tables.GetAll<BakeryConfigTable>())
            {
                if (bakery.CheckoutSeconds <= 0d || bakery.PickSeconds < 0d || bakery.PatienceSeconds < 0d || bakery.LookSeconds <= 0d
                    || bakery.MaxCustomers < 1 || bakery.ShelfCapacity < 1)
                {
                    errors.Add($"BakeryConfigTable '{bakery.Id}': checkoutSeconds·lookSeconds는 0보다, pickSeconds·patienceSeconds는 0 이상, maxCustomers·shelfCapacity는 1 이상이어야 한다.");
                }

                // 굴 격자 설계 v0.5
                if (bakery.DigBaseCost <= 0d || bakery.DigCostGrowth < 1d)
                {
                    errors.Add($"BakeryConfigTable '{bakery.Id}': digBaseCost는 0보다, digCostGrowth는 1 이상이어야 한다.");
                }
            }

            CheckRequired<BakeryConfigTable>(tables, new[] { BakeryConfigTable.k_Bakery }, errors);

            // 설계 59: 광장 빵집 문은 재료로 연다
            foreach (BakeryConfigTable bakery in tables.GetAll<BakeryConfigTable>())
            {
                if (!Ids<ItemTable>(tables).Contains(bakery.OpenItem ?? "") || bakery.OpenCount < 1)
                {
                    errors.Add($"BakeryConfigTable '{bakery.Id}': openItem은 ItemTable에 있고 openCount ≥ 1이어야 한다.");
                }
            }
        }

        // 설계 11
        private static void ValidatePlazaConfig(TableSet tables, List<string> errors)
        {
            foreach (PlazaConfigTable plaza in tables.GetAll<PlazaConfigTable>())
            {
                if (plaza.ShaftCols < 2 || plaza.Rows < 2 || plaza.StartRows < 1 || plaza.StartRows > plaza.Rows || plaza.ArrivalSeconds <= 0d || plaza.MaxVisitors < 1)
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': shaftCols · rows는 2 이상, startRows는 1 ~ rows, arrivalSeconds는 0보다, maxVisitors는 1 이상이어야 한다.");
                }

                if (plaza.DigBaseCost < 0d || plaza.DigCostGrowth < 1d)
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': digBaseCost는 0 이상, digCostGrowth는 1 이상이어야 한다.");
                }

                if (plaza.StreamWidth <= 0d || plaza.DamHits < 1)
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': streamWidth는 0보다 크고 damHits는 1 이상이어야 한다.");
                }

                if (plaza.VisitSecondsMin < 0d || plaza.VisitSecondsMax < plaza.VisitSecondsMin || plaza.VisitsMin < 0 || plaza.VisitsMax < plaza.VisitsMin)
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': visitSeconds·visits 범위가 뒤집혔다.");
                }

                if (plaza.BrowseChance < 0d || plaza.BrowseChance > 1d || plaza.EmoteChance < 0d || plaza.EmoteChance > 1d)
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': browseChance·emoteChance는 0~1이어야 한다.");
                }

                // 설계 64: 주머니는 굴길 바깥 바로 옆 열 · 줄 1 ~ rows−1 · 서로 다른 칸, 문은 to가 서로 다르고 bakery · restaurant 문이 있다, 석상 · 행상 자리는 하나씩,
                // after · decorAfter는 가게 id. 문 주머니 바로 위 칸에는 주머니를 두지 않는다(뒷벽 띠가 사라져 문이 뜬다)
                string[] shopIds = { BakeryArea.k_Id, FishingArea.k_Id, RestaurantArea.k_Id };
                string[] uses = { PlazaPocketData.k_Door, PlazaPocketData.k_Statue, PlazaPocketData.k_Merchant };
                PlazaPocketData[] pockets = plaza.Pockets ?? new PlazaPocketData[0];
                int firstCol = -plaza.ShaftCols / 2;
                PlazaPocketData[] doors = pockets.Where(p => p.Use == PlazaPocketData.k_Door).ToArray();

                if (plaza.StreamVillage && (plaza.ShoreRows < 2 || doors.All(d => d.To != FishingArea.k_Id)))
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': 냇물 마을에는 호숫가 두 줄 이상과 낚시터 문이 필요하다.");
                }

                if (pockets.Any(p => p.Col != firstCol - 1 && p.Col != firstCol + plaza.ShaftCols || p.Row < 1 || p.Row >= plaza.Rows || !uses.Contains(p.Use)
                        || (p.Use == PlazaPocketData.k_Door ? string.IsNullOrEmpty(p.To) : p.To != null) || p.After != null && !shopIds.Contains(p.After))
                    || pockets.Select(p => (p.Col, p.Row)).Distinct().Count() != pockets.Length
                    || doors.Select(d => d.To).Distinct().Count() != doors.Length
                    || doors.All(d => d.To != BakeryArea.k_Id) || doors.All(d => d.To != RestaurantArea.k_Id)
                    || pockets.Count(p => p.Use == PlazaPocketData.k_Statue) != 1 || pockets.Count(p => p.Use == PlazaPocketData.k_Merchant) != 1)
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': pockets는 굴길 옆 열 · 줄 1 ~ rows−1 · 서로 다른 칸, use는 door(to 필요) · statue · merchant 하나씩, 문은 서로 다른 곳이고 bakery · restaurant가 있어야 하며 after는 가게 id여야 한다.");
                }

                if (doors.Any(d => pockets.Any(p => p.Col == d.Col && p.Row == d.Row - 1)))
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': 문 주머니 바로 위 칸에는 주머니를 둘 수 없다(뒷벽 띠가 없어진다).");
                }

                if (plaza.DecorAfter != null && !shopIds.Contains(plaza.DecorAfter))
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': decorAfter는 가게 id여야 한다.");
                }
            }

            CheckRequired<PlazaConfigTable>(tables, new[] { PlazaConfigTable.k_Main }, errors);
        }

        // 설계 30: 석상 축복(코드가 거는 여섯이 다 있고, 문구 · 아이콘이 있고, 값 · 시간 > 0, 비중 합 > 0) · 광장 쉬는 시간 > 0 · 석상 사물은 바닥 사각형이 있다
        private static void ValidateBlessings(TableSet tables, List<string> errors)
        {
            HashSet<string> strings = Ids<StringTable>(tables);
            double weights = 0d;

            foreach (BlessingTable blessing in tables.GetAll<BlessingTable>())
            {
                CheckId("BlessingTable", blessing.Id, errors);
                weights += blessing.Weight;

                if (!strings.Contains(blessing.Name ?? string.Empty) || !strings.Contains(blessing.Format ?? string.Empty) || string.IsNullOrEmpty(blessing.Icon))
                {
                    errors.Add($"BlessingTable '{blessing.Id}': name · format이 StringTable에 없거나 icon이 비었다.");
                }

                if (blessing.Value <= 0d || blessing.Seconds <= 0d || blessing.Weight < 0d)
                {
                    errors.Add($"BlessingTable '{blessing.Id}': value · seconds는 0보다 크고 weight는 0 이상이어야 한다.");
                }
            }

            if (weights <= 0d)
            {
                errors.Add("BlessingTable: weight 합이 0보다 커야 한다.");
            }

            CheckRequired<BlessingTable>(tables, BlessingTable.Ids, errors);

            foreach (PlazaConfigTable plaza in tables.GetAll<PlazaConfigTable>())
            {
                if (plaza.BlessingCooldown <= 0d)
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': blessingCooldown은 0보다 커야 한다.");
                }
            }

            InteractableTable statue = tables.GetAll<InteractableTable>().FirstOrDefault(t => t.Id == StatueInteractable.k_Id);

            if (statue != null && (statue.HalfWidth <= 0d || statue.Depth <= 0d))
            {
                errors.Add("InteractableTable 'statue': 길을 막는 halfWidth · depth가 0보다 커야 한다.");
            }
        }

        // 설계 31: 유물(효과 키가 코드에 있고, 문구 · 아이콘이 있고, 별 값 셋이 0보다 크며 별마다 세지고(주판 · 시계는 작아지고), 비중 합 > 0) ·
        // 광장 뽑기 재료는 ItemTable에, 값 · 칸 ≥ 1 · 수레 사물은 바닥 사각형이 있다
        private static void ValidateRelics(TableSet tables, List<string> errors)
        {
            HashSet<string> strings = Ids<StringTable>(tables);
            double weights = 0d;

            foreach (RelicTable relic in tables.GetAll<RelicTable>())
            {
                CheckId("RelicTable", relic.Id, errors);
                weights += relic.Weight;

                if (!strings.Contains(relic.Name ?? string.Empty) || !strings.Contains(relic.Format ?? string.Empty) || string.IsNullOrEmpty(relic.Icon))
                {
                    errors.Add($"RelicTable '{relic.Id}': name · format이 StringTable에 없거나 icon이 비었다.");
                }

                if (!RelicTable.Effects.Contains(relic.Effect) || relic.Weight < 0d)
                {
                    errors.Add($"RelicTable '{relic.Id}': effect가 코드에 없거나(RelicTable.Effects) weight가 0보다 작다.");
                }

                bool shrinks = relic.Effect == RelicTable.k_Abacus || relic.Effect == RelicTable.k_Clock;

                if (relic.Values == null || relic.Values.Length != 3 || relic.Values.Any(v => v <= 0d)
                    || !relic.Values.Zip(relic.Values.Skip(1), (a, b) => shrinks ? b < a : b > a).All(ok => ok))
                {
                    errors.Add($"RelicTable '{relic.Id}': values는 0보다 큰 셋이고 별마다 커져야 한다(abacus · clock은 작아진다).");
                }
            }

            if (weights <= 0d)
            {
                errors.Add("RelicTable: weight 합이 0보다 커야 한다.");
            }

            HashSet<string> itemIds = Ids<ItemTable>(tables);

            foreach (PlazaConfigTable plaza in tables.GetAll<PlazaConfigTable>())
            {
                if (plaza.RelicItem == null || !itemIds.Contains(plaza.RelicItem) || plaza.RelicCost < 1 || plaza.RelicSlots < 1)
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': relicItem은 ItemTable에 있고, relicCost · relicSlots는 1 이상이어야 한다.");
                }

                // 떠돌이 행상: 머무는 동안 다음 방문이 오지 않게, 외형은 역할 merchant 행
                VisitorTable look = tables.GetAll<VisitorTable>().FirstOrDefault(v => v.Id == plaza.MerchantLook);

                if (plaza.MerchantFirst < 0d || plaza.MerchantStay <= 0d || plaza.MerchantEvery <= plaza.MerchantStay || look == null || look.Role != VisitorRole.Merchant)
                {
                    errors.Add($"PlazaConfigTable '{plaza.Id}': merchantFirst ≥ 0, 0 < merchantStay < merchantEvery, merchantLook은 VisitorTable의 merchant 행이어야 한다.");
                }
            }
        }

        // 설계 28: 거름 · 덤 재료는 ItemTable에, 배율 · 확률 범위. 설계 27: 밭 여백
        private static void ValidateFarmConfig(TableSet tables, List<string> errors)
        {
            HashSet<string> itemIds = Ids<ItemTable>(tables);

            foreach (FarmConfigTable farm in tables.GetAll<FarmConfigTable>())
            {
                if (farm.ManureItem == null || !itemIds.Contains(farm.ManureItem) || farm.BonusItem == null || !itemIds.Contains(farm.BonusItem)
                    || farm.ManureGrowScale <= 0d || farm.ManureGrowScale > 1d || farm.BonusChance < 0d || farm.BonusChance > 1d || farm.ManureBonusScale < 1d
                    || farm.OfflineBonusChance < 0d || farm.OfflineBonusChance > 1d)
                {
                    errors.Add($"FarmConfigTable '{farm.Id}': manureItem·bonusItem은 ItemTable에 있고, manureGrowScale은 0 초과 1 이하, bonusChance는 0~1, manureBonusScale은 1 이상이어야 한다.");
                }

                if (farm.FieldInset < 0d || farm.FieldInset >= 1d || farm.EarthEvery < 1)
                {
                    errors.Add($"FarmConfigTable '{farm.Id}': fieldInset는 0 이상 1 미만, earthEvery는 1 이상이어야 한다.");
                }
            }

            CheckRequired<FarmConfigTable>(tables, new[] { FarmConfigTable.k_Main }, errors);
            ValidateFarmFloors(tables, errors);
        }

        // 설계 27 · 39: 층은 시작 칸(가운데 두 열 × startRows줄, 입구 줄 포함)을 담고, 시작 밭은 시작 칸의 밭 줄 안, 값은 0보다 크고 증가율은 1 이상.
        // 첫 층은 농장(FarmArea.k_Id)이고 처음부터 열려 openCost 0, 아래층은 openCost > 0. 층마다 점원 팝업 탭 글(clerk_tab_<id>)
        private static void ValidateFarmFloors(TableSet tables, List<string> errors)
        {
            IReadOnlyList<FarmFloorTable> floors = tables.GetAll<FarmFloorTable>();
            HashSet<string> strings = Ids<StringTable>(tables);

            if (floors.Count == 0 || floors[0].Id != FarmArea.k_Id)
            {
                errors.Add($"FarmFloorTable: 첫 행은 '{FarmArea.k_Id}'(1층)여야 한다.");
            }

            for (int i = 0; i < floors.Count; i++)
            {
                FarmFloorTable floor = floors[i];

                if (floor.FloorCols < 2 || floor.StartRows < 2 || floor.StartRows > floor.FloorRows || floor.StartFields < 0 || floor.StartFields > 2 * (floor.StartRows - 1)
                    || floor.DigBaseCost <= 0d || floor.DigCostGrowth < 1d || floor.TillCost <= 0d)
                {
                    errors.Add($"FarmFloorTable '{floor.Id}': floorCols는 2 이상, startRows는 2 ~ floorRows, startFields는 0 ~ 2 × (startRows − 1), digBaseCost·tillCost는 0보다 크고 digCostGrowth는 1 이상이어야 한다.");
                }

                if (i == 0 ? floor.OpenCost != 0d : floor.OpenCost <= 0d)
                {
                    errors.Add($"FarmFloorTable '{floor.Id}': openCost는 첫 층 0, 아래층은 0보다 커야 한다.");
                }

                if (!strings.Contains("clerk_tab_" + floor.Id))
                {
                    errors.Add($"FarmFloorTable '{floor.Id}': StringTable에 clerk_tab_{floor.Id}가 있어야 한다.");
                }
            }
        }

        // 설계 40: 별 평가 공식 값의 범위, 보상 재료 · 평가단장 외형, 가게마다 star 0 마일스톤(상한 모두 > 0), 마일스톤 글은 StringTable에
        private static void ValidateStars(TableSet tables, List<string> errors)
        {
            HashSet<string> items = Ids<ItemTable>(tables);
            HashSet<string> strings = Ids<StringTable>(tables);
            IReadOnlyList<StarMilestoneTable> milestones = tables.GetAll<StarMilestoneTable>();

            foreach (StarConfigTable star in tables.GetAll<StarConfigTable>())
            {
                VisitorTable judge = tables.GetAll<VisitorTable>().FirstOrDefault(v => v.Id == star.JudgeLook);

                bool restaurant = star.Id == RestaurantArea.k_Id;
                if (restaurant)
                {
                    HashSet<string> dishes = Ids<DishTable>(tables);
                    if (star.Menus == null || star.Menus.Count != star.BigEvery || star.Menus.Any(menu =>
                        menu == null || menu.Serve < 1 || menu.Dishes == null || menu.Dishes.Count < 1 || menu.Dishes.Count > 2
                        || menu.Dishes.Any(pair => !dishes.Contains(pair.Key) || pair.Value <= 0) || menu.Dishes.Values.Sum() > menu.Serve))
                    {
                        errors.Add("StarConfigTable 횟집 별마다 결제 인원과 지정 회 한두 종류의 수량을 확인하세요.");
                    }
                }
                else if (star.Menus != null)
                {
                    errors.Add("StarConfigTable 지정 회는 횟집만 쓴다.");
                }

                if (star.TimeBase <= 0d || star.TimePerStar < 0d || star.TimeMax < star.TimeBase || star.BigTime <= 0d || star.BigEvery < 2 || star.Rush < 1d
                    || !restaurant && (star.ServeBase < 1 || star.ServePerStar < 0 || star.SellBase < 1 || star.SellPerStar < 0d) || star.LostBase < 0 || star.LostEvery < 1
                    || star.PriceBonus < 0d || star.VisitorsBonus < 0d || star.AdmirePerStar < 0d || star.Cooldown < 0d)
                {
                    errors.Add($"StarConfigTable '{star.Id}': 시간 > 0(최대 ≥ 기본), bigEvery ≥ 2, rush ≥ 1, 만족 · 판매 기본 ≥ 1, lostEvery ≥ 1, 나머지 값 ≥ 0이어야 한다.");
                }

                if (star.TipFrom < 0 || star.TipBase < 0d || star.TipPerStar < 0d || star.TipMax < star.TipBase || star.TipMax > 1d || star.TipRate <= 0d)
                {
                    errors.Add($"StarConfigTable '{star.Id}': 팁은 tipFrom ≥ 0, 0 ≤ tipBase ≤ tipMax ≤ 1, tipPerStar ≥ 0, tipRate > 0이어야 한다.");
                }

                if (star.RewardItem == null || !items.Contains(star.RewardItem) || star.RewardCount < 0 || judge == null || judge.Role != VisitorRole.Judge)
                {
                    errors.Add($"StarConfigTable '{star.Id}': rewardItem은 ItemTable에, rewardCount ≥ 0, judgeLook은 VisitorTable의 judge 행이어야 한다.");
                }

                StarMilestoneTable start = milestones.FirstOrDefault(m => m.Shop == star.Id && m.Star == 0);

                if (!restaurant && (start == null || start.ShelfMax <= 0 || start.OvenMax <= 0 || start.CounterMax <= 0 || start.UpgradeMax <= 0))
                {
                    errors.Add($"StarMilestoneTable: '{star.Id}' 가게의 star 0 행이 있고 상한이 모두 0보다 커야 한다.");
                }
            }

            foreach (StarMilestoneTable milestone in milestones)
            {
                if (tables.GetAll<StarConfigTable>().All(c => c.Id != milestone.Shop) || milestone.Star < 0 || milestone.ShelfMax < 0 || milestone.OvenMax < 0
                    || milestone.CounterMax < 0 || milestone.UpgradeMax < 0 || milestone.Text != null && !strings.Contains(milestone.Text)
                    || milestones.Count(m => m.Shop == milestone.Shop && m.Star == milestone.Star) > 1)
                {
                    errors.Add($"StarMilestoneTable '{milestone.Id}': shop은 StarConfigTable에, star ≥ 0(가게마다 한 행), 상한 ≥ 0, text는 null이거나 StringTable에 있어야 한다.");
                }
            }

            CheckRequired<StarConfigTable>(tables, new[] { BakeryArea.k_Id, RestaurantArea.k_Id }, errors);
        }

        // 설계 47: 횟집 — 회는 창고 물고기 하나씩(서로 다른 물고기), 값 · 뜨는 초 > 0, 접시 그림 있음. 설정은 시간 · 용량 · 문 값, 시작 배치는 횟집 사물만
        private static void ValidateRestaurant(TableSet tables, List<string> errors)
        {
            HashSet<string> items = Ids<ItemTable>(tables);
            HashSet<string> fish = new HashSet<string>();

            foreach (DishTable dish in tables.GetAll<DishTable>())
            {
                CheckId("DishTable", dish.Id, errors);

                if (string.IsNullOrEmpty(dish.Name) || string.IsNullOrEmpty(dish.Sprite) || dish.Price <= 0d || dish.CutSeconds <= 0d)
                {
                    errors.Add($"DishTable '{dish.Id}': name · sprite가 있고 price · cutSeconds는 0보다 커야 한다.");
                }

                if (dish.Fish == null || !items.Contains(dish.Fish) || !fish.Add(dish.Fish))
                {
                    errors.Add($"DishTable '{dish.Id}': fish는 ItemTable에 있고 회마다 서로 달라야 한다.");
                }
            }

            if (tables.GetAll<DishTable>().Count == 0)
            {
                errors.Add("DishTable: 행이 하나도 없다.");
            }

            string[] kinds = { TankInteractable.k_Id, CuttingBoardInteractable.k_Id, DiningTableInteractable.k_Id };

            foreach (RestaurantConfigTable config in tables.GetAll<RestaurantConfigTable>())
            {
                if (config.CutSpeed <= 0d || config.CutSpeedMax < config.CutSpeed || config.TripSeconds <= 0d)
                {
                    errors.Add("RestaurantConfigTable 점원 손질 속도와 이동 시간은 양수, 속도 상한은 기본 이상이어야 한다.");
                }

                if (config.MaxCustomers < 1 || config.TankCapacity < 1 || config.PatienceSeconds < 0d || config.PickSeconds < 0d || config.EatSeconds < 0d)
                {
                    errors.Add($"RestaurantConfigTable '{config.Id}': maxCustomers · tankCapacity는 1 이상, patienceSeconds · pickSeconds · eatSeconds는 0 이상이어야 한다.");
                }

                if (config.DigBaseCost <= 0d || config.DigCostGrowth < 1d || config.OpenStar < 0 || config.OpenCost < 0d)
                {
                    errors.Add($"RestaurantConfigTable '{config.Id}': digBaseCost > 0, digCostGrowth ≥ 1, openStar · openCost ≥ 0이어야 한다.");
                }

                if (config.Start == null || kinds.Any(kind => config.Start.All(start => start.Kind != kind)) || config.Start.Any(start => !kinds.Contains(start.Kind)))
                {
                    errors.Add($"RestaurantConfigTable '{config.Id}': start는 수조 · 도마 · 탁자를 하나 이상씩, 횟집 사물만 둔다.");
                }
            }

            CheckRequired<RestaurantConfigTable>(tables, new[] { RestaurantConfigTable.k_Main }, errors);
        }

        private static void CheckId(string table, string id, List<string> errors)
        {
            if (!k_IdPattern.IsMatch(id))
            {
                errors.Add($"{table}: id '{id}'가 ID 패턴에 맞지 않는다.");
            }
        }

        // 코드가 Id로 부르는 행이 모두 있어야 한다
        // 설계 52 · 61 낚시터: 입질 시간 0 < min ≤ max · 가짜 입질 ≥ 0 · 틈 > 0, 줄다리기 숫자(거리 · 달리기 · 쉼 · 긴장 오름 > 0, 되찾기 · 긴장 내림 ≥ 0), 낚싯대 감기 · 줄 힘 > 0, 만세 초 > 0,
        // 호수(lakeMargin ≥ 0 · castReach > 0 · 0 < bobberIn ≤ 1), 그림자(every · seconds · speed · reach > 0), 상자(every · seconds · speed · weight · rest > 0 · coins ≥ 0), 좌대 손님 초 0 < min ≤ max · 간격 > 0.
        // 섬 표는 index 0부터 빈틈없이 이어지고, 뭍은 x0 < x1 · y0 < y1, 0번은 다리가 없고 그 밖은 다리(x0 < x1 · y0 < y1 · cost ≥ 0)가 앞 섬 뭍과 이 섬 뭍에 모두 겹치며,
        // 섬과 다리의 물고기, 좌대 자리와 값, 명물과 수면 표식의 시간·거리, 유물 조각을 확인한다.
        // 물고기 재료는 ItemTable에, 크기는 min ≤ max
        private static void ValidateFishing(TableSet tables, List<string> errors)
        {
            CheckRequired<FishingConfigTable>(tables, new[] { FishingConfigTable.k_Main }, errors);
            HashSet<string> items = Ids<ItemTable>(tables);

            foreach (FishingConfigTable config in tables.GetAll<FishingConfigTable>())
            {
                if (config.LakeMargin < 0d || config.CastReach <= 0d || config.BobberIn <= 0d || config.BobberIn > 1d)
                {
                    errors.Add($"FishingConfigTable '{config.Id}': lakeMargin ≥ 0, castReach > 0, 0 < bobberIn ≤ 1이어야 한다.");
                }

                if (config.BiteWaitMin <= 0d || config.BiteWaitMax < config.BiteWaitMin || config.NibbleMax < 0 || config.BiteWindow <= 0d)
                {
                    errors.Add($"FishingConfigTable '{config.Id}': biteWaitMin > 0, biteWaitMax ≥ biteWaitMin, nibbleMax ≥ 0, biteWindow > 0이어야 한다.");
                }

                if (config.ShadowEvery <= 0d || config.ShadowSeconds <= 0d || config.ShadowSpeed <= 0d || config.ShadowReach <= 0d || config.ShadowDepth <= 0d || config.ShadowDepth > config.LakeMargin)
                {
                    errors.Add($"FishingConfigTable '{config.Id}': shadowEvery · shadowSeconds · shadowSpeed · shadowReach > 0, 0 < shadowDepth ≤ lakeMargin(그림자가 판 칸 안)이어야 한다.");
                }

                if (config.CrateEvery <= 0d || config.CrateSeconds <= 0d || config.CrateSpeed <= 0d || config.CrateWeight <= 0d || config.CrateRestSeconds <= 0d || config.CrateCoins < 0d
                    || config.CrateDepth <= 0d || config.CrateDepth > config.LakeMargin)
                {
                    errors.Add($"FishingConfigTable '{config.Id}': crateEvery · crateSeconds · crateSpeed · crateWeight · crateRestSeconds > 0, crateCoins ≥ 0, 0 < crateDepth ≤ lakeMargin이어야 한다.");
                }

                if (config.SeatBack < 0d || config.CustomerSecondsMin <= 0d || config.CustomerSecondsMax < config.CustomerSecondsMin || config.CustomerCatchEvery <= 0d)
                {
                    errors.Add($"FishingConfigTable '{config.Id}': seatBack ≥ 0, customerSecondsMin > 0, customerSecondsMax ≥ min, customerCatchEvery > 0이어야 한다.");
                }

                if (config.DistancePerKg <= 0d || config.RunSeconds <= 0d || config.RestSeconds <= 0d || config.RunPull < 0d || config.TensionRise <= 0d || config.TensionFall < 0d)
                {
                    errors.Add($"FishingConfigTable '{config.Id}': distancePerKg · runSeconds · restSeconds · tensionRise > 0, runPull · tensionFall ≥ 0이어야 한다.");
                }

                FishingRectData spring = tables.GetAll<FishingIslandTable>().FirstOrDefault(row => row.Event == FishingIslandTable.k_EventBubble)?.Land;

                if (config.AnglerSeconds <= 0d || !tables.GetAll<FishTable>().Any(fish => fish.Id == config.AnglerFish && fish.Spawn > 0d)
                    || spring == null || config.AnglerX <= spring.X0 || config.AnglerX >= spring.X1 || config.AnglerY <= spring.Y0 || config.AnglerY >= spring.Y1)
                {
                    errors.Add($"FishingConfigTable '{config.Id}': anglerSeconds > 0, anglerFish는 일반 어종, 알바 자리는 온천섬 안이어야 한다.");
                }

                if (!items.Contains(config.ShardItem ?? "") || config.ShardCost < 1)
                {
                    errors.Add($"FishingConfigTable '{config.Id}': shardItem은 ItemTable에 있고 shardCost는 1 이상이어야 한다.");
                }

                if (config.Rod == null || config.Rod.Reel <= 0d || config.Rod.Line <= 0d || config.LandSeconds <= 0d
                    || string.IsNullOrEmpty(config.Rod.Icon) || config.Rod.Steps == null || config.Rod.Steps.Count == 0
                    || config.Rod.Steps.Where((step, i) => step == null || string.IsNullOrEmpty(step.Icon)
                        || step.Cost <= 0d || step.Reel <= (i == 0 ? config.Rod.Reel : config.Rod.Steps[i - 1].Reel)
                        || step.BiteWaitScale <= 0d || step.BiteWaitScale >= (i == 0 ? 1d : config.Rod.Steps[i - 1].BiteWaitScale)).Any())
                {
                    errors.Add($"FishingConfigTable '{config.Id}': rod.reel · rod.line · landSeconds > 0이어야 한다.");
                }
            }

            HashSet<string> fishIds = Ids<FishTable>(tables);
            HashSet<string> strings = Ids<StringTable>(tables);
            FishingConfigTable main = tables.GetAll<FishingConfigTable>().FirstOrDefault();
            List<FishingIslandTable> islands = tables.GetAll<FishingIslandTable>().OrderBy(island => island.Index).ToList();

            if (islands.Count == 0 || islands.Where((island, i) => island.Index != i).Any())
            {
                errors.Add("FishingIslandTable: index는 0부터 겹치지 않고 빈틈없이 이어져야 한다.");
            }

            for (int i = 0; i < islands.Count; i++)
            {
                FishingIslandTable island = islands[i];
                bool landOk = RectOk(island.Land);

                if (!landOk)
                {
                    errors.Add($"FishingIslandTable '{island.Id}': land는 x0 < x1, y0 < y1이어야 한다.");
                }

                if (island.Index == 0 ? island.Bridge != null : !RectOk(island.Bridge) || island.Bridge.Cost < 0d)
                {
                    errors.Add($"FishingIslandTable '{island.Id}': 0번 섬은 다리가 없고, 그 밖은 다리(x0 < x1 · y0 < y1 · cost ≥ 0)가 있어야 한다.");
                }
                else if (island.Bridge != null && landOk && i > 0 && RectOk(islands[i - 1].Land)
                    && !(island.Bridge.ToRect().Intersects(island.Land.ToRect()) && island.Bridge.ToRect().Intersects(islands[i - 1].Land.ToRect())))
                {
                    errors.Add($"FishingIslandTable '{island.Id}': 다리는 앞 섬 뭍과 이 섬 뭍에 모두 겹쳐야 한다.");
                }

                if (!FishOk(island.Fish, fishIds, true) || island.Bridge != null && !FishOk(island.Bridge.Fish, fishIds, false))
                {
                    errors.Add($"FishingIslandTable '{island.Id}': fish는 FishTable에 있고 chance ≥ 0, 섬 물고기는 chance > 0인 것이 하나 이상 있어야 한다.");
                }

                if (island.Seats == null || island.Pay < 0d || island.Seats.Any(seat => seat.Cost < 0d)
                    || landOk && island.Seats.Any(seat => (island.Land.X0 + island.Land.X1) / 2d + seat.Dx < island.Land.X0 || (island.Land.X0 + island.Land.X1) / 2d + seat.Dx > island.Land.X1)
                    || landOk && main != null && island.Seats.Length > 0 && island.Land.Y0 + main.SeatBack + SeatInteractable.k_Behind >= island.Land.Y1)
                {
                    errors.Add($"FishingIslandTable '{island.Id}': seats는 뭍 안(가로 dx, 세로 seatBack + 손님이 서는 자리)이고 cost · pay는 0 이상이어야 한다.");
                }

                if (!strings.Contains("island_" + island.Id))
                {
                    errors.Add($"FishingIslandTable '{island.Id}': 섬 이름 글 island_{island.Id}가 StringTable에 없다.");
                }

                bool lantern = island.Event == FishingIslandTable.k_EventLantern;
                bool hasSpot = lantern || island.Event == FishingIslandTable.k_EventBubble;
                bool hasBoss = lantern || island.Event == FishingIslandTable.k_EventShadow;

                if (island.Event != null && !hasSpot && !hasBoss && island.Event != FishingIslandTable.k_EventCrate
                    || hasBoss && !fishIds.Contains(island.Boss ?? ""))
                {
                    errors.Add($"FishingIslandTable '{island.Id}': event는 null · shadow · crate · bubble · lantern이고, shadow와 lantern은 boss가 FishTable에 있어야 한다.");
                }

                FishingSpotData spot = island.Spot;

                if (hasSpot != (spot != null) || spot != null && (spot.Seconds <= 0d || spot.Every < spot.Seconds || spot.Reach <= 0d
                    || spot.BiteSeconds <= 0d || (lantern ? spot.MoveSeconds <= 0d || spot.MoveSeconds >= spot.Seconds : spot.MoveSeconds != 0d)))
                {
                    errors.Add($"FishingIslandTable '{island.Id}': bubble과 lantern에만 spot이 필요하다. every ≥ seconds > 0, reach · biteSeconds > 0, moveSeconds는 등불만 0 초과 seconds 미만이다.");
                }

                if (island.Decor == null || island.Decor.Any(decor => string.IsNullOrEmpty(decor.Sprite)))
                {
                    errors.Add($"FishingIslandTable '{island.Id}': decor는 sprite 이름이 있어야 한다.");
                }
            }

            foreach (FishTable fish in tables.GetAll<FishTable>())
            {
                if (fish.SwimItem != null && !tables.GetAll<FishTable>().Any(source => source.Item == fish.SwimItem && source.SwimItem == null))
                {
                    errors.Add($"FishTable '{fish.Id}': swimItem은 고유 수영 그림을 가진 물고기의 재료여야 한다.");
                }

                if (!items.Contains(fish.Item ?? "") || fish.Speed <= 0d || fish.Spawn < 0d || fish.Sizes == null || fish.Sizes.Length < 1
                    || fish.Sizes.Any(size => size.Min <= 0d || size.Max < size.Min || size.Chance < 0d) || fish.Sizes.Sum(size => size.Chance) <= 0d)
                {
                    errors.Add($"FishTable '{fish.Id}': item은 ItemTable에, speed > 0, spawn ≥ 0, 크기는 0 < min ≤ max, chance 합 > 0이어야 한다.");
                }
            }
        }

        private static bool RectOk(FishingRectData rect)
        {
            return rect != null && rect.X0 < rect.X1 && rect.Y0 < rect.Y1;
        }

        private static bool FishOk(FishingFishData[] fish, HashSet<string> ids, bool needOne)
        {
            return fish != null && (!needOne || fish.Any(f => f.Chance > 0d)) && fish.All(f => ids.Contains(f.Id ?? "") && f.Chance >= 0d);
        }

        private static void CheckRequired<T>(TableSet tables, string[] ids, List<string> errors) where T : Table<string>
        {
            HashSet<string> have = Ids<T>(tables);

            foreach (string id in ids)
            {
                if (!have.Contains(id))
                {
                    errors.Add($"{typeof(T).Name}: '{id}' 행이 없다.");
                }
            }
        }

        // 설계 54 · 데이터-테이블-규칙 8.35~8.37: 퀘스트 사슬 · 오늘의 일 후보 · 상자
        private static void ValidateGoals(TableSet tables, List<string> errors)
        {
            HashSet<string> texts = Ids<StringTable>(tables);
            HashSet<string> items = Ids<ItemTable>(tables);
            HashSet<string> things = Ids<InteractableTable>(tables);
            HashSet<string> areas = Ids<FarmFloorTable>(tables);
            areas.UnionWith(new[] { BakeryArea.k_Id, PlazaArea.k_Id, FishingArea.k_Id, RestaurantArea.k_Id });

            IReadOnlyList<QuestTable> steps = tables.GetAll<QuestTable>();
            int chapter = 1;

            if (steps.Count == 0)
            {
                errors.Add("QuestTable: 행이 하나 이상 있어야 한다.");
            }

            foreach (QuestTable step in steps)
            {
                if (step.Chapter < chapter)
                {
                    errors.Add($"QuestTable '{step.Id}': chapter는 1부터이고 행 순서대로 줄어들지 않아야 한다.");
                }

                chapter = System.Math.Max(chapter, step.Chapter);

                if (step.After != null && !GoalCounter.IsAfterKnown(step.After))
                {
                    errors.Add($"QuestTable '{step.Id}': after는 queue:/ovens:/plots:<1 이상>이어야 한다.");
                }

                if (!GoalCounter.IsKnown(step.Kind) || step.Count < 1 || !texts.Contains(step.Text))
                {
                    errors.Add($"QuestTable '{step.Id}': kind는 GoalCounter가 아는 것, count ≥ 1, text는 StringTable에 있어야 한다.");
                }

                bool menu = step.Menu != null;

                if (menu && (step.Area != null || step.Thing != null || !k_Menus.Contains(step.Menu)) || step.Area != null && !areas.Contains(step.Area) || step.Thing != null && !things.Contains(step.Thing))
                {
                    errors.Add($"QuestTable '{step.Id}': area는 곳 id, thing은 InteractableTable id, menu는 메뉴 id이고 area · thing과 함께 쓰지 않는다.");
                }

                if (step.Coins < 0d || step.Item != null && (!items.Contains(step.Item) || step.ItemCount < 1))
                {
                    errors.Add($"QuestTable '{step.Id}': coins ≥ 0, item은 ItemTable에 있고 itemCount ≥ 1이어야 한다.");
                }

                // 설계 64: param이 있는 파기 걸음은 광장 주머니(to 또는 use)
                if (step.Kind == GoalCounter.k_Dig && step.Param != null && (step.Area != PlazaArea.k_Id
                    || !tables.GetAll<PlazaConfigTable>().SelectMany(plaza => plaza.Pockets ?? new PlazaPocketData[0]).Any(pocket => (pocket.To ?? pocket.Use) == step.Param)))
                {
                    errors.Add($"QuestTable '{step.Id}': param이 있는 dig는 area plaza이고 param은 PlazaConfigTable pockets의 to(없으면 use)여야 한다.");
                }
            }

            IReadOnlyList<MissionTable> missions = tables.GetAll<MissionTable>();

            if (missions.Count == 0)
            {
                errors.Add("MissionTable: 행이 하나 이상 있어야 한다.");
            }

            foreach (MissionTable mission in missions)
            {
                if (!GoalCounter.IsKnown(mission.Kind) || GoalCounter.IsState(mission.Kind) || mission.Count < 1 || mission.Points < 1 || mission.Weight < 0d)
                {
                    errors.Add($"MissionTable '{mission.Id}': kind는 사건 종류, count · points ≥ 1, weight ≥ 0이어야 한다.");
                }

                string needs = mission.Needs?.Split(':')[0];

                if (mission.Area != null && !areas.Contains(mission.Area) || needs != null && !GoalCounter.IsState(needs) || !texts.Contains(mission.Text))
                {
                    errors.Add($"MissionTable '{mission.Id}': area는 곳 id, needs는 「상태 종류:대상」, text는 StringTable에 있어야 한다.");
                }
            }

            IReadOnlyList<MissionChestTable> chests = tables.GetAll<MissionChestTable>();

            if (chests.Count == 0)
            {
                errors.Add("MissionChestTable: 행이 하나 이상 있어야 한다.");
                return;
            }

            List<int> numbers = chests.Select(c => c.Chest).Distinct().OrderBy(c => c).ToList();

            foreach (IGrouping<int, MissionChestTable> group in chests.GroupBy(c => c.Chapter))
            {
                if (!group.Select(c => c.Chest).OrderBy(c => c).SequenceEqual(Enumerable.Range(1, numbers.Count)))
                {
                    errors.Add($"MissionChestTable: 장 {group.Key}에 상자 1 ~ {numbers.Count}가 빠짐없이 하나씩 있어야 한다.");
                }
            }

            int last = 0;

            foreach (int number in numbers)
            {
                List<int> points = chests.Where(c => c.Chest == number).Select(c => c.Points).Distinct().ToList();

                if (points.Count != 1 || points[0] <= last)
                {
                    errors.Add($"MissionChestTable: 상자 {number}의 points는 장마다 같고 앞 상자보다 커야 한다.");
                }

                last = points.Max();
            }

            foreach (MissionChestTable chest in chests)
            {
                if (chest.Chapter < 1 || chest.Minutes < 0d || chest.CoinsPerMinute < 0d || chest.Item != null && (!items.Contains(chest.Item) || chest.ItemCount < 1))
                {
                    errors.Add($"MissionChestTable '{chest.Id}': chapter ≥ 1, minutes · coinsPerMinute ≥ 0, item은 ItemTable에 있고 itemCount ≥ 1이어야 한다.");
                }
            }
        }

        // 설계 59 · 8.39: 편지. when은 start:/done:<걸음 id> 또는 area:<곳 id>, from · lines는 StringTable(sender_<from>, 줄 id)에, item은 ItemTable에
        private static void ValidateLetters(TableSet tables, List<string> errors)
        {
            HashSet<string> texts = Ids<StringTable>(tables);
            HashSet<string> items = Ids<ItemTable>(tables);
            List<string> steps = tables.GetAll<QuestTable>().Select(step => step.Id).ToList();
            HashSet<string> areas = Ids<FarmFloorTable>(tables);
            areas.UnionWith(new[] { BakeryArea.k_Id, PlazaArea.k_Id, FishingArea.k_Id, RestaurantArea.k_Id });

            CheckRequired<LetterTable>(tables, new[] { ClerkRequests.k_Upgrade }, errors);

            foreach (LetterTable letter in tables.GetAll<LetterTable>())
            {
                string[] when = (letter.When ?? "").Split(':');
                bool clerk = letter.When == LetterTable.k_WhenClerk;
                int stepIndex = when.Length == 2 ? steps.IndexOf(when[1]) : -1;
                bool whenOk = letter.Id == LetterTable.k_MillOrder ? letter.When == "story:window" && letter.Coins == 0 && letter.Item == null : clerk || when.Length == 2 && (when[0] == LetterTable.k_WhenStart || when[0] == LetterTable.k_WhenDone ? stepIndex >= 0 : when[0] == LetterTable.k_WhenArea && areas.Contains(when[1]));

                if (letter.EarlyStep != null)
                {
                    int earlyIndex = steps.IndexOf(letter.EarlyStep);

                    if (when[0] != LetterTable.k_WhenStart || earlyIndex < 0 || earlyIndex >= stepIndex)
                    {
                        errors.Add($"LetterTable '{letter.Id}': earlyStep은 start 편지에만 쓸 수 있고 QuestTable에서 when의 걸음보다 앞선 걸음 id여야 한다.");
                    }
                }

                if (!whenOk || string.IsNullOrEmpty(letter.From) || !clerk && !texts.Contains("sender_" + letter.From) || letter.Lines == null || letter.Lines.Count == 0 || letter.Lines.Any(line => !texts.Contains(line ?? ""))
                    || letter.Coins < 0d || letter.Item != null && (!items.Contains(letter.Item) || letter.ItemCount < 1))
                {
                    errors.Add($"LetterTable '{letter.Id}': when은 start:/done:<걸음 id> · area:<곳 id> · clerk, from은 sender_<from> 글이 있고(clerk은 빼고), lines는 StringTable에 하나 이상, coins ≥ 0, item은 ItemTable에(itemCount ≥ 1)이어야 한다.");
                }
            }
        }

        // 설계 59 · 8.40: 특기. effect는 speed · tip · idle · wage, value > 0, 이름 글 trait_<id>
        private static void ValidateTraits(TableSet tables, List<string> errors)
        {
            HashSet<string> texts = Ids<StringTable>(tables);
            string[] effects = { TraitTable.k_Speed, TraitTable.k_Tip, TraitTable.k_Idle, TraitTable.k_Wage };

            foreach (TraitTable trait in tables.GetAll<TraitTable>())
            {
                if (!effects.Contains(trait.Effect ?? "") || trait.Value <= 0d || !texts.Contains("trait_" + trait.Id) || string.IsNullOrEmpty(trait.Icon))
                {
                    errors.Add($"TraitTable '{trait.Id}': effect는 speed · tip · idle · wage, value > 0, 글 trait_<id> · icon이 있어야 한다.");
                }
            }
        }

        private static HashSet<string> Ids<T>(TableSet tables) where T : Table<string>
        {
            HashSet<string> ids = new HashSet<string>();

            foreach (T row in tables.GetAll<T>())
            {
                ids.Add(row.Id);
            }

            return ids;
        }
    }
}
