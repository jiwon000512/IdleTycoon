using System;
using System.Numerics;

namespace ZooTycoon.Core
{
    // 손님과 같은 길찾기와 걷기 그림을 쓰되 주문과 고용 명단은 건드리지 않는다.
    public sealed class StoryActor : Visitor
    {
        protected override WombatArea Area { get; }
        public string Line { get; internal set; }
        internal StoryActor(WombatArea area, Vector2 at, Resident owner, VisitorTable look)
            : base(-1, look, at, area.Tables, owner)
        {
            Area = area;
            Phase = VisitorPhase.Walking;
        }

        protected override bool Act(double dt) => true;

        internal void Go(BurrowNav nav, Vector2 at, Facing facing)
        {
            Mover.WalkTo(nav, at, facing, true);
            if (Moving && Vector2.Distance(Position, Area.Wombat.Mover.Position) > k_YieldRadius)
                Mover.Detour(Area.Wombat.Mover.Position, k_YieldRadius);
        }

        internal void Step(double dt) => Mover.Advance(WalkSpeed * dt);
        internal void Sit(bool seated) => Lift = seated ? 0.22f : 0f;
    }

    public enum StoryBeat { None, Lesson, Waiting, Wave, Approach, Offer, Received, Request, Response, Gathering, Bench, Bag, Bite, Cheers, Trail, Knots, Branch, Roof, Sunlit, Homeward, Picking, Carried, Grafting, Fruit, Arrival, Ordering, Handover, Departure, Map, Meet, Present, Receive, ReturnHome, Thanks, AskSeat, Sketch, Rain, Leaving, Shelter, Keepsake, Guest, Sign, Chair, Knock, Reply, Join, Shared }
    public enum StoryAction { None, Unfold, Stamp, Wave, Flip, Sit, Knock, Help, Gather, SitTogether, Unwrap, Eat, BrookKnot, PineKnot, OpenRoof, TakeBranch, GraftBrook, GraftPine, AddApple, AddBerry, Taste, GiveFruit, GiveSapling, PlaceChair, CarryChair, KeepSeat, Errand }

    // 화면에 잠깐 있는 동선과 대사만 맡는다. 초대와 식사의 기억은 기존 저장에 남긴다.
    public sealed partial class StoryScene
    {
        private readonly Mall m_mall;
        private NeighborStories Stories => m_mall.Stories;
        private RestaurantArea Shop => m_mall.Restaurant;
        private VillageTable Config => m_mall.Village.Config;
        private Vector2 Player => m_mall.Wombat.Mover.Position;
        private double LineTime => Config.LineSeconds;
        private double m_sinceTap;
        private bool m_editing;
        private bool m_resuming;
        private float m_walkLimit;
        public StoryBeat Beat { get; private set; }
        public double Elapsed { get; private set; }
        public StoryActor Cloud { get; private set; }
        public StoryActor Dew { get; private set; }
        public StoryActor Guest { get; private set; }
        public Vector2 Table { get; private set; }
        public Vector2 Seat { get; private set; }
        public Vector2 Sign => Shop.Layout.HoleFloor + new Vector2(-0.89f, -0.23f);
        public Vector2 Bowl => Table + new Vector2(-0.28f, 0.65f);
        public Vector2 Kitchen => Shop.Layout.HoleFloor;
        public bool FoldingTable { get; private set; }
        public bool Dining => Beat >= StoryBeat.Guest;
        public bool Outside => Beat >= StoryBeat.Waiting && Beat <= StoryBeat.Received;
        public bool Sitting => Beat >= StoryBeat.Knock && Beat <= StoryBeat.Shared;
        public double SinceTap => m_sinceTap;
        public int ReplyCount => Beat != StoryBeat.Reply || Elapsed < Config.ReplyDelay ? 0
            : Math.Min(Config.Knocks, 1 + (int)((Elapsed - Config.ReplyDelay) / Config.KnockGap));

        internal StoryScene(Mall mall)
        {
            m_mall = mall;
        }

