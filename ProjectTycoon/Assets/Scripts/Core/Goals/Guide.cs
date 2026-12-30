using System.Collections.Generic;
using System.Linq;
using GameKit.Events;

namespace ZooTycoon.Core
{
    // 설계 54: 「가기」 길잡이. 대상(곳 id + 사물 종류)까지 곳 사이 통로(문 · 구멍 · 계단)를 넓이 우선으로 잇고(닫힌 문이면 그 문 앞까지)
    // 지금 곳에서 가리킬 것(다음 통로 또는 마지막 사물)을 정한다. 웜뱃은 데려가지 않는다 — 플레이어가 직접 걷는다(2026-10-12 사용자 「자동 이동을 다 없애버리자」).
    // 통로 띠에 닿으면 Passed로 곳이 바뀌고(AreaChanged) 다음을 가리킨다. 가리키는 사물이 대상이 되면(곁에 닿음) Arrived — HUD가 행동 단추를 가리킨다
    public sealed class Guide
    {
        internal const string k_Story = "neighbor_story";
        private const string k_Orchard = "orchard";

        private const string k_Cafe = "cafe";

        public bool TryGuideCafe() => m_mall.Scene.CafePending && !m_mall.Scene.AtCafeArea
            && TryStart(m_mall.Scene.Carrying ? PlazaArea.k_Id : VillageArea.k_Id, null, k_Cafe, null);

        public bool TryGuideOrchard()
        {
            Village village = m_mall.Village;
            if (!village.Open || village.Orchard == OrchardStage.Closed || village.Orchard == OrchardStage.Sunlit && !village.ShareReady)
                return false;
            return village.Connected
                ? TryStart(VillageArea.k_Hill, null, k_Orchard, null)
                : TryStart(VillageArea.k_Id, HomeInteractable.k_Id, k_Orchard, null);
        }

        internal bool ForStory => Active && m_kind == k_Story;

        internal void StopStory()
        {
            if (m_kind == k_Story) Stop();
        }

        private readonly Mall m_mall;
        private readonly EventBus m_bus;
        private string m_area;
        private string m_thing;
        private string m_kind;
        private string m_param;
        private string m_arrivalMenu;
        // 가리키는 사물을 대상으로 우선 잡게 한 곳(바뀌거나 멈추면 푼다)
        private WombatArea m_at;

        public bool Active { get; private set; }
        // 마지막 사물 곁에 닿았다(그 사물이 대상). 멀어지면 풀린다.
        public bool Arrived { get; private set; }
        // 자동으로 꺼내기·채우기·계산을 기다리는 동안에는 사물 메뉴를 누르라고 하지 않는다.
        public bool PointButton
        {
            get
            {
                string action = Arrived ? m_mall.Active.TargetAction?.Id : null;
                if (action == null)
                {
                    return false;
                }

                if (m_kind == GoalCounter.k_Sell)
                {
                    return action == ActionTable.k_Serve;
                }

                if (m_kind == GoalCounter.k_Stock)
                {
                    return Pointed is OvenInteractable oven
                        ? oven.IsEmpty && action == ActionTable.k_Open
                        : action == ActionTable.k_Fill;
                }

                return true;
            }
        }
        // 지금 곳에서 가리키는 것: 다른 곳으로 가는 다음 통로 또는 마지막 사물(곳에 들어가기만 하면 되는 걸음은 null)
        public Interactable Pointed { get; private set; }
        // 다음 통로 너머 마지막 곳 id(화면 끝 이름표). 지금 곳이 마지막 곳이면 null
        public string Toward { get; private set; }

        public Guide(Mall mall, EventBus bus)
        {
            m_mall = mall;
            m_bus = bus;
            bus.Subscribe<Events.AreaChanged>(_ => Bus_AreaChanged());
        }

        // 가기: 곳 · 사물 종류(thing이 null이면 곳에 들어가면 끝)로 길을 잡고 가리킨다. kind · param은 그 종류 중 걸음에 맞는 것 고르기. 갈 곳이 없으면 false
        public bool TryStart(string area, string thing, string kind, string param, string arrivalMenu = null)
        {
            m_area = area;
            m_thing = thing;
            m_kind = kind;
            m_param = param;
            m_arrivalMenu = arrivalMenu;
            Active = true;

            if (Plan())
            {
                return true;
            }

            Stop();
            return false;
        }

