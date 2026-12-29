using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GameKit.Events;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    // 설계 47: 횟집. 사물(수조 · 도마 · 탁자 · 나가기 · 파기)을 조립하고 사물 사이(창고 → 수조 → 손님 → 도마 → 웜뱃 손 → 탁자)를 잇는다.
    // 배치 · 파기 · 똥은 빵집과 같은 공용 규칙. 문은 빵집 별 openStar부터 광장 문 앞에서 openCost로 연다(닫힌 동안 손님이 오지 않고 웜뱃도 못 들어간다).
    // 손님 목록 · 서는 자리 · 탁자 자리는 RestaurantArea.Visitors.cs
    public sealed partial class RestaurantArea : WombatArea, IShop, IGated
    {
        public const string k_Id = "restaurant";

        private readonly List<TankInteractable> m_tanks = new List<TankInteractable>();
        private readonly List<CuttingBoardInteractable> m_boards = new List<CuttingBoardInteractable>();
        private readonly List<DiningTableInteractable> m_tables = new List<DiningTableInteractable>();
        private readonly List<IPlacedKind> m_shopKinds = new List<IPlacedKind>();
        private readonly DigSet m_digs;
        private readonly PassageInteractable m_exit;
        private readonly BoardInteractable m_board;
        public Evaluation Evaluation { get; }
        public override bool CanLeave => !Evaluation.Running;

        public RestaurantConfigTable Config { get; }
        public ZooState Wallet { get; }
        public BurrowGrid Grid { get; }
        public RestaurantLayout Layout { get; }
        public IReadOnlyList<DishTable> Dishes => Tables.GetAll<DishTable>();
        public IReadOnlyList<TankInteractable> Tanks => m_tanks;
        public IReadOnlyList<CuttingBoardInteractable> Boards => m_boards;
        public IReadOnlyList<DiningTableInteractable> DiningTables => m_tables;
        public bool IsOpen { get; private set; }
        // 빵집 별이 모자라 아직 열 수 없다(문 앞 「★n 필요」)
        public bool StarLocked => Wallet.Stars.Count(BakeryArea.k_Id) < Config.OpenStar;
        // IGated: 광장 문 앞 시트에서 연다
        public bool GateOpen => IsOpen;
        public double GateCost => Config.OpenCost;
        public int GateStar => Config.OpenStar;
        public bool GateLocked => StarLocked;
        public string GateItem => null;
        public int GateCount => 0;
        public override IReadOnlyList<IPlacedKind> ShopKinds => m_shopKinds;
        public override string Id => k_Id;
        public override IEnumerable<Interactable> ClerkSlots => IsOpen ? m_boards : Array.Empty<Interactable>();

        protected override BurrowNav WombatNav => Layout.WombatNav;
        protected override Vector2 Entrance => Layout.HoleFloor;
        protected override BurrowShape.Result Shape => Layout.Shape;

        internal override bool IsPassage(Vector2 p)
        {
            return Vector2.DistanceSquared(p, Layout.HoleFloor) < 1e-4f;
        }

        protected override IEnumerable<IPlaced> PlacedThings
        {
            get
            {
                foreach (TankInteractable tank in m_tanks)
                {
                    yield return tank;
                }

                foreach (CuttingBoardInteractable board in m_boards)
                {
                    yield return board;
                }

                foreach (DiningTableInteractable table in m_tables)
                {
                    yield return table;
                }
            }
        }

        public RestaurantArea(ZooState state, TableSet tables, IRandom random, Wombat wombat, EventBus bus, bool wide = false) : base(tables, random, wombat, bus)
        {
            Config = tables.Get<RestaurantConfigTable>(RestaurantConfigTable.k_Main);
            Wallet = state;
            Evaluation = new Evaluation(this, state.Stars, bus);
            m_board = new BoardInteractable(Row(BoardInteractable.k_Id), this, Evaluation);
            Grid = new BurrowGrid(BurrowGrid.Shop(wide), Config.DigBaseCost, Config.DigCostGrowth, CellBounds.None, bus);
            bus.Subscribe<Events.Dug>(Bus_Dug);
            Layout = new RestaurantLayout(tables);
            m_digs = new DigSet(Row(DigInteractable.k_Id), Grid, Layout.Cells.CellRect, this);
            m_exit = new PassageInteractable(Row(PassageInteractable.k_Exit), this, Layout.HoleFloor, PlazaArea.k_Id);

            foreach (string id in new[] { TankInteractable.k_Id, CuttingBoardInteractable.k_Id, DiningTableInteractable.k_Id })
            {
                m_shopKinds.Add(Row(id));
            }

            foreach (StartThingData start in Config.Start)
            {
                Vector2 at = new Vector2((float)start.X, (float)start.Y);
                if (wide && start.Kind == DiningTableInteractable.k_Id)
                {
                    // 끝줄 식탁 둘은 새로 펼친 양쪽 날개 가운데로 옮긴다.
                    at = Snap(Layout.Cells.CellCenter(new Cell(start.X < 0 ? -2 : 1, 1)));
                }

                Create(Row(start.Kind), at);
            }

            RebuildLayout();
        }

        // 광장 문 앞 시트: 빵집 별이 닿았으면 값을 치르고 연다
        public bool TryOpenGate(Worker worker)
        {
            if (IsOpen || StarLocked || !worker.Wallet.TrySpendCoins(Config.OpenCost))
            {
                return false;
            }

            IsOpen = true;
            Bus.Publish(new Events.ShopOpened(this));
            return true;
        }

        // 설계 43: 저장에서 열린 문(값 · 사건 없이)
        internal void RestoreOpen()
        {
            IsOpen = true;
        }

        // 물고기가 있는 가장 가까운 수조. 없으면 가장 가까운 수조(거기서 기다린다)
        public TankInteractable TankFor(Vector2 from)
        {
            TankInteractable best = null;
            bool bestHas = false;
            float bestDistance = float.MaxValue;

            foreach (TankInteractable tank in m_tanks)
            {
                bool has = tank.Stock > 0;
                float distance = tank.DistanceTo(from);

                if (has && !bestHas || has == bestHas && distance < bestDistance)
                {
                    best = tank;
                    bestHas = has;
                    bestDistance = distance;
                }
            }

            return best;
        }

        // 점원이 있으면 맡은 도마끼리 나눈다. 주문 수가 같으면 가까운 쪽이 먼저다.
        public CuttingBoardInteractable ShortestBoard(Vector2 from)
        {
            CuttingBoardInteractable best = null;

            foreach (CuttingBoardInteractable board in m_boards)
            {
                if (Clerks.Count > 0 && ClerkOf(board) == null)
                {
                    continue;
                }

                if (best == null || board.Orders.Count < best.Orders.Count
                    || board.Orders.Count == best.Orders.Count && board.DistanceTo(from) < best.DistanceTo(from))
                {
                    best = board;
                }
            }

            return best;
        }

        public override DigInteractable DigAt(Vector2 p)
        {
            return m_digs.At(p);
        }

        // 다 먹은 손님이 탁자에서 값을 낸다(황금 축복 · 행운 동전, 반올림)
        internal void Pay(RestaurantVisitor visitor)
        {
            double price = UnitPrice(visitor.Dish);
            double chance = FinalTipChance(visitor.TipBoost);
            if (chance > 0d && Random.NextDouble() < chance)
            {
                price += Tip(price);
            }

            Wallet.AddCoins(price);
            Bus.Publish(new Events.RestaurantVisitorPaid(visitor, price));
        }

        internal double UnitPrice(DishTable dish) => Math.Round(dish.Price * Wallet.Scale(BlessingTable.k_Price));
        internal double Tip(double price) => Math.Max(1d, Math.Round(price * Evaluation.Config.TipRate));

        internal void Fetch(RestaurantVisitor order, Worker worker)
        {
            order.Tank.TakeReserved(order.Dish);
            order.FishTaken = true;
            worker.Hands.HoldOrder(order, order.Tank);
            Bus.Publish(new Events.FishTaken(order.Tank, order));
        }

        // 그 수조에서 손님이 고르고 아직 꺼내지 않은 첫 주문.
        internal RestaurantVisitor NextFetch(TankInteractable tank)
        {
            foreach (CuttingBoardInteractable board in m_boards)
            {
                foreach (RestaurantVisitor order in board.Orders)
                {
                    if (order.Tank == tank && !order.FishTaken)
                    {
                        return order;
                    }
                }
            }

            return null;
        }

        // 화나서 나가는 손님: 도마 줄에서 빼고, 아직 수조에 있으면 다시 고를 수 있게, 웜뱃이 든 그 손님 몫(물고기 · 접시)은 사라진다
        internal void Cancel(RestaurantVisitor visitor)
        {
            foreach (CuttingBoardInteractable board in m_boards)
            {
                board.Remove(visitor);
            }

            if (visitor.Dish != null && !visitor.FishTaken && m_tanks.Contains(visitor.Tank))
            {
                visitor.Tank.Unreserve(visitor.Dish);
            }

            if (visitor.FishTaken && !visitor.Paid)
            {
                Wallet.AddItem(visitor.Dish.Fish, 1);
                visitor.FishTaken = false;
            }

            foreach (Clerk clerk in Clerks)
            {
                if (clerk.Worker.Hands.Order == visitor)
                {
                    clerk.Worker.Hands.DropOrder(null);
                }
            }

            if (Wombat.Worker.Hands.Order == visitor)
            {
                Wombat.Worker.Hands.DropOrder(null);
            }
        }

        protected override void OnWombatLeft()
        {
            EndMeal();
            Hands hands = Wombat.Worker.Hands;
            if (hands.Order != null)
            {
                CuttingBoardInteractable board = ShortestBoard(Wombat.Mover.Position);
                board.HandOver(hands.Order);
                hands.DropOrder(board);
            }
        }

        protected override void TickArea(double dt)
        {
            TickVisitors(dt);
            Evaluation.Tick(dt);

            // 고용·해고 전의 주문이나 주인이 다른 도마에 놓은 것도 남은 점원이 끝낸다.
            if (Clerks.Count > 0 && Clerks.Count < m_boards.Count)
            {
                foreach (CuttingBoardInteractable board in m_boards)
                {
                    if (board.Orders.Count == 0 || ClerkOf(board) != null)
                    {
                        continue;
                    }

                    for (int i = board.Orders.Count - 1; i >= 0; i--)
                    {
                        RestaurantVisitor order = board.Orders[i];
                        if (Wombat.Worker.Hands.Order == order
                            || WombatPresent && board.OnBoard == order && board.WombatAtSpot && Wombat.Worker.Hands.Empty)
                        {
                            continue;
                        }

                        board.Remove(order);
                        ShortestBoard(board.Position).Add(order);
                    }
                }
            }
        }

        protected override IPlacedKind KindOf(string kindId)
        {
            return Row(kindId);
        }

        protected override IPlaced Create(IPlacedKind kind, Vector2 at)
        {
            InteractableTable table = (InteractableTable)kind;

            switch (kind.Id)
            {
                case TankInteractable.k_Id:
                {
                    TankInteractable tank = new TankInteractable(table, at, this);
                    m_tanks.Add(tank);
                    return tank;
                }
                case CuttingBoardInteractable.k_Id:
                {
                    CuttingBoardInteractable board = new CuttingBoardInteractable(table, at, this);
                    m_boards.Add(board);
                    return board;
                }
                case DiningTableInteractable.k_Id:
                {
                    DiningTableInteractable dining = new DiningTableInteractable(table, at, this);
                    m_tables.Add(dining);
                    return dining;
                }
                default:
                    throw new ArgumentException($"횟집에 놓을 수 없는 종류 '{kind.Id}'.");
            }
        }

        protected override void Destroy(IPlaced thing)
        {
            if (ClerkOf((Interactable)thing) is Clerk clerk)
            {
                Fire(clerk, FireReason.Stored);
            }

            switch (thing)
            {
                case TankInteractable tank:
                    foreach (DishTable dish in Dishes)
                    {
                        if (tank.CountOf(dish) > 0)
                        {
                            Wallet.AddItem(dish.Fish, tank.CountOf(dish));
                        }
                    }

                    m_tanks.Remove(tank);
                    break;
                case CuttingBoardInteractable board:
                    m_boards.Remove(board);
                    break;
                case DiningTableInteractable table:
                    m_tables.Remove(table);
                    break;
            }
        }

        // 도마와 수조는 하나씩 남아야 하고, 주문이 걸린 도마 · 손님이 물고기를 잡아 둔 수조 · 손님이 잡은 탁자는 치울 수 없다
        public override StoreCheck CheckStore(IPlaced thing)
        {
            switch (thing)
            {
                case CuttingBoardInteractable board:
                    if (m_boards.Count <= 1) return StoreCheck.LastBoard;
                    if (board.Orders.Count > 0 || !board.CanPlace) return StoreCheck.Busy;
                    break;
                case TankInteractable tank:
                    if (m_tanks.Count <= 1) return StoreCheck.LastTank;
                    if (tank.Reserved > 0 || m_visitors.Any(visitor => visitor.Tank == tank && visitor.Dish == null && !visitor.Angry))
                    {
                        return StoreCheck.Busy;
                    }
                    break;
                case DiningTableInteractable table when Seated(table):
                    return StoreCheck.Busy;
            }

            return base.CheckStore(thing);
        }

        protected override void OnClerkThingsChanged()
        {
            SyncThings();
        }

        protected override void OnPlacementChanged()
        {
            RebuildLayout();
            Bus.Publish(new Events.LayoutChanged(this));
        }

        protected override void OnPoopsChanged()
        {
            SyncThings();
            ApplyPoopObstacles(Layout.Nav);
            RepathVisitors();
        }

        private InteractableTable Row(string interactableId)
        {
            return Tables.Get<InteractableTable>(interactableId);
        }

        private void Bus_Dug(Events.Dug e)
        {
            if (e.Grid != Grid)
            {
                return;
            }

            RebuildLayout();
            Bus.Publish(new Events.LayoutChanged(this));
        }

        private void RebuildLayout()
        {
            Layout.Rebuild(Grid.Cells, m_tanks, m_boards, m_tables);
            ScoreRoutes(Layout.Nav, m_tanks.SelectMany(Layout.TankSpots),
                m_tables.SelectMany(Layout.Seats).Select(seat => seat.Position));
            ClearBuriedPoops();
            ApplyPoopObstacles(Layout.Nav);
            SyncThings();
            RepathVisitors();
            RepathClerks();
            Unstick();
        }

        // 목록 순서는 똥 → 수조 → 도마 → 탁자 → 나가기 → 파기
        private void SyncThings()
        {
            m_digs.Sync();
            Placed.Clear();
            Placed.AddRange(ClerkThings);
            Placed.AddRange(Poops);
            Placed.AddRange(m_tanks);
            Placed.AddRange(m_boards);
            Placed.AddRange(m_tables);
            Placed.Add(m_exit);
            Placed.Add(m_board);
            Placed.AddRange(m_digs.Things);
        }
    }
}
