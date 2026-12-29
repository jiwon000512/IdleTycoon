using System.Numerics;

namespace ZooTycoon.Core
{
    public sealed partial class StoryScene
    {
        public bool AtStand => Beat >= StoryBeat.Arrival && Beat <= StoryBeat.Departure;
        public bool Mixing => AtStand && m_mall.Active == Hill;
        private VillageArea Street => (VillageArea)m_mall.Active;
        public Vector2 Ingredient(bool berry) => Street.FruitStand + new Vector2(berry ? 0.35f : -0.35f, 0.55f);
        public Vector2 Product => Guest.Position + new Vector2(Mixing ? -0.4f : 0.4f, 0.28f);
        private Vector2 OrderPoint => Action == StoryAction.AddApple ? Ingredient(false)
            : Action == StoryAction.AddBerry ? Ingredient(true) : Product;

        private void WelcomeBuyer(VillageArea street)
        {
            bool hill = street == Hill;
            Vector2 at = new Vector2(hill ? 1.04f : -0.94f, street.FruitTree.Y + 0.02f);
            if (street.Nav.TryNearestFree(at, p => Close(p, 1.05f), Config.StoryRange, out Vector2 free)) at = free;
            Vector2 start = street.Gate;
            Guest = new StoryActor(street, start, null, street.Tables.Get<VisitorTable>(hill ? "v04" : "v01"));
            Guest.Go(street.Nav, at, hill ? Facing.Left : Facing.Right);
            Change(StoryBeat.Arrival);
            m_sinceTap = Config.KnockGap;
        }

        private void TickStand(double dt)
        {
            if (!AtFruitTree(Street))
            {
                Clear();
                return;
            }
            switch (Beat)
            {
                case StoryBeat.Arrival when !Guest.Moving:
                    Change(StoryBeat.Ordering);
                    Guest.Mover.Face(Street.FruitTree);
                    Guest.Line = OrderLine();
                    break;
                case StoryBeat.Ordering:
                    if (!Guest.Moving && Close(Guest.Position, 0.8f)
                        && Street.Nav.TryNearestFree(Guest.Position,
                            p => Close(p, 1.1f) || Vector2.Distance(p, Street.FruitTree) < 1f,
                            Config.StoryRange, out Vector2 free))
                        Guest.Go(Street.Nav, free, Mixing ? Facing.Left : Facing.Right);
                    break;
                case StoryBeat.Handover when Elapsed >= Config.ReplyDelay:
                    Change(StoryBeat.Departure);
                    Guest.Go(Street.Nav, Street.Gate, Facing.Up);
                    Guest.Line = "s_fruit_thanks";
                    break;
                case StoryBeat.Departure:
                    if (Elapsed >= LineTime || !Guest.Moving) Guest.Line = null;
                    Vector2 spot = new Vector2(Mixing ? 1.12f : -1.12f, Street.FruitTree.Y - (Mixing ? 0.09f : 1.22f));
                    // 산길에서는 손님이 자리를 비운 다음에 이끼가 같은 자리에 선다.
                    if (Neighbor == null && Vector2.Distance(Guest.Position, spot) > 1.32f
                        && Street.Nav.TryNearestFree(spot, p => Close(p, 1.12f)
                            || Vector2.Distance(Guest.Position, p) < 1.18f, Config.StoryRange, out Vector2 place))
                    {
                        Vector2 from = place + Vector2.UnitX * (Mixing ? 0.72f : -0.72f);
                        Neighbor = Cast(Stories.Moss, Street.Nav.IsWalkable(from) && !Close(from, 1f) ? from : place);
                        Neighbor.Go(Street.Nav, place, Mixing ? Facing.Left : Facing.Right);
                    }
                    if (Neighbor != null)
                    {
                        if (Neighbor.Moving) Neighbor.Step(dt);
                        else Neighbor.Mover.Face(Guest.Line == null ? Player : Guest.Position);
                        if (Guest.Line == null && Neighbor.Line == null)
                            Neighbor.Line = Brook.Order == FruitOrder.Sold && Hill.Order == FruitOrder.Sold
                                ? "s_fruit_last" : "s_fruit_first";
                    }
                    if (!Guest.Moving && Elapsed >= LineTime * 2) Clear();
                    break;
            }
        }

