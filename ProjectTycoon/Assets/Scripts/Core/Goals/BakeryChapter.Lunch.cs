using System;
using System.Numerics;

namespace ZooTycoon.Core
{
    public sealed partial class BakeryChapter
    {
        public bool PackingLunch => Shipped == 0 && Done("team") && !m_log.PlainLoad;
        public bool CloudPacks => ChoseOther("team");
        public bool PicnicSale => m_log.PicnicSale;
        public int PicnicRolls => !Done("picnic") ? 0 : Order.LunchSize * (ChoseOther("picnic") ? 2 : 1);
        public bool NeedsSale => PackingLunch && Packed == Order.LoafLoad && !PicnicSale;
        public int BagSize => Order.LunchSize;
        public int BagLeft => BagSize - Packed % BagSize;

        // 모눈은 식빵, 보리는 크루아상, 징검은 고른 메뉴다. 채워진 순서를 알면 저장에 수량 하나면 충분하다.
        public string LunchBread(int index)
        {
            if (index < BagSize) return "b01";
            if (index < BagSize * 2) return "b02";
            return ChoseOther("picnic") ? "b02" : "b01";
        }

        private void PackLunch()
        {
            // 직접 하면 봉투 하나씩, 구름에게 맡기면 다음 봉투까지 이어서 채운다.
            int stop = CloudPacks ? Load : Math.Min(Load, Packed + BagLeft);
            while (Packed < stop)
            {
                string bread = LunchBread(Packed);
                int before = Packed;
                foreach (var shelf in Shop.Shelves)
                {
                    if (shelf.Bread?.Id != bread || !shelf.TryPick()) continue;
                    m_log.Packed++;
                    break;
                }
                if (Packed == before) break;
            }
            m_log.Reserving = Packed < stop;
            Checkpoint();
        }

        private bool UnpackLunch()
        {
            int before = Packed;
            while (Packed > 0)
            {
                BreadTable bread = Shop.Tables.Get<BreadTable>(LunchBread(Packed - 1));
                bool returned = false;
                // 같은 빵이 남은 진열대를 먼저 채워서 다른 종류를 돌려놓을 빈 칸을 남긴다.
                for (int pass = 0; pass < 2 && !returned; pass++)
                {
                    foreach (var shelf in Shop.Shelves)
                    {
                        if (pass == 0 ? !shelf.HasRoomFor(bread) : shelf.Bread != null) continue;
                        if (shelf.Put(bread, 1) != 1) continue;
                        m_log.Packed--;
                        returned = true;
                        break;
                    }
                }
                if (!returned) break;
            }
            if (Packed == before) return false;
            m_log.Reserving = false;
            Checkpoint();
            return true;
        }

        private bool LunchTogether(double dt)
        {
            if (m_talking && (m_partnerIndex != 0 || Companion != null)) EndConversation();
            m_talking = true;
            m_location = Shop;
            m_partnerIndex = 0;
            Resident cloud = m_mall.Stories.Cloud;
            cloud.OnStage = true;
            Vector2 station = CloudPacks || Shop.Counters.Count == 0 ? Bench : Shop.Counters[0].Position;
            Partner ??= WalkIn(cloud, cloud.Look, station, -1f);
            Approach(Partner, station, -1f, dt, CloudPacks ? station - Vector2.UnitX * 1.64f : (Vector2?)null);
            Partner.Line = Vector2.DistanceSquared(Partner.Position, Player) > 5f ? null :
                NeedsSale ? "mill_picnic_done" : CloudPacks ? "mill_picnic_cloud" : "mill_picnic_pack";
            return true;
        }
    }
}
