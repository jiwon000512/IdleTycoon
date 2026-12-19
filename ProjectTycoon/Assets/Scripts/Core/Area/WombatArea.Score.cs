using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace ZooTycoon.Core
{
    public abstract partial class WombatArea
    {
        public int RoutePoints { get; private set; }
        public int DecorPoints => Village == null ? 0 : Village.DecorCount * Village.Config.DecorPoints;
        public int LayoutPoints => RoutePoints + DecorPoints;
        public double TipChance => Wombat.Worker.Wallet.Stars.TipChance(Id) + LayoutTip;

        internal double FinalTipChance(double boost)
        {
            StarConfigTable config = Wombat.Worker.Wallet.Stars.Config(Id);
            return Math.Min(config.TipMax, TipChance * boost);
        }

        public double LayoutTip
        {
            get
            {
                Stars stars = Wombat.Worker.Wallet.Stars;
                double chance = stars.TipChance(Id);
                if (chance <= 0d || Village == null)
                {
                    return 0d;
                }

                VillageTable config = Village.Config;
                return Math.Min(stars.Config(Id).TipMax - chance, LayoutPoints / config.PointsPerTip * config.TipStep);
            }
        }

        // 배치를 바꿀 때만 계산한다. 일시적인 장애물과 손님 대기는 빼고 같은 자리를 잇는 직선과 보행 거리를 비교한다.
        protected void ScoreRoutes(BurrowNav nav, IEnumerable<Vector2> stops, IEnumerable<Vector2> destinations)
        {
            RoutePoints = 0;
            Vector2[] ends = destinations.ToArray();
            double direct = 0d;
            double walked = 0d;
            foreach (Vector2 stop in stops)
            {
                foreach (Vector2 end in ends)
                {
                    if (!Measure(Entrance, stop) || !Measure(stop, end) || !Measure(end, Entrance))
                    {
                        return;
                    }
                }
            }

            if (walked > 0d)
            {
                VillageTable config = Tables.Get<VillageTable>(VillageTable.k_Main);
                RoutePoints = config.RouteThresholds.Count(value => direct / walked >= value) * config.RouteStep;
            }

            bool Measure(Vector2 from, Vector2 to)
            {
                if (from == to)
                {
                    return true;
                }

                List<Vector2> path = nav.FindPath(from, to);
                direct += Vector2.Distance(from, to);
                foreach (Vector2 point in path)
                {
                    walked += Vector2.Distance(from, point);
                    from = point;
                }

                return path.Count > 0;
            }
        }
    }
}
