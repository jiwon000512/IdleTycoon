using System;
using System.Collections.Generic;
using System.Linq;
using GameKit.Events;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    // 설계 21: 자리 목록 → 후보 선택 → 고용할까 창(그냥 고용/협상하기/취소) → 협상(탭 한 번) → 고용.
    // 규칙(후보·월급·협상 결과·해고)은 전부 WombatArea.Clerks·Payroll·Negotiation이 정하고 여기는 글자와 흐름만.
    // 설계 38: 가게 탭(점원 자리가 있는 곳: 빵집 · 농장, 탭마다 그 곳의 자리 · 후보). 월급날 게이지 · 월급 합 · 버튼 배지는 모든 곳 합계.
    // 오븐 · 농장 점원 줄의 만들 것 칩(구울 빵 · 심을 작물)을 누르면 해금된 것 중 다음 것으로 바뀐다(고르는 곳은 사용자 고민 중, 2026-10-01)
    public sealed class ClerkPresenter : IDisposable
    {
        private enum Mode
        {
            Slots,
            Candidates,
        }

        // 협상 결과를 보여 주고 닫기까지
        private const double k_ResultSeconds = 1.2;
        // 결과 말풍선의 월급이 처음 값에서 결과 값으로 세어 가는 시간
        private const double k_CountSeconds = 0.4;

        private readonly ClerkPopupView m_view;
        private readonly Mall m_mall;
        // 탭 순서 = 곳 순서(점원 자리가 있는 곳만)
        private readonly List<WombatArea> m_shops = new List<WombatArea>();
        private readonly List<string> m_tabs = new List<string>();
        private readonly TableSet m_tables;
        private readonly IDisposable[] m_subscriptions;
        private readonly List<Interactable> m_slots = new List<Interactable>();
        private readonly List<ClerkPopupView.RowData> m_rows = new List<ClerkPopupView.RowData>();

        private Mode m_mode;
        // 지금 탭의 곳
        private WombatArea m_area;
        private QuestTable m_guidedHire;
        private float m_hintWait;

        // 집을 짓고 바로 점원 창을 열거나 도중에 다시 접속해도 계산대로 안내한다.
        private bool GuideCounter => m_mall.Quests.Current?.Kind == GoalCounter.k_Hire
            && m_mall.Quests.Current.Param == CounterInteractable.k_Id
            && !m_mall.Quests.Hidden && !m_mall.Quests.IsDone && !m_mall.Quests.NeedsHome;
        private Clerk CurrentJob => m_mall.Village.Residents.All(r => r.IsWorking)
            ? m_mall.Payroll.Clerks.FirstOrDefault(c => c.ResidentId != null) : null;

        private Interactable m_slot;
        private IReadOnlyList<Candidate> m_candidates;
        private Candidate m_candidate;
        private bool m_editing;
        private IDisposable m_quest;
        private bool m_asking;
        private int m_leadSeconds;
        // 직책 변경·휴식·해고를 확인하는 점원
        private Clerk m_firing;
        private Negotiation m_negotiation;
        private double m_resultTimer;
        // 버튼 배지에 지금 떠 있는 것: 0 = 없음, -1 = 월급 모자람, 그 밖 = 딴짓 수
        private int m_badge;

        public ClerkPresenter(ClerkPopupView view, Mall mall, EventBus bus, TableSet tables)
        {
            m_view = view;
            m_mall = mall;
            m_tables = tables;
            RefreshShops();
            m_area = m_shops[0];

            m_quest = bus.Subscribe<Events.QuestChanged>(_ =>
            {
                RefreshButton();
                RefreshIfOpen();
            });
            RefreshButton();
            m_view.OpenClicked += View_OpenClicked;
            m_view.CloseClicked += View_CloseClicked;
            m_view.RowButtonClicked += View_RowButtonClicked;
            m_view.TabClicked += View_TabClicked;
            m_view.ProductClicked += View_ProductClicked;
            m_view.FootClicked += View_FootClicked;
            m_view.AskPlainClicked += View_AskPlainClicked;
            m_view.AskNegotiateClicked += View_AskNegotiateClicked;
            m_view.AskCancelClicked += View_AskCancelClicked;
            m_view.Tapped += View_Tapped;
            m_view.Ticked += View_Ticked;

            NegotiationZone green = ZoneOf(ZoneColor.Green);
            NegotiationZone white = ZoneOf(ZoneColor.White);
            m_view.SetZones((float)green.HalfWidth, (float)white.HalfWidth);

            m_subscriptions = new[]
            {
                bus.Subscribe<Events.ClerkHired>(_ => RefreshIfOpen()),
                bus.Subscribe<Events.ClerkFired>(Bus_ClerkFired),
                bus.Subscribe<Events.CandidatesChanged>(_ => RefreshIfOpen()),
                bus.Subscribe<Events.CoinsChanged>(_ => RefreshIfOpen()),
                bus.Subscribe<Events.LayoutChanged>(_ => RefreshIfOpen()),
                bus.Subscribe<Events.ThingChanged>(_ => RefreshIfOpen()),
                bus.Subscribe<Events.FloorOpened>(Bus_FloorOpened),
                bus.Subscribe<Events.MenuPointed>(e => m_guidedHire = e.Menu == QuestTable.k_MenuClerk ? m_mall.Quests.Current : null),
                bus.Subscribe<Events.AreaChanged>(_ => m_guidedHire = null),
            };
        }

        // 설계 59: 점원 단추는 편집 중이 아니고 점원 시스템이 열렸을 때(첫 고용 걸음이 보이거나 점원이 있으면)
        private void RefreshButton()
        {
            m_view.SetButtonVisible(!m_editing && m_mall.ClerksOpen);
        }

        public void Dispose()
        {
            m_quest?.Dispose();
            m_view.OpenClicked -= View_OpenClicked;
            m_view.CloseClicked -= View_CloseClicked;
            m_view.RowButtonClicked -= View_RowButtonClicked;
            m_view.TabClicked -= View_TabClicked;
            m_view.ProductClicked -= View_ProductClicked;
            m_view.FootClicked -= View_FootClicked;
            m_view.AskPlainClicked -= View_AskPlainClicked;
            m_view.AskNegotiateClicked -= View_AskNegotiateClicked;
            m_view.AskCancelClicked -= View_AskCancelClicked;
            m_view.Tapped -= View_Tapped;
            m_view.Ticked -= View_Ticked;

            foreach (IDisposable subscription in m_subscriptions)
            {
                subscription.Dispose();
            }
        }

        // 편집 모드에서는 버튼을 숨기고 팝업을 닫는다
        public void SetEditing(bool editing)
        {
            m_editing = editing;
            RefreshButton();

            if (editing)
            {
                Close();
            }
        }

        private NegotiationZone ZoneOf(ZoneColor color)
        {
            foreach (NegotiationZone zone in m_area.ClerkConfig.Zones)
            {
                if (zone.Color == color)
                {
                    return zone;
                }
            }

            return null;
        }

        // 단위 없이 숫자만(코인 그림이 옆에 있다). 주기는 요약 줄의 월급날 게이지가 알린다
        private static string Wage(int wage)
        {
            return wage.ToString();
        }

        private static ClerkBadge StatusOf(Clerk clerk)
        {
            if (clerk == null)
            {
                return ClerkBadge.Empty;
            }

            return clerk.Away ? ClerkBadge.Away : clerk.Idling ? ClerkBadge.Idling : ClerkBadge.Working;
        }

        private void ShowSlots()
        {
            m_mode = Mode.Slots;
            m_negotiation = null;
            m_asking = false;
            m_slots.Clear();
            m_slots.AddRange(m_area.ClerkSlots);
            Interactable focus = null;
            Clerk moving = null;
            if (GuideCounter && m_area == m_mall.Bakery)
            {
                focus = m_slots.FirstOrDefault(slot => slot is CounterInteractable && m_area.ClerkOf(slot) == null);
                if (focus != null)
                {
                    moving = CurrentJob;
                    m_slots.Remove(focus);
                    m_slots.Insert(0, focus);
                }
            }
            m_rows.Clear();
            bool canAssignLead = m_area.CanAssignLead;
            int wageSum = 0;

            foreach (Clerk clerk in m_mall.Payroll.Clerks)
            {
                wageSum += clerk.Wage;
            }

            for (int i = 0; i < m_slots.Count; i++)
            {
                Interactable slot = m_slots[i];
                Clerk clerk = m_area.ClerkOf(slot);
                string slotName = m_tables.Format("clerk_slot", m_tables.Text("kind_" + slot.Table.Id), IndexAmongKind(slot));

                if (clerk == null)
                {
                    m_rows.Add(new ClerkPopupView.RowData
                    {
                        IconPath = null,
                        Badge = ClerkBadge.Empty,
                        BadgeText = m_tables.Text("clerk_empty"),
                        Name = slot == focus ? m_tables.Text("clerk_counter_first") : slotName,
                        Suggested = slot == focus,
                        Slot = null,
                        Button = m_tables.Text(slot == focus && moving != null ? "clerk_switch"
                            : m_area.HiresResidents && m_mall.Village.Residents.Count == 0 ? "clerk_need_home" : "clerk_hire"),
                        Enabled = true,
                    });
                    continue;
                }

                ClerkBadge badge = StatusOf(clerk);
                string action = clerk.ResidentId == null ? "clerk_fire" : "clerk_rest";
                if (canAssignLead && clerk.ResidentId != null)
                {
                    action = clerk == m_area.ShiftLead ? "clerk_lead" : "clerk_manage";
                }

                m_rows.Add(new ClerkPopupView.RowData
                {
                    IconPath = clerk.Look.Sprite,
                    Badge = badge,
                    BadgeText = m_tables.Text(badge == ClerkBadge.Away ? "clerk_away" : badge == ClerkBadge.Idling ? "clerk_idling" : "clerk_working"),
                    Name = clerk.Name,
                    Slot = slotName,
                    SkillHeader = m_tables.Text("clerk_col_skill"),
                    WageHeader = m_tables.Text("clerk_col_wage"),
                    Skill = clerk.Skill,
                    Wage = Wage(clerk.Wage),
                    Button = m_tables.Text(action),
                    Enabled = true,
                    ProductIcon = clerk.Product != null ? ProductIcon(clerk, clerk.Product) : null,
                });
            }

            string title = moving != null ? m_tables.Format("clerk_move_hint", moving.Name)
                : focus != null ? m_tables.Text("clerk_guide_slot")
                : m_area.ShiftLead != null ? LeadTitle() : m_tables.Text(canAssignLead ? "clerk_lead_pick" : "clerk_title");
            m_view.ShowList(title, m_tabs, m_shops.IndexOf(m_area),
                m_tables.Format("clerk_summary_count", m_area.Clerks.Count, m_slots.Count), m_tables.Text("clerk_summary_wage"), Wage(wageSum),
                m_rows, null, null, null, false);

            if (m_firing != null && m_firing.Home == m_area && m_area.ClerkOf(m_firing.Thing) == m_firing)
            {
                ShowFireAsk();
            }
            else
            {
                m_firing = null;
                m_view.HideAsk();
            }

            SetPayday();
        }

        private int LeadSecondsLeft => (int)Math.Ceiling(m_area.ClerkConfig.LeadSeconds - m_area.LeadWorkSeconds);

        private string LeadTitle()
        {
            m_leadSeconds = LeadSecondsLeft;
            string name = m_area.ShiftLead.Name;
            return m_leadSeconds == 0 ? m_tables.Format("clerk_lead_ready", name) : m_tables.Format("clerk_lead_wait", name, m_leadSeconds);
        }

        // 월급날은 모든 곳 공통: 어느 곳에든 점원이 있으면 게이지
        private void SetPayday()
        {
            Payroll payroll = m_mall.Payroll;
            m_view.SetPayday(payroll.Clerks.Any() ? m_tables.Text("clerk_payday") : null, (float)payroll.Progress, payroll.Short);
        }

        // 만들 것 그림: 빵은 빵 그림, 작물은 그 작물 재료의 아이콘
        private string ProductIcon(Clerk clerk, string id)
        {
            return clerk.Thing is OvenInteractable ? m_tables.Get<BreadTable>(id).Sprite : m_tables.Get<ItemTable>(m_tables.Get<CropTable>(id).Item).Icon;
        }

        // 같은 종류 안의 번호(오븐 1·오븐 2)
        private int IndexAmongKind(Interactable slot)
        {
            int index = 0;

            foreach (Interactable other in m_slots)
            {
                if (other.Table.Id == slot.Table.Id)
                {
                    index++;
                }

                if (other == slot)
                {
                    return index;
                }
            }

            return index;
        }

        private void ShowCandidates()
        {
            m_mode = Mode.Candidates;
            m_rows.Clear();
            m_candidates = m_area.Candidates;

            foreach (Candidate candidate in m_candidates)
            {
                m_rows.Add(new ClerkPopupView.RowData
                {
                    IconPath = candidate.Look.Sprite,
                    Badge = ClerkBadge.None,
                    Name = candidate.Name,
                    // 설계 59: 후보 줄의 자리 알약에 특기 이름(그림 칸은 아트방 아이콘이 오면)
                    Slot = candidate.Trait != null ? m_tables.Text("trait_" + candidate.Trait.Id) : null,
                    SkillHeader = m_tables.Text("clerk_col_skill"),
                    WageHeader = m_tables.Text("clerk_col_base_wage"),
                    Skill = m_area.SkillFor(candidate),
                    Wage = Wage(m_area.WageFor(candidate, m_slot)),
                    Button = m_tables.Text("clerk_select"),
                    Enabled = true,
                });
            }

            string slot = m_tables.Format("clerk_slot", m_tables.Text("kind_" + m_slot.Table.Id), IndexAmongKind(m_slot));
            string title = m_tables.Format("clerk_candidates_title", slot);

            if (m_area.HiresResidents)
            {
                bool empty = m_candidates.Count == 0;
                m_view.ShowList(empty ? m_tables.Text("clerk_no_residents") : title, null, -1, null, null, null, m_rows,
                    m_tables.Text(empty ? (m_mall.Village.Residents.Any(r => r.IsShopping) ? "clerk_shopping" : "clerk_village_hint") : GuideCounter && m_slot is CounterInteractable
                        ? "clerk_guide_pick" : "clerk_first_wage"), null, null, false);

                if (m_asking && !m_candidates.Any(c => c.ResidentId == m_candidate.ResidentId))
                {
                    View_AskCancelClicked();
                }
            }
            else
            {
                double refresh = m_area.ClerkConfig.RefreshCost;
                m_view.ShowList(title, null, -1, null, null, null, m_rows, null,
                    m_tables.Text("clerk_refresh"), BigNumberFormatter.Format(refresh), m_area.Wombat.Worker.Wallet.Coins >= refresh);
            }

            if (m_asking)
            {
                ShowAsk();
            }
        }

        private void ShowAsk()
        {
            m_asking = true;
            int wage = m_area.WageFor(m_candidate, m_slot);
            m_view.ShowAsk(m_candidate.Look.Sprite, m_tables.Text("clerk_ask"), m_candidate.Name,
                m_tables.Format("clerk_slot", m_tables.Text("kind_" + m_slot.Table.Id), IndexAmongKind(m_slot)),
                m_tables.Text("clerk_col_skill"), m_tables.Text("clerk_pay_now"), m_area.SkillFor(m_candidate), Wage(wage),
                m_tables.Text("clerk_hire_plain"), m_tables.Text("clerk_negotiate"), m_tables.Text("clerk_nego_risk"), hiring: true);
        }

        // 주민은 집에서 쉬다가 다시 일을 맡을 수 있다.
        private void ShowFireAsk()
        {
            bool resident = m_firing.ResidentId != null;
            string title = resident ? "clerk_rest_ask" : "clerk_fire_ask";
            string action = "clerk_fire_cancel";
            string hint = m_tables.Text(resident ? "clerk_rest_hint" : "clerk_fire_hint");
            if (GuideCounter && resident && !m_area.CanAssignLead)
            {
                hint = m_tables.Text("clerk_rest_first");
            }
            if (resident && m_area.CanAssignLead)
            {
                Clerk lead = m_area.ShiftLead;
                title = lead == null ? "clerk_lead_ask" : lead == m_firing ? "clerk_lead_now" : "clerk_lead_switch";
                action = lead == null ? "clerk_lead_promote" : lead == m_firing ? "clerk_lead_release" : "clerk_lead_replace";
                hint = lead != null && lead != m_firing
                    ? m_tables.Format("clerk_lead_prev", lead.Name)
                    : m_tables.Format("clerk_lead_hint", m_area.ClerkConfig.LeadSeconds);
            }

            m_view.ShowAsk(m_firing.Look.Sprite, m_tables.Text(title), m_firing.Name,
                m_tables.Format("clerk_slot", m_tables.Text("kind_" + m_firing.Thing.Table.Id), IndexAmongKind(m_firing.Thing)),
                m_tables.Text("clerk_col_skill"), m_tables.Text("clerk_col_wage"), m_firing.Skill, Wage(m_firing.Wage),
                m_tables.Text(action), m_tables.Text(resident ? "clerk_rest" : "clerk_fire"), hint);
        }

        private void Hire(int wage)
        {
            if (!m_area.TryHire(m_candidate, m_slot, wage) && m_area.HiresResidents)
            {
                if (m_area.Wombat.Worker.Wallet.Coins < wage)
                {
                    m_view.ShowToast(m_candidate.Name, m_tables.Text("clerk_first_wage_short"));
                }

                m_negotiation = null;
                View_AskCancelClicked();
                RefreshIfOpen();
                return;
            }

            Close();
        }

        private void Close()
        {
            m_negotiation = null;
            m_asking = false;
            m_firing = null;
            m_view.HideAsk();
            m_view.Close();
        }

        private void RefreshIfOpen()
        {
            if (!m_view.IsVisible || m_negotiation != null)
            {
                return;
            }

            // 자리가 사라졌으면(보관) 목록으로
            if (m_mode == Mode.Candidates && !IsPlaced(m_slot))
            {
                ShowSlots();
                return;
            }

            if (m_mode == Mode.Slots)
            {
                ShowSlots();
            }
            else
            {
                ShowCandidates();
            }
        }

        private bool IsPlaced(Interactable slot)
        {
            return m_area.ClerkSlots.Contains(slot);
        }

        // 할 일에서 가리킨 직후 한 번만 그 일의 빈자리로 연다.
        private Interactable GuidedSlot()
        {
            QuestTable step = GuideCounter ? m_mall.Quests.Current : m_guidedHire;
            m_guidedHire = null;
            QuestLog tasks = m_mall.Quests;
            if (step?.Kind != GoalCounter.k_Hire || step != tasks.Current || tasks.Hidden || tasks.IsDone || tasks.NeedsHome)
            {
                return null;
            }

            return m_shops.SelectMany(shop => shop.ClerkSlots)
                .FirstOrDefault(slot => slot.Table.Id == step.Param && slot.Area.ClerkOf(slot) == null);
        }

        // 직접 열면 웜뱃이 있는 가게 탭으로 연다(가게 밖이면 지난 탭).
        private void View_OpenClicked()
        {
            // 열어 둔 섬에 따라 낚시 알바 탭이 생긴다.
            RefreshShops();
            Interactable guided = GuidedSlot();
            if (guided != null)
            {
                m_area = guided.Area;
            }
            else if (m_shops.Contains(m_mall.Active))
            {
                m_area = m_mall.Active;
            }

            m_view.Open();
            ShowSlots();
            m_view.PlayRows();
            if (guided != null)
            {
                m_view.PointSlot(m_slots.IndexOf(guided));
            }
        }

        private void View_CloseClicked()
        {
            if (m_negotiation != null)
            {
                return;
            }

            if (m_mode == Mode.Candidates)
            {
                ShowSlots();
                m_view.PlayRows();
                return;
            }

            Close();
        }

        private void View_RowButtonClicked(int index)
        {
            if (m_mode == Mode.Slots)
            {
                Interactable slot = m_slots[index];
                Clerk clerk = m_area.ClerkOf(slot);

                if (clerk != null)
                {
                    m_firing = clerk;
                    ShowFireAsk();
                    return;
                }

                if (GuideCounter && slot is CounterInteractable && CurrentJob is Clerk current)
                {
                    m_area = current.Home;
                    m_firing = current;
                    ShowSlots();
                    return;
                }

                m_slot = slot;
                ShowCandidates();
                m_view.PlayRows();
                if (GuideCounter && slot is CounterInteractable && m_candidates.Count > 0)
                {
                    m_view.PointCandidate();
                }
                return;
            }

            m_candidate = m_candidates[index];
            ShowAsk();
            if (GuideCounter && m_slot is CounterInteractable)
            {
                m_view.PointHire();
            }
        }

        private void View_TabClicked(int index)
        {
            if (m_mode != Mode.Slots || m_negotiation != null || m_shops[index] == m_area)
            {
                return;
            }

            m_area = m_shops[index];
            m_firing = null;
            ShowSlots();
            m_view.PlayRows();
        }

        // 해금된 것 중 다음 것으로(끝이면 처음으로)
        private void View_ProductClicked(int index)
        {
            Clerk clerk = m_mode == Mode.Slots ? m_area.ClerkOf(m_slots[index]) : null;

            if (clerk == null || clerk.Product == null)
            {
                return;
            }

            IReadOnlyList<string> products = clerk.Products;
            int at = 0;

            for (int i = 0; i < products.Count; i++)
            {
                if (products[i] == clerk.Product)
                {
                    at = i;
                }
            }

            clerk.TrySetProduct(products[(at + 1) % products.Count]);
            ShowSlots();
        }

        private void View_FootClicked()
        {
            if (m_mode == Mode.Candidates && m_area.TryRefreshCandidates())
            {
                m_view.PlayRows();
            }
        }

        private void View_AskPlainClicked()
        {
            if (m_firing != null)
            {
                Clerk selected = m_firing;
                View_AskCancelClicked();
                if (selected.ResidentId != null && m_area.CanAssignLead && m_area.TrySetLead(selected == m_area.ShiftLead ? null : selected))
                {
                    ShowSlots();
                }

                return;
            }

            Hire(m_area.WageFor(m_candidate, m_slot));
        }

        private void View_AskNegotiateClicked()
        {
            if (m_firing != null)
            {
                Clerk clerk = m_firing;
                m_firing = null;
                m_view.HideAsk();
                clerk.Home.Fire(clerk, FireReason.Fired);
                if (GuideCounter)
                {
                    m_area = m_mall.Bakery;
                    ShowSlots();
                    m_view.PointSlot(0);
                }
                return;
            }

            m_asking = false;
            m_negotiation = m_area.Negotiate(m_candidate, m_slot);
            m_resultTimer = k_ResultSeconds;
            m_view.ShowNegotiation(m_tables.Text("clerk_nego_title"), m_tables.Text("clerk_nego_hint"), m_tables.Text("clerk_nego_now"),
                m_candidate.Look.SideIdleSheet ?? m_candidate.Look.Sprite,
                m_tables.Format("clerk_nego_offer", Wage(m_negotiation.BaseWage)));
        }

        private void View_AskCancelClicked()
        {
            m_asking = false;
            m_firing = null;
            m_view.HideAsk();
        }

        private void View_Tapped()
        {
            if (m_negotiation == null || m_negotiation.Done)
            {
                return;
            }

            m_negotiation.Stop();
            ShowResult();
        }

        // 표시를 움직이고, 결과가 나오면 후보 말풍선을 바꾼 뒤 잠시 보여 주고 고용한다
        private void View_Ticked(float dt)
        {
            RefreshBadge();

            if (!m_view.IsVisible)
            {
                if (!m_editing && GuideCounter)
                {
                    m_hintWait -= dt;
                    if (m_hintWait <= 0f)
                    {
                        m_view.PointButton();
                        m_hintWait = 4f;
                    }
                }
                else
                {
                    m_hintWait = 0f;
                }
                return;
            }

            if (m_negotiation == null)
            {
                if (m_mode == Mode.Slots)
                {
                    // 자동 복귀와 딴짓 시작은 코인이나 사물이 바뀌지 않아도 배지를 갱신한다.
                    for (int i = 0; i < m_slots.Count; i++)
                    {
                        if (m_rows[i].Badge != StatusOf(m_area.ClerkOf(m_slots[i])))
                        {
                            ShowSlots();
                            return;
                        }
                    }

                    SetPayday();
                    if (m_area.ShiftLead != null && m_leadSeconds != LeadSecondsLeft)
                    {
                        m_view.SetTitle(LeadTitle());
                    }
                }

                return;
            }

            bool wasDone = m_negotiation.Done;
            m_negotiation.Tick(dt);
            m_view.SetMarker((float)m_negotiation.Marker);

            if (!m_negotiation.Done)
            {
                return;
            }

            if (!wasDone)
            {
                ShowResult();
            }

            m_resultTimer -= dt;
            double counted = Math.Min(1d, (k_ResultSeconds - m_resultTimer) / k_CountSeconds);
            ShowResultBubble((int)Math.Round(m_negotiation.BaseWage + (m_negotiation.Wage - m_negotiation.BaseWage) * counted));

            if (m_resultTimer <= 0d)
            {
                Hire(m_negotiation.Wage);
            }
        }

        // 설계 57 레드닷: 월급이 모자라면 점원 전부, 아니면 딴짓 · 외출 중인 수
        private void RefreshBadge()
        {
            int badge = 0;

            foreach (Clerk clerk in m_mall.Payroll.Clerks)
            {
                if (m_mall.Payroll.Short || clerk.Idling || clerk.Away)
                {
                    badge++;
                }
            }

            if (badge == m_badge)
            {
                return;
            }

            m_badge = badge;
            m_view.SetButtonBadge(badge);
        }

        // 결과가 나온 순간(탭 또는 시간 초과) 후보 말풍선을 결과로 바꾼다
        private void ShowResult()
        {
            ShowResultBubble(m_negotiation.BaseWage);
            m_view.PlayResult(m_negotiation.Outcome != NegotiationOutcome.Up, m_tables.Text("clerk_nego_result_" + OutcomeKey()));
        }

        private string OutcomeKey()
        {
            return m_negotiation.Outcome == NegotiationOutcome.Keep ? "keep" : m_negotiation.Outcome == NegotiationOutcome.Down ? "down" : "up";
        }

        private void ShowResultBubble(int wage)
        {
            m_view.SetBubble(m_tables.Format("clerk_nego_" + OutcomeKey(), Wage(wage)));
        }

        // 탭 = 점원 자리가 있는 곳(설계 39: 닫힌 농장 층은 자리가 없어 탭도 없다)
        private void RefreshShops()
        {
            m_shops.Clear();
            m_shops.AddRange(m_mall.Areas.Where(area => area.ClerkSlots.Any()));
            m_tabs.Clear();

            foreach (WombatArea shop in m_shops)
            {
                m_tabs.Add(m_tables.Text("clerk_tab_" + shop.Id));
            }
        }

        private void Bus_FloorOpened(Events.FloorOpened e)
        {
            RefreshShops();
            RefreshIfOpen();
        }

        private void Bus_ClerkFired(Events.ClerkFired e)
        {
            if (e.Reason == FireReason.Unpaid)
            {
                string key = e.Clerk.ResidentId != null ? "clerk_rest_toast" : "clerk_fired_toast";
                m_view.ShowToast(m_tables.Format(key, e.Clerk.Name), m_tables.Text("clerk_fired_reason"));
            }

            if (m_view.IsVisible && m_mode == Mode.Slots && m_negotiation == null && e.Clerk.Home == m_area && m_slots.Contains(e.Clerk.Thing))
            {
                m_view.PlayRowOut(m_slots.IndexOf(e.Clerk.Thing));
            }

            RefreshIfOpen();
        }
    }
}
