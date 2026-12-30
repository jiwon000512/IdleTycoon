using System;
using System.Collections.Generic;
using GameKit.Events;

namespace ZooTycoon.Core
{
    // 설계 11 3장 · 설계 13 · 설계 16: 곳들(빵집 · 광장 · 농장)을 함께 돌리고, 웜뱃 하나를 곳 사이로 옮긴다.
    // 통로 사물이 낸 Passed를 받아 지금 곳이면 가는 곳(To)으로: 들어가는 곳은 온 곳을 알아 그 문 앞에 세운다(설계 25).
    // 설계 38: 점원 월급날은 모든 곳 공통(Payroll)이라 여기서 곳보다 먼저 돌린다.
    // 설계 39: 농장은 층마다 곳 하나(1층이 아래층을 잇는다). 닫힌 층도 처음부터 곳 목록에 든다. 설계 44: 낚시터(광장 왼쪽 끝 문). 설계 47: 횟집(광장 오른쪽 끝 문, 빵집 ★5부터 연다)
    public sealed class Mall
    {
        private readonly EventBus m_bus;
        private readonly List<WombatArea> m_areas = new List<WombatArea>();
        private readonly List<FarmArea> m_farms = new List<FarmArea>();

        public Wombat Wombat { get; }
        public BakeryArea Bakery { get; }
        public PlazaArea Plaza { get; }
        // 농장 1층. 층 전부는 Farms(위 → 아래)
        public FarmArea Farm { get; }
        public IReadOnlyList<FarmArea> Farms => m_farms;
        public FishingArea Fishing { get; }
        public RestaurantArea Restaurant { get; }
        public IReadOnlyList<WombatArea> Areas => m_areas;
        public Payroll Payroll { get; }
        public Village Village { get; }
        public NeighborStories Stories { get; }
        public MillArea Mill { get; }
        public BakeryChapter Chapter { get; }
        public StoryScene Scene { get; }
        public Delivery Delivery { get; }
        // 짧게 여러 번 접속해도 다음 주문까지 쌓인 비율을 잃지 않는다.
        internal double OfflineOrderProgress { get; set; }
        internal double OfflineDishProgress { get; set; }
        internal OfflineShift Shift { get; }
        private readonly Regulars m_regulars;
        // 설계 54: 퀘스트 사슬 · 오늘의 일 · 「가기」 길잡이
        public QuestLog Quests { get; }
        public DailyBoard Missions { get; }
        public Guide Guide { get; }
        public Mailbox Mailbox { get; }
        public ClerkRequests Requests { get; }
        // 설계 59: 점원 단추는 첫 고용 걸음이 보일 때부터(또는 점원이 있으면)
        public bool ClerksOpen => m_areas.Exists(area => area.Clerks.Count > 0) || Quests.Reached(GoalCounter.k_Hire);
        // 웜뱃이 있는 곳
        public WombatArea Active { get; private set; }

