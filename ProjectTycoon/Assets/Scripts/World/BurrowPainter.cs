using System;
using System.Collections.Generic;
using UnityEngine;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    // 굴 격자 설계 v0.5 3장: BurrowShape 마스크를 텍스처 한 장으로 칠한다(한 칸 = 1픽셀, PPU = BurrowShape.k_PixelsPerUnit, Point).
    // 바닥과 벽의 경계는 그대로 두고 파낸 바깥에만 울퉁불퉁한 흙 단면을 낸다.
    // 굴 환경 A2: 띠(WallRow)는 wall_face를 행은 띠 윗변부터, 열은 굴 원점 기준 칸 x로 샘플해 지층이 곧은 가로줄로 이어진다
    // 타일은 굴 원점 기준 칸 좌표로 샘플해 흙 배경(같은 타일을 원점에 맞춰 깐 것)과 이음새 없이 이어진다
    public static class BurrowPainter
    {
        // 굴 가장자리 여백은 14칸. 바깥 한 칸은 흙 타일과 같은 색을 유지한다.
        private const int k_EdgeWidth = 13;
        private static readonly Color32 k_Shade = new Color32(52, 32, 32, 255);

        // 재료 텍스처의 픽셀(메인 스레드에서 읽어 두면 Pixels는 다른 스레드에서 돌 수 있다)
        public readonly struct Textures
        {
            public readonly Color32[] Floor;
            public readonly Color32[] Wall;
            public readonly Color32[] Face;
            public readonly int Tile;
            public readonly int FaceWidth;
            public readonly int FaceHeight;

            public Textures(Texture2D floorTile, Texture2D wallTile, Texture2D wallFace)
            {
                Floor = floorTile.GetPixels32();
                Wall = wallTile.GetPixels32();
                Face = wallFace.GetPixels32();
                Tile = floorTile.width;
                FaceWidth = wallFace.width;
                FaceHeight = wallFace.height;
            }
        }

        public static Sprite Paint(BurrowShape.Result shape, Texture2D floorTile, Texture2D wallTile, Texture2D wallFace)
        {
            return ToSprite(Pixels(shape, new Textures(floorTile, wallTile, wallFace)), shape.Width, shape.Height);
        }

        // 계단부터 아래 마당까지 흙길을 내고 실제 문턱·도감·벤치 쪽으로 갈라 놓는다.
        // 굴을 만들 때 기존 바닥 픽셀에 한 번만 칠한다. 벽과 턱은 공통 그림을 쓴다.
        public static Sprite PaintLane(VillageArea area, Textures textures)
        {
            BurrowShape.Result shape = area.Ground;
            Color32[] pixels = Pixels(shape, textures);
            bool hill = area.Id == VillageArea.k_Hill;
            var yards = new List<Vector2>();
            foreach (HomeInteractable site in area.Sites)
            {
                if (site.Index != HomeInteractable.k_Tunnel)
                {
                    yards.Add(new Vector2(site.Position.X, site.Position.Y - 0.46f));
                }
            }

            yards.Add(new Vector2(area.Bench.X, area.Bench.Y - 0.35f));
            bool orchard = area.HasOrchard;
            var end = orchard ? area.Glasshouse - System.Numerics.Vector2.UnitY * 0.7f : hill ? area.Spring : area.Tunnel;
            if (orchard)
            {
                yards.Add(new Vector2(area.Spring.X, area.Spring.Y - 0.44f));
                yards.Add(new Vector2(area.Stump.X, area.Stump.Y - 0.6f));
            }
            Color32 soil = hill ? new Color32(184, 152, 119, 255) : new Color32(211, 162, 116, 255);
            Color32 grass = hill ? new Color32(105, 133, 91, 255) : new Color32(150, 159, 90, 255);
            Color32 moss = hill ? new Color32(79, 108, 80, 255) : new Color32(113, 132, 76, 255);
            const float unit = BurrowShape.k_PixelsPerUnit;
            for (int row = 0; row < shape.Height; row++)
            {
                float y = -(shape.OriginY + row) / unit;
                float center = Mathf.Sin((y + 1.5f) * 1.1f) * (hill ? -0.31f : 0.27f);
                if (orchard && y < -11.5f)
                {
                    float bend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-11.5f, area.Bend.Y, y));
                    float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(area.Bend.Y, -14.75f, y));
                    float around = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-16.7f, -18.6f, y));
                    float door = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-19.5f, end.Y, y));
                    center = Mathf.Lerp(center, area.Bend.X, bend) * (1f - turn) + around * 1.12f - door * 1.76f;
                }
                float width = 0.48f + 0.06f * Mathf.Cos(y * 2.4f);
                for (int col = 0; col < shape.Width; col++)
                {
                    if (!shape.IsFloor(col, row))
                    {
                        continue;
                    }

                    float x = (shape.OriginX + col) / unit;
                    float d = Mathf.Abs(x - center) - width;
                    d = Mathf.Max(d, end.Y - y);
                    d = Mathf.Min(d, new Vector2((x - end.X) * 0.73f, y - end.Y).magnitude - 0.92f);
                    foreach (Vector2 yard in yards)
                    {
                        if (Mathf.Abs(y - yard.y) > 1.25f)
                        {
                            continue;
                        }

                        float t = Mathf.Clamp01((x - center) / (yard.x - center));
                        float dx = x - Mathf.Lerp(center, yard.x, t);
                        float dy = y - yard.y + t * (1f - t) * 0.56f;
                        d = Mathf.Min(d, Mathf.Sqrt(dx * dx + dy * dy) - 0.29f - t * t * 0.32f);
                    }

                    float patch = Mathf.PerlinNoise(x * 1.32f + y * 0.51f + 24f, y * 1.45f - x * 0.51f + 31f);
                    float fleck = Mathf.PerlinNoise(x * 9.4f + 46f, y * 9.4f + 134f);
                    d += (patch - 0.5f) * 0.41f + (fleck - 0.5f) * 0.13f;
                    int index = (shape.Height - 1 - row) * shape.Width + col;
                    Color32 tile = pixels[index];
                    if (d < 0f)
                    {
                        pixels[index] = Color32.Lerp(tile, soil, d > -0.07f ? 0.35f : 0.78f);
                    }
                    else if (d > 0.08f && patch + fleck * 0.28f + Mathf.Min(d, 0.85f) * 0.36f > 0.66f)
                    {
                        Color32 leaf = patch > 0.46f ? grass : moss;
                        pixels[index] = Color32.Lerp(tile, leaf, fleck > 0.66f ? 0.55f : 0.84f);
                        // 풀밭에 짧은 잎과 들꽃을 드문드문 얹는다.
                        if (fleck > 0.80f && patch > 0.51f && row >= 2 && col > 0 && col + 1 < shape.Width
                            && shape.IsFloor(col - 1, row) && shape.IsFloor(col + 1, row - 2))
                        {
                            pixels[index] = moss;
                            pixels[index + shape.Width - 1] = grass;
                            pixels[index + shape.Width] = moss;
                            pixels[index + 2 * shape.Width + 1] = hill ? grass : new Color32(255, 225, 151, 255);
                        }
                    }
                    else if (hill)
                    {
                        pixels[index] = Color32.Lerp(tile, moss, 0.28f);
                    }
                }
            }

            return ToSprite(pixels, shape.Width, shape.Height);
        }

        public static Sprite ToSprite(Color32[] pixels, int w, int h)
        {
            Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0f, 1f), BurrowShape.k_PixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        // 굴 그림 픽셀(Unity API 없음 — 낚시터는 섬을 열 때 다른 스레드에서 계산한다, 2026-10-14 사용자 「섬 열 때 멈칫」)
        public static Color32[] Pixels(BurrowShape.Result shape, Textures t, Func<int, int, Color32> surface = null)
        {
            int w = shape.Width;
            int h = shape.Height;
            bool[,] mask = shape.Mask;
            Color32[] floor = t.Floor;
            Color32[] wall = t.Wall;
            Color32[] face = t.Face;
            int tile = t.Tile;
            int[,] ledge = LedgeDistance(mask);
            Color32[] pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int gx = Mod(shape.OriginX + x, tile);
                    int gy = Mod(shape.OriginY + y, tile);
                    int row = shape.WallRow[x, y];
                    Color32 color = mask[x, y] && row > 0
                        ? face[(t.FaceHeight - row) * t.FaceWidth + Mod(shape.OriginX + x, t.FaceWidth)]
                        : (mask[x, y] ? floor : wall)[(tile - 1 - gy) * tile + gx];

                    if (!mask[x, y])
                    {
                        color = CutEdge(shape, ledge, x, y, color);
                    }
                    else if (row > 0)
                    {
                        color = EarthenWall(color, shape.OriginX + x, row);
                    }
                    else
                    {
                        if (surface != null)
                        {
                            color = surface(shape.OriginX + x, shape.OriginY + y - BurrowShape.k_EntranceFloorTop);
                        }
                        color = FloorShade(shape, x, y, color);
                    }

                    pixels[(h - 1 - y) * w + x] = color;
                }
            }

            return pixels;
        }

        // 타일 경계에서 끊기지 않게 굴의 절대 좌표로 지층과 박힌 돌의 위치를 정한다.
        private static Color32 EarthenWall(Color32 clay, int x, int row)
        {
            // 서로 다른 폭의 층이 어긋나게 만나도록 한다. 원래 흙색은 남기고 잔점의 대비만 줄인다.
            int top = 9 + Math.Abs(Mod(x, 97) - 48) / 8 + Math.Abs(Mod(x + 7, 41) - 20) / 6;
            int foot = 26 + Math.Abs(Mod(x + 31, 133) - 66) / 11 - Math.Abs(Mod(x, 39) - 19) / 5;
            Color32 tone = row <= top ? new Color32(163, 106, 76, 255)
                : row <= foot ? new Color32(133, 86, 65, 255) : new Color32(111, 67, 53, 255);
            Color32 wall = Color32.Lerp(clay, tone, 0.64f);
            int seam = row <= top + 1 ? row - top : row - foot;
            if (seam == 0 || row == 1 || row == BurrowShape.k_WallHeight)
            {
                return Color32.Lerp(wall, k_Shade, 0.55f);
            }
            if (seam == 1 || row == 2)
            {
                return Color32.Lerp(wall, new Color32(237, 187, 129, 255), 0.47f);
            }

            // 흙에 박힌 돌은 윗면만 밝고 아랫면은 그늘에 잠긴다.
            int block = Mod(x, 107);
            int dx = Math.Abs(block - (row < top ? 27 : 73));
            int dy = row - (row < top ? top / 2 : (top + foot) / 2);
            if (dx + Math.Abs(dy) * 2 < 7 && dx < 6)
            {
                return dy < 0 ? new Color32(199, 150, 111, 255)
                    : dy > 0 ? new Color32(90, 57, 48, 255) : new Color32(157, 110, 85, 255);
            }
            return row > BurrowShape.k_WallHeight - 4 ? Color32.Lerp(wall, k_Shade, 0.35f) : wall;
        }

        // 벽 바로 밑과 양옆을 따라 눌린 흙. 복구한 마루 위에도 같은 그늘이 진다.
        private static Color32 FloorShade(BurrowShape.Result shape, int x, int y, Color32 tile)
        {
            bool[,] mask = shape.Mask;
            int[,] face = shape.WallRow;
            if (y >= 2 && face[x, y - 2] > 0)
            {
                return Color32.Lerp(tile, k_Shade, face[x, y - 1] > 0 ? 0.4f : 0.28f);
            }
            if (y >= 9 && face[x, y - 9] > 0)
            {
                int reach = 5 + Math.Abs(Mod(shape.OriginX + x, 38) - 19) / 5;
                return Color32.Lerp(tile, k_Shade, face[x, y - reach] > 0 ? 0.17f : 0.07f);
            }
            if ((x >= 2 && !mask[x - 2, y]) || (x + 2 < shape.Width && !mask[x + 2, y]))
            {
                return Color32.Lerp(tile, k_Shade, 0.23f);
            }
            if ((x >= 5 && !mask[x - 5, y]) || (x + 5 < shape.Width && !mask[x + 5, y])
                || (y + 3 < shape.Height && !mask[x, y + 3]))
            {
                return Color32.Lerp(tile, k_Shade, 0.10f);
            }
            return tile;
        }

        // 굴 기준 좌표를 써서 확장할 때 기존 흙층이 움직이지 않는다.
        private static Color32 CutEdge(BurrowShape.Result shape, int[,] distance, int x, int y, Color32 earth)
        {
            int d = distance[x, y];
            if (d > k_EdgeWidth)
            {
                return earth;
            }

            int u = x + shape.OriginX;
            int v = y + shape.OriginY;
            int swell = Math.Abs(Mod(u + v, 53) - 26) / 7 + Math.Abs(Mod(u - v, 23) - 11) / 5;
            int lip = 5 + swell;
            if (d > lip + 3)
            {
                return earth;
            }

            if (d == 1)
            {
                return k_Shade;
            }
            if (d > lip)
            {
                return Color32.Lerp(earth, k_Shade, d == lip + 1 ? 0.84f : 0.32f);
            }

            // 위쪽 단면은 빛을 받고 앞쪽은 아래로 흙이 드러난다.
            bool front = y >= d && shape.Mask[x, y - d];
            bool back = y + d < shape.Height && shape.Mask[x, y + d];
            int along = front || back ? u : v;
            int depth = back ? lip - d + 2 : d;
            int crack = Mod(along + depth / 3 + Math.Abs(Mod(along, 79) - 39) / 4, 29);
            if (depth == 2 || (depth == 3 && swell >= 3 && crack > 4))
            {
                return new Color32(216, 155, 105, 255);
            }
            if (depth >= lip - 1 || (crack == 0 && depth >= 4))
            {
                return new Color32(92, 55, 48, 255);
            }
            return depth <= 4 ? new Color32(169, 106, 76, 255) : new Color32(130, 76, 59, 255);
        }

        // 앞뒤 두 번 훑어 가장 가까운 방까지의 8방향 거리를 구한다.
        private static int[,] LedgeDistance(bool[,] mask)
        {
            int w = mask.GetLength(0);
            int h = mask.GetLength(1);
            int[,] distance = new int[w, h];
            for (int pass = 0; pass < 2; pass++)
            {
                int step = pass == 0 ? 1 : -1;
                for (int y = pass == 0 ? 0 : h - 1; y >= 0 && y < h; y += step)
                {
                    for (int x = pass == 0 ? 0 : w - 1; x >= 0 && x < w; x += step)
                    {
                        if (mask[x, y])
                        {
                            continue;
                        }
                        int d = pass == 0 ? k_EdgeWidth + 1 : distance[x, y];
                        if (x - step >= 0 && x - step < w)
                        {
                            d = Math.Min(d, distance[x - step, y] + 1);
                        }
                        if (y - step >= 0 && y - step < h)
                        {
                            for (int nx = Math.Max(0, x - 1); nx <= Math.Min(w - 1, x + 1); nx++)
                            {
                                d = Math.Min(d, distance[nx, y - step] + 1);
                            }
                        }
                        distance[x, y] = d;
                    }
                }
            }
            return distance;
        }

        private static int Mod(int value, int period)
        {
            int m = value % period;
            return m < 0 ? m + period : m;
        }
    }
}
