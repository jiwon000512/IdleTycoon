using UnityEngine;
using ZooTycoon.Core;
using Point = System.Numerics.Vector2;

namespace ZooTycoon.World
{
    public sealed partial class StoryScenery
    {
        private const string k_Mark = "Sprites/Handwork/mark";
        private const string k_Ready = "Sprites/Handwork/ready";

        private void DrawLunch(BakeryChapter chapter)
        {
            for (int bag = 0; bag < 3; bag++)
            {
                Point at = chapter.Bench + new Point((bag - 1) * 0.53f, 0.81f);
                int start = bag * chapter.BagSize;
                int filled = Mathf.Clamp(chapter.Packed - start, 0, chapter.BagSize);
                Draw(k_Bag, at, 0.49f, 4095, filled > 0 ? 1f : 0.45f);
                bool baked = chapter.RestoredField && chapter.FinishStep >= (bag + 1) * 3;
                Draw(baked ? chapter.SpecialBread(bag) : "Sprites/Shop/Breads/" + chapter.LunchBread(start), at, 0.28f, 4096);
                if (filled == chapter.BagSize && (chapter.WorkId != "specialty" || baked)) Draw(k_Ready, at + new Point(0.14f, 0.18f), 0.2f, 4097);
                else if (chapter.WorkId == "specialty" ? chapter.FinishStep / 3 == bag : chapter.Packed >= start) Draw(k_Mark, at - Point.UnitY * 0.35f, 0.14f, 4097);
            }
        }

        private void DrawStations(BakeryChapter chapter, Point hero)
        {
            if (chapter.AtFieldJob)
            {
                DrawFieldWork(chapter);
                return;
            }
            if (chapter.Work.Gate is MillGateData gate)
            {
                Tank(chapter.StationPoint(0), gate.Large, chapter.LargeWater, gate.Target);
                Tank(chapter.StationPoint(2), gate.Small, chapter.SmallWater, 0);
                for (int i = 0; i < 3; i++)
                {
                    Point station = chapter.StationPoint(i);
                    Draw(chapter.StationIcon(i), station, 0.43f, 4054, maxWidth: 0.57f);
                    if (chapter.Here && i == chapter.Station)
                        Draw(k_Ripple, station - Point.UnitY * 0.2f, 0.13f, 4053);
                }
                return;
            }
            if (chapter.Work.Folds != null)
            {
                Point center = chapter.FoldCenter;
                Draw(chapter.Work.Icon, chapter.DragPosition ?? center, 0.53f, 4052, maxWidth: 0.75f);
                for (int i = 0; i < 2; i++) Draw(chapter.StationIcon(i), chapter.StationPoint(i), 0.36f, 4053);
                string pattern = chapter.FoldPattern;
                for (int i = 0; i < pattern.Length; i++)
                {
                    bool current = i == chapter.Folded;
                    Point at = center + new Point((i - (pattern.Length - 1) * 0.5f) * 0.44f, 0.86f + (current ? Bob : 0));
                    Draw(i < chapter.Folded ? k_Ready : chapter.StationIcon(pattern[i] == 'L' ? 0 : 1),
                        at, current ? 0.39f : 0.28f, 4054, i <= chapter.Folded ? 1f : 0.67f);
                }
                return;
            }
            if (chapter.Ticket is StallTicketData ticket) Stall(chapter, ticket, hero);
        }

        private void Tank(Point station, int capacity, int water, int target)
        {
            Point center = station + Point.UnitY * 0.85f;
            Draw("Sprites/Handwork/tank", center, 1f, 4050);
            float step = 0.7f / capacity;
            for (int i = 0; i < capacity; i++)
            {
                Point row = center + Point.UnitY * (-0.35f + step * (i + 0.5f));
                // 각 칸의 폭을 고정해 빈칸과 채운 칸이 같은 눈금에 맞는다.
                Draw("Sprites/Handwork/water", row, step, 4051, i < water ? 1f : 0.18f);
                SpriteRenderer art = m_slots[m_used - 1];
                Vector3 scale = art.transform.localScale;
                art.transform.localScale = new Vector3(0.55f / art.sprite.bounds.size.x, scale.y, scale.z);
            }
            if (target > 0)
            {
                Point line = center + Point.UnitY * (-0.35f + target * step);
                Draw(k_Mark, line - Point.UnitX * 0.43f, 0.3f, 4052);
                Draw(k_Mark, line + Point.UnitX * 0.43f, 0.3f, 4052, flip: true);
            }
        }

        private void Stall(BakeryChapter chapter, StallTicketData ticket, Point hero)
        {
            int next = chapter.NextIngredient;
            for (int i = 0; i < 7; i++)
            {
                Point at = chapter.StationPoint(i);
                if (i < 2 || i == 3) Draw("Sprites/Interiors/dining_table", at - Point.UnitY * 0.09f, 0.63f, -30);
                Draw(chapter.StationIcon(i), at, i == next ? 0.43f : 0.34f, 4051, tint: i == 2 ? new Color(1f, 0.46f, 0.37f) : Color.white, maxWidth: 0.56f);
                if (i == next) Draw(k_Mark, at - Point.UnitX * (0.47f + Bob), 0.22f, 4052);
            }
            // 상인과 함께 주문을 보여 주고, 받은 재료는 플레이어의 쟁반에 남긴다.
            int count = ticket.Count + (ticket.Apple ? 2 : 1);
            Point order = chapter.StationPoint(6) + Point.UnitY * 2.48f;
            for (int i = 0; i < count; i++)
            {
                int icon = i < ticket.Count ? ticket.Bread == "b01" ? 0 : 1 : i == count - 1 ? ticket.Cloth ? 4 : 5 : 2;
                bool done = chapter.Prepared > i + (i >= ticket.Count && ticket.Apple ? 1 : 0);
                Point at = order + Point.UnitX * (0.36f * (i - (count - 1) * 0.5f));
                Draw(done ? k_Ready : chapter.StationIcon(icon), at, 0.31f, 4055, tint: !done && icon == 2 ? new Color(1f, 0.46f, 0.37f) : Color.white, maxWidth: 0.34f);
            }
            if (chapter.Prepared == 0) return;
            Point tray = hero + new Point(0.48f, 0.23f);
            if (next == 6) Draw(chapter.StationIcon(ticket.Cloth ? 4 : 5), tray, 0.43f, 4056);
            else
            {
                Draw("Sprites/Stories/bowl", tray, 0.26f, 4056);
                for (int i = 0; i < Mathf.Min(chapter.Prepared, ticket.Count); i++)
                    Draw(chapter.StationIcon(ticket.Bread == "b01" ? 0 : 1), tray + new Point(0, 0.12f + i * 0.1f), 0.18f, 4057 + i);
                if (chapter.Prepared > ticket.Count)
                    Draw(chapter.StationIcon(2), tray + new Point(0.16f, 0.17f), next == 3 ? 0.26f : 0.15f, 4060);
            }
        }
    }
}
