using System;
using System.Numerics;
using static ZooTycoon.Core.NeighborStories;

namespace ZooTycoon.Core
{
    public sealed partial class StoryScene
    {
        public bool Sharing => Beat >= StoryBeat.Map && Beat <= StoryBeat.Thanks;
        public bool HoldingGift => Beat == StoryBeat.Receive || Beat == StoryBeat.ReturnHome;
        public Vector2 SharePoint => Hill.Glasshouse + new Vector2(0.29f, -0.88f);
        private bool AtGathering => Close(SharePoint, 0.94f) && Close(Hill.Glasshouse, Config.StoryRange);
        // 나눔 중에만 셋의 가운데로 살짝 비춘다. 조작하면 즉시 주인공을 따른다.
        public float GiftPan
        {
            get
            {
                if (!Sharing || Guest == null || m_mall.Wombat.Input != Vector2.Zero) return 0f;
                float left = Math.Min(Neighbor.Position.X, Guest.Position.X);
                float right = Math.Max(Neighbor.Position.X, Guest.Position.X);
                return (Math.Min(Player.X, left) + Math.Max(Player.X, right)) * 0.5f - Player.X;
            }
        }
        private bool m_mossGiving;
        private Vector2 m_returnPath;
        private Vector2 Giver => m_mall.Village.FirstGift ? Player : Neighbor.Position;
        public Vector2 GiftTarget => Guest == null ? Sapling : Guest.Position + Vector2.UnitY * 0.5f;
        public Vector2 GiftFrom => Giver + new Vector2(Guest.Position.X < Giver.X ? -0.37f : 0.37f, 0.33f);
        public Vector2 GiftTo => Guest.Position + new Vector2(Guest.Mover.Facing == Facing.Left ? -0.36f : 0.36f, 0.33f);

        private Vector2 MossSpot => new Vector2(Player.X < 0f ? 1f : -1f, Hill.Glasshouse.Y - 0.48f);

        // 지도 설명 중이거나 앞 손님이 돌아갈 때 주인공이 건너오면 이끼가 먼저 비켜 준다.
        private bool RoomForGuest()
        {
            if (Neighbor.Moving) return false;
            if (!Close(Neighbor.Position, 0.95f)) return true;
            Neighbor.Go(Hill.Nav, MossSpot, Facing.Down);
            return false;
        }

        private void GatherAtGlasshouse()
        {
            Vector2 free = MossSpot;
            Vector2 from = new Vector2(1.24f, Hill.Glasshouse.Y + 0.27f);
            Neighbor = Cast(Stories.Moss, !Close(from, 1f) && Hill.Nav.IsWalkable(from) ? from : free);
            Neighbor.Go(Hill.Nav, free, Facing.Down);
            m_mossGiving = !m_mall.Village.FirstGift;
            Change(StoryBeat.Map);
            Neighbor.Line = m_mall.Village.FirstGift ? "s_gift_map" : "s_gift_call";
        }

        // 한 명씩 온실로 걸어온다. 시뮬레이션의 일자리와 집은 그대로 둔다.
        private void CallRecipient()
        {
            Resident resident = m_mall.Village.NextRecipient;
            if (resident == null) { Clear(); return; }
            m_mossGiving = !m_mall.Village.FirstGift;
            // 왼쪽 끝에는 한 명 더 설 땅이 없다. 둘 사이가 넓을 때는 그 자리에 부른다.
            bool between = Math.Abs(Neighbor.Position.X - Player.X) >= 1.95f;
            float side = Neighbor.Position.X > Player.X ? 1f : -1f;
            if (!m_mossGiving) side = -side;
            Vector2 spot = between ? (Neighbor.Position + Player) * 0.5f : Giver + new Vector2(side * 1.12f, 0.04f);
            bool Taken(Vector2 p) => Math.Abs(p.X) > 2.01f || Vector2.Distance(p, Giver) > Config.StoryRange
                || Close(p, 0.95f) || Vector2.Distance(p, Neighbor.Position) < 0.95f;
            if (!Hill.Nav.TryNearestFree(spot, Taken, Config.StoryRange, out Vector2 place))
            {
                Clear();
                return;
            }
            m_returnPath = new Vector2(place.X < Hill.Glasshouse.X ? -2.2f : 1.64f, Hill.Glasshouse.Y + 1.62f);
            Guest = Cast(resident, m_returnPath);
            Guest.Go(Hill.Nav, place, place.X > Giver.X ? Facing.Left : Facing.Right);
            Change(StoryBeat.Meet);
            Neighbor.Line = m_mall.Village.FirstGift ? "s_gift_first" : "s_gift_call";
        }

