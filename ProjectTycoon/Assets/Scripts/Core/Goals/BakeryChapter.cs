using System;
using System.Numerics;
using System.Collections.Generic;
using GameKit.Events;

namespace ZooTycoon.Core
{
    public enum BakeryTask
    {
        None, Hinge, Repair, Plank, Window, Wrap, Accept, Grain, Sift, Pack, Dispatch, Bridge, Mill, Wheel, Awning, Cart, Call, Work
    }

    // 영구 기록과 현재 배달 중인 짐을 함께 담는다. 길 위의 좌표나 손님 객체는 저장하지 않는다.
    public sealed class BakeryChapterSave
    {
        public int Sold, Loaves, Packed, Shipped;
        public int Rabbit, Hedgehog, Penguin;
        public bool OwnerSale, ClerkSale, QueueSeen, CroissantSold, BothDisplayed;
        public bool Hinge, Plank, AtAxle, Window, Opened, Accepted, Equipped, Bridge, Wheel, Awning, Cart, Delegated;
        public bool Wind, Paper, Reserving, Repaired, Grain, Sifted, Bran, Legacy;
        public HashSet<string> Finished;
        public HashSet<string> Answers;
        public bool LastRoute;
        public bool PlainLoad, PicnicSale;
        public int WaterLevel;
        public WheatfieldSave Field;
        public string StationJob;
        public int LargeWater, SmallWater, Folded, Prepared, OrdersServed;
        public double StallCoins;
        public static BakeryChapterSave NewVillage() => new BakeryChapterSave
        {
            Finished = new HashSet<string>(),
            Answers = new HashSet<string>()
        };
        public double[] Seconds = new double[8];
        public double[] Moving = new double[8];
        public double[] HandsOn = new double[8];

        internal BakeryChapterSave Copy()
        {
            var copy = (BakeryChapterSave)MemberwiseClone();
            copy.Finished = Finished == null ? null : new HashSet<string>(Finished);
            copy.Answers = Answers == null ? null : new HashSet<string>(Answers);
            copy.Field = Field?.Copy();
            copy.Seconds = CopyTimes(Seconds);
            copy.Moving = CopyTimes(Moving);
            copy.HandsOn = CopyTimes(HandsOn);
            return copy;
        }

        private static double[] CopyTimes(double[] times) =>
            times?.Length == 8 ? (double[])times.Clone() : new double[8];
    }

    public sealed partial class BakeryChapter
    {
        private readonly Mall m_mall;
        private BakeryChapterSave m_log = new BakeryChapterSave();
        private BakeryArea Shop => m_mall.Bakery;
        private MillOrderData Order => m_mall.Village.Config.MillOrder;
        private PlazaLayout Road => m_mall.Plaza.Layout;
        private Vector2 Player => m_mall.Wombat.Mover.Position;
        private BakeryVisitor m_guest;
        private int m_queue;
        private BakeryTask m_escort;
        public StoryActor Companion { get; private set; }
        public bool Memory => m_mall.Stories.DewInvited;
        public bool WheelDone => m_log.Wheel;
        public bool AwningDone => m_log.Awning;
        public double TotalSeconds
        {
            get
            {
                double total = 0;
                foreach (double value in m_log.Seconds) total += value;
                return total;
            }
        }

        public bool Enabled { get; private set; }
        public bool Active => Enabled && (m_log.Legacy ? Shipped < Total || Friends < RegularTarget || !Finished("returns") : !m_mall.Stories.DewInvited);
        public bool Sealed => Active && !m_log.Legacy && (Stage < 8 || !Finished("table"));
        public bool WaitingForInvitation => Enabled && !m_log.Legacy && !m_mall.Stories.DewInvited;
        public bool CanRevisit => !Enabled && m_mall.Stories.Open && !m_mall.Stories.InvitationPending
            && m_mall.Active == m_mall.Plaza && m_mall.Bakery.GateOpen;
        public bool SideStory => m_log.Legacy;
        public bool WrapPaid => m_log.Rabbit >= 2;
        private bool m_savePending;
        private bool m_touch;
        private WombatArea m_previousArea;
        private Vector2 m_previousPosition;

