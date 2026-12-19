using System;
using System.Globalization;
using GameKit.Events;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    // 설계 31 · 32 · 34 → 설계 36 반짝돌 뽑기: 광장 행상에게 말을 걸면(MerchantTalked) 인사가 반쯤 지난 뒤 뽑기 메인을 열고, 뽑으면(RelicsChanged Drawn)
    // 결과 팝업이 메인 위에 뜬다. 결과의 「한 번 더」는 그 자리에서 다시 뽑고, 「확인」은 결과만 닫고, 「유물 보기」는 둘 다 닫고 유물 화면(openRelics)을 연다.
    // 행상이 떠나면 · 편집 모드에서는 둘 다 닫는다
    public sealed class RelicCartPresenter : IDisposable
    {
        // 인사 말풍선이 떠 있는 시간 중 이만큼 지나 팝업이 뜬다
        private const float k_TalkShare = 0.5f;

        private readonly RelicCartView m_view;
        private readonly RelicDrawResultView m_result;
        private readonly ZooState m_state;
        private readonly TableSet m_tables;
        private readonly Action m_openRelics;
        private readonly IDisposable[] m_subscriptions;
        private MerchantInteractable m_thing;

        private Relics Relics => m_state.Relics;

        public RelicCartPresenter(RelicCartView view, RelicDrawResultView result, ZooState state, EventBus bus, TableSet tables, Action openRelics)
        {
            m_view = view;
            m_result = result;
            m_state = state;
            m_tables = tables;
            m_openRelics = openRelics;
            m_view.CloseRequested += View_CloseRequested;
            m_view.DrawClicked += View_DrawClicked;
            m_result.CloseRequested += Result_CloseRequested;
            m_result.AgainClicked += View_DrawClicked;
            m_result.ViewClicked += Result_ViewClicked;
            m_view.SetLabels(tables.Text("relic_cart_title"), tables.Text("relic_draw"));
            m_result.SetLabels(tables.Text("relic_view"), tables.Text("relic_again"), tables.Text("relic_ok"));
            m_subscriptions = new[]
            {
                bus.Subscribe<Events.MerchantTalked>(Bus_MerchantTalked),
                bus.Subscribe<Events.RelicsChanged>(Bus_RelicsChanged),
                bus.Subscribe<Events.MerchantChanged>(Bus_MerchantChanged),
            };
        }

        // 효과 글: format의 {0} = 퍼센트 숫자(값 × 100), {1} = 값 그대로. stars = 1부터
        public static string EffectText(TableSet tables, RelicTable relic, int stars)
        {
            double value = Relics.ValueAt(relic, stars);
            return tables.Format(relic.Format, (value * 100d).ToString("0.#", CultureInfo.InvariantCulture), value.ToString("0.#", CultureInfo.InvariantCulture));
        }

        public void Dispose()
        {
            m_view.CloseRequested -= View_CloseRequested;
            m_view.DrawClicked -= View_DrawClicked;
            m_result.CloseRequested -= Result_CloseRequested;
            m_result.AgainClicked -= View_DrawClicked;
            m_result.ViewClicked -= Result_ViewClicked;

            foreach (IDisposable subscription in m_subscriptions)
            {
                subscription.Dispose();
            }
        }

        public void SetEditing(bool editing)
        {
            if (editing)
            {
                CloseBoth();
            }
        }

        private void ShowReady()
        {
            bool complete = Relics.Complete;
            bool shards = Relics.UsesShards;
            string item = Relics.Item;
            int cost = Relics.Cost;
            int have = m_state.Count(item);
            bool canDraw = !complete && have >= cost;
            string icon = complete ? null : m_tables.Get<ItemTable>(item).Icon;
            string label = complete ? string.Empty
                : m_tables.Format(shards ? "relic_shard_lead" : "relic_cart_lead", cost);
            string hint = complete ? m_tables.Text("relic_complete")
                : !canDraw ? m_tables.Text("relic_short")
                : m_tables.Format(shards ? "relic_shard_have" : "relic_have", have);
            m_view.ShowReady(label, hint, icon, cost, canDraw);
            m_result.SetPrice(icon, cost, canDraw);
        }

        private void CloseBoth()
        {
            m_result.Close();
            m_view.Close();
        }

        private void Bus_MerchantTalked(Events.MerchantTalked e)
        {
            m_thing = e.Thing;
            ShowReady();
            m_view.Open((float)e.Seconds * k_TalkShare);
        }

        // 뽑은 뒤 남은 재료로 메인과 「한 번 더」의 값을 함께 갱신한다.
        private void Bus_RelicsChanged(Events.RelicsChanged e)
        {
            if (e.Change != RelicChange.Drawn || !m_view.IsOpen)
            {
                return;
            }

            RelicTable relic = e.Relic;
            int stars = Relics.Stars(relic);
            RelicCard.Data face = new RelicCard.Data
            {
                IconPath = relic.Icon,
                Name = m_tables.Text(relic.Name),
                Effect = EffectText(m_tables, relic, stars),
                Stars = stars,
                Selected = true,
                Badge = stars == 1 ? m_tables.Text("relic_new") : m_tables.Format("relic_star_up", stars),
            };
            string hint = !Relics.IsEquipped(relic) ? m_tables.Text("relic_got_full")
                : stars == 1 ? m_tables.Text("relic_got_slot")
                : m_tables.Text("relic_got_equipped");
            ShowReady();
            m_result.Show(face, stars, hint);
        }

        // 행상이 떠나면 둘 다 닫는다
        private void Bus_MerchantChanged(Events.MerchantChanged e)
        {
            if (!e.Merchant.IsOpen)
            {
                CloseBoth();
            }
        }

        private void View_CloseRequested()
        {
            m_view.Close();
        }

        private void View_DrawClicked()
        {
            m_thing?.TryDraw();
        }

        private void Result_CloseRequested()
        {
            m_result.Close();
        }

        private void Result_ViewClicked()
        {
            CloseBoth();
            m_openRelics();
        }
    }
}
