using System.Linq;

namespace ZooTycoon.Core
{
    public enum MealScene { Off, Guest, Sign, Chair, Knock, Answer, Orchard }
    public enum MealMemory { None, Answered, Shared }

    public sealed partial class RestaurantArea
    {
        public MealMemory Meal { get; private set; }
        public MealScene Scene { get; private set; }
        public int Knocks { get; private set; }
        public bool Closing => Scene != MealScene.Off;
        public bool CanBeginMeal => WombatPresent && IsOpen && Restored && Wallet.Village?.Enabled == true
            && !Evaluation.Running && !Closing && Meal != MealMemory.Shared;

        // 별도 장면의 마지막 손님은 실제 주문이나 의자를 차지하지 않는다.
        public bool TryBeginMeal()
        {
            if (!CanBeginMeal) return false;
            Scene = Meal == MealMemory.Answered ? MealScene.Answer : MealScene.Guest;
            return true;
        }

        public bool TryAdvanceMeal(MealScene expected)
        {
            if (!Closing || Scene != expected) return false;
            switch (Scene)
            {
                case MealScene.Guest: Scene = MealScene.Sign; break;
                case MealScene.Sign: Scene = MealScene.Chair; break;
                case MealScene.Chair: Scene = MealScene.Knock; break;
                case MealScene.Knock:
                    if (++Knocks >= Wallet.Village.Config.Knocks)
                    {
                        Meal = MealMemory.Answered;
                        Scene = MealScene.Answer;
                    }
                    break;
                case MealScene.Answer:
                    Meal = MealMemory.Shared;
                    Scene = MealScene.Orchard;
                    break;
                case MealScene.Orchard:
                    EndMeal();
                    break;
            }
            return true;
        }

        internal void WalkAtClosing(double dt)
        {
            Wombat.Walk(Layout.WombatNav, dt);
            if (Wombat.Input != System.Numerics.Vector2.Zero && m_exit.DistanceTo(Wombat.Mover.Position) <= m_exit.Table.Range)
                m_exit.Pass();
        }

        public void EndMeal()
        {
            Knocks = 0;
            Scene = MealScene.Off;
        }

        internal ClosingGuestSave Remember(RestaurantVisitor visitor)
        {
            if ((!Closing && !visitor.ReturnedFromClosing) || visitor.Paid || visitor.Angry) return null;
            return new ClosingGuestSave
            {
                Look = visitor.Look.Id, Resident = visitor.Resident?.Id, Dish = visitor.Dish?.Id,
                Tank = m_tanks.IndexOf(visitor.Tank), Table = m_tables.IndexOf(visitor.Table), Seat = visitor.Seat,
                Taken = visitor.FishTaken, Cut = visitor.Cut, Served = visitor.Served,
                Remaining = visitor.TimeLeft, Patience = visitor.Patience, Tip = visitor.TipBoost
            };
        }

        internal void RestoreGuest(ClosingGuestSave saved, VisitorTable look, DishTable dish)
        {
            if (saved == null) return;
            var tank = (uint)saved.Tank < m_tanks.Count ? m_tanks[saved.Tank] : null;
            var table = (uint)saved.Table < m_tables.Count ? m_tables[saved.Table] : null;
            bool valid = CanAdmit && look != null && (saved.Dish == null ||
                dish != null && tank != null && table != null && m_boards.Count > 0
                && Layout.Seats(table).Any(s => s.Index == saved.Seat) && !SeatTaken(table, saved.Seat)
                && (saved.Taken || !saved.Served && !saved.Cut && tank.TryRestoreReservation(dish)));
            if (!valid)
            {
                if (saved.Taken && dish != null) Wallet.AddItem(dish.Fish, 1);
                return;
            }
            Resident resident = saved.Resident == null ? null : Wallet.Village.Find(saved.Resident);
            if (resident != null) resident.IsShopping = true;
            var visitor = new RestaurantVisitor(++m_nextVisitorId, look, this, null, resident);
            visitor.Resume(saved, dish, tank, table);
            m_visitors.Add(visitor);
            Bus.Publish(new Events.RestaurantVisitorArrived(visitor));
        }

        internal void RestoreMeal(MealMemory memory)
        {
            EndMeal();
            Meal = IsOpen && Restored && (memory == MealMemory.Answered || memory == MealMemory.Shared)
                ? memory : MealMemory.None;
        }
    }
}
