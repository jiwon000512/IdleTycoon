using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    // 설계 43: 게임 전체 ↔ 저장 모양. 불러오기는 새 게임을 평소처럼 만든 뒤 그 위에 덮는다(값을 치르거나 난수를 굴리는 길은 쓰지 않는다).
    // 표에서 사라진 id(빵 · 사물 · 유물 · 외형)는 건너뛴다. 웜뱃은 늘 빵집 첫 계산대 뒤에서 시작한다
    public static class GameSave
    {
        public const int k_Version = 1;

        public static SaveData Capture(ZooState state, Mall mall)
        {
            SaveData data = new SaveData
            {
                Coins = state.Coins,
                Items = new Dictionary<string, int>(state.Items),
                Blessing = state.Blessing.Active?.Id,
                BlessingLeft = state.Blessing.Remaining,
                BlessingCooldown = state.Blessing.Cooldown,
                Relics = new Dictionary<string, int>(state.Relics.AllStars),
                RelicSlots = state.Relics.Slots.Select(relic => relic?.Id).ToList(),
                RelicSales = state.Relics.Sales,
                Stars = new Dictionary<string, int>(state.Stars.Counts),
                UntilPayday = mall.Payroll.UntilPayday,
                OfflineOrderProgress = mall.OfflineOrderProgress,
                OfflineDishProgress = mall.OfflineDishProgress,
                OfflineElapsed = mall.Shift.Elapsed,
                OfflineFirstPayday = mall.Shift.FirstPayday,
                OfflineUnpaid = mall.Shift.Unpaid,
                HeldBread = mall.Wombat.Worker.Hands.StoredBread?.Id,
                HeldCount = mall.Wombat.Worker.Hands.StoredCount,
                QuestId = mall.Quests.Current?.Id,
                QuestRevealed = mall.Quests.Revealed,
                Area = mall.Active.Id,
                Village = new VillageSave
                {
                    Visiting = (mall.Active as RoomArea)?.Owner?.Id,
                    Homes = mall.Village.Residents.Select(r => new HomeSave
                    {
                        ResidentId = r.Id,
                        Skill = r.Skill,
                        Level = r.Level,
                        WishGranted = r.WishGranted,
                        HasSapling = r.HasSapling,
                        Story = r.Story,
                        Furniture = new Dictionary<string, int>(r.Furniture),
                    }).ToList(),
                    Enabled = mall.Village.Enabled,
                    Connected = mall.Village.Connected,
                    StoriesOpen = mall.Stories.Open,
                    GuestCloudStory = mall.Village.Find(NeighborStories.k_Cloud) == null ? mall.Stories.Cloud.Story : StoryStage.First,
                    DewInvited = mall.Stories.DewInvited,
                    ReadLesson = mall.Stories.ReadLesson,
                    DewMeal = mall.Restaurant.Meal,
                    Orchard = mall.Village.Orchard,
                    BrookBranch = mall.Village.First.Branch,
                    PineBranch = mall.Village.Second.Branch,
                    BrookOrder = mall.Village.First.Order,
                    PineOrder = mall.Village.Second.Order,
                    Cafe = mall.Village.Cafe,
                    BakeryChapter = mall.Chapter.Capture(),
                    TrackedStory = mall.Stories.Tracked?.Id,
                    SupperBread = mall.Stories.Bread,
                    SupperSeen = mall.Stories.SupperSeen,
                    DeliveryElapsed = mall.Delivery.Elapsed,
                    Shipped = mall.Delivery.Shipped,
                    Revenue = mall.Delivery.Revenue,
                },
                Mail = new MailSave { Arrived = mall.Mailbox.Letters.Select(letter => letter.Key).ToList(), Read = mall.Mailbox.Letters.Where(mall.Mailbox.IsRead).Select(letter => letter.Key).ToList() },
                Requests = mall.Requests.Pending.Select(r => new RequestSave { Area = r.Clerk.Home.Id, Clerk = r.Clerk.Index, Kind = r.Kind, Left = r.Left, LevelAt = r.LevelAt }).ToList(),
                QuestIndex = mall.Quests.Index,
                QuestProgress = mall.Quests.Progress,
                Missions = mall.Missions.Day == null ? null : new MissionsSave
                {
                    Day = mall.Missions.Day,
                    List = mall.Missions.Missions.Select(m => new MissionSave { Id = m.Row.Id, Progress = m.Progress, Claimed = m.Claimed }).ToList(),
                    Points = mall.Missions.Points,
                    Opened = mall.Missions.Opened.ToList(),
                },
            };

            // 마감 중 보존한 주문만 이어간다. 그 밖의 미결제 물고기는 기존대로 창고에 돌린다.
            foreach (RestaurantVisitor order in mall.Restaurant.Visitors)
            {
                var guest = mall.Restaurant.Remember(order);
                if (guest != null)
                {
                    (data.Village.ClosingGuests ??= new List<ClosingGuestSave>()).Add(guest);
                }
                else if (order.FishTaken && !order.Paid)
                {
                    string fish = order.Dish.Fish;
                    data.Items[fish] = data.Items.TryGetValue(fish, out int count) ? count + 1 : 1;
                }
            }

            foreach (WombatArea area in mall.Areas)
            {
                data.Areas.Add(CaptureArea(area));
            }

            return data;
        }

        public static void Apply(SaveData data, ZooState state, Mall mall, TableSet tables)
        {
            // 설계 59: 새 게임(광장)에 덮어쓸 수도 있으니 먼저 빵집으로(곳 저장은 빵집에 웜뱃이 있다고 전제). 옛 저장은 빵집 문 열림
            mall.Start(BakeryArea.k_Id);
            mall.Bakery.RestoreGate(data.Mail == null || data.Areas.FirstOrDefault(a => a.Id == BakeryArea.k_Id)?.Open != false);
            state.Restore(data.Coins, data.Items);
            state.Blessing.Restore(Find<BlessingTable>(tables, data.Blessing), data.BlessingLeft, data.BlessingCooldown);
            state.Relics.Restore(data.Relics.Where(pair => Find<RelicTable>(tables, pair.Key) != null).ToDictionary(pair => pair.Key, pair => pair.Value),
                data.RelicSlots.Select(id => Find<RelicTable>(tables, id)).ToList(), data.RelicSales);
            state.Stars.Restore(data.Stars);
            mall.Wombat.Worker.Hands.RestoreBread(Find<BreadTable>(tables, data.HeldBread), data.HeldCount);
            mall.Payroll.UntilPayday = data.UntilPayday;
            mall.OfflineOrderProgress = data.OfflineOrderProgress >= 0d && data.OfflineOrderProgress < 1d ? data.OfflineOrderProgress : 0d;
            mall.OfflineDishProgress = data.OfflineDishProgress >= 0d && data.OfflineDishProgress < 1d ? data.OfflineDishProgress : 0d;
            mall.Shift.Begin(data.OfflineElapsed, tables.Get<ConfigTable>(ConfigTable.k_OfflineMaxSeconds).Value,
                data.OfflineFirstPayday, data.OfflineUnpaid);
            mall.Village.Restore(data.Village);
            mall.Delivery.Elapsed = Math.Clamp(data.Village?.DeliveryElapsed ?? 0d, 0d, mall.Village.Config.DeliverySeconds);
            mall.Delivery.Shipped = Math.Max(0, data.Village?.Shipped ?? 0);
            mall.Delivery.Revenue = Math.Max(0d, data.Village?.Revenue ?? 0d);

            foreach (AreaSave save in data.Areas)
            {
                WombatArea area = mall.Areas.FirstOrDefault(a => a.Id == save.Id);

                if (area != null)
                {
                    ApplyArea(save, area, tables);
                }
            }

            mall.Bakery.PlaceWombatHome();
            mall.SyncDigging();
            mall.Restaurant.RestoreMeal(data.Village?.DewMeal ?? MealMemory.None);
            mall.Village.RestoreOrchard(data.Village);
            // 걸음 변경이 편지를 보내기 전에 읽은 편지부터 복원한다.
            mall.Mailbox.Restore(data.Mail?.Arrived ?? new List<string>(), data.Mail?.Read ?? new List<string>());
            mall.Chapter.Restore(data.Village?.BakeryChapter);
            mall.Quests.Restore(data.QuestId, data.QuestIndex, data.QuestProgress, data.QuestRevealed);
            mall.Requests.Restore(data.Requests ?? new List<RequestSave>());


            // 설계 59: 새 모양 저장이면 있던 곳으로(옛 저장은 빵집에서)
            if (data.Mail != null)
            {
                string area = data.Area ?? BakeryArea.k_Id;
                bool locked = area == mall.Village.First.Id && !mall.Village.Open || area == mall.Village.Second.Id && !mall.Village.Connected;
                if (area == MillArea.k_Id) locked = !mall.Chapter.MillOpen;
                if (area == RoomArea.k_Id)
                {
                    locked = !mall.Village.Room.Prepare(mall.Village.Find(data.Village?.Visiting));
                }

                mall.Start(locked ? PlazaArea.k_Id : area);
            }

            mall.Stories.Restore(data.Village);
            if (mall.Chapter.Enabled && mall.Stories.InvitationPending)
            {
                mall.Start(PlazaArea.k_Id);
                mall.Wombat.Mover.Place(mall.Stories.InvitationPoint);
            }
            else if (mall.Active == mall.Mill && mall.Chapter.Done("dock") && !mall.Chapter.Done("land"))
            {
                mall.Wombat.Mover.Place(MillArea.Quay);
            }
            if (data.Village?.ClosingGuests != null && mall.Restaurant.Visitors.Count == 0)
                foreach (ClosingGuestSave guest in data.Village.ClosingGuests)
                    mall.Restaurant.RestoreGuest(guest, Find<VisitorTable>(tables, guest?.Look), Find<DishTable>(tables, guest?.Dish));
            if (data.Missions != null)
            {
                mall.Missions.Restore(data.Missions.Day, data.Missions.List.Select(m => (m.Id, m.Progress, m.Claimed)), data.Missions.Points, data.Missions.Opened);
            }
        }

        private static AreaSave CaptureArea(WombatArea area)
        {
            AreaSave save = new AreaSave
            {
                Id = area.Id,
                Restored = area.Restored,
                LeadResidentId = area.ShiftLead?.ResidentId,
                LeadWorkSeconds = area.LeadWorkSeconds,
                Stored = new Dictionary<string, int>(area.Stored),
                Upgrades = new Dictionary<string, int>(area.UpgradeLevels),
            };
            List<IPlaced> things = area.SavedThings();

            foreach (IPlaced thing in things)
            {
                ThingSave t = new ThingSave { Kind = thing.Kind.Id, X = thing.Position.X, Y = thing.Position.Y };

                switch (thing)
                {
                    case ShelfInteractable shelf:
                        t.Bread = shelf.Bread?.Id;
                        t.Stock = shelf.Stock;
                        break;
                    case OvenInteractable oven:
                        t.Bread = oven.Bread?.Id;
                        t.LastBread = oven.LastBread?.Id;
                        t.Remaining = oven.Remaining;
                        t.Ready = oven.Ready;
                        break;
                    case TankInteractable tank when tank.Stock > 0:
                        t.Fish = tank.Restaurant.Dishes.Where(dish => tank.CountOf(dish) > 0).ToDictionary(dish => dish.Id, tank.CountOf);
                        break;
                }

                save.Things.Add(t);
            }

            foreach (Clerk clerk in area.Clerks)
            {
                save.Clerks.Add(new ClerkSave
                {
                    Thing = things.IndexOf((IPlaced)clerk.Thing),
                    Name = clerk.Name,
                    ResidentId = clerk.ResidentId,
                    Skill = clerk.BaseSkill,
                    Wage = clerk.Wage,
                    Look = clerk.Look.Id,
                    Product = clerk.Product,
                    CarriedBread = clerk.Worker.Hands.Bread?.Id,
                    CarriedCount = clerk.Worker.Hands.Count,
                    AnglerProgress = clerk.AnglerProgress,
                    OfflineWait = clerk.OfflineWait,
                    Trait = clerk.Trait?.Id,
                    Mood = clerk.Mood,
                });
            }

            foreach (Candidate candidate in area.WaitingCandidates)
            {
                save.Candidates.Add(new CandidateSave { Name = candidate.Name, Skill = candidate.Skill, Look = candidate.Look.Id, Trait = candidate.Trait?.Id });
            }

            switch (area)
            {
                case BakeryArea bakery:
                    save.Open = bakery.GateOpen;
                    save.Cells = CaptureCells(bakery.Grid);
                    save.Unlocked = bakery.UnlockedBreads.Select(bread => bread.Id).ToList();
                    save.EvaluationCooldown = bakery.Evaluation.Cooldown;
                    break;
                case FarmArea farm:
                    save.Open = farm.IsOpen;
                    save.Cells = CaptureCells(farm.Grid);
                    save.Unlocked = farm.UnlockedCrops.Select(crop => crop.Id).ToList();

                    foreach (PlotInteractable plot in farm.Plots)
                    {
                        save.Plots.Add(new PlotSave
                        {
                            Col = plot.Cell.Col,
                            Row = plot.Cell.Row,
                            Tilled = plot.IsTilled,
                            Crop = plot.Crop?.Id,
                            Remaining = plot.Remaining,
                            Fertilized = plot.IsFertilized,
                        });
                    }

                    break;
                case PlazaArea plaza:
                    save.Cells = CaptureCells(plaza.Grid);
                    save.MerchantUntil = plaza.Merchant.UntilNext;
                    save.DamHits = plaza.Dam?.Hits ?? 0;
                    save.FromJetty = plaza.FromJetty;
                    break;
                case RestaurantArea restaurant:
                    save.Open = restaurant.IsOpen;
                    save.EvaluationCooldown = restaurant.Evaluation.Cooldown;
                    save.Cells = CaptureCells(restaurant.Grid);
                    break;
                case FishingArea fishing:
                    save.Fishing = new FishingSave
                    {
                        Log = new Dictionary<string, FishRecord>(fishing.Log),
                        Reached = fishing.Reached.ToList(),
                        Seats = fishing.Seats.Where(seat => seat.Placed).Select(seat => new[] { seat.Island.Index, seat.Index }).ToList(),
                    };
                    break;
            }

            return save;
        }

        // 칸 · 열린 것 → 업그레이드 → 배치(진열대 용량이 업그레이드를 본다) → 사물 상태 → 점원 · 후보
        private static void ApplyArea(AreaSave save, WombatArea area, TableSet tables)
        {
            // 이 기록이 없는 예전 저장은 이미 연 가게와 농장의 모습을 유지한다.
            area.Restored = save.Restored ?? (area is BakeryArea oldBakery ? oldBakery.GateOpen : save.Open);
            switch (area)
            {
                case BakeryArea bakery:
                    bakery.Grid.RestoreShop(save.Cells.Select(c => new Cell(c[0], c[1])));

                    foreach (BreadTable bread in tables.GetAll<BreadTable>())
                    {
                        if (save.Unlocked.Contains(bread.Id) && !bakery.UnlockedBreads.Contains(bread))
                        {
                            bakery.UnlockBread(bread);
                        }
                    }

                    bakery.Evaluation.Cooldown = save.EvaluationCooldown;
                    break;
                case FarmArea farm:
                    if (save.Open && farm.Upper != null)
                    {
                        farm.RestoreOpen();
                    }

                    DigCells(farm.Grid, save.Cells);

                    // 연 작물은 층 공용 목록이라 1층에서만
                    foreach (CropTable crop in tables.GetAll<CropTable>())
                    {
                        if (farm.Upper == null && save.Unlocked.Contains(crop.Id) && !farm.UnlockedCrops.Contains(crop))
                        {
                            farm.UnlockCrop(crop);
                        }
                    }

                    foreach (PlotSave p in save.Plots)
                    {
                        PlotInteractable plot = farm.Plots.FirstOrDefault(each => each.Cell.Equals(new Cell(p.Col, p.Row)));
                        plot?.Restore(p.Tilled, Find<CropTable>(tables, p.Crop), p.Remaining, p.Fertilized);
                    }

                    break;
                case PlazaArea plaza:
                    DigCells(plaza.Grid, save.Cells);
                    plaza.RestoreDam(save.DamHits);
                    plaza.FromJetty = save.FromJetty && plaza.JettyOpen;
                    plaza.Merchant.Restore(save.MerchantUntil);
                    break;
                case RestaurantArea restaurant:
                    restaurant.Evaluation.Cooldown = save.EvaluationCooldown;
                    if (save.Open)
                    {
                        restaurant.RestoreOpen();
                    }

                    restaurant.Grid.RestoreShop(save.Cells.Select(c => new Cell(c[0], c[1])));
                    break;
                case FishingArea fishing when save.Fishing != null:
                    fishing.Restore(save.Fishing.Log.Where(pair => Find<FishTable>(tables, pair.Key) != null).ToDictionary(pair => pair.Key, pair => pair.Value));
                    fishing.RestoreIslands(save.Fishing.Reached, save.Fishing.Seats);
                    break;
            }

            area.RestoreUpgrades(save.Upgrades);
            List<IPlaced> placed = area.ShopKinds.Count > 0
                ? area.RestorePlacement(save.Things.Select(t => new KeyValuePair<string, Vector2>(t.Kind, new Vector2(t.X, t.Y))), save.Stored)
                : new List<IPlaced>();

            for (int i = 0; i < placed.Count; i++)
            {
                ThingSave t = save.Things[i];

                switch (placed[i])
                {
                    case ShelfInteractable shelf when Find<BreadTable>(tables, t.Bread) is BreadTable bread:
                        shelf.Put(bread, t.Stock);
                        break;
                    case OvenInteractable oven:
                        oven.Restore(Find<BreadTable>(tables, t.Bread), Find<BreadTable>(tables, t.LastBread), t.Remaining, t.Ready);
                        break;
                    case TankInteractable tank when t.Fish != null:
                        foreach (KeyValuePair<string, int> pair in t.Fish)
                        {
                            if (Find<DishTable>(tables, pair.Key) is DishTable dish)
                            {
                                tank.Restore(dish, pair.Value);
                            }
                        }

                        break;
                }
            }

            foreach (ClerkSave c in save.Clerks)
            {
                Interactable thing = c.Thing >= 0 ? (c.Thing < placed.Count ? placed[c.Thing] as Interactable : null) : area.FixedClerkSlot;
                VisitorTable look = Find<VisitorTable>(tables, c.Look);

                if (thing != null && look != null && area.CanStaff(thing) && area.ClerkOf(thing) == null)
                {
                    Resident resident = area.Wombat.Worker.Wallet.Village.Find(c.ResidentId);
                    if (resident == null || !resident.IsWorking)
                    {
                        area.RestoreClerk(new Candidate(c.Name, c.Skill, look, Find<TraitTable>(tables, c.Trait), resident?.Id),
                            thing, c.Wage, c.Product, c.Mood, Find<BreadTable>(tables, c.CarriedBread), c.CarriedCount, c.AnglerProgress);
                        if (thing is OvenInteractable && c.OfflineWait > 0d && area.ClerkOf(thing) is Clerk clerk)
                        {
                            double trip = tables.Get<ConfigTable>(ConfigTable.k_OfflineTripSeconds).Value;
                            clerk.OfflineWait = Math.Min(c.OfflineWait, trip + area.ClerkConfig.IdleSecondsMax);
                        }
                    }
                }
            }

            area.RestoreLead(save.LeadResidentId, save.LeadWorkSeconds);
            area.RestoreCandidates(save.Candidates
                .Where(c => Find<VisitorTable>(tables, c.Look) != null)
                .Select(c => new Candidate(c.Name, c.Skill, Find<VisitorTable>(tables, c.Look), Find<TraitTable>(tables, c.Trait))));
        }

        private static List<int[]> CaptureCells(BurrowGrid grid)
        {
            return grid.Cells.Select(cell => new[] { cell.Col, cell.Row }).ToList();
        }

        private static void DigCells(BurrowGrid grid, List<int[]> cells)
        {
            foreach (int[] c in cells)
            {
                Cell cell = new Cell(c[0], c[1]);

                if (!grid.Contains(cell))
                {
                    grid.Dig(cell);
                }
            }
        }

        private static T Find<T>(TableSet tables, string id) where T : Table<string>
        {
            return id == null ? null : tables.GetAll<T>().FirstOrDefault(row => row.Id == id);
        }
    }
}
