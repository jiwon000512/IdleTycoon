using System;
using System.Collections.Generic;
using System.Numerics;

namespace ZooTycoon.Core
{
    public sealed partial class BakeryChapter
    {
        private readonly Dictionary<string, List<MillWorkData>> m_groups = new Dictionary<string, List<MillWorkData>>();
        private readonly Dictionary<string, int> m_heads = new Dictionary<string, int>();
        public Vector2 Entry => MillArea.Entry;
        public bool MillOpen => Enabled && Stage >= 4;
        public bool Done(string id) => m_log.Finished?.Contains(id) == true;
        public bool ChoseOther(string id) => m_log.Answers?.Contains(id) == true;
        public int WaterLevel => m_log.WaterLevel;

        private void RestoreWork()
        {
            EndConversation();
            m_heads.Clear();
            m_drag = null;
            DragPosition = null;
            if (!Enabled) return;
            m_log.Answers ??= new HashSet<string>();
            if (m_log.Finished != null) return;

            // 확장 이전 마을에서 이미 지났음이 확인된 구간만 맡겨 둔다. 과거 선택을 임의로 기록하지 않는다.
            m_log.Finished = new HashSet<string>();
            bool end = m_log.Shipped >= Total && Friends >= RegularTarget;
            bool sent = m_log.Shipped > 0;
            bool oven = sent || m_log.Equipped && m_log.Accepted;
            bool opened = sent || m_log.Window || m_log.Opened;
            bool hinge = opened || m_log.Hinge;
            bool star = hinge || FirstStar && Sold >= SaleTarget;
            foreach (MillWorkData job in Order.Work)
            {
                bool passed = job.Group switch
                {
                    "window" => SideStory || star || Loaves >= FirstTarget,
                    "shift" => SideStory || star || ClerkSale,
                    "map" => SideStory || star,
                    "intake" => hinge,
                    "axle" => opened || m_log.Repaired,
                    "board" => opened || m_log.Plank,
                    "turn" => opened,
                    "recipe" => oven,
                    "first" => sent,
                    "wrap" => Bridge || Shipped >= Halfway,
                    "bridge" => Bridge || Shipped >= Halfway,
                    "second" => Shipped >= Halfway,
                    "shelf" => WheelDone,
                    "dry" => AwningDone,
                    "slope" or "sort" => m_log.Shipped >= Total || m_log.Cart && Shipped > Halfway,
                    _ => end
                };
                if (passed) m_log.Finished.Add(job.Id);
            }
        }

        private MillWorkData Next(string group)
        {
            List<MillWorkData> tasks = m_groups[group];
            m_heads.TryGetValue(group, out int index);
            int start = index;
            while (index < tasks.Count && Done(tasks[index].Id)) index++;
            if (index != start) m_heads[group] = index;
            return index < tasks.Count ? tasks[index] : null;
        }

        private bool Finished(string group) => Next(group) == null;

        public MillWorkData Work
        {
            get
            {
                if (!Enabled) return null;
                switch (Stage)
                {
                    case 1: return m_log.OwnerSale ? Next("window") : null;
                    case 2: return ClerkSale ? Next("shift") : null;
                    case 3: return Next("map");
                    case 4:
                        if (!m_log.Hinge) return Next("intake");
                        if (!Repaired) return Next("axle");
                        if (Window) return null;
                        return Next(Plank ? "turn" : "board");
                    case 5: return m_log.Accepted ? Next("recipe") : null;
                    case 6:
                        if (Shipped == 0)
                    {
                        if (!m_log.PlainLoad && Next("outing") is MillWorkData lunch) return lunch;
                        return Packed >= Need && !NeedsSale ? Next("first") : null;
                    }
                        if (!Sifted) return null;
                        if (!Finished("wrap")) return Next("wrap");
                        if (Packed < Need) return null;
                        return Next(Bridge ? "second" : "bridge");
                    case 7:
                        if (Shipped >= Total) return Next("market") ?? Next("returns");
                        if (Packed < Need) return null;
                        if (!AwningDone || !WheelDone)
                        {
                            if (Started("shelf") && !WheelDone) return Next("shelf");
                            if (Started("dry") && !AwningDone) return Next("dry");
                            return Next(m_mall.Active == m_mall.Mill && !WheelDone || Drop != Porch ? "shelf" : "dry");
                        }
                        return m_log.LastRoute ? Next(Delegated ? "sort" : "slope") : null;
                    case 8: return Next("table");
                    default: return null;
                }
            }
        }

