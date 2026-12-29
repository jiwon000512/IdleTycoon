using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    // 설계 11 2장 · 설계 18 · 설계 64: 광장 배치의 단일 출처. 빵집과 같은 칸 격자에서 판 칸의 합으로 굴 그림·걷는 땅을 만들고(가지 굴: 굴길 + 주머니),
    // 문은 주머니 칸의 뒷벽(설계 44 문 그림 그대로), 지상 계단은 입구 줄 가운데. 장식은 곳이 들고 있고 Rebuild로 걷는 땅·들를 곳을 다시 만든다.
    // 좌표는 광장 원점(첫 줄 윗변 가운데) 기준 유닛, y 위
    public sealed class PlazaLayout
    {
        // 문 앞 바닥(내려앉는 곳)은 띠 밑변에서 이만큼 아래, 구멍 안(나타나는 곳)은 띠 밑변 바로 위
        public const float k_DoorFloorDrop = 0.775f;
        private const float k_DoorInsideRise = 1f / BurrowShape.k_PixelsPerUnit;
        // 석상 · 행상 자리는 주머니 칸 밑변에서 이만큼 안쪽(밑변 선은 걷는 땅 밖)
        private const float k_PocketInset = 0.4f;
        // 설계 65: 샘은 계단 밑 내려앉는 곳에서 이만큼 아래
        private const float k_SpringDrop = 0.5f;

        private readonly List<PlazaSpot> m_spots = new List<PlazaSpot>();
        private readonly PlazaConfigTable m_config;
        private readonly List<Vector2> m_inlets = new List<Vector2>();

        public CellMetrics Cells { get; }
        public BurrowShape.Result Shape { get; private set; }
        // 손님 땅(설계 37: 똥 둘레가 걸린다)과 웜뱃 땅(둘레 없이 밟고 지나간다). 막힌 곳은 같다
        public BurrowNav Nav { get; private set; }
        public BurrowNav WombatNav { get; private set; }
        public IReadOnlyList<PlazaSpot> Spots => m_spots;
        // 설계 44 · 64: 주머니 뒷벽 문들(빵집 · 농장 · …). 그 곳 점원도 외출할 때 그 문으로 드나든다(설계 38). 주머니를 파기 전엔 닿지 못한다
        public IReadOnlyList<PlazaDoor> Doors { get; }
        public Vector2 StairsInside { get; }
        public Vector2 StairsFloor { get; }
        // 설계 29 · 34 · 64: 석상 자리 · 행상 좌판 자리(그 주머니 칸 밑변 가운데에서 k_PocketInset 위)
        public Vector2 StatueBase { get; }
        public Vector2 MerchantStall { get; }
        // 설계 65 냇물 마을: 굴길 칸이 다 파인 줄 수(입구 줄부터 이어서) · 굴길 가운데 냇물(샘 ~ 그 줄들의 끝). 얕아서 걷는 땅 그대로다
        public int ShaftRows { get; private set; }
        public NavRect Stream { get; private set; }
        public Vector2? Crossing { get; internal set; }
        public bool StreamVillage => m_config.StreamVillage;
        public bool LakeOpen => StreamVillage && ShaftRows == m_config.Rows;
        public NavRect Shore { get; private set; }
        public NavRect Lake { get; private set; }
        public float WaterBottom => LakeOpen ? Lake.YMin : Stream.YMin;
        public Vector2 Home { get; private set; }
        public Vector2 Jetty { get; private set; }

        // 올라가는 손님은 배가 내려오는 샘 한가운데를 피한다.
        internal Vector2 BankExit(int side)
        {
            return new Vector2(side * (Stream.XMax + 0.55f), StairsFloor.Y - 0.15f);
        }

        // 배는 물이 열린 마지막 줄까지만 내려온다.
        public float LandingY(Vector2 destination)
        {
            float end = Stream.YMin + 0.75f;
            return System.Math.Clamp(destination.Y, end, System.Math.Max(end, Stream.YMax - 0.8f));
        }

        public bool InWater(Vector2 p)
        {
            if (Crossing.HasValue && System.Math.Abs(p.Y - Crossing.Value.Y) <= 0.57f && System.Math.Abs(p.X) < Stream.XMax + 0.53f)
                return false;
            if (Stream.Contains(p, 0f))
            {
                return true;
            }

            // 굴을 판 쪽에만 얕은 물굽이가 잔교 밑으로 들어간다. 물을 걸어 건너는 규칙은 같다.
            if (StreamVillage && p.Y > Stream.YMin && p.Y < Stream.YMax && InShallows(p))
            {
                return true;
            }

            if (!LakeOpen || !Lake.Contains(p, 0f))
            {
                return false;
            }

            float x = p.X / Lake.XMax;
            float y = (2f * p.Y - Lake.YMin - Lake.YMax) / (Lake.YMax - Lake.YMin);
            return x * x + y * y < 1f;
        }

        // 굴 그림이 차지하는 네모(유닛). 카메라 범위
        public NavRect Bounds
        {
            get
            {
                float xMin = Shape.OriginX / BurrowShape.k_PixelsPerUnit;
                float yMax = -Shape.OriginY / BurrowShape.k_PixelsPerUnit;
                return new NavRect(xMin, yMax - Shape.Height / BurrowShape.k_PixelsPerUnit, xMin + Shape.Width / BurrowShape.k_PixelsPerUnit, yMax);
            }
        }

        public PlazaLayout(TableSet tables, PlazaConfigTable config, IReadOnlyCollection<Cell> cells)
        {
            Cells = new CellMetrics(tables);
            m_config = config;
            float entranceWall = -BurrowShape.k_EntranceFloorTop / BurrowShape.k_PixelsPerUnit;
            List<PlazaDoor> doors = new List<PlazaDoor>();

            foreach (PlazaPocketData pocket in config.Pockets)
            {
                Vector2 at = Cells.CellBase(pocket.Cell) + new Vector2(0f, k_PocketInset);

                switch (pocket.Use)
                {
                    case PlazaPocketData.k_Door:
                        float wallBottom = -Cells.RowTop(pocket.Row);
                        float x = Cells.CellCenter(pocket.Cell).X;
                        doors.Add(new PlazaDoor(pocket.To, pocket.Cell, new Vector2(x, wallBottom + k_DoorInsideRise), new Vector2(x, wallBottom - k_DoorFloorDrop), wallBottom));
                        break;
                    case PlazaPocketData.k_Statue:
                        StatueBase = at;
                        break;
                    case PlazaPocketData.k_Merchant:
                        MerchantStall = at;
                        break;
                }
            }

            Doors = doors;
            StairsInside = new Vector2(0f, entranceWall + k_DoorInsideRise);
            StairsFloor = new Vector2(0f, entranceWall - k_DoorFloorDrop);
            Rebuild(cells, new List<DecorationData>());
        }

        // 배가 지나는 폭은 그대로 두고 양쪽 물가의 윤곽만 굽힌다. 나루 입구에서 둑까지 완만하게 좁아진다.
        private bool InShallows(Vector2 p)
        {
            float bank = System.Math.Abs(p.X) - Stream.XMax;
            if (bank < 0.25f)
            {
                float t = p.Y + (p.X < 0f ? 0f : 3.5f);
                float edge = 0.11f + 0.07f * System.MathF.Sin(3.5f * t) + 0.04f * System.MathF.Sin(8.3f * t);
                if (bank < edge)
                {
                    return true;
                }
            }

            foreach (Vector2 inlet in m_inlets)
            {
                if (p.X * inlet.X <= 0f)
                {
                    continue;
                }

                float u = bank / System.Math.Abs(inlet.X);
                float shoulder = System.Math.Max(0f, 1f - 1.7f * u);
                float x = System.Math.Max(0f, (u - 0.35f) / 0.65f);
                float y = (p.Y - inlet.Y) / (0.97f + 0.55f * shoulder * shoulder * shoulder);
                if (x * x + y * y < 1f)
                {
                    return true;
                }
            }
            return false;
        }

        // 그 곳으로 가는 문(PlazaGate). 없으면 null
        public PlazaDoor DoorTo(string areaId)
        {
            foreach (PlazaDoor door in Doors)
            {
                if (door.To == areaId)
                {
                    return door;
                }
            }

            return null;
        }

        // 판 칸으로 굴을 만들고, 장식 · 석상 바닥을 막고, 들를 곳은 격자에 붙이되 걷는 땅이 아니면 뺀다(장식이 벽에 붙어 있을 때)
        public void Rebuild(IReadOnlyCollection<Cell> cells, IEnumerable<IPlaced> decor)
        {
            int first = -m_config.ShaftCols / 2;
            int rows = 0;

            while (rows < m_config.Rows && Enumerable.Range(first, m_config.ShaftCols).All(col => cells.Contains(new Cell(col, rows))))
            {
                rows++;
            }

            ShaftRows = rows;
            float half = (float)m_config.StreamWidth / 2f;
            Stream = new NavRect(-half, -Cells.RowTop(rows), half, StairsFloor.Y - k_SpringDrop);
            m_inlets.Clear();
            if (StreamVillage)
            {
                foreach (PlazaDoor door in Doors)
                {
                    // 옛 저장은 굴길 한쪽만 판 채로 둑 너머에 문이 열려 있을 수 있다.
                    if (door.Floor.Y > Stream.YMin && cells.Contains(door.Cell)
                        && (door.To == FishingArea.k_Id || door.To == RestaurantArea.k_Id))
                    {
                        float length = door.To == FishingArea.k_Id ? 2f : 1.63f;
                        m_inlets.Add(new Vector2(System.Math.Sign(door.Floor.X) * length, LandingY(door.Floor)));
                    }
                }
            }

            List<NavRect> blocked = new List<NavRect>();

            // 마지막 둑 아래는 기존 칸 수·파기 값·저장에 영향을 주지 않는 별도 마당이다.
            if (LakeOpen)
            {
                float bank = Cells.CellWidth * (m_config.ShaftCols / 2);
                float bottom = Stream.YMin - Cells.CellHeight * m_config.ShoreRows;
                Shore = new NavRect(-bank, bottom, bank, Stream.YMin);
                Lake = new NavRect(-bank * 0.68f, bottom + 1.95f, bank * 0.68f, Stream.YMin + 0.12f);
                Home = new Vector2(bank * 0.43f, bottom + 1.0f);
                Jetty = new Vector2(-bank * 0.48f, bottom + 1.98f);
                blocked.Add(new NavRect(Home.X - 0.94f, Home.Y + 0.04f, Home.X + 0.94f, Home.Y + 0.78f));
            }

            Shape = Cells.Build(cells, LakeOpen ? Shore : (NavRect?)null);

            foreach (IPlaced placed in decor)
            {
                blocked.Add(Placement.Rect(placed));
            }

            Nav = new BurrowNav(Shape, blocked);
            WombatNav = new BurrowNav(Shape, blocked);
            m_spots.Clear();

            foreach (IPlaced placed in decor)
            {
                foreach (SpotOffset spot in placed.Kind.Spots)
                {
                    // 설계 31: 행상이 서는 자리(worker)는 손님이 들르지 않는다
                    if (spot.Role != SpotRole.Customer)
                    {
                        continue;
                    }

                    Vector2 p = Nav.Snap(Placement.SpotAt(placed.Position, spot));

                    if (Nav.IsWalkable(p))
                    {
                        m_spots.Add(new PlazaSpot(p, spot.Face));
                    }
                }
            }
        }
    }

    // 설계 44: 뒷벽 문 하나. 구멍 안(나타나는 곳) · 아래 바닥(내려앉는 곳) · 띠 밑변(문 그림이 서는 높이)
    public sealed class PlazaDoor
    {
        public string To { get; }
        // 설계 64: 문이 선 주머니 칸(파야 문이 보이고 닿는다)
        public Cell Cell { get; }
        public Vector2 Inside { get; }
        public Vector2 Floor { get; }
        public float WallBottom { get; }

        public PlazaDoor(string to, Cell cell, Vector2 inside, Vector2 floor, float wallBottom)
        {
            To = to;
            Cell = cell;
            Inside = inside;
            Floor = floor;
            WallBottom = wallBottom;
        }
    }

    // 손님이 들르는 자리와 거기서 보는 방향
    public readonly struct PlazaSpot
    {
        public Vector2 Position { get; }
        public Facing Facing { get; }

        public PlazaSpot(Vector2 position, Facing facing)
        {
            Position = position;
            Facing = facing;
        }
    }
}
