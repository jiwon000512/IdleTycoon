using System.Collections.Generic;
using GameKit.Tables;
using UnityEngine;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    // 광장 프리팹의 같은 벽, 바닥, 표식, 웜뱃을 사용한다.
    public sealed partial class PlazaView
    {
        [SerializeField] private Sprite m_homeBoard;
        [SerializeField] private Sprite[] m_gifts;
        [SerializeField] private Sprite m_homePaper;
        [SerializeField] private Sprite m_homeStair;
        [SerializeField] private Sprite m_homeShadow;

        private readonly List<Neighborhood> m_neighborhoods = new List<Neighborhood>();
        private SpriteRenderer m_villageSign;
        private Mall m_mall;
        private int m_shipped;
        private Transform m_cart;
        private SpriteRenderer m_carrier;
        private SpriteRenderer m_wagon;
        private Sprite m_wagonSide;
        private Sprite m_wagonBack;
        private Sprite[] m_walk;
        private Sprite[] m_sideWalk;
        private SpriteRenderer m_load;
        private SpriteRenderer m_extraLoad;
        private SpriteRenderer m_wagonShadow;
        private MarkerView m_deliveryTag;
        private float m_travel;

        public IAreaView CreateNeighborhood(VillageArea area, PlazaView prefab, Vector3 origin)
        {
            Neighborhood neighborhood = new Neighborhood(this, area, prefab, origin);
            m_neighborhoods.Add(neighborhood);
            return neighborhood;
        }

        private MarkerView Sign(Transform root, float x, float y, string text)
        {
            MarkerView sign = Instantiate(m_tagPrefab, root);
            sign.transform.localPosition = new Vector3(x, y, 0f);
            sign.Show(text, true);
            return sign;
        }

        public void BindDeliveries(Mall mall)
        {
            m_mall = mall;
            m_shipped = mall.Delivery.Shipped;
            m_villageSign = Waymark(transform, "village", 0f, m_plaza.Layout.StairsFloor.Y + 1.82f);
            m_villageSign.gameObject.SetActive(mall.Village.Open);
        }

        private void UpdateNeighborhood()
        {
            if (m_mall == null)
            {
                return;
            }

            UpdateRoom();
            foreach (Neighborhood neighborhood in m_neighborhoods)
            {
                neighborhood.Refresh();
            }

            if (m_villageSign.gameObject.activeSelf != m_mall.Village.Open)
            {
                m_villageSign.gameObject.SetActive(m_mall.Village.Open);
            }

            Delivery delivery = m_mall.Delivery;
            if (m_shipped != delivery.Shipped)
            {
                m_shipped = delivery.Shipped;
                if (m_cart == null)
                {
                    BuildCart();
                }

                m_cart.gameObject.SetActive(true);
                m_travel = 0f;
                m_extraLoad.enabled = delivery.LastCount > m_mall.Village.Config.DeliveryLimit / 2;
                m_deliveryTag.Show(m_tables.Format("v_deliver", delivery.LastCount), true);
            }

            if (m_cart == null || !m_cart.gameObject.activeSelf)
            {
                return;
            }

            // 빵집 문에서 왼쪽 둑을 따라 계단까지 간다. 매출 처리와 분리된 한 대의 수레다.
            m_travel += Time.deltaTime;
            Vector2 start = new Vector2(m_plaza.BakeryDoor.Floor.X, m_plaza.BakeryDoor.Floor.Y);
            Vector2 end = new Vector2(-0.6f, m_plaza.Layout.StairsFloor.Y);
            Vector2 bank = new Vector2(-2.26f, start.y);
            Vector2 top = new Vector2(bank.x, end.y);
            float distance = m_travel * 1.65f;
            float across = Vector2.Distance(start, bank);
            float up = Vector2.Distance(bank, top);
            float route = across + up + Vector2.Distance(top, end);
            if (distance >= route)
            {
                m_cart.gameObject.SetActive(false);
                return;
            }

            // 같은 길 위에서 주민이 먼저 모퉁이를 돌고, 수레가 그 뒤를 따른다.
            Vector2 Along(float d)
            {
                return d < across ? Vector2.MoveTowards(start, bank, d)
                    : d < across + up ? Vector2.MoveTowards(bank, top, d - across)
                    : top + (end - top).normalized * (d - across - up);
            }
            Vector2 cart = Along(distance);
            float lead = distance + 1.02f;
            Vector2 pull = Along(lead) - cart;
            bool side = lead < across || lead >= across + up;
            bool turning = distance < across || distance >= across + up;
            m_wagon.sprite = turning ? m_wagonSide : m_wagonBack;
            m_wagon.flipX = turning && pull.x < 0f;
            float seat = turning ? (m_wagon.flipX ? 0.225f : -0.225f) : 0f;
            m_wagonShadow.transform.localPosition = new Vector3(seat, -0.38f, 0f);
            m_load.transform.localPosition = new Vector3(seat - (m_extraLoad.enabled ? 0.09f : 0f), 0.30f, 0f);
            m_extraLoad.transform.localPosition = new Vector3(seat + 0.09f, 0.55f, 0f);
            Sprite[] frames = side ? m_sideWalk : m_walk;
            m_carrier.sprite = frames[(int)(m_travel * 9f) % frames.Length];
            m_carrier.flipX = side && pull.x < 0;
            m_carrier.transform.localPosition = new Vector2(pull.x, pull.y * 0.71f);
            m_deliveryTag.transform.localPosition = new Vector3(-0.12f, 1.67f + 0.65f * pull.y, 0f);
            m_cart.localPosition = cart;
        }

        private void BuildCart()
        {
            m_cart = new GameObject("Delivery").transform;
            m_cart.SetParent(transform, false);
            m_wagonShadow = GroundShadow(m_cart, 0f, -0.38f);
            m_wagonShadow.sortingOrder = -7;
            m_wagonSide = Resources.Load<Sprite>("Sprites/Interiors/cart");
            m_wagonBack = Resources.Load<Sprite>("Sprites/Interiors/cart_back");
            m_wagon = Place(m_cart, m_wagonSide, 0f, -0.4f, -5);
            Sprite basket = Resources.Load<Sprite>("Sprites/Interiors/cart_load");
            m_load = Place(m_cart, basket, 0f, 0f, -3);
            m_extraLoad = Place(m_cart, basket, 0f, 0f, -4, true);
            VisitorTable look = m_mall.Village.Roster[1].Look;
            m_walk = m_frames.Get(look.BackMoveSheet);
            m_sideWalk = m_frames.Get(look.SideMoveSheet);
            m_carrier = Place(m_cart, m_walk[0], 0f, 0f, -6);
            m_deliveryTag = Sign(m_cart, 0f, 1.88f, "");
        }

        private SpriteRenderer GroundShadow(Transform parent, float x, float y)
        {
            SpriteRenderer shadow = Place(parent, m_homeShadow, x, y, -4);
            shadow.color = new Color(0.18f, 0.09f, 0.04f, 0.32f);
            return shadow;
        }

        private sealed class Neighborhood : IAreaView
        {
            private readonly VillageArea m_area;
            private readonly Transform m_root;
            private readonly PlazaView m_art;
            private SpriteRenderer m_floor;
            private BurrowShape.Result m_painted;
            private Transform m_orchard;
            private SpriteRenderer m_glass;
            private SpriteRenderer m_window;
            private SpriteRenderer m_roof;
            private SpriteRenderer m_skylight;
            private SpriteRenderer m_pane;
            private SpriteRenderer m_sapling;
            private SpriteRenderer m_treeKnot;
            private Transform m_stand;
            private SpriteRenderer m_firstSale;
            private Transform m_brookApple;
            private Transform m_pineApple;
            private SpriteRenderer m_creek;
            private SpriteRenderer m_pine;
            private readonly List<Doorstep> m_homes = new List<Doorstep>();
            private Transform m_tunnel;
            private SpriteRenderer m_tunnelSign;
            private SpriteRenderer m_spring;
            private Sprite[] m_water;
            private bool m_connected;

            public Transform Wombat { get; }
            public Vector3 Origin => m_root.position;
            public Rect Bounds
            {
                get
                {
                    BurrowShape.Result shape = m_area.Ground;
                    float unit = BurrowShape.k_PixelsPerUnit;
                    float height = shape.Height / unit;
#if !UNITY_STANDALONE
                    height -= 1.08f;
#endif
                    return new Rect(Origin.x + shape.OriginX / unit, Origin.y - (shape.OriginY + shape.Height) / unit,
                        shape.Width / unit, height);
                }
            }

            public Neighborhood(PlazaView art, VillageArea area, PlazaView prefab, Vector3 origin)
            {
                m_area = area;
                m_root = new GameObject(area.Id).transform;
                m_root.SetParent(art.transform.parent, false);
                m_root.position = origin;
                // 가로 화면에서 골목과 방의 가장자리를 넘는 부분에도 광장의 흙 벽을 이어 그린다.
                Instantiate(prefab.transform.Find("Backdrop"), m_root, false);
                m_art = art;
                const float unit = BurrowShape.k_PixelsPerUnit;
                RefreshLane();
                bool hill = area.Id == VillageArea.k_Hill;
                BuildFruitTree(hill);

                Transform stairs = Instantiate(prefab.m_stairs, m_root);
                stairs.localPosition = new Vector3(0f, -BurrowShape.k_EntranceFloorTop / unit, 0f);
                art.Waymark(m_root, hill ? "village" : "plaza", 1.27f, -1.38f);
                WombatView wombat = Instantiate(prefab.m_wombat, m_root);
                Wombat = wombat.transform;
                wombat.Bind(area, m_root, art.m_frames);

                art.Place(m_root, art.m_shoreLamp, -0.99f, -1.72f, 0);
                art.Place(m_root, art.m_mossStone, 1.12f, -1.57f);
                art.Place(m_root, art.m_bankBloom, 1.45f, -1.73f);
                art.Place(m_root, Resources.Load<Sprite>(hill ? "Sprites/Decor/bench_iron" : "Sprites/Decor/bench_log"),
                    area.Bench.X, area.Bench.Y, 0);
                if (hill)
                {
                    BuildSpring(art);
                }
                else
                {
                    BuildGarden(art);
                }

                Sprite facade = Resources.Load<Sprite>(hill ? "Sprites/Neighborhood/hill_home" : "Sprites/Neighborhood/meadow_home");
                foreach (HomeInteractable home in area.Sites)
                {
                    float sx = home.Position.X;
                    float sy = home.Position.Y;
                    if (home.Index == HomeInteractable.k_Book)
                    {
                        art.Place(m_root, art.m_homeBoard, sx, sy, 0);
                        art.Place(m_root, art.m_homePaper, sx, sy + 0.23f, 1);
                        art.Place(m_root, art.m_bankBloom, sx + Mathf.Sign(sx) * 0.54f, sy - 0.05f);
                        art.Signpost(m_root, "book", sx, sy + 0.85f, 2);
                    }
                    else if (home.Index == HomeInteractable.k_Tunnel)
                    {
                        m_tunnel = art.Place(m_root, art.m_homeStair, sx, sy, -1990).transform;
                        m_tunnelSign = art.Signpost(m_root, "hill", sx - 1.32f, sy + 0.09f);
                        art.Place(m_root, art.m_shoreLamp, sx + 1.04f, sy - 0.32f, 0);
                        art.Place(m_root, art.m_mossStone, sx - 1.84f, sy - 0.41f);
                        m_tunnel.gameObject.SetActive(false);
                        m_tunnelSign.color = new Color(0.72f, 0.72f, 0.72f);
                    }
                    else
                    {
                        m_homes.Add(new Doorstep(art, m_root, home, facade));
                    }
                }
                Refresh();
            }

            private void RefreshLane()
            {
                BurrowShape.Result ground = m_area.Ground;
                if (m_painted == ground) return;
                Sprite lane = BurrowPainter.PaintLane(m_area,
                    new BurrowPainter.Textures(m_art.m_floorTile, m_art.m_wallTile, m_art.m_wallFace));
                const float unit = BurrowShape.k_PixelsPerUnit;
                if (m_floor == null)
                {
                    m_floor = m_art.Place(m_root, lane, ground.OriginX / unit, -ground.OriginY / unit, -2000);
                }
                else
                {
                    Destroy(m_floor.sprite.texture);
                    Destroy(m_floor.sprite);
                    m_floor.sprite = lane;
                    m_floor.transform.localPosition = new Vector3(ground.OriginX, -ground.OriginY, 0f) / unit;
                }
                m_painted = ground;
                if (m_area.HasOrchard && m_orchard == null) BuildOrchard();
                if (m_orchard != null) m_orchard.gameObject.SetActive(m_area.HasOrchard);
            }

            private void BuildFruitTree(bool hill)
            {
                var at = m_area.FruitTree;
                m_art.GroundShadow(m_root, at.X, at.Y);
                Transform tree = m_art.Place(m_root, Resources.Load<Sprite>("Sprites/Stories/orchard_tree"),
                    at.X, at.Y, 0, hill).transform;
                tree.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                Sprite leaves = Resources.Load<Sprite>("Sprites/Stories/orchard_fruit_crown");
                m_art.Place(tree, leaves, -0.35f, 0.67f, 1, true);
                m_art.Place(tree, leaves, 0.35f, 0.67f, 1);
                m_art.Place(tree, leaves, 0f, 0.92f, 2);
                Apple(tree, hill, false);
                m_treeKnot = m_art.Place(tree, Resources.Load<Sprite>(hill
                    ? "Sprites/Stories/orchard_knot_hill" : "Sprites/Stories/orchard_knot_creek"), 0f, 0.36f, 5);
                if (!hill) m_treeKnot.color = new Color(1f, 0.59f, 0.59f);

                var stand = m_area.FruitStand;
                m_stand = m_art.Place(m_root, Resources.Load<Sprite>("Sprites/Stories/orchard_stall"),
                    stand.X, stand.Y, 0).transform;
                m_stand.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                m_firstSale = m_art.Place(m_stand, Resources.Load<Sprite>(hill
                    ? "Sprites/Stories/orchard_juice" : "Sprites/Stories/orchard_basket"), 0f, 0.42f, 1);
                m_stand.gameObject.SetActive(false);
            }

            private Transform Apple(Transform parent, bool pine, bool graft)
            {
                float side = pine ? 1f : -1f;
                var twig = m_art.Place(parent, Resources.Load<Sprite>("Sprites/Stories/orchard_fruit_scion"),
                    0.19f * side, graft ? 0.33f : 0.56f, 4, !pine);
                var fruit = m_art.Place(twig.transform, Resources.Load<Sprite>("Sprites/Stories/orchard_fruit"),
                    0.21f * side, -0.06f, 5);
                fruit.color = pine ? new Color(0.56f, 0.94f, 0.58f) : new Color(0.97f, 0.4f, 0.47f);
                m_art.Place(fruit.transform, Resources.Load<Sprite>("Sprites/Stories/orchard_fruit_leaf"), 0.03f, 0.31f, 6, !pine);
                return twig.transform;
            }

            private void BuildOrchard()
            {
                m_orchard = new GameObject("Orchard").transform;
                m_orchard.SetParent(m_root, false);
                Sprite wall = Resources.Load<Sprite>("Sprites/Stories/orchard_wall");
                foreach (var stone in m_area.StoneWall)
                    m_art.Place(m_orchard, wall, stone.X, stone.Y, 0, stone.X > 0f);
                m_art.Place(m_orchard, m_art.m_mossStone, -2.28f, -15.44f);
                m_art.Place(m_orchard, m_art.m_bankBloom, -2.55f, -15.53f);
                m_art.Place(m_orchard, m_art.m_steppingStones, 0.38f, -13.71f, -1996);
                m_art.Place(m_orchard, m_art.m_mossStone, 2.35f, -14.37f);
                m_art.Place(m_orchard, m_art.m_steppingStones, 1.49f, -18.24f, -1996, true);

                var stump = m_area.Stump;
                m_art.GroundShadow(m_orchard, stump.X, stump.Y);
                var tree = m_art.Place(m_orchard, Resources.Load<Sprite>("Sprites/Stories/orchard_tree"), stump.X, stump.Y, 0);
                tree.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                m_creek = m_art.Place(tree.transform, Resources.Load<Sprite>("Sprites/Stories/orchard_knot_creek"), -0.2f, 0.2f, 1);
                m_pine = m_art.Place(tree.transform, Resources.Load<Sprite>("Sprites/Stories/orchard_knot_hill"), 0.225f, 0.4f, 1);

                var door = m_area.Glasshouse;
                m_art.GroundShadow(m_orchard, door.X, door.Y).transform.localScale = new Vector3(2f, 1f, 1f);
                m_glass = m_art.Place(m_orchard, Resources.Load<Sprite>("Sprites/Stories/orchard_glass"), door.X, door.Y, 0);
                m_glass.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                m_window = m_art.Place(m_glass.transform, Resources.Load<Sprite>("Sprites/Interiors/oak_light"), 0f, 0.475f, 1);
                m_roof = m_art.Place(m_glass.transform, Resources.Load<Sprite>("Sprites/Interiors/oak_ember"), -0.275f, 1.1f, 2);
                m_roof.transform.localScale = m_window.transform.localScale = Vector3.one * 0.5f;
                // 오른쪽 지붕의 깨진 유리 조각이 들리면서 그 자리에 볕이 비친다.
                m_skylight = m_art.Place(m_glass.transform, m_window.sprite, 0.86f, 1.05f, 2);
                m_skylight.transform.localScale = Vector3.one * 0.22f;
                Sprite pane = Sprite.Create(m_glass.sprite.texture, new Rect(166, 78, 20, 12),
                    Vector2.one * 0.5f, m_glass.sprite.pixelsPerUnit);
                m_pane = m_art.Place(m_glass.transform, pane, 0.8625f, 1.05f, 3);
                m_sapling = m_art.Place(m_glass.transform, Resources.Load<Sprite>("Sprites/Stories/orchard_sapling"), 0f, 0.1f, 3);
                m_brookApple = Apple(m_glass.transform, false, true);
                m_pineApple = Apple(m_glass.transform, true, true);
            }

            private void RefreshOrchard()
            {
                OrchardStage stage = m_area.Village.Orchard;
                StoryScene scene = m_art.m_mall.Scene;
                bool opened = stage == OrchardStage.Sunlit;
                float light = scene.Beat == StoryBeat.Sunlit
                    ? Mathf.SmoothStep(0f, 1f, (float)(scene.Elapsed / m_area.Village.Config.ReplyDelay)) : opened ? 1f : 0f;
                float pulse = scene.Beat == StoryBeat.Knots ? 0.04f * Mathf.Sin(Time.time * 5f) : 0f;
                bool creek = stage == OrchardStage.Trail || stage == OrchardStage.PineKnot;
                bool pine = stage == OrchardStage.Trail || stage == OrchardStage.BrookKnot;
                m_creek.transform.localPosition = new Vector3(-0.2f, creek ? 0.2f + pulse : 0.2f, 0f);
                m_pine.transform.localPosition = new Vector3(0.225f, pine ? 0.4f + pulse : 0.4f, 0f);
                m_creek.color = new Color(1f, 0.59f, 0.59f, creek ? 1f : 0.56f);
                m_pine.color = new Color(1f, 1f, 1f, pine ? 1f : 0.56f);
                bool brook = m_area.Village.First.Branch == BranchState.Grafted;
                bool pineFruit = m_area.Branch == BranchState.Grafted;
                if (m_brookApple.gameObject.activeSelf != brook) m_brookApple.gameObject.SetActive(brook);
                if (m_pineApple.gameObject.activeSelf != pineFruit) m_pineApple.gameObject.SetActive(pineFruit);
                float sunshine = light * (0.66f + (brook ? 0.17f : 0f) + (pineFruit ? 0.17f : 0f));
                m_glass.color = Color.Lerp(new Color(0.77f, 0.83f, 0.9f), Color.white, sunshine);
                m_window.color = new Color(1f, 1f, 1f, 0.12f + sunshine * 0.88f);
                m_roof.color = new Color(1f, 1f, 1f, sunshine);
                m_skylight.color = new Color(1f, 1f, 1f, light * 0.9f);
                m_pane.enabled = light > 0f && light < 1f;
                if (m_pane.enabled)
                {
                    m_pane.transform.localPosition = new Vector3(0.8625f, 1.05f + light * 0.14f, 0f);
                    m_pane.color = new Color(1f, 1f, 1f, 1f - light);
                }
                m_sapling.color = new Color(1f, 1f, 1f, light);
            }

            private void BuildGarden(PlazaView art)
            {
                Sprite iris = Resources.Load<Sprite>("Sprites/Riverside/iris");
                art.Place(m_root, iris, -2.64f, -2.47f);
                art.Place(m_root, art.m_bankBloom, -2.92f, -2.72f, -1, true);
                art.Place(m_root, art.m_steppingStones, 0.27f, -3.47f, -1996);
                art.Place(m_root, art.m_mossStone, 2.72f, -4.32f);
                art.Place(m_root, iris, 2.82f, -4.21f);
                art.Place(m_root, iris, -2.26f, -6.75f);
                art.Place(m_root, art.m_shoreLamp, -2.72f, -6.95f, 0);
                art.Place(m_root, art.m_bankBloom, -2.65f, -7.29f, 0);
                art.Place(m_root, art.m_steppingStones, -0.28f, -7.09f, -1996, true);
                art.Place(m_root, art.m_mossStone, 2.55f, -9.93f);
                art.Place(m_root, iris, 2.78f, -9.83f, -1, true);
                art.Place(m_root, art.m_bankBloom, 2.11f, -10.08f, -1, true);
                art.Place(m_root, iris, 1.67f, -10.57f);
                art.Place(m_root, art.m_bankBloom, 2.76f, -10.64f);
                art.Place(m_root, art.m_steppingStones, 0.12f, -11.68f, -1996);
                art.Place(m_root, iris, 1.56f, -12.75f);
                art.Place(m_root, art.m_bankBloom, 1.91f, -12.92f, -1, true);
            }

            private void BuildSpring(PlazaView art)
            {
                Sprite pine = Resources.Load<Sprite>("Sprites/Neighborhood/pine");
                foreach (var tree in m_area.Pines)
                {
                    art.GroundShadow(m_root, tree.X, tree.Y);
                    art.Place(m_root, pine, tree.X, tree.Y, 0, tree.X > 0f);
                }

                art.Place(m_root, art.m_mossStone, -2.76f, -3.53f, 0);
                art.Place(m_root, art.m_mossStone, -1.17f, -11.03f, 0, true);
                art.Place(m_root, art.m_mossStone, 2.14f, -13.23f, 0);
                var spring = m_area.Spring;
                m_water = new Sprite[4];
                for (int i = 0; i < m_water.Length; i++)
                {
                    m_water[i] = Resources.Load<Sprite>("Sprites/Decor/fountain_stone_" + i);
                }

                m_spring = art.Place(m_root, m_water[0], spring.X, spring.Y, 0);
                art.Place(m_root, art.m_bankBloom, spring.X - 0.73f, spring.Y - 0.04f);
                art.Place(m_root, art.m_shoreLamp, spring.X - 1.24f, spring.Y + 0.02f, 0);
                art.Place(m_root, art.m_mossStone, spring.X + 0.66f, spring.Y - 0.35f, 0);
                art.Place(m_root, art.m_bankBloom, 1.68f, -7.41f, 0, true);
                art.Place(m_root, art.m_bankBloom, -2.58f, -11.13f);
                art.Place(m_root, art.m_steppingStones, -0.32f, -3.72f, -1996);
                art.Place(m_root, art.m_steppingStones, 0.28f, -6.01f, -1996, true);
                art.Place(m_root, art.m_steppingStones, -0.24f, -8.25f, -1996);
                art.Place(m_root, art.m_steppingStones, 0.29f, -10.53f, -1996, true);
                art.Place(m_root, art.m_steppingStones, 0.55f, -11.95f, -1996);
            }

            public void Refresh()
            {
                if (m_root.gameObject.activeSelf != m_area.WombatPresent)
                {
                    m_root.gameObject.SetActive(m_area.WombatPresent);
                }

                if (!m_area.WombatPresent)
                {
                    return;
                }

                foreach (Doorstep home in m_homes)
                {
                    home.Refresh();
                }

                bool shade = m_area == m_area.Village.First && m_area.Village.SaplingsShared
                    && m_area.Village.Cafe < CafeStage.Carrying;
                bool selling = m_area.Branch == BranchState.Grafted && !shade;
                if (m_stand.gameObject.activeSelf != selling) m_stand.gameObject.SetActive(selling);
                m_firstSale.enabled = m_area.Order == FruitOrder.Sold && !m_art.m_mall.Scene.AtStand;
                m_treeKnot.enabled = m_area.Village.Orchard == OrchardStage.Sunlit
                    && m_area.Branch == BranchState.Waiting && (m_spring == null || m_art.m_mall.Scene.Beat == StoryBeat.Picking);
                if (m_spring != null)
                {
                    RefreshLane();
                    if (m_area.HasOrchard) RefreshOrchard();
                    m_spring.sprite = m_water[(int)(Time.time * 5f) % m_water.Length];
                }

                if (m_tunnel != null && !m_connected && m_area.Village.Connected)
                {
                    m_connected = true;
                    m_tunnel.gameObject.SetActive(true);
                    m_tunnelSign.color = Color.white;
                }
            }

            public void Dispose()
            {
                foreach (Doorstep home in m_homes)
                {
                    home.Dispose();
                }
                if (m_pane != null) Destroy(m_pane.sprite);
                Destroy(m_floor.sprite.texture);
                Destroy(m_floor.sprite);
            }

            public void SetEditing(bool editing) { }
            public void SetHeld(IPlaced held) { }
            public void ShowGhost(IPlacedKind kind, System.Numerics.Vector2 at, bool ok) { }
            public void HideGhost() { }
        }

        private sealed class Doorstep
        {
            private readonly HomeInteractable m_home;
            private readonly PlazaView m_art;
            private readonly Transform m_root;
            private readonly GameObject m_site;
            private readonly GameObject m_house;
            private Sprite m_curtain;
            private readonly MarkerView m_sign;
            private readonly SpriteRenderer m_lotSign;
            private SpriteRenderer m_windowTree;
            private SpriteRenderer m_neighbor;
            private SpriteRenderer m_shadow;
            private SpriteRenderer m_gift;
            private Sprite[] m_idle;
            private int m_level = -1;
            private bool m_seen;
            private float m_thanksUntil;
            private Transform m_plaque;
            private string m_thanks;
            private Sprite[] m_side;
            private Sprite[] m_step;

            public Doorstep(PlazaView art, Transform parent, HomeInteractable home, Sprite facade)
            {
                m_art = art;
                m_home = home;
                m_root = new GameObject("Lot" + home.Index).transform;
                m_root.SetParent(parent, false);
                m_root.localPosition = new Vector3(home.Position.X, home.Position.Y, 0f);
                m_site = new GameObject("Vacant");
                m_site.transform.SetParent(m_root, false);
                // 작은 창은 늘 길을 향하고 문 앞은 비워 둔다.
                m_house = art.Place(m_root, facade, 0f, 0f, 0, home.Position.X > 0f).gameObject;
                m_house.SetActive(false);
                m_lotSign = art.Signpost(m_site.transform, "village", -0.12f, 0.38f, 1);
                m_sign = art.Sign(m_root, 0f, 2.22f, string.Empty);
                m_sign.gameObject.SetActive(false);
            }

            private void HangPortrait(Resident owner, float outside)
            {
                // 문 반대쪽 창과 커튼은 비워 두고, 일하러 간 동안에도 주인이 보인다.
                SpriteRenderer board = m_art.Waymark(m_root, "portrait", outside * 0.87f, 0.94f, 2);
                // 같은 옷을 입은 이웃도 집 안의 러그와 같은 색으로 구별한다.
                board.color = Color.Lerp(Color.white, Room.Palette(owner.FavoriteFurniture).rug, 0.38f);
                m_plaque = board.transform;
                Sprite face = Resources.Load<Sprite>(owner.Look.Sprite);
                SpriteRenderer portrait = m_art.Place(m_plaque, face, 0f, 0f, 3);
                float scale = 0.51f / Mathf.Max(face.bounds.size.x, face.bounds.size.y);
                portrait.transform.localScale = Vector3.one * scale;
                portrait.transform.localPosition = -face.bounds.center * scale;
            }

            // 방 러그와 같은 실로 짠 짧은 차양. 길 쪽 창 위에 달아 이웃마다 색이 다르다.
            private void HangCurtain(Resident owner, float outside)
            {
                const int width = 20;
                const int height = 6;
                Color32 cloth = Room.Palette(owner.FavoriteFurniture).rug;
                Color32 edge = new Color32(65, 39, 32, 255);
                Color32 trim = new Color32(255, 225, 166, 255);
                var pixels = new Color32[width * height];
                for (int x = 0; x < width; x++)
                {
                    int side = Mathf.Min(x, width - x - 1);
                    int drop = side % 5 == 0 || side % 5 == 4 ? 1 : 0;
                    for (int y = drop; y < height; y++)
                    {
                        pixels[y * width + x] = side == 0 || y == drop || y == height - 1 ? edge
                            : y == height - 2 || y == 2 && side % 5 == 2 ? trim : cloth;
                    }
                }
                m_curtain = BurrowPainter.ToSprite(pixels, width, height);
                bool hill = m_home.Area.Id == VillageArea.k_Hill;
                float xCenter = -outside * (hill ? 0.58f : 0.69f);
                m_art.Place(m_house.transform, m_curtain, xCenter - 0.25f, hill ? 1f : 0.96f, 1);
            }

            public void Dispose()
            {
                if (m_curtain != null)
                {
                    Destroy(m_curtain.texture);
                    Destroy(m_curtain);
                }
            }

            public void Refresh()
            {
                Resident owner = m_home.Owner;
                if (owner == null)
                {
                    bool next = m_home.Index == m_home.Village.Count;
                    if (m_windowTree != null) m_windowTree.enabled = false;
                    m_lotSign.color = next ? Color.white : new Color32(156, 145, 134, 195);
                    m_site.transform.localScale = next ? Vector3.one : Vector3.one * 0.75f;
                    return;
                }

                float outside = Mathf.Sign(m_home.Position.X);
                if (m_windowTree == null && owner.HasSapling)
                {
                    // 문 옆 주민 얼굴 명패와 반대쪽 창에 놓는다.
                    string pot = (m_home.Index % 3) switch { 0 => "a", 1 => "b", _ => "c" };
                    bool hill = m_home.Area.Id == VillageArea.k_Hill;
                    Sprite plant = Resources.Load<Sprite>("Sprites/Stories/orchard_window_" + pot);
                    m_windowTree = m_art.Place(m_root, plant, -outside * (hill ? 0.63f : 0.72f), 0.18f, 3, hill);
                }
                if (m_windowTree != null) m_windowTree.enabled = owner.HasSapling;
                if (m_level != owner.Level)
                {
                    bool first = m_level < 0;
                    if (first)
                    {
                        m_site.SetActive(false);
                        m_house.SetActive(true);
                        HangCurtain(owner, outside);
                        HangPortrait(owner, outside);
                        m_thanks = m_home.Area.Tables.Text(owner.Id + "_thanks");
                        m_side = m_art.m_frames.Get(owner.Look.SideIdleSheet);
                        m_step = m_art.m_frames.Get(owner.Look.SideMoveSheet);
                        m_idle = m_art.m_frames.Get(owner.Look.IdleSheet);
                        float x = -outside * 0.62f;
                        m_neighbor = m_art.Place(m_root, m_idle[0], x, -1.21f, 0);
                        m_shadow = m_art.GroundShadow(m_root, x, -1.17f);
                    }
                    if (m_level < 1 && owner.Level >= 1)
                    {
                        m_art.Place(m_root, Resources.Load<Sprite>("Sprites/Decor/plant_box"), -outside * 0.92f, -0.08f, 0);
                    }
                    if (m_level < 2 && owner.Level >= 2)
                    {
                        m_art.Place(m_root, m_art.m_shoreLamp, outside * 1.26f, -0.10f, 0);
                    }
                    m_level = owner.Level;
                    if (m_seen)
                    {
                        m_art.StartCoroutine(Fx.Bounce(m_plaque));
                    }
                }

                if (owner.WishGranted && m_gift == null)
                {
                    Sprite gift = System.Array.Find(m_art.m_gifts, sprite => sprite.name == owner.WishSprite);
                    bool left = m_home.Position.X < 0;
                    m_gift = m_art.Place(m_root, gift, left ? -0.92f : 0.92f, -1.04f, 0);
                    if (m_seen && m_home.Area.WombatPresent)
                    {
                        m_thanksUntil = Time.time + 2.35f;
                        m_art.StartCoroutine(Fx.Bounce(m_gift.transform));
                        m_sign.gameObject.SetActive(true);
                        m_sign.Show(m_thanks, true);
                        m_sign.Bounce();
                    }
                }

                m_shadow.enabled = m_neighbor.enabled = !owner.OnStage && !owner.IsShopping && !owner.IsWorking;
                m_seen = true;
                bool receipt = Time.time < m_thanksUntil;
                bool thank = m_neighbor.enabled && receipt;
                if (!thank && m_sign.gameObject.activeSelf)
                {
                    m_sign.gameObject.SetActive(false);
                }
                // 문에서 길 쪽이 양수. 길에서 다가오면 문 쪽으로, 문 앞에서 만나면 길 쪽으로 비킨다.
                var offset = m_home.Area.Wombat.Mover.Position - m_home.Position;
                float visitor = -outside * offset.X;
                Vector3 feet = m_shadow.transform.localPosition;
                bool visiting = m_home.Area.Target == m_home
                    || Mathf.Abs(visitor - 0.62f) < 0.94f && Mathf.Abs(offset.Y - feet.y) < 0.98f;
                float spot = 0.62f;
                if (visiting)
                {
                    spot = visitor < 0.94f ? Mathf.Max(1.04f, visitor + 1f) : Mathf.Min(spot, visitor - 1f);
                }

                // 손님이 문 앞에 서면 주민은 주인공과 손님 둘 다 피해서 문 옆으로 비킨다.
                StoryScene scene = m_art.m_mall.Scene;
                if (scene.AtStand || scene.Beat == StoryBeat.Picking || scene.Beat == StoryBeat.Carried)
                {
                    void YieldTo(StoryActor actor)
                    {
                        if (actor == null) return;
                        var delta = actor.Position - m_home.Position;
                        float along = -outside * delta.X;
                        if (Mathf.Abs(delta.Y - feet.y) >= 0.94f || Mathf.Abs(along - spot) >= 1.04f) return;
                        float away = along - 1.1f;
                        if (visiting && Mathf.Abs(away - visitor) < 0.93f)
                            away = Mathf.Min(along, visitor) - 1.1f;
                        spot = Mathf.Max(-0.92f, away);
                    }
                    YieldTo(scene.Guest);
                    YieldTo(scene.Neighbor);
                }
                float destination = -outside * spot;
                bool moving = feet.x != destination;
                m_neighbor.flipX = moving ? destination < feet.x : visiting ? offset.X < feet.x : thank && outside < 0f;
                feet.x = Mathf.MoveTowards(feet.x, destination, Time.deltaTime * 3.2f);
                m_shadow.transform.localPosition = feet;
                Sprite[] frames = moving ? m_step : visiting || thank ? m_side : m_idle;
                m_neighbor.sprite = frames[(int)(Time.time * (moving ? 12f : 4f)) % frames.Length];
                float elapsed = 2.35f - (m_thanksUntil - Time.time);
                float lift = thank && elapsed < 0.36f ? 0.2f * Mathf.Sin(elapsed * Mathf.PI / 0.36f) : 0f;
                m_neighbor.transform.localPosition = feet + Vector3.up * (lift - 0.04f);
            }
        }
    }
}
