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

        public void EndMeal()
        {
            Knocks = 0;
            Scene = MealScene.Off;
        }

        internal void RestoreMeal(MealMemory memory)
        {
            EndMeal();
            Meal = IsOpen && Restored && (memory == MealMemory.Answered || memory == MealMemory.Shared)
                ? memory : MealMemory.None;
        }
    }
}
