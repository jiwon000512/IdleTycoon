using System;
using System.Numerics;

namespace ZooTycoon.Core
{
    public sealed partial class BakeryChapter
    {
        // 가장 가까운 작업대에서 행동 버튼을 쓰거나, 손이 닿는 다른 작업대를 바로 짚을 수 있다.
        public int StationCount => Work is MillWorkData job ?
            job.Gate != null ? 3 : job.Folds != null ? 2 : job.Id == "service" ? 7 : FieldStationCount : 0;
        public int Station => ClosestStation(Player);
        public int LargeWater => m_log.LargeWater;
        public int SmallWater => m_log.SmallWater;
        public int Folded => m_log.Folded;
        public string FoldPattern => WorkId == "dough" && Bran ? Work.BranFolds : Work?.Folds;
        public int OrdersServed => m_log.OrdersServed;
        public double StallCoins => m_log.StallCoins;
        public int Prepared => m_log.Prepared;
        public StallTicketData Ticket => WorkId == "service" && OrdersServed < Order.Tickets.Count
            ? Order.Tickets[OrdersServed] : null;

        private void ClearStation()
        {
            m_log.StationJob = null;
            m_log.LargeWater = m_log.SmallWater = m_log.Folded = m_log.Prepared = 0;
        }

        private void RestoreStations()
        {
            if (!Enabled) return;
            // 이미 귀항한 구버전 마을은 장터로 돌려보내지 않고, 지급 기록도 만들지 않는다.
            if (Done("sail") || Done("land")) m_log.Finished.Add("service");
            m_log.OrdersServed = Math.Clamp(OrdersServed, 0, Order.Tickets.Count);
            if (OrdersServed == Order.Tickets.Count) m_log.Finished.Add("service");
            if (m_log.StationJob == null || m_log.StationJob != WorkId) ClearStation();
            else if (Work.Gate is MillGateData gate)
            {
                if (LargeWater < 0 || LargeWater > gate.Large || LargeWater == gate.Target ||
                    SmallWater < 0 || SmallWater > gate.Small) ClearStation();
            }
            else if (FoldPattern != null && (Folded < 0 || Folded >= FoldPattern.Length)) ClearStation();
            else if (Ticket is StallTicketData t && (Prepared < 0 || Prepared > t.Count + (t.Apple ? 3 : 1))) ClearStation();
        }

        public Vector2 StationPoint(int index)
        {
            MillWorkData job = Work;
            if (AtFieldJob) return FieldStationPoint(index);
            if (job.Gate != null) return new Vector2((index - 1) * 1.69f, -5.34f - 6f * (job.Site[0] - '0'));
            if (job.Folds != null)
            {
                Vector2 center = job.Site == "bench" ? WorkPoint(false) - Vector2.UnitX * 0.56f
                    : new Vector2(0, MillStation(job.Site).Y);
                return center + Vector2.UnitX * (index == 0 ? -0.56f : 0.56f);
            }
            return index switch
            {
                0 => new Vector2(-1.57f, -68.38f),
                1 => new Vector2(1.57f, -68.38f),
                2 => new Vector2(0, -70.78f),
                3 => new Vector2(-1.82f, -70.78f),
                4 => new Vector2(-1.85f, -64.92f),
                5 => new Vector2(1.85f, -64.92f),
                _ => new Vector2(0, -66.43f)
            };
        }

        private int ClosestStation(Vector2 at)
        {
            float best = float.MaxValue;
            int result = 0;
            int count = StationCount;
            for (int i = 0; i < count; i++)
            {
                float distance = Vector2.DistanceSquared(at, StationPoint(i));
                if (distance >= best) continue;
                best = distance;
                result = i;
            }
            return result;
        }

        // 노점은 상인이 맡긴 재료를 쓴다. 한 건 안에서는 앞에서부터 맞춘 재료의 수만 저장한다.
        public int NextIngredient
        {
            get
            {
                StallTicketData t = Ticket;
                if (t == null) return -1;
                int extra = Prepared - t.Count;
                if (extra < 0) return t.Bread == "b01" ? 0 : 1;
                if (t.Apple && extra < 2) return 2 + extra;
                return extra == (t.Apple ? 2 : 0) ? t.Cloth ? 4 : 5 : 6;
            }
        }

