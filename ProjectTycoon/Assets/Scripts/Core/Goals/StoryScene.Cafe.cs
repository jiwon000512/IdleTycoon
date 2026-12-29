using System.Linq;
using System.Numerics;
using static ZooTycoon.Core.NeighborStories;

namespace ZooTycoon.Core
{
    public enum CafeStage { Waiting, Shaded, Carrying, Reserved }

    public sealed partial class StoryScene
    {
        private Village Town => m_mall.Village;
        private PlazaArea Square => m_mall.Plaza;
        public bool AtCafe => Beat >= StoryBeat.AskSeat && Beat <= StoryBeat.Keepsake;
        public bool CafePending => Town.SaplingsShared && Town.Cafe != CafeStage.Reserved;
        public bool Carrying => Town.Cafe == CafeStage.Carrying;
        public Vector2 Shade => Brook.FruitTree + new Vector2(-0.57f, -0.75f);
        public bool ShoreReady => Square.Layout.LakeOpen || !Square.Layout.StreamVillage && Square.Dam == null;
        public Vector2 Awning => Square.Layout.StreamVillage ? Square.Layout.Jetty + new Vector2(0.23f, -1.03f)
            : new Vector2(-1.71f, Square.Layout.Stream.YMin + 1.13f);
        public Vector2 CafePoint => Carrying && !ShoreReady && Square.Dam != null ? Square.Dam.Position
            : Carrying || Town.Cafe == CafeStage.Reserved ? Awning : Shade;
        public bool AtCafeArea => Carrying ? m_mall.Active == Square : m_mall.Active == Brook;
        public Resident Acorn => Town.Roster.First(r => r.Id == k_Acorn);
        public bool BlockingCafeAction => AtCafe && Beat != StoryBeat.Leaving;
        public bool Raining => Beat == StoryBeat.Rain || Beat == StoryBeat.Shelter || Beat == StoryBeat.Leaving;
        private Vector2 ChairPoint => CafePoint + Vector2.UnitY * 0.42f;

        private void MeetArtist()
        {
            if (!CafePending || !AtCafeArea || Carrying && !ShoreReady
                || !Close(CafePoint, Config.StoryRange)) return;
            if (Beat == StoryBeat.Waiting) Clear();
            if (!Carrying && Brook.Target is HomeInteractable home && home.DistanceTo(Player) < Vector2.Distance(Player, Shade)) return;
            var nav = Carrying ? Square.Layout.Nav : Brook.Nav;
            Vector2 host = CafePoint + (!Carrying ? new Vector2(-2.02f, -0.13f)
                : Square.Layout.StreamVillage ? new Vector2(1.49f, -0.07f) : new Vector2(0f, 1.36f));
            bool Taken(Vector2 p) => Close(p, 0.91f) || Vector2.Distance(p, CafePoint) < 1.02f
                || Carrying && Square.Layout.InWater(p);
            if (!nav.TryNearestFree(host, Taken, Config.StoryRange, out Vector2 spot)) return;
            Neighbor = Cast(Acorn, spot);
            Neighbor.Mover.Face(Player);
            Vector2 from = Carrying ? Awning + (Square.Layout.StreamVillage ? Vector2.UnitX * 1.79f : Vector2.UnitY * 2f) : Brook.Gate;
            Guest = new StoryActor(m_mall.Active, from, null, Brook.Tables.Get<VisitorTable>("v01"));
            if (Town.Cafe == CafeStage.Waiting)
            {
                Guest.Go(nav, Shade + new Vector2(0.18f, -0.29f), Facing.Left);
                Change(StoryBeat.AskSeat);
            }
            else
            {
                Guest.Go(nav, Carrying ? Awning - Vector2.UnitX * 0.62f : Shade, Facing.Down);
                Change(Carrying ? StoryBeat.Shelter : StoryBeat.Sketch);
                if (Carrying) Neighbor.Line = "s_cafe_dry";
            }
        }

        private StoryAction SeatAction()
        {
            if (Guest.Moving || !Close(CafePoint, Config.StoryRange)) return StoryAction.None;
            return Beat switch
            {
                StoryBeat.AskSeat => StoryAction.PlaceChair,
                StoryBeat.Rain => StoryAction.CarryChair,
                StoryBeat.Shelter => StoryAction.KeepSeat,
                _ => StoryAction.None
            };
        }

        private bool PlaceSeat(StoryAction action)
        {
            Guest.Line = Neighbor.Line = null;
            if (action == StoryAction.PlaceChair)
            {
                Town.Cafe = CafeStage.Shaded;
                Guest.Go(Brook.Nav, Shade, Facing.Down);
                Change(StoryBeat.Sketch);
            }
            else if (action == StoryAction.CarryChair)
            {
                Guest.Sit(false);
                Town.Cafe = CafeStage.Carrying;
                Change(StoryBeat.Leaving);
                Guest.Go(Brook.Nav, Brook.Gate, Facing.Up);
                Neighbor.Go(Brook.Nav, Brook.Gate + new Vector2(-0.84f, -0.4f), Facing.Up);
                m_mall.Guide.TryGuideCafe();
            }
            else
            {
                Town.Cafe = CafeStage.Reserved;
                Guest.Go(Square.Layout.Nav, Awning, Facing.Down);
                Change(StoryBeat.Keepsake);
            }
            return true;
        }

        private void TickCafe(double dt)
        {
            if (Beat == StoryBeat.Leaving)
            {
                Neighbor.Step(dt);
                if (!Close(Shade, Config.StoryRange + Config.StepBack) && !Close(Brook.Gate, Config.StoryRange * 2f)) Clear();
                return;
            }
            if (!Close(CafePoint, Config.StoryRange + Config.StepBack)) { Clear(); return; }
            Neighbor.Mover.Face(Guest.Position);
            if (m_mall.Wombat.Input == Vector2.Zero) m_mall.Wombat.Mover.Face(Guest.Position);
            if (Guest.Moving) return;
            Guest.Sit(Beat == StoryBeat.Sketch || Beat == StoryBeat.Rain || Beat == StoryBeat.Keepsake);
            if (Beat == StoryBeat.AskSeat)
            {
                Guest.Mover.Face(Player);
                Guest.Line = "s_cafe_ask";
            }
            else if (Beat == StoryBeat.Sketch)
            {
                if (Guest.Line == null)
                {
                    Guest.Line = "s_cafe_draw";
                    Elapsed = 0;
                }
                else if (Elapsed >= LineTime)
                {
                    Guest.Line = null;
                    Neighbor.Line = "s_cafe_rain";
                    Change(StoryBeat.Rain);
                }
            }
            else if (Beat == StoryBeat.Keepsake)
            {
                if (Guest.Line == null)
                {
                    Guest.Line = "s_cafe_mine";
                    Elapsed = 0;
                }
                else if (Elapsed >= LineTime) Clear();
            }
        }
    }
}
