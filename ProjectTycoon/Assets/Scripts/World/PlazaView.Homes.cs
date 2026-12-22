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
        [SerializeField] private Sprite m_cartCrate;
        [SerializeField] private Sprite m_cartWheel;

        private readonly List<Neighborhood> m_neighborhoods = new List<Neighborhood>();
        private SpriteRenderer m_villageSign;
        private Mall m_mall;
        private int m_shipped;
        private Transform m_cart;
        private SpriteRenderer m_carrier;
        private Sprite[] m_walk;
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
            float across = bank.x - start.x;
            float up = top.y - bank.y;
            m_cart.localPosition = distance < across ? Vector2.MoveTowards(start, bank, distance)
                : distance < across + up ? Vector2.MoveTowards(bank, top, distance - across)
                : Vector2.MoveTowards(top, end, distance - across - up);
            m_carrier.sprite = m_walk[(int)(m_travel * 9f) % m_walk.Length];
            if (distance >= across + up + end.x - top.x)
            {
                m_cart.gameObject.SetActive(false);
            }
        }

        private void BuildCart()
        {
            m_cart = new GameObject("Delivery").transform;
            m_cart.SetParent(transform, false);
            Sprite plank = Resources.Load<Sprite>("Sprites/Decor/bench_log");
            Place(m_cart, m_homeShadow, 0f, -0.47f, -6);
            Place(m_cart, plank, 0f, -0.5f, -4);
            Place(m_cart, m_cartCrate, 0f, -0.29f, -5);
            Place(m_cart, m_cartWheel, -0.41f, -0.49f, -3);
            Place(m_cart, m_cartWheel, 0.41f, -0.49f, -3);
            Place(m_cart, Resources.Load<Sprite>(m_tables.GetAll<BreadTable>()[0].Sprite), 0f, 0.33f, -4);
            m_walk = m_frames.Get(m_mall.Village.Roster[1].Look.BackMoveSheet);
            m_carrier = Place(m_cart, m_walk[0], 0f, 0.42f, -6);
            m_deliveryTag = Sign(m_cart, 0f, 2f, "");
        }

        private sealed class Neighborhood : IAreaView
        {
            private readonly VillageArea m_area;
            private readonly Transform m_root;
            private readonly Sprite m_ground;
            private readonly List<Doorstep> m_homes = new List<Doorstep>();
            private Transform m_tunnel;
            private SpriteRenderer m_tunnelSign;
            private bool m_connected;

            public Transform Wombat { get; }
            public Vector3 Origin => m_root.position;
            public Rect Bounds { get; }

            public Neighborhood(PlazaView art, VillageArea area, PlazaView prefab, Vector3 origin)
            {
                m_area = area;
                m_root = new GameObject(area.Id).transform;
                m_root.SetParent(art.transform.parent, false);
                m_root.position = origin;
                BurrowShape.Result shape = area.Ground;
                float unit = BurrowShape.k_PixelsPerUnit;
                float x = shape.OriginX / unit;
                float y = -shape.OriginY / unit;
                Bounds = new Rect(origin.x + x, origin.y + y - shape.Height / unit,
                    shape.Width / unit, shape.Height / unit - 1.08f);
                m_ground = BurrowPainter.Paint(shape, art.m_floorTile, art.m_wallTile, art.m_wallFace);
                SpriteRenderer floor = art.Place(m_root, m_ground, x, y, -2000);
                bool hill = area.Id == VillageArea.k_Hill;
                if (hill)
                {
                    floor.color = new Color(0.86f, 0.98f, 0.81f);
                }

                Transform stairs = Instantiate(prefab.m_stairs, m_root);
                stairs.localPosition = new Vector3(0f, -BurrowShape.k_EntranceFloorTop / unit, 0f);
                art.Waymark(m_root, hill ? "village" : "plaza", 1.27f, -1.38f);
                WombatView wombat = Instantiate(prefab.m_wombat, m_root);
                Wombat = wombat.transform;
                wombat.Bind(area, m_root, art.m_frames);

                art.Place(m_root, art.m_shoreLamp, -0.99f, -1.72f, 0);
                art.Place(m_root, art.m_mossStone, 1.12f, -1.57f);
                art.Place(m_root, art.m_bankBloom, 1.45f, -1.73f);
                for (int i = 0; i < 4; i++)
                {
                    art.Place(m_root, art.m_steppingStones, i % 2 == 0 ? 0.12f : -0.12f, -3.22f - i * 1.96f, -1996, i % 2 == 0);
                }

                art.Place(m_root, art.m_bankBloom, -2.37f, -6.12f);
                art.Place(m_root, art.m_shoreLamp, -2.71f, -6.32f, 0);
                art.Place(m_root, Resources.Load<Sprite>(hill ? "Sprites/Decor/bench_iron" : "Sprites/Decor/bench_log"), -1.67f, -6.4f, 0);
                art.Place(m_root, art.m_bankBloom, 2.32f, -8.26f, -1, true);
                art.Place(m_root, art.m_mossStone, 2.6f, -8.49f);
                if (hill)
                {
                    art.Place(m_root, Resources.Load<Sprite>("Sprites/Decor/fountain_stone"), 0f, -10.52f, 0);
                    art.Place(m_root, art.m_bankBloom, -1.38f, -10.4f);
                    art.Place(m_root, art.m_bankBloom, 1.36f, -10.52f, -1, true);
                }

                foreach (HomeInteractable home in area.Sites)
                {
                    float sx = home.Position.X;
                    float sy = home.Position.Y;
                    if (home.Index == HomeInteractable.k_Book)
                    {
                        art.Place(m_root, art.m_homeBoard, sx, sy, 0);
                        art.Place(m_root, art.m_homePaper, sx, sy + 0.23f, 1);
                        art.Place(m_root, art.m_bankBloom, sx + 0.56f, sy - 0.05f);
                        art.Signpost(m_root, "book", sx, sy + 0.85f, 2);
                    }
                    else if (home.Index == HomeInteractable.k_Tunnel)
                    {
                        m_tunnel = art.Place(m_root, art.m_homeStair, sx, sy, -1990).transform;
                        m_tunnelSign = art.Signpost(m_root, "hill", sx, sy + 0.32f);
                        art.Place(m_root, art.m_shoreLamp, 1.37f, sy - 0.42f, 0);
                        art.Place(m_root, art.m_mossStone, -1.25f, sy - 0.36f);
                        m_tunnel.gameObject.SetActive(false);
                        m_tunnelSign.color = new Color(0.72f, 0.72f, 0.72f);
                    }
                    else
                    {
                        m_homes.Add(new Doorstep(art, m_root, home));
                    }
                }
                Refresh();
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

                if (m_tunnel != null && !m_connected && m_area.Village.Connected)
                {
                    m_connected = true;
                    m_tunnel.gameObject.SetActive(true);
                    m_tunnelSign.color = Color.white;
                }
            }

            public void Dispose()
            {
                Destroy(m_ground.texture);
                Destroy(m_ground);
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
            private readonly MarkerView m_sign;
            private SpriteRenderer m_neighbor;
            private SpriteRenderer m_gift;
            private Sprite[] m_idle;
            private int m_level = -1;
            private bool m_seen;
            private float m_thanksUntil;
            private string m_address;
            private string m_thanks;
            private Sprite[] m_side;

            public Doorstep(PlazaView art, Transform parent, HomeInteractable home)
            {
                m_art = art;
                m_home = home;
                m_root = new GameObject("Lot" + home.Index).transform;
                m_root.SetParent(parent, false);
                m_root.localPosition = new Vector3(home.Position.X, home.Position.Y, 0f);
                m_site = art.Place(m_root, art.m_mooring, 0f, 0f, -1).gameObject;
                art.Place(m_root, art.m_bankBloom, -0.84f, 0.03f);
                art.Place(m_root, art.m_mossStone, 0.87f, 0.02f, -1, true);
                m_house = art.Place(m_root, art.m_shoreHome, 0f, 0f, 0).gameObject;
                m_house.SetActive(false);
                art.Signpost(m_site.transform, "village", -0.22f, 0.71f, 1);
                m_sign = art.Sign(m_root, 0.55f, 0.98f, (home.Index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            public void Refresh()
            {
                Resident owner = m_home.Owner;
                if (owner == null)
                {
                    return;
                }

                if (m_level != owner.Level)
                {
                    bool first = m_level < 0;
                    if (first)
                    {
                        m_site.SetActive(false);
                        m_house.SetActive(true);
                        m_sign.transform.localPosition = new Vector3(0f, 2.22f, 0f);
                        m_address = m_home.Area.Tables.Format("v_address", owner.Name);
                        m_thanks = m_home.Area.Tables.Text(owner.Id + "_thanks");
                        m_side = m_art.m_frames.Get(owner.Look.SideIdleSheet);
                        m_sign.Show(m_address, true);
                        m_idle = m_art.m_frames.Get(owner.Look.IdleSheet);
                        float side = m_home.Position.X < 0 ? 1f : -1f;
                        m_neighbor = m_art.Place(m_root, m_idle[0], side * 0.78f, -0.38f, 0);
                    }
                    if (m_level < 1 && owner.Level >= 1)
                    {
                        m_art.Place(m_root, Resources.Load<Sprite>("Sprites/Decor/plant_box"), 0.94f, -0.14f, 0);
                    }
                    if (m_level < 2 && owner.Level >= 2)
                    {
                        m_art.Place(m_root, m_art.m_shoreLamp, -1.12f, 0.04f, 0);
                    }
                    m_level = owner.Level;
                    m_sign.Bounce();
                }

                if (owner.WishGranted && m_gift == null)
                {
                    Sprite gift = System.Array.Find(m_art.m_gifts, sprite => sprite.name == owner.WishSprite);
                    bool left = m_home.Position.X < 0;
                    m_gift = m_art.Place(m_root, gift, left ? -1.05f : 1.05f, left ? -0.85f : -1.05f, 0);
                    if (m_seen && m_home.Area.WombatPresent)
                    {
                        m_thanksUntil = Time.time + 2.35f;
                        m_art.StartCoroutine(Fx.Bounce(m_gift.transform));
                    }
                    m_sign.Bounce();
                }

                m_neighbor.enabled = !owner.IsShopping && !owner.IsWorking;
                m_seen = true;
                bool receipt = Time.time < m_thanksUntil;
                bool thank = m_neighbor.enabled && receipt;
                m_sign.Show(receipt ? m_thanks : m_address, true);
                Sprite[] frames = thank ? m_side : m_idle;
                m_neighbor.flipX = thank && m_home.Position.X < 0;
                m_neighbor.sprite = frames[(int)(Time.time * 4f) % frames.Length];
                float elapsed = 2.35f - (m_thanksUntil - Time.time);
                float lift = thank && elapsed < 0.36f ? 0.2f * Mathf.Sin(elapsed * Mathf.PI / 0.36f) : 0f;
                m_neighbor.transform.localPosition = new Vector3(m_home.Position.X < 0 ? 0.78f : -0.78f, -0.38f + lift, 0f);
            }
        }
    }
}
