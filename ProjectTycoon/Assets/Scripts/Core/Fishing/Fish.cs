namespace ZooTycoon.Core
{
    // 설계 52: 줄에 걸린 물고기 하나(어종 · 무게 kg). 낚으면 어종의 재료 하나가 창고로
    public sealed class Fish
    {
        public FishTable Kind { get; }
        public double Weight { get; }
        // 명물은 크기가 한 단계뿐이라 항상 큰 입질이다.
        public bool IsLarge => Weight >= Kind.Sizes[Kind.Sizes.Length - 1].Min;

        public Fish(FishTable kind, double weight)
        {
            Kind = kind;
            Weight = weight;
        }
    }

    // 설계 70: 어종별 손낚시 기록. Sizes는 옛 저장의 크기 비트로 지금은 쓰지 않는다.
    public sealed class FishRecord
    {
        public int Caught;
        public int Sizes;
        public double Best;
    }
}