        // 포인터나 키를 실제로 누른 프레임만 기록한다. 정지한 채로 생각하는 시간은 추정하지 않는다.
        public void RecordInput() => m_touch = true;
        internal void Checkpoint() => m_savePending = true;

        public bool ConsumeCheckpoint()
        {
            bool pending = m_savePending;
            m_savePending = false;
            return pending;
        }

        public bool TryRevisit()
        {
            if (!CanRevisit || Vector2.Distance(Player, Hatch) > m_mall.Village.Config.StoryRange) return false;
            var visit = BakeryChapterSave.NewVillage();
            visit.Legacy = true;
            Restore(visit);
            CheckDisplay();
            Checkpoint();
            return true;
        }
        public int Sold => m_log.Sold;
        public int Loaves => m_log.Loaves;
        public int Shipped => m_log.Shipped;
        public int Packed => m_log.Packed;
        public bool QueueSeen => m_log.QueueSeen;
        public bool ClerkSale => m_log.ClerkSale;
        public bool CroissantSold => m_log.CroissantSold;
        public bool BothDisplayed => m_log.BothDisplayed;
        public int Friends => m_log.Rabbit + m_log.Hedgehog + m_log.Penguin;
        public bool Window => m_log.Window;
        public bool Bridge => m_log.Bridge;
        public bool Repaired => m_log.Repaired;
        public bool Sifted => m_log.Sifted;
        public bool Bran => m_log.Bran;
        public bool Plank => m_log.Plank && !Window;
        public Vector2 Rack => m_log.AtAxle ? Axle : Mill;
        public Vector2 BoardCenter => (Player + (Companion?.Position ?? Player + Vector2.UnitX)) * 0.5f + Vector2.UnitY * 0.23f;

        // 들고 있는 판자를 누르면 가까운 받침에 내려놓는다. 창구에 다다른 뒤엔 설치를 우선한다.
        internal bool TryRestPlank(Vector2 tap)
        {
            if (!Plank || Here || m_mall.Active != m_mall.Plaza || Vector2.Distance(tap, BoardCenter) > 0.56f) return false;
            m_log.Plank = false;
            m_log.AtAxle = Vector2.DistanceSquared(Player, Axle) < Vector2.DistanceSquared(Player, Mill);
            Checkpoint();
            return true;
        }

        public bool PushCart => Task == BakeryTask.Cart && m_mall.Active == m_mall.Plaza && Player.X > Hatch.X + 0.2f;
        public bool Cart => m_log.Cart && m_mall.Active == m_mall.Plaza;
        public bool Wind => m_log.Wind && !m_log.Paper && !m_log.Grain;
        public bool Paper => m_log.Paper || m_log.Grain;
        public bool Delegated => m_log.Delegated;
        public bool FirstStar => Shop.Wallet.Stars.Count(Shop.Id) > 0;
        public int Halfway => Order.LoafLoad * 2;
        public int Total => Halfway + Order.RollLoad * 2;
        public int Load => Shipped < Halfway ? Order.LoafLoad : Order.RollLoad;
        public string Product => PackingLunch ? LunchBread(Math.Min(Packed, Load - 1)) : Shipped < Halfway ? "b01" : "b02";
        public int Need => Halfway > Shipped ? Load : Shipped < Halfway + Load ? Halfway + Load - Shipped : Load;
        public int Farmland => GoalCounter.Prepared("plots", m_mall);
        public int FirstTarget => Order.First;
        public int SaleTarget => Order.Sales;
        public int Plots => Order.Plots;
        public int Ovens => Order.Ovens;
        public int Shelves => Order.Shelves;
        public int RegularTarget => Order.Guests.Count * Order.Visits;
        public double Seconds(int stage) => m_log.Seconds[stage - 1];
        public double Walking(int stage) => m_log.Moving[stage - 1];

