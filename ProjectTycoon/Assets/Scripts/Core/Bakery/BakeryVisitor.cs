using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace ZooTycoon.Core
{
    // 설계 08 v0.5 · 손님 동선 설계 v0.2 5·6·7장 · 리뷰 R2: 빵집 손님 한 명. 할 일은 자기 행동 트리(Brain)와 잎 행동으로 스스로 정한다.
    // 구멍에서 톡 나와 → 빵을 고르고 진열대로 → 집기(비었으면 기다림) → 줄 → 계산 → 구멍으로. 빵을 못 찾으면 그냥 나간다.
    // 설계 24: 똥 둘레를 피해 걷고, 가려는 곳까지 길이 없으면 🤢 → 빵을 포기하고 구멍으로(나가는 길은 막혀도 지나간다)
    public sealed class BakeryVisitor : Visitor
    {
        private readonly BtNode<BakeryVisitor> m_brain;
        private readonly HashSet<string> m_tried = new HashSet<string>();
        private double m_patience;
        private Vector2 m_shelfPosition;
        // 똥 둘레에 길이 막혀 이번 걸음을 못 간다(걷던 잎이 실패해 포기 가지로 넘어간다)
        private bool m_blocked;

        public BakeryArea Bakery { get; }
        public int Customer { get; internal set; }
        protected override WombatArea Area => Bakery;
        // 지금 찾는 빵과 그 진열대
        public BreadTable Bread { get; private set; }
        public ShelfInteractable Shelf { get; private set; }
        public int Quantity { get; private set; }
        public bool CarriesBread { get; private set; }
        public bool Angry { get; private set; }
        // 설계 24: 똥에 길이 막혀 빵을 포기했다
        public bool Disgusted { get; private set; }
        public bool Paid { get; private set; }

        internal bool LeadsQueue()
        {
            if (Phase != VisitorPhase.ToQueue && Phase != VisitorPhase.Queued) return false;
            foreach (CounterInteractable counter in Bakery.Counters)
                if (counter.Queue.Count > 0 && counter.Queue[0] == this) return true;
            return false;
        }
        // 진열대 앞 서는 자리를 잡고 있다(다른 손님이 같은 자리에 서지 않게 곳이 본다)
        public bool HasSpot { get; private set; }
        public Vector2 Spot { get; private set; }

        internal BakeryVisitor(int id, VisitorTable look, BakeryArea bakery, PlazaVisitor from)
            : base(id, look, bakery.Layout.HoleInside, bakery.Tables, from?.Resident, from?.ExtraVisit ?? false)
        {
            Bakery = bakery;
            m_patience = bakery.Config.PatienceSeconds;
            m_brain = BuildBrain();
        }

        // 배치가 바뀌었다: 걷는 중이면 같은 목적지로 새 길을 찾는다(줄에 선·서러 가는 손님은 계산대가 옮긴다)
        internal void Repath()
        {
            // 보관하거나 옮긴 진열대의 옛 자리에서는 빵을 집지 않는다.
            if ((Phase == VisitorPhase.Walking || Phase == VisitorPhase.Looking) && Shelf != null
                && (Shelf.Position != m_shelfPosition || !Bakery.Shelves.Contains(Shelf)))
            {
                Mover.Place(Position);
                HasSpot = false;
                Shelf = null;
                Bubble.Clear();
                return;
            }

            if (Moving && Phase != VisitorPhase.ToQueue && Phase != VisitorPhase.Queued)
            {
                WalkTo(Mover.Destination, Mover.ArriveFacing);
            }
        }

        // 설계 24: 똥 둘레를 피해 걷는다. 길이 없으면 사러 가는 중엔 🤢(걷던 잎이 실패해 포기 가지로), 나가는 중엔 둘레를 무시하고 지나간다(가게가 멈추지 않게)
        internal void WalkTo(Vector2 target, Facing arrive)
        {
            if (Mover.WalkTo(Bakery.Layout.Nav, target, arrive, Phase == VisitorPhase.Leaving))
            {
                return;
            }

            m_blocked = true;
            m_patience = 0d;
            Disgusted = true;
            Bubble.Show(BubbleTable.k_Yuck);
        }

        // 계산대가 값을 받았다
        internal void Pay()
        {
            Paid = true;
            CarriesBread = false;
            Bubble.Show(BubbleTable.k_Heart);
        }

        protected override bool Act(double dt)
        {
            if (m_brain.Tick(this, dt) == BtStatus.Running)
            {
                return true;
            }

            HasSpot = false;
            return false;
        }

        // 5장 트리. 마디가 진행 상태를 가지므로 손님마다 새로 만든다
        private BtNode<BakeryVisitor> BuildBrain()
        {
            BtNode<BakeryVisitor> pick = new BtAction<BakeryVisitor>(v => v.StartPick(), (v, dt) => v.TickPick(dt));
            BtNode<BakeryVisitor> findOnce = new BtSequence<BakeryVisitor>(
                new BtAction<BakeryVisitor>(null, (v, dt) => v.ChooseBread()),
                new BtAction<BakeryVisitor>(v => v.StartWalkToShelf(), (v, dt) => v.TickWalk()),
                new BtSelector<BakeryVisitor>(
                    pick,
                    new BtSequence<BakeryVisitor>(
                        new BtAction<BakeryVisitor>(v => v.StartLook(), (v, dt) => v.TickLook(dt)),
                        new BtAction<BakeryVisitor>(v => v.StartPick(), (v, dt) => v.TickPick(dt)))));

            return new BtSelector<BakeryVisitor>(
                new BtSequence<BakeryVisitor>(
                    new BtAction<BakeryVisitor>(v => v.StartEnter(), (v, dt) => v.TickHopStatus(dt)),
                    new BtRepeat<BakeryVisitor>(v => v.m_patience > 0d && v.Bakery.Shelves.Count > 0, findOnce),
                    new BtAction<BakeryVisitor>(v => v.StartToQueue(), (v, dt) => v.TickToQueue()),
                    new BtAction<BakeryVisitor>(null, (v, dt) => v.TickWaitCheckout()),
                    new BtAction<BakeryVisitor>(v => v.StartLeave(), (v, dt) => v.TickWalk()),
                    new BtAction<BakeryVisitor>(v => v.StartExit(), (v, dt) => v.TickHopStatus(dt))),
                new BtSequence<BakeryVisitor>(
                    new BtAction<BakeryVisitor>(v => v.StartAngry(), (v, dt) => v.TickWalk()),
                    new BtAction<BakeryVisitor>(v => v.StartExit(), (v, dt) => v.TickHopStatus(dt))));
        }

        // ---------- 잎 행동 ----------

        // 구멍 안에서 톡 뛰어내려 구멍 아래 바닥에 선다
        private bool StartEnter()
        {
            StartHop(VisitorPhase.Entering, Bakery.Layout.HoleInside, Bakery.Layout.HoleFloor);
            return true;
        }

        // 나가기: 구멍 아래 바닥에서 톡 뛰어 구멍 안으로
        private bool StartExit()
        {
            StartHop(VisitorPhase.Exiting, Bakery.Layout.HoleFloor, Bakery.Layout.HoleInside);
            return true;
        }

        private BtStatus TickHopStatus(double dt)
        {
            return TickHop(dt) ? BtStatus.Success : BtStatus.Running;
        }

        // 단골은 좋아하는 빵부터, 그다음은 안 가 본 빵 중 가중치 난수. 재고는 가 봐야 안다.
        // 설계 17: 진열대는 그 빵 재고가 있는 가장 가까운 곳, 없으면 가장 가까운 진열대(거기서 기다린다)
        private BtStatus ChooseBread()
        {
            if (Shelf == null && Bread != null)
            {
                return Choose(Bread);
            }

            int weightSum = 0;

            foreach (BreadTable bread in Bakery.UnlockedBreads)
            {
                if (m_tried.Contains(bread.Id))
                {
                    continue;
                }

                if (Customer != 0 && bread.Id == Bakery.Chapter.Favorite(Customer) || Resident != null && bread.Id == Resident.Favorite)
                {
                    return Choose(bread);
                }

                weightSum += bread.Weight;
            }

            if (weightSum == 0)
            {
                if (Bread == null)
                {
                    return BtStatus.Failure;
                }

                Shelf = Bakery.ShelfFor(Bread, Position);
                return Shelf != null ? BtStatus.Success : BtStatus.Failure;
            }

            double roll = Bakery.Random.NextDouble() * weightSum;
            BreadTable chosen = null;

            foreach (BreadTable bread in Bakery.UnlockedBreads)
            {
                if (m_tried.Contains(bread.Id))
                {
                    continue;
                }

                chosen = bread;
                roll -= bread.Weight;

                if (roll < 0d)
                {
                    break;
                }
            }

            return Choose(chosen);
        }

        private BtStatus Choose(BreadTable chosen)
        {
            Bread = chosen;
            Shelf = Bakery.ShelfFor(chosen, Position);
            m_tried.Add(chosen.Id);
            // 진열대가 하나도 없으면(다 보관함) 빵을 못 찾은 것
            return Shelf != null ? BtStatus.Success : BtStatus.Failure;
        }

        // 그 진열대의 빈 서는 자리를 잡고 걷는다. 이미 그 진열대 자리에 서 있으면 그대로
        private bool StartWalkToShelf()
        {
            Phase = VisitorPhase.Walking;
            m_shelfPosition = Shelf.Position;

            if (HasSpot && IsShelfSpot(Shelf, Spot))
            {
                return true;
            }

            HasSpot = false;
            Spot = Bakery.FreeSpot(Shelf);
            HasSpot = true;
            WalkTo(Spot, Bakery.Layout.ShelfFacing(Shelf, Spot));
            return true;
        }

        private BtStatus TickWalk()
        {
            if (m_blocked || Phase == VisitorPhase.Walking && Shelf == null)
            {
                return BtStatus.Failure;
            }

            return Moving ? BtStatus.Running : BtStatus.Success;
        }

        // 단골은 봉지에 들어갈 만큼만 집는다. 계산은 실제로 집은 개수로 한 번 한다.
        private bool StartPick()
        {
            int limit = Resident == null ? 1 : Bakery.Wallet.Village.Config.BagSize;
            while (Quantity < limit && Shelf.Bread == Bread && Shelf.TryPick())
            {
                Quantity++;
            }

            if (Quantity == 0)
            {
                return false;
            }

            Phase = VisitorPhase.Picking;
            Timer = Bakery.Config.PickSeconds;
            Bakery.Bus.Publish(new Events.BakeryVisitorPicked(this));
            return true;
        }

        private BtStatus TickPick(double dt)
        {
            Timer -= dt;

            if (Timer > 0d)
            {
                return BtStatus.Running;
            }

            CarriesBread = true;
            return BtStatus.Success;
        }

        // 빈 진열대 앞에서 최대 lookSeconds(남은 인내까지) 두리번. 그사이 재고가 생기면 바로 성공
        private bool StartLook()
        {
            if (m_patience <= 0d)
            {
                return false;
            }

            Phase = VisitorPhase.Looking;
            Timer = Math.Min(Bakery.Config.LookSeconds, m_patience);
            Bubble.Show(BubbleTable.k_Wait);
            return true;
        }

        private BtStatus TickLook(double dt)
        {
            if (Shelf == null)
            {
                return BtStatus.Failure;
            }

            if (Shelf.Bread == Bread && Shelf.Stock > 0)
            {
                Bubble.Clear();
                return BtStatus.Success;
            }

            Timer -= dt;
            m_patience -= dt;

            if (Timer > 0d)
            {
                return BtStatus.Running;
            }

            Bubble.Clear();
            return BtStatus.Failure;
        }

        // 집은 순서대로 줄 번호를 받고 그 자리로 걷는다
        private bool StartToQueue()
        {
            HasSpot = false;
            Phase = VisitorPhase.ToQueue;
            Bakery.ShortestQueue(Position).Join(this);
            return true;
        }

        private BtStatus TickToQueue()
        {
            if (m_blocked)
            {
                return BtStatus.Failure;
            }

            if (Moving)
            {
                return BtStatus.Running;
            }

            Phase = VisitorPhase.Queued;
            return BtStatus.Success;
        }

        // 앞사람이 빠지면 계산대가 한 칸씩 앞으로 걷게 한다. 계산이 끝나면 성공(그 길이 똥에 막히면 실패)
        private BtStatus TickWaitCheckout()
        {
            if (Paid)
            {
                return BtStatus.Success;
            }

            return m_blocked ? BtStatus.Failure : BtStatus.Running;
        }

        private bool StartLeave()
        {
            m_blocked = false;
            Phase = VisitorPhase.Leaving;
            WalkTo(Bakery.Layout.HoleFloor, Facing.Up);
            return true;
        }

        // 빵을 못 찾았거나 똥에 길이 막혔다: 줄에서 빠지고(든 빵은 사라진다) 구멍으로
        private bool StartAngry()
        {
            // 2026-09-25: 「!!」 말풍선 없이 그냥 나간다(설계 22에서 되살렸다가 2026-09-26 다시 뺌). 똥에 막혔으면 🤢는 WalkTo가 띄웠다
            Angry = true;
            HasSpot = false;
            CarriesBread = false;
            m_blocked = false;
            Bakery.LeaveQueue(this);
            Phase = VisitorPhase.Leaving;
            WalkTo(Bakery.Layout.HoleFloor, Facing.Up);
            Bakery.Bus.Publish(new Events.BakeryVisitorGaveUp(this));
            return true;
        }

        private bool IsShelfSpot(ShelfInteractable shelf, Vector2 p)
        {
            foreach (Vector2 spot in Bakery.Layout.ShelfSpots(shelf))
            {
                if (Vector2.DistanceSquared(spot, p) < 0.01f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
