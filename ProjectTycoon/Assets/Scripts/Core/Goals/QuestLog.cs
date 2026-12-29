using System;
using System.Collections.Generic;
using System.Linq;
using GameKit.Events;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    // 설계 54: 퀘스트 사슬(QuestTable 행 순서). 지금 걸음 하나를 세고, 다 하면 받기로 보상을 받고 다음 걸음으로.
    // 다음 걸음이 상태 종류로 이미 됐으면 넘기고 넘긴 걸음의 보상까지 모아 한 번에 준다(2026-10-08 사용자). 사슬이 끝나면 Current는 null
    public sealed class QuestLog
    {
        private readonly Mall m_mall;
        private readonly EventBus m_bus;
        private readonly Guide m_guide;
        private IReadOnlyList<QuestTable> m_steps;
        public BakeryChapter BakeryChapter => m_mall.Chapter;

        // 옛 저장은 기존 순서와 지급 내역을 보존한다. 새 마을은 첫 별 뒤 두 빵을 가르친다.
        internal void SetBakeryOrder(bool enabled)
        {
            m_steps = m_mall.Bakery.Tables.GetAll<QuestTable>();
            if (!enabled) return;
            var steps = m_steps.ToList();
            void Before(string id, string target)
            {
                QuestTable step = steps.Find(s => s.Id == id);
                steps.Remove(step);
                steps.Insert(steps.FindIndex(s => s.Id == target), step);
            }
            Before("q11", "q07");
            Before("q15", "q23");
            m_steps = steps;
        }

        private bool Equipment => BakeryChapter?.Enabled == true && !BakeryChapter.SideStory && (Current?.Id == "q30" || Current?.Id == "q10");
        private int m_shownIndex = -1;
        private int m_shownCount = -1;
        private bool m_shownHidden;
        private bool m_shownNeedsHome;
        private bool m_storyHidden;
        public bool StoryHidden => BakeryChapter?.WaitingForInvitation == true && Current != null && !IsDone &&
            (Current.Id == "q23" || Current.Id == "q07" && BakeryChapter.Stage < 5);
        // 설계 59: 숨는 걸음(after)의 조건이 됐나(걸음이 바뀌면 다시)
        private bool m_revealed;
        private (string Kind, int Need) m_after;

        public int Index { get; private set; }
        // 사건 종류의 진행(이 걸음이 시작된 뒤 센 수)
        public int Progress { get; private set; }
        public QuestTable Current => Index < m_steps.Count ? m_steps[Index] : null;
        // 지금 걸음의 진행. 상태 종류는 지금 상태를 읽고, count에서 멈춘다. 할 수 없는 걸음(유물을 다 모은 뒤 뽑기)은 다 된 것(옛 저장이 막히지 않게, 2026-10-09 리뷰)
        // 고용 조건 전에는 준비할 일만 보이고 고용 횟수와 보상은 잠긴다.
        public bool Hidden => Current != null && Current.After != null && !m_revealed;
        public bool Revealed => m_revealed;
        public string Prerequisite => Hidden ? m_after.Kind : null;
        public int PrerequisiteCount => Hidden ? m_after.Need : 0;
        public int Prepared { get; private set; }

        public bool GuidePrerequisite()
        {
            switch (Prerequisite)
            {
                case "queue":
                    return m_guide.TryStart(BakeryArea.k_Id, ShelfInteractable.k_Id, GoalCounter.k_Stock, null);
                case "plots":
                    FarmArea farm = m_mall.Farms.FirstOrDefault(f => f.IsOpen && f.Plots.Any(plot => !plot.IsTilled));
                    farm ??= m_mall.Farms.FirstOrDefault(f => f.IsOpen && f.Things.Any(t => t is DigInteractable));
                    return farm != null && m_guide.TryStart(farm.Id, PlotInteractable.k_Id, GoalCounter.k_Till, null);
                case "ovens":
                    return GuideEdit(BakeryArea.k_Id);
                default:
                    return false;
            }
        }

        // 다른 곳의 편집 버튼을 누르지 않도록 목적지에 도착한 뒤 버튼을 가리킨다.
        private bool GuideEdit(string area)
        {
            if (m_mall.Active.Id != area)
            {
                return m_guide.TryStart(area, null, GoalCounter.k_Place, null, QuestTable.k_MenuEdit);
            }

            m_bus.Publish(new Events.MenuPointed(QuestTable.k_MenuEdit));
            return true;
        }

        public int Count => Current == null || Hidden ? 0 : Equipment ? Current.Count : !GoalCounter.IsPossible(Current.Kind, m_mall, Current.Area) ? Current.Count
            : Math.Min(Current.Count, GoalCounter.IsState(Current.Kind, Current.Param) ? GoalCounter.Current(Current.Kind, Current.Param, m_mall, Current.Count) : Progress);
        public bool IsDone => Current != null && !Hidden && Count >= Current.Count;
        // 오늘의 일 상자 단계 = 지금 걸음의 장(사슬이 끝나면 마지막 장)
        public int Chapter => m_steps.Count == 0 ? 0 : (Current ?? m_steps[m_steps.Count - 1]).Chapter;

        public QuestLog(Mall mall, TableSet tables, EventBus bus, Guide guide)
        {
            m_mall = mall;
            m_bus = bus;
            m_guide = guide;
            m_steps = tables.GetAll<QuestTable>();
            GoalCounter.Listen(bus, Counted);
            // 처음 걸음을 이미 보인 것으로 둔다(첫 틱이 「걸음이 바뀌었다」로 길잡이를 끄지 않게)
            m_shownIndex = Index;
            m_shownCount = Count;
        }

        // 매 프레임: 상태 종류는 사건 없이도 바뀌니 다시 본다(바뀌었을 때만 알린다)
        public void Tick()
        {
            if (BakeryChapter.Enabled && !BakeryChapter.SideStory && (Current?.Id == "q07" || Current?.Id == "q08") && BakeryChapter.Farmland >= BakeryChapter.Plots)
                Progress = Current.Count;
            if (Hidden)
            {
                Prepared = GoalCounter.Prepared(m_after.Kind, m_mall);
                m_revealed = Prepared >= m_after.Need || m_after.Kind == "queue" && BakeryChapter.QueueSeen;
            }

            if (BakeryChapter.Enabled && !BakeryChapter.SideStory && IsDone && (Equipment || Current.Id == "q11")) TryClaim();
            else Refresh();
        }

        // 설계 59: 그 종류의 걸음에 닿았나(지났거나 지금 보이는 걸음). 점원 단추는 첫 고용 걸음부터
        public bool Reached(string kind)
        {
            for (int i = 0; i < Index && i < m_steps.Count; i++)
            {
                if (m_steps[i].Kind == kind)
                {
                    return true;
                }
            }

            return Current != null && Current.Kind == kind && !Hidden;
        }

        // 가기: 지금 걸음의 대상으로. 메뉴가 대상이면 그 버튼을 반짝이고(웜뱃은 그대로, 2026-10-08 사용자), 아니면 길잡이가 가리킨다(데려가지 않음, 2026-10-12 사용자). 갈 곳이 없으면 false
        public bool NeedsHome => Current?.Kind == GoalCounter.k_Hire && !Hidden && !IsDone
            && m_mall.Village.Open && m_mall.Village.Count < m_mall.Village.Config.Lots.Count
            && (Current.Param != CounterInteractable.k_Id || m_mall.Village.Count == 0)
            && !m_mall.Village.Residents.Any(r => !r.IsWorking);

        public bool Go()
        {
            QuestTable step = Current;

            if (step == null || IsDone || Hidden)
            {
                return false;
            }

            if (NeedsHome)
            {
                Village village = m_mall.Village;
                bool tunnel = village.Count == VillageArea.k_Lots && !village.Connected;
                string destination = village.Count < VillageArea.k_Lots || tunnel ? village.First.Id : village.Second.Id;
                return m_guide.TryStart(destination, HomeInteractable.k_Id, step.Kind, step.Param);
            }

            if (step.Menu != null)
            {
                if (step.Menu == QuestTable.k_MenuEdit && step.Kind == GoalCounter.k_Place)
                {
                    if (step.Param == OvenInteractable.k_Id)
                    {
                        return GuideEdit(BakeryArea.k_Id);
                    }

                    if (m_mall.Plaza.Tables.GetAll<DecorationTable>().Any(d => d.Id == step.Param))
                    {
                        return GuideEdit(PlazaArea.k_Id);
                    }
                }

                m_bus.Publish(new Events.MenuPointed(step.Menu));
                return true;
            }

            return m_guide.TryStart(step.Area ?? m_mall.Active.Id, step.Thing, step.Kind, step.Param);
        }

        // 받기: 다 한 걸음의 보상을 받고 다음 걸음으로. 이어서 이미 된 걸음은 넘기며 보상을 모아 한 번에 준다
        public bool TryClaim()
        {
            if (!IsDone)
            {
                return false;
            }

            double coins = 0d;
            Dictionary<string, int> items = new Dictionary<string, int>();

            do
            {
                QuestTable step = Current;
                coins += step.Coins;

                if (step.Item != null && step.ItemCount > 0)
                {
                    items[step.Item] = (items.TryGetValue(step.Item, out int n) ? n : 0) + step.ItemCount;
                }

                Index++;
                Progress = 0;
                m_revealed = false;
            }
            while (Current != null && (GoalCounter.IsState(Current.Kind, Current.Param) || !GoalCounter.IsPossible(Current.Kind, m_mall, Current.Area)) && IsDone);

            Rewards.Grant(m_mall.Bakery.Wallet, m_bus, coins, items);
            Refresh();
            return true;
        }

        // 치트: 보상 없이 다음 걸음으로
        public void Skip()
        {
            if (Current == null)
            {
                return;
            }

            Index++;
            Progress = 0;
            m_revealed = false;
            Refresh();
        }

        // 설계 43: 저장한 걸음 · 진행. 걸음은 id로 찾는다(표 순서가 바뀌어도 그 걸음, 2026-10-09). id가 없거나(옛 저장 · 사슬 끝) 표에서 빠졌으면 행 번호(표가 줄었으면 끝으로)
        internal void Restore(string id, int index, int progress, bool revealed = false)
        {
            int found = m_steps.TakeWhile(step => step.Id != id).Count();
            Index = found < m_steps.Count ? found : Math.Max(0, Math.Min(index, m_steps.Count));
            Progress = Math.Max(0, progress);
            m_revealed = revealed;
            // 같은 걸음으로 돌아와도 복원된 우편함이 지금 편지를 확인하게 한다.
            m_shownIndex = -1;
            Refresh();
        }

        private void Counted(string kind, string param, int count)
        {
            QuestTable step = Current;

            // 파기는 그 곳에서 판 칸만(웜뱃이 판다, 2026-10-28 플레이: 다른 곳을 파도 셌다)
            if (step == null || Hidden || step.Kind != kind || step.Param != null && step.Param != param || IsDone
                || kind == GoalCounter.k_Dig && step.Area != null && m_mall.Active.Id != step.Area)
            {
                return;
            }

            // 퀘스트는 계산한 손님 수, 오늘의 일은 판매한 빵 수를 센다.
            Progress = Math.Min(step.Count, Progress + (kind == GoalCounter.k_Sell ? 1 : count));
            Refresh();
        }

        // 걸음이 다 되거나 바뀌면 길잡이(화살표)를 끈다. 진행이 바뀌었을 때만 알린다
        private void Refresh()
        {
            if (Index != m_shownIndex && Hidden)
            {
                m_after = GoalCounter.ParseAfter(Current.After);
                Prepared = GoalCounter.Prepared(m_after.Kind, m_mall);
            }
            else if (!Hidden)
            {
                Prepared = 0;
            }

            // 준비 중에는 고용 횟수 대신 줄·밭·오븐이 바뀔 때만 카드를 갱신한다.
            int count = Hidden ? Prepared : Count;

            // 입주 뒤에도 고용 수는 0이다. 집에서 점원 단추로 안내할 대상이 바뀌는 순간을 따로 알린다.
            bool needsHome = NeedsHome;
            bool changed = Index != m_shownIndex || Hidden != m_shownHidden || needsHome != m_shownNeedsHome || m_storyHidden != StoryHidden;
            m_storyHidden = StoryHidden;
            if (!m_guide.ForStory && (IsDone || changed))
            {
                m_guide.Stop();
            }

            if (!changed && count == m_shownCount)
            {
                return;
            }

            m_shownIndex = Index;
            m_shownCount = count;
            m_shownHidden = Hidden;
            m_shownNeedsHome = needsHome;
            m_bus.Publish(new Events.QuestChanged(this));
        }
    }
}
