using System;
using System.Numerics;

namespace ZooTycoon.Core
{
    public sealed class WheatfieldSave
    {
        // 물길과 밭 상태는 같은 두둑 번호의 비트로 저장한다.
        public int Gates, Seeds, Soaked, Cut;
        public int White, Red, Hopper, Finish;
        internal WheatfieldSave Copy() => (WheatfieldSave)MemberwiseClone();
    }

    public sealed partial class BakeryChapter
    {
        private WheatfieldSave Field => m_log.Field;
        public bool RestoredField => Field != null && Done("irrigate");
        public bool SpecialBags => RestoredField && Done("specialty");
        public bool AtFieldJob => FieldStationCount != 0;
        private int FieldStationCount => WorkId switch
        {
            "irrigate" => 7,
            "grind" => 6,
            "specialty" => 2,
            _ => 0
        };

        private void RestoreField()
        {
            if (!Enabled) return;
            // 이미 취수로를 떠난 구버전 저장은 과거에 키우지 않은 밀을 소급해 주지 않는다.
            if (Field == null && (m_log.Hinge || m_log.Repaired || m_log.Window || m_log.Opened || Shipped > 0 ||
                Packed > 0 || Reserving || Done("team")))
            {
                m_log.Finished.Add("irrigate");
                m_log.Finished.Add("grind");
                m_log.Finished.Add("specialty");
                return;
            }
            m_log.Field ??= new WheatfieldSave();
            Field.Gates &= 7;
            Field.Seeds &= 15;
            Field.Soaked &= Field.Seeds;
            Field.Cut &= Field.Soaked;
            Field.White = Math.Clamp(Field.White, 0, 2);
            Field.Red = Math.Clamp(Field.Red, 0, 2);
            if (Field.Hopper < 0 || Field.Hopper > 4 || Field.Hopper != 0 && Sacks(Field.Hopper % 2 == 0) == 2)
                Field.Hopper = 0;
            Field.Finish = Done("specialty") ? 9 : Math.Clamp(Field.Finish, 0, 8);
            if (Done("grind"))
            {
                // 두 품종은 두 자루씩이다. 이미 마무리한 봉투를 빼고 재개한다.
                Field.White = Field.Red = 2;
                for (int bag = 0; bag < Field.Finish / 3; bag++)
                {
                    if (RollBag(bag)) Field.Red--;
                    else Field.White--;
                }
            }
            else if (Field.White + Field.Red == Order.GrainBeds.Length) m_log.Finished.Add("grind");
        }

        public static Vector2 FurrowPoint(int i)
        {
            if (i == 4) return new Vector2(7.38f, -11.8f);
            if (i >= 5) return new Vector2(9.5f, i == 5 ? -9.54f : -14.06f);
            return new Vector2(i % 2 == 0 ? 7.62f : 11.38f, i < 2 ? -9.54f : -14.06f);
        }

        private Vector2 FieldStationPoint(int i)
        {
            if (WorkId == "irrigate") return FurrowPoint(i);
            if (WorkId == "grind")
                return new Vector2((i % 2 == 0 ? -1 : 1) * (i / 2 == 1 ? 0.81f : 1.86f), -27.98f - 1.4f * (i / 2));
            // 가구 배치가 달라져도 두 작업대와 위쪽 봉투 줄의 입력 영역을 분리한다.
            Vector2 at = Bench - Vector2.UnitX * (i == 0 ? 1.35f : 0f);
            BurrowNav nav = Shop.ClerkNav;
            if (!nav.IsWalkable(at) && nav.TryNearestFree(at, p => p.Y > Bench.Y + 0.27f ||
                (i == 0 ? p.X > Bench.X - 1.2f : p.X < Bench.X - 0.15f), m_mall.Village.Config.StoryRange, out Vector2 free))
                return free;
            return at;
        }

        public bool GateTurned(int gate) => ((Field?.Gates ?? 0) & (1 << (gate - 4))) != 0;
        private int RowStart => GateTurned(4) ? 2 : 0;
        public int WetBed => RowStart + (GateTurned(5 + RowStart / 2) ? 1 : 0);
        public bool RedBed(int i) => Order.GrainBeds[i] == 'R';
        public int BedPhase(int i)
        {
            if (Field == null || (Field.Seeds & (1 << i)) == 0) return 0;
            if ((Field.Cut & (1 << i)) != 0) return 4;
            if ((Field.Soaked & (1 << i)) == 0) return 1;
            return i == WetBed ? 2 : 3;
        }

        private int NextBedStep()
        {
            for (int i = 0; i < 4; i++)
                if (BedPhase(i) == 3) return i;
            int wet = WetBed;
            if (BedPhase(wet) < 2) return wet;
            if (BedPhase(wet ^ 1) < 2) return 5 + wet / 2;
            return 4;
        }