        private string OrderLine()
        {
            return Street.Order switch
            {
                FruitOrder.Apple => "s_fruit_berry",
                FruitOrder.Berry => "s_fruit_apple",
                FruitOrder.Tart => "s_fruit_sour",
                FruitOrder.Balanced => "s_fruit_again",
                FruitOrder.Sweet => "s_fruit_sweet",
                FruitOrder.Packed => Mixing ? "s_fruit_good" : "s_fruit_pack",
                _ => Mixing ? "s_fruit_sample" : "s_fruit_picnic"
            };
        }

        private StoryAction StandAction()
        {
            if (Beat != StoryBeat.Ordering || Guest.Moving || m_sinceTap < Config.KnockGap || !AtFruitTree(Street))
                return StoryAction.None;
            return Street.Order switch
            {
                FruitOrder.Waiting => Mixing ? StoryAction.Taste : StoryAction.AddApple,
                FruitOrder.Apple or FruitOrder.Tart => StoryAction.AddBerry,
                FruitOrder.Berry or FruitOrder.Sweet => StoryAction.AddApple,
                FruitOrder.Balanced => StoryAction.Taste,
                FruitOrder.Packed => StoryAction.GiveFruit,
                _ => StoryAction.None
            };
        }

        private bool TapStand(Vector2 point)
        {
            FruitOrder order = Street.Order;
            if (order == FruitOrder.Packed || Mixing && order == FruitOrder.Waiting)
                return (Vector2.Distance(point, Product) <= 0.68f
                    || Vector2.Distance(point, Guest.Position + Vector2.UnitY * 0.52f) <= 0.58f
                    || order == FruitOrder.Packed && Vector2.Distance(point, Street.FruitStand + Vector2.UnitY * 0.71f) <= 0.56f)
                    && TryAction(Action);
            bool berry = point.X > Street.FruitStand.X;
            if (Vector2.Distance(point, Ingredient(berry)) <= 0.48f)
                return ServeFruit(berry ? StoryAction.AddBerry : StoryAction.AddApple);
            return order == FruitOrder.Balanced && Vector2.Distance(point, Product) <= 0.8f
                && TryAction(StoryAction.Taste);
        }

        // 손님이 맛본 뒤에는 두 재료를 더해 어느 쪽으로든 맛을 고칠 수 있다.
        private bool ServeFruit(StoryAction action)
        {
            FruitOrder order = Street.Order;
            if (action == StoryAction.GiveFruit)
            {
                m_mall.Wombat.Mover.Face(Guest.Position);
                Change(StoryBeat.Handover);
                m_mall.Village.SellFruit(Street);
                return true;
            }

            if (action == StoryAction.Taste)
            {
                Street.Order = order == FruitOrder.Waiting ? FruitOrder.Tart : FruitOrder.Packed;
                m_mall.Wombat.Mover.Face(Guest.Position);
            }
            else
            {
                bool berry = action == StoryAction.AddBerry;
                if (!Mixing)
                {
                    FruitOrder picked = berry ? FruitOrder.Berry : FruitOrder.Apple;
                    if (order == picked) return false;
                    Street.Order = order == FruitOrder.Waiting ? picked : FruitOrder.Packed;
                }
                else
                {
                    FruitOrder end = berry ? FruitOrder.Sweet : FruitOrder.Tart;
                    if (order == end) return false;
                    Street.Order = order == FruitOrder.Balanced ? end : FruitOrder.Balanced;
                }
                m_mall.Wombat.Mover.Face(Ingredient(berry));
            }
            m_sinceTap = 0;
            Guest.Line = OrderLine();
            return true;
        }
    }
}