        private bool Started(string group) => Done(m_groups[group][0].Id);
        public string WorkId => Work?.Id;
        public bool Alternative => Work?.Other != null && !Work.Puzzle;
        public bool HasSecond => Work?.Other != null;
        public bool AtOther => HasSecond && m_mall.Active == Area &&
            Vector2.DistanceSquared(Player, OtherPoint) < Vector2.DistanceSquared(Player, Point);
        public Vector2 OtherPoint => HasSecond ? WorkPoint(true) : Point;
        public string WorkIcon => AtFoldCenter ? Work.Icon : StationCount > 0 ? StationIcon(Station) : AtOther ? Work.OtherIcon : Work?.Icon;
        public string WorkLabel => AtFoldCenter ? "mill_fold_swipe" : StationCount > 0 && Here ? StationLabel : "mill_do_" + WorkId + (AtOther ? "_b" : "");
        public bool Remember(MillWorkData job) => job.Recall == "bran" ? Bran : job.Recall != null && ChoseOther(job.Recall);

        private WombatArea SiteArea(string site) => site switch
        {
            "greeting" or "bench" or "counter" or "shelf" or "oven" => Shop,
            "hatch" or "stone" or "root" or "porch" or "water" or "axle" or "cart" or "path" or "bridge" or "east" => m_mall.Plaza,
            _ => m_mall.Mill
        };

        private Vector2 WorkPoint(bool other)
        {
            MillWorkData work = Work;
            string site = other ? work.Other : work.Site;
            Vector2 at = site switch
            {
                "bench" => Bench,
                "greeting" => Bench - Vector2.UnitX * 1.8f,
                "counter" when Shop.Counters.Count > 0 => Shop.Counters[0].Position - Vector2.UnitY * 0.66f,
                "oven" when Shop.Ovens.Count > 0 => Shop.Ovens[0].Position - Vector2.UnitY * 0.66f,
                "shelf" when Shop.Shelves.Count > 0 => Shop.Shelves[0].Position - Vector2.UnitY * 0.66f,
                "oven" or "counter" or "shelf" => Bench,
                "hatch" => Hatch,
                "stone" => new Vector2(-2.06f, -3.37f),
                "root" => new Vector2(1.44f, -3.38f),
                "porch" => Porch,
                "water" => Water,
                "axle" => Axle,
                "cart" => Mill,
                "path" => Hatch + new Vector2(-1.55f, -0.47f),
                "bridge" => Crossing - Vector2.UnitX * 1.1f,
                "east" => Crossing + Vector2.UnitX * 1.1f,
                "pier" => MillArea.Pier,
                "red" => new Vector2(-1.67f, -49.5f),
                "blue" => new Vector2(1.67f, -54.8f),
                "quay" => MillArea.Quay,
                "booth" => new Vector2(-1.57f, -68.38f),
                "serve" => new Vector2(1.57f, -68.38f),
                "cloth" => new Vector2(-1.85f, -64.92f),
                "clay" => new Vector2(1.85f, -64.92f),
                "apple" => new Vector2(0f, -70.78f),
                _ => MillStation(site)
            };
            BurrowNav nav = SiteArea(site).ClerkNav;
            if (!nav.IsWalkable(at) && nav.TryNearestFree(at, _ => false, m_mall.Village.Config.StoryRange, out Vector2 free)) return free;
            return at;
        }

        // 작업장마다 네 모서리에 장치와 보조 도구가 놓인다. 위쪽 두 설비는 한 걸음 아래에서 잡는다.
        private static Vector2 MillStation(string site)
        {
            int row = site[0] - '0';
            float y = row == 6 ? -40f : -5f - 6f * row;
            char corner = site[1];
            return new Vector2(corner == 'a' || corner == 'c' ? -1.9f : 1.9f, y + (corner <= 'b' ? 0.92f : -1.3f));
        }

