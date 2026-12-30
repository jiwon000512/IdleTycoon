using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace ZooTycoon.Core
{
    // 광장의 같은 문으로 돌아온다. 큰 설비 뒤쪽만 막고 가운데 길은 수위와 무관하게 비운다.
    public sealed class MillArea : WombatArea
    {
        public const string k_Id = "mill";
        public override string Id => k_Id;
        public static Vector2 Entry => new Vector2(2.15f, -2.2f);
        public Vector2 Gate => new Vector2(0f, -2.2f);
        public Vector2 Shortcut => new Vector2(-2.25f, -40.55f);
        // 취수로 앞에서만 동쪽으로 꺾는다. 다른 층에서는 양쪽 기둥을 피해 가운데 길부터 찾는다.
        public Vector2 FieldDirection(Vector2 from, bool entering)
        {
            float dy = BakeryChapter.FurrowPoint(4).Y - from.Y;
            if (Math.Abs(dy) <= 0.68f) return entering ? Vector2.UnitX : -Vector2.UnitX;
            if (Nav.IsLineWalkable(from, new Vector2(from.X, from.Y + dy)))
                return Vector2.UnitY * Math.Sign(dy);
            return entering ? -Vector2.UnitX * Math.Sign(from.X) : Vector2.UnitX;
        }

        public static Vector2 Pier => new Vector2(0f, -44.3f);
        public static Vector2 Quay => new Vector2(0f, -61.8f);
        public bool Sailing => WombatPresent && Wombat.Mover.Position.Y < Pier.Y && Wombat.Mover.Position.Y > Quay.Y;
        public static IReadOnlyList<Vector2> Rocks { get; } = Array.AsReadOnly(new[]
        {
            new Vector2(0.08f, -47.62f), new Vector2(1.24f, -48.08f),
            new Vector2(-1.31f, -52.18f), new Vector2(-0.17f, -52.5f),
            new Vector2(1.18f, -57.45f), new Vector2(0.13f, -57.8f)
        });
        public bool ShortcutOpen => m_bakery.Chapter?.Done("mesh") == true;
        public bool NearShortcut => ShortcutOpen && Wombat.Mover.Position.Y < (Gate.Y + Shortcut.Y) * 0.5f;
        internal bool UsedShortcut => Wombat.Mover.Position.Y < Shortcut.Y;
        internal PassageInteractable ShortExit { get; }
        private readonly BakeryArea m_bakery;
        private readonly Lazy<(BurrowShape.Result ground, BurrowNav nav)> m_map;
        public BurrowShape.Result Ground => m_map.Value.ground;
        public BurrowNav Nav => m_map.Value.nav;
        protected override BurrowNav WombatNav => Nav;
        protected override Vector2 Entrance => Gate;
        protected override void TickArea(double dt)
        {
            if (!WombatPresent || Wombat.Mover.Position.Y > Pier.Y) return;
            BakeryChapter chapter = m_bakery.Chapter;
            // 어느 쪽에서도 막힌 물가를 걸어서 건널 수 없다. 배를 댄 뒤에는 언제든 다시 탈 수 있다.
            if (!chapter.Done("launch")) Wombat.Mover.Place(Pier);
            else if (!chapter.Done("dock") && Wombat.Mover.Position.Y < Quay.Y) Wombat.Mover.Place(Quay);
        }
        protected override BurrowShape.Result Shape => Ground;
        public override IReadOnlyList<IPlacedKind> ShopKinds => Array.Empty<IPlacedKind>();
        protected override IEnumerable<IPlaced> PlacedThings => Array.Empty<IPlaced>();
        internal override bool IsPassage(Vector2 p) => p == Gate || p == Shortcut;

        protected override bool CanPoopAt(Vector2 at) => false;
        protected override void OnPoopsChanged() { }
        protected override IPlacedKind KindOf(string kindId) => null;
        protected override IPlaced Create(IPlacedKind kind, Vector2 at) => throw new NotSupportedException();
        protected override void Destroy(IPlaced thing) => throw new NotSupportedException();
        protected override void OnPlacementChanged() { }

        internal MillArea(BakeryArea bakery) : base(bakery.Tables, bakery.Random, bakery.Wombat, bakery.Bus)
        {
            m_bakery = bakery;
            m_map = new Lazy<(BurrowShape.Result, BurrowNav)>(Layout);
            Placed.Add(new PassageInteractable(Tables.Get<InteractableTable>(PassageInteractable.k_Exit), this, Gate, PlazaArea.k_Id));
            ShortExit = new PassageInteractable(Tables.Get<InteractableTable>(PassageInteractable.k_Exit), this, Shortcut, PlazaArea.k_Id, true)
            {
                Gate = () => ShortcutOpen
            };
            Placed.Add(ShortExit);
        }

        private (BurrowShape.Result, BurrowNav) Layout()
        {
            var cells = BurrowGrid.Columns(2, 31).ToList();
            // 취수로 한가운데로 난 둑길을 따라 동쪽의 버려진 밭으로 간다.
            cells.Add(new Cell(1, 4));
            cells.Add(new Cell(1, 5));
            for (int row = 3; row <= 6; row++)
                for (int col = 2; col <= 3; col++) cells.Add(new Cell(col, row));
            var ground = new CellMetrics(Tables).Build(cells);
            var walls = new List<NavRect>();
            foreach (float y in new[] { -5f, -11f, -17f, -23f, -29f, -35f, -40f })
            {
                walls.Add(new NavRect(-2.59f, y + 1.48f, -1.23f, y + 2.1f));
                walls.Add(new NavRect(1.23f, y + 1.48f, 2.59f, y + 2.1f));
            }
            // 양 끝 나무 나루만 뭍에 닿는다. 배 폭을 빼고 돌 양쪽을 돌아 지나갈 수 있다.
            walls.Add(new NavRect(-3.4f, -61.6f, -2.69f, -44.5f));
            walls.Add(new NavRect(2.69f, -61.6f, 3.4f, -44.5f));
            foreach (float bank in new[] { -44.95f, -61.12f })
            {
                walls.Add(new NavRect(-3.4f, bank - 0.38f, -1.16f, bank + 0.38f));
                walls.Add(new NavRect(1.16f, bank - 0.38f, 3.4f, bank + 0.38f));
            }
            foreach (Vector2 rock in Rocks)
                walls.Add(new NavRect(rock.X - 0.47f, rock.Y - 0.45f, rock.X + 0.47f, rock.Y + 0.45f));
            walls.Add(new NavRect(-2.7f, -64.46f, -1.05f, -63.82f));
            walls.Add(new NavRect(1.05f, -64.46f, 2.7f, -63.82f));
            walls.Add(new NavRect(-0.81f, -70.22f, 0.81f, -69.57f));
            return (ground, new BurrowNav(ground, walls));
        }
    }
}
