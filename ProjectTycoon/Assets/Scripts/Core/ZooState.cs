using System;
using System.Collections.Generic;
using GameKit.Events;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    // 지갑(코인)과 창고(재료, 설계 25). 웜뱃의 일꾼(Worker)이 갖고, 계산대가 값을 넣고 밭이 재료를 넣고 오븐이 재료를 뺀다.
    // 바뀌면 CoinsChanged · ItemsChanged 사건
    public sealed class ZooState
    {
        private readonly EventBus m_bus;
        private readonly Dictionary<string, int> m_items = new Dictionary<string, int>(StringComparer.Ordinal);

        public double Coins { get; private set; }
        // 설계 43: 저장할 창고(재료 id → 개수)
        internal IReadOnlyDictionary<string, int> Items => m_items;
        // 설계 30: 석상 축복(가게 전부에 걸리는 시간제 효과)
        public Blessing Blessing { get; private set; }
        // 설계 31: 유물(칸에 끼운 것만 효과)
        public Relics Relics { get; private set; }
        // 설계 40: 가게 별(별마다 능력 · 마일스톤 상한)
        public Stars Stars { get; private set; }
        public Village Village { get; internal set; }

        private ZooState(double coins, EventBus bus)
        {
            Coins = coins;
            m_bus = bus;
        }

        // 기획서 6.4: 시작 상태 — 코인 350. 설계 25: 창고에는 재료마다 ItemTable start개
        public static ZooState CreateNew(TableSet tables, EventBus bus)
        {
            ZooState state = new ZooState(tables.Get<ConfigTable>(ConfigTable.k_StartCoins).Value, bus);
            state.Blessing = new Blessing(tables, bus);
            state.Relics = new Relics(tables, state, bus);
            state.Stars = new Stars(tables, bus);

            foreach (ItemTable item in tables.GetAll<ItemTable>())
            {
                state.m_items[item.Id] = item.Start;
            }

            return state;
        }

        // 설계 31: 효과 배수. 축복과 유물이 같은 효과면 곱한다(굽기 · 계산 속도 · 빵 값 · 손님 · 자람, 효과 키는 BlessingTable.k_*). 설계 40: 별마다 능력도 곱한다
        public double Scale(string effect)
        {
            return (1d + Blessing.Boost(effect)) * (1d + Relics.Value(effect)) * (1d + Stars.Value(effect));
        }

        // 설계 43: 저장한 지갑 · 창고로 덮는다(표에 없어진 재료도 그대로 둔다. 쓰는 곳이 없을 뿐)
        internal void Restore(double coins, IReadOnlyDictionary<string, int> items)
        {
            Coins = coins;

            foreach (KeyValuePair<string, int> item in items)
            {
                m_items[item.Key] = item.Value;
            }

            OnCoinsChanged();
            OnItemsChanged();
        }

        public void AddCoins(double amount)
        {
            Coins += amount;
            OnCoinsChanged();
        }

        public bool TrySpendCoins(double amount)
        {
            if (Coins < amount)
            {
                return false;
            }

            Coins -= amount;
            OnCoinsChanged();
            return true;
        }

        // 설계 25: 창고에 든 그 재료 수
        public int Count(string itemId)
        {
            m_items.TryGetValue(itemId, out int count);
            return count;
        }

        public void AddItem(string itemId, int count)
        {
            m_items[itemId] = Count(itemId) + count;
            OnItemsChanged();
        }

        // 레시피 재료가 다 있다
        public bool Has(IReadOnlyList<IngredientData> ingredients)
        {
            foreach (IngredientData ingredient in ingredients)
            {
                if (Count(ingredient.Item) < ingredient.Count)
                {
                    return false;
                }
            }

            return true;
        }

        // 레시피만큼 뺀다. 하나라도 모자라면 아무것도 빼지 않고 false
        public bool TrySpendItems(IReadOnlyList<IngredientData> ingredients)
        {
            if (!Has(ingredients))
            {
                return false;
            }

            foreach (IngredientData ingredient in ingredients)
            {
                m_items[ingredient.Item] = Count(ingredient.Item) - ingredient.Count;
            }

            OnItemsChanged();
            return true;
        }

        // 한 가지 재료를 count개 뺀다. 모자라면 빼지 않고 false
        public bool TrySpendItem(string itemId, int count)
        {
            if (Count(itemId) < count)
            {
                return false;
            }

            m_items[itemId] = Count(itemId) - count;
            OnItemsChanged();
            return true;
        }

        private void OnCoinsChanged()
        {
            m_bus.Publish(new Events.CoinsChanged(this));
        }

        private void OnItemsChanged()
        {
            m_bus.Publish(new Events.ItemsChanged(this));
        }
    }
}
