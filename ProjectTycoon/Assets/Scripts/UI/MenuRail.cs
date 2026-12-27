using System.Collections.Generic;
using UnityEngine;

namespace ZooTycoon.UI
{
    // 설계 55: 오른쪽 메뉴 줄. 단추는 각 화면에 그대로 두고, 단추마다 자리 칸(부모)을 씌워 켜진 것만 위에서부터 차례로 쌓는다(꺼진 단추는 자리를 남기지 않음).
    // 칸을 줄여 k_Size로 보인다(지금은 132px 그림을 줄여 씀 — 104px 그림이 오면 배수 1). 톡 튀기(UiFx.Pulse)는 단추 자신의 크기라 칸과 겹치지 않는다
    public sealed class MenuRail : MonoBehaviour
    {
        private const float k_Size = 104f;
        private const float k_Gap = 20f;
        private const float k_Margin = 16f;

        private readonly List<RectTransform> m_items = new List<RectTransform>();
        private readonly List<RectTransform> m_slots = new List<RectTransform>();

        private RectTransform m_topBar;
        private RectTransform m_note;
        private RectTransform m_location;
#if UNITY_STANDALONE
        private RectTransform m_goal;
        private Vector2 m_locationRest;
#endif
        private bool m_horizontal;
        private Rect m_safeArea;
        private Vector2Int m_screen;

        public void BindTop(RectTransform topBar, RectTransform note, RectTransform location)
        {
            m_topBar = topBar;
            m_note = note;
            m_location = location;
#if UNITY_STANDALONE
            m_locationRest = location.anchoredPosition;
            m_goal = (RectTransform)topBar.GetComponent<TopBarView>().Quest.transform;
#else
            m_horizontal = false;
#endif
            FitTop();
        }

        // 전체 화면을 쓰는 월드와 터치 영역은 그대로 두고 목표 · 점원 줄 · 주민 쪽지만 함께 내린다.
        private void FitTop()
        {
            Rect safe = Screen.safeArea;
            Vector2Int screen = new Vector2Int(Screen.width, Screen.height);
            if (screen.y <= 0 || (screen == m_screen && safe == m_safeArea))
            {
                return;
            }

            m_screen = screen;
            m_safeArea = safe;
            float top = safe.height > 0f ? safe.yMax : screen.y;
            foreach (Rect cutout in Screen.cutouts)
            {
                if (cutout.yMin > screen.y * 0.5f)
                {
                    top = Mathf.Min(top, cutout.yMin);
                }
            }

            SetTop(Mathf.Clamp01(top / screen.y));
        }

        private void SetTop(float top)
        {
            m_topBar.anchorMax = new Vector2(1f, top);
            m_location.anchorMin = m_location.anchorMax = new Vector2(0f, top);
            m_note.anchorMin = m_note.anchorMax = new Vector2(m_note.anchorMax.x, top);
        }

        // 위에서부터 부른 차례대로 쌓는다
        public void Add(RectTransform item)
        {
            RectTransform slot = new GameObject(item.name + "Slot", typeof(RectTransform)).GetComponent<RectTransform>();
            slot.SetParent(item.parent, false);
            slot.SetSiblingIndex(item.GetSiblingIndex());
            slot.anchorMin = slot.anchorMax = slot.pivot = Vector2.one;
            slot.sizeDelta = item.rect.size;
            item.SetParent(slot, false);
            item.anchorMin = item.anchorMax = item.pivot = new Vector2(0.5f, 0.5f);
            item.anchoredPosition = Vector2.zero;
            m_items.Add(item);
            m_slots.Add(slot);
        }

        private void LateUpdate()
        {
            FitTop();
#if UNITY_STANDALONE
            // 아주 좁은 창에서는 원래 세로 줄로 돌려 목표 카드 자리를 비운다.
            float width = m_topBar.rect.width;
            bool horizontal = width >= 2160f;
            // 가운데는 출입구와 평가 간판이 보이도록 비워 둔다.
            float goalX = width >= 2800f ? Mathf.Max(0.32f, (760f + m_goal.rect.width * 0.5f) / width) : 0.5f;
            if (!Mathf.Approximately(m_goal.anchorMin.x, goalX))
            {
                m_goal.anchorMin = m_goal.anchorMax = new Vector2(goalX, 1f);
            }
            if (horizontal != m_horizontal)
            {
                m_horizontal = horizontal;
                m_location.anchoredPosition = horizontal ? new Vector2(400f, -k_Margin) : m_locationRest;
            }
#endif
            float offset = -k_Margin;

            for (int i = 0; i < m_items.Count; i++)
            {
                RectTransform item = m_items[i];

                if (!item.gameObject.activeSelf)
                {
                    continue;
                }

                float scale = m_horizontal ? 1f : k_Size / item.rect.width;
                RectTransform slot = m_slots[i];
                // 우편은 이미 내려간 상단 바의 자식이다.
                slot.anchorMin = slot.anchorMax = slot.parent == m_topBar ? Vector2.one : m_topBar.anchorMax;
                slot.localScale = new Vector3(scale, scale, 1f);
                slot.anchoredPosition = m_horizontal ? new Vector2(offset, -k_Margin) : new Vector2(-k_Margin, offset);
                offset -= (m_horizontal ? item.rect.width : item.rect.height * scale) + k_Gap;
            }
        }
    }
}