        public int Stage
        {
            get
            {
                if (!Active) return 9;
                if (!SideStory)
                {
                    if (!m_log.OwnerSale || Loaves < FirstTarget || !Finished("window")) return 1;
                    if (!QueueSeen || !ClerkSale || !Finished("shift")) return 2;
                    if (Sold < SaleTarget || !FirstStar || !Finished("map")) return 3;
                }
                if (!m_log.Opened) return 4;
                if (!m_log.Accepted || !m_log.Equipped || !Finished("recipe")) return 5;
                if (Shipped < Halfway) return 6;
                if (Shipped < Total || Friends < RegularTarget || !Finished("returns")) return 7;
                return 8;
            }
        }

        internal BakeryChapter(Mall mall, EventBus bus)
        {
            m_mall = mall;
            Shop.Chapter = this;
            foreach (MillWorkData work in Order.Work)
            {
                if (!m_groups.TryGetValue(work.Group, out List<MillWorkData> jobs))
                    m_groups.Add(work.Group, jobs = new List<MillWorkData>());
                jobs.Add(work);
            }
            bus.Subscribe<Events.BakeryVisitorLeft>(e => { if (e.Visitor == m_guest) m_guest = null; });
            bus.Subscribe<Events.LetterRead>(e =>
            {
                if (Active && m_log.Opened && e.Letter.Id == LetterTable.k_MillOrder)
                {
                    m_log.Accepted = true;
                    Checkpoint();
                }
            });
            bus.Subscribe<Events.Stocked>(e =>
            {
                if (m_log.Reserving && e.Bread.Id == Product && Task == BakeryTask.Pack) Pack();
                else CheckDisplay();
            });
        }

        internal BakeryChapterSave Capture() => Enabled ? m_log.Copy() : null;

        internal void Restore(BakeryChapterSave data)
        {
            Enabled = data != null;
            m_log = data?.Copy() ?? new BakeryChapterSave();
            if (m_log.Finished == null) m_log.Field = null;
            RestoreWork();
            RestoreField();
            RestoreStations();
            if (Enabled && !Done("team") && (Shipped > 0 || Packed > 0 || Reserving || Done("separate")))
                m_log.PlainLoad = true;
            if (Enabled && m_log.PlainLoad)
            {
                m_log.Finished.Add("share_pack");
                m_log.Finished.Add("specialty");
            }
            m_previousArea = null;
            m_touch = false;
            Companion = null;
            m_guest = null;
            Road.Crossing = Bridge ? Crossing : (Vector2?)null;
            m_queue = GoalCounter.ParseAfter(Shop.Tables.Get<QuestTable>("q31").After).Need;
            m_savePending = false;
            m_mall.Quests.SetBakeryOrder(Enabled && !SideStory);
        }

        private void CheckDisplay()
        {
            if (!Active || BothDisplayed) return;
            bool first = false, second = false;
            foreach (var shelf in Shop.Shelves)
            {
                if (shelf.Stock == 0) continue;
                if (shelf.Bread.Id == "b01") first = true;
                if (shelf.Bread.Id == "b02") second = true;
            }
            if (first && second) m_log.BothDisplayed = true;
        }

