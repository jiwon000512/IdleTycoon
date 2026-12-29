using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GameKit.Events;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    public interface IDeviceSettings
    {
        int Music { get; }
        int Effects { get; }
        bool Vibration { get; }
        void AdjustMusic(int steps);
        void AdjustEffects(int steps);
        void ToggleVibration();
    }

    // 설계 26 창고(인벤토리): 칸 = ItemTable 행 순서(0개는 흐리게, 4열을 채우도록 빈 칸, 최소 두 줄). 처음에는 아무 칸도 고르지 않는다.
    // 칸을 누르면 정보 창: 이름 · 개수 · 설명(ItemTable), 획득처 = 그 재료를 거두는 작물(CropTable: 농장 밭 · 자라는 초 · 한 번에 몇 개), 사용처 = 레시피에 그 재료가 든 빵(BreadTable).
    // 설계 28: 작물 · 빵 표에서 찾을 수 없는 획득처 · 사용처(똥 치우기 · 심을 때 자동 · 거둘 때 덤 · 석상)는 ItemTable source · use 글 한 줄.
    // 열린 동안 ItemsChanged로 갱신, 편집 모드에서는 버튼을 숨긴다
    public sealed class InventoryPresenter : IDisposable
    {
        private const int k_Columns = 4;
        private const int k_MinSlots = 8;

        private readonly InventoryView m_view;
        private readonly NeighborStories m_stories;
        private readonly BakeryChapter m_chapter;
        private readonly ZooState m_state;
        private readonly TableSet m_tables;
        private readonly IDisposable m_items;
        private readonly IDisposable m_manure;
        private readonly FishingArea m_fishing;
        private readonly IDisposable m_landed;
        private readonly IDisposable m_coins;
        private readonly IDisposable m_ended;
        private readonly IDisposable m_pulled;
        private bool m_book;
        private bool m_options;
        private readonly IDeviceSettings m_settings;
        private int m_selected = -1;

        public InventoryPresenter(InventoryView view, ZooState state, FishingArea fishing, EventBus bus, TableSet tables, IDeviceSettings settings, Mall mall = null)
        {
            m_stories = mall?.Stories;
            m_chapter = mall?.Chapter;
            m_view = view;
            m_settings = settings;
            m_view.SettingClicked += View_SettingClicked;
            m_view.UpgradeClicked += View_UpgradeClicked;
            m_coins = bus.Subscribe<Events.CoinsChanged>(_ => RefreshRodIfOpen());
            m_ended = bus.Subscribe<Events.FishingEnded>(_ => RefreshRodIfOpen());
            m_pulled = bus.Subscribe<Events.CratePulled>(_ => RefreshRodIfOpen());
            m_state = state;
            m_fishing = fishing;
            m_tables = tables;
            m_view.CloseRequested += View_CloseRequested;
            m_view.SlotClicked += View_SlotClicked;
            m_view.InfoCloseRequested += View_InfoCloseRequested;
            m_items = bus.Subscribe<Events.ItemsChanged>(Bus_ItemsChanged);
            // 설계 37: 똥을 치워 거름이 들면 창고 버튼이 톡
            m_manure = bus.Subscribe<Events.PoopsCleaned>(_ => m_view.Bump());
            m_landed = bus.Subscribe<Events.FishLanded>(e =>
            {
                if (m_book && m_view.IsOpen && e.Fishing == m_fishing)
                {
                    RefreshBook();
                    RefreshInfo();
                }
            });
        }

        public void Dispose()
        {
            m_view.CloseRequested -= View_CloseRequested;
            m_view.SlotClicked -= View_SlotClicked;
            m_view.InfoCloseRequested -= View_InfoCloseRequested;
            m_view.SettingClicked -= View_SettingClicked;
            m_items.Dispose();
            m_manure.Dispose();
            m_landed.Dispose();
            m_view.UpgradeClicked -= View_UpgradeClicked;
            m_coins.Dispose();
            m_ended.Dispose();
            m_pulled.Dispose();
        }

        // 편집 모드에서는 버튼을 숨긴다(점원 버튼과 같이)
        public void SetEditing(bool editing)
        {
            m_view.SetButtonVisible(!editing);

            if (editing)
            {
                m_view.Close();
            }
        }

        // 창고에 선물이나 알바의 물고기가 있어도 손낚시 전에는 이름을 숨긴다.
        private bool Undiscovered(ItemTable item)
        {
            FishTable kind = m_tables.GetAll<FishTable>().FirstOrDefault(fish => fish.Item == item.Id);
            return kind != null && m_fishing.PersonalRecord(kind) == null;
        }

        private void RefreshSlots()
        {
            IReadOnlyList<ItemTable> items = m_tables.GetAll<ItemTable>();
            bool memory = m_stories?.DewInvited == true;
            int count = Math.Max(k_MinSlots, (items.Count + (memory ? 1 : 0) + k_Columns - 1) / k_Columns * k_Columns);
            List<InventoryView.SlotData> slots = new List<InventoryView.SlotData>();

            for (int i = 0; i < count; i++)
            {
                if (i == items.Count && memory)
                {
                    slots.Add(new InventoryView.SlotData
                    {
                        Name = m_tables.Text("s_bag"), IconPath = "Sprites/Stories/bread_bag", Count = ""
                    });
                    continue;
                }
                if (i >= items.Count)
                {
                    slots.Add(new InventoryView.SlotData());
                    continue;
                }

                int have = m_state.Count(items[i].Id);
                bool hidden = Undiscovered(items[i]);
                slots.Add(new InventoryView.SlotData
                {
                    IconPath = items[i].Icon,
                    Count = m_tables.Format("inventory_count", have),
                    Name = hidden ? m_tables.Text("fish_book_hidden") : items[i].ShortName ?? items[i].Name,
                    Dim = have == 0,
                    Hidden = hidden,
                });
            }

            m_view.SetSlots(slots);
        }

        private void ShowInfo(ItemTable item)
        {
            List<InventoryView.SourceData> sources = new List<InventoryView.SourceData>();

            foreach (CropTable crop in m_tables.GetAll<CropTable>())
            {
                if (crop.Item == item.Id)
                {
                    sources.Add(new InventoryView.SourceData
                    {
                        Place = m_tables.Text("inventory_farm"),
                        Seconds = m_tables.Format("inventory_seconds", crop.GrowSeconds),
                        IconPath = item.Icon,
                        Yield = m_tables.Format("inventory_yield", crop.Yield),
                    });
                }
            }

            if (item.Source != null)
            {
                sources.Add(new InventoryView.SourceData { Place = m_tables.Text(item.Source) });
            }

            List<InventoryView.UseData> uses = new List<InventoryView.UseData>();

            foreach (BreadTable bread in m_tables.GetAll<BreadTable>())
            {
                foreach (IngredientData ingredient in bread.Ingredients)
                {
                    if (ingredient.Item == item.Id)
                    {
                        uses.Add(new InventoryView.UseData { IconPath = bread.Sprite, Name = bread.Name, Count = m_tables.Format("inventory_yield", ingredient.Count) });
                    }
                }
            }

            if (item.Use != null)
            {
                uses.Add(new InventoryView.UseData { Name = m_tables.Text(item.Use) });
            }

            bool hidden = Undiscovered(item);
            m_view.ShowInfo(item.Icon, hidden ? m_tables.Text("fish_book_hidden") : item.Name,
                m_tables.Format("inventory_have", m_state.Count(item.Id)), hidden ? m_tables.Text("fish_book_hint") : item.Desc,
                sources, uses, hidden);
        }

        // 설계 70. 그림과 장소는 처음부터 보인다. 창고 수량과 개인 기록은 구분한다.
        private string PlaceOf(FishingIslandTable island)
        {
            return m_tables.Text("island_" + island.Id);
        }

        private void View_UpgradeClicked()
        {
            if (m_book && m_fishing.TryUpgradeRod())
            {
                RefreshRod();
            }
        }

        private void RefreshRodIfOpen()
        {
            if (m_book && m_view.IsOpen)
            {
                RefreshRod();
            }
        }

        private void RefreshRod()
        {
            RodStepData next = m_fishing.NextRod;
            FishingRodData rod = m_fishing.Config.Rod;
            bool enough = next != null && m_state.Coins >= next.Cost;
            bool ready = m_fishing.RodUnlocked && m_fishing.Phase == FishingPhase.Idle;
            string button = !m_fishing.RodUnlocked ? m_tables.Text("rod_locked")
                : next == null ? m_tables.Text("rod_max")
                : !ready ? m_tables.Text("rod_busy")
                : enough ? m_tables.Format("rod_cost", BigNumberFormatter.Format(next.Cost))
                : m_tables.Format("rod_need", BigNumberFormatter.Format(next.Cost - m_state.Coins));
            m_view.ShowRod(m_fishing.RodStep?.Icon ?? rod.Icon, m_tables.Format("rod_level", m_fishing.RodLevel + 1),
                m_tables.Format("rod_reel", Compare(m_fishing.ReelSpeed / rod.Reel, next?.Reel / rod.Reel)),
                m_tables.Format("rod_wait", Compare(m_fishing.RodStep?.BiteWaitScale ?? 1d, next?.BiteWaitScale)),
                m_tables.Format("rod_coin", BigNumberFormatter.Format(m_state.Coins)), button, ready && enough);

            string Compare(double current, double? upcoming)
            {
                string from = Percent(current);
                return upcoming.HasValue ? m_tables.Format("eval_from_to", from, Percent(upcoming.Value)) : from;
            }

            string Percent(double scale)
            {
                return (scale - 1d).ToString("+0%;-0%;0%", CultureInfo.InvariantCulture);
            }
        }

        private void RefreshBook()
        {
            RefreshRod();
            IReadOnlyList<FishTable> kinds = m_tables.GetAll<FishTable>();
            List<InventoryView.SlotData> slots = new List<InventoryView.SlotData>();
            int known = 0;
            foreach (FishTable kind in kinds)
            {
                ItemTable item = m_tables.Get<ItemTable>(kind.Item);
                FishRecord record = m_fishing.PersonalRecord(kind);
                FishingIslandTable first = record == null ? m_fishing.CatchSites(kind).FirstOrDefault() : null;
                slots.Add(new InventoryView.SlotData
                {
                    IconPath = item.Icon,
                    Count = record != null ? m_tables.Format("inventory_count", record.Caught) : null,
                    Name = record != null ? item.ShortName ?? item.Name : first != null ? PlaceOf(first) : m_tables.Text("fish_book_hidden"),
                    Hidden = record == null,
                });

                if (record != null)
                {
                    known++;
                }
            }

            while (slots.Count < k_MinSlots || slots.Count % k_Columns != 0)
            {
                slots.Add(new InventoryView.SlotData());
            }

            m_view.SetLabels(m_tables.Format("fish_book_progress", known, kinds.Count), m_tables.Text("fish_book_place"),
                m_tables.Text("fish_book_best"), m_tables.Text("inventory_none"));
            m_view.SetSlots(slots);
        }

        private void ShowFish(FishTable kind)
        {
            ItemTable item = m_tables.Get<ItemTable>(kind.Item);
            FishRecord record = m_fishing.PersonalRecord(kind);
            List<InventoryView.SourceData> places = m_fishing.CatchSites(kind)
                .Select(island => new InventoryView.SourceData { Place = PlaceOf(island) }).ToList();
            List<InventoryView.UseData> best = new List<InventoryView.UseData>();
            if (record != null)
            {
                best.Add(new InventoryView.UseData { Name = m_tables.Format("fish_book_weight", record.Best) });
            }

            m_view.ShowInfo(item.Icon, record != null ? item.Name : m_tables.Text("fish_book_hidden"),
                record != null ? m_tables.Format("fish_book_caught", record.Caught) : string.Empty,
                record != null ? item.Desc : m_tables.Text("fish_book_hint"), places, best, record == null);
        }

        private void View_SettingClicked(int index)
        {
            switch (index)
            {
                case 0:
                case 1:
                    m_settings.AdjustMusic(index == 0 ? -1 : 1);
                    break;
                case 2:
                case 3:
                    m_settings.AdjustEffects(index == 2 ? -1 : 1);
                    break;
                case 4:
                    m_settings.ToggleVibration();
                    break;
            }

            RefreshSettings();
        }

        private void RefreshSettings()
        {
            m_view.ShowSettings(m_tables.Text("bag_settings"), m_tables.Text("music_volume"),
                m_tables.Text("effects_volume"), m_tables.Text("phone_vibration"), m_settings.Music,
                m_settings.Effects, m_tables.Text(m_settings.Vibration ? "vibration_on" : "vibration_off"));
        }

        public void Open(bool book, bool settings = false)
        {
            m_selected = -1;
            m_book = book;
            m_options = settings;
            m_view.SelectPage(book, settings);
            if (settings)
            {
                RefreshSettings();
            }
            else if (book)
            {
                RefreshBook();
            }
            else
            {
                m_view.SetLabels(m_tables.Text("inventory_title"), m_tables.Text("inventory_source"), m_tables.Text("inventory_uses"), m_tables.Text("inventory_none"));
                RefreshSlots();
            }

            m_view.Open();
        }

        private void View_CloseRequested()
        {
            m_view.Close();
        }

        private void View_SlotClicked(int index)
        {
            m_selected = index;
            if (m_book)
            {
                ShowFish(m_tables.GetAll<FishTable>()[index]);
            }
            else
            {
                if (index == m_tables.GetAll<ItemTable>().Count && m_stories?.DewInvited == true)
                    m_view.ShowInfo("Sprites/Shop/Breads/" + m_stories.Bread, m_tables.Text("mill_stamp"),
                        m_chapter.Enabled && !m_chapter.SideStory ? m_tables.Format("mill_elapsed", (int)m_chapter.TotalSeconds / 60, (int)m_chapter.TotalSeconds % 60) : "",
                        m_tables.Text("s_answer") + "\n" + m_tables.Text("s_two_bowls"),
                        new List<InventoryView.SourceData>(), new List<InventoryView.UseData>());
                else ShowInfo(m_tables.GetAll<ItemTable>()[index]);
            }
        }

        private void View_InfoCloseRequested()
        {
            m_selected = -1;
            m_view.HideInfo();
        }

        private void Bus_ItemsChanged(Events.ItemsChanged e)
        {
            if (m_book || m_options || e.Wallet != m_state || !m_view.IsOpen)
            {
                return;
            }

            RefreshSlots();
            RefreshInfo();
        }

        private void RefreshInfo()
        {
            if (m_selected >= 0 && m_view.IsInfoOpen)
            {
                View_SlotClicked(m_selected);
            }
        }
    }
}
