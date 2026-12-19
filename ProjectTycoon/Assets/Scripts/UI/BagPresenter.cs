using System;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    // 설계 55·70: 가방은 마지막으로 본 탭을 연다. 창고와 낚시 도감은 같은 격자를 쓰고 유물은 별도 팝업을 쓴다.
    public sealed class BagPresenter : IDisposable
    {
        public const int k_Items = 0;
        public const int k_Relics = 1;
        public const int k_FishBook = 2;
        public const int k_Settings = 3;

        private readonly InventoryView m_itemsView;
        private readonly RelicView m_relicsView;
        private readonly InventoryPresenter m_items;
        private readonly RelicPresenter m_relics;
        private readonly string[] m_labels;
        private int m_last = k_Items;

        public BagPresenter(InventoryView itemsView, RelicView relicsView, InventoryPresenter items, RelicPresenter relics, TableSet tables)
        {
            m_itemsView = itemsView;
            m_relicsView = relicsView;
            m_items = items;
            m_relics = relics;
            m_labels = new[] { tables.Text("inventory_title"), tables.Text("relic_title"), tables.Text("fish_book"), tables.Text("bag_settings") };
            m_itemsView.OpenClicked += Open;
            m_itemsView.BagTabs.Clicked += Show;
            m_relicsView.BagTabs.Clicked += Show;
        }

        public void Dispose()
        {
            m_itemsView.OpenClicked -= Open;
            m_itemsView.BagTabs.Clicked -= Show;
            m_relicsView.BagTabs.Clicked -= Show;
        }

        public void Open()
        {
            Show(m_last);
        }

        public void Show(int tab)
        {
            m_last = tab;

            if (tab == k_Relics)
            {
                m_itemsView.Close();
                m_relics.Open();
            }
            else
            {
                m_relicsView.Close();
                m_items.Open(tab == k_FishBook, tab == k_Settings);
            }

            m_itemsView.BagTabs.Show(tab, m_labels);
            m_relicsView.BagTabs.Show(tab, m_labels);
        }
    }
}
