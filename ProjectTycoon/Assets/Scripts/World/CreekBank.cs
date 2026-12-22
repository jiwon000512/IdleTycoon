using System;
using UnityEngine;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    // 설계 81. 광장 물가의 단면과 물에 잠긴 부분을 물결 프레임 공통으로 그린다.
    internal sealed class CreekBank
    {
        private const int k_Radius = 16;
        private const int k_StampWidth = 24;
        private const int k_StampHeight = 18;
        // shore_details의 왼쪽부터 순서대로
        private enum Detail { Boulder, Moss, Pebbles, Sandstone, Grass, Roots, Submerged, Shells }

        private readonly BurrowShape.Result m_shape;
        private readonly bool[,] m_water;
        private readonly Color32[] m_pixels;
        private readonly byte[] m_distance;
        private readonly int m_top;

        internal CreekBank(BurrowShape.Result shape, bool[,] water, Color32[] pixels)
        {
            m_shape = shape;
            m_water = water;
            m_pixels = pixels;
            m_distance = new byte[pixels.Length];
            m_top = Math.Max(0, BurrowShape.k_EntranceFloorTop - shape.OriginY);
        }

        internal void Paint(Color32[] details)
        {
            int w = m_shape.Width;
            int h = m_shape.Height;
            Array.Fill(m_distance, byte.MaxValue);
            for (int y = m_top; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (!m_water[x, y] || (x > 0 && m_water[x - 1, y] && x + 1 < w && m_water[x + 1, y]
                        && y > 0 && m_water[x, y - 1] && y + 1 < h && m_water[x, y + 1]))
                    {
                        continue;
                    }

                    Measure(x, y);
                }
            }

            for (int y = m_top; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int square = m_distance[y * w + x];
                    if (square == byte.MaxValue || !m_shape.IsFloor(x, y))
                    {
                        continue;
                    }

                    int wx = m_shape.OriginX + x;
                    int wy = m_shape.OriginY + y;
                    float sand = Sand(wx, wy);
                    float facing = (Depth(x, y + 3) - Depth(x, y - 3)) / 6f;
                    int grain = Hash(wx >> 1, wy >> 1);
                    int d = (int)(MathF.Sqrt(square) + 0.5f);
                    m_pixels[(h - 1 - y) * w + x] = m_water[x, y]
                        ? Shallows(d, facing, sand, grain)
                        : Soil(wx, wy, d, facing, sand, grain);
                }
            }

            Scatter(details);
        }

        // 경계에서 16칸 안쪽만 가장 가까운 물가까지의 거리 제곱을 남긴다.
        private void Measure(int x, int y)
        {
            int w = m_shape.Width;
            int endX = Math.Min(w, x + k_Radius);
            int endY = Math.Min(m_shape.Height, y + k_Radius);
            for (int j = Math.Max(0, y - k_Radius + 1); j < endY; j++)
            {
                int dy = (j - y) * (j - y);
                for (int i = Math.Max(0, x - k_Radius + 1); i < endX; i++)
                {
                    int square = dy + (i - x) * (i - x);
                    int index = j * w + i;
                    if (square < m_distance[index])
                    {
                        m_distance[index] = (byte)square;
                    }
                }
            }
        }

        private float Depth(int x, int y)
        {
            x = Math.Clamp(x, 0, m_shape.Width - 1);
            y = Math.Clamp(y, 0, m_shape.Height - 1);
            float d = MathF.Sqrt(m_distance[y * m_shape.Width + x]);
            return m_water[x, y] ? d : -d;
        }

        private static float Sand(int x, int y)
        {
            float bend = MathF.Sin(y * 0.025f + x * 0.031f) + 0.29f * MathF.Sin(y * 0.057f - x * 0.028f)
                + 0.19f * MathF.Sin(y * 0.015f + x * 0.083f);
            return Math.Clamp((int)((-bend - 0.04f) * 5f), 0, 4) * 0.25f;
        }

        private static int Hash(int x, int y)
        {
            uint n = unchecked((uint)(x * 1619 + y * 31337));
            n = unchecked((n ^ (n >> 13)) * 0x85ebca6bu);
            return (int)((n ^ (n >> 16)) & 0x7fffffff);
        }

        // 화면 위쪽 둑은 땅의 단면이 보이고 아래쪽은 윗면만 보인다.
        private static Color32 Soil(int x, int y, int d, float facing, float sand, int grain)
        {
            int clod = Hash(x >> 3, y >> 3);
            int height = (int)(8 + 4.5f * facing + clod % 3 - 1 + 1.6f * MathF.Sin(x * 0.14f + y * 0.10f));
            int lip = height - d;
            Color32 earth;
            if (lip < -2)
            {
                earth = default;
            }
            else if (lip < 0)
            {
                earth = grain % 3 == 0 ? new Color32(195, 142, 98, 255) : default;
            }
            else if (lip == 0)
            {
                earth = new Color32(206, 149, 107, 255);
            }
            else if (d == 1 || lip == 1)
            {
                earth = new Color32(70, 43, 42, 255);
            }
            else if (d <= 2 + clod % 2)
            {
                earth = new Color32(87, 58, 53, 255);
            }
            else
            {
                int layer = Hash(x >> 3, y >> 1) % 5;
                earth = layer == 0 ? new Color32(104, 63, 50, 255)
                    : grain % 4 == 0 ? new Color32(173, 109, 70, 255)
                    : new Color32(139, 83, 58, 255);
            }

            if (sand <= 0f)
            {
                return earth;
            }
            int reach = 8 + clod % 5 + grain % 2;
            Color32 beach = d > reach ? default
                : d <= 1 ? new Color32(145, 110, 77, 255)
                : d <= 3 ? new Color32(187, 137, 88, 255)
                : d >= reach - 2 ? new Color32(192, 139, 92, 255)
                : grain % 5 == 0 ? new Color32(238, 192, 130, 255)
                : new Color32(217, 168, 109, 255);
            if (earth.a == 0 || beach.a == 0)
            {
                return grain % 16 < sand * 16 ? beach : earth;
            }
            return Color32.Lerp(earth, beach, sand);
        }

        // 물 쪽 알파는 물결 위에 남을 안료의 비율이다.
        private static Color32 Shallows(int d, float facing, float sand, int grain)
        {
            int shadow = (int)(2.7f + facing * 1.5f);
            Color32 tint = d < shadow ? new Color32(25, 60, 63, 224)
                : d <= shadow + 1 ? new Color32(33, 85, 87, 155)
                : new Color32(85, 166, 150, (byte)(d < 8 ? 48 : 0));
            Color32 shoal = d == 0 && grain % 3 != 0 ? new Color32(219, 228, 183, 218)
                : d <= 2 ? new Color32(141, 192, 154, 184)
                : new Color32(113, 185, 157, (byte)(d < 6 ? 132 : d < 10 ? 72 : 0));
            return Color32.Lerp(tint, shoal, sand);
        }

        // 양쪽 물가를 따로 나눠 구간마다 한 자리씩 어긋나게 둔다.
        // 둑 끝이 내려가도 그 위쪽 행의 장식은 다시 뽑히지 않는다.
        private void Scatter(Color32[] details)
        {
            const int span = 37;
            for (int y = m_top; y < m_shape.Height; y++)
            {
                int wy = m_shape.OriginY + y;
                for (int side = -1; side <= 1; side += 2)
                {
                    if (wy % span != 9 + Hash(side * 17, wy / span) % 19)
                    {
                        continue;
                    }

                    int x = side < 0 ? 0 : m_shape.Width - 1;
                    while (x >= 0 && x < m_shape.Width && !m_water[x, y])
                    {
                        x -= side;
                    }
                    if (x >= 0 && x < m_shape.Width)
                    {
                        Place(x, y, details);
                    }
                }
            }
        }

        private void Place(int edgeX, int edgeY, Color32[] details)
        {
            int wx = m_shape.OriginX + edgeX;
            int wy = m_shape.OriginY + edgeY;
            int kind = Hash(wx, wy + 9) % 10;
            Detail id = Sand(wx, wy) > 0.5f
                ? kind < 4 ? Detail.Submerged : kind < 8 ? Detail.Sandstone : Detail.Shells
                : kind switch
                {
                    0 or 9 => Detail.Boulder,
                    1 => Detail.Moss,
                    2 or 3 => Detail.Pebbles,
                    4 or 5 => Detail.Grass,
                    6 or 7 => Detail.Roots,
                    _ => Detail.Submerged
                };
            float dx = (Depth(edgeX + 3, edgeY) - Depth(edgeX - 3, edgeY)) / 6f;
            float dy = (Depth(edgeX, edgeY + 3) - Depth(edgeX, edgeY - 3)) / 6f;
            int offset = id switch
            {
                Detail.Submerged => 8,
                Detail.Sandstone or Detail.Shells => -6,
                Detail.Grass or Detail.Roots => -5,
                _ => -2
            };
            int x = edgeX + (int)MathF.Round(dx * offset);
            int y = edgeY + (int)MathF.Round(dy * offset) + (id == Detail.Grass || id == Detail.Roots ? 6 : 3);
            Stamp(x, y, id, details);
        }

        // 시트의 한 칸은 아래 가운데가 기준점. 물속 자갈 위로도 물결이 비친다.
        private void Stamp(int x, int y, Detail id, Color32[] details)
        {
            int w = m_shape.Width;
            int h = m_shape.Height;
            for (int row = 0; row < k_StampHeight; row++)
            {
                int py = y - row;
                if (py < m_top || py >= h)
                {
                    continue;
                }
                for (int col = 0; col < k_StampWidth; col++)
                {
                    Color32 paint = details[(row * 8 + (int)id) * k_StampWidth + col];
                    int px = x + col - k_StampWidth / 2;
                    if (paint.a == 0 || px < 0 || px >= w || !m_shape.IsFloor(px, py))
                    {
                        continue;
                    }
                    int index = (h - 1 - py) * w + px;
                    if ((id == Detail.Boulder || id == Detail.Moss) && row < 5 && py + 2 < h
                        && m_water[px, py + 2] && m_pixels[index - 2 * w].a < 255)
                    {
                        m_pixels[index - 2 * w] = new Color32(19, 63, 67, 198);
                    }
                    if (id == Detail.Submerged)
                    {
                        if (!m_water[px, py])
                        {
                            continue;
                        }
                        paint.a = 211;
                    }
                    m_pixels[index] = paint;
                }
            }
        }
    }
}
