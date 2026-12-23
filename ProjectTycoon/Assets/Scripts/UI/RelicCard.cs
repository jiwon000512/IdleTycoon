using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZooTycoon.UI
{
    // 설계 31 · 32: 유물 카드 하나(좌판 후보 · 유물 화면의 칸 · 격자 · 정보 줄이 같은 모양, 없는 글은 비워 둔다)
    [Serializable]
    public sealed class RelicCard
    {
        public sealed class Data
        {
            public string IconPath;
            public string Name;
            public string Effect;
            public int Stars;
            public bool Owned = true;
            public bool Selected;
            public string Badge;
        }

        // 못 모은 유물과 카드 뒷면은 외곽선 색 그림자
        public static readonly Color k_Shadow = new Color32(0x34, 0x20, 0x20, 90);

        public RectTransform Root;
        public Button Button;
        public Image Frame;
        public Image Icon;
        public Image[] Stars;
        public TextMeshProUGUI Name;
        public TextMeshProUGUI Effect;
        public GameObject Badge;
        public TextMeshProUGUI BadgeText;

        private Sprite m_emptyStar;

        public void SetStar(Image star, bool filled)
        {
            if (!filled && m_emptyStar == null)
            {
                m_emptyStar = Resources.Load<Sprite>("Sprites/Controls/star_empty");
            }

            // 채울 때는 프리팹에 지정한 금색 별로 돌아간다.
            star.overrideSprite = filled ? null : m_emptyStar;
        }

        // data가 null이면 빈 칸(아이콘 · 별 · 글을 숨김)
        public void Set(Data data, Sprite chip, Sprite chipSelected)
        {
            bool has = data != null;
            Icon.enabled = has;
            Icon.sprite = has ? Resources.Load<Sprite>(data.IconPath) : null;
            Icon.color = has && data.Owned ? Color.white : k_Shadow;

            if (Frame != null)
            {
                Frame.sprite = has && data.Selected ? chipSelected : chip;
            }

            for (int i = 0; i < Stars.Length; i++)
            {
                Stars[i].enabled = has;
                Stars[i].color = Color.white;
                SetStar(Stars[i], has && i < data.Stars);
            }

            if (Name != null)
            {
                Name.text = has ? data.Name : string.Empty;
            }

            if (Effect != null)
            {
                Effect.text = has ? data.Effect : string.Empty;
            }

            if (Badge != null)
            {
                Badge.SetActive(has && !string.IsNullOrEmpty(data.Badge));
                BadgeText.text = has ? data.Badge : string.Empty;
            }
        }

        public void SetAlpha(float alpha)
        {
            foreach (Graphic graphic in Root.GetComponentsInChildren<Graphic>())
            {
                Color color = graphic.color;
                color.a = graphic == Icon || Array.IndexOf(Stars, graphic) >= 0 ? Mathf.Min(color.a, alpha) : alpha;
                graphic.color = color;
            }
        }
    }
}