        internal void Tick(double dt)
        {
            Escort(dt);
            if (!Active) return;
            // 오프라인 정산은 진열 이벤트 없이 선반을 채운다.
            if (Reserving && PackingLunch && Task == BakeryTask.Pack && Stock > 0) PackLunch();
            int stage = Stage;
            if (stage > 8) return;
            m_log.Seconds[stage - 1] += dt;
            bool moved = m_previousArea == m_mall.Active && m_previousPosition != Player;
            m_previousArea = m_mall.Active;
            m_previousPosition = Player;
            if (moved) m_log.Moving[stage - 1] += dt;
            if (moved || m_touch || m_mall.Wombat.Busy) m_log.HandsOn[stage - 1] += dt;
            m_touch = false;
            if (!QueueSeen && GoalCounter.Prepared("queue", m_mall) >= m_queue) m_log.QueueSeen = true;
            if (!m_log.Equipped && CroissantSold && BothDisplayed && Shop.Ovens.Count >= Ovens
                && Shop.Shelves.Count >= Shelves && Farmland >= Plots) m_log.Equipped = true;
            if (stage == 8 && !Sealed && m_mall.Stories.Tracked == null && !m_mall.Stories.InvitationPending) m_mall.Stories.Track(m_mall.Stories.Cloud);
        }

        private void Escort(double dt)
        {
            if (WorkTogether(dt)) return;
            if (m_mall.Active != m_mall.Plaza || m_mall.Scene.Beat != StoryBeat.None || !Active)
            {
                Companion = null;
                return;
            }
            BakeryTask task = Task;
            int customer = task switch
            {
                BakeryTask.Repair or BakeryTask.Plank or BakeryTask.Window => 2,
                BakeryTask.Wrap or BakeryTask.Awning => 1,
                BakeryTask.Hinge or BakeryTask.Dispatch or BakeryTask.Bridge or BakeryTask.Mill or BakeryTask.Cart => 3,
                _ => 0
            };
            if (customer == 0 || m_guest?.Customer == customer)
            {
                Companion = null;
                return;
            }
            var nav = Road.WombatNav;
            Vector2 anchor = task == BakeryTask.Cart ? Hatch - Vector2.UnitX * 1.55f : Point;
            if (Plank)
            {
                Vector2 end = Player + Vector2.UnitX * (Player.X > 0f ? -1.62f : 1.62f);
                if (nav.IsWalkable(end)) anchor = end;
                else anchor = Player - Vector2.UnitY * 0.94f;
            }
            else
            {
                Vector2 next = anchor + Vector2.UnitX * (anchor.X > 0 ? -0.78f : 0.78f);
                if (nav.IsWalkable(next)) anchor = next;
            }
            if (m_escort != task || Companion == null)
            {
                m_escort = task;
                Vector2 from = anchor - Vector2.UnitY * 0.96f;
                Companion = new StoryActor(m_mall.Plaza, nav.IsWalkable(from) ? from : anchor, null, Look(customer));
                Companion.Go(nav, anchor, Facing.Down);
            }
            if (Plank && Vector2.Distance(Companion.Mover.Destination, anchor) > 0.44f)
                Companion.Go(nav, anchor, Facing.Right);
            Companion.Step(dt);
            if (!Companion.Moving) Companion.Mover.Face(Player);
            Companion.Line = Here && !Plank ? customer == 1 ? "mill_rabbit_line" :
                customer == 2 ? "mill_hedgehog_line" : task == BakeryTask.Cart ? "mill_cart_line" : "mill_penguin_line" : null;
        }

        // 단골은 실제 손님 한 자리를 쓴다. 나간 뒤에만 다음 얼굴을 부를 수 있다.
        private int NextGuest()
        {
            if (!Active) return 0;
            if (m_log.Rabbit == 0) return 1;
            if ((QueueSeen || SideStory) && m_log.Hedgehog == 0) return 2;
            if ((ClerkSale || SideStory) && m_log.Penguin == 0) return 3;
            if (Window && m_log.Hedgehog == 1) return 2;
            if (Window && m_log.Rabbit == 1) return 1;
            if (BothDisplayed && m_log.Penguin == 1) return 3;
            if (Bridge && m_log.Hedgehog == 2) return 2;
            if (m_log.Wheel && m_log.Awning && m_log.Rabbit == 2) return 1;
            if (Shipped == Total && m_log.Penguin == 2) return 3;
            return 0;
        }

