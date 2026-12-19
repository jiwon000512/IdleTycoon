using System;
using System.Numerics;

namespace ZooTycoon.Core
{
    // 설계 52 · 61: 호수(물 전체가 사물 하나). 물가에 서면 대상이 되어 던지기 · 낚아채기 · 감기 버튼(행동은 ActionFactory.Fishing.cs, 하는 일은 FishingArea).
    // 물은 걷는 땅(섬 뭍 · 다리) 밖의 굴 바닥 전부라 거리는 가장 가까운 물가까지(배치에서 읽는다)
    public sealed class WaterInteractable : Interactable
    {
        public const string k_Id = "water";

        public FishingArea Fishing { get; }
        // 던진 뒤에는 가까이서 쉬는 알바보다 낚아채기·감기가 먼저다. 상자는 상자 행동으로 감는다.
        public override int TargetPriority => Fishing.Phase != FishingPhase.Idle && Fishing.Pulling == null ? -1 : 0;

        internal WaterInteractable(InteractableTable table, FishingArea fishing) : base(table, fishing)
        {
            Fishing = fishing;
        }

        // 물가까지의 거리(물 안이면 0)
        public override float DistanceTo(Vector2 p)
        {
            return Fishing.Layout.IsWater(p) ? 0f : Vector2.Distance(p, Fishing.Layout.Shore(p, out _));
        }

        public override Vector2? GuidePoint(Vector2 from)
        {
            Vector2 shore = Fishing.Layout.Shore(from, out Vector2 inward);
            return shore - inward * 0.2f;
        }
    }

    // 설계 68: 온천섬 물가의 고정 점원 자리. 직접 던지기와 별개로 지정한 물고기만 창고에 넣는다.
    public sealed class AnglerInteractable : Interactable, IPlaced
    {
        public const string k_Id = "angler";

        public FishingArea Fishing { get; }
        public Vector2 Position { get; }
        public IPlacedKind Kind => Table;

        internal AnglerInteractable(InteractableTable table, FishingArea fishing) : base(table, fishing)
        {
            Fishing = fishing;
            Position = new Vector2((float)fishing.Config.AnglerX, (float)fishing.Config.AnglerY);
        }

        internal bool Advance(Clerk clerk, double seconds, double idlePerCatch = 0d)
        {
            double interval = Fishing.Config.AnglerSeconds / clerk.Boost(TraitTable.k_Speed) + idlePerCatch;
            double total = clerk.AnglerProgress + seconds / interval;
            int count = (int)System.Math.Floor(total + 1e-10d);
            clerk.AnglerProgress = System.Math.Max(0d, total - count);

            if (count == 0)
            {
                return false;
            }

            FishTable fish = Fishing.Tables.Get<FishTable>(Fishing.Config.AnglerFish);
            Fishing.Wombat.Worker.Wallet.AddItem(fish.Item, count);
            return true;
        }

        public override float DistanceTo(Vector2 p)
        {
            return Vector2.Distance(p, Position);
        }

        public override Vector2? GuidePoint(Vector2 from)
        {
            return Position;
        }

        public void MoveTo(Vector2 position)
        {
            throw new InvalidOperationException("낚시 알바 자리는 옮기지 않는다.");
        }
    }
}