        private bool CloseToWork(Vector2 at) => Vector2.DistanceSquared(Player, at) <= 1.25f * 1.25f;
        private MillWorkData m_drag;
        private Vector2 m_origin;
        private WombatArea m_dragArea;
        public Vector2? DragPosition { get; private set; }
        public Vector2 SlideEnd => Point + new Vector2(Point.X > 0f ? -0.98f : 0.98f, 0.12f);

        public bool GrabWork(Vector2 tap)
        {
            if (m_mall.Scene.Action != StoryAction.Errand || Work == null || !CloseToWork(Point)) return false;
            if (Work.Folds != null)
            {
                if (Vector2.Distance(tap, FoldCenter) > 0.49f || Math.Abs(tap.X - FoldCenter.X) > 0.34f) return false;
            }
            else if (!Work.Slide || Vector2.Distance(tap, Point) > 0.82f) return false;
            m_origin = tap;
            m_drag = Work;
            m_dragArea = m_mall.Active;
            DragPosition = Work.Folds == null ? Point : FoldCenter;
            return true;
        }

        public Vector2 FoldCenter => (StationPoint(0) + StationPoint(1)) * 0.5f;
        public bool Dragging => m_drag != null;
        public void DragWork(Vector2? tap, bool release)
        {
            if (m_drag == null) return;
            bool valid = tap.HasValue && Work == m_drag && m_mall.Scene.Action == StoryAction.Errand && CloseToWork(Point);
            if (valid && m_drag.Folds != null)
            {
                Vector2 delta = tap.Value - m_origin;
                DragPosition = FoldCenter + Vector2.UnitX * Math.Clamp(delta.X, -0.52f, 0.52f);
                if (!release) return;
                m_drag = null;
                DragPosition = null;
                if (Math.Abs(delta.X) >= 0.32f && Math.Abs(delta.X) > Math.Abs(delta.Y))
                    DoWork(false, delta.X < 0 ? 0 : 1, true);
                return;
            }
            bool reached = false;
            if (valid)
            {
                Vector2 to = SlideEnd - Point;
                float t = Math.Clamp(Vector2.Dot(tap.Value - Point, to) / to.LengthSquared(), 0f, 1f);
                DragPosition = Point + t * to;
                reached = t >= 0.72f;
            }
            if (valid && !release) return;
            m_drag = null;
            if (!valid || reached) DragPosition = null;
            if (valid && reached) DoWork(false);
        }

        internal bool TouchWork(Vector2 point)
        {
            // 위쪽 봉투의 진행 표시를 눌러도 아래쪽 가루나 모양이 선택되지 않는다.
            if (WorkId == "specialty" && point.Y > Bench.Y + 0.34f && Math.Abs(point.X - Bench.X) < 0.84f)
                return false;
            if (StationCount > 0)
            {
                int index = ClosestStation(point);
                return Vector2.Distance(point, StationPoint(index)) <= 0.83f && DoWork(false, index);
            }
            bool other = HasSecond && Vector2.DistanceSquared(point, OtherPoint) < Vector2.DistanceSquared(point, Point);
            if (Vector2.Distance(point, other ? OtherPoint : Point) > 0.83f) return false;
            return DoWork(other);
        }

        private bool DoWork(bool other, int index = -1, bool swipe = false)
        {
            MillWorkData job = Work;
            if (job == null || !Ready || other && !HasSecond || !CloseToWork(other ? OtherPoint : Point)) return false;
            if (job.Puzzle && other)
            {
                Respond(job, "mill_miss_" + job.Id, job.Actor);
                return false;
            }
            Vector2 target = other ? OtherPoint : Point;
            int speaker = Ticket?.Trader ?? job.Actor;
            if (StationCount > 0)
            {
                if (index < 0 && AtFoldCenter)
                {
                    Respond(job, StationHint, job.Actor);
                    return false;
                }
                if (index < 0) index = Station;
                target = StationPoint(index);
                if (!swipe && !CloseToWork(target)) return false;
                m_speaking = 0;
                if (!UseStation(job, index, out bool complete)) return false;
                if (!complete)
                {
                    m_mall.Wombat.Mover.Face(target);
                    Checkpoint();
                    return true;
                }
                ClearStation();
            }
            if (!m_log.Finished.Add(job.Id)) return false;
            if (other) m_log.Answers.Add(job.Id);
            if (job.Id == "greet_line" && CloudPacks) PackLunch();
            if (job.Id == "intake_low") m_log.WaterLevel = -1;
            if (job.Id == "intake_fill") m_log.WaterLevel = 1;
            if (job.Id == "flow") m_log.WaterLevel = 0;
            m_drag = null;
            DragPosition = null;
            m_mall.Wombat.Mover.Face(target);
            Respond(job, "mill_say_" + job.Id + (other || Remember(job) ? "_b" : ""), job.Reply);
            if (job.Id == "specialty") m_response = ChoseOther("picnic") ? "mill_seed_white" : "mill_seed_red";
            m_answerGuest = speaker;
            Checkpoint();
            return true;
        }

