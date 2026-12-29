using System;
using System.Numerics;

namespace ZooTycoon.Core
{
    public sealed partial class StoryScene
    {
        private VillageArea Brook => m_mall.Village.First;
        public Vector2? Bird { get; private set; }
        public VillageArea Dragged { get; private set; }
        public Vector2 DragPoint { get; private set; }
        public Vector2 Sapling => Hill.Glasshouse + Vector2.UnitY * 0.56f;
        public Vector2 Twig(VillageArea origin) => Sapling + new Vector2(origin == Hill ? 1f : -1f, 0.26f);

        private void FindBranches(VillageArea street, double dt)
        {
            if (Beat != StoryBeat.None && Beat != StoryBeat.Picking) return;
            if (street == Hill && Hill.Branch == BranchState.Waiting)
            {
                Vector2 perch = Hill.FruitTree + new Vector2(0.51f, 1.42f);
                // 샘터와 계단 중 들어온 쪽에서 출발한다. 앞질러 간 주인공은 다시 데리러 갈 필요가 없다.
                Vector2 at = Bird ?? new Vector2(0f, Player.Y < Hill.FruitTree.Y ? Hill.Bend.Y : Hill.Gate.Y);
                bool ahead = (Player.Y - at.Y) * (Hill.FruitTree.Y - at.Y) > 0f;
                if (Close(at, Config.StoryRange) || Close(Hill.FruitTree, Config.StoryRange)
                    || ahead && Math.Abs(Player.X - at.X) < Config.StoryRange)
                {
                    Vector2 delta = perch - at;
                    float travel = (float)(m_mall.Wombat.Speed * dt);
                    at = delta.Length() <= travel ? perch : at + Vector2.Normalize(delta) * travel;
                }
                Bird = at;
            }
            if (Beat != StoryBeat.None) return;
            if (street == Hill && m_mall.Village.ShareReady && AtGathering)
            {
                GatherAtGlasshouse();
                return;
            }
            if (street.Branch == BranchState.Grafted && street.Order != FruitOrder.Sold && AtFruitTree(street))
            {
                WelcomeBuyer(street);
                return;
            }
            bool take = street.Branch == BranchState.Waiting && AtFruitTree(street);
            bool graft = street == Hill && Close(Hill.Glasshouse, Config.StoryRange)
                && (Hill.Branch == BranchState.Carried || Brook.Branch == BranchState.Carried);
            if (!take && !graft) return;
            Vector2 spot = graft ? new Vector2(1.26f, Hill.Glasshouse.Y - 0.18f)
                : new Vector2(street == Hill ? 1.04f : -0.94f, street.FruitTree.Y + 0.02f);
            if (street.Nav.TryNearestFree(spot, p => Close(p, 1.05f), Config.StoryRange, out Vector2 free)) spot = free;
            Neighbor = Cast(Stories.Moss, spot);
            Neighbor.Mover.Face(graft ? Hill.Glasshouse : street.FruitTree);
            Neighbor.Line = take ? "s_orchard_tie" : "s_orchard_drag";
            Change(take ? StoryBeat.Picking : StoryBeat.Grafting);
            m_sinceTap = Config.KnockGap;
        }

        private bool AtFruitTree(VillageArea street)
        {
            // 집 문과 가지가 모두 닿는 자리에서는 가까운 쪽을 우선한다.
            float distance = Vector2.Distance(Player, street.FruitTree);
            return distance <= Config.StoryRange && !(street.Target is HomeInteractable home && home.DistanceTo(Player) < distance);
        }

        private void TickBranches(double dt)
        {
            bool picking = Beat == StoryBeat.Picking || Beat == StoryBeat.Carried;
            var street = (VillageArea)m_mall.Active;
            bool near = picking ? AtFruitTree(street) : Close(Hill.Glasshouse, Config.StoryRange);
            if (!near || (Beat == StoryBeat.Carried || Beat == StoryBeat.Fruit) && Elapsed >= LineTime)
            {
                // 같은 골목에서 나무 곁을 비켜도 새는 날아온 길을 되짚지 않는다.
                Vector2? bird = Bird;
                Clear();
                Bird = bird;
                return;
            }
            if (Neighbor.Moving) Neighbor.Step(dt);
            else if (Close(Neighbor.Position, 0.84f) && street.Nav.TryNearestFree(Neighbor.Position,
                p => Close(p, 1.14f) || Vector2.Distance(p, street.FruitTree) < 0.91f, Config.StoryRange, out Vector2 free))
                Neighbor.Go(street.Nav, free, Neighbor.Mover.Facing);
            if (Elapsed >= LineTime) Neighbor.Line = null;
        }

        private bool PickBranch()
        {
            var street = (VillageArea)m_mall.Active;
            if (street.Branch != BranchState.Waiting) return false;
            street.Branch = BranchState.Carried;
            Bird = null;
            m_mall.Wombat.Mover.Face(street.FruitTree);
            Change(StoryBeat.Carried);
            Neighbor.Line = "s_orchard_carry";
            return true;
        }

        // 끌기 중에도 가지는 원래 마을의 소지 상태다. 묘목에 내려놓을 때만 접붙인다.
        public bool GrabBranch(Vector2 point)
        {
            if (Beat != StoryBeat.Grafting || Dragged != null || Action == StoryAction.None) return false;
            VillageArea origin = point.X > Sapling.X ? Hill : Brook;
            if (origin.Branch != BranchState.Carried || Vector2.Distance(point, Twig(origin)) > 0.45f) return false;
            Dragged = origin;
            DragPoint = point;
            return true;
        }

        public void MoveBranch(Vector2 point)
        {
            if (Dragged != null) DragPoint = point;
        }

        public bool DropBranch(Vector2? point)
        {
            VillageArea origin = Dragged;
            Dragged = null;
            return origin != null && point.HasValue && Vector2.Distance(point.Value, Sapling) <= 0.52f && Attach(origin);
        }

        private bool Attach(VillageArea origin)
        {
            if (Beat != StoryBeat.Grafting || origin.Branch != BranchState.Carried
                || !Close(Hill.Glasshouse, Config.StoryRange)) return false;
            origin.Branch = BranchState.Grafted;
            m_mall.Wombat.Mover.Face(Hill.Glasshouse);
            Change(StoryBeat.Fruit);
            Neighbor.Line = Brook.Branch == BranchState.Grafted && Hill.Branch == BranchState.Grafted
                ? "s_orchard_two" : "s_orchard_one";
            return true;
        }
    }
}
