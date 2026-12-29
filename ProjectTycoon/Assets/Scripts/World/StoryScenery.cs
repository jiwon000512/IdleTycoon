using System;
using System.Collections.Generic;
using GameKit.Events;
using UnityEngine;
using ZooTycoon.Core;
using static ZooTycoon.Core.NeighborStories;
using Point = System.Numerics.Vector2;

namespace ZooTycoon.World
{
    // 부탁의 흔적은 통행·시설 칸과 독립된 장식이다. 현재 층만 그리고 같은 그림을 재사용한다.
    public sealed class StoryScenery : MonoBehaviour
    {
        private const string k_Bird = "Sprites/Stories/sparrow";
        private const string k_Lamp = "Sprites/Decor/lamp_globe";
        private const string k_Ripple = "Sprites/Landings/ripple";
        private const string k_Note = "Sprites/Stories/paper";
        private const string k_Bag = "Sprites/Stories/bread_bag";
        private const string k_Plank = "Sprites/Stories/plank";
        private readonly List<SpriteRenderer> m_slots = new List<SpriteRenderer>();
        private readonly Dictionary<string, Sprite> m_sprites = new Dictionary<string, Sprite>();
        private Mall m_mall;
        private WorldManager m_world;
        private NeighborStories m_stories;
        private Point m_origin;
        private int m_used;
        private float m_stock;
        private float m_return;
        private float m_unpack;
        private Resident m_newcomer;
        private IDisposable m_baked;
        private IDisposable m_changed;
        private bool m_atLake;
        public bool Editing { get; set; }

        public void Initialize(Mall mall, WorldManager world, EventBus bus)
        {
            m_mall = mall;
            m_world = world;
            m_stories = mall.Stories;
            m_stories.Welcomed += Welcome;
            m_baked = bus.Subscribe<Events.Stocked>(_ => m_stock = 1.4f);
            m_changed = bus.Subscribe<Events.AreaChanged>(e =>
            {
                if (m_atLake && e.Active == mall.Plaza) m_return = 3f;
                m_atLake = e.Active == mall.Fishing;
                m_newcomer = null;
            });
        }

        private void OnDestroy()
        {
            if (m_stories != null) m_stories.Welcomed -= Welcome;
            m_baked?.Dispose();
            m_changed?.Dispose();
        }

        private void Welcome(Resident r)
        {
            m_newcomer = r;
            m_unpack = 2.6f;
        }

        private void Draw(string path, Point at, float height, int order = 4, float alpha = 1f, bool flip = false)
        {
            if (!m_sprites.TryGetValue(path, out Sprite sprite))
            {
                sprite = Resources.Load<Sprite>(path);
                m_sprites.Add(path, sprite);
            }
            if (sprite == null) return;
            if (m_used == m_slots.Count)
            {
                var item = new GameObject("Story prop");
                item.transform.SetParent(transform, false);
                m_slots.Add(item.AddComponent<SpriteRenderer>());
            }
            SpriteRenderer art = m_slots[m_used++];
            art.enabled = true;
            art.sprite = sprite;
            art.sortingOrder = order;
            art.color = new Color(1f, 1f, 1f, alpha);
            art.flipX = flip;
            float scale = height / sprite.bounds.size.y;
            Vector3 center = sprite.bounds.center * scale;
            art.transform.localScale = Vector3.one * scale;
            art.transform.position = new Vector3(m_origin.X + at.X - center.x, m_origin.Y + at.Y - center.y, 0f);
        }

        private bool Done(string id) => m_mall.Village.Find(id)?.Story == StoryStage.Done;
        private static float Bob => Mathf.Sin(Time.time * 4f) * 0.055f;
        private void LateUpdate()
        {
            m_used = 0;
            m_stock = Mathf.Max(0f, m_stock - Time.deltaTime);
            m_return = Mathf.Max(0f, m_return - Time.deltaTime);
            m_unpack = Mathf.Max(0f, m_unpack - Time.deltaTime);
            if (!Editing && (m_mall.Village.Count > 0 || m_stories.Open))
            {
                WombatArea area = m_mall.Active;
                m_origin = m_world.OriginOf(area);
                if (area is VillageArea street) Street(street);
                else if (area == m_mall.Bakery) Bakery();
                else if (area == m_mall.Plaza) Plaza();
                Resident tracked = m_stories.Tracked;
                if (tracked != null && m_stories.Here(tracked) && !m_stories.NeedsShelf(tracked) && tracked.Story != StoryStage.Waiting
                    && (area != m_mall.Fishing || m_mall.Fishing.Phase == FishingPhase.Idle))
                    Draw(k_Note, m_stories.Point(tracked) + new Point(0, 1.38f + Bob), 0.43f, 4300);
                if (area == m_mall.Fishing && (tracked?.Id == k_Mist || Done(k_Mist)))
                {
                    Point water = m_mall.Fishing.Layout.Deep(m_stories.ReedBank, (float)m_mall.Fishing.Config.BobberIn);
                    Draw(k_Ripple, water, 0.33f, -1, 0.8f);
                    Draw(k_Lamp, water, 0.4f + Bob, -2, 0.54f);
                }
            }
            for (int i = m_used; i < m_slots.Count; i++) m_slots[i].enabled = false;
        }