        public string Favorite(int guest) => guest == 3 && m_log.Penguin > 0 || guest == 1 && m_log.Rabbit == 2 ? "b02" : "b01";
        public VisitorTable Look(int guest) =>
            Shop.Tables.Get<VisitorTable>(guest <= Order.Guests.Count ? Order.Guests[guest - 1] : Order.Traders[guest - Order.Guests.Count - 1]);
        public int Guest => m_guest?.Customer ?? NextGuest();

        internal int Book()
        {
            if (!Active || Stage >= 8 || m_guest != null || Shop.Evaluation.Running) return 0;
            return NextGuest();
        }

        internal void Arrive(BakeryVisitor visitor) => m_guest = visitor;

        internal void Paid(BakeryVisitor visitor, bool clerk)
        {
            if (!Active || Stage >= 8) return;
            if (PackingLunch && !PicnicSale)
            {
                m_log.PicnicSale = true;
                Checkpoint();
            }
            m_log.Sold += visitor.Quantity;
            if (clerk) m_log.ClerkSale = true;
            else m_log.OwnerSale = true;
            if (visitor.Bread.Id == "b01") m_log.Loaves += visitor.Quantity;
            if (visitor.Bread.Id == "b02") m_log.CroissantSold = true;
            int guest = visitor.Customer;
            if (guest == 0 || visitor != m_guest || visitor.Bread.Id != Favorite(guest)) return;
            if (guest == 1) m_log.Rabbit++;
            else if (guest == 2) m_log.Hedgehog++;
            else m_log.Penguin++;
            Checkpoint();
        }

        // 창구는 빵집 문, 샛길은 첫 둑 위 양쪽 물가와 농장 문을 잇는다.
        public Vector2 Axle => new Vector2(-Road.Stream.XMax - 0.12f, (Road.StairsFloor.Y + Crossing.Y) * 0.5f);
        public Vector2 Hatch => m_mall.Plaza.BakeryDoor.Floor + new Vector2(1.27f, -0.65f);
        public Vector2 Crossing => new Vector2(0f, m_mall.Plaza.BakeryDoor.Floor.Y - 0.75f);
        public Vector2 Mill => Road.DoorTo(m_mall.Farm.Id).Floor + new Vector2(-1.07f, -0.72f);
        public Vector2 Water => new Vector2(Road.Stream.XMax + 0.38f, Crossing.Y);
        public Vector2 Porch => Road.StairsFloor + new Vector2(-1.37f, -0.88f);
        public Vector2 Bench => Shop.Layout.HoleFloor + new Vector2(1.27f, -1.03f);
        public Vector2 Drop => m_log.Wheel || !m_log.Awning &&
            (Started("dry") || !Started("shelf") && Nearer(Porch, Mill)) ? Porch : Mill;
        private bool Nearer(Vector2 a, Vector2 b)
        {
            float near = Vector2.DistanceSquared(Player, a);
            float far = Vector2.DistanceSquared(Player, b);
            // 거친 가루는 수레꾼이, 고운 가루는 처마 밑 일행이 먼저 기다린다. 가까이 가면 순서를 바꿀 수 있다.
            if (Math.Min(near, far) > m_mall.Village.Config.StoryRange * m_mall.Village.Config.StoryRange)
                return !Bran;
            return near < far;
        }
        public BakeryTask Task
        {
            get
            {
                int stage = Stage;
                if (Work != null) return BakeryTask.Work;
                if (stage == 4)
                {
                    if (!m_log.Hinge) return BakeryTask.Hinge;
                    if (!m_log.Repaired) return BakeryTask.Repair;
                    if (!m_log.Plank) return BakeryTask.Plank;
                    return !Window ? BakeryTask.Window : BakeryTask.Wrap;
                }
                if (stage == 5 && !m_log.Accepted) return BakeryTask.Accept;
                if (stage != 6 && stage != 7) return BakeryTask.None;
                if (Shipped >= Total) return BakeryTask.Call;
                if (Shipped == Order.LoafLoad && !m_log.Sifted) return m_log.Grain ? BakeryTask.Sift : BakeryTask.Grain;
                if (Packed < Need) return BakeryTask.Pack;
                if (NeedsSale) return BakeryTask.None;
                if (Shipped == 0) return BakeryTask.Dispatch;
                if (stage == 6) return !Bridge ? BakeryTask.Bridge : BakeryTask.Mill;
                if (!m_log.Awning || !m_log.Wheel) return Drop == Porch ? BakeryTask.Awning : BakeryTask.Wheel;
                return m_log.LastRoute || m_log.Cart ? BakeryTask.Mill : BakeryTask.Cart;
            }
        }