        public StoryActor Partner { get; private set; }
        private int m_speaker;
        private int m_partnerIndex;
        private WombatArea m_location;
        private double m_speaking;
        private bool m_talking;
        private string m_response;
        private Vector2 m_answerSpot;
        private int m_answerGuest;
        private int m_replyActor;

        private void EndConversation()
        {
            if (Partner?.Resident != null && m_mall.Scene?.Cloud == null) m_mall.Stories.Cloud.OnStage = false;
            if (m_talking) Companion = null;
            Partner = null;
            m_talking = false;
            m_location = null;
            m_speaking = 0;
            m_response = null;
        }

        private void Respond(MillWorkData job, string text, int reply)
        {
            m_speaking = m_mall.Village.Config.LineSeconds;
            m_response = text;
            m_answerGuest = Ticket?.Trader ?? job.Actor;
            m_replyActor = reply;
            m_answerSpot = Player;
            m_location = m_mall.Active;
        }

        private StoryActor WalkIn(Resident owner, VisitorTable look, Vector2 dest, float side)
        {
            var nav = m_mall.Active.ClerkNav;
            Vector2 start = dest + new Vector2(0.43f * side, -0.89f);
            return new StoryActor(m_mall.Active, nav.IsWalkable(start) ? start : dest, owner, look);
        }

        private void Approach(StoryActor who, Vector2 anchor, float side, double dt, Vector2? place = null)
        {
            BurrowNav nav = m_mall.Active.ClerkNav;
            Vector2 at = place ?? anchor + new Vector2(side * 1.05f, 0.38f);
            if (!nav.IsWalkable(at) && !nav.TryNearestFree(at, p => Vector2.Distance(p, anchor) < 0.73f,
                m_mall.Village.Config.StoryRange, out at)) at = anchor;
            if (Vector2.DistanceSquared(who.Mover.Destination, at) > 0.12f) who.Go(nav, at, Facing.Down);
            who.Step(dt);
            if (!who.Moving) who.Mover.Face(Player);
        }

