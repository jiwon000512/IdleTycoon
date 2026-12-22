using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace ZooTycoon.Core
{
    // 한 번에 한 집만 보여 준다. 가구 구매와 배치 정보는 집주인에게 남는다.
    public sealed class RoomArea : WombatArea
    {
        public const string k_Id = "room";
        public const int k_Spots = 6;
        public const int k_Stored = -1;
        private HomeInteractable m_door;
        private PassageInteractable m_exit;
        private readonly BurrowNav m_nav;

        public Village Village { get; }
        public override string Id => k_Id;
        public BurrowShape.Result Ground { get; }
        public Vector2 Gate => new Vector2(0f, -9.65f);
        public Resident Owner => m_door?.Owner;
        public bool IsResting => Owner != null && !Owner.IsShopping && !Owner.IsWorking;
        public bool FavoritePlaced => Owner != null && Owner.Furniture.TryGetValue(Owner.FavoriteFurniture, out int spot) && spot >= 0;
        public IReadOnlyList<FurnitureInteractable> Sites { get; }
        public FurnitureInteractable Inspecting { get; private set; }
        public string PreviewId { get; private set; }

        // 미리보기는 방을 나가거나 시트를 닫으면 버린다. 실제 구매와 저장에는 관여하지 않는다.
        public void Preview(FurnitureInteractable site, string id)
        {
            if (!WombatPresent || site != Target || site == null)
            {
                Inspecting = null;
                PreviewId = null;
                return;
            }

            Vector2 at = Wombat.Mover.Position;
            if (Inspecting != site && at.Y < site.Position.Y && Math.Abs(at.X - site.Position.X) < 0.95f)
            {
                // 가구 앞에서 같은 줄로만 비켜 선다. 뒤로 우회하거나 다른 자리로 넘어가지 않는다.
                Vector2 beside = new Vector2(site.Position.X - Math.Sign(site.Position.X) * 1.04f, at.Y);
                if (m_nav.IsLineWalkable(at, beside) && site.DistanceTo(beside) <= site.Table.Range)
                {
                    Wombat.Guide(m_nav, beside, site.Position.X < 0f ? Facing.Left : Facing.Right);
                }
            }
            Inspecting = site;
            PreviewId = id;
        }
        internal Vector2 Outside => m_door.Position - new Vector2(0f, 0.55f);

        protected override BurrowNav WombatNav => m_nav;
        protected override Vector2 Entrance => Gate + new Vector2(0f, 0.62f);
        protected override BurrowShape.Result Shape => Ground;
        public override IReadOnlyList<IPlacedKind> ShopKinds => Array.Empty<IPlacedKind>();
        protected override IEnumerable<IPlaced> PlacedThings => Array.Empty<IPlaced>();

        internal RoomArea(Village village, BakeryArea bakery)
            : base(bakery.Tables, bakery.Random, bakery.Wombat, bakery.Bus)
        {
            Village = village;
            Ground = new CellMetrics(Tables).Build(BurrowGrid.Columns(2, 5).ToList());
            List<NavRect> walls = new List<NavRect>();
            foreach (float side in new[] { -1f, 1f })
            {
                // 침대와 책장, 아래쪽 식탁과 소품은 중앙 길과 계단을 비운다.
                walls.Add(new NavRect(side * 1.9f - 0.72f, -2.62f, side * 1.9f + 0.72f, -1.65f));
                walls.Add(new NavRect(side * 2.38f - 0.58f, -9.86f, side * 2.38f + 0.58f, -9.20f));
            }
            List<FurnitureInteractable> sites = new List<FurnitureInteractable>();
            InteractableTable table = Tables.Get<InteractableTable>(HomeInteractable.k_Id);
            for (int i = 0; i < k_Spots; i++)
            {
                float x = i % 2 == 0 ? -1.65f : 1.65f;
                float y = -4.1f - 2f * (i / 2);
                sites.Add(new FurnitureInteractable(table, this, new Vector2(x, y), i));
                walls.Add(new NavRect(x - 0.64f, y + 0.04f, x + 0.64f, y + 0.55f));
            }

            Sites = sites;
            Placed.AddRange(sites);
            m_nav = new BurrowNav(Ground, walls);
        }

        internal bool Prepare(Resident resident)
        {
            int index = Village.Residents.ToList().IndexOf(resident);
            if (index < 0)
            {
                return false;
            }

            Preview(null, null);
            VillageArea street = index < VillageArea.k_Lots ? Village.First : Village.Second;
            m_door = street.Sites[index % VillageArea.k_Lots];
            if (m_exit != null)
            {
                Placed.Remove(m_exit);
            }

            m_exit = new PassageInteractable(Tables.Get<InteractableTable>(PassageInteractable.k_Exit), this, Gate, street.Id, true);
            Placed.Add(m_exit);
            return true;
        }

        internal bool TryEnter(HomeInteractable door)
        {
            if (!door.Area.WombatPresent || !door.Area.IsInRange(door) || !Prepare(door.Owner))
            {
                return false;
            }

            Bus.Publish(new Events.Passed(door.Area, Id));
            return true;
        }

        internal override bool IsPassage(Vector2 p) => p == Gate;
        protected override bool CanPoopAt(Vector2 at) => false;
        protected override void OnPoopsChanged() { }
        protected override IPlacedKind KindOf(string kindId) => null;
        protected override IPlaced Create(IPlacedKind kind, Vector2 at) => throw new NotSupportedException();
        protected override void Destroy(IPlaced thing) => throw new NotSupportedException();
        protected override void OnPlacementChanged() { }
    }

    public sealed class FurnitureInteractable : Interactable
    {
        public const string k_Store = "store";
        public int Index { get; }
        public Vector2 Position { get; }
        public RoomArea Room => (RoomArea)Area;
        public FurnitureData Item
        {
            get
            {
                Resident owner = Room.Owner;
                if (owner != null)
                {
                    foreach (FurnitureData piece in Room.Village.Config.Furniture)
                    {
                        if (owner.Furniture.TryGetValue(piece.Id, out int spot) && spot == Index)
                        {
                            return piece;
                        }
                    }
                }

                return null;
            }
        }

        internal FurnitureInteractable(InteractableTable table, RoomArea room, Vector2 at, int index) : base(table, room)
        {
            Position = at;
            Index = index;
        }

        public override float DistanceTo(Vector2 p) => Vector2.Distance(p, Position);
        public override Vector2? GuidePoint(Vector2 from) => Position - new Vector2(0f, 0.45f);

        internal IReadOnlyList<SheetOption> Options(Worker worker)
        {
            List<SheetOption> options = new List<SheetOption>();
            if (Room.Owner == null)
            {
                return options;
            }

            foreach (FurnitureData piece in Room.Village.Config.Furniture)
            {
                bool owned = Room.Owner.Furniture.TryGetValue(piece.Id, out int at);
                double price = owned ? 0d : piece.Cost;
                options.Add(new SheetOption(piece.Id, owned && at == Index ? SheetOptionState.Max
                    : SheetOption.Afford(worker, price), price));
            }

            if (Item != null)
            {
                options.Add(new SheetOption(k_Store, SheetOptionState.Enabled));
            }

            return options;
        }

        internal bool TryFurnish(Worker worker, string id)
        {
            if (Room.Owner == null || !Room.WombatPresent || Room.Target != this || worker != Room.Wombat.Worker)
            {
                return false;
            }

            Resident owner = Room.Owner;
            FurnitureData previous = Item;
            if (id == k_Store)
            {
                if (previous == null)
                {
                    return false;
                }

                owner.Furniture[previous.Id] = RoomArea.k_Stored;
                return true;
            }

            FurnitureData piece = Room.Village.Config.Furniture.FirstOrDefault(f => f.Id == id);
            if (piece == null || piece == previous)
            {
                return false;
            }

            bool owned = owner.Furniture.TryGetValue(id, out int old);
            if (!owned && !worker.Wallet.TrySpendCoins(piece.Cost))
            {
                return false;
            }

            // 이미 놓인 두 가구는 서로 바꾸고, 새 가구로 대체한 것은 보관한다.
            if (previous != null)
            {
                owner.Furniture[previous.Id] = owned ? old : RoomArea.k_Stored;
            }

            owner.Furniture[id] = Index;
            return true;
        }
    }
}
