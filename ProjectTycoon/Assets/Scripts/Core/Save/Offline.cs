using System;
using System.Collections.Generic;
using System.Linq;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    public sealed class OfflineReport
    {
        public double Seconds;
        // 총매출 중 납품한 개수와 금액은 따로도 보여 준다.
        public double Sales;
        public int Shipped;
        public int Dishes;
        public double DishSales;
        public double Revenue;
        public double Wages;
        public Dictionary<string, int> Items = new Dictionary<string, int>();

        public double Coins => Sales - Wages;
    }

    // 설계 43·66: 손님 간격과 점원 딴짓은 평균으로 잡는다. 생산·판매·납품은 시간순으로 같은 재고를 쓴다.
    public static class Offline
    {
        public static OfflineReport Settle(ZooState state, Mall mall, TableSet tables, double seconds)
        {
            double t = Math.Clamp(seconds, 0d, tables.Get<ConfigTable>(ConfigTable.k_OfflineMaxSeconds).Value);
            OfflineReport report = new OfflineReport { Seconds = t };
            if (t <= 0d)
            {
                return report;
            }

            Dictionary<string, int> before = state.Items.ToDictionary(item => item.Key, item => item.Value);
            BakeryArea bakery = mall.Bakery;
            Delivery delivery = mall.Delivery;
            int shipped = delivery.Shipped;
            double revenue = delivery.Revenue;
            PlazaConfigTable plaza = tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main);
            double trip = tables.Get<ConfigTable>(ConfigTable.k_OfflineTripSeconds).Value;
            Dictionary<Clerk, double> idle = IdleTimes(mall, tables, trip, t);
            List<Baker> bakers = new List<Baker>();
            List<Farmer> farmers = new List<Farmer>();

            foreach (Clerk clerk in mall.Payroll.Clerks)
            {
                if (clerk.Thing is OvenInteractable oven)
                {
                    bakers.Add(new Baker(oven, clerk, trip + idle[clerk]));
                }
                else if (clerk.Thing is BarnInteractable barn)
                {
                    farmers.Add(new Farmer(barn.Farm, tables.Get<CropTable>(clerk.Product), trip + idle[clerk]));
                }
                else if (clerk.Thing is AnglerInteractable angler)
                {
                    // 고정 자리에서 낚은 물고기는 판매·납품에 쓰지 않아 한 번에 정산한다.
                    angler.Advance(clerk, t, idle[clerk]);
                }
            }

            // 축복이 끝나는 시점에 속도와 단가를 다시 읽는다. 판매와 납품이 겹치면 손님 먼저.
            double customers = mall.OfflineOrderProgress;
            Dictionary<BreadTable, double> weights = new Dictionary<BreadTable, double>();
            double kitchenSeconds = 0d;
            double blessed = Math.Min(t, state.Blessing.Remaining);
            Run(blessed);
            Run(t - blessed);
            mall.OfflineOrderProgress = customers;

            void Run(double duration)
            {
                if (duration <= 0d)
                {
                    return;
                }

                // 비율을 초로 되돌릴 때 생기는 잔차를 틱으로 재시도하지 않는다. 횟수와 시각을 먼저 정한다.
                kitchenSeconds += ServeDishes(mall, plaza, idle, duration, report);
                double rate = SalesRate(bakery, plaza, idle, out double tipChance);
                double start = customers;
                customers += duration * rate;
                int orders = (int)Math.Floor(customers + 1e-10d);
                customers = Math.Max(0d, customers - orders);
                double offset = delivery.Elapsed;
                int trips = delivery.AdvanceClock(duration);
                double period = trips > 0 ? mall.Village.Config.DeliverySeconds : 0d;
                int order = 1;
                int cart = 1;
                double elapsed = 0d;
                while (elapsed < duration)
                {
                    double checkout = order <= orders ? Math.Min(duration, (order - start) / rate) : double.PositiveInfinity;
                    double shipping = cart <= trips ? Math.Min(duration, cart * period - offset) : double.PositiveInfinity;
                    double next = Math.Min(duration, Math.Min(checkout, shipping));
                    foreach (Farmer farmer in farmers)
                    {
                        next = Math.Min(next, farmer.NextHarvest);
                    }

                    double dt = next - elapsed;
                    foreach (Baker baker in bakers)
                    {
                        baker.Work(dt);
                    }

                    foreach (Farmer farmer in farmers)
                    {
                        farmer.Work(dt, next);
                    }

                    if (next == checkout)
                    {
                        report.Sales += Sell(bakery, weights, tipChance);
                        order++;
                    }

                    if (next == shipping)
                    {
                        delivery.Ship();
                        cart++;
                    }

                    elapsed = next;
                }

                foreach (OvenInteractable oven in bakery.Ovens.Where(o => bakery.ClerkOf(o) == null))
                {
                    oven.Tick(duration);
                }

                foreach (FarmArea farm in mall.Farms.Where(f => f.ClerkOf(f.Barn) == null))
                {
                    foreach (PlotInteractable plot in farm.Plots)
                    {
                        plot.Tick(duration);
                    }
                }

                state.Blessing.Tick(duration);
                foreach (Farmer farmer in farmers)
                {
                    farmer.NextHarvest -= duration;
                }
            }

            report.Shipped = delivery.Shipped - shipped;
            report.Revenue = delivery.Revenue - revenue;
            report.DishSales = Math.Round(report.DishSales);
            report.Sales = Math.Round(report.Sales) + report.Revenue + report.DishSales;
            foreach (KeyValuePair<string, int> item in state.Items)
            {
                before.TryGetValue(item.Key, out int count);
                if (item.Value != count)
                {
                    report.Items[item.Key] = item.Value - count;
                }
            }

            // 월급은 판 돈 안에서 한 번만. 온라인 월급날에는 남은 시간부터 이어 간다.
            Payroll payroll = mall.Payroll;
            int paydays = t < payroll.UntilPayday ? 0 : 1 + (int)Math.Floor((t - payroll.UntilPayday) / payroll.Period);
            int kitchenPaydays = kitchenSeconds < payroll.UntilPayday ? 0 : 1 + (int)Math.Floor((kitchenSeconds - payroll.UntilPayday) / payroll.Period);
            report.Wages = Math.Min(report.Sales, payroll.Clerks.Sum(clerk =>
                (clerk.Thing is CuttingBoardInteractable ? kitchenPaydays : paydays) * (double)clerk.Wage));
            payroll.UntilPayday += paydays * payroll.Period - t;
            state.AddCoins(report.Coins);

            RelicMerchant merchant = mall.Plaza.Merchant;
            double until = merchant.UntilNext - t;
            merchant.Restore(until > 0d ? until : plaza.MerchantEvery - (-until % plaza.MerchantEvery));
            bakery.Evaluation.Cooldown = Math.Max(0d, bakery.Evaluation.Cooldown - t);
            mall.Restaurant.Evaluation.Cooldown = Math.Max(0d, mall.Restaurant.Evaluation.Cooldown - t);
            return report;
        }

        // 수조에서 예약되지 않은 몫만 판다. 재고가 떨어진 시각까지만 횟집 점원의 월급을 센다.
        private static double ServeDishes(Mall mall, PlazaConfigTable plaza, Dictionary<Clerk, double> idle, double duration, OfflineReport report)
        {
            RestaurantArea shop = mall.Restaurant;
            if (!shop.IsOpen || shop.Clerks.Count == 0 || !shop.DiningTables.Any(table => shop.Layout.Seats(table).Count > 0))
            {
                return 0d;
            }

            List<(TankInteractable tank, DishTable dish, int count)> menu = new List<(TankInteractable, DishTable, int)>();
            int stock = 0;
            double cut = 0d;
            foreach (TankInteractable tank in shop.Tanks)
            {
                foreach (DishTable dish in shop.Dishes)
                {
                    int count = tank.FreeOf(dish);
                    if (count > 0)
                    {
                        menu.Add((tank, dish, count));
                        stock += count;
                        cut += count * dish.CutSeconds;
                    }
                }
            }

            if (stock == 0)
            {
                mall.OfflineDishProgress = 0d;
                return 0d;
            }

            double service = 0d;
            double tips = 0d;
            foreach (Clerk clerk in shop.Clerks)
            {
                Interactable board = clerk.Thing;
                double speed = board.UpgradeValue(board.UpgradeLevel) * clerk.CutSpeed(shop.Config);
                double rate = 1d / (shop.Config.TripSeconds + cut / stock / speed + idle[clerk]);
                service += rate;
                tips += rate * shop.FinalTipChance(clerk.Boost(TraitTable.k_Tip));
            }

            double demand = shop.Wallet.Scale(BlessingTable.k_Visitors) / plaza.ArrivalSeconds * (1d - plaza.BrowseChance);
            double capacity = Math.Min(demand, service);
            if (capacity <= 0d)
            {
                return 0d;
            }

            double start = mall.OfflineDishProgress;
            double worked = Math.Min(duration, (stock - start) / capacity);
            double progress = start + worked * capacity;
            int sold = Math.Min(stock, (int)Math.Floor(progress + 1e-10d));
            mall.OfflineDishProgress = Math.Max(0d, progress - sold);

            // 원래 비율에 가장 못 미치는 종류부터 하나씩. 여러 수조의 같은 종도 각자 가진 만큼만 빠진다.
            int[] taken = new int[menu.Count];
            for (int n = 1; n <= sold; n++)
            {
                int pick = 0;
                for (int i = 1; i < menu.Count; i++)
                {
                    if (n * menu[i].count - stock * taken[i] > n * menu[pick].count - stock * taken[pick])
                    {
                        pick = i;
                    }
                }

                taken[pick]++;
                (TankInteractable tank, DishTable dish, _) = menu[pick];
                tank.SellFree(dish);
                double price = shop.UnitPrice(dish);
                report.Dishes++;
                report.DishSales += price + tips / service * shop.Tip(price);
            }

            return worked;
        }

        private static double SalesRate(BakeryArea bakery, PlazaConfigTable plaza, Dictionary<Clerk, double> idle, out double tipChance)
        {
            ZooState state = bakery.Wallet;
            double demand = state.Scale(BlessingTable.k_Visitors) / plaza.ArrivalSeconds * (1d - plaza.BrowseChance);
            double checkout = 0d;
            double tips = 0d;
            foreach (CounterInteractable counter in bakery.Counters)
            {
                Clerk clerk = bakery.ClerkOf(counter);
                if (clerk == null)
                {
                    continue;
                }

                double speed = counter.UpgradeValue(counter.UpgradeLevel) * state.Scale(BlessingTable.k_Checkout) * clerk.Boost(TraitTable.k_Speed);
                double rate = 1d / (bakery.Config.CheckoutSeconds / speed + idle[clerk]);
                checkout += rate;
                tips += rate * bakery.FinalTipChance(clerk.Boost(TraitTable.k_Tip));
            }

            tipChance = checkout > 0d ? tips / checkout : 0d;
            return bakery.IsOpen ? Math.Min(demand, checkout) : 0d;
        }

        // 진열한 빵의 비중만 쌓아 가장 밀린 빵부터 하나씩 판다. 품절된 동안 주문을 쌓지 않는다.
        private static double Sell(BakeryArea bakery, Dictionary<BreadTable, double> weights, double tipChance)
        {
            BreadTable chosen = null;
            double total = 0d;
            foreach (BreadTable bread in bakery.UnlockedBreads)
            {
                if (bakery.StockOf(bread) == 0)
                {
                    continue;
                }

                weights.TryGetValue(bread, out double score);
                weights[bread] = score + bread.Weight;
                total += bread.Weight;
                if (chosen == null || weights[bread] > weights[chosen])
                {
                    chosen = bread;
                }
            }

            if (chosen == null)
            {
                return 0d;
            }

            weights[chosen] -= total;
            bakery.Shelves.First(shelf => shelf.Bread == chosen).TryPick();
            double price = CounterInteractable.UnitPrice(bakery, chosen);
            if (bakery.Wallet.Relics.CountSale())
            {
                price *= 2d;
            }

            return price + tipChance * Math.Max(1d, Math.Round(price * bakery.Evaluation.Config.TipRate));
        }

        private sealed class Baker
        {
            private readonly OvenInteractable m_oven;
            private readonly BreadTable m_bread;
            private readonly double m_trip;
            private readonly Clerk m_clerk;
            private double m_wait;

            public Baker(OvenInteractable oven, Clerk clerk, double trip)
            {
                m_oven = oven;
                m_bread = oven.Bakery.Tables.Get<BreadTable>(clerk.Product);
                m_trip = trip;
                m_clerk = clerk;
            }

            public void Work(double dt)
            {
                BakeryArea bakery = m_oven.Bakery;
                while (dt > 0d)
                {
                    double wait = Math.Min(dt, m_wait);
                    dt -= wait;
                    m_wait -= wait;
                    if (dt <= 0d)
                    {
                        return;
                    }

                    if (m_clerk.Worker.Hands.Count > 0)
                    {
                        if (!m_clerk.TryStockCarriedBread())
                        {
                            return;
                        }

                        m_wait = m_trip;
                        continue;
                    }

                    if (m_oven.IsEmpty && !m_oven.TryLoad(m_bread))
                    {
                        return;
                    }

                    if (m_oven.Ready == 0)
                    {
                        double bake = m_oven.Remaining / m_oven.Speed;
                        m_oven.Tick(dt);
                        if (m_oven.Ready == 0)
                        {
                            return;
                        }

                        dt -= bake;
                    }

                    BreadTable bread = m_oven.Bread;
                    ShelfInteractable shelf = bakery.Shelves.FirstOrDefault(s => s.HasRoomFor(bread));
                    if (shelf == null && (bakery.StockOf(bread) == 0 || !bakery.Ovens.Any(o => bakery.ClerkOf(o) is Clerk c &&
                        c.Product != bread.Id && bakery.Shelves.All(s => s.Bread?.Id != c.Product))))
                    {
                        shelf = bakery.Shelves.FirstOrDefault(s => s.Bread == null);
                    }

                    if (shelf == null)
                    {
                        return;
                    }

                    int count = m_oven.Take(Math.Min(m_clerk.Worker.Hands.Capacity, shelf.Capacity - shelf.Stock));
                    shelf.Put(bread, count);
                    m_wait = m_trip;
                }
            }
        }

        private sealed class Farmer
        {
            private readonly FarmArea m_farm;
            private readonly CropTable m_crop;
            private readonly double m_trip;
            private readonly ZooState m_wallet;

            public double NextHarvest { get; set; }

            public Farmer(FarmArea farm, CropTable crop, double trip)
            {
                m_farm = farm;
                m_crop = crop;
                m_trip = trip;
                m_wallet = farm.Wombat.Worker.Wallet;
                NextHarvest = trip;
            }

            public void Work(double dt, double now)
            {
                foreach (PlotInteractable plot in m_farm.Plots)
                {
                    plot.Tick(dt);
                    if (NextHarvest > now || !plot.IsTilled)
                    {
                        continue;
                    }

                    if (plot.IsRipe)
                    {
                        plot.Harvest(m_wallet, m_farm.Random, true);
                    }

                    if (plot.IsEmpty)
                    {
                        plot.Plant(m_crop, m_wallet.TrySpendItem(m_farm.Config.ManureItem, 1));
                    }
                }

                if (NextHarvest <= now)
                {
                    double grow = m_farm.Plots.Where(p => !p.IsEmpty).Select(p => p.Remaining).DefaultIfEmpty(double.PositiveInfinity).Min();
                    NextHarvest = now + m_trip + grow / m_wallet.Scale(BlessingTable.k_Grow);
                }
            }
        }

        private static Dictionary<Clerk, double> IdleTimes(Mall mall, TableSet tables, double trip, double t)
        {
            ClerkConfigTable config = tables.Get<ClerkConfigTable>(ClerkConfigTable.k_Main);
            double alarm = mall.Bakery.Wallet.Relics.Value(RelicTable.k_Clock);
            double rest = mall.Village == null ? 1d : 1d + mall.Village.DecorCount * mall.Village.Config.RestBonus;
            double chat = config.ChatDialogues.Count == 0 ? 0d : trip + config.ChatDialogues.Select(id => tables.Get<DialogueTable>(id)).Average(d => d.Lines.Count * d.LineSeconds);
            Dictionary<Clerk, double> chances = mall.Payroll.Clerks.ToDictionary(c => c, c => IdleChance(mall, c, config, t));
            Dictionary<Clerk, double> idle = new Dictionary<Clerk, double>();

            foreach (Clerk clerk in chances.Keys)
            {
                double seconds = config.IdleSecondsMin + (config.IdleSecondsMax - config.IdleSecondsMin) * (100 - clerk.Skill) / 100d;
                seconds = alarm > 0d ? Math.Min(seconds, alarm) : seconds;
                double chatShare = clerk.Home.Clerks.Count > 1 ? config.ChatChance : 0d;
                // 옆 점원이 수다에 부르면 멍·산책은 그 자리에서 끝난다. 중간에 불려 남은 절반을 대화로 대신한다.
                double invited = chatShare * clerk.Home.Clerks.Where(c => c != clerk).Select(c => chances[c]).DefaultIfEmpty().Average();
                double outing = clerk.Home.CanLeave ? config.OutingChance : 0d;
                double interrupted = (1d - chatShare - outing) * invited * (seconds * 0.5d - chat);
                double outside = Math.Max(0d, seconds - trip) * outing;
                idle[clerk] = chances[clerk] * ((1d - chatShare) * seconds + chatShare * chat - interrupted - outside + outside / rest);
            }

            return idle;
        }

        // 부탁 기한이 지날 때마다 기분이 나빠진다. 저장한 부탁은 남은 시간부터, 새 부탁은 월급날부터 센다.
        // 편지와 기분 자체는 건드리지 않고 정산에 쓸 평균 확률만 구한다.
        private static double IdleChance(Mall mall, Clerk clerk, ClerkConfigTable config, double t)
        {
            double chance = Math.Min(1d, (100 - clerk.Skill) / 100d * clerk.Boost(TraitTable.k_Idle) * clerk.Mood);
            if (chance == 0d || clerk.Thing.Table.Upgrade == null || clerk.Thing.UpgradeLevel > 0)
            {
                return chance;
            }

            Payroll payroll = mall.Payroll;
            double deadline = mall.Requests.Of(clerk)?.Left ?? payroll.UntilPayday + (config.RequestAfterPaydays - 1) * payroll.Period + config.RequestSeconds;
            double interval = Math.Ceiling(config.RequestSeconds / payroll.Period) * payroll.Period;
            double total = 0d;
            double start = 0d;
            // 짧은 부재는 실제 근무처럼 계산한다. 오래 비울수록 새로 쌓이는 불이익의 상한을 낮춘다.
            double relief = Math.Clamp((t - config.OfflineIdleGraceSeconds) / config.OfflineIdleRampSeconds, 0d, 1d);
            double limit = Math.Max(chance, 1d - (1d - config.OfflineIdleChanceMax) * relief);
            while (deadline < t && chance < limit)
            {
                total += (deadline - start) * chance;
                start = deadline;
                deadline += interval;
                chance = Math.Min(limit, chance * config.RequestSulk);
            }

            return (total + (t - start) * chance) / t;
        }
    }
}
