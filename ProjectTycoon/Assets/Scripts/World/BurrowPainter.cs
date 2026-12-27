using System;
using System.Collections.Generic;
using UnityEngine;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    // 굴 격자 설계 v0.5 3장: BurrowShape 마스크를 텍스처 한 장으로 칠한다(한 칸 = 1픽셀, PPU = BurrowShape.k_PixelsPerUnit, Point).
    // 마스크 안 = 바닥 타일(띠는 윗벽 면), 밖 = 벽 타일, 마스크 바깥 여섯 칸 = 턱(k_Ledge, 8방향 거리마다 색. 아트방 목업과 같은 팽창).
    // 굴 환경 A2: 띠(WallRow)는 wall_face를 행은 띠 윗변부터, 열은 굴 원점 기준 칸 x로 샘플해 지층이 곧은 가로줄로 이어진다
    // 타일은 굴 원점 기준 칸 좌표로 샘플해 흙 배경(같은 타일을 원점에 맞춰 깐 것)과 이음새 없이 이어진다
    public static class BurrowPainter
    {
        // 굴 환경 A2 턱(2026-09-24 사용자 선택): 거리 1·6 = 선, 2~5 = 턱(입구 아치 턱과 같은 색)
        private static readonly Color32[] k_Ledge =
        {
            new Color32(52, 32, 32, 255),
            new Color32(168, 120, 96, 255),
            new Color32(168, 120, 96, 255),
            new Color32(168, 120, 96, 255),
            new Color32(168, 120, 96, 255),
            new Color32(52, 32, 32, 255),
        };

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
            var end = hill ? area.Spring : area.Tunnel;
            Color32 soil = hill ? new Color32(184, 152, 119, 255) : new Color32(211, 162, 116, 255);
            Color32 grass = hill ? new Color32(105, 133, 91, 255) : new Color32(150, 159, 90, 255);
            Color32 moss = hill ? new Color32(79, 108, 80, 255) : new Color32(113, 132, 76, 255);
            const float unit = BurrowShape.k_PixelsPerUnit;
            for (int row = 0; row < shape.Height; row++)
            {
                float y = -(shape.OriginY + row) / unit;
                float center = Mathf.Sin((y + 1.5f) * 1.1f) * (hill ? -0.31f : 0.27f);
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
        public static Color32[] Pixels(BurrowShape.Result shape, Textures t)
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

                    if (ledge[x, y] > 0)
                    {
                        int step = ledge[x, y];
                        color = k_Ledge[step - 1];
                        if (step > 1 && step < k_Ledge.Length)
                        {
                            // 윗단에 빛이 닿고 아래 단은 어두워지는 끊긴 점토 층.
                            bool lower = y >= step && mask[x, y - step];
                            bool upper = y + step < h && mask[x, y + step];
                            bool side = !lower && !upper;
                            int along = side ? shape.OriginY + y : shape.OriginX + x;
                            int join = Mod(along + (side ? 5 : 0), 23);
                            int depth = lower ? step : k_Ledge.Length + 1 - step;
                            if (join == 0 && depth >= 3 || depth == 5)
                            {
                                color = new Color32(114, 71, 59, 255);
                            }
                            else if (depth == 2 || (join == 1 && depth == 3))
                            {
                                color = new Color32(211, 158, 113, 255);
                            }
                        }
                    }
                    else if (mask[x, y] && row > 0)
                    {
                        color = EarthenWall(color, shape.OriginX + x, row);
                    }
                    else if (mask[x, y])
                    {
                        // 바닥이 흙벽에 닿는 곳만 눌러 준다. 땅을 넓히면 그늘도 벽을 따라간다.
                        if (y >= 2 && shape.WallRow[x, y - 2] > 0)
                        {
                            color = Color32.Lerp(color, k_Ledge[0], shape.WallRow[x, y - 1] > 0 ? 0.28f : 0.16f);
                        }
                        else if (y >= 6 && shape.WallRow[x, y - 6] > 0)
                        {
                            color = Color32.Lerp(color, k_Ledge[0], 0.10f);
                        }
                        else if ((x > 1 && !mask[x - 2, y]) || (x + 2 < w && !mask[x + 2, y]))
                        {
                            color = Color32.Lerp(color, k_Ledge[0], 0.14f);
                        }
                    }

                    pixels[(h - 1 - y) * w + x] = color;
                }
            }

            return pixels;
        }

        // 타일 경계에서 끊기지 않게 굴의 절대 좌표로 지층과 박힌 돌의 위치를 정한다.
        private static Color32 EarthenWall(Color32 clay, int x, int row)
        {
            int wave = Mathf.Abs(Mod(x, 94) - 47) / 7 + Mathf.Abs(Mod(x, 38) - 19) / 6;
            int seam = row - 10 - wave;
            int band = row < 22 ? 0 : 1;
            int dx = Mathf.Abs(Mod(x + band * 37, 83) - 41);
            int dy = row - (band == 0 ? 10 : 31);
            int depth = Mathf.Max(dx - 5, Mathf.Abs(dy) * 2 - 5);
            if (depth <= 0 && dx + Mathf.Abs(dy) * 2 < 8)
            {
                Color32 stone = dy < 0 ? new Color32(201, 159, 127, 255)
                    : dy > 0 ? new Color32(97, 65, 56, 255) : new Color32(151, 116, 98, 255);
                return Color32.Lerp(clay, stone, 0.8f);
            }
            if (seam == 0 || seam == 14)
            {
                return Color32.Lerp(clay, k_Ledge[0], 0.25f);
            }
            if (seam == 1 || seam == 15)
            {
                return Color32.Lerp(clay, new Color32(237, 187, 129, 255), 0.24f);
            }
            return seam > 14 ? Color32.Lerp(clay, k_Ledge[0], 0.11f) : clay;
        }

        // 방 밖 칸의 방까지 8방향 거리(1 ~ 턱 두께), 방 안·먼 곳은 0. 한 겹씩 넓힌다
        private static int[,] LedgeDistance(bool[,] mask)
        {
            int w = mask.GetLength(0);
            int h = mask.GetLength(1);
            int[,] distance = new int[w, h];

            for (int k = 1; k <= k_Ledge.Length; k++)
            {
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        if (!mask[x, y] && distance[x, y] == 0 && Near(mask, distance, x, y, k - 1))
                        {
                            distance[x, y] = k;
                        }
                    }
                }
            }

            return distance;
        }

        // 8방향 이웃 중 거리 d인 칸이 있나(d = 0이면 방 안 칸)
        private static bool Near(bool[,] mask, int[,] distance, int x, int y, int d)
        {
            for (int ny = Math.Max(y - 1, 0); ny <= Math.Min(y + 1, mask.GetLength(1) - 1); ny++)
            {
                for (int nx = Math.Max(x - 1, 0); nx <= Math.Min(x + 1, mask.GetLength(0) - 1); nx++)
                {
                    if (d == 0 ? mask[nx, ny] : !mask[nx, ny] && distance[nx, ny] == d)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static int Mod(int value, int period)
        {
            int m = value % period;
            return m < 0 ? m + period : m;
        }
    }
}
