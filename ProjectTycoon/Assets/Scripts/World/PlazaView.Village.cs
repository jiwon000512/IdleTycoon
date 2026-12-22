using System.Collections.Generic;
using UnityEngine;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    // 설계 65 냇물 마을. 물길과 마당은 Core의 같은 경계를 쓰고 풍경은 칸이 열릴 때만 조립한다.
    public sealed partial class PlazaView
    {
        [Header("냇물 마을")]
        [SerializeField] private Sprite m_leafBoat;
        [SerializeField] private Sprite m_traderBoat;
        [SerializeField] private Sprite m_mooring;
        [SerializeField] private Sprite m_shoreHome;
        [SerializeField] private Sprite m_shoreLamp;
        [SerializeField] private Sprite m_springHead;
        [SerializeField] private Sprite m_bankBloom;
        [SerializeField] private Sprite m_mossStone;
        [SerializeField] private Sprite m_bankReeds;
        [SerializeField] private Sprite m_waterLily;
        [SerializeField] private Sprite m_waterRock;
        [SerializeField] private Sprite m_minnow;
        [SerializeField] private Sprite m_traderStall;
        [SerializeField] private Sprite m_steppingStones;
        [SerializeField] private Sprite[] m_fallFrames;

        private const int k_BankOrder = k_WaterOrder + 4;
        private Transform m_village;
        private readonly List<SpriteRenderer> m_greenery = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> m_ripples = new List<SpriteRenderer>();
        private Transform m_lakeside;
        private Transform m_homeDoor;
        private Transform m_jettyDeck;
        private SpriteRenderer m_fall;
        private SpriteRenderer[] m_smoke;
        private Transform m_tiedBoat;
        private SpriteRenderer m_merchantBoat;
        private SpriteRenderer[] m_fish;
        private MarkerView m_reward;
        private DailyBoard m_missions;

        // 물가에서는 나루와 집이 한 화면에 들어오도록 따라가는 폭을 서서히 줄인다.
        public Vector2 FrameShore(Vector2 frame)
        {
            PlazaLayout layout = m_plaza.Layout;
            if (layout.LakeOpen)
            {
                float t = Mathf.InverseLerp(layout.Stream.YMin, layout.Lake.YMin, frame.y - Origin.y);
                float focus = Origin.x + Mathf.Clamp((frame.x - Origin.x) * 0.23f, -0.65f, 0.65f);
                frame.x = Mathf.Lerp(frame.x, focus, Mathf.SmoothStep(0f, 1f, t));
            }

            return frame;
        }

        public void Board(VisitorView unit, PlazaVisitor visitor)
        {
            unit.Board(visitor, visitor.IsMerchant ? m_traderBoat : m_leafBoat, m_square);
        }

        private SpriteRenderer Place(Transform parent, Sprite sprite, float x, float y, int order = k_BankOrder, bool flip = false)
        {
            SpriteRenderer part = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            part.transform.SetParent(parent, false);
            part.transform.localPosition = new Vector3(x, y, 0f);
            part.sprite = sprite;
            part.sortingOrder = order;
            part.spriteSortPoint = SpriteSortPoint.Pivot;
            part.flipX = flip;
            return part;
        }

        private void BuildVillage()
        {
            PlazaLayout layout = m_plaza.Layout;
            if (!layout.StreamVillage)
            {
                return;
            }

            if (m_village != null)
            {
                m_village.gameObject.SetActive(false);
                Destroy(m_village.gameObject);
            }

            m_greenery.Clear();
            m_ripples.Clear();
            m_village = new GameObject("Village").transform;
            m_village.SetParent(transform, false);
            float spring = layout.Stream.YMax;
            Place(m_village, m_springHead, 0f, spring - 0.42f);
            Place(m_village, m_bankBloom, -1.65f, spring + 0.55f);
            GrowBanks(layout, spring);
            Place(m_village, m_mossStone, 1.7f, spring + 0.6f, k_BankOrder, true);
            Place(m_village, m_bankReeds, -0.86f, spring - 0.76f);
            Place(m_village, m_bankBloom, -2.79f, spring - 1.28f, k_BankOrder, true);

            foreach (PlazaDoor door in layout.Doors)
            {
                if (m_plaza.Grid.Contains(door.Cell))
                {
                    Landing(door.Floor, door.To);
                }
            }

            if (m_plaza.StatueOpen)
            {
                var at = layout.StatueBase;
                Place(m_village, m_mossStone, at.X - 0.81f, at.Y + 0.18f);
                Place(m_village, m_mossStone, at.X + 0.86f, at.Y + 0.09f, k_BankOrder, true);
                Place(m_village, m_bankBloom, at.X + 0.67f, at.Y - 0.1f, k_BankOrder + 1);
                Place(m_village, m_shoreLamp, at.X - 1.36f, at.Y + 0.25f);
                Place(m_village, m_bankReeds, layout.Stream.XMax + 0.19f, at.Y + 0.55f);
            }

            if (m_plaza.MerchantOpen)
            {
                var stall = layout.MerchantStall;
                Landing(stall, "merchant");
                Place(m_village, m_traderStall, stall.X, stall.Y + 0.17f);
                Place(m_village, m_shoreLamp, stall.X - 1.22f, stall.Y + 0.25f);
                Place(m_village, m_bankBloom, stall.X + 1.11f, stall.Y + 0.12f, k_BankOrder + 1);
                m_merchantBoat = Place(m_village, m_traderBoat, 0f, layout.Stream.YMin + 0.21f, k_BankOrder + 1);
                m_merchantBoat.transform.localScale = Vector3.one * 0.84f;
                m_merchantBoat.enabled = m_plaza.Merchant.IsOpen;
            }

            if (layout.LakeOpen)
            {
                BuildLake(layout);
            }
            RefreshBanks();
        }

        private void Plant(string id, float x, float y, bool flip = false, Transform parent = null)
        {
            Sprite sprite = Resources.Load<Sprite>("Sprites/Riverside/" + id);
            m_greenery.Add(Place(parent ?? m_village, sprite, x, y, k_BankOrder + 1, flip));
        }

        // 냇물이 자라며 남기는 풍경이다. 편집하거나 플레이어가 따로 꾸민 자리에서는 물러난다.
        private void GrowBanks(PlazaLayout layout, float spring)
        {
            int rows = layout.ShaftRows;
            PlazaConfigTable config = m_tables.Get<PlazaConfigTable>(PlazaConfigTable.k_Main);
            int total = config.Rows;
            if (rows <= config.StartRows)
            {
                return;
            }

            void Add(Sprite sprite, float x, float y, bool flip = false)
            {
                m_greenery.Add(Place(m_village, sprite, x, y, k_BankOrder + 1, flip));
            }

            Add(m_bankBloom, 1.5f, spring + 0.45f, true);
            Add(m_bankBloom, -2.27f, spring + 0.42f);
            Add(m_bankReeds, 0.98f, spring - 0.83f, true);
            if (rows * 2 >= total)
            {
                Add(Resources.Load<Sprite>("Sprites/Decor/bench_log"), 2.24f, spring - 0.68f);
                Add(Resources.Load<Sprite>("Sprites/Decor/plant_box"), -2.31f, spring - 0.58f);
            }
            bool lit = rows >= total - 1;
            if (lit)
            {
                Add(m_shoreLamp, -1.33f, spring + 0.53f);
                Add(m_shoreLamp, 1.33f, spring + 0.53f, true);
            }

            // 나루 맞은편에 젖은 돌과 뿌리가 먼저 드러난다. 낮고 빈 물가도 남겨 둔다.
            for (int row = 1; row < rows; row++)
            {
                float side = row % 2 == 0 ? 1f : -1f;
                float y = -layout.Cells.RowTop(row) - 0.75f;
                float edge = layout.Stream.XMax;
                if (row % 3 == 1)
                {
                    Plant("root", side * (edge + 0.31f), y + 0.2f, side > 0f);
                    Plant("iris", side * (edge + 0.72f), y + 0.03f);
                    Plant("wash", side * (edge + 0.19f), y - 0.38f, side < 0f);
                }
                else if (row % 3 == 2)
                {
                    Plant("wash", side * (edge + 0.21f), y + 0.32f);
                }
                else
                {
                    Plant("rush", side * (edge + 0.13f), y - 0.27f, side > 0f);
                    Plant("wash", side * (edge + 0.54f), y - 0.36f, true);
                }
                if (lit && row % 3 == 2)
                {
                    Add(m_shoreLamp, side * 1.65f, y + 0.17f, side > 0f);
                }
            }
        }

        private void RefreshBanks()
        {
            foreach (SpriteRenderer item in m_greenery)
            {
                Vector3 p = item.transform.localPosition;
                bool clear = !m_editing;
                foreach (DecorationData placed in m_plaza.Decor)
                {
                    if (Mathf.Abs(p.x - placed.Position.X) < item.sprite.bounds.extents.x + placed.Table.HalfWidth
                        && Mathf.Abs(p.y - placed.Position.Y) < 1.25f)
                    {
                        clear = false;
                        break;
                    }
                }
                item.enabled = clear;
            }
        }

        private void Landing(System.Numerics.Vector2 floor, string area)
        {
            PlazaLayout layout = m_plaza.Layout;
            int side = floor.X < 0f ? -1 : 1;
            float y = layout.LandingY(floor);
            if (area == FishingArea.k_Id || area == RestaurantArea.k_Id)
            {
                if (floor.Y > layout.Stream.YMin)
                {
                    CreekLanding(side, y, area);
                }
                return;
            }

            float x = side * (layout.Stream.XMax + 0.34f);
            Place(m_village, m_mooring, x, y - 0.29f, k_BankOrder, side < 0);
            Place(m_village, m_shoreLamp, side * 1.58f, y - 0.05f, k_BankOrder + 1);
            Place(m_village, m_bankBloom, side * 1.91f, y - 0.16f, k_BankOrder + 2, side < 0);
            Signpost(m_village, area, side * 2.4f, y + 0.36f);
            Place(m_village, m_steppingStones, side * 2.92f, y - 0.52f, k_BankOrder - 1, side < 0);
            Place(m_village, m_bankBloom, side * 4.02f, y + 0.11f, k_BankOrder, side > 0);
        }

        private void CreekLanding(int side, float y, string area)
        {
            bool fishing = area == FishingArea.k_Id;
            float edge = m_plaza.Layout.Stream.XMax;
            Sprite deck = Resources.Load<Sprite>(fishing ? "Sprites/Landings/fishing_pier" : "Sprites/Landings/restaurant_pier");
            float center = side * (edge - 0.13f + deck.bounds.extents.x);
            Place(m_village, deck, center, y - 0.6f, k_BankOrder + 2, (side < 0) != fishing);
            Sprite ripple = Resources.Load<Sprite>("Sprites/Landings/ripple");
            // 앞줄 말뚝이 잠기는 위치는 각 잔교의 픽셀 그림을 따른다.
            void Wave(float offset)
            {
                m_ripples.Add(Place(m_village, ripple, side * (edge + offset), y - 0.66f, k_BankOrder + 3));
            }
            Wave(0f);
            Wave(fishing ? 0.8f : 0.95f);
            Signpost(m_village, area, side * 2.28f, y + 0.51f);
            if (fishing)
            {
                Plant("rush", side * 1.43f, y + 0.74f, true);
                Plant("iris", side * 2.13f, y - 0.91f);
                Plant("root", side * 2.63f, y - 1.09f);
                Plant("lily", side * 1.11f, y - 0.93f);
                Plant("duckweed", side * 1.63f, y - 0.82f);
                Plant("creel", side * 3.32f, y - 0.64f);
                Plant("wash", side * 3.83f, y - 0.78f);
                Plant("rush", side * 4.29f, y - 0.82f);
                Place(m_village, m_steppingStones, side * 4.08f, y - 0.14f, k_BankOrder - 1);
            }
            else
            {
                Plant("wash", side * 2.15f, y - 0.81f);
                Plant("net", side * 2.65f, y - 0.86f);
                Plant("duckweed", side * 1.32f, y - 0.87f, true);
                Plant("rush", side * 1.92f, y - 1.24f);
                Plant("wash", side * 3.63f, y - 0.75f);
                Plant("iris", side * 4.46f, y - 0.98f, true);
                Place(m_village, m_steppingStones, side * 3.43f, y - 0.28f, k_BankOrder - 1);
            }
        }

        // 설계 82. 문과 나루는 같은 목적지 그림을 쓴다. 기준점은 간판 아래 가운데다.
        private static Sprite WaymarkSprite(string destination) => Resources.Load<Sprite>("Sprites/Waymarks/" + destination);

        private SpriteRenderer Waymark(Transform parent, string destination, float x, float y, int order = -6)
        {
            return Place(parent, WaymarkSprite(destination), x, y, order);
        }

        private SpriteRenderer Signpost(Transform parent, string destination, float x, float y, int order = -6)
        {
            Place(parent, WaymarkSprite("post"), x, y - 0.4f, order - 1);
            return Waymark(parent, destination, x, y, order);
        }

        private void BuildLake(PlazaLayout layout)
        {
            float end = layout.Stream.YMin;
            m_fall = Place(m_village, m_fallFrames[0], 0f, end - 0.59f);
            m_lakeside = new GameObject("Shore").transform;
            m_lakeside.SetParent(m_village, false);
            Place(m_lakeside, m_mossStone, -1.12f, end - 0.34f);
            Sprite globe = Resources.Load<Sprite>("Sprites/Decor/lamp_globe");
            foreach (int side in new[] { -1, 1 })
            {
                Place(m_lakeside, globe, side * 2.78f, end - 0.64f, k_BankOrder + 1);
                Place(m_lakeside, m_bankBloom, side * 2.36f, end - 0.69f, k_BankOrder + 2, side < 0);
            }
            Place(m_lakeside, m_bankReeds, -1.61f, end - 0.28f);
            Place(m_lakeside, m_mossStone, 1.14f, end - 0.32f, k_BankOrder, true);
            Place(m_lakeside, m_bankBloom, 1.76f, end - 0.4f);
            Plant("lily", -1.24f, end - 1.3f, parent: m_lakeside);
            Plant("duckweed", -0.76f, end - 1.42f, parent: m_lakeside);
            Place(m_lakeside, m_waterLily, 0.83f, end - 1.66f, k_BankOrder, true);
            Place(m_lakeside, m_waterRock, 1.83f, end - 1.4f);
            Place(m_lakeside, m_bankReeds, 2.37f, end - 1.86f);
            Place(m_lakeside, m_bankReeds, -2.29f, end - 1.5f, k_BankOrder, true);

            var at = layout.Home;
            m_homeDoor = Place(m_lakeside, m_shoreHome, at.X, at.Y, 0).transform;
            Place(m_lakeside, m_bankBloom, at.X + 1.04f, at.Y - 0.08f, 0);
            Place(m_lakeside, m_shoreLamp, at.X - 1.27f, at.Y + 0.04f, 0);
            Waymark(m_lakeside, "tasks", at.X, at.Y + 1.15f, 1);
            m_reward = Instantiate(m_tagPrefab, m_lakeside);
            m_reward.transform.localPosition = new Vector3(at.X - 0.38f, at.Y + 2.17f, 0f);
            m_reward.Show("!", true);
            RefreshReward();
            m_smoke = new SpriteRenderer[4];
            for (int i = 0; i < m_smoke.Length; i++)
            {
                m_smoke[i] = Place(m_lakeside, m_square, 0f, 0f, k_BankOrder + 2);
            }

            var jetty = layout.Jetty;
            // 낚시터가 연결되면 수련 아래로 피라미 그림자가 지나간다.
            if (m_plaza.JettyOpen)
            {
                m_fish = new SpriteRenderer[2];
                for (int i = 0; i < m_fish.Length; i++)
                {
                    m_fish[i] = Place(m_lakeside, m_minnow, 0f, 0f, k_WaterOrder + 1);
                    m_fish[i].color = new Color(1f, 1f, 1f, 0.49f);
                }
            }

            Place(m_lakeside, m_bankBloom, jetty.X - 0.82f, jetty.Y - 1.1f);
            Place(m_lakeside, m_steppingStones, -0.53f, at.Y - 0.31f, k_BankOrder - 1);
            Place(m_lakeside, m_bankReeds, jetty.X - 0.81f, jetty.Y + 0.06f);
            if (m_plaza.JettyOpen)
            {
                m_jettyDeck = Place(m_lakeside, m_mooring, jetty.X, jetty.Y - 0.28f, k_BankOrder, true).transform;
                m_tiedBoat = Place(m_lakeside, m_leafBoat, jetty.X + 0.33f, jetty.Y + 0.37f).transform;
                Place(m_lakeside, m_shoreLamp, jetty.X - 0.6f, jetty.Y - 0.27f, 0);
                Signpost(m_lakeside, FishingArea.k_Id, jetty.X - 0.24f, jetty.Y + 0.88f);
            }
            else
            {
                Place(m_lakeside, m_mossStone, jetty.X, jetty.Y + 0.08f);
            }
        }

        private void RefreshReward()
        {
            if (m_reward != null)
            {
                m_reward.gameObject.SetActive(m_missions.ClaimableCount > 0);
            }
        }

        private void ShowLake(float bottom)
        {
            if (m_fall != null)
            {
                m_fall.enabled = bottom <= m_plaza.Layout.Stream.YMin;
                m_lakeside.gameObject.SetActive(bottom <= m_plaza.Layout.WaterBottom + 0.1f);
            }
        }

        private void AnimateVillage()
        {
            for (int i = 0; i < m_ripples.Count; i++)
            {
                float t = Mathf.Repeat(Time.time * 0.73f + 0.37f * i, 1f);
                m_ripples[i].transform.localScale = Vector3.one * (0.62f + 0.58f * t);
                m_ripples[i].color = new Color(1f, 1f, 1f, 0.85f * Mathf.Sin(Mathf.PI * t));
            }
            if (m_merchantBoat != null)
            {
                m_merchantBoat.enabled = m_plaza.Merchant.IsOpen;
            }

            if (m_fall == null || !m_fall.enabled)
            {
                return;
            }

            float time = Time.time;
            m_fall.sprite = m_fallFrames[(int)(time * 8f) % m_fallFrames.Length];
            var home = m_plaza.Layout.Home;
            for (int i = 0; i < m_smoke.Length; i++)
            {
                float t = Mathf.Repeat(time * 0.52f + (float)i / m_smoke.Length, 1f);
                SpriteRenderer puff = m_smoke[i];
                float x = 0.61f + t * 0.31f + 0.052f * Mathf.Sin(time * 2.4f + i);
                puff.transform.localPosition = new Vector3(home.X + x, home.Y + 1.99f + 0.78f * t, 0f);
                puff.transform.localScale = Vector3.one * (0.075f + 0.095f * t);
                puff.color = new Color(1f, 0.93f, 0.8f, 0.75f * (1f - t));
            }

            if (m_tiedBoat != null)
            {
                var at = m_plaza.Layout.Jetty;
                m_tiedBoat.localPosition = new Vector3(at.X + 0.33f, at.Y + 0.37f + Mathf.Sin(time * 3f) * 0.035f, 0f);
                float center = (m_plaza.Layout.Lake.YMin + m_plaza.Layout.Lake.YMax) * 0.5f;
                for (int i = 0; i < m_fish.Length; i++)
                {
                    float phase = time * 0.72f - i * 0.47f;
                    float x = 1.16f * Mathf.Sin(phase);
                    float y = center + 0.29f * Mathf.Sin(phase * 2f) - i * 0.25f;
                    Transform fish = m_fish[i].transform;
                    fish.localPosition = new Vector3(x, y, 0f);
                    fish.localRotation = Quaternion.Euler(0f, 0f, Mathf.Rad2Deg * Mathf.Atan2(0.58f * Mathf.Cos(phase * 2f), 1.16f * Mathf.Cos(phase)));
                }
            }
        }
    }
}
