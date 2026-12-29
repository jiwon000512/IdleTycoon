using UnityEngine;
using ZooTycoon.Core;
using Point = System.Numerics.Vector2;

namespace ZooTycoon.World
{
    public sealed partial class StoryScenery
    {
        private readonly CastMember m_companion = new CastMember();

        private void ShowMill(BakeryChapter chapter)
        {
            if (chapter.CanRevisit) Draw(k_Note, chapter.Hatch + Point.UnitY * Bob, 0.53f, 7);
            if (!chapter.Enabled) return;
            Point hero = m_mall.Wombat.Mover.Position;
            BakeryTask task = chapter.Task;
            if (m_mall.Active == m_mall.Plaza && chapter.ClerkSale && !chapter.Window)
            {
                // 이슬이 문 앞에서 냇가로 돌아간 자리에 물방울이 남는다.
                for (int i = 0; i < 5; i++)
                {
                    Point at = chapter.Hatch + new Point(0.48f * i, -0.32f - (i % 2) * 0.17f + Mathf.Abs(i - 2) * 0.11f);
                    Draw(k_Ripple, at, 0.11f, -1, tint: new Color(0.28f, 0.56f, 0.67f, 0.71f - i * 0.08f));
                }
            }
            if (m_mall.Active == m_mall.Bakery)
            {
                if (chapter.Stage >= 6 && chapter.Shipped < chapter.Total)
                {
                    Draw("Sprites/Interiors/bread_basket", chapter.Bench, 0.57f, 8);
                    if (chapter.Packed > 0)
                    {
                        Draw(k_Bag, chapter.Bench + Point.UnitY * 0.98f, 0.47f, 4095);
                        Draw("Sprites/Shop/Breads/" + chapter.Product, chapter.Bench + Point.UnitY * 0.93f, 0.21f, 4096);
                    }
                }
                if (chapter.ClerkSale && m_stories.Bread == null && m_mall.Bakery.Counters.Count > 0)
                {
                    Point counter = m_mall.Bakery.Counters[0].Position + new Point(-0.6f, 0.67f);
                    Draw(k_Bag, counter, 0.37f, 3450);
                }
            }
            else if (m_mall.Active == m_mall.Plaza && chapter.Stage >= 4)
            {
                Point hatch = chapter.Hatch + new Point(0.39f, 1.52f);
                Point mill = chapter.Mill;
                if (chapter.Bridge)
                {
                    // 다음 둑이 남아 있을 때는 통행 가능한 너비 안에서 상류 쪽에 널을 깐다.
                    bool nearDam = m_mall.Plaza.Dam != null && Point.Distance(m_mall.Plaza.Dam.Position, chapter.Crossing) < 1.2f;
                    for (int i = -1; i <= 1; i += 2)
                        for (int j = -1; j <= 1; j += 2)
                        {
                            float y = (nearDam ? 0.29f : 0f) + j * 0.15f;
                            Draw(k_Plank, chapter.Crossing + new Point(i * 0.46f, y), 0.33f, -5);
                        }
                }
                if (chapter.Window)
                {
                    Draw("Sprites/Stories/orchard_stall", hatch + Point.UnitY * 0.39f, 0.83f, 6);
                    Draw("Sprites/Interiors/bakery_awning", hatch + Point.UnitY * 1.12f, 0.4f, 7);
                    Draw("Sprites/Interiors/bread_basket", hatch + Point.UnitY * 0.66f, 0.53f, 8);
                    Draw("Sprites/Stories/cafe_sketch", hatch + new Point(-0.64f, 0.39f), 0.37f, 9);
                    if (chapter.Memory) Draw("Sprites/Shop/Breads/" + m_stories.Bread, hatch + new Point(-0.64f, 0.4f), 0.21f, 10);
                }
                else Draw(k_Plank, hatch, 0.38f, 4);

                Draw("Sprites/Stories/farm_prop_sack", mill + new Point(0.45f, 0.32f), 0.7f, 4);
                Draw("Sprites/Waymarks/farm", mill + new Point(0.47f, 0.84f), 0.5f, 5);
                Point axle = chapter.Axle + Point.UnitY * 0.36f;
                Draw(k_Ripple, chapter.Axle, 0.27f, -1);
                for (int i = 0; i < (chapter.Repaired ? 3 : 2); i++)
                {
                    Draw(k_Plank, axle, 0.28f, 5);
                    m_slots[m_used - 1].transform.rotation = Quaternion.Euler(0, 0, i * 60f + (chapter.Repaired ? -Time.time * 34f : 14f));
                }
                Draw("Sprites/Items/wheat", axle, 0.36f, 6);
                if (task == BakeryTask.Sift)
                {
                    Draw("Sprites/Items/wheat", chapter.Axle + new Point(-0.69f, 0.72f), 0.58f, 7);
                    Draw("Sprites/Stories/farm_prop_sack", chapter.Axle + new Point(0.69f, 0.72f), 0.58f, 7);
                }
                if (task == BakeryTask.Hinge)
                {
                    Draw(k_Ripple, chapter.Water, 0.25f, 3);
                    Draw("Sprites/Stories/bank_bucket", chapter.Water + Point.UnitY * 0.19f, 0.46f, 5);
                }
                if (task == BakeryTask.Plank) Draw(k_Plank, chapter.Rack, 0.39f, 6);
                if (chapter.Wind) Draw(k_Note, chapter.Porch + new Point(Bob * 2, Bob), 0.43f, 5);
                if (chapter.Paper) Draw(k_Note, hatch + new Point(0.6f, 0.44f), 0.33f, 7);
                if (chapter.Plank)
                {
                    Point end = chapter.Companion?.Position ?? hero + Point.UnitX;
                    Point axis = end - hero;
                    if (axis.LengthSquared() < 0.01f) axis = Point.UnitX;
                    float angle = Mathf.Atan2(axis.Y, axis.X) * Mathf.Rad2Deg;
                    Point half = Point.Normalize(axis) * 0.47f;
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Draw(k_Plank, chapter.BoardCenter + half * i, 0.38f, 4030);
                        m_slots[m_used - 1].transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                    }
                }
                if (chapter.Cart || task == BakeryTask.Cart || task == BakeryTask.Dispatch)
                {
                    bool lifting = chapter.Cart;
                    Point cart = lifting ? hero + new Point(-1.07f, 0.28f) : chapter.Hatch + new Point(1.25f, -0.34f);
                    Facing facing = m_mall.Wombat.Mover.Facing;
                    string art = lifting && (facing == Facing.Up || facing == Facing.Down) ? "cart_back" : "cart";
                    Draw("Sprites/Interiors/" + art, cart, 0.8f, 4028, flip: facing == Facing.Left);
                    Draw("Sprites/Interiors/cart_load", cart + Point.UnitY * 0.42f, 0.58f, 4029);
                }
                if (chapter.Stage == 7 && chapter.Shipped < chapter.Total && task != BakeryTask.Cart && !chapter.Cart)
                {
                    if (!chapter.WheelDone) Draw(k_Bag, mill + Point.UnitY * 0.42f, 0.38f, 9);
                    if (!chapter.AwningDone) Draw("Sprites/Interiors/bakery_awning", chapter.Porch + Point.UnitY, 0.4f, 6);
                }
            }

            if (task == BakeryTask.None || task == BakeryTask.Accept || chapter.Area != m_mall.Active) return;
            Point next = chapter.Point;
            Point delta = next - hero;
            if (delta.Length() > 1.98f) next = hero + Point.Normalize(delta) * 1.98f;
            string mark = task == BakeryTask.Pack ? "Sprites/Shop/Breads/" + chapter.Product : k_Note;
            Draw(mark, next + Point.UnitY * (0.77f + Bob), 0.44f, 4301);
        }
    }
}