        public WombatArea Area => Work is MillWorkData work ? SiteArea(work.Site)
            : Task == BakeryTask.Pack ? Shop : Task == BakeryTask.Wheel ? m_mall.Mill : m_mall.Plaza;
        public Vector2 Point
        {
            get
            {
                if (Work != null) return StationCount > 0 ? StationPoint(Station) : WorkPoint(false);
                Vector2 at = Task switch
                {
                    BakeryTask.Hinge => Water,
                    BakeryTask.Repair => Axle,
                    BakeryTask.Grain => Mill,
                    BakeryTask.Sift => Axle,
                    BakeryTask.Plank => Rack,
                    BakeryTask.Pack => Bench,
                    BakeryTask.Bridge => Crossing - Vector2.UnitX * 0.99f,
                    BakeryTask.Mill => m_log.Delegated ? Hatch : Mill,
                    BakeryTask.Awning => Porch,
                    BakeryTask.Wheel => MillStation("2d"),
                    _ => Hatch
                };
                var nav = Area.ClerkNav;
                if (!nav.IsWalkable(at) && nav.TryNearestFree(at, _ => false, m_mall.Village.Config.StoryRange, out Vector2 free))
                    return free;
                return at;
            }
        }

        public bool Here => Task != BakeryTask.None && Area == m_mall.Active && (Work != null ? CloseToWork(Point) || HasSecond && CloseToWork(OtherPoint)
                : Vector2.Distance(Player, Point) <= m_mall.Village.Config.StoryRange);
        public int Stock => Shop.StockOf(Shop.Tables.Get<BreadTable>(Product));
        public bool Ready => Here && (Task switch
        {
            BakeryTask.Accept => false,
            BakeryTask.Wrap => WrapPaid,
            BakeryTask.Pack => true,
            BakeryTask.Call => m_guest == null && NextGuest() != 0 && Shop.CanAdmit && !Shop.Evaluation.Running,
            _ => true
        });

        public bool Reserving => m_log.Reserving;
        public bool TryPaper()
        {
            if (!Wind || m_mall.Active != m_mall.Plaza || Vector2.Distance(Player, Porch) > m_mall.Village.Config.StoryRange) return false;
            m_log.Paper = true;
            Checkpoint();
            return true;
        }

        private void Pack()
        {
            if (PackingLunch)
            {
                PackLunch();
                return;
            }
            m_log.Reserving = true;
            foreach (var shelf in Shop.Shelves)
            {
                while (Packed < Need && shelf.Bread?.Id == Product && shelf.TryPick()) m_log.Packed++;
            }
            m_log.Reserving = Packed < Need;
            if (Packed == Need && Shipped == Order.LoafLoad) m_log.Cart = true;
            Checkpoint();
        }

        public bool TryUnpack()
        {
            if (m_mall.Active != Shop || Packed <= 0 || m_log.Cart || Vector2.Distance(Player, Bench) > m_mall.Village.Config.StoryRange) return false;
            if (PackingLunch) return UnpackLunch();
            var bread = Shop.Tables.Get<BreadTable>(Product);
            int before = Packed;
            foreach (var shelf in Shop.Shelves)
                if (Packed > 0) m_log.Packed -= shelf.Put(bread, Packed);
            m_log.Reserving = false;
            if (before > Packed) Checkpoint();
            return before > Packed;
        }