        // 걸음이 끝나거나 바뀌면 · 편집 모드에 들면 멈춘다
        public void Stop()
        {
            if (!Active)
            {
                return;
            }

            Prefer(null);
            Active = false;
            Arrived = false;
            Pointed = null;
            Toward = null;
            m_bus.Publish(new Events.GuideChanged(this));
        }

        // 매 프레임: 가리키던 사물이 없어졌으면(치운 똥 등) 다시 고른다. 마지막 사물이 대상이 되면(곁에 닿음) Arrived
        public void Tick()
        {
            if (!Active)
            {
                return;
            }

            if (Pointed != null && (!Pointed.Area.Things.Contains(Pointed) || WorkTargetChanged()))
            {
                if (!Plan())
                {
                    Stop();
                }

                return;
            }

            bool arrived = Pointed != null && Toward == null && m_mall.Active.Target == Pointed;

            if (arrived != Arrived)
            {
                Arrived = arrived;
                m_bus.Publish(new Events.GuideChanged(this));
            }
        }

        // 진열은 오븐과 진열대, 밭 갈기는 흙과 새 밭을 오간다.
        private bool WorkTargetChanged()
        {
            if (Toward != null)
            {
                return false;
            }

            if (m_kind == GoalCounter.k_Stock && Pointed.Area is BakeryArea shop)
            {
                return StockTarget(shop) != Pointed;
            }

            return m_kind == GoalCounter.k_Till && (Pointed is PlotInteractable plot && plot.IsTilled
                || Pointed is DigInteractable && Pointed.Area is FarmArea farm && farm.Plots.Any(p => !p.IsTilled));
        }

        private void Bus_AreaChanged()
        {
            if (Active && m_arrivalMenu != null && m_mall.Active.Id == m_area)
            {
                string menu = m_arrivalMenu;
                Stop();
                m_bus.Publish(new Events.MenuPointed(menu));
                return;
            }

            if (Active && !Plan())
            {
                Stop();
            }
        }

        // 지금 곳에서 가리킬 것을 정한다
        private bool Plan()
        {
            WombatArea here = m_mall.Active;
            if (m_kind == k_Cafe && m_mall.Scene.AtCafeArea) return false;
            if (m_kind == k_Orchard && here == m_mall.Village.Second) return false;
            if (ForStory && m_mall.Stories.Tracked is Resident resident && m_mall.Stories.Here(resident))
            {
                return false;
            }
            List<PassageInteractable> route = Route(here, m_area);

            if (route == null)
            {
                return false;
            }

            if (route.Count > 0)
            {
                Pointed = here is MillArea mill && mill.NearShortcut ? mill.ShortExit : route[0];
                Toward = m_area;
            }
            else
            {
                Pointed = m_thing == null ? null : Pick(here);
                if (ForStory && m_mall.Stories.Tracked is Resident guest && m_mall.Stories.Destination(guest) == m_mall.Village.Room)
                    Pointed = m_mall.Stories.Home(guest);
                Toward = null;

                if (m_thing != null && Pointed == null)
                {
                    return false;
                }
            }

            Prefer(here);
            Arrived = false;
            m_bus.Publish(new Events.GuideChanged(this));
            return true;
        }

        // 가리키는 사물을 그 곳의 대상으로 우선 잡게(곁의 흙 칸이 가로채지 않게). 앞서 잡아 둔 곳은 푼다
        private void Prefer(WombatArea area)
        {
            if (m_at != null)
            {
                m_at.Preferred = null;
            }

            m_at = area;

            if (area != null)
            {
                area.Preferred = Pointed;
            }
        }

