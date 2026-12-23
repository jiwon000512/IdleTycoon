using UnityEngine;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    // 빈 땅과 파낼 벽은 원래 색을 유지한다. 가게 안쪽에만 바닥을 깔고 기존 입구 여백에 소품을 둔다.
    internal sealed class ShopInterior
    {
        private readonly bool m_bakery;
        private readonly Transform m_parent;
        private readonly Transform m_props;
        public bool Restored { get; private set; }
        public static readonly Color Worn = new Color32(197, 169, 143, 255);

        public static void SetProps(Transform props, int count)
        {
            for (int i = 0; i < props.childCount; i++)
            {
                props.GetChild(i).gameObject.SetActive(i < count);
            }
        }
        private readonly SpriteRenderer m_display;
        private readonly SpriteRenderer m_cloth;
        private readonly SpriteRenderer m_gift;
        private readonly SpriteRenderer[] m_lights = new SpriteRenderer[2];

        public ShopInterior(Transform parent, bool bakery)
        {
            m_parent = parent;
            m_bakery = bakery;
            m_props = bakery ? parent.Find("EntranceProps") : null;
            m_cloth = Put(bakery ? "Interiors/bakery_awning" : "Interiors/restaurant_noren", 0f, -0.73f, -1990);
            m_display = Put(bakery ? "Interiors/dough_board" : "Interiors/fishbowl", bakery ? -2.08f : -1.49f, -1.92f);
            m_gift = Put(bakery ? "Interiors/bread_basket" : "Interiors/teapot", bakery ? 1.49f : -2.49f, -1.78f);
            for (int i = 0; i < m_lights.Length; i++)
            {
                m_lights[i] = Put(bakery ? "Decor/lamp_globe" : "Decor/lamp_lantern", (i == 0 ? -1 : 1) * 2.96f, -1.53f, -1993);
            }
        }

        private SpriteRenderer Put(string path, float x, float y, int order = 0)
        {
            Sprite sprite = Resources.Load<Sprite>("Sprites/" + path);
            SpriteRenderer renderer = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(m_parent, false);
            renderer.transform.localPosition = new Vector3(x, y, 0f);
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            return renderer;
        }

        public Sprite Paint(BurrowShape.Result shape, Texture2D floor, Texture2D wall, Texture2D face, int stars, bool restored)
        {
            Restored = restored;
            if (!restored)
            {
                stars = 0;
            }
            if (m_props != null)
            {
                SetProps(m_props, restored ? 1 + stars : 0);
            }
            m_cloth.enabled = stars >= 5;
            m_display.enabled = restored && (!m_bakery || stars >= 1);
            m_gift.enabled = stars >= 3;
            m_lights[0].enabled = stars >= 4;
            m_lights[1].enabled = stars >= 4;
            if (!restored)
            {
                return BurrowPainter.Paint(shape, floor, wall, face);
            }
            Color32[] pixels = BurrowPainter.Pixels(shape, new BurrowPainter.Textures(floor, wall, face));
            for (int y = 0; y < shape.Height; y++)
            {
                for (int x = 0; x < shape.Width; x++)
                {
                    if (!shape.Mask[x, y] || shape.WallRow[x, y] != 0)
                    {
                        continue;
                    }
                    int u = x + shape.OriginX;
                    int v = y + shape.OriginY - BurrowShape.k_EntranceFloorTop;
                    int i = (shape.Height - 1 - y) * shape.Width + x;
                    pixels[i] = Surface(u, v, stars);
                }
            }
            return BurrowPainter.ToSprite(pixels, shape.Width, shape.Height);
        }

        private Color32 Surface(int u, int v, int stars)
        {
            // 중앙에는 옅은 무늬를 쓰고 양옆에만 색띠를 두른다.
            int edge = Mathf.Abs(u);
            Color32 accent = m_bakery ? new Color32(192, 72, 84, 255) : new Color32(58, 71, 133, 255);
            Color32 seam = m_bakery ? new Color32(172, 118, 81, 255) : new Color32(102, 143, 136, 255);
            Color32 light = m_bakery ? new Color32(237, 189, 135, 255) : new Color32(185, 210, 197, 255);
            if (stars >= 3 && (edge == 118 || edge == 125))
            {
                return accent;
            }
            if (stars >= 3 && edge > 118 && edge < 125)
            {
                return ((v / 6 + edge / 3) & 1) == 0 ? light : accent;
            }
            if (stars >= 2 && v >= 0 && v <= 36 && edge < 40)
            {
                int trim = Mathf.Min(40 - edge, 36 - v);
                return trim == 0 || trim == 3 || (trim == 1 && (edge + v) % 4 < 2)
                    || (trim > 6 && edge + Mathf.Abs(v - 16) % 16 == 10) ? light : accent;
            }

            int height = m_bakery ? 14 : 28;
            int width = m_bakery ? 60 : 28;
            int row = v / height;
            int x = (u + width * 100 + (m_bakery ? row * 23 : 14)) % width;
            int y = v % height;
            if (x == 0 || y == 0)
            {
                return seam;
            }
            if (y == 1 || (!m_bakery && x == 1))
            {
                return light;
            }
            int variation = ((row + (u + 3000 - x) / width) & 1) * 6;
            if (m_bakery)
            {
                int grain = (x + row * 17) % width;
                if ((y == 5 && grain >= 8 && grain <= 17) || (y == 10 && grain >= 35 && grain <= 49))
                {
                    variation -= 10;
                }
                return new Color32((byte)(216 + variation), (byte)(160 + variation), (byte)(112 + variation), 255);
            }
            if (Mathf.Min(x, width - x) + Mathf.Min(y, height - y) <= 5)
            {
                return seam;
            }
            return new Color32((byte)(145 + variation), (byte)(181 + variation), (byte)(172 + variation), 255);
        }
    }
}