        private StoryAction GiftAction() => Beat == StoryBeat.Meet && !Guest.Moving && m_mall.Village.FirstGift
            && AtGathering && Close(Guest.Position, Config.StoryRange) ? StoryAction.GiveSapling : StoryAction.None;

        private bool TapGift(Vector2 point) =>
            (Vector2.Distance(point, GiftTarget) < 0.72f || Vector2.Distance(point, GiftFrom) < 0.5f)
            && TryAction(StoryAction.GiveSapling);

        private void StartGift()
        {
            if (m_mall.Village.FirstGift) m_mall.Wombat.Mover.Face(Guest.Position);
            else Neighbor.Mover.Face(Guest.Position);
            Guest.Mover.Face(Giver);
            Change(StoryBeat.Present);
            Neighbor.Line = null;
        }

        private void TickSharing(double dt)
        {
            if (!AtGathering || (Beat == StoryBeat.Meet || Beat == StoryBeat.Present)
                && !Guest.Moving && m_mall.Village.FirstGift && !Close(Guest.Position, Config.StoryRange))
            {
                Clear();
                return;
            }
            if (Neighbor.Moving) Neighbor.Step(dt);
            else Neighbor.Mover.Face(Guest?.Position ?? Player);
            if (m_mall.Wombat.Input == Vector2.Zero)
            {
                bool leading = Guest != null && !m_mossGiving;
                m_mall.Wombat.Mover.Face(leading ? Guest.Position : Neighbor.Position);
            }
            switch (Beat)
            {
                case StoryBeat.Map when Elapsed >= LineTime && RoomForGuest():
                    CallRecipient();
                    break;
                case StoryBeat.Meet when !Guest.Moving:
                    Guest.Mover.Face(Giver);
                    if (!m_mall.Village.FirstGift && Elapsed >= Config.ReplyDelay) StartGift();
                    break;
                case StoryBeat.Present when Elapsed >= Config.ReplyDelay:
                    // 묘목이 앞발에 닿은 순간만 저장한다. 그 전에 떠나면 같은 주민이 돌아온다.
                    m_mall.Village.GiveSapling(Guest.Resident);
                    Change(StoryBeat.Receive);
                    Guest.Line = Guest.Resident.Id switch
                    {
                        k_Cloud => "s_gift_cloud",
                        k_Pebble => "s_gift_pebble",
                        k_Dew => "s_gift_dew",
                        k_Acorn => "s_gift_acorn",
                        _ => "s_gift_mist"
                    };
                    break;
                case StoryBeat.Receive when Elapsed >= LineTime:
                    Change(StoryBeat.ReturnHome);
                    Guest.Go(Hill.Nav, m_returnPath, Facing.Up);
                    break;
                case StoryBeat.ReturnHome when !Guest.Moving && (m_mall.Village.SaplingsShared || RoomForGuest()):
                    Guest.Resident.OnStage = false;
                    Guest = null;
                    if (!m_mall.Village.SaplingsShared) CallRecipient();
                    else
                    {
                        Change(StoryBeat.Thanks);
                        Neighbor.Line = "s_gift_home";
                    }
                    break;
                case StoryBeat.Thanks when Elapsed >= LineTime:
                    Clear();
                    break;
            }
        }
    }
}