        private bool Close(Vector2 at, float distance) => Vector2.DistanceSquared(Player, at) <= distance * distance;
        public StoryAction Action
        {
            get
            {
                if (m_editing) return StoryAction.None;
                if ((Beat == StoryBeat.None || Beat == StoryBeat.Lesson && Dew != null) && m_mall.Chapter.Ready) return StoryAction.Errand;
                if (AtCafe) return SeatAction();
                if (Sharing) return GiftAction();
                if (AtStand) return StandAction();
                if (InOrchard) return OrchardAction();
                if (Helping || AtSupper) return NeighborAction();
                if ((Beat == StoryBeat.None || Beat == StoryBeat.Waiting) && Stories.SupperReady && !Stories.SupperSeen && Stories.AtTable)
                    return StoryAction.Gather;
                if (m_mall.Active == m_mall.Bakery && Stories.Tracked == Stories.Cloud && Stories.CanAct(Stories.Cloud))
                    return Stories.Cloud.Story == StoryStage.First ? StoryAction.Unfold : StoryAction.Stamp;
                switch (Beat)
                {
                    case StoryBeat.Waiting when Stories.CanInviteDew: return StoryAction.Wave;
                    case StoryBeat.Sign when Close(Sign, Config.StoryRange): return StoryAction.Flip;
                    case StoryBeat.Chair when !Dew.Moving && Close(Seat, 0.95f): return StoryAction.Sit;
                    case StoryBeat.Knock when m_sinceTap >= Config.KnockGap: return StoryAction.Knock;
                    default: return StoryAction.None;
                }
            }
        }

        public bool RightStamp => Player.X > Stories.Point(Stories.Cloud).X;
        public Vector2 Stamp(bool right) => Stories.Point(Stories.Cloud) + new Vector2(right ? 0.62f : -0.62f, 0.43f);
        public Vector2 Target => Action == StoryAction.Errand ? m_mall.Chapter.Point : AtCafe ? ChairPoint
            : Sharing ? GiftTarget
            : AtStand ? OrderPoint
            : InOrchard ? OrchardPoint
            : Helping ? RequestPoint
            : AtSupper || Action == StoryAction.Gather ? SupperPoint
            : Action == StoryAction.Stamp ? Stamp(RightStamp)
            : Action == StoryAction.Unfold ? Stories.Point(Stories.Cloud) + Vector2.UnitY
            : Beat == StoryBeat.Waiting ? Dew.Position + Vector2.UnitY * 0.55f
            : Beat == StoryBeat.Sign ? Sign + new Vector2(-0.36f, 1.46f)
            : Beat == StoryBeat.Chair ? Seat : Bowl;

        private void Change(StoryBeat beat)
        {
            Beat = beat;
            Elapsed = 0;
            if (Cloud != null) Cloud.Line = null;
            if (Dew != null) Dew.Line = null;
            if (Guest != null) Guest.Line = null;
        }

        public void SetEditing(bool editing)
        {
            m_editing = editing;
            if (editing) Clear();
        }

        public void Clear()
        {
            if (Dining) Shop.EndMeal();
            if (Guest?.Resident != null) Guest.Resident.OnStage = false;
            ClearNeighbors();
            Dragged = null;
            Bird = null;
            if (Cloud != null) Stories.Cloud.OnStage = false;
            if (Dew != null) Stories.Dew.OnStage = false;
            Change(StoryBeat.None);
            Cloud = Dew = Guest = null;
        }

        private StoryActor Cast(Resident who, Vector2 at)
        {
            who.OnStage = true;
            return new StoryActor(m_mall.Active, at, who, who.Look);
        }

        public bool Teach(CheckoutLesson lesson)
        {
            if (m_editing || !Stories.TryReadLesson(lesson)) return false;
            Clear();
            var bakery = m_mall.Bakery;
            Vector2 from = bakery.Layout.HoleFloor;
            Vector2 to = bakery.Counters.Count == 0 ? Player : bakery.Counters[0].Position;
            Cloud = Cast(Stories.Cloud, from);
            Change(StoryBeat.Lesson);
            if (bakery.Layout.WombatNav.TryNearestFree(to + new Vector2(1.05f, 0.12f), p => Close(p, 0.77f), Config.StoryRange, out Vector2 free))
                Cloud.Go(bakery.Layout.WombatNav, free, Facing.Left);
            Cloud.Line = lesson == CheckoutLesson.FirstSale ? "s_trade_line" : "s_sold_line";
            return true;
        }

