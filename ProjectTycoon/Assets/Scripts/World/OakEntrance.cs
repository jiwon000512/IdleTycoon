using UnityEngine;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    // 입구 줄은 파도 움직이지 않는다. 바닥을 다시 칠할 때도 등과 뿌리는 한 번만 만든다.
    internal sealed class OakEntrance
    {
        private const string k_Path = "Sprites/Interiors/oak_";
        private readonly Transform m_lamps;
        private readonly SpriteRenderer[] m_halos = new SpriteRenderer[2];
        public Texture2D Floor { get; } = Resources.Load<Texture2D>(k_Path + "clay");
        public Texture2D Earth { get; } = Resources.Load<Texture2D>(k_Path + "earth");

        public OakEntrance(Transform room, float center)
        {
            SpriteRenderer backdrop = room.Find("Backdrop").GetComponent<SpriteRenderer>();
            Vector2 size = backdrop.size;
            backdrop.sprite = Resources.Load<Sprite>(k_Path + "earth");
            backdrop.size = size;

            float sill = -BurrowShape.k_EntranceFloorTop / BurrowShape.k_PixelsPerUnit;
            m_lamps = new GameObject("OakLamps").transform;
            m_lamps.SetParent(room, false);
            m_lamps.localPosition = new Vector3(center, sill, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                SpriteRenderer lamp = Put(m_lamps, "lamp", 0f, 0.22f, -1992);
                m_halos[side < 0 ? 0 : 1] = Put(lamp.transform, "light", 0f, 0.26f, -1997);
                Put(room, "canopy", center + side * 3.45f, side < 0 ? -0.84f : -0.63f, -1998).flipX = side > 0;
            }
            Light(true, false);
            Put(room, "moss", center - 2.04f, -0.32f, -1999);
        }

        public void Light(bool lit, bool onArch)
        {
            m_lamps.gameObject.SetActive(lit);
            // 제빵사 장식과 칠판이 들어오면 아치 양 기둥에 등불을 옮겨 단다.
            float offset = onArch ? 0.6125f : 1.275f;
            for (int i = 0; i < m_halos.Length; i++)
            {
                SpriteRenderer halo = m_halos[i];
                halo.transform.parent.localPosition = new Vector3(i == 0 ? -offset : offset, onArch ? 0.1375f : 0.225f, 0f);
                halo.sortingOrder = onArch ? -1993 : -1997;
                halo.color = new Color(1f, 1f, 1f, onArch ? 0.38f : 1f);
            }
        }

        public static SpriteRenderer Put(Transform parent, string part, float x, float y, int order)
        {
            Sprite sprite = Resources.Load<Sprite>(k_Path + part);
            SpriteRenderer renderer = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.transform.localPosition = new Vector3(x, y, 0f);
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            return renderer;
        }
    }
}
