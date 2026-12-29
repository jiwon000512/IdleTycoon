using System.Collections.Generic;
using System.Numerics;
using static ZooTycoon.Core.NeighborStories;

namespace ZooTycoon.Core
{
    public sealed partial class StoryScene
    {
        private Vector2 m_anchor;
        private readonly List<StoryActor> m_guests = new List<StoryActor>();
        public IReadOnlyList<StoryActor> Guests => m_guests;
        public StoryActor Neighbor { get; private set; }
        public StoryStage RequestStage { get; private set; }
        public int Progress { get; private set; }
        public bool Helping => Beat == StoryBeat.Request || Beat == StoryBeat.Response;
        public bool AtSupper => Beat >= StoryBeat.Gathering && Beat <= StoryBeat.Cheers;
        public bool ChoosingLight => Beat == StoryBeat.Request && Neighbor.Resident.Id == k_Mist && RequestStage == StoryStage.First;
        public Vector2 Reflection => m_anchor + new Vector2(-0.57f, 0.2f);
        public Vector2 RequestPoint => m_anchor + new Vector2(ChoosingLight ? 0.57f : 0f, 0.53f);
        private Vector2 m_supperSeat;
        public Vector2 SupperSeat => AtSupper ? m_supperSeat : Stories.Table - Vector2.UnitY * 0.9f;
        public Vector2 SupperPoint => Beat == StoryBeat.Bench ? SupperSeat : Stories.Table + Vector2.UnitY * 0.66f;

        private void ClearNeighbors()
        {
            if (Neighbor != null) Neighbor.Resident.OnStage = false;
            Neighbor = null;
            foreach (StoryActor guest in m_guests) guest.Resident.OnStage = false;
            m_guests.Clear();
            Progress = 0;
        }

        private void MeetNeighbor()
        {
            Resident r = Stories.Tracked;
            if (r == null || r == Stories.Cloud || !Stories.CanAct(r)) return;
            if (m_mall.Active == m_mall.Fishing && m_mall.Fishing.Phase != FishingPhase.Idle) return;
            Clear();
            m_anchor = Stories.Point(r);
            RequestStage = r.Story;
            var nav = m_mall.Active.ClerkNav;
            float side = Player.X > m_anchor.X || m_mall.Active == m_mall.Fishing ? -1f : 1f;
            Vector2 spot = m_anchor + new Vector2(side * 1.06f, 0.14f);
            if (nav.TryNearestFree(spot, p => Close(p, 0.92f), Config.StoryRange, out Vector2 free)) spot = free;
            Vector2 start = spot + Vector2.UnitY * 0.87f;
            Neighbor = Cast(r, nav.IsWalkable(start) ? start : spot);
            Neighbor.Go(nav, spot, side < 0 ? Facing.Right : Facing.Left);
            Change(StoryBeat.Request);
            m_sinceTap = Config.KnockGap;
        }

        private void TickRequest(double dt)
        {
            Resident r = Neighbor.Resident;
            if (!Close(m_anchor, Config.StoryRange) || Beat == StoryBeat.Request &&
                (Stories.Tracked != r || RequestStage != r.Story || !Stories.CanAct(r) || Stories.Point(r) != m_anchor))
            {
                Clear();
                return;
            }
            Neighbor.Step(dt);
            if (Neighbor.Moving) return;
            Neighbor.Mover.Face(Player);
            if (Beat == StoryBeat.Request)
            {
                if (Neighbor.Line == null) Neighbor.Line = r.Id + (RequestStage == StoryStage.First ? "_line" : "_second");
                return;
            }
            if (Elapsed < LineTime) return;
            Clear();
        }

        private bool HelpNeighbor()
        {
            Resident r = Neighbor.Resident;
            if (Stories.Tracked != r || !Stories.CanAct(r) || r.Story != RequestStage) return false;
            m_sinceTap = 0;
            if (++Progress < Stories.Actions(r)) return true;
            if (!Stories.TryAct(r, RequestStage)) return false;
            if (r.Story == StoryStage.Second && Stories.Unlocked(r)) Stories.Track(r);
            Change(StoryBeat.Response);
            Neighbor.Line = RequestStage == StoryStage.First ? r.Id + "_reply" : r.Story == StoryStage.Waiting
                ? r.Id switch { k_Moss => "s_cup", k_Dew => "s_meal", k_Acorn => "s_walk", _ => "s_cast" }
                : r.Id + "_habit";
            return true;
        }