        internal void Tick(double dt)
        {
            if (m_editing) return;
            if (Dining && !Shop.Closing) Clear();
            if (Beat == StoryBeat.None || Beat == StoryBeat.Waiting) MeetNeighbor();
            if (Beat == StoryBeat.None || Beat == StoryBeat.Waiting) MeetArtist();
            if (Beat == StoryBeat.None && Stories.InvitationPending && m_mall.Active == m_mall.Plaza)
            {
                Vector2 door = m_mall.Plaza.BakeryDoor.Floor;
                Cloud = Cast(Stories.Cloud, door + new Vector2(-1.14f, 0.07f));
                Dew = Cast(Stories.Dew, Stories.InvitationPoint + new Vector2(0.36f, 0.05f));
                Cloud.Mover.Facing = Dew.Mover.Facing = Facing.Right;
                Change(StoryBeat.Waiting);
            }
            if (Orchard == OrchardStage.Sunlit && m_mall.Active is VillageArea street && Hill.HasOrchard)
                FindBranches(street, dt);
            else if (Beat == StoryBeat.None && m_mall.Active == Hill) MeetMoss();
            if (Beat == StoryBeat.None) return;
            Elapsed += dt;
            m_sinceTap += dt;
            Cloud?.Step(dt);
            Dew?.Step(dt);
            Guest?.Step(dt);
            if (Beat == StoryBeat.Lesson)
            {
                if (!Cloud.Moving) Cloud.Mover.Face(Dew?.Position ?? Player);
                if (Elapsed >= LineTime * 2) Clear();
            }
            else if (Outside) TickInvitation();
            else if (Helping) TickRequest(dt);
            else if (AtSupper) TickSupper(dt);
            else if (AtCafe) TickCafe(dt);
            else if (Sharing) TickSharing(dt);
            else if (AtStand) TickStand(dt);
            else if (InOrchard) TickOrchard(dt);
            else TickMeal();
        }

        public bool TryTap(Vector2 point)
        {
            var chapter = m_mall.Chapter;
            if (m_editing) return false;
            // 봉투를 풀 공간이 없어도 같은 탭이 포장 버튼으로 이어지지 않는다.
            // 덧굽는 동안 윗줄은 봉투별 진행 표시다. 옮긴 선반이 작업대와 겹쳐도 포장을 풀지 않는다.
            if (chapter.WorkId != "specialty" && chapter.Packed > 0 && m_mall.Active == m_mall.Bakery &&
                Vector2.Distance(point, chapter.Bench + Vector2.UnitY) < 0.55f) return chapter.TryUnpack();
            if (chapter.Work != null && Action == StoryAction.Errand) return chapter.TouchWork(point);
            if (chapter.TryRestPlank(point)) return true;
            if (chapter.CanRevisit && Vector2.Distance(point, chapter.Hatch) < 0.85f && chapter.TryRevisit()) return true;
            if (chapter.Wind && Vector2.Distance(point, chapter.Porch) < 0.87f && chapter.TryPaper()) return true;
            if (Action == StoryAction.None) return false;
            if (Action == StoryAction.Errand && Vector2.Distance(point, chapter.Point) <= Config.StoryRange)
                return WorkAtMill(chapter.Task == BakeryTask.Cart && point.X > chapter.Point.X || chapter.Task == BakeryTask.Sift && point.X < chapter.Point.X);
            if (AtCafe) return (Vector2.Distance(point, ChairPoint) < 0.72f
                || Beat == StoryBeat.AskSeat && Vector2.Distance(point, Brook.FruitTree + Vector2.UnitY * 0.83f) < 0.97f)
                && TryAction(Action);
            if (Sharing) return TapGift(point);
            if (AtStand) return TapStand(point);
            if (InOrchard) return TapOrchard(point);
            if (ChoosingLight && Vector2.Distance(point, Reflection) < 0.51f)
            {
                Neighbor.Line = "s_retry";
                return true;
            }
            if (Action == StoryAction.Stamp)
            {
                bool right = point.X > Stories.Point(Stories.Cloud).X;
                return Vector2.Distance(point, Stamp(right)) < 0.57f && StampBread(right);
            }
            return Vector2.Distance(point, Target) < 0.72f && TryAction(Action);
        }

