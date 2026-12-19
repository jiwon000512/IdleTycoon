using System;
using System.Collections.Generic;
using GameKit.Events;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    // 설계 36 · 68: 광장 행상에게서 별이 다 오르지 않은 유물 하나를 뽑는다(새 유물은 ★1, 가진 유물은 별 +1).
    // 칸에 끼운 유물만 효과가 난다(빈 칸이면 뽑을 때 저절로 끼운다).
    public sealed class Relics
    {
        private readonly ZooState m_wallet;
        private readonly EventBus m_bus;
        private readonly PlazaConfigTable m_config;
        private readonly FishingConfigTable m_fishing;
        private readonly Dictionary<string, int> m_stars = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly RelicTable[] m_slots;
        // 낡은 주판: 끼운 동안 센 계산 수
        private int m_sales;

        public IReadOnlyList<RelicTable> All { get; }
        // 칸(빈 칸은 null)
        public IReadOnlyList<RelicTable> Slots => m_slots;
        // 다음 한 번에 낼 재료와 개수. 조각이 모이면 반짝돌보다 먼저 쓴다.
        public bool UsesShards => m_wallet.Count(m_fishing.ShardItem) >= m_fishing.ShardCost;
        public string Item => UsesShards ? m_fishing.ShardItem : m_config.RelicItem;
        public int Cost => UsesShards ? m_fishing.ShardCost : m_config.RelicCost;
        // 모든 유물의 별이 다 올랐다(더 뽑을 것이 없다)
        public bool Complete => Candidates().Count == 0;

        public Relics(TableSet tables, ZooState wallet, EventBus bus)
        {
            m_wallet = wallet;
            m_bus = bus;
            m_config = tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main);
            m_fishing = tables.Get<FishingConfigTable>(FishingConfigTable.k_Main);
            m_slots = new RelicTable[m_config.RelicSlots];
            All = tables.GetAll<RelicTable>();
        }

        // 설계 43: 저장할 별(유물 id → 별) · 주판 셈
        internal IReadOnlyDictionary<string, int> AllStars => m_stars;
        internal int Sales => m_sales;

        // 저장한 별 · 칸 · 주판 셈으로 덮는다(칸은 앞에서부터, 남는 칸은 빈다)
        internal void Restore(IReadOnlyDictionary<string, int> stars, IReadOnlyList<RelicTable> slots, int sales)
        {
            foreach (KeyValuePair<string, int> pair in stars)
            {
                m_stars[pair.Key] = pair.Value;
            }

            for (int i = 0; i < m_slots.Length; i++)
            {
                m_slots[i] = i < slots.Count ? slots[i] : null;
            }

            m_sales = sales;
        }

        public int Stars(RelicTable relic)
        {
            m_stars.TryGetValue(relic.Id, out int stars);
            return stars;
        }

        public bool IsEquipped(RelicTable relic)
        {
            return Array.IndexOf(m_slots, relic) >= 0;
        }

        public bool TryAddShard()
        {
            if (Complete)
            {
                return false;
            }

            m_wallet.AddItem(m_fishing.ShardItem, 1);
            return true;
        }

        // 뽑은 유물 하나: 별 +1, 칸에 없고 빈 칸이 있으면 끼운다. 더 뽑을 것이 없거나 재료가 모자라면 아무 일 없이 false
        public bool TryDraw(IRandom random)
        {
            List<RelicTable> pool = Candidates();

            if (pool.Count == 0 || !m_wallet.TrySpendItem(Item, Cost))
            {
                return false;
            }

            RelicTable relic = pool[Pick(pool, random)];
            m_stars[relic.Id] = Stars(relic) + 1;
            int free = Array.IndexOf(m_slots, null);

            if (!IsEquipped(relic) && free >= 0)
            {
                m_slots[free] = relic;
            }

            Publish(RelicChange.Drawn, relic);
            return true;
        }

        // 가진 유물을 빈 칸에. 없는 유물 · 이미 끼운 유물 · 빈 칸이 없으면 false
        public bool TryEquip(RelicTable relic)
        {
            int free = Array.IndexOf(m_slots, null);

            if (Stars(relic) == 0 || IsEquipped(relic) || free < 0)
            {
                return false;
            }

            m_slots[free] = relic;
            Publish(RelicChange.Equipped, relic);
            return true;
        }

        public void Unequip(RelicTable relic)
        {
            int slot = Array.IndexOf(m_slots, relic);

            if (slot < 0)
            {
                return;
            }

            m_slots[slot] = null;
            Publish(RelicChange.Equipped, relic);
        }

        // 칸에 끼운 유물 중 그 효과의 지금 별 값(없으면 0)
        public double Value(string effect)
        {
            foreach (RelicTable relic in m_slots)
            {
                if (relic != null && relic.Effect == effect)
                {
                    return ValueAt(relic, Stars(relic));
                }
            }

            return 0d;
        }

        // 별 stars(1부터)일 때 값
        public static double ValueAt(RelicTable relic, int stars)
        {
            return relic.Values[Math.Min(stars, relic.Values.Length) - 1];
        }

        // 낡은 주판: 끼운 동안 계산을 세어 N번째면 true(세기를 처음부터)
        public bool CountSale()
        {
            double every = Value(RelicTable.k_Abacus);

            if (every <= 0d)
            {
                return false;
            }

            m_sales++;

            if (m_sales < every)
            {
                return false;
            }

            m_sales = 0;
            return true;
        }

        private List<RelicTable> Candidates()
        {
            List<RelicTable> pool = new List<RelicTable>();

            foreach (RelicTable relic in All)
            {
                if (Stars(relic) < relic.Values.Length && relic.Weight > 0d)
                {
                    pool.Add(relic);
                }
            }

            return pool;
        }

        private static int Pick(List<RelicTable> pool, IRandom random)
        {
            double total = 0d;

            foreach (RelicTable relic in pool)
            {
                total += relic.Weight;
            }

            double roll = random.NextDouble() * total;

            for (int i = 0; i < pool.Count; i++)
            {
                roll -= pool[i].Weight;

                if (roll < 0d)
                {
                    return i;
                }
            }

            return pool.Count - 1;
        }

        private void Publish(RelicChange change, RelicTable relic)
        {
            m_bus.Publish(new Events.RelicsChanged(this, change, relic));
        }
    }

    // 뽑음(Relic이 들어왔다) · 끼움/뺌
    public enum RelicChange
    {
        Drawn,
        Equipped,
    }
}