        // 웜뱃은 빵집에서 시작한다. fishing · restaurant 없이 부르면(빵집 · 농장만 보는 테스트) 씨앗 고정 난수로 만든다(다른 곳의 난수 순서를 건드리지 않게).
        // clock은 오늘의 일 하루를 가르는 시계(없으면 기기 시각)
        public Mall(BakeryArea bakery, PlazaArea plaza, FarmArea farm, EventBus bus, FishingArea fishing = null, RestaurantArea restaurant = null, Func<DateTime> clock = null)
        {
            Bakery = bakery;
            Plaza = plaza;
            Farm = farm;
            m_areas.Add(bakery);
            m_areas.Add(plaza);

            for (FarmArea floor = farm; floor != null; floor = floor.Lower)
            {
                m_farms.Add(floor);
                m_areas.Add(floor);
            }

            Fishing = fishing ?? new FishingArea(bakery.Tables, new SeededRandom(0), bakery.Wombat, bus);
            m_areas.Add(Fishing);
            plaza.AddVisited(Fishing);
            Restaurant = restaurant ?? new RestaurantArea(bakery.Wallet, bakery.Tables, new SeededRandom(1), bakery.Wombat, bus, bakery.WideLayout);
            m_areas.Add(Restaurant);
            plaza.AddVisited(Restaurant);
            plaza.AddGate(Restaurant, ShopGateInteractable.k_Id);
            plaza.AddGate(bakery, ShopGateInteractable.k_Id);

            m_bus = bus;
            Wombat = bakery.Wombat;
            Active = bakery;
            Village = new Village(this);
            bakery.Wallet.Village = Village;
            m_areas.Add(Village.First);
            m_areas.Add(Village.Second);
            m_areas.Add(Village.Room);
            Mill = new MillArea(bakery);
            m_areas.Add(Mill);
            plaza.ConnectVillage(Village);
            Delivery = new Delivery(this);
            m_regulars = new Regulars(this);
            Shift = new OfflineShift(bakery.ClerkConfig);
            Payroll = new Payroll(m_areas, bakery.ClerkConfig, Wombat.Worker.Wallet, bus);
            bus.Subscribe<Events.Passed>(Bus_Passed);
            bus.Subscribe<Events.OwnerWorked>(e => Shift.MarkCare(e.Automatic));
            bus.Subscribe<Events.ClerkWoke>(_ => Shift.MarkCare());
            bus.Subscribe<Events.ShopOpened>(_ => SyncDigging());
            Guide = new Guide(this, bus);
            Quests = new QuestLog(this, bakery.Tables, bus, Guide);
            Missions = new DailyBoard(this, bakery.Tables, bus, clock ?? (() => DateTime.Now), () => Quests.Chapter);
            Mailbox = new Mailbox(this, bakery.Tables, bus);
            Requests = new ClerkRequests(this, bakery.Tables, bus);
            Stories = new NeighborStories(this, bus);
            Chapter = new BakeryChapter(this, bus);
            plaza.ConnectMill(Chapter);
            Scene = new StoryScene(this);
            bus.Subscribe<Events.AreaChanged>(_ => Scene.Clear());
            // 숨는 걸음은 보일 때부터 소문(리뷰: 줄이 길기 전에 「줄이 너무 길어」가 나왔다)
            plaza.StepId = () => Quests.Hidden ? null : Quests.Current?.Id;
        }

        // 설계 59: 새 게임은 광장에서, 빵집 문은 닫힌 채(밀로 연다)
        public void StartNew()
        {
            Village.Enabled = true;
            Chapter.Restore(BakeryChapterSave.NewVillage());
            Bakery.CloseGate();
            SyncDigging();
            Start(PlazaArea.k_Id);
        }

        internal void SyncDigging()
        {
            foreach (FarmArea farm in m_farms)
            {
                farm.SetExpansion(Bakery.GateOpen);
            }

            Plaza.SyncOpenShops();
        }

        // 웜뱃을 그 곳 입구에 둔다(새 게임 · 저장에서 돌아올 때)
        public void Start(string areaId)
        {
            WombatArea to = m_areas.Find(area => area.Id == areaId);

            if (to == null || to == Active || to is RoomArea room && room.Owner == null)
            {
                return;
            }

            Active.Leave();
            to.Enter();
            Active = to;
            m_bus.Publish(new Events.AreaChanged(Active));
        }

        // 웜뱃이 어디 있든 곳은 다 돈다
        public void Tick(double dt)
        {
            Shift.Tick(dt, Wombat.Input != System.Numerics.Vector2.Zero);
            Payroll.Tick(dt);

            foreach (WombatArea area in m_areas)
            {
                if (area == Restaurant && Restaurant.Closing)
                {
                    if (Scene.Dining) Restaurant.WalkAtClosing(dt);
                    continue;
                }
                area.Tick(dt);
            }

            m_regulars.Tick(dt);
            Delivery.Tick(dt);
            Wombat.Worker.Wallet.Blessing.Tick(dt);
            Requests.Tick(dt);
            Chapter.Tick(dt);
            Quests.Tick();
            // 마지막 밭을 갈았으면 길잡이가 다음 흙을 찾기 전에 안내를 끝낸다.
            Guide.Tick();
            Stories.Tick();
            Scene.Tick(dt);
            Missions.Tick();
        }

        private void Bus_Passed(Events.Passed e)
        {
            if (e.From != Active)
            {
                return;
            }

            WombatArea to = m_areas.Find(area => area.Id == e.To);
            Active.Leave();
            to.Enter(e.From);
            Active = to;
            m_bus.Publish(new Events.AreaChanged(Active));
        }
    }
}