        // 덧문 너머로 물길을 돌보는 이슬이 지나간다. 따라가거나 하던 일을 계속해도 된다.
        private bool WorkAtMill(bool carry)
        {
            var chapter = m_mall.Chapter;
            bool opening = chapter.Task == BakeryTask.Window && !chapter.SideStory;
            if (!chapter.Act(carry)) return false;
            if (opening)
            {
                var plaza = m_mall.Plaza;
                var door = plaza.BakeryDoor.Floor;
                Cloud = Cast(Stories.Cloud, door + new Vector2(-0.55f, -0.56f));
                Dew = Cast(Stories.Dew, chapter.Hatch + new Vector2(0.83f, -0.67f));
                Dew.Go(plaza.Layout.WombatNav, chapter.Axle, Facing.Right);
                Change(StoryBeat.Lesson);
                Cloud.Line = "mill_fold";
                Cloud.Mover.Face(Dew.Position);
            }
            return true;
        }

        private bool StampBread(bool right)
        {
            if (!Stories.TryAct(Stories.Cloud, StoryStage.Second, right ? "b02" : "b01")) return false;
            m_mall.Guide.TryStart(PlazaArea.k_Id, null, null, null);
            return true;
        }

        public bool TryAction(StoryAction expected)
        {
            if (expected == StoryAction.None || expected != Action) return false;
            if (expected == StoryAction.Errand) return WorkAtMill(m_mall.Chapter.AtOther || m_mall.Chapter.PushCart);
            switch (expected)
            {
                case StoryAction.PlaceChair:
                case StoryAction.CarryChair:
                case StoryAction.KeepSeat: return PlaceSeat(expected);
                case StoryAction.GiveSapling: StartGift(); return true;
                case StoryAction.AddApple:
                case StoryAction.AddBerry:
                case StoryAction.Taste:
                case StoryAction.GiveFruit: return ServeFruit(expected);
                case StoryAction.TakeBranch: return PickBranch();
                case StoryAction.GraftBrook: return Attach(Brook);
                case StoryAction.GraftPine: return Attach(Hill);
                case StoryAction.BrookKnot:
                case StoryAction.PineKnot:
                case StoryAction.OpenRoof: return ActInOrchard(expected);
                case StoryAction.Help: return HelpNeighbor();
                case StoryAction.Gather: return BeginSupper();
                case StoryAction.SitTogether:
                case StoryAction.Unwrap:
                case StoryAction.Eat: return SupperAction(expected);
                case StoryAction.Unfold:
                    Vector2 shelf = Stories.Point(Stories.Cloud);
                    if (!Stories.TryAct(Stories.Cloud, StoryStage.First)) return false;
                    Stories.Track(Stories.Cloud);
                    if (m_mall.Chapter.Stage == 8)
                    {
                        Clear();
                        var nav = m_mall.Bakery.Layout.WombatNav;
                        Vector2 start = m_mall.Bakery.Layout.HoleFloor;
                        Cloud = Cast(Stories.Cloud, start);
                        if (nav.TryNearestFree(shelf + Vector2.UnitX, p => Close(p, 0.8f), Config.StoryRange, out Vector2 free))
                            Cloud.Go(nav, free, Facing.Left);
                        Change(StoryBeat.Lesson);
                        Cloud.Line = "mill_one";
                    }
                    return true;
                case StoryAction.Stamp:
                    return StampBread(RightStamp);
                case StoryAction.Wave:
                    m_mall.Wombat.Mover.Face(Dew.Position);
                    Dew.Mover.Face(Player);
                    Change(StoryBeat.Wave);
                    break;
                case StoryAction.Flip:
                    if (!Shop.TryAdvanceMeal(MealScene.Sign)) return false;
                    TakeSeats();
                    break;
                case StoryAction.Sit:
                    if (!m_resuming && !Shop.TryAdvanceMeal(MealScene.Chair)) return false;
                    m_mall.Wombat.Mover.Place(Seat);
                    m_mall.Wombat.Mover.Facing = Facing.Right;
                    Change(m_resuming ? StoryBeat.Join : StoryBeat.Knock);
                    if (m_resuming) BringCloud();
                    else Dew.Line = "s_knock_dew";
                    break;
                case StoryAction.Knock:
                    if (Shop.Scene != MealScene.Knock) return false;
                    m_sinceTap = 0;
                    Dew.Line = null;
                    if (Shop.Knocks + 1 == Config.Knocks) Change(StoryBeat.Reply);
                    else Shop.TryAdvanceMeal(MealScene.Knock);
                    break;
            }
            return true;
        }

