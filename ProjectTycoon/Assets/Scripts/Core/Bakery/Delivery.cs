using System;
using System.Linq;

namespace ZooTycoon.Core
{
    public sealed partial class BakeryArea
    {
        internal Delivery Delivery { get; set; }
    }

    // 설계 66: 진열대가 여럿이어도 같은 빵의 보호량은 한 번만 남긴다.
    public sealed class Delivery
    {
        private readonly Mall m_mall;

        public double Elapsed { get; internal set; }
        public int Shipped { get; internal set; }
        public double Revenue { get; internal set; }
        public int LastCount { get; private set; }
        private bool Active => m_mall.Village?.Count > 0 && m_mall.Bakery.IsOpen && !m_mall.Bakery.Evaluation.Running;

        public Delivery(Mall mall)
        {
            m_mall = mall;
            mall.Bakery.Delivery = this;
        }

        // 판마다 별도 등급을 저장하지 않고 팔 때의 거름·점원·유물을 본다. 집 개선도 품질에 보탠다.
        internal double Quality()
        {
            Village village = m_mall.Village;
            if (village == null || village.Count == 0)
            {
                return 1d;
            }

            BakeryArea bakery = m_mall.Bakery;
            double skill = bakery.Clerks.Count == 0 ? 0d : bakery.Clerks.Max(c => c.Skill) / 100d;
            bool fertilized = m_mall.Farms.Any(farm => farm.Plots.Any(plot => plot.IsFertilized));
            bool equipped = bakery.Wallet.Relics.Slots.Any(relic => relic != null);
            double steps = village.TotalUpgrades + skill + (fertilized ? 1 : 0) + (equipped ? 1 : 0);
            return 1d + Math.Min(3d, steps) * village.Config.QualityStep;
        }

        public void Tick(double dt)
        {
            if (AdvanceClock(dt) == 0)
            {
                return;
            }

            LastCount = 0;
            double sales = Ship();
            if (sales > 0d)
            {
                m_mall.Bakery.Wallet.AddCoins(sales);
            }
        }

        // 오프라인은 구간 안에 도착할 수레 수를 미리 정한다. 온라인은 긴 프레임에도 한 번만 싣는다.
        internal int AdvanceClock(double dt)
        {
            if (!Active || dt <= 0d)
            {
                return 0;
            }

            double period = m_mall.Village.Config.DeliverySeconds;
            Elapsed += dt;
            int trips = (int)Math.Floor(Elapsed / period);
            Elapsed -= trips * period;
            return trips;
        }

        // 오프라인에서는 월급을 뺀 뒤 한 번만 지갑에 넣는다.
        internal double Ship()
        {
            BakeryArea bakery = m_mall.Bakery;
            VillageTable config = m_mall.Village.Config;
            int count = 0;
            double sales = 0d;
            foreach (ShelfInteractable shelf in bakery.Shelves)
            {
                BreadTable bread = shelf.Bread;
                if (bread == null)
                {
                    continue;
                }

                int extra = Math.Min(config.DeliveryLimit - count, bakery.StockOf(bread) - config.Reserve);
                if (extra <= 0)
                {
                    continue;
                }

                double price = CounterInteractable.UnitPrice(bakery, bread);
                double wholesale = Math.Min(price - 1d, Math.Max(1d, Math.Round(price * config.WholesaleRate)));
                while (extra > 0 && shelf.TryPick())
                {
                    extra--;
                    count++;
                    sales += wholesale;
                }

                if (count == config.DeliveryLimit)
                {
                    break;
                }
            }

            // 복귀할 때 뒤의 빈 회차가 마지막 수레의 표시를 0개로 덮지 않는다.
            if (count > 0)
            {
                LastCount = count;
            }

            Shipped += count;
            Revenue += sales;
            return sales;
        }
    }
}
