using UnityEngine;

namespace ZooTycoon.World
{
    // 진열대에는 남은 빵을 세 개까지 놓고 정확한 수량은 옆 팻말에서 보여 준다.
    public sealed class ShelfView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer m_body;
        [SerializeField] private SpriteRenderer m_icon;
        private SpriteRenderer m_left;
        private SpriteRenderer m_right;
        [Tooltip("빵 밑이 앉는 높이(유닛, 진열대 발끝 기준) = 빵 상자 바닥(천 위, Source~/make_shop_props.py)")]
        [SerializeField] private float m_seat = 0.575f;

        // 빵 그림 자리(월드). 설계 10: 웜뱃이 채울 때 빵이 날아가는 곳
        public Vector3 IconPosition => !m_icon.enabled && m_right.enabled ? m_right.transform.position : m_icon.transform.position;
        // 편집 모드 외곽선을 붙일 몸체
        public SpriteRenderer Body => m_body;

        private void Awake()
        {
            m_left = Instantiate(m_icon, transform);
            m_right = Instantiate(m_icon, transform);
            m_icon.sortingOrder++;
        }

        public void Bounce()
        {
            StartCoroutine(Fx.Bounce(m_body.transform));
        }

        public void Show(Sprite icon, int stock)
        {
            m_icon.enabled = stock == 1 || stock >= 3;
            m_left.enabled = m_right.enabled = stock >= 2;
            m_icon.sprite = m_left.sprite = m_right.sprite = icon;

            // 빵마다 키가 달라 밑을 아랫판에 앉힌다(가운데 맞춤이면 작은 빵이 칸 안에 뜬다)
            if (icon != null)
            {
                m_icon.transform.localPosition = new Vector3(0f, m_seat - icon.bounds.min.y, 0f);
                // 케이크와 크루아상은 식빵보다 넓다. 양 끝이 받침을 벗어나지 않게 한다.
                float offset = 0.6125f - icon.bounds.extents.x;
                float lift = stock >= 3 ? 0.075f : 0f;
                m_left.transform.localPosition = m_icon.transform.localPosition + new Vector3(-offset, lift, 0f);
                m_right.transform.localPosition = m_icon.transform.localPosition + new Vector3(offset, lift, 0f);
            }
        }
    }
}