        private void TickInvitation()
        {
            if (Beat != StoryBeat.Received && !Stories.InvitationPending || Beat != StoryBeat.Waiting
                && !Close(Stories.InvitationPoint, Config.StoryRange))
            {
                Clear();
                return;
            }
            var nav = m_mall.Plaza.Layout.WombatNav;
            switch (Beat)
            {
                case StoryBeat.Waiting:
                    Cloud.Line = Stories.CanInviteDew ? "s_shy" : null;
                    break;
                case StoryBeat.Wave when Elapsed >= Config.ReplyDelay:
                    Change(StoryBeat.Approach);
                    Vector2 door = m_mall.Plaza.BakeryDoor.Floor;
                    // 문 앞에 선 주인공의 얼굴과 봉투를 건네는 두 친구가 삼각형을 이루게 한다.
                    float x = Math.Clamp(Player.X - door.X, 0.42f, 1.94f);
                    Vector2 center = door + new Vector2(x, Player.Y < door.Y - 0.98f ? -0.03f : -1.72f);
                    Cloud.Go(nav, center - Vector2.UnitX * 0.58f, Facing.Right);
                    Dew.Go(nav, center + Vector2.UnitX * 0.58f, Facing.Left);
                    break;
                case StoryBeat.Approach when !Cloud.Moving && !Dew.Moving:
                    Change(StoryBeat.Offer);
                    Cloud.Line = "s_answer";
                    break;
                case StoryBeat.Offer when Elapsed >= LineTime:
                    if (!Stories.TryInviteDew()) { Clear(); return; }
                    Change(StoryBeat.Received);
                    Dew.Line = "s_two_bowls";
                    break;
                case StoryBeat.Received when Elapsed >= LineTime:
                    Clear();
                    break;
            }
        }

        public bool BeginMeal()
        {
            if (m_editing || Beat != StoryBeat.None || m_mall.Chapter.WaitingForInvitation || !Shop.TryBeginMeal()) return false;
            m_resuming = Shop.Meal == MealMemory.Answered;
            ChooseTable();
            m_walkLimit = Vector2.Distance(Sign, Player) + Config.StoryRange;
            Vector2 host = Sign + new Vector2(-1.10f, -1.75f);
            if (Shop.Layout.WombatNav.TryNearestFree(host, p => Close(p, 0.87f), Config.StoryRange, out Vector2 free))
                host = free;
            Dew = Cast(Stories.Dew, host);
            if (m_resuming) TakeSeats();
            else
            {
                Guest = new StoryActor(Shop, Kitchen + new Vector2(0.15f, -1.7f), null, Shop.Tables.Get<VisitorTable>("v01"));
                Guest.Go(Shop.Layout.WombatNav, Kitchen, Facing.Up);
                Change(StoryBeat.Guest);
                Guest.Line = "s_bye";
                Dew.Mover.Face(Guest.Position);
            }
            return true;
        }