        private void Street(VillageArea street)
        {
            float beat = Time.time % 7f;
            Resident dew = m_mall.Village.Find(k_Dew);
            bool blink = dew?.Story == StoryStage.Done && !dew.IsWorking && !dew.IsShopping
                && (beat < 0.2f || (beat > 0.42f && beat < 0.62f)) && m_stories.Home(dew)?.Area == street;
            for (int i = 0; i < street.Sites.Count; i++)
            {
                HomeInteractable site = street.Sites[i];
                Resident r = site.Owner;
                if (r == null) continue;
                Point door = site.Position;
                float side = Mathf.Sign(door.X);
                if (m_stories.Available(r) && r.Story != StoryStage.Done)
                    Draw(k_Note, door + new Point(side * 0.64f, 1.34f + Bob), 0.34f, 4000);
                if (m_newcomer == r && m_unpack > 0f)
                {
                    Point person = door + new Point(-side * 0.54f, -0.91f);
                    if (Point.Distance(m_mall.Wombat.Mover.Position, door) > 2f) m_newcomer = null;
                    Draw(Prop(r), person + new Point(0.3f, 0.08f + 0.2f * Mathf.Abs(Mathf.Sin(m_unpack * 5f))), 0.39f, 4001);
                }
                if (blink) Draw(k_Lamp, door + new Point(-side * 0.66f, 1.37f), 0.48f, 4001);
                if (r.Story != StoryStage.Done) continue;
                if (r.Id == k_Moss)
                {
                    Point cup = door + new Point(side * 0.8f, 0.93f);
                    Draw("Sprites/Interiors/teapot", cup, 0.4f, 4000);
                    Draw("Sprites/Items/strawberry", cup + new Point(0.02f, 0.14f), 0.27f, 4001);
                }
                if (r.Id == k_Acorn)
                {
                    bool close = Point.Distance(door, m_mall.Wombat.Mover.Position) < 1.75f;
                    for (int j = 0; j < 3; j++)
                        Draw(k_Bird, door + new Point(side * (0.39f * j + (close ? 0.43f : 0f)), 1.86f + 0.08f * Mathf.Max(0f, Mathf.Sin(Time.time * 5f + j))), 0.35f, 4002, 1f, j == 1);
                }
            }
        }

        private static string Prop(Resident r) => r.Id switch
        {
            k_Cloud => k_Bag,
            k_Moss => "Sprites/Decor/plant_pot",
            k_Pebble => k_Plank,
            k_Dew => "Sprites/Interiors/teapot",
            k_Acorn => "Sprites/Stories/farm_prop_sack",
            _ => "Sprites/Stories/bank_bucket"
        };

        private void Bakery()
        {
            BakeryArea shop = m_mall.Bakery;
            if (m_stories.Bread != null && shop.Counters.Count > 0)
            {
                Point bag = shop.Counters[0].Position + new Point(0.58f, 0.17f + Mathf.Abs(Bob) * m_stock * 3f);
                Draw(k_Bag, bag, 0.48f, 4100);
                Draw(m_stories.Bread == "b02" ? "Sprites/Shop/Breads/b02" : "Sprites/Shop/Breads/b01", bag, 0.26f, 4101);
            }
            if (!Done(k_Pebble) || shop.Shelves.Count == 0) return;
            Point step = m_stories.Shelf.Position + new Point(-0.48f, -0.12f);
            Draw(k_Plank, step, 0.24f, 12);
            float visit = Time.time % 14f;
            if (visit < 4f)
                Draw("Sprites/Visitors/Rabbit/Rabbit", step + new Point(0, 0.48f + Bob), 0.78f, 13, Mathf.Clamp01(Mathf.Min(visit, 4f - visit) * 4f));
        }

        private void Plaza()
        {
            if (m_stories.InvitationPending)
            {
                Point door = m_stories.InvitationPoint;
                Resident dew = m_stories.Dew;
                if (!dew.IsWorking && !dew.IsShopping)
                    Draw(dew.Look.Sprite, door + new Point(0f, 0.49f), 0.98f, 12, flip: true);
                Draw(k_Bag, door + new Point(0f, 1.37f + Bob), 0.45f, 4300);
            }
            else if (m_stories.DewInvited)
            {
                // 장을 보거나 쉬러 나온 두 친구가 빵집 앞을 지날 때 같은 봉투로 인사한다.
                var visitors = m_mall.Plaza.Visitors;
                for (int i = 0; i < visitors.Count; i++)
                {
                    PlazaVisitor guest = visitors[i];
                    Resident friend = guest.Resident ?? guest.Clerk?.Resident;
                    if (friend != m_stories.Cloud && friend != m_stories.Dew) continue;
                    if (Point.Distance(guest.Position, m_mall.Plaza.BakeryDoor.Floor) > m_mall.Village.Config.StoryRange) continue;
                    Draw(k_Bag, guest.Position + new Point(0.38f, 1.3f + Bob), 0.36f, 4300);
                }
            }
            if (m_stories.SupperReady && !m_stories.SupperSeen)
            {
                Draw("Sprites/Interiors/dining_table", m_stories.Table, 0.95f, 10);
                Draw(k_Note, m_stories.Table + new Point(0f, 1.05f + Bob), 0.43f, 4300);
            }
            Resident acorn = m_mall.Village.Find(k_Acorn);
            if (acorn?.Story == StoryStage.Waiting)
            {
                Point spot = m_stories.Point(acorn);
                Draw("Sprites/Items/wheat", spot, 0.24f, 7);
                Draw(k_Bird, spot + new Point(0.63f, 0.2f + Bob), 0.38f, 8);
            }
            if (!Done(k_Mist)) return;
            Point lamp = m_stories.Lantern;
            Draw(k_Lamp, lamp + new Point(0f, 0.51f), 1.04f, 3);
            Point reflection = lamp + new Point(1.0f, -0.18f);
            Draw(k_Ripple, reflection, 0.4f, 0, 0.8f);
            float split = Mathf.Sin(m_return * Mathf.PI / 3f) * 0.32f;
            Draw(k_Lamp, reflection + new Point(0, split), 0.49f + Bob, -1, 0.58f);
            if (split > 0.05f) Draw(k_Lamp, reflection - new Point(0, split), 0.46f - Bob, -1, 0.5f);
        }
    }
}