        public int Sacks(bool red) => red ? Field?.Red ?? 0 : Field?.White ?? 0;
        public int Hopper => Field?.Hopper ?? 0;
        public int FinishStep => Field?.Finish ?? 0;
        private bool RollBag(int bag) => LunchBread(bag * BagSize) == "b02";
        public string SpecialBread(int bag) => RollBag(bag) ? "Sprites/Wheatfield/twist" : "Sprites/Wheatfield/cloud_loaf";
        public string SpareGrain => Sacks(false) > 0 ? "Sprites/Wheatfield/flour_soft" : "Sprites/Wheatfield/flour_rough";

        public int FieldNext
        {
            get
            {
                if (WorkId == "irrigate") return NextBedStep();
                if (WorkId == "grind") return Hopper == 0 ? Sacks(false) <= Sacks(true) ? 0 : 1 : Hopper + 1;
                if (WorkId != "specialty") return -1;
                string recipe = RollBag(FinishStep / 3) ? Order.RollFinish : Order.LoafFinish;
                return recipe[FinishStep % 3] == 'L' ? 0 : 1;
            }
        }

        private bool Irrigate(int i)
        {
            if (i >= 4)
            {
                Field.Gates ^= 1 << (i - 4);
                return true;
            }
            int bit = 1 << i;
            switch (BedPhase(i))
            {
                case 0: Field.Seeds |= bit; return true;
                case 1 when i == WetBed: Field.Soaked |= bit; return true;
                case 3: Field.Cut |= bit; return true;
                default: return false;
            }
        }

        private bool Grind(int i)
        {
            if (Hopper == 0)
            {
                if (i > 1 || Sacks(i == 1) >= 2) return false;
                Field.Hopper = i + 1;
            }
            else if (i != FieldNext) return false;
            else if (i < 4) Field.Hopper += 2;
            else
            {
                if (i == 4) Field.White++;
                else Field.Red++;
                Field.Hopper = 0;
            }
            return true;
        }

        private bool UseFieldStation(MillWorkData job, int i, out bool complete)
        {
            bool changed;
            if (job.Id == "irrigate")
            {
                changed = Irrigate(i);
                complete = Field.Cut == 15;
            }
            else if (job.Id == "grind")
            {
                changed = Grind(i);
                complete = Field.White + Field.Red == Order.GrainBeds.Length;
            }
            else
            {
                changed = i == FieldNext;
                if (changed)
                {
                    // 진열대에서 뺀 두 빵을 한 봉투씩 덧굽는다. 봉투를 잠깐 풀어도 완성한 몫은 남긴다.
                    if (FinishStep % 3 == 2)
                    {
                        if (RollBag(FinishStep / 3)) Field.Red--;
                        else Field.White--;
                    }
                    Field.Finish++;
                }
                complete = Field.Finish == 9;
            }
            if (!changed) Respond(job, FieldHint, job.Actor);
            else if (job.Id == "specialty" && !complete && FinishStep % 3 == 0)
                Respond(job, FinishStep == 3 ? "mill_flower_done" : "mill_twist_done", job.Actor);
            return changed;
        }

        private static readonly string[] s_Grinding = { "white", "red", "fine", "crack", "soft", "rough" };
        private static readonly string[] s_Finishing = { "soft", "rough", "twist", "flower", "steam", "crisp" };
        private static readonly string[] s_FinishIcons =
        {
            "Sprites/Wheatfield/flour_soft", "Sprites/Wheatfield/flour_rough",
            "Sprites/Wheatfield/twist", "Sprites/Wheatfield/cloud_loaf",
            "Sprites/Handwork/drop", "Sprites/Mill/fire"
        };

        private string FieldVerb(int i)
        {
            if (WorkId == "grind") return s_Grinding[i];
            if (WorkId == "specialty") return s_Finishing[FinishStep % 3 * 2 + i];
            if (i == 4) return GateTurned(i) ? "north" : "south";
            if (i >= 5) return GateTurned(i) ? "west" : "east";
            return BedPhase(i) switch
            {
                0 => "plant",
                1 => i == WetBed ? "water" : "dry",
                2 => "drain",
                3 => "cut",
                _ => "stubble"
            };
        }

        private string FieldIcon(int i)
        {
            if (WorkId == "specialty") return s_FinishIcons[FinishStep % 3 * 2 + i];
            if (WorkId == "grind") return i switch
            {
                0 => "Sprites/Wheatfield/grain_white",
                1 => "Sprites/Wheatfield/grain_red",
                2 => "Sprites/Mill/mesh",
                3 => "Sprites/Wheatfield/millstone",
                _ => s_FinishIcons[i - 4]
            };
            if (i >= 4) return GateTurned(i) ? "Sprites/Wheatfield/gate_open" : "Sprites/Wheatfield/gate_closed";
            return BedPhase(i) switch
            {
                0 => "Sprites/Actions/plant",
                3 => "Sprites/Quests/harvest",
                4 => "Sprites/Items/wheat",
                _ => "Sprites/Handwork/drop"
            };
        }

        public bool TryFieldStep() => AtFieldJob && m_mall.Scene.Action == StoryAction.Errand &&
            DoWork(false, FieldNext);
        public string FieldLabel(int i) => "mill_field_" + FieldVerb(i);
        private string FieldHint => "mill_hint_" + FieldVerb(FieldNext);
    }
}
