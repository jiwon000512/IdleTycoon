using System;
using System.Collections.Generic;
using GameKit.Events;
using GameKit.Audio;
using GameKit.Tables;
using UnityEngine;
using ZooTycoon.Core;
using static ZooTycoon.Core.NeighborStories;
using Point = System.Numerics.Vector2;

namespace ZooTycoon.World
{
    // 부탁의 흔적은 통행·시설 칸과 독립된 장식이다. 현재 층만 그리고 같은 그림을 재사용한다.
    public sealed partial class StoryScenery : MonoBehaviour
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

        private void Draw(string path, Point at, float height, int order = 4, float alpha = 1f, bool flip = false, Color? tint = null, float maxWidth = float.PositiveInfinity)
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
            art.color = tint ?? new Color(1f, 1f, 1f, alpha);
            art.flipX = flip;
            float scale = Mathf.Min(height / sprite.bounds.size.y, maxWidth / sprite.bounds.size.x);
            Vector3 center = sprite.bounds.center * scale;
            art.transform.localScale = Vector3.one * scale;
            art.transform.localRotation = Quaternion.identity;
            art.transform.position = new Vector3(m_origin.X + at.X - center.x, m_origin.Y + at.Y - center.y, 0f);
        }

        private bool Done(string id) => m_mall.Village.Find(id)?.Story == StoryStage.Done;
        private static float Bob => Mathf.Sin(Time.time * 4f) * 0.055f;
        private sealed class CastMember
        {
            private StoryActor m_actor;
            private VisitorView m_view;

            public void Sync(StoryScenery scenery, StoryActor actor)
            {
                if (actor == m_actor) return;
                if (m_view != null)
                {
                    m_view.gameObject.SetActive(false);
                    Destroy(m_view.gameObject);
                }
                m_actor = actor;
                if (actor == null) return;
                m_view = Instantiate(scenery.m_world.StoryPrefab, scenery.m_stage);
                m_view.name = "Story_" + (actor.Resident?.Id ?? "guest");
                m_view.BindStory(scenery.m_mall, actor);
                m_view.Initialize(actor, scenery.m_world.Frames, scenery.m_stage);
            }
        }

        private readonly CastMember m_cloud = new CastMember();
        private readonly CastMember m_dew = new CastMember();
        private readonly CastMember m_guest = new CastMember();
        private Transform m_stage;
        private StoryBeat m_lastBeat;
        private int m_lastKnock;
        private int m_lastReply;

        private readonly CastMember m_neighbor = new CastMember();
        private readonly List<CastMember> m_guests = new List<CastMember>();
        private int m_dinnerTaps;

        private void Neighbors(StoryScene scene)
        {
            m_neighbor.Sync(this, scene.Neighbor);
            while (m_guests.Count < scene.Guests.Count) m_guests.Add(new CastMember());
            for (int i = 0; i < m_guests.Count; i++)
                m_guests[i].Sync(this, i < scene.Guests.Count ? scene.Guests[i] : null);
            if (scene.Helping) ShowRequest(scene);
            if (scene.AtSupper) ShowSupper(scene);
            else m_dinnerTaps = 0;
        }

        private void ShowRequest(StoryScene scene)
        {
            var friend = scene.Neighbor.Resident;
            Point at = scene.RequestPoint;
            bool first = scene.RequestStage == StoryStage.First;
            float bounce = Mathf.Sin(Mathf.PI * Mathf.Clamp01((float)scene.SinceTap * 4f));
            switch (friend.Id)
            {
                case k_Acorn:
                    int count = first ? m_stories.Actions(friend) - scene.Progress : 1;
                    for (int i = 0; i < count; i++)
                        Draw("Sprites/Items/wheat", at + new Point((i - (count - 1) * 0.5f) * 0.31f, Bob), 0.29f, 4100);
                    if (first && scene.Progress > 0) Draw(k_Bird, at + new Point(-0.54f, 0.17f + Bob), 0.36f, 4101);
                    break;
                case k_Dew:
                    Draw("Sprites/Stories/bowl", at + new Point(-0.23f, 0f), 0.26f, 4100, first || scene.Progress > 0 ? 1f : 0.5f);
                    Draw("Sprites/Stories/bowl", at + new Point(0.23f, 0.13f * bounce), 0.26f, 4100, scene.Beat == StoryBeat.Response ? 1f : 0.5f);
                    break;
                case k_Moss:
                    Draw("Sprites/Decor/plant_pot", at, 0.49f, 4100);
                    if (first) Draw("Sprites/Interiors/watering_can", at + new Point(0.36f, 0.25f + Bob), 0.41f, 4101);
                    break;
                case k_Mist:
                    if (scene.ChoosingLight) Draw(k_Ripple, scene.Reflection, 0.3f + Bob, 4100);
                    Draw(k_Lamp, at + Point.UnitY * Bob, 0.51f, 4100);
                    break;
                case k_Pebble:
                    Draw(k_Plank, at + Point.UnitY * Bob, 0.25f, 4100);
                    break;
            }
        }

        private void ShowSupper(StoryScene scene)
        {
            Point table = m_stories.Table;
            StoryBeat beat = scene.Beat;
            foreach (StoryActor guest in scene.Guests)
            {
                if (!guest.Moving) continue;
                Point item = guest.Position + new Point(guest.Position.X < table.X ? 0.32f : -0.32f, 0.38f + Bob);
                Draw(guest.Resident.Id == k_Dew ? "Sprites/Stories/bowl" : Prop(guest.Resident), item, 0.32f, 4100);
            }
            Draw("Sprites/Interiors/dining_table", table + Point.UnitY * 0.66f, 0.88f, 5);
            if (beat == StoryBeat.Gathering && scene.Progress == 0) return;
            if (beat == StoryBeat.Gathering)
            {
                int tap = 1 + (int)(scene.Elapsed / m_mall.Village.Config.KnockGap);
                if (tap > m_dinnerTaps && tap <= m_mall.Village.Config.Knocks)
                {
                    SoundManager.Instance.Play(tap == 1 ? SoundTable.k_DrawTap0 : SoundTable.k_DrawTap1);
                    m_dinnerTaps = tap;
                }
            }
            Draw("Sprites/Stories/bowl", table + new Point(-0.35f, 0.78f + Bob), 0.22f, 4100);
            Draw(k_Lamp, table + new Point(0.35f, 0.86f), 0.45f, 4100);
            if (beat == StoryBeat.Gathering) return;
            float push = beat == StoryBeat.Bench ? Mathf.SmoothStep(0.74f, 0f, (float)scene.Elapsed * 1.7f) : 0f;
            Draw("Sprites/Stories/stool", scene.SupperSeat - Point.UnitX * push, 0.36f, -1);
            Draw(k_Bird, scene.SupperSeat + new Point(0.67f, -0.28f + Bob), 0.31f, 4100);
            if (beat == StoryBeat.Bench) return;
            float pass = beat == StoryBeat.Bag ? Mathf.SmoothStep(-0.67f, 0f, (float)scene.Elapsed * 1.8f) : 0f;
            Point itemAt = scene.SupperPoint + Point.UnitX * pass;
            if (beat == StoryBeat.Bag) Draw(k_Bag, itemAt, 0.46f, 4100);
            if (beat != StoryBeat.Cheers)
                Draw("Sprites/Shop/Breads/" + m_stories.Bread, itemAt, beat == StoryBeat.Bag ? 0.22f : 0.4f, 4101);
            if (beat == StoryBeat.Bite) Draw("Sprites/Items/strawberry", itemAt + new Point(0.08f, 0.18f + Bob), 0.2f, 4102);
        }

        private void Perform()
        {
            StoryScene scene = m_mall.Scene;
            StoryBeat beat = scene.Beat;
            if (beat == StoryBeat.None && m_lastBeat == beat && m_mall.Chapter.Companion == null && m_mall.Chapter.Partner == null)
            {
                m_companion.Sync(this, null);
                m_partner.Sync(this, null);
                return;
            }
            if (m_stage == null)
            {
                m_stage = new GameObject("StoryActors").transform;
                m_stage.SetParent(transform, false);
            }
            m_stage.position = new Vector3(m_origin.X, m_origin.Y, 0f);
            m_cloud.Sync(this, scene.Cloud);
            m_dew.Sync(this, scene.Dew);
            m_guest.Sync(this, scene.Guest);
            m_companion.Sync(this, Editing ? null : m_mall.Chapter.Companion);
            m_partner.Sync(this, Editing ? null : m_mall.Chapter.Partner);
            Neighbors(scene);

            if (beat != m_lastBeat)
            {
                if (beat == StoryBeat.Wave)
                    m_world.StoryHero.GetComponent<WombatView>().Wave();
                if (beat == StoryBeat.Sunlit)
                    m_world.StoryFocus(beat, scene.Target);
                if (beat == StoryBeat.Offer)
                    m_world.StoryFocus(beat, (scene.Dew.Position + scene.Cloud.Position) * 0.5f);
                m_lastBeat = beat;
            }

            if (scene.Outside)
            {
                Point from = scene.Cloud.Position + new Point(0.32f, 0.41f);
                Point to = scene.Dew.Position + new Point(-0.34f, 0.41f);
                float t = beat == StoryBeat.Received ? 1f : beat == StoryBeat.Offer
                    ? Mathf.SmoothStep(0f, 1f, (float)(scene.Elapsed / m_mall.Village.Config.LineSeconds)) : 0f;
                Point bag = Point.Lerp(from, to, t) + Point.UnitY * (Bob + Mathf.Sin(t * Mathf.PI) * 0.15f);
                Draw(k_Bag, bag, 0.43f, 4100);
                Draw("Sprites/Shop/Breads/" + m_stories.Bread, bag, 0.23f, 4101);
            }

            int knock = beat == StoryBeat.Reply ? m_mall.Village.Config.Knocks : scene.Dining ? m_mall.Restaurant.Knocks : 0;
            if (knock > m_lastKnock || scene.ReplyCount > m_lastReply)
            {
                int index = scene.ReplyCount > 0 ? scene.ReplyCount : knock;
                SoundManager.Instance.Play(index == 1 ? SoundTable.k_DrawTap0 : SoundTable.k_DrawTap1);
                if (scene.ReplyCount == 1) m_world.StoryFocus(beat, scene.Kitchen);
            }
            m_lastKnock = knock;
            m_lastReply = scene.ReplyCount;
            if (!scene.Dining) return;
            bool closed = beat >= StoryBeat.Chair;
            float kick = scene.ReplyCount == 0 ? 0f :
                Mathf.Sin(Mathf.PI * (float)((scene.Elapsed - m_mall.Village.Config.ReplyDelay) / m_mall.Village.Config.KnockGap % 1d));
            Draw(closed ? k_Plank : "Sprites/Waymarks/restaurant", scene.Sign + new Point(-0.36f, 1.46f + Bob), closed ? 0.25f : 0.48f, 1);
            Draw("Sprites/Interiors/restaurant_noren", scene.Kitchen + new Point(0f, 1.18f + kick * 0.13f), 0.53f, 1);
            if (!closed) return;
            Point table = scene.Table;
            if (scene.FoldingTable)
                Draw("Sprites/Interiors/dining_table", table + Point.UnitY * 0.44f, 0.91f, 6);
            float pull = beat == StoryBeat.Chair ? Mathf.Clamp01((float)scene.Elapsed * 2f) : 1f;
            Draw("Sprites/Stories/stool", scene.Seat + new Point(0.25f * (1f - pull), -0.02f), 0.36f, -1);
            Draw("Sprites/Stories/stool", table + new Point(0.86f, 0.08f), 0.36f, -1);
            float bounce = knock == 0 ? 0f : Mathf.Sin(Mathf.PI * Mathf.Clamp01((float)scene.SinceTap * 4f));
            // 이슬이 앉은 쪽에서 내 그릇을 밀어 준다. 소리를 꺼도 주방이 답할 때 반대편 그릇이 두 번 뛴다.
            float slide = beat == StoryBeat.Chair ? 1f : beat == StoryBeat.Knock && knock == 0
                ? Mathf.SmoothStep(1f, 0f, (float)scene.Elapsed * 2.8f) : 0f;
            Draw("Sprites/Stories/bowl", scene.Bowl + new Point(0.28f * slide, 0.11f * bounce - 0.12f * slide), 0.25f, 4110);
            Draw("Sprites/Stories/bowl", table + new Point(0.28f, 0.65f + 0.14f * kick), 0.25f, 4110);
            if (beat == StoryBeat.Shared)
            {
                float give = Mathf.SmoothStep(1f, 0f, (float)scene.Elapsed * 2.5f);
                Draw("Sprites/Stories/bowl", table + new Point(0.4f * give, 0.85f - 0.06f * give), 0.24f, 4111);
            }
            if (beat == StoryBeat.Chair && Point.Distance(scene.Seat, m_mall.Wombat.Mover.Position) > 0.95f)
                Draw(k_Ripple, scene.Seat + new Point(0f, -0.12f), 0.31f + Bob, -2, 0.82f);
        }

        private void LateUpdate()
        {
            m_used = 0;
            m_stock = Mathf.Max(0f, m_stock - Time.deltaTime);
            m_return = Mathf.Max(0f, m_return - Time.deltaTime);
            m_unpack = Mathf.Max(0f, m_unpack - Time.deltaTime);
            m_origin = m_world.OriginOf(m_mall.Active);
            Perform();
            if (!Editing) ShowMill(m_mall.Chapter);
            if (!Editing && (m_mall.Village.Count > 0 || m_stories.Open || m_mall.Scene.Dining))
            {
                WombatArea area = m_mall.Active;
                if (area is VillageArea street) Street(street);
                else if (area == m_mall.Bakery) Bakery();
                else if (area == m_mall.Plaza) Plaza();
                if (m_mall.Village.SaplingsShared) Cafe(m_mall.Scene);
                Resident tracked = m_stories.Tracked;
                if (!m_mall.Scene.Helping && tracked != null && tracked != m_stories.Cloud && m_stories.Here(tracked) && !m_stories.NeedsShelf(tracked) && tracked.Story != StoryStage.Waiting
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

        private void Scion(StoryScene scene, VillageArea town, bool pine)
        {
            if (town.Branch != BranchState.Carried) return;
            Point at = scene.Dragged == town ? scene.DragPoint : scene.Twig(town) + Point.UnitY * Bob;
            Draw("Sprites/Stories/orchard_fruit_scion", at, 0.3f, 4100, 1f, !pine);
            Draw("Sprites/Stories/orchard_fruit_leaf", at + new Point(pine ? 0.13f : -0.13f, 0.14f), 0.14f, 4101);
            Draw(pine ? "Sprites/Stories/orchard_knot_hill" : "Sprites/Stories/orchard_knot_creek",
                at - Point.UnitY * 0.16f, pine ? 0.25f : 0.15f, 4101);
        }

        private void Branches(VillageArea street)
        {
            StoryScene scene = m_mall.Scene;
            if (scene.Bird is Point bird && street == m_mall.Village.Second && scene.Beat != StoryBeat.Picking)
            {
                bird.Y += Bob;
                Draw(k_Bird, bird, 0.4f, 4100);
                Draw("Sprites/Stories/orchard_knot_hill", bird + new Point(-0.21f, -0.055f), 0.25f, 4101);
            }
            if (scene.Beat == StoryBeat.Grafting)
            {
                Scion(scene, m_mall.Village.First, false);
                Scion(scene, m_mall.Village.Second, true);
                Draw(k_Ripple, scene.Sapling, 0.3f + Bob, 4099, scene.Dragged != null ? 1f : 0.5f);
            }
            else if (scene.Beat == StoryBeat.Carried)
            {
                Point held = m_mall.Wombat.Mover.Position + new Point(0.34f, 0.58f + Bob);
                Draw("Sprites/Stories/orchard_fruit_scion", held, 0.3f, 4100);
                Draw("Sprites/Stories/orchard_fruit_leaf", held + new Point(0.14f, 0.14f), 0.14f, 4101);
            }
        }

        private void Cafe(StoryScene scene)
        {
            bool tree = m_mall.Active == m_mall.Village.First;
            bool pier = m_mall.Active == m_mall.Plaza && scene.ShoreReady;
            if (!tree && !pier) return;
            var stage = m_mall.Village.Cafe;
            const string k_Chair = "Sprites/Stories/cafe_chair";
            const string k_Sketch = "Sprites/Stories/cafe_sketch";
            if (tree && stage < CafeStage.Carrying)
            {
                Point treeTop = m_mall.Village.First.FruitTree + Point.UnitY * 1.36f;
                for (int i = -1; i <= 1; i++)
                {
                    float flap = Mathf.Max(0f, Mathf.Sin(Time.time * 3f + i * 2.7f));
                    Point at = treeTop + new Point(i * 0.37f, 0.13f * flap - Mathf.Abs(i) * 0.16f);
                    Draw(k_Bird, at, 0.29f, 4020, 1f, i == 1);
                }
                if (stage == CafeStage.Shaded) Draw(k_Chair, scene.Shade + Point.UnitY * 0.6f, 1.23f, -1);
                else if (scene.Beat == StoryBeat.AskSeat)
                    Draw(k_Chair, scene.Shade + Point.UnitY * 0.59f, 1.15f, -1, 0.42f + Bob);
            }
            if (pier && stage >= CafeStage.Carrying)
            {
                Point seat = scene.Awning;
                Draw("Sprites/Stories/cafe_shelter", seat + Point.UnitY * 0.98f, 1.64f, -2);
                bool kept = stage == CafeStage.Reserved;
                Draw(k_Chair, seat + Point.UnitY * 0.56f, 1.13f, -1, kept ? 1f : 0.35f + Bob);
                if (kept)
                {
                    Draw("Sprites/Stories/cafe_badge", seat + new Point(0.63f, 1.18f), 0.39f, 4);
                    Draw(k_Sketch, seat + new Point(-0.64f, 1.12f), 0.37f, 4);
                }
            }
            if (!scene.AtCafe) return;
            if (scene.Beat == StoryBeat.Leaving || scene.Beat == StoryBeat.Shelter)
            {
                Point hands = scene.Neighbor.Position + new Point(-0.41f, 0.33f + Bob);
                Draw(k_Chair, hands, 0.74f, 4098);
            }
            if (scene.Guest != null && scene.Beat != StoryBeat.Keepsake)
            {
                Point book = scene.Guest.Position + new Point(0.16f, scene.Guest.Lift + 0.21f + Bob * 0.38f);
                Draw(k_Sketch, book, 0.34f, 4103);
            }
            if (!scene.Raining) return;
            Point center = m_mall.Wombat.Mover.Position;
            for (int i = 0; i < 36; i++)
            {
                float t = Mathf.Repeat(Time.time * 1.34f + i * 0.38197f, 1f);
                float x = Mathf.Repeat(i * 2.21f, 6f) - 3f;
                Point drop = center + new Point(x - t * 0.87f, 6.2f - t * 11f);
                if (pier && Mathf.Abs(drop.X - scene.Awning.X) < 0.94f
                    && Mathf.Abs(drop.Y - scene.Awning.Y - 0.77f) < 0.94f) continue;
                Draw("Sprites/Stories/cafe_rain", drop, 0.23f, 4107, 0.62f);
            }
            for (int i = 0; i < 8; i++)
            {
                float t = Mathf.Repeat(Time.time * 1.95f + i * 0.38f, 1f);
                Point at = (pier ? scene.Awning : scene.Shade) + new Point(i * 0.65f - 2.45f, -0.23f - i % 3 * 0.47f);
                Draw("Sprites/Stories/cafe_splash", at, 0.08f + 0.11f * t, 4106, 1f - t);
            }
        }

        private void ShowGifts(StoryScene scene)
        {
            if (scene.Beat == StoryBeat.Map)
            {
                Point paper = scene.Neighbor.Position + new Point(scene.Neighbor.Facing == Facing.Left ? -0.33f : 0.33f, 0.37f + Bob);
                Draw(k_Note, paper, 0.46f, 4100);
                Draw("Sprites/Stories/orchard_glass", paper + Point.UnitY * 0.02f, 0.17f, 4101);
                return;
            }
            if (scene.Guest == null) return;
            Point gift = scene.HoldingGift ? scene.GiftTo : scene.GiftFrom;
            if (scene.Beat == StoryBeat.Present)
            {
                float t = Mathf.SmoothStep(0f, 1f, (float)(scene.Elapsed / m_mall.Village.Config.ReplyDelay));
                gift = Point.Lerp(scene.GiftFrom, scene.GiftTo, t) + Point.UnitY * (Mathf.Sin(t * Mathf.PI) * 0.14f);
            }
            else if (scene.Beat == StoryBeat.Meet) gift.Y += Bob;
            Draw("Sprites/Stories/orchard_gift", gift, 0.65f, 4102);
        }

        private void FruitShop(VillageArea street)
        {
            const string k_Bottle = "Sprites/Stories/orchard_juice";
            const string k_Basket = "Sprites/Stories/orchard_basket";
            StoryScene scene = m_mall.Scene;
            FruitOrder order = street.Order;
            bool hill = street == m_mall.Village.Second;
            Point counter = street.FruitStand + Point.UnitY * 0.71f;
            string product = hill ? k_Bottle : k_Basket;
            if (order == FruitOrder.Sold)
            {
                if (scene.AtStand)
                {
                    float t = scene.Beat == StoryBeat.Departure ? 1f
                        : Mathf.SmoothStep(0f, 1f, (float)(scene.Elapsed / street.Village.Config.ReplyDelay));
                    Point hand = Point.Lerp(counter, scene.Product, t) + Point.UnitY * (Mathf.Sin(t * Mathf.PI) * 0.61f);
                    Draw(product, hand, 0.55f, 4102);
                }
                return;
            }
            if (order == FruitOrder.Packed)
            {
                Draw(product, counter + Point.UnitY * Bob, 0.55f, 4101);
                return;
            }

            // 덜어 낸 과일은 판매대에서 빠진다. 병의 빛깔은 시음 뒤에도 배합을 보여 준다.
            bool active = scene.AtStand && scene.Beat == StoryBeat.Ordering;
            if (hill && order == FruitOrder.Waiting)
            {
                Draw(k_Bottle, active ? scene.Product : counter, 0.55f, 4102, tint: new Color(0.77f, 1f, 0.57f));
                return;
            }
            if (order != FruitOrder.Apple)
            {
                Point apple = scene.Ingredient(false);
                if (active && scene.Action == StoryAction.AddApple) apple.Y += Bob;
                Draw("Sprites/Stories/orchard_fruit", apple, 0.375f, 4100,
                    tint: hill ? new Color(0.56f, 0.94f, 0.58f) : new Color(0.97f, 0.4f, 0.47f));
                Draw("Sprites/Stories/orchard_fruit_leaf", apple + new Point(0.12f, 0.21f), 0.14f, 4101);
            }
            if (order != FruitOrder.Berry)
            {
                Point berry = scene.Ingredient(true);
                if (active && scene.Action == StoryAction.AddBerry) berry.Y += Bob;
                Draw("Sprites/Stories/orchard_strawberry", berry, 0.275f, 4100);
            }
            if (hill && active)
            {
                Color juice = order == FruitOrder.Sweet ? new Color(1f, 0.61f, 0.68f)
                    : order == FruitOrder.Tart ? new Color(0.77f, 1f, 0.57f) : Color.white;
                Draw(k_Bottle, scene.Product + Point.UnitY * Bob, 0.55f, 4102, tint: juice);
            }
        }

        private void Street(VillageArea street)
        {
            if (street.Village.Orchard == OrchardStage.Sunlit) Branches(street);
            if (street.Branch == BranchState.Grafted) FruitShop(street);
            if (m_mall.Scene.Sharing) ShowGifts(m_mall.Scene);
            else if (street == m_mall.Village.Second && street.Village.ShareReady)
                Draw("Sprites/Stories/orchard_gift", m_mall.Scene.SharePoint + Point.UnitY * (0.07f + Bob), 0.65f, 4100);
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
            StoryScene scene = m_mall.Scene;
            if (m_stories.Tracked == m_stories.Cloud && !m_stories.NeedsShelf(m_stories.Cloud))
            {
                if (m_stories.Cloud.Story == StoryStage.First)
                    Draw(k_Bag, m_stories.Point(m_stories.Cloud) + Point.UnitY * (1f + Bob), 0.48f, 4100);
                else
                {
                    Draw("Sprites/Shop/Breads/b01", scene.Stamp(false), scene.RightStamp ? 0.32f : 0.47f, 4100);
                    Draw("Sprites/Shop/Breads/b02", scene.Stamp(true), scene.RightStamp ? 0.47f : 0.32f, 4100);
                }
            }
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
            if (m_mall.Scene.AtSupper) return;
            if (m_stories.DewInvited && !m_mall.Scene.Outside)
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
            if (m_stories.SupperReady)
            {
                Draw("Sprites/Interiors/dining_table", m_stories.Table + Point.UnitY * 0.66f, 0.88f, 5);
                if (!m_stories.SupperSeen) Draw(k_Note, m_stories.Table + new Point(0f, 1.38f + Bob), 0.43f, 4300);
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