        // 그 곳의 그 종류 중 걸음에 알맞은 것(빈 밭 등), 점원 없는 것 먼저(웜뱃이 일할 수 있게, 2026-10-12 사용자), 웜뱃에서 가까운 것
        private Interactable Pick(WombatArea area)
        {
            if (m_kind == k_Orchard)
            {
                // 닫힌 통로 자체를 우선하면 굴길을 파는 단추를 쓸 수 없다.
                Village village = m_mall.Village;
                int index = village.Count < VillageArea.k_Lots ? village.Count : HomeInteractable.k_Tunnel;
                return village.First.Sites.FirstOrDefault(site => site.Index == index);
            }
            if (m_kind == GoalCounter.k_Stock && area is BakeryArea shop)
            {
                return StockTarget(shop);
            }

            Interactable target = area.Things.Where(thing => (thing.Table.Id == m_thing || m_thing == DigInteractable.k_Id && thing is DamInteractable) && GoalCounter.Suits(m_kind, m_param, thing))
                .OrderBy(thing => area.ClerkOf(thing) != null)
                .ThenBy(thing => thing.DistanceTo(m_mall.Wombat.Mover.Position)).FirstOrDefault();

            if (target == null && m_kind == GoalCounter.k_Till && area is FarmArea)
            {
                return area.Things.OfType<DigInteractable>().OrderBy(dig => dig.DistanceTo(m_mall.Wombat.Mover.Position)).FirstOrDefault();
            }

            return target;
        }

        // 진열은 빵을 든 뒤에만 가능하다. 줄을 모을 때는 진열된 빵이 남아도 그쪽에서 기다린다.
        private Interactable StockTarget(BakeryArea shop)
        {
            BreadTable held = shop.Wombat.Worker.Hands.Bread;
            Interactable best = null;
            int priority = -1;
            float distance = float.MaxValue;

            void Consider(Interactable target, int rank)
            {
                float next = target.DistanceTo(shop.Wombat.Mover.Position);
                if (rank > priority || rank == priority && next < distance)
                {
                    best = target;
                    priority = rank;
                    distance = next;
                }
            }

            for (int i = 0; i < shop.Shelves.Count; i++)
            {
                ShelfInteractable shelf = shop.Shelves[i];
                if (held != null)
                {
                    // 채우기 규칙과 같은 순서. 놓을 곳이 없으면 가까운 진열대에서 자리가 나길 기다린다.
                    Consider(shelf, shelf.HasRoomFor(held) ? 2 : shelf.Bread == null ? 1 : 0);
                }
                else if (m_param == null && shelf.Stock > 0)
                {
                    Consider(shelf, 0);
                }
            }

            if (held != null || best != null)
            {
                return best;
            }

            for (int i = 0; i < shop.Ovens.Count; i++)
            {
                OvenInteractable next = shop.Ovens[i];
                if (shop.ClerkOf(next) != null || !next.IsEmpty && m_param != null && next.Bread.Id != m_param)
                {
                    continue;
                }

                Consider(next, next.Ready > 0 ? 2 : next.IsEmpty ? 0 : 1);
            }

            return best;
        }

        // 지금 곳에서 to까지 지나갈 통로들(같은 곳이면 빈 목록). 열린 문으로 못 가면 닫힌 문까지 넣어 찾고, 못 가면 null
        private List<PassageInteractable> Route(WombatArea from, string to)
        {
            return Search(from, to, true) ?? Search(from, to, false);
        }

        private List<PassageInteractable> Search(WombatArea from, string to, bool openOnly)
        {
            Dictionary<WombatArea, PassageInteractable> came = new Dictionary<WombatArea, PassageInteractable> { [from] = null };
            Queue<WombatArea> queue = new Queue<WombatArea>();
            queue.Enqueue(from);

            while (queue.Count > 0)
            {
                WombatArea area = queue.Dequeue();

                if (area.Id == to)
                {
                    List<PassageInteractable> route = new List<PassageInteractable>();

                    for (PassageInteractable passage = came[area]; passage != null; passage = came[passage.Area])
                    {
                        route.Insert(0, passage);
                    }

                    return route;
                }

                foreach (PassageInteractable passage in area.Things.OfType<PassageInteractable>())
                {
                    WombatArea next = m_mall.Areas.FirstOrDefault(a => a.Id == passage.To);

                    if (next == null || came.ContainsKey(next) || openOnly && !passage.IsOpen)
                    {
                        continue;
                    }

                    came[next] = passage;
                    queue.Enqueue(next);
                }
            }

            return null;
        }
    }
}
