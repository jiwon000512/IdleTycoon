using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace ZooTycoon.Core
{
    public enum FruitOrder { Waiting, Apple, Berry, Tart, Balanced, Sweet, Packed, Sold }
    public enum BranchState { Waiting, Carried, Grafted }

    public sealed class VillageArea : WombatArea
    {
        public const string k_Id = "village";
        public const string k_Hill = "hill";
        public const int k_Lots = 3;
        private readonly bool m_hill;

        public Village Village { get; }
        public override string Id => m_hill ? k_Hill : k_Id;
        private readonly BurrowShape.Result m_lane;
        private readonly BurrowNav m_nav;
        private readonly Lazy<(BurrowShape.Result ground, BurrowNav nav)> m_orchard;
        public bool HasOrchard => m_hill && Village.Connected && Village.Orchard != OrchardStage.Closed;
        public BurrowShape.Result Ground => HasOrchard ? m_orchard.Value.ground : m_lane;
        public BurrowNav Nav => HasOrchard ? m_orchard.Value.nav : m_nav;
        public Vector2 FruitTree => m_hill ? new Vector2(-1.72f, -9.36f) : new Vector2(1.52f, -5.64f);
        public BranchState Branch { get; internal set; }
        public FruitOrder Order { get; internal set; }
        public Vector2 FruitStand => FruitTree + new Vector2(m_hill ? 0.16f : 0.12f, -0.63f);
        public Vector2 Stump => new Vector2(0.96f, -16.58f);
        public Vector2 Glasshouse => new Vector2(-0.64f, -19.32f);
        public Vector2 Bend => new Vector2(0.63f, -13.08f);
        public IReadOnlyList<Vector2> StoneWall { get; } = Array.Empty<Vector2>();
        public Vector2 Gate => new Vector2(0f, -2.2f);
        public Vector2 Tunnel => new Vector2(0f, -12.35f);
        public Vector2 Bench => m_hill ? new Vector2(1.74f, -7.14f) : new Vector2(-1.82f, -6.96f);
        public Vector2 Spring => new Vector2(-1f, -12.47f);
        public IReadOnlyList<Vector2> Pines { get; }
        public IReadOnlyList<HomeInteractable> Sites { get; }

        protected override BurrowNav WombatNav => Nav;
        protected override Vector2 Entrance => Gate;
        protected override BurrowShape.Result Shape => Ground;
        public override IReadOnlyList<IPlacedKind> ShopKinds => Array.Empty<IPlacedKind>();
        protected override IEnumerable<IPlaced> PlacedThings => Array.Empty<IPlaced>();

        internal VillageArea(Village village, BakeryArea bakery, bool hill)
            : base(bakery.Tables, bakery.Random, bakery.Wombat, bakery.Bus)
        {
            Village = village;
            m_hill = hill;
            // 굴길까지 한 줄 더 둬서 앞집의 선물과 다음 집 이름표 사이에 마당을 낸다.
            var metrics = new CellMetrics(Tables);
            List<Cell> lane = BurrowGrid.Columns(2, 6).ToList();
            if (bakery.WideLayout)
            {
                // 계단과 굴길은 그대로 두고, 집이 놓이는 구간만 좌우로 넓힌다.
                for (int row = 1; row <= 4; row++)
                {
                    lane.Add(new Cell(-2, row));
                    lane.Add(new Cell(1, row));
                }
            }
            m_lane = metrics.Build(lane);
            List<NavRect> walls = new List<NavRect>();
            List<HomeInteractable> sites = new List<HomeInteractable>();
            InteractableTable table = Tables.Get<InteractableTable>(HomeInteractable.k_Id);
            for (int i = 0; i < k_Lots; i++)
            {
                float x = (i == 1 ? 1.69f : -1.58f) * (hill ? -1f : 1f);
                if (bakery.WideLayout)
                {
                    x += Math.Sign(x) * metrics.CellWidth;
                }
                float y = -4.42f - 2.94f * i - (hill && i == 1 ? 0.25f : 0f);
                // 좁은 골목에서는 지붕과 매대 사이, 손님과 현관 사이에 마당을 둔다.
                if (!bakery.WideLayout)
                {
                    if (i == 1) y = hill ? -6.69f : -8.56f;
                    if (hill && i == 2) y = -11.62f;
                }
                sites.Add(new HomeInteractable(table, this, new Vector2(x, y), hill ? i + k_Lots : i));
                walls.Add(new NavRect(x - 0.97f, y + 0.12f, x + 0.97f, y + 0.81f));
            }

            Vector2 book = new Vector2(hill ? -1.69f : 1.74f, -3.96f);
            sites.Add(new HomeInteractable(table, this, book, HomeInteractable.k_Book));
            walls.Add(new NavRect(book.X - 0.26f, book.Y, book.X + 0.26f, book.Y + 0.23f));
            walls.Add(new NavRect(Bench.X - 0.55f, Bench.Y, Bench.X + 0.55f, Bench.Y + 0.32f));
            Pines = hill ? new[]
            {
                new Vector2(-2.74f, -3.32f), new Vector2(2.68f, -7.28f),
                new Vector2(-2.74f, -11.54f), new Vector2(-1.96f, -11.76f),
                new Vector2(2.59f, -13.11f),
            } : Array.Empty<Vector2>();
            foreach (Vector2 tree in Pines)
            {
                walls.Add(new NavRect(tree.X - 0.16f, tree.Y, tree.X + 0.16f, tree.Y + 0.24f));
            }

            if (hill)
            {
                walls.Add(new NavRect(Spring.X - 0.59f, Spring.Y, Spring.X + 0.59f, Spring.Y + 0.58f));
            }
            else
            {
                sites.Add(new HomeInteractable(table, this, Tunnel, HomeInteractable.k_Tunnel));
                Placed.Add(new PassageInteractable(Tables.Get<InteractableTable>(PassageInteractable.k_Door), this, Tunnel, k_Hill, true)
                {
                    Gate = () => Village.Connected,
                });
            }

            Sites = sites;
            Placed.AddRange(sites);
            Placed.Add(new PassageInteractable(Tables.Get<InteractableTable>(PassageInteractable.k_Exit), this, Gate, hill ? k_Id : PlazaArea.k_Id));
            walls.Add(new NavRect(FruitTree.X - 0.22f, FruitTree.Y, FruitTree.X + 0.22f, FruitTree.Y + 0.24f));
            m_nav = new BurrowNav(m_lane, walls);
            if (!hill) return;

            StoneWall = new[]
            {
                new Vector2(-2.48f, -13.57f), new Vector2(-1.36f, -13.63f),
                new Vector2(2.58f, -14.26f), new Vector2(1.46f, -14.47f),
                new Vector2(-2.47f, -15.36f), new Vector2(-1.35f, -15.18f),
            };
            // 마감 뒤 처음 산에 갈 때만 샘터 뒤의 땅과 길찾기 격자를 만든다.
            m_orchard = new Lazy<(BurrowShape.Result, BurrowNav)>(() =>
            {
                for (int row = 6; row < 9; row++)
                {
                    lane.Add(new Cell(-1, row));
                    lane.Add(new Cell(0, row));
                }
                foreach (Vector2 stone in StoneWall)
                    walls.Add(new NavRect(stone.X - 0.53f, stone.Y, stone.X + 0.53f, stone.Y + 0.18f));
                walls.Add(new NavRect(Stump.X - 0.37f, Stump.Y, Stump.X + 0.37f, Stump.Y + 0.24f));
                walls.Add(new NavRect(Glasshouse.X - 1.26f, Glasshouse.Y, Glasshouse.X + 1.26f, Glasshouse.Y + 0.72f));
                BurrowShape.Result ground = metrics.Build(lane);
                return (ground, new BurrowNav(ground, walls));
            });
        }

        protected override Vector2 EntranceFrom(WombatArea from) =>
            from is RoomArea room ? room.Outside : from.Id == k_Hill ? Tunnel : Gate;
        internal override bool IsPassage(Vector2 p) => p == Gate || p == Tunnel;
        protected override bool CanPoopAt(Vector2 at) => false;
        protected override void OnPoopsChanged() { }
        protected override IPlacedKind KindOf(string kindId) => null;
        protected override IPlaced Create(IPlacedKind kind, Vector2 at) => throw new NotSupportedException();
        protected override void Destroy(IPlaced thing) => throw new NotSupportedException();
        protected override void OnPlacementChanged() { }
    }

    public sealed class HomeInteractable : Interactable
    {
        public const string k_Id = "homestead";
        public const string k_Wish = "wish";
        public const string k_Visit = "visit";
        public const int k_Book = -1;
        public const int k_Tunnel = -2;
        public int Index { get; }
        public Vector2 Position { get; }
        public Village Village => ((VillageArea)Area).Village;
        public Resident Owner => Index >= 0 && Index < Village.Count ? Village.Residents[Index] : null;
        public bool Available => Index != k_Tunnel || !Village.Connected;

        internal HomeInteractable(InteractableTable table, VillageArea area, Vector2 position, int index) : base(table, area)
        {
            Index = index;
            Position = position;
        }

        public override int TargetPriority => Index == k_Tunnel ? -1 : 0;
        public override float DistanceTo(Vector2 p) => Available ? Vector2.Distance(p, Position) : float.MaxValue;
        public override Vector2? GuidePoint(Vector2 from) => Position - new Vector2(0f, 0.45f);
    }

    public static partial class ActionFactory
    {
        private sealed class Settle : SheetAction
        {
            public Settle(ActionTable table) : base(table) { }
            public override bool Accepts(Interactable target) => target is HomeInteractable || target is FurnitureInteractable;

            public override IReadOnlyList<SheetOption> Options(Worker worker, Interactable target)
            {
                if (target is FurnitureInteractable spot)
                {
                    return spot.Options(worker);
                }

                HomeInteractable home = (HomeInteractable)target;
                Village village = home.Village;
                List<SheetOption> options = new List<SheetOption>();
                if (home.Index == HomeInteractable.k_Book)
                {
                    foreach (Resident neighbor in village.Roster)
                    {
                        options.Add(new SheetOption(neighbor.Id, village.Find(neighbor.Id) != null ? SheetOptionState.Enabled : SheetOptionState.Locked));
                    }
                }
                else if (home.Index == HomeInteractable.k_Tunnel)
                {
                    double price = village.Config.TunnelCost;
                    options.Add(new SheetOption(null, village.Count >= VillageArea.k_Lots && !village.Connected
                        ? SheetOption.Afford(worker, price) : SheetOptionState.Locked, price));
                }
                else if (home.Owner != null)
                {
                    int level = home.Owner.Level;
                    bool max = level >= village.Config.Improvements.Count;
                    double price = max ? 0d : village.Config.Improvements[level];
                    options.Add(new SheetOption(null, max ? SheetOptionState.Max : SheetOption.Afford(worker, price), price, level));
                    if (village.WishesOpen)
                    {
                        Resident owner = home.Owner;
                        options.Add(new SheetOption(HomeInteractable.k_Wish, owner.WishGranted
                            ? SheetOptionState.Max : SheetOption.Afford(worker, owner.WishCost), owner.WishCost));
                    }

                    options.Add(new SheetOption(HomeInteractable.k_Visit, SheetOptionState.Enabled));
                }
                else if (village.Count == home.Index)
                {
                    double price = village.Config.Lots[home.Index].Cost;
                    foreach (Resident neighbor in village.Waiting)
                    {
                        options.Add(new SheetOption(neighbor.Id, village.Ready(home.Index) ? SheetOption.Afford(worker, price) : SheetOptionState.Locked, price));
                    }
                }

                return options;
            }

            public override bool TryChoose(Worker worker, Interactable target, string option)
            {
                if (target is FurnitureInteractable spot)
                {
                    return spot.TryFurnish(worker, option);
                }

                if (!(target is HomeInteractable home) || !home.Available || !home.Area.WombatPresent
                    || worker != home.Area.Wombat.Worker || !home.Area.IsInRange(home))
                {
                    return false;
                }

                if (home.Index == HomeInteractable.k_Tunnel)
                {
                    return option == null && home.Village.TryConnect();
                }

                if (home.Index == HomeInteractable.k_Book)
                {
                    return false;
                }

                if (option == HomeInteractable.k_Visit)
                {
                    return home.Village.Room.TryEnter(home);
                }

                if (option == HomeInteractable.k_Wish)
                {
                    return home.Village.TryGrantWish(home.Index);
                }

                return option == null ? home.Village.TryImprove(home.Index) : home.Village.TryMoveIn(home.Index, option);
            }
        }
    }
}
