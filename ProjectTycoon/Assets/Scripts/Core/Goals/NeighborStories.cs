using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GameKit.Events;

namespace ZooTycoon.Core
{
    // 집터나 고용 순서가 바뀌어도 부탁은 이웃에게 남는다.
    public enum StoryStage { First, Second, Waiting, Done }
    public enum CheckoutLesson { None, FirstSale, Hire }

    public sealed class NeighborStories
    {
        public const string k_Cloud = "neighbor_cloud";
        public const string k_Moss = "neighbor_moss";
        public const string k_Pebble = "neighbor_pebble";
        public const string k_Dew = "neighbor_dew";
        public const string k_Acorn = "neighbor_acorn";
        public const string k_Mist = "neighbor_mist";
        public static IReadOnlyList<string> Ids { get; } = Array.AsReadOnly(new[]
            { k_Cloud, k_Moss, k_Pebble, k_Dew, k_Acorn, k_Mist });

        private readonly Mall m_mall;
        private readonly Village m_village;
        private Vector2? m_grains;
        public bool Open { get; private set; }
        public Resident Tracked { get; private set; }
        public string Bread { get; private set; }
        public Resident Cloud { get; }
        public Resident Dew { get; }
        public Resident Moss { get; }
        public bool DewInvited { get; private set; }
        public CheckoutLesson ReadLesson { get; private set; }
        public bool InvitationPending => Open && Bread != null && !DewInvited;
        public Vector2 InvitationPoint => m_mall.Plaza.BakeryDoor.Floor + new Vector2(1.05f, -0.48f);
        public bool CanInviteDew => InvitationPending && m_mall.Active == m_mall.Plaza && Near(InvitationPoint);
        public bool SupperSeen { get; private set; }
        public int Finished => m_village.Residents.Count(r => r.Story == StoryStage.Done);
        public bool SupperReady => m_village.WishesOpen && Finished == m_village.Count;
        public Vector2 Table => m_mall.Plaza.Layout.StairsFloor + new Vector2(-2.01f, -0.95f);
        public Vector2 Lantern => m_mall.Plaza.Layout.BankExit(-1) - new Vector2(0f, 1.22f);
        public bool AtTable => m_mall.Active == m_mall.Plaza && Near(Table);
        public event Action<Resident> Welcomed;
        public event Action<Resident> Completed;

        internal NeighborStories(Mall mall, EventBus bus)
        {
            m_mall = mall;
            m_village = mall.Village;
            Cloud = m_village.Roster.First(r => r.Id == k_Cloud);
            Dew = m_village.Roster.First(r => r.Id == k_Dew);
            Moss = m_village.Roster.First(r => r.Id == k_Moss);
            bus.Subscribe<Events.ClerkHired>(e =>
            {
                if (e.Clerk.Thing is CounterInteractable && m_village.Enabled)
                {
                    Open = true;
                }
            });
            bus.Subscribe<Events.Harvested>(e => Harvested(e.Crop));
            bus.Subscribe<Events.DishServed>(_ => Served());
            bus.Subscribe<Events.CastThrown>(Bus_CastThrown);
        }

        public CheckoutLesson Lesson
        {
            get
            {
                BakeryArea shop = m_mall.Bakery;
                if (Open || !m_village.Enabled || m_mall.Active != shop || !shop.GateOpen) return CheckoutLesson.None;
                if (shop.Restored) return ReadLesson == CheckoutLesson.Hire ? CheckoutLesson.None : CheckoutLesson.Hire;
                if (ReadLesson == CheckoutLesson.FirstSale) return CheckoutLesson.None;
                for (int i = 0; i < shop.Shelves.Count; i++)
                    if (shop.Shelves[i].Stock > 0) return CheckoutLesson.FirstSale;
                for (int i = 0; i < shop.Visitors.Count; i++)
                    if (shop.Visitors[i].CarriesBread) return CheckoutLesson.FirstSale;
                return CheckoutLesson.None;
            }
        }

        public bool TryReadLesson(CheckoutLesson step)
        {
            if (step == CheckoutLesson.None || step != Lesson) return false;
            ReadLesson = step;
            return true;
        }

        internal void Harvested(CropTable crop)
        {
            if (crop.Id == "strawberry") FinishWaiting(k_Moss);
        }

        internal void Served() => FinishWaiting(k_Dew);

        internal void MovedIn(Resident resident)
        {
            Welcomed?.Invoke(resident);
        }

        // 다른 이웃이 계산을 맡아도 구름은 친구로 찾아온다. 집과 일자리는 그대로 둔다.
        public bool Available(Resident r)
        {
            if (r == Cloud) return Open;
            return r != null && m_village.Find(r.Id) == r && (Open || r != m_village.Residents[0]);
        }

        public bool TryInviteDew()
        {
            if (!CanInviteDew) return false;
            DewInvited = true;
            m_mall.Chapter.Checkpoint();
            return true;
        }

