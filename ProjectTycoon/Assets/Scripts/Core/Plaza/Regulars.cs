using System.Linq;

namespace ZooTycoon.Core
{
    // 새 이웃에게 먼저 일을 맡길 시간을 주고, 한 번에 한 명씩 입주 순서대로 초대한다.
    internal sealed class Regulars
    {
        private readonly Mall m_mall;
        private int m_count;
        private int m_next;
        private double m_elapsed;

        public Regulars(Mall mall)
        {
            m_mall = mall;
        }

        public void Tick(double dt)
        {
            Village village = m_mall.Village;
            if (village == null || village.Count == 0)
            {
                return;
            }

            if (m_count != village.Count)
            {
                m_count = village.Count;
                m_next %= m_count;
                m_elapsed = 0d;
            }

            m_elapsed += dt;
            if (m_elapsed < village.Config.VisitSeconds)
            {
                return;
            }

            m_elapsed = 0d;
            // 고용 안내가 떠 있을 때 마지막 후보까지 계산 줄에 서면 직접 계산하기 전에는 고용할 수 없다.
            QuestLog quests = m_mall.Quests;
            if (quests.Current?.Kind == GoalCounter.k_Hire && !quests.Hidden && !quests.IsDone
                && village.Residents.Count(r => !r.IsWorking && !r.IsShopping) <= 1)
            {
                return;
            }

            for (int tried = 0; tried < m_count; tried++)
            {
                Resident resident = village.Residents[m_next];
                m_next = (m_next + 1) % m_count;
                if (resident.IsWorking || resident.IsShopping)
                {
                    continue;
                }

                IShop shop = m_mall.Restaurant.FavoriteOf(resident) != null ? (IShop)m_mall.Restaurant : m_mall.Bakery;
                if (m_mall.Plaza.TryWelcome(resident, shop))
                {
                    return;
                }
            }
        }
    }
}