        private void ChooseTable()
        {
            FoldingTable = true;
            Table = Kitchen + new Vector2(-1.4f, -1.9f);
            Seat = Table + new Vector2(-0.83f, 0.1f);
            float closest = float.PositiveInfinity;
            foreach (var table in Shop.DiningTables)
            {
                var seats = Shop.Layout.Seats(table);
                if (seats.Count < 2 || Shop.SeatTaken(table, seats[0].Index) || Shop.SeatTaken(table, seats[1].Index)) continue;
                float distance = Vector2.DistanceSquared(table.Position, Kitchen);
                if (distance >= closest) continue;
                Vector2 left = seats[0].Position.X < seats[1].Position.X ? seats[0].Position : seats[1].Position;
                if (!Shop.Layout.WombatNav.IsWalkable(left)) continue;
                closest = distance;
                FoldingTable = false;
                Table = table.Position;
                Seat = left;
            }
            if (FoldingTable && Shop.Layout.WombatNav.TryNearestFree(Seat, _ => false, Config.StoryRange, out Vector2 free))
            {
                Seat = free;
                Table = Seat + new Vector2(0.83f, -0.1f);
            }
        }

        private void TakeSeats()
        {
            Change(StoryBeat.Chair);
            m_walkLimit = Vector2.Distance(Seat, Player) + Config.StoryRange;
            Dew.Go(Shop.Layout.WombatNav, Table + new Vector2(0.86f, 0.1f), Facing.Left);
        }

        private void BringCloud()
        {
            Cloud = Cast(Stories.Cloud, Kitchen);
            Vector2 seat = Table + Vector2.UnitY * 0.87f;
            if (Shop.Layout.WombatNav.TryNearestFree(seat, _ => false, Config.StoryRange, out Vector2 free))
                seat = free;
            Cloud.Go(Shop.Layout.WombatNav, seat, Facing.Down);
        }

        private void TickMeal()
        {
            // 첫 서빙 자리에서도 마감을 시작할 수 있다. 다가온 만큼만 이탈 거리를 줄인다.
            Vector2 destination = Beat == StoryBeat.Chair ? Seat : Sign;
            m_walkLimit = Math.Min(m_walkLimit, Vector2.Distance(destination, Player) + Config.StoryRange);
            if (Sitting ? !Close(Seat, 0.37f) : !Close(destination, Math.Max(Config.StoryRange * 2f, m_walkLimit)))
            {
                Clear();
                return;
            }
            switch (Beat)
            {
                case StoryBeat.Guest when !Guest.Moving && Elapsed >= LineTime:
                    Guest = null;
                    if (!Shop.TryAdvanceMeal(MealScene.Guest)) { Clear(); return; }
                    Change(StoryBeat.Sign);
                    Dew.Line = "s_last_guest";
                    break;
                case StoryBeat.Sign when Elapsed >= LineTime:
                    Dew.Line = "s_after_hours";
                    break;
                case StoryBeat.Chair when !Dew.Moving:
                    Dew.Line = "s_chair_dew";
                    break;
                case StoryBeat.Reply:
                    if (ReplyCount > 0)
                    {
                        if (Shop.Scene == MealScene.Knock) Shop.TryAdvanceMeal(MealScene.Knock);
                        Dew.Mover.Face(Kitchen);
                        if (m_mall.Wombat.Input == Vector2.Zero) m_mall.Wombat.Mover.Face(Kitchen);
                    }
                    if (Elapsed >= Config.ReplyDelay + Config.KnockGap * Config.Knocks)
                    {
                        Change(StoryBeat.Join);
                        BringCloud();
                    }
                    break;
                case StoryBeat.Join when Cloud.Moving:
                    Dew.Mover.Face(Cloud.Position);
                    break;
                case StoryBeat.Join when Cloud.Line == null:
                    Dew.Mover.Face(Cloud.Position);
                    // 먼 식탁도 구름이 도착한 뒤부터 온전히 한 줄을 읽을 수 있게 한다.
                    Cloud.Line = "s_kitchen";
                    Elapsed = 0;
                    break;
                case StoryBeat.Join when Elapsed >= LineTime:
                    Change(StoryBeat.Shared);
                    Dew.Line = "s_together_dew";
                    Shop.TryAdvanceMeal(MealScene.Answer);
                    break;
                case StoryBeat.Shared when Elapsed >= LineTime:
                    Shop.TryAdvanceMeal(MealScene.Orchard);
                    Clear();
                    break;
            }
        }
    }
}
