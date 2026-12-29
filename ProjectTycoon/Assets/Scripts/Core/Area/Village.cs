using System;
using System.Collections.Generic;
using System.Linq;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    // 입주 순서가 곧 집 번호다. 고르지 않은 이웃은 대기 명단에 남는다.
    public sealed class Resident
    {
        private readonly Village m_village;

        public string Id { get; }
        public string Name { get; }
        public VisitorTable Look { get; }
        public int Skill { get; internal set; }
        public TraitTable Trait { get; }
        public string Favorite { get; }
        public string FavoriteFurniture { get; }
        internal Dictionary<string, int> Furniture { get; } = new Dictionary<string, int>();
        public bool Owns(string id) => Furniture.ContainsKey(id);
        public bool Displays(string id) => Furniture.TryGetValue(id, out int spot) && spot >= 0;
        public string WishSprite { get; }
        public double WishCost { get; }
        public bool WishGranted { get; internal set; }
        public bool HasSapling { get; internal set; }
        public StoryStage Story { get; internal set; }
        public int Level { get; internal set; }
        public int Bonus => Level * m_village.Config.SkillStep;
        public bool IsShopping { get; internal set; }
        public bool OnStage { get; internal set; }
        public bool IsWorking => m_village.Job(Id) != null;

        internal Resident(Village village, TableSet tables, NeighborData row)
        {
            m_village = village;
            Id = row.Id;
            Name = tables.Text(row.Id);
            Look = tables.Get<VisitorTable>(row.Look);
            Skill = row.Skill;
            Trait = tables.Get<TraitTable>(row.Trait);
            Favorite = row.Favorite;
            FavoriteFurniture = row.FavoriteFurniture;
            WishSprite = row.WishSprite;
            WishCost = row.WishCost;
        }
    }

    public enum OrchardStage { Closed, Trail, BrookKnot, PineKnot, Branch, Sunlit }

    public sealed class Village
    {
        private readonly Mall m_mall;
        private readonly List<Resident> m_roster;
        private readonly List<Resident> m_residents = new List<Resident>();
        private readonly ZooState m_wallet;

        public VillageTable Config { get; }
        public NeighborStories Stories => m_mall.Stories;
        public VillageArea First { get; }
        public VillageArea Second { get; }
        public RoomArea Room { get; }
        public bool Enabled { get; internal set; }
        public bool Open => Enabled && (Count > 0 || m_mall.ClerksOpen);
        public bool Connected { get; private set; }
        private OrchardStage m_orchard;
        public OrchardStage Orchard
        {
            get => m_orchard == OrchardStage.Closed && m_mall.Restaurant.Meal == MealMemory.Shared
                ? OrchardStage.Trail : m_orchard;
            internal set => m_orchard = value;
        }

        // 예전 저장은 횟집을 열었다면 아직 굴길을 파지 않았어도 길을 기억한다.
        internal void RestoreOrchard(VillageSave data)
        {
            OrchardStage stage = data?.Orchard ?? OrchardStage.Trail;
            Orchard = RestaurantOpen && stage >= OrchardStage.Closed && stage <= OrchardStage.Sunlit
                ? stage : OrchardStage.Closed;
            First.Branch = RestoreBranch(data?.BrookBranch ?? BranchState.Waiting);
            Second.Branch = RestoreBranch(data?.PineBranch ?? BranchState.Waiting);
            First.Order = RestoreOrder(First, data?.BrookOrder ?? FruitOrder.Waiting);
            Second.Order = RestoreOrder(Second, data?.PineOrder ?? FruitOrder.Waiting);
            Cafe = CafeStage.Waiting;
            SaplingsShared = false;
            if (!ShareReady)
            {
                foreach (Resident resident in m_residents) resident.HasSapling = false;
                return;
            }
            SaplingsShared = NextRecipient == null;
            if (SaplingsShared && data != null && data.Cafe >= CafeStage.Waiting && data.Cafe <= CafeStage.Reserved)
                Cafe = data.Cafe;
            Resident moss = Find(NeighborStories.k_Moss);
            if (moss != null) moss.HasSapling = SaplingsShared;
        }

        private FruitOrder RestoreOrder(VillageArea street, FruitOrder order)
        {
            if (street.Branch != BranchState.Grafted) return FruitOrder.Waiting;
            if (order == FruitOrder.Packed || order == FruitOrder.Sold) return order;
            if (street == First && (order == FruitOrder.Apple || order == FruitOrder.Berry)) return order;
            if (street == Second && (order == FruitOrder.Tart || order == FruitOrder.Balanced || order == FruitOrder.Sweet)) return order;
            return FruitOrder.Waiting;
        }

        internal void SellFruit(VillageArea street)
        {
            // 코인 알림을 받는 쪽이 저장해도 이미 끝난 주문이다.
            street.Order = FruitOrder.Sold;
            Rewards.Grant(m_wallet, m_mall.Bakery.Bus, Config.FirstFruitPrice, new Dictionary<string, int>());
        }

        private BranchState RestoreBranch(BranchState state) =>
            Orchard == OrchardStage.Sunlit && (state == BranchState.Carried || state == BranchState.Grafted)
                ? state : BranchState.Waiting;

        public CafeStage Cafe { get; internal set; }
        public bool SaplingsShared { get; private set; }
        public bool ShareReady => Connected && !SaplingsShared
            && First.Order == FruitOrder.Sold && Second.Order == FruitOrder.Sold;
        internal Resident NextRecipient => m_residents.Find(r => !r.HasSapling && r.Id != NeighborStories.k_Moss);
        internal bool FirstGift => !m_residents.Exists(r => r.HasSapling);

        internal void GiveSapling(Resident resident)
        {
            resident.HasSapling = true;
            if (NextRecipient != null) return;
            SaplingsShared = true;
            Resident moss = Find(NeighborStories.k_Moss);
            if (moss != null) moss.HasSapling = true;
        }

        public int DecorCount => Math.Min(Config.DecorLimit, m_mall.Plaza.Decor.Count);
        public IReadOnlyList<Resident> Residents => m_residents;
        public IReadOnlyList<Resident> Roster => m_roster;
        public int Count => m_residents.Count;
        public bool WishesOpen => Count == Config.Lots.Count;
        public int GrantedCount => m_residents.Count(resident => resident.WishGranted);
        public int TotalUpgrades => m_residents.Sum(r => r.Level);
        public IEnumerable<Resident> Waiting => m_roster.Where(r => !m_residents.Contains(r)).Take(VillageArea.k_Lots);
        public int Stars => m_wallet.Stars.Count(BakeryArea.k_Id);
        public bool RestaurantOpen => m_mall.Restaurant.GateOpen;
        internal bool FishingOpen => m_mall.Plaza.Grid.Contains(m_mall.Plaza.Layout.DoorTo(FishingArea.k_Id).Cell);

        internal Village(Mall mall)
        {
            m_mall = mall;
            m_wallet = mall.Bakery.Wallet;
            TableSet tables = mall.Bakery.Tables;
            Config = tables.Get<VillageTable>(VillageTable.k_Main);
            m_roster = Config.Neighbors.Select(row => new Resident(this, tables, row)).ToList();
            First = new VillageArea(this, mall.Bakery, false);
            Second = new VillageArea(this, mall.Bakery, true);
            Room = new RoomArea(this, mall.Bakery);
        }

        public Resident Find(string id)
        {
            foreach (Resident resident in m_residents)
                if (resident.Id == id) return resident;
            return null;
        }

        public Clerk Job(string id)
        {
            for (int i = 0; i < m_mall.Areas.Count; i++)
            {
                IReadOnlyList<Clerk> clerks = m_mall.Areas[i].Clerks;
                for (int j = 0; j < clerks.Count; j++)
                {
                    if (clerks[j].ResidentId == id)
                    {
                        return clerks[j];
                    }
                }
            }

            return null;
        }

        public bool Ready(int index)
        {
            if (!Open || index != Count || index >= Config.Lots.Count || index >= VillageArea.k_Lots && !Connected)
            {
                return false;
            }

            LotData lot = Config.Lots[index];
            return Stars >= lot.Stars && (!lot.Restaurant || RestaurantOpen);
        }

        public bool TryMoveIn(int index, string id)
        {
            if (!Ready(index))
            {
                return false;
            }

            Resident resident = Waiting.FirstOrDefault(r => r.Id == id);
            if (resident == null || !m_wallet.TrySpendCoins(Config.Lots[index].Cost))
            {
                return false;
            }

            resident.HasSapling = SaplingsShared;
            m_residents.Add(resident);
            m_mall.Stories.MovedIn(resident);
            m_mall.Guide.Stop();
            m_mall.Bakery.Bus.Publish(new Events.QuestChanged(m_mall.Quests));
            return true;
        }

        public bool TryImprove(int index)
        {
            if (index < 0 || index >= Count)
            {
                return false;
            }

            Resident resident = Residents[index];
            if (resident.Level >= Config.Improvements.Count || !m_wallet.TrySpendCoins(Config.Improvements[resident.Level]))
            {
                return false;
            }

            resident.Level++;
            return true;
        }

        public bool TryGrantWish(int index)
        {
            if (!WishesOpen || index < 0 || index >= Count)
            {
                return false;
            }

            Resident resident = Residents[index];
            if (resident.WishGranted || !m_wallet.TrySpendCoins(resident.WishCost))
            {
                return false;
            }

            resident.WishGranted = true;
            return true;
        }

        public bool TryConnect()
        {
            if (Connected || Count < VillageArea.k_Lots || !m_wallet.TrySpendCoins(Config.TunnelCost))
            {
                return false;
            }

            Connected = true;
            m_mall.Guide.Stop();
            return true;
        }

        internal void Restore(VillageSave save)
        {
            // StartNew로 시작한 게임은 구버전 저장에서도 입주를 연다. 단독 가게에서 쓰던 고용 방식은 그대로 둔다.
            Enabled = Enabled || save?.Enabled == true || save?.Homes?.Count > 0;
            m_residents.Clear();
            foreach (Resident resident in m_roster)
            {
                resident.Level = 0;
                resident.WishGranted = false;
                resident.HasSapling = false;
                resident.Story = StoryStage.First;
                resident.Furniture.Clear();
                resident.IsShopping = false;
            }

            if (save?.Homes != null)
            {
                foreach (HomeSave home in save.Homes)
                {
                    Resident resident = m_roster.Find(r => r.Id == home?.ResidentId);
                    if (resident != null && !m_residents.Contains(resident))
                    {
                        resident.Level = Math.Clamp(home.Level, 0, Config.Improvements.Count);
                        resident.WishGranted = home.WishGranted;
                        resident.HasSapling = home.HasSapling;
                        resident.Story = NeighborStories.RestoredStage(resident.Id, home.Story);
                        foreach (FurnitureData piece in Config.Furniture)
                        {
                            if (home.Furniture != null && home.Furniture.TryGetValue(piece.Id, out int spot))
                            {
                                resident.Furniture[piece.Id] = spot >= 0 && spot < RoomArea.k_Spots && !resident.Furniture.ContainsValue(spot)
                                    ? spot : RoomArea.k_Stored;
                            }
                        }
                        resident.Skill = Math.Clamp(home.Skill, resident.Skill, 100);
                        m_residents.Add(resident);
                    }
                }
            }

            Connected = Count > VillageArea.k_Lots || Count == VillageArea.k_Lots && save?.Connected == true;
        }
    }
}
