using System;

namespace ZooTycoon.Core
{
    // 설계 13: 행동하는 쪽이 든 물건. 지금은 빵 한 종류 × 개수(설계 09: 웜뱃이 드는 빵 수 = ConfigTable carryCapacity)
    public sealed class Hands
    {
        private bool m_kitchen;
        internal BreadTable StoredBread { get; private set; }
        internal int StoredCount { get; private set; }
        public BreadTable Bread => m_kitchen ? null : StoredBread;
        public int Count => m_kitchen ? 0 : StoredCount;
        public int Capacity { get; }
        // 설계 47: 횟집 주문 하나(그 손님 몫) — 수조에서 꺼낸 날 물고기(Cut 전) 또는 뜬 회 접시(Cut 뒤). 빵과 같이 들지 않는다
        public RestaurantVisitor Order { get; private set; }
        public bool Empty => Count == 0 && Order == null;

        // 든 것이 바뀌었다. 인자는 들거나 내려놓은 사물(오븐·진열대). 화면이 그 사물과 손 사이에 빵을 날린다
        public event Action<Interactable> Changed;

        public Hands(int capacity)
        {
            Capacity = capacity;
        }

        // 더 들 수 있는 수. 다른 빵을 들고 있으면 0
        public int SpaceFor(BreadTable bread)
        {
            return !m_kitchen && Order == null && (Bread == null || Bread == bread) ? Capacity - Count : 0;
        }

        // 설계 72. 종류가 다른 빵으로 진열대가 차 있어도 회를 나를 수 있게, 횟집에서만 빵을 맡긴다.
        internal void SetKitchen(bool kitchen)
        {
            if (m_kitchen != kitchen)
            {
                m_kitchen = kitchen;
                OnChanged(null);
            }
        }

        internal void RestoreBread(BreadTable bread, int count)
        {
            StoredCount = bread == null ? 0 : Math.Clamp(count, 0, Capacity);
            StoredBread = StoredCount == 0 ? null : bread;
            OnChanged(null);
        }

        public void Add(BreadTable bread, int count, Interactable from)
        {
            StoredBread = bread;
            StoredCount += count;
            OnChanged(from);
        }

        // 다 내려놓으면 빈손
        public void Remove(int count, Interactable to)
        {
            StoredCount -= count;

            if (Count == 0)
            {
                StoredBread = null;
            }

            OnChanged(to);
        }

        // 설계 47: 수조에서 물고기를 · 도마에서 뜬 접시를 들고(from) 도마 · 탁자에 놓는다(to)
        public void HoldOrder(RestaurantVisitor order, Interactable from)
        {
            Order = order;
            OnChanged(from);
        }

        public void DropOrder(Interactable to)
        {
            Order = null;
            OnChanged(to);
        }

        private void OnChanged(Interactable at)
        {
            Changed?.Invoke(at);
        }
    }
}