        private static readonly string[] s_GateLabels = { "mill_fill", "mill_pour", "mill_empty" };
        private static readonly string[] s_GateIcons = { "Sprites/Handwork/drop", "Sprites/Handwork/turn_right", "Sprites/Stories/bank_bucket" };
        private static readonly string[] s_StallLabels = { "mill_loaf_pick", "mill_roll_pick", "mill_fruit_pick", "mill_slice", "mill_cloth", "mill_plate", "mill_hand" };
        private static readonly string[] s_StallIcons = { "Sprites/Shop/Breads/b01", "Sprites/Shop/Breads/b02", "Sprites/Stories/orchard_fruit",
            "Sprites/Interiors/dough_board", "Sprites/Handwork/wrap", "Sprites/Stories/bowl", "Sprites/Stories/bread_bag" };
        private bool NearFruitStand => Player.Y < StationPoint(6).Y - 1.22f;
        private static readonly string[] s_StallHelp = { "mill_need_loaf", "mill_need_roll", "mill_need_apple", "mill_need_slice",
            "mill_need_cloth", "mill_need_plate", "mill_need_hand" };
        private static readonly string[] s_Wishes = { "mill_want_loaf", "mill_want_roll", "mill_want_apple", "mill_want_slice",
            "mill_want_cloth", "mill_want_plate", "mill_want_hand" };

        public string StationIcon(int i) => AtFieldJob ? FieldIcon(i) : Work.Gate != null ? s_GateIcons[i] : Work.Folds != null ?
            i == 0 ? "Sprites/Handwork/turn_left" : "Sprites/Handwork/turn_right" : s_StallIcons[i];
        public bool AtFoldCenter => Work?.Folds != null && Math.Abs(Player.X - FoldCenter.X) <= 0.1f;
        public string OrderLabel => s_StallLabels[NextIngredient];
        public bool TryOrderStep() => Ticket != null && m_mall.Scene.Action == StoryAction.Errand &&
            !m_mall.Mill.Sailing && DoWork(false, NextIngredient);
        private string StationLabel => AtFieldJob ? FieldLabel(Station) : Work.Gate != null ? s_GateLabels[Station] : Work.Folds != null ?
            Station == 0 ? "mill_left" : "mill_right" : s_StallLabels[Station];
        private string StationHint => AtFieldJob ? FieldHint : Work.Gate != null ? "mill_gauge" : Work.Folds != null ?
            FoldPattern[Folded] == 'L' ? "mill_fold_l" : "mill_fold_r" : s_Wishes[NextIngredient];

        private bool AdjustWater(MillGateData gate, int index, out bool complete)
        {
            complete = false;
            string hint = null;
            if (index == 0)
            {
                if (LargeWater == gate.Large) hint = SmallWater == gate.Small ? "mill_drain" : "mill_no_fill";
                else m_log.LargeWater = gate.Large;
            }
            else if (index == 1)
            {
                int quantity = Math.Min(LargeWater, gate.Small - SmallWater);
                if (quantity == 0) hint = SmallWater == gate.Small ? "mill_drain" : "mill_no_pour";
                else
                {
                    m_log.LargeWater -= quantity;
                    m_log.SmallWater += quantity;
                }
            }
            else if (SmallWater == 0) hint = "mill_no_empty";
            else m_log.SmallWater = 0;
            if (hint != null) Respond(Work, hint, Work.Actor);
            complete = LargeWater == gate.Target;
            return hint == null;
        }

        private bool UseStation(MillWorkData job, int index, out bool complete)
        {
            complete = false;
            if (AtFieldJob) return UseFieldStation(job, index, out complete);
            m_log.StationJob = job.Id;
            if (job.Gate != null) return AdjustWater(job.Gate, index, out complete);
            if (job.Folds != null)
            {
                string pattern = FoldPattern;
                if (pattern[Folded] != (index == 0 ? 'L' : 'R'))
                {
                    Respond(job, StationHint, job.Actor);
                    return false;
                }
                complete = ++m_log.Folded == pattern.Length;
                return true;
            }

            StallTicketData t = Ticket;
            if (t == null) return false;
            if (index != NextIngredient)
            {
                if (NearFruitStand) Respond(job, s_StallHelp[NextIngredient], job.Reply);
                else Respond(job, StationHint, t.Trader);
                return false;
            }
            if (index < 6) m_log.Prepared++;
            else
            {
                m_log.Prepared = 0;
                m_log.StallCoins += t.Pay;
                complete = ++m_log.OrdersServed == Order.Tickets.Count;
                Shop.Wallet.AddCoins(t.Pay);
                if (!complete) Respond(job, "mill_paid", job.Reply);
            }
            return true;
        }
    }
}
