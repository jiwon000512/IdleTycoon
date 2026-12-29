using System.Collections.Generic;
using System.Linq;
using GameKit.Tables;
using UnityEngine;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    public sealed partial class PlazaView
    {
        private Room m_room;

        public IAreaView CreateRoom(RoomArea area, PlazaView prefab, Vector3 origin)
        {
            m_room = new Room(this, area, prefab, origin);
            return m_room;
        }

        private void UpdateRoom()
        {
            m_room?.Refresh();
        }

        private sealed class Room : IAreaView
        {
            private readonly PlazaView m_art;
            private readonly RoomArea m_area;
            private readonly Transform m_root;
            private readonly Dictionary<string, Sprite> m_icons = new Dictionary<string, Sprite>();
            private readonly SpriteRenderer[] m_items;
            private readonly SpriteRenderer[] m_marks;
            private readonly SpriteRenderer m_floor;
            private readonly SpriteRenderer m_exitSign;
            private Sprite m_floorArt;
            private string m_theme;
            private readonly SpriteRenderer m_host;
            private readonly SpriteRenderer m_can;
            private readonly SpriteRenderer m_shadow;
            private readonly SpriteRenderer m_bed;
            private readonly SpriteRenderer m_books;
            private readonly SpriteRenderer m_table;
            private readonly SpriteRenderer m_keepsake;
            private readonly MarkerView m_name;
            private readonly MarkerView m_hint;
            private Resident m_owner;
            private Sprite[] m_idle;
            private Sprite[] m_blink;
            private Sprite[] m_fidget;
            private string m_title;
            private string m_reaction;
            private bool m_happy;
            private float m_since;

            public Transform Wombat { get; }
            public Vector3 Origin => m_root.position;
            public Rect Bounds { get; }

            public Room(PlazaView art, RoomArea area, PlazaView prefab, Vector3 origin)
            {
                m_art = art;
                m_area = area;
                m_root = new GameObject(area.Id).transform;
                m_root.SetParent(art.transform.parent, false);
                m_root.position = origin;
                // 가로 화면에서 골목과 방의 가장자리를 넘는 부분에도 광장의 흙 벽을 이어 그린다.
                Instantiate(prefab.transform.Find("Backdrop"), m_root, false);
                BurrowShape.Result shape = area.Ground;
                float unit = BurrowShape.k_PixelsPerUnit;
                float x = shape.OriginX / unit;
                float y = -shape.OriginY / unit;
                Bounds = new Rect(origin.x + x, origin.y + y - shape.Height / unit,
                    shape.Width / unit, shape.Height / unit - 1.08f);
                m_floor = art.Place(m_root, art.m_homeShadow, x, y, -2000);
                Sprite mark = EmptyMark();
                art.destroyCancellationToken.Register(() =>
                {
                    Destroy(mark.texture);
                    Destroy(mark);
                    ReleaseFloor();
                });
                foreach (FurnitureData item in area.Village.Config.Furniture)
                {
                    m_icons.Add(item.Id, Resources.Load<Sprite>(item.Sprite));
                }
                m_items = new SpriteRenderer[area.Sites.Count];
                m_marks = new SpriteRenderer[area.Sites.Count];
                foreach (FurnitureInteractable site in area.Sites)
                {
                    float sx = site.Position.X;
                    float sy = site.Position.Y;
                    m_marks[site.Index] = art.Place(m_root, mark, sx - 0.7f, sy + 0.6f, -1998);
                    m_items[site.Index] = art.Place(m_root, art.m_homeShadow, sx, sy + 0.05f, 0);
                }
                foreach (int side in new[] { -1, 1 })
                {
                    art.Place(m_root, art.m_shoreLamp, side * 2.7f, -1.85f, 0);
                }
                m_bed = art.Place(m_root, Interior("bed"), -1.9f, -2.72f, 0);
                m_books = art.Place(m_root, Interior("bookshelf"), 1.9f, -2.72f, 0);
                m_table = art.Place(m_root, Interior("dining_table"), -2.15f, -10.03f, 0);
                m_keepsake = art.Place(m_root, art.m_bankBloom, 2.15f, -9.92f, 0);
                m_shadow = art.Place(m_root, art.m_homeShadow, 0f, -2.5f, -1);
                m_host = art.Place(m_root, art.m_homeShadow, 0f, -2.55f, 0);
                m_can = art.Place(m_root, Interior("watering_can"), 0f, 0f, 2);
                m_can.enabled = false;
                m_name = art.Sign(m_root, 0f, -0.92f, "");
                m_hint = art.Sign(m_root, 0f, 0f, "");
                art.Place(m_root, art.m_homeStair, area.Gate.X, area.Gate.Y, -1990);
                m_exitSign = art.Waymark(m_root, VillageArea.k_Id, area.Gate.X, area.Gate.Y - 1.24f);
                WombatView player = Instantiate(prefab.m_wombat, m_root);
                Wombat = player.transform;
                player.Bind(area, m_root, art.m_frames);
                Refresh();
            }

            private static Sprite Interior(string name) => Resources.Load<Sprite>("Sprites/Interiors/" + name);

            private Sprite Keepsake(Resident owner)
            {
                switch (owner.FavoriteFurniture)
                {
                    case "lantern": return Interior("bread_basket");
                    case "iron": return Interior("fishbowl");
                    case "pot": return Interior("watering_can");
                    case "wood": return Interior("teapot");
                    case "flower": return m_art.m_bankBloom;
                    default: return m_art.m_shoreLamp;
                }
            }

            public void Refresh()
            {
                Resident owner = m_area.Owner;
                bool visible = m_area.WombatPresent && owner != null;
                if (m_root.gameObject.activeSelf != visible)
                {
                    m_root.gameObject.SetActive(visible);
                }
                if (!visible)
                {
                    m_owner = null;
                    return;
                }
                if (owner != m_owner)
                {
                    m_owner = owner;
                    m_exitSign.sprite = WaymarkSprite(m_area.Things.OfType<PassageInteractable>().Single().To);
                    m_happy = false;
                    m_idle = m_art.m_frames.Get(owner.Look.IdleSheet);
                    Welcome(owner);
                    m_blink = m_art.m_frames.Get(owner.Look.BlinkSheet);
                    m_fidget = m_art.m_frames.Get(owner.Look.FidgetSheet);
                    m_title = m_area.Tables.Format("loc_room", owner.Name);
                    m_reaction = m_area.Tables.Text(owner.Id + "_happy");
                    int index = m_area.Village.Config.Furniture.FindIndex(f => f.Id == owner.FavoriteFurniture);
                    float side = index % 2 == 0 ? 1f : -1f;
                    m_bed.transform.localPosition = new Vector3(-side * 1.9f, -2.72f, 0f);
                    m_books.transform.localPosition = new Vector3(side * 1.9f, -2.72f, 0f);
                    m_table.transform.localPosition = new Vector3(-side * 2.38f, -9.83f, 0f);
                    m_keepsake.transform.localPosition = new Vector3(side * 2.38f, -9.73f, 0f);
                    m_keepsake.sprite = Keepsake(owner);
                    if (m_theme != owner.FavoriteFurniture)
                    {
                        m_theme = owner.FavoriteFurniture;
                        ReleaseFloor();
                        m_floorArt = Paint(m_art, m_area.Ground, m_theme);
                        m_floor.sprite = m_floorArt;
                    }
                }

                FurnitureInteractable target = m_area.Target as FurnitureInteractable;
                if (target == null)
                {
                    m_hint.gameObject.SetActive(false);
                }
                for (int i = 0; i < m_area.Sites.Count; i++)
                {
                    FurnitureInteractable site = m_area.Sites[i];
                    FurnitureData item = site.Item;
                    string shown = site == target && site == m_area.Inspecting ? m_area.PreviewId : null;
                    bool preview = shown != null && shown != item?.Id;
                    Sprite sprite = preview ? m_icons[shown] : item == null ? null : m_icons[item.Id];
                    int n = site.Index;
                    if (m_items[n].sprite != sprite)
                    {
                        m_items[n].sprite = sprite;
                    }
                    m_items[n].color = preview ? new Color(1f, 1f, 1f, 0.72f) : Color.white;
                    m_marks[n].enabled = site == target || (item == null && m_area.Inspecting != null);
                    m_marks[n].color = site == target ? k_SparkGold : Color.white;
                    if (site == target)
                    {
                        float top = sprite == null ? 0.7f : sprite.bounds.size.y;
                        m_hint.transform.localPosition = new Vector3(site.Position.X, site.Position.Y + top + 0.32f, 0f);
                        string key = preview ? "item_" + shown : item == null ? "room_spot" : "item_" + item.Id;
                        m_hint.Show(m_area.Tables.Text(key), true);
                    }
                }

                if (owner.OnStage)
                {
                    m_host.enabled = m_shadow.enabled = m_can.enabled = false;
                    m_name.Show(null, false);
                    m_wasHome = false;
                    return;
                }
                bool resting = m_area.IsResting;
                m_host.enabled = m_shadow.enabled = resting;
                if (resting)
                {
                    DailyLife(m_area.FavoritePlaced);
                }
                else
                {
                    m_wasHome = false;
                    m_happy = false;
                    m_can.enabled = false;
                    m_name.Show(m_area.Tables.Text(owner.IsShopping ? "v_out" : "room_work"), true);
                }
            }

            // 집 안의 생활 동작은 가구나 플레이어의 충돌 지도를 바꾸지 않는다.
            private static readonly Vector3 k_Home = new Vector3(0f, -2.55f, 0f);
            private Sprite[] m_down;
            private Sprite[] m_up;
            private Sprite[] m_side;
            private Sprite[] m_look;
            private Vector3 m_feet;
            private FurnitureInteractable m_visit;
            private string m_activity;
            private float m_arrived;
            private float m_nextWalk;
            private float m_greetAt;
            private bool m_returning;
            private bool m_wasHome;
            private int m_round;

            private void Welcome(Resident owner)
            {
                m_down = m_art.m_frames.Get(owner.Look.MoveSheet);
                m_up = m_art.m_frames.Get(owner.Look.BackMoveSheet);
                m_side = m_art.m_frames.Get(owner.Look.SideMoveSheet);
                m_look = m_art.m_frames.Get(owner.Look.SideIdleSheet);
                m_greetAt = Time.time + 1.55f;
                m_wasHome = false;
                m_round = 0;
            }

            private void ChooseActivity()
            {
                FurnitureInteractable first = null;
                FurnitureInteractable favorite = null;
                foreach (FurnitureInteractable site in m_area.Sites)
                {
                    string id = site.Item?.Id;
                    if (id == m_owner.FavoriteFurniture)
                    {
                        favorite = site;
                    }
                    if (first == null && (id == "flower" || id == "pot" || id == "wood" || id == "iron"))
                    {
                        first = site;
                    }
                }
                m_visit = m_round++ % 2 == 0 ? favorite ?? first : first ?? favorite;
                m_activity = m_visit?.Item?.Id;
                m_arrived = 0f;
                m_nextWalk = Time.time + 4f;
            }

            private void DailyLife(bool happy)
            {
                if (!m_wasHome)
                {
                    m_feet = k_Home;
                    m_visit = null;
                    m_returning = false;
                    m_nextWalk = Time.time + 4.2f;
                    m_wasHome = true;
                }

                bool react = happy && !m_happy;
                if (react)
                {
                    m_since = Mathf.Max(m_greetAt, Time.time);
                    m_nextWalk = m_since + 2.2f;
                }
                m_happy = happy;
                float t = happy ? Time.time - m_since : 4f;
                if (t >= 0f && t < Time.deltaTime + 0.001f && happy)
                {
                    m_name.Bounce();
                }
                if (m_visit != null && (m_visit.Item?.Id != m_activity || m_area.Inspecting == m_visit
                    || m_arrived > 0f && Time.time - m_arrived > 3.8f || react))
                {
                    m_returning = true;
                    m_visit = null;
                }
                if (m_visit == null && !m_returning && m_area.Inspecting == null && Time.time >= m_nextWalk)
                {
                    ChooseActivity();
                }
                bool chair = m_activity == "iron" || m_activity == "wood";
                bool plant = m_activity == "pot" || m_activity == "flower";
                Vector3 goal = k_Home;
                if (m_visit != null)
                {
                    float x = m_visit.Position.X;
                    goal = new Vector3(chair ? x : x - Mathf.Sign(x) * 0.92f,
                        m_visit.Position.Y + (chair ? 0.12f : -0.1f), 0f);
                }

                // 먼저 중앙 통로로 나왔다가 가구 앞으로 꺾는다.
                Vector3 next = goal;
                if (m_returning && Mathf.Abs(m_feet.x) > 0.001f)
                {
                    next = new Vector3(0f, m_feet.y, 0f);
                }
                else if (!m_returning && Mathf.Abs(goal.y - m_feet.y) > 0.001f)
                {
                    next = new Vector3(0f, goal.y, 0f);
                }
                Vector3 before = m_feet;
                if (t >= 2f)
                {
                    m_feet = Vector3.MoveTowards(m_feet, next, 1.8f * Time.deltaTime);
                }
                if (m_returning && m_feet == k_Home)
                {
                    m_returning = false;
                    m_nextWalk = Time.time + 3.2f;
                }
                bool arrived = m_visit != null && m_feet == goal;
                if (arrived && m_arrived == 0f)
                {
                    m_arrived = Time.time;
                }
                Vector3 movement = m_feet - before;
                bool walking = movement.sqrMagnitude > 0.00001f;
                bool turn = arrived && !chair;
                m_host.flipX = walking ? movement.x < 0f : turn && goal.x < 0f;
                Sprite[] frames = walking ? (movement.x != 0f ? m_side : movement.y > 0f ? m_up : m_down)
                    : turn ? m_look : t >= 0f && t * 16f < m_fidget.Length ? m_fidget
                    : Time.time % 4f < 1.3f ? m_blink : m_idle;
                int frame = frames == m_fidget ? (int)(t * 16f) : (int)(Time.time * (walking ? 13f : 4f));
                m_host.sprite = frames[frame % frames.Length];
                float hop = t >= 0f && t < 0.4f ? Mathf.Sin(t * Mathf.PI / 0.4f) * 0.2f : 0f;
                m_host.sortingOrder = arrived && chair ? 1 : 0;
                m_host.transform.localPosition = m_feet + Vector3.up * hop;
                m_shadow.transform.localPosition = m_feet + Vector3.up * 0.05f;
                m_shadow.enabled = !(arrived && chair);
                m_can.enabled = turn && plant && Time.time - m_arrived < 2.8f;
                if (m_can.enabled)
                {
                    float side = Mathf.Sign(goal.x);
                    m_can.flipX = side < 0f;
                    m_can.transform.localPosition = m_feet + new Vector3(side * 0.52f, 0.38f + 0.05f * Mathf.Sin(Time.time * 5f), 0f);
                }
                m_name.Show(t >= 0f && t < 2f ? m_reaction : m_title, true);
            }

            private static Sprite EmptyMark()
            {
                Color32[] pixels = new Color32[56 * 24];
                for (int y = 0; y < 24; y++)
                {
                    for (int x = 0; x < 56; x++)
                    {
                        int dx = Mathf.Min(x, 55 - x);
                        int dy = Mathf.Min(y, 23 - y);
                        bool border = dx < 2 && dy % 6 < 4 || dy < 2 && dx % 6 < 4;
                        bool plus = dx >= 22 && dy >= 11 || dx >= 27 && dy >= 6;
                        pixels[y * 56 + x] = border || plus ? new Color32(255, 244, 212, 255)
                            : new Color32(87, 49, 36, 90);
                    }
                }
                return BurrowPainter.ToSprite(pixels, 56, 24);
            }

            private void ReleaseFloor()
            {
                if (m_floorArt != null)
                {
                    Destroy(m_floorArt.texture);
                    Destroy(m_floorArt);
                }
            }

            public static (Color32 wall, Color32 rug) Palette(string theme)
            {
                switch (theme)
                {
                    case "pot": return (new Color32(146, 150, 107, 255), new Color32(80, 125, 104, 255));
                    case "wood": return (new Color32(161, 125, 105, 255), new Color32(82, 111, 136, 255));
                    case "iron": return (new Color32(166, 138, 145, 255), new Color32(137, 94, 121, 255));
                    case "flower": return (new Color32(189, 137, 85, 255), new Color32(169, 102, 50, 255));
                    case "globe": return (new Color32(119, 147, 152, 255), new Color32(66, 106, 121, 255));
                    default: return (new Color32(182, 123, 82, 255), new Color32(181, 83, 65, 255));
                }
            }

            private static Sprite Paint(PlazaView art, BurrowShape.Result shape, string theme)
            {
                (Color32 wall, Color32 rug) = Palette(theme);
                var tiles = new BurrowPainter.Textures(art.m_floorTile, art.m_wallTile, art.m_wallFace);
                Color32[] pixels = BurrowPainter.Pixels(shape, tiles);
                for (int y = 0; y < shape.Height; y++)
                {
                    for (int x = 0; x < shape.Width; x++)
                    {
                        if (!shape.Mask[x, y])
                        {
                            continue;
                        }
                        int u = x + shape.OriginX;
                        int v = y + shape.OriginY - BurrowShape.k_EntranceFloorTop;
                        int row = shape.WallRow[x, y];
                        int i = (shape.Height - y - 1) * shape.Width + x;
                        pixels[i] = RoomPixel(u, v, row, wall, rug);
                    }
                }
                return BurrowPainter.ToSprite(pixels, shape.Width, shape.Height);
            }

            private static Color32 RoomPixel(int u, int v, int row, Color32 wall, Color32 rug)
            {
                int a = Mathf.Abs(Mathf.Abs(u) - 68);
                int b = Mathf.Abs(row - 20);

                // 창틀, 유리, 커튼, 창턱
                if (row > 0 && a <= 25 && b <= 17)
                {
                    if (row >= 34)
                    {
                        return row == 34 ? new Color32(232, 174, 116, 255)
                            : row <= 36 ? new Color32(146, 85, 55, 255)
                            : new Color32(88, 49, 38, 255);
                    }
                    if (a <= 22 && b <= 15)
                    {
                        Color32 glass = row < 20
                            ? new Color32(255, 244, 209, 255)
                            : new Color32(255, 214, 150, 255);
                        if (a >= 20 || b >= 13)
                        {
                            glass = new Color32(93, 53, 41, 255);
                        }
                        else if (a <= 1 || b <= 1)
                        {
                            glass = new Color32(167, 101, 65, 255);
                        }
                        else if (a >= 13 + (12 - b) / 3)
                        {
                            glass = a % 4 == 0
                                ? new Color32(213, 151, 118, 255)
                                : new Color32(253, 218, 175, 255);
                        }
                        return glass;
                    }
                }

                if (row > 0)
                {
                    int tint = row % 10 == 0 ? -32 : row % 10 == 1 ? 12 : 0;
                    return new Color32((byte)(wall.r + tint), (byte)(wall.g + tint), (byte)(wall.b + tint), 255);
                }
                return Floor(u, v, row, rug);
            }

            private static Color32 Floor(int u, int v, int row, Color32 rug)
            {
                // 중앙 직조 러그, 술과 마름모 무늬
                int rx = Mathf.Abs(u);
                int ry = Mathf.Abs(v - 175);
                if (row == 0 && rx <= 29 && ry <= 62)
                {
                    if (ry <= 58)
                    {
                        int edge = Mathf.Min(29 - rx, 58 - ry);
                        int diamond = rx + Mathf.Abs((ry + 16) % 32 - 16);
                        if (edge == 0)
                        {
                            rug = new Color32(111, 58, 47, 255);
                        }
                        else if (edge == 2 || edge == 5)
                        {
                            rug = new Color32(245, 198, 139, 255);
                        }
                        else if (edge == 3 && (rx + ry) % 4 < 2)
                        {
                            rug = new Color32(133, 65, 53, 255);
                        }
                        else if (edge > 6)
                        {
                            if (diamond == 11 || diamond == 12 || diamond <= 3)
                            {
                                rug = new Color32(248, 207, 155, 255);
                            }
                            else if (diamond == 9 || diamond == 14)
                            {
                                rug = new Color32(136, 64, 54, 255);
                            }
                            else if ((rx + ry * 3) % 11 == 0)
                            {
                                rug = new Color32((byte)(rug.r + 12), (byte)(rug.g + 11), (byte)(rug.b + 7), 255);
                            }
                        }
                        return rug;
                    }
                    if (rx < 28 && rx % 4 < 2)
                    {
                        return new Color32(239, 195, 143, 255);
                    }
                }

                return Board(u, v, row);
            }

            private static Color32 Board(int u, int v, int row)
            {
                // 원목 판자와 짧은 나뭇결
                int line = row > 0 ? row % 10 : v % 14;
                int board = u + 256 + v / 14 * 29;
                int along = board % 64;
                int seed = board / 64 + v / 14;
                int tone = row > 0 ? -45 : seed % 3 * 5;
                if (line == 0 || row == 0 && along == 0)
                {
                    tone -= 32;
                }
                else if (line == 1)
                {
                    tone += 14;
                }
                else if (row == 0)
                {
                    int grain = (along + seed * 13) % 64;
                    if ((line == 5 && grain >= 9 && grain <= 23)
                        || (line == 9 && grain >= 36 && grain <= 46))
                    {
                        tone -= 10;
                    }
                    if (line == 6 && grain >= 13 && grain <= 19)
                    {
                        tone += 7;
                    }
                    if (v < 5)
                    {
                        tone -= (5 - v) * 3;
                    }
                }
                return new Color32((byte)(218 + tone),
                    (byte)(154 + tone), (byte)(105 + tone), 255);
            }

            public void SetEditing(bool editing) { }
            public void SetHeld(IPlaced held) { }
            public void ShowGhost(IPlacedKind kind, System.Numerics.Vector2 at, bool ok) { }
            public void HideGhost() { }
        }
    }
}