        private bool WorkTogether(double dt)
        {
            bool inScene = m_mall.Scene.Beat != StoryBeat.None || m_mall.Scene.Cloud != null;
            if (inScene || m_location != m_mall.Active) EndConversation();
            if (inScene || m_dragArea != m_mall.Active)
            {
                DragPosition = null;
                m_drag = null;
            }
            if (m_mall.Scene.Beat != StoryBeat.None) return false;
            bool afloat = m_mall.Mill.Sailing;
            m_speaking = Math.Max(0, m_speaking - dt);
            bool answering = m_speaking > 0 && Vector2.DistanceSquared(m_answerSpot, Player) < 2.56f;
            MillWorkData job = Work;
            if (afloat)
            {
                // 항해 중에는 징검도 배를 탄다. 노점 손님이 물 위로 따라오지 않는다.
                if (job == null || job.Site != "red" && job.Site != "blue" && job.Id != "dock" && job.Id != "land")
                {
                    EndConversation();
                    return true;
                }
                if (answering && m_replyActor != 3) answering = false;
            }
            if (!afloat && !answering && job == null && PackingLunch && m_mall.Active == Shop &&
                m_mall.Scene.Cloud == null) return LunchTogether(dt);
            if (!afloat && !answering && (job == null || Area != m_mall.Active ||
                Vector2.DistanceSquared(Player, Point) > 12.25f && (!HasSecond || Vector2.DistanceSquared(Player, OtherPoint) > 12.25f)))
            {
                EndConversation();
                return false;
            }
            bool trading = Ticket != null && Area == m_mall.Active;
            int first = answering ? m_answerGuest : Ticket?.Trader ?? job.Actor;
            int actor = answering ? m_replyActor : first;
            int second = answering ? m_replyActor : job.Reply;
            if (!answering && job != null && AtFieldJob) second = first;
            int guest = first == 0 ? second : first;
            int friend = afloat || first == second && first > 0 ? -1 : Math.Min(first, second) == 0 ? 0 : second;
            Vector2 target = answering ? m_answerSpot : AtOther ? OtherPoint : Point;
            if (!m_talking || m_speaker != guest)
            {
                Companion = null;
                m_speaker = guest;
            }
            m_talking = true;
            m_location = m_mall.Active;
            string line = answering ? m_response : Here ? "mill_ask_" + job.Id + (Remember(job) ? "_b" : "") : null;
            if (!answering && Here && StationCount > 0) line = StationHint;
            bool kneading = job?.Folds != null && m_mall.Active == Area;
            bool sluice = job?.Gate != null && m_mall.Active == Area;
            if (trading) target = StationPoint(6);
            if (kneading) target = FoldCenter;
            if (sluice) target = StationPoint(1);
            // 의자와 빵 사이를 걸어도 두 친구는 문 앞 양쪽에서 서로 자리를 지킨다.
            if (!answering && job?.Id == "specialty") target = (StationPoint(0) + StationPoint(1)) * 0.5f;
            bool sharing = answering ? m_response == "mill_say_seat" || m_response == "mill_say_seat_b" : job.Id == "seat" || job.Id == "picnic";
            float side = target.X > 0f ? -1f : 1f;
            if (guest > 0 && !(m_location == Shop && m_guest?.Customer == guest))
            {
                Companion ??= WalkIn(null, Look(guest), target, side);
                if (afloat)
                {
                    Companion.Mover.Place(Player + new Vector2(0.78f, 0.18f));
                    Companion.Mover.Face(Here ? Player : Point);
                }
                else if (sluice) Approach(Companion, target, side, dt, target + Vector2.UnitY * 0.63f);
                else if (trading) Approach(Companion, target, side, dt, target + Vector2.UnitY * 0.36f);
                else Approach(Companion, target, side, dt, sharing ? Hatch + new Vector2(0.18f, 0.66f) : (Vector2?)null);
                Companion.Line = actor == guest ? line : null;
            }
            else Companion = null;

            if (m_partnerIndex != friend || friend > 0 && m_location == Shop && m_guest?.Customer == friend)
            {
                if (Partner?.Resident != null) m_mall.Stories.Cloud.OnStage = false;
                Partner = null;
                m_partnerIndex = friend;
            }
            if (friend >= 0 && !(friend > 0 && m_location == Shop && m_guest?.Customer == friend))
            {
                Resident cloud = friend == 0 ? m_mall.Stories.Cloud : null;
                if (cloud != null) cloud.OnStage = true;
                float position = guest == 0 || Math.Abs(target.X) > 1.15f || answering && m_response == "mill_say_seat" ? side : -side;
                // 상인은 노점을 지킨다. 아래 작업대에서 헤매면 함께 내려온 구름이 옆에서 알려 준다.
                Vector2? helper = trading && NearFruitStand ? StationPoint(2) + new Vector2(1.28f, 1.17f) : (Vector2?)null;
                Partner ??= WalkIn(cloud, cloud?.Look ?? Look(friend), helper ?? target, position);
                Vector2 spacing = new Vector2(m_location == m_mall.Mill ? side * 0.72f : 0f, -1.08f);
                Approach(Partner, position == side && guest != 0 ? target + spacing : target, position, dt,
                    kneading ? target + new Vector2(target.X > 0.2f ? -1.72f : 1.72f, 0.54f)
                    : sluice ? target + new Vector2(-0.99f, 0.71f)
                    : sharing ? Hatch + new Vector2(-1.58f, 0.66f) : helper);
                Partner.Line = actor == friend ? line : null;
                Partner.Sit(answering && m_response == "mill_say_seat");
            }
            return true;
        }
    }
}
