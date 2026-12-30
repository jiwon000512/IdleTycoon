using UnityEngine;
using ZooTycoon.Core;
using Point = System.Numerics.Vector2;

namespace ZooTycoon.World
{
    public sealed partial class StoryScenery
    {
        private const string k_FieldArt = "Sprites/Wheatfield/";

        private void Ditch(Point a, Point b, bool wet)
        {
            bool vertical = a.X == b.X;
            float length = Point.Distance(a, b);
            int pieces = Mathf.CeilToInt(length);
            for (int n = 0; n < pieces; n++)
            {
                int slot = m_used;
                Draw(wet ? k_FieldArt + "channel_wet" : k_FieldArt + "channel_dry",
                    Point.Lerp(a, b, (n + 0.5f) / pieces), 0.4f, -1950);
                if (vertical && m_used != slot)
                    m_slots[slot].transform.localRotation = Quaternion.Euler(0, 0, 90f);
            }
        }

        private void ShowField(BakeryChapter c)
        {
            Point source = BakeryChapter.FurrowPoint(4);
            Point fork = new Point(BakeryChapter.FurrowPoint(5).X, source.Y);
            bool running = c.Done("flow");
            Ditch(new Point(2.96f, source.Y), fork, running);
            if (running) Draw(k_Ripple, new Point(5.2f + Bob, source.Y), 0.13f, -1948);
            for (int row = 0; row < 2; row++)
            {
                Point gate = BakeryChapter.FurrowPoint(5 + row);
                bool open = running && row == c.WetBed / 2;
                Ditch(fork, gate, open);
                for (int i = row * 2; i < row * 2 + 2; i++)
                {
                    Point bed = BakeryChapter.FurrowPoint(i);
                    bool wet = open && i == c.WetBed;
                    Ditch(gate, bed, wet);
                    int phase = c.BedPhase(i);
                    string path = phase switch
                    {
                        0 => k_FieldArt + "bed_dry",
                        1 => k_FieldArt + "bed_sown",
                        2 => k_FieldArt + "bed_green",
                        3 => k_FieldArt + "bed_gold",
                        _ => c.RestoredField ? k_FieldArt + "bed_gold" : k_FieldArt + "bed_sown"
                    };
                    Draw(path, bed, 1.2f, -1946, tint: c.RedBed(i) && phase >= 3 ? new Color(1f, 0.75f, 0.62f) : Color.white);
                    if (wet) Draw("Sprites/Handwork/drop", bed + Point.UnitY * (0.72f + Bob), 0.32f, 4020);
                    if (phase == 4 && !c.RestoredField) Draw(k_Ready, bed, 0.34f, 4020);
                }
            }
            for (int i = 4; i < 7; i++)
                Draw(c.GateTurned(i) ? k_FieldArt + "gate_open" : k_FieldArt + "gate_closed",
                    BakeryChapter.FurrowPoint(i), 1f, -1945);
            if (c.SpecialBags)
            {
                Draw(c.SpareGrain, fork + new Point(1.35f, 0.06f), 0.7f, -1944);
                Draw("Sprites/Items/wheat", fork + new Point(1.66f, 0.24f), 0.4f, -1943);
            }
        }

        private void DrawFieldWork(BakeryChapter c)
        {
            bool field = c.WorkId == "irrigate";
            bool mill = c.WorkId == "grind";
            for (int i = 0; i < c.StationCount; i++)
            {
                Point at = c.StationPoint(i);
                if (!field)
                {
                    bool empty = mill && i < 2 && c.Sacks(i == 1) == 2;
                    Draw(c.StationIcon(i), at, 0.59f, 4052, empty ? 0.35f : 1f, maxWidth: 0.8f);
                    if (mill && i >= 4)
                        for (int n = 0; n < c.Sacks(i == 5); n++)
                            Draw(k_Ready, at + new Point((n * 2 - 1) * 0.14f, 0.39f), 0.24f, 4053);
                }
                if (i == c.FieldNext && (field || mill))
                    Draw(k_Mark, at - Point.UnitY * ((field ? 0.78f : 0.47f) + Bob), 0.23f, 4054);
            }
            if (mill && c.Hopper != 0)
            {
                int held = c.Hopper < 3 ? c.Hopper - 1 : c.Hopper + 1;
                Draw(c.StationIcon(held), m_mall.Wombat.Mover.Position + new Point(0.37f, 0.3f),
                    0.37f, 4055, maxWidth: 0.46f);
            }
        }
    }
}
