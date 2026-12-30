using UnityEngine;
using ZooTycoon.Core;
using Point = System.Numerics.Vector2;

namespace ZooTycoon.World
{
    public sealed partial class StoryScenery
    {
        private void ShowWorkshop(BakeryChapter chapter)
        {
            const string art = "Sprites/Mill/";
            if (m_mall.Wombat.Mover.Position.Y < -32f) ShowMarket(chapter);
            if (m_mall.Wombat.Mover.Position.Y < -53f) return;
            const int ground = -1980;
            const int parts = ground + 1;
            const float left = -1.9f, right = 1.9f;

            Draw(art + "exit", m_mall.Mill.Gate + Point.UnitY * 0.85f, 1.7f, ground);
            Draw(art + "yard", new Point(0, -5), 6f, ground);
            Draw(art + "intake", new Point(0, -11), 6f, ground);
            Draw(art + "wheelroom", new Point(0, -17), 6f, ground);
            Draw(art + "hoist", new Point(0, -23), 6f, ground);
            Draw(art + "loft", new Point(0, -29), 6f, ground);
            Draw(art + "trial", new Point(0, -35), 6f, ground);
            Draw(art + "dock", new Point(0, -40), 6f, ground);

            if (m_mall.Mill.ShortcutOpen)
            {
                Draw(art + "exit", m_mall.Mill.Shortcut - Point.UnitY * 0.49f, 1.44f, ground + 2);
                Draw("Sprites/Waymarks/bakery", m_mall.Mill.Shortcut, 0.53f, ground + 3);
            }
            bool flow = chapter.Done("flow");
            bool drained = flow || chapter.WaterLevel < 0;
            bool afloat = flow || chapter.WaterLevel > 0;

            Draw(k_Plank, new Point(left, drained ? -8.8f : -9.25f), 0.375f, parts);
            Draw(k_Ripple, new Point(right, -9.05f + chapter.WaterLevel * 0.35f),
                0.125f, parts);

            if (drained)
            {
                Draw(art + "stones", new Point(right, -12.3f), 0.525f, parts);
            }

            if (chapter.Done("intake_float"))
                Draw(art + "shaft", new Point(left, chapter.Done("wheel_fit") ? -14.9f : -15.425f), 0.4f, parts);
            else if (afloat && chapter.WorkId != "intake_float")
                Draw(art + "shaft", new Point(right, -12.3f + Bob), 0.4f, parts);

            bool wheel = chapter.Done("wheel");
            int slot = m_used;
            Draw(wheel ? art + "wheel" : art + "wheel_off",
                new Point(right, -14.975f), 1.6f, parts);

            if (wheel && m_used > slot)
            {
                m_slots[slot].transform.localRotation =
                    Quaternion.Euler(0f, 0f, -34f * Time.time);
                Draw("Sprites/Stories/cafe_splash",
                    new Point(right, -15.75f + Bob), 0.25f, parts + 1);
            }

            Draw(art + "lift",
                new Point(right, chapter.Done("lift") ? -20.9f : -21.325f),
                0.75f, parts);

            if (chapter.Done("mesh"))
            {
                Draw(art + "mesh", new Point(left, -27.125f), 0.5f, parts);
                if (chapter.WorkId != "grind") Draw(art + "flour", new Point(0, -30.3f), 1.6f, parts);
            }

            if (chapter.Done("bake"))
            {
                Draw(art + "fire", new Point(left, -32.9625f), 1.475f, parts);
                Draw("Sprites/Interiors/bread_basket",
                    new Point(1.675f, -33.3f), 0.575f, parts);
            }

            if (chapter.Bridge)
            {
                Draw(art + "ramp", new Point(2.75f, -37.1f), 1.2f, parts);
                Draw("Sprites/Interiors/cart_load",
                    new Point(-2.1f, -37.7f), 0.7f, parts);
            }
        }

        private void ShowMarket(BakeryChapter chapter)
        {
            const string art = "Sprites/Market/";
            const int floor = -1960;
            Point hero = m_mall.Wombat.Mover.Position;
            Draw(art + "dock_north", new Point(0f, -44f), 2f, floor);
            for (int i = 0; i < 4; i++)
                Draw(art + "river", new Point(0f, -47f - 4f * i), 4f, floor, flip: i % 2 == 1);
            Draw(art + "dock_south", new Point(0f, -62f), 2f, floor);
            foreach (Point rock in MillArea.Rocks)
            {
                Draw(art + "obstacle", rock, 0.6f, floor + 2, flip: rock.X < 0f);
                Draw(k_Ripple, rock - Point.UnitY * (0.36f + Bob), 0.11f, floor + 1);
            }
            // 뱃길 표식은 강물에 남기되 이미 잡은 부표의 등은 내린다.
            void Buoy(Point at)
            {
                Draw(k_Ripple, at - Point.UnitY * 0.19f, 0.16f, floor + 1);
                Draw("Sprites/Interiors/oak_lamp", at + Point.UnitY * Bob, 0.47f, floor + 2);
            }
            if (!chapter.Done("buoy1")) Buoy(new Point(-1.67f, -49.5f));
            if (!chapter.Done("buoy2")) Buoy(new Point(1.67f, -54.8f));
            bool sailing = m_mall.Mill.Sailing;
            Point boat = sailing ? hero + Point.UnitY * (Bob * 0.38f)
                : hero.Y > -52f ? new Point(0f, -45.21f) : new Point(0f, -60.82f);
            if (sailing && m_mall.Wombat.Moving)
            {
                Point trail = boat - Mover.Direction(m_mall.Wombat.Mover.Facing) * 0.68f;
                Draw(k_Ripple, trail, 0.29f + Bob, floor + 1);
                Draw(k_Ripple, Point.Lerp(boat, trail, 1.5f), 0.15f - Bob, floor + 1);
            }
            bool together = sailing && chapter.Companion != null;
            if (together) boat += new Point(0.39f, 0.06f);
            float boatHeight = together ? 1.05f : 0.8f;
            Draw(art + "boat", boat, boatHeight, floor + 3);
            if (sailing) Draw(art + "boat_front", boat, boatHeight, 4080);

            if (hero.Y > -51f) return;
            Draw(art + "market_lane", new Point(0f, -67f), 8f, floor);
            Draw(art + "stall_cloth", new Point(-1.85f, -63.97f), 1.5f, floor + 1);
            Draw(art + "stall_pottery", new Point(1.85f, -63.97f), 1.5f, floor + 1);
            Draw(art + "stall_apple", new Point(0f, -69.63f), 1.5f, floor + 1);
            Point booth = new Point(-1.57f, -67.45f);
            Draw(chapter.Done("stall") ? "Sprites/Stories/orchard_stall" : k_Plank,
                booth, chapter.Done("stall") ? 1.22f : 0.52f, floor + 1);
            Draw("Sprites/Interiors/dough_board", new Point(1.57f, -67.65f), 0.66f, floor + 1);
            if (chapter.Done("shade"))
                Draw("Sprites/Interiors/bakery_awning", booth + Point.UnitY * 0.63f, 0.54f, floor + 2);
            if (chapter.Ticket == null && chapter.Done("bowl")) Draw("Sprites/Stories/bowl", booth + new Point(0.43f, 0.09f), 0.34f, floor + 3);
            if (chapter.Ticket == null && chapter.Done("trade_apple"))
                Draw("Sprites/Stories/orchard_fruit", booth - new Point(0.24f, -0.1f), 0.29f, floor + 3);
        }
    }
}