        private void HandOver(int count)
        {
            double pay = Shop.Tables.Get<BreadTable>(Product).Price * count;
            if (PackingLunch)
            {
                pay = (count - PicnicRolls) * Shop.Tables.Get<BreadTable>("b01").Price +
                    PicnicRolls * Shop.Tables.Get<BreadTable>("b02").Price;
            }
            m_log.Packed -= count;
            m_log.Shipped += count;
            m_log.Cart = false;
            if (Shipped == Total) pay += Order.Bonus;
            Shop.Wallet.AddCoins(pay);
        }

        public void Guide()
        {
            if (NeedsSale) m_mall.Guide.TryStart(Shop.Id, CounterInteractable.k_Id, GoalCounter.k_Sell, null);
            else if (Work != null) m_mall.Guide.TryStart(Area.Id, null, null, null);
            else if (Task == BakeryTask.Accept)
                Shop.Bus.Publish(new Events.MenuPointed(QuestTable.k_MenuMail));
            else if (Task == BakeryTask.Wrap && !WrapPaid || Task == BakeryTask.Call && m_guest != null || Stage <= 3)
                m_mall.Guide.TryStart(Shop.Id, CounterInteractable.k_Id, GoalCounter.k_Sell, null);
            else if (Task != BakeryTask.None)
                m_mall.Guide.TryStart(Area.Id, null, null, null);
            else if (Stage == 5)
            {
                string area = Farmland < Plots ? m_mall.Farm.Id : Shop.Id;
                if (m_mall.Active.Id != area) m_mall.Guide.TryStart(area, null, null, null);
                else if (Farmland < Plots || Shop.Ovens.Count < Ovens || Shop.Shelves.Count < Shelves)
                    Shop.Bus.Publish(new Events.MenuPointed(QuestTable.k_MenuEdit));
                else m_mall.Guide.TryStart(Shop.Id, OvenInteractable.k_Id, GoalCounter.k_Bake, null);
            }
        }

        internal bool Act(bool carry = false)
        {
            if (!Ready) return false;
            switch (Task)
            {
                case BakeryTask.Work: return DoWork(carry);
                case BakeryTask.Hinge: m_log.Hinge = true; break;
                case BakeryTask.Repair: m_log.Repaired = true; break;
                case BakeryTask.Plank: m_log.Plank = true; break;
                case BakeryTask.Grain: m_log.Grain = true; break;
                case BakeryTask.Sift:
                    m_log.Sifted = true;
                    m_log.Bran = carry || Player.X < Axle.X;
                    break;
                case BakeryTask.Window:
                    m_log.Window = true;
                    m_log.Wind = true;
                    break;
                case BakeryTask.Wrap:
                    m_log.Opened = true;
                    m_mall.Mailbox.OpenWindow();
                    break;
                case BakeryTask.Pack:
                    if (Reserving && Stock == 0) m_log.Reserving = false;
                    else Pack();
                    break;
                case BakeryTask.Dispatch: HandOver(Packed); break;
                case BakeryTask.Bridge:
                    Road.Crossing = Crossing;
                    m_log.Bridge = true;
                    m_log.Cart = true;
                    break;
                case BakeryTask.Mill: HandOver(Packed); break;
                case BakeryTask.Wheel:
                case BakeryTask.Awning:
                    if (Task == BakeryTask.Wheel) m_log.Wheel = true;
                    else m_log.Awning = true;
                    HandOver(Order.RollLoad / 2);
                    break;
                case BakeryTask.Cart:
                    m_log.LastRoute = true;
                    m_log.Cart = carry;
                    m_log.Delegated = !carry;
                    break;
                case BakeryTask.Call:
                    Shop.Admit(Look(NextGuest()));
                    break;
                default: return false;
            }
            Checkpoint();
            return true;
        }
    }
}