        private StoryAction NeighborAction()
        {
            switch (Beat)
            {
                case StoryBeat.Request when !Neighbor.Moving && m_sinceTap >= Config.KnockGap: return StoryAction.Help;
                case StoryBeat.Bench when Close(SupperSeat, 0.95f): return StoryAction.SitTogether;
                case StoryBeat.Bag when Elapsed >= Config.KnockGap: return StoryAction.Unwrap;
                case StoryBeat.Bite when Elapsed >= Config.KnockGap: return StoryAction.Eat;
                default: return StoryAction.None;
            }
        }

        // 여섯 집의 순서와 상관없이 각자 가져온 물건이 같은 자리에 놓인다.
        public bool BeginSupper()
        {
            if (m_editing || Beat != StoryBeat.None && Beat != StoryBeat.Waiting || !Stories.SupperReady || !Stories.AtTable) return false;
            var nav = m_mall.Plaza.Layout.WombatNav;
            Vector2 table = Stories.Table;
            if (!nav.TryNearestFree(SupperSeat, p => Vector2.Distance(p, table) > Config.StoryRange,
                Config.StoryRange, out m_supperSeat)) return false;
            Clear();
            Stories.Stop();
            Change(StoryBeat.Gathering);
            bool Taken(Vector2 p)
            {
                if (Vector2.Distance(p, m_supperSeat) < 0.9f || Vector2.Distance(p, table) < 0.83f) return true;
                foreach (var actor in m_guests)
                    if (Vector2.Distance(p, actor.Mover.Destination) < 0.9f) return true;
                return false;
            }
            foreach (string id in Ids)
            {
                var r = m_mall.Village.Find(id);
                Vector2 offset = id switch
                {
                    k_Cloud => new Vector2(-1.12f, 0.01f),
                    k_Moss => new Vector2(1.12f, 0.01f),
                    k_Pebble => new Vector2(-1.11f, -1.1f),
                    k_Acorn => new Vector2(1.11f, -1.1f),
                    k_Dew => new Vector2(-0.56f, 1.04f),
                    _ => new Vector2(0.56f, 1.04f)
                };
                if (!nav.TryNearestFree(table + offset, Taken, Config.StoryRange, out Vector2 seat))
                {
                    Clear();
                    return false;
                }
                Vector2 from = seat + Vector2.Normalize(offset) * 1.55f;
                if (!nav.TryNearestFree(from, p => Close(p, 0.8f), Config.StoryRange, out from)) from = seat;
                var guest = Cast(r, from);
                guest.Go(nav, seat, Mover.FacingOf(-offset));
                m_guests.Add(guest);
            }
            return true;
        }

        private void SayAtTable(StoryBeat beat, string speaker, string line)
        {
            Change(beat);
            foreach (StoryActor guest in m_guests)
            {
                guest.Line = guest.Resident.Id == speaker ? line : null;
                if (guest.Line != null) guest.Mover.Face(Player);
                else guest.Mover.Face(Stories.Table);
            }
        }

        private void TickSupper(double dt)
        {
            if (!Stories.AtTable || Beat >= StoryBeat.Bag && !Close(SupperSeat, 0.45f))
            {
                Clear();
                return;
            }
            if (Beat == StoryBeat.Cheers && Elapsed >= LineTime)
            {
                Clear();
                return;
            }
            if (Beat != StoryBeat.Gathering) return;
            bool walking = false;
            foreach (StoryActor guest in m_guests)
            {
                guest.Step(dt);
                walking |= guest.Moving;
            }
            if (walking) return;
            if (Progress == 0)
            {
                Progress = 1;
                SayAtTable(StoryBeat.Gathering, k_Dew, "s_dinner0");
            }
            else if (Elapsed >= LineTime) SayAtTable(StoryBeat.Bench, k_Pebble, "s_dinner1");
        }

        private bool SupperAction(StoryAction action)
        {
            if (!Stories.AtTable) return false;
            if (action == StoryAction.SitTogether)
            {
                if (!m_mall.Plaza.Layout.WombatNav.IsWalkable(SupperSeat)) { Clear(); return false; }
                m_mall.Wombat.Mover.Place(SupperSeat);
                m_mall.Wombat.Mover.Facing = Facing.Up;
                SayAtTable(StoryBeat.Bag, k_Cloud, "s_dinner2");
            }
            else if (action == StoryAction.Unwrap)
                SayAtTable(StoryBeat.Bite, k_Moss, "s_dinner3");
            else
            {
                if (!Stories.SupperSeen && !Stories.TryFinishSupper()) return false;
                SayAtTable(StoryBeat.Cheers, k_Cloud, "s_done");
            }
            return true;
        }
    }
}