        public bool Unlocked(Resident r)
        {
            if (!Available(r) || r == Cloud && m_mall.Chapter.Sealed) return false;
            if (r.Story != StoryStage.Second) return true;
            switch (r.Id)
            {
                case k_Cloud: return m_mall.Bakery.UnlockedBreads.Any(b => b.Id == "b02");
                case k_Moss: return m_mall.Farm.UnlockedCrops.Any(c => c.Id == "strawberry");
                case k_Pebble: return m_mall.Bakery.UnlockedBreads.Any(b => b.Id == "b03");
                case k_Dew: return m_village.RestaurantOpen;
                case k_Mist: return m_village.FishingOpen;
                default: return true;
            }
        }

        public HomeInteractable Home(Resident r)
        {
            if (r == null) return null;
            foreach (HomeInteractable site in m_village.First.Sites)
                if (site.Owner == r) return site;
            foreach (HomeInteractable site in m_village.Second.Sites)
                if (site.Owner == r) return site;
            return null;
        }

        public WombatArea Destination(Resident r)
        {
            bool first = r.Story == StoryStage.First;
            switch (r.Id)
            {
                case k_Cloud: return m_mall.Bakery;
                case k_Moss: return m_mall.Farm;
                case k_Pebble: return first ? Home(r).Area : m_mall.Bakery;
                case k_Dew: return first ? m_village.Room : m_mall.Restaurant;
                case k_Acorn: return first ? m_mall.Farm : m_mall.Plaza;
                default: return first ? m_mall.Plaza : m_mall.Fishing;
            }
        }

        public bool Here(Resident r) => Destination(r) == m_mall.Active
            && (m_mall.Active != m_village.Room || m_village.Room.Owner == r);

        // 시설을 보관하거나 옮겨도 현재 배치에서 쪽지 자리를 찾는다.
        public Vector2 Point(Resident r)
        {
            bool first = r.Story == StoryStage.First;
            switch (r.Id)
            {
                case k_Cloud when !first:
                    if (m_mall.Bakery.Counters.Count > 0) return m_mall.Bakery.Counters[0].Position;
                    goto case k_Cloud;
                case k_Pebble when first: return Home(r).Position;
                case k_Pebble:
                case k_Cloud:
                    return Shelf?.Position ?? m_mall.Bakery.Layout.HoleFloor;
                case k_Dew when first: return new Vector2(-1.85f, -9.25f);
                case k_Dew:
                    return m_mall.Restaurant.Boards.Count > 0 ? m_mall.Restaurant.Boards[0].Position : m_mall.Restaurant.Layout.HoleFloor;
                case k_Acorn when !first: return m_grains ?? m_mall.Plaza.Layout.StairsFloor + new Vector2(1.52f, -0.7f);
                case k_Mist when first: return Lantern;
                case k_Mist: return ReedBank;
                default:
                    return m_mall.Farm.Plots.Count > 0 ? m_mall.Farm.Plots[0].Position : m_mall.Farm.Layout.HoleFloor;
            }
        }

        public ShelfInteractable Shelf
        {
            get
            {
                ShelfInteractable nearest = null;
                float best = float.PositiveInfinity;
                var shelves = m_mall.Bakery.Shelves;
                for (int i = 0; i < shelves.Count; i++)
                {
                    float distance = Vector2.DistanceSquared(shelves[i].Position, m_mall.Wombat.Mover.Position);
                    if (distance >= best) continue;
                    best = distance;
                    nearest = shelves[i];
                }
                return nearest;
            }
        }

        public bool NeedsShelf(Resident r) => ((r.Id == k_Pebble && r.Story == StoryStage.Second)
            || (r.Id == k_Cloud && r.Story == StoryStage.First)) && m_mall.Bakery.Shelves.Count == 0;

        public Vector2 ReedBank
        {
            get
            {
                NavRect land = m_mall.Fishing.Layout.LandOf(0);
                return new Vector2(land.XMax, (land.YMax + land.YMin) * 0.5f);
            }
        }

        private bool Near(Vector2 point) => Vector2.Distance(m_mall.Wombat.Mover.Position, point) <= m_village.Config.StoryRange;

        public bool CanAct(Resident r) => Unlocked(r) && (r.Story == StoryStage.First || r.Story == StoryStage.Second)
            && Here(r) && !NeedsShelf(r) && Near(Point(r));

        public bool Track(Resident r)
        {
            if (!Unlocked(r) || r.Story == StoryStage.Done) return false;
            Tracked = r;
            m_mall.Guide.Stop();
            if (!Here(r))
            {
                WombatArea destination = Destination(r);
                if (destination == m_village.Room) destination = Home(r).Area;
                m_mall.Guide.TryStart(destination.Id, null, Guide.k_Story, null);
            }
            return true;
        }

        public void Stop()
        {
            Tracked = null;
            m_mall.Guide.StopStory();
        }

