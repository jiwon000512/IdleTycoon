using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZooTycoon.UI
{
    // 설계 55·70: 가방의 창고·유물·낚시 도감. 고른 탭은 selected 그림.
    public sealed class BagTabs : MonoBehaviour
    {
        [SerializeField] private Button[] m_tabs;
        [SerializeField] private TextMeshProUGUI[] m_labels;
        [SerializeField] private Sprite m_normal;
        [SerializeField] private Sprite m_selected;

        private int m_current = -1;

        public event Action<int> Clicked;

        // 고른 탭을 또 누르면 그대로(유물 고른 것이 풀리지 않게, 2026-10-09 리뷰)
        private void Awake()
        {
            for (int i = 0; i < m_tabs.Length; i++)
            {
                int tab = i;
                m_tabs[i].onClick.AddListener(() =>
                {
                    if (tab != m_current)
                    {
                        Clicked?.Invoke(tab);
                    }
                });
            }
        }

        // 가로 가방은 탭도 그리드의 양 끝에 맞춘다. 유물 창이 쓰는 같은 탭은 그대로 둔다.
        internal void FitGrid(float width)
        {
            RectTransform first = (RectTransform)m_tabs[0].transform;
            RectTransform second = (RectTransform)m_tabs[1].transform;
            float gap = second.anchoredPosition.x - first.anchoredPosition.x - first.rect.width;
            float stride = (width + gap) / m_tabs.Length;
            for (int i = 0; i < m_tabs.Length; i++)
            {
                RectTransform tab = (RectTransform)m_tabs[i].transform;
                tab.anchoredPosition = new Vector2(i * stride, tab.anchoredPosition.y);
                tab.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, stride - gap);
            }
        }

        public void Show(int selected, string[] labels)
        {
            m_current = selected;

            for (int i = 0; i < m_tabs.Length; i++)
            {
                m_tabs[i].image.sprite = i == selected ? m_selected : m_normal;
                m_labels[i].text = labels[i];
            }
        }
    }
}
