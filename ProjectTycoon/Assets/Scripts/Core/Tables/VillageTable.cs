using System.Collections.Generic;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    // 집터는 순서대로 열고, 누구부터 들일지는 따로 고른다.
    public sealed class VillageTable : Table<string>
    {
        public const string k_Main = "main";
        public List<NeighborData> Neighbors { get; set; }
        public MillOrderData MillOrder { get; set; }
        public double FirstFruitPrice { get; set; }
        public float StoryRange { get; set; }
        public float StepBack { get; set; }
        public int GrainCount { get; set; }
        public int Knocks { get; set; }
        public double LineSeconds { get; set; }
        public double ReplyDelay { get; set; }
        public double KnockGap { get; set; }
        public List<FurnitureData> Furniture { get; set; }
        public List<LotData> Lots { get; set; }
        public List<double> Improvements { get; set; }
        public int SkillStep { get; set; }
        public double TunnelCost { get; set; }
        public double VisitSeconds { get; set; }
        public int BagSize { get; set; }
        public double RestBonus { get; set; }
        public double ExtraVisitChance { get; set; }
        public int DecorLimit { get; set; }
        public int DecorPoints { get; set; }
        public int RouteStep { get; set; }
        public List<double> RouteThresholds { get; set; }
        public int PointsPerTip { get; set; }
        public double TipStep { get; set; }
        public int DeliveryLimit { get; set; }
        public int Reserve { get; set; }
        public double DeliverySeconds { get; set; }
        public double WholesaleRate { get; set; }
        public double QualityStep { get; set; }
        public int BatchStep { get; set; }
        public int HarvestStep { get; set; }
    }

    public sealed class MillOrderData
    {
        public int First { get; set; }
        public int Sales { get; set; }
        public int Plots { get; set; }
        public int Ovens { get; set; }
        public int Shelves { get; set; }
        public int LoafLoad { get; set; }
        public int LunchSize { get; set; }
        public string GrainBeds { get; set; }
        public string LoafFinish { get; set; }
        public string RollFinish { get; set; }
        public int RollLoad { get; set; }
        public int Visits { get; set; }
        public double Bonus { get; set; }
        public List<string> Guests { get; set; }
        public List<string> Traders { get; set; }
        public List<MillWorkData> Work { get; set; }
        public List<StallTicketData> Tickets { get; set; }
    }

    public sealed class MillGateData
    {
        public int Large { get; set; }
        public int Small { get; set; }
        public int Target { get; set; }
    }

    public sealed class StallTicketData
    {
        public int Trader { get; set; }
        public string Bread { get; set; }
        public bool Apple { get; set; }
        public bool Cloth { get; set; }
        public int Count { get; set; }
        public int Pay { get; set; }
    }

    // 같은 구간의 일은 표 순서대로, 이미 마친 개별 동작은 건너뛴다.
    public sealed class MillWorkData
    {
        public string Id { get; set; }
        public string Group { get; set; }
        public string Site { get; set; }
        public string Icon { get; set; }
        public string Other { get; set; }
        public string OtherIcon { get; set; }
        public string Recall { get; set; }
        public int Actor { get; set; }
        public int Reply { get; set; }
        public bool Slide { get; set; }
        public MillGateData Gate { get; set; }
        public string Folds { get; set; }
        public string BranFolds { get; set; }
        public bool Puzzle { get; set; }
    }

    public sealed class FurnitureData
    {
        public string Id { get; set; }
        public string Sprite { get; set; }
        public double Cost { get; set; }
    }

    public sealed class NeighborData
    {
        public string Id { get; set; }
        public string Look { get; set; }
        public string Trait { get; set; }
        public int Skill { get; set; }
        public string Favorite { get; set; }
        public string FavoriteFurniture { get; set; }
        public string WishSprite { get; set; }
        public double WishCost { get; set; }
    }

    public sealed class LotData
    {
        public int Stars { get; set; }
        public bool Restaurant { get; set; }
        public double Cost { get; set; }
    }
}
