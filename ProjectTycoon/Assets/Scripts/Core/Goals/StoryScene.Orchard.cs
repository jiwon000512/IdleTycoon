using System.Numerics;

namespace ZooTycoon.Core
{
    public sealed partial class StoryScene
    {
        private VillageArea Hill => m_mall.Village.Second;
        private OrchardStage Orchard => m_mall.Village.Orchard;
        public bool InOrchard => Beat >= StoryBeat.Trail && Beat <= StoryBeat.Departure;
        public Vector2 Knot(bool pine) => Hill.Stump + (pine ? new Vector2(0.225f, 0.525f) : new Vector2(-0.2f, 0.2625f));
        private Vector2 OrchardPoint => Beat == StoryBeat.Picking || Beat == StoryBeat.Carried
            ? ((VillageArea)m_mall.Active).FruitTree + Vector2.UnitY * 0.74f
            : Beat == StoryBeat.Grafting || Beat == StoryBeat.Fruit ? Sapling
            : Beat == StoryBeat.Roof || Beat == StoryBeat.Sunlit
            ? Hill.Glasshouse + Vector2.UnitY * 0.74f : Knot(Action == StoryAction.PineKnot);

        private void MeetMoss()
        {
            if (!Hill.HasOrchard || Orchard == OrchardStage.Sunlit || Player.Y > Hill.Bend.Y + Config.StoryRange) return;
            Neighbor = Cast(Stories.Moss, Hill.Bend);
            Change(StoryBeat.Trail);
            Neighbor.Line = "s_orchard_follow";
            Neighbor.Go(Hill.Nav, new Vector2(-0.55f, Hill.Stump.Y - 0.12f), Facing.Right);
            m_sinceTap = Config.KnockGap;
        }

        private void TickOrchard(double dt)
        {
            if (Beat >= StoryBeat.Picking)
            {
                TickBranches(dt);
                return;
            }
            if (!Hill.HasOrchard || Player.Y > Hill.Bend.Y + Config.StoryRange + Config.StepBack)
            {
                Clear();
                return;
            }

            // 이끼가 길을 알려 주고, 주인공이 따라올 때까지 모퉁이에서 기다린다.
            if (Neighbor.Moving && (Beat != StoryBeat.Trail || Neighbor.Position.Y >= Player.Y - Config.StoryRange
                || Close(Hill.Stump, Config.StoryRange))) Neighbor.Step(dt);
            if (Beat == StoryBeat.Homeward && Elapsed > LineTime) Neighbor.Line = "s_orchard_bird";
            if (Neighbor.Moving) return;
            switch (Beat)
            {
                case StoryBeat.Trail:
                    if (Orchard == OrchardStage.Branch) LeadToRoof();
                    else Change(StoryBeat.Knots);
                    break;
                case StoryBeat.Knots:
                    if (m_sinceTap >= LineTime) Neighbor.Line = null;
                    break;
                case StoryBeat.Branch when Elapsed >= LineTime:
                    LeadToRoof();
                    break;
                case StoryBeat.Sunlit when Elapsed >= Config.ReplyDelay + LineTime:
                    Change(StoryBeat.Homeward);
                    Neighbor.Line = "s_orchard_hint";
                    Neighbor.Go(Hill.Nav, Hill.Bend, Facing.Up);
                    break;
                case StoryBeat.Sunlit when Elapsed >= Config.ReplyDelay:
                    Neighbor.Line = "s_orchard_light";
                    break;
                case StoryBeat.Homeward:
                    Clear();
                    break;
            }
        }

        private void LeadToRoof()
        {
            Change(StoryBeat.Roof);
            Neighbor.Line = null;
            Neighbor.Go(Hill.Nav, new Vector2(1.26f, Hill.Glasshouse.Y - 0.18f), Facing.Left);
        }

        private StoryAction OrchardAction()
        {
            if (Neighbor.Moving || m_sinceTap < Config.KnockGap) return StoryAction.None;
            if (Beat == StoryBeat.Picking && Close(((VillageArea)m_mall.Active).FruitTree, Config.StoryRange))
                return StoryAction.TakeBranch;
            if (Beat == StoryBeat.Grafting && Dragged == null && Close(Hill.Glasshouse, Config.StoryRange))
            {
                if (Hill.Branch == BranchState.Carried && (Brook.Branch != BranchState.Carried || Player.X > Hill.Glasshouse.X))
                    return StoryAction.GraftPine;
                if (Brook.Branch == BranchState.Carried) return StoryAction.GraftBrook;
            }
            if (Beat == StoryBeat.Roof && Close(Hill.Glasshouse, Config.StoryRange)) return StoryAction.OpenRoof;
            if (Beat != StoryBeat.Knots || !Close(Hill.Stump, Config.StoryRange)) return StoryAction.None;
            bool pine = Orchard == OrchardStage.BrookKnot || Orchard == OrchardStage.Trail && Player.X > Hill.Stump.X;
            return pine ? StoryAction.PineKnot : StoryAction.BrookKnot;
        }

        private bool TapOrchard(Vector2 point)
        {
            if (Beat == StoryBeat.Picking)
                return Vector2.Distance(point, OrchardPoint) < 0.87f && TryAction(StoryAction.TakeBranch);
            if (Beat == StoryBeat.Grafting) return false;
            if (Beat == StoryBeat.Roof)
                return Vector2.Distance(point, OrchardPoint) < 0.86f && TryAction(StoryAction.OpenRoof);
            bool pine = Vector2.DistanceSquared(point, Knot(true)) < Vector2.DistanceSquared(point, Knot(false));
            if (Vector2.Distance(point, Knot(pine)) > 0.52f) return false;
            StoryAction knot = pine ? StoryAction.PineKnot : StoryAction.BrookKnot;
            // 첫 매듭은 가까운 쪽을 단추에 보이고, 직접 누르면 고른 쪽부터 본다.
            return Orchard == OrchardStage.Trail ? ActInOrchard(knot) : TryAction(knot);
        }

        private bool ActInOrchard(StoryAction action)
        {
            m_sinceTap = 0;
            m_mall.Wombat.Mover.Face(action == StoryAction.OpenRoof ? Hill.Glasshouse : Hill.Stump);
            if (action == StoryAction.OpenRoof)
            {
                m_mall.Village.Orchard = OrchardStage.Sunlit;
                Change(StoryBeat.Sunlit);
                Neighbor.Line = null;
            }
            else if (Orchard == OrchardStage.Trail)
            {
                m_mall.Village.Orchard = action == StoryAction.PineKnot ? OrchardStage.PineKnot : OrchardStage.BrookKnot;
                Neighbor.Line = "s_orchard_mark";
            }
            else
            {
                m_mall.Village.Orchard = OrchardStage.Branch;
                Change(StoryBeat.Branch);
                Neighbor.Line = "s_orchard_branch";
            }
            return true;
        }
    }
}