        public int Actions(Resident r)
        {
            if (r.Id == k_Dew && r.Story == StoryStage.Second) return 2;
            if (r.Id == k_Acorn && r.Story == StoryStage.First) return m_village.Config.GrainCount;
            return 1;
        }

        // 그림을 누르는 도중 닫으면 장면만 다시 본다. 선택·이동·실제 작업은 한 번만 확정한다.
        public bool TryAct(Resident r, StoryStage expected, string bread = null)
        {
            if (!CanAct(r) || r.Story != expected) return false;
            if (expected == StoryStage.First)
            {
                r.Story = StoryStage.Second;
                if (r == Cloud) m_mall.Chapter.Checkpoint();
                Stop();
                return true;
            }
            if (r.Id == k_Cloud)
            {
                if (bread != "b01" && bread != "b02") return false;
                Bread = bread;
                m_mall.Chapter.Checkpoint();
            }
            if (r.Id == k_Cloud || r.Id == k_Pebble || r.Id == k_Dew && m_mall.Restaurant.Restored)
            {
                r.Story = StoryStage.Done;
                Stop();
                return true;
            }
            r.Story = StoryStage.Waiting;
            if (r.Id == k_Acorn) m_grains = m_mall.Wombat.Mover.Position;
            Track(r);
            return true;
        }

        private void Bus_CastThrown(Events.CastThrown e)
        {
            if (e.Fishing == m_mall.Active && e.Fishing.Pulling == null &&
                e.Fishing.Layout.IslandAt(m_mall.Wombat.Mover.Position, out bool bridge)?.Index == 0 && !bridge && Near(ReedBank))
            {
                FinishWaiting(k_Mist);
            }
        }

        internal void Tick()
        {
            if (m_mall.Active != m_mall.Plaza)
            {
                m_grains = null;
                return;
            }
            Resident bird = m_village.Find(k_Acorn);
            if (bird?.Story != StoryStage.Waiting) return;
            if (!m_grains.HasValue)
            {
                if (Near(Point(bird))) m_grains = m_mall.Wombat.Mover.Position;
                return;
            }
            if (Vector2.Distance(m_grains.Value, m_mall.Wombat.Mover.Position) >= m_village.Config.StepBack)
            {
                m_grains = null;
                FinishWaiting(k_Acorn);
            }
        }

        private void FinishWaiting(string id)
        {
            Resident owner = m_village.Find(id);
            if (owner?.Story != StoryStage.Waiting) return;
            owner.Story = StoryStage.Done;
            if (Tracked == owner) Stop();
            Completed?.Invoke(owner);
        }

        public void GuideToSupper()
        {
            Stop();
            if (m_mall.Active != m_mall.Plaza)
                m_mall.Guide.TryStart(PlazaArea.k_Id, null, Guide.k_Story, null);
        }

        public bool TryFinishSupper()
        {
            if (!SupperReady || SupperSeen || !AtTable) return false;
            SupperSeen = true;
            return true;
        }

        internal static StoryStage RestoredStage(string id, StoryStage stage)
        {
            if (stage == StoryStage.Waiting && (id == k_Cloud || id == k_Pebble)) return StoryStage.Second;
            return (uint)stage <= (uint)StoryStage.Done ? stage : StoryStage.First;
        }

        internal void Restore(VillageSave data)
        {
            m_mall.Scene.Clear();
            Stop();
            m_grains = null;
            Open = (data?.StoriesOpen ?? m_village.Count > 0)
                || (m_village.Enabled && m_mall.Bakery.Clerks.Any(c => c.Thing is CounterInteractable));
            ReadLesson = data?.ReadLesson ?? CheckoutLesson.None;
            if (m_village.Find(k_Cloud) == null)
                Cloud.Story = Open ? RestoredStage(k_Cloud, data?.GuestCloudStory ?? StoryStage.First) : StoryStage.First;
            Bread = null;
            if (Cloud.Story == StoryStage.Done)
            {
                if (data?.SupperBread == "b01" || data?.SupperBread == "b02") Bread = data.SupperBread;
                else Cloud.Story = StoryStage.Second;
            }
            // 이미 서빙한 옛 저장에 남아 있는 대기만 정리한다. 다시 보상이나 완료 이벤트를 발생시키지 않는다.
            if (Dew.Story == StoryStage.Waiting && m_mall.Restaurant.Restored) Dew.Story = StoryStage.Done;
            Resident tracked = data?.TrackedStory == k_Cloud ? Cloud : m_village.Find(data?.TrackedStory);
            if (Unlocked(tracked) && tracked.Story != StoryStage.Done) Track(tracked);
            SupperSeen = SupperReady && data?.SupperSeen == true;
            // 초대 기록이 없던 버전에서 저녁상을 본 마을만 초대를 마친 것으로 친다.
            DewInvited = Bread != null && (data?.DewInvited ?? SupperSeen);
        }
    }
}
