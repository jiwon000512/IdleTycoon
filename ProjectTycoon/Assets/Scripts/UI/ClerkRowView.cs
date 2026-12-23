using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZooTycoon.UI
{
    public enum ClerkBadge
    {
        None,
        Working,
        Idling,
        Away,
        Empty,
    }

    // 점원 UI 폴리싱(2026-09-26 시안 D1 명찰 카드): 왼쪽 초상 틀(빈 자리는 점선 틀 + 「+」)과 그 아래 상태 배지, 가운데 이름(굵게) + 자리 알약 + 두 칸 표(ClerkStatView), 오른쪽 세로로 긴 버튼.
    // 정보 하나에 글 하나 — 「·」로 이어 붙이지 않는다
    public sealed class ClerkRowView : MonoBehaviour
    {
        private static readonly Color k_Working = new Color32(0x5D, 0x76, 0x4D, 255);
        private static readonly Color k_Idling = new Color32(0xD8, 0x78, 0x48, 255);
        private static readonly Color k_Away = new Color32(0x5B, 0x5A, 0xA8, 255);
        private static readonly Color k_Empty = new Color32(0x93, 0x83, 0x7C, 255);

        // 해고된 줄이 옅어지는 시간. 그 뒤 빈 자리로 바뀐다
        private const float k_LeaveSeconds = 0.2f;

        [SerializeField] private CanvasGroup m_group;
        [Tooltip("초상 틀: 빈 자리면 끈다(점선 틀 뒤에 겹쳐 눌림 때 드러나지 않게)")]
        [SerializeField] private GameObject m_frame;
        [SerializeField] private Image m_portrait;
        [SerializeField] private Button m_emptyFrame;   // 빈 자리 점선 틀: 눌러도 줄 버튼(고용)과 같다
        [SerializeField] private Image m_badge;
        [SerializeField] private TextMeshProUGUI m_badgeText;
        [SerializeField] private TextMeshProUGUI m_name;
        [SerializeField] private GameObject m_slotPill;
        [SerializeField] private TextMeshProUGUI m_slotText;
        [SerializeField] private ClerkStatView m_stat;
        [SerializeField] private Button m_button;
        [SerializeField] private TextMeshProUGUI m_buttonLabel;
        [Tooltip("설계 38: 만들 것 칩(구울 빵 · 심을 작물). 후보 줄 템플릿에는 없다")]
        [SerializeField] private Button m_product;
        [SerializeField] private Image m_productIcon;

        private Color? m_nameColor;
        private bool m_leaving;
        private ClerkPopupView.RowData m_nextData;
        private Sprite m_nextIcon;
        private Sprite m_nextProduct;

        public event Action<ClerkRowView> ButtonClicked;
        public event Action<ClerkRowView> ProductClicked;

        private void Awake()
        {
            m_button.onClick.AddListener(() => ButtonClicked?.Invoke(this));
            m_emptyFrame.onClick.AddListener(() => ButtonClicked?.Invoke(this));

            if (m_product != null)
            {
                m_product.onClick.AddListener(() => ProductClicked?.Invoke(this));
            }
        }

        private void OnDisable()
        {
            m_leaving = false;
            m_button.transform.localScale = Vector3.one;
        }

        public void PointButton()
        {
            StartCoroutine(UiFx.Point((RectTransform)m_button.transform));
        }

        // 옅어지는 동안 온 내용은 다 옅어진 뒤에 그린다
        public void Show(ClerkPopupView.RowData data, Sprite icon, Sprite product)
        {
            if (m_leaving)
            {
                m_nextData = data;
                m_nextIcon = icon;
                m_nextProduct = product;
                return;
            }

            // 만들 것 칩: 이름 줄에 들어가게 그림 1배(재료 창의 작은 상자와 같다)
            if (m_product != null)
            {
                m_product.gameObject.SetActive(product != null);
                m_productIcon.sprite = product;

                if (product != null)
                {
                    m_productIcon.rectTransform.sizeDelta = product.rect.size;
                }
            }

            m_portrait.sprite = icon;
            m_frame.SetActive(icon != null);
            m_emptyFrame.gameObject.SetActive(icon == null);
            if (m_badge != null)   // 후보 줄 템플릿에는 상태 배지가 없다
            {
                m_badge.gameObject.SetActive(data.Badge != ClerkBadge.None);
                m_badge.color = BadgeColor(data.Badge);
                m_badgeText.text = data.BadgeText ?? string.Empty;
            }
            m_name.text = data.Name;
            // 비활성 템플릿을 복제하면 첫 Show가 Awake보다 먼저 불린다.
            m_nameColor ??= m_name.color;
            m_name.color = data.Suggested ? new Color32(62, 122, 76, 255) : m_nameColor.Value;
            m_slotPill.SetActive(data.Slot != null);
            m_slotText.text = data.Slot ?? string.Empty;

            if (data.Skill >= 0)
            {
                m_stat.Show(data.SkillHeader, data.WageHeader, data.Skill, data.Wage);
            }
            else
            {
                m_stat.Hide();
            }

            // 세로 단추의 두 낱말은 한 줄씩 놓는다.
            m_buttonLabel.text = data.Button.Replace(' ', '\n');
            m_button.interactable = data.Enabled;
            m_emptyFrame.interactable = data.Enabled;
            gameObject.SetActive(true);
        }

        // 목록이 바뀔 때 줄이 차례로 나타난다
        public void Appear(float delay)
        {
            StopAllCoroutines();
            m_button.transform.localScale = Vector3.one;

            if (m_leaving)
            {
                m_leaving = false;

                if (m_nextData != null)
                {
                    Show(m_nextData, m_nextIcon, m_nextProduct);
                }
            }

            StartCoroutine(UiFx.Appear(m_group, null, default, delay));
        }

        // 해고: 줄이 옅어진 뒤 그동안 온 내용(빈 자리)으로 바뀌어 나타난다
        public void Leave()
        {
            if (m_leaving || !gameObject.activeInHierarchy)
            {
                return;
            }

            m_leaving = true;
            m_nextData = null;
            m_button.interactable = false;
            StopAllCoroutines();
            StartCoroutine(LeaveRoutine());
        }

        private IEnumerator LeaveRoutine()
        {
            for (float t = 0f; t < k_LeaveSeconds; t += Time.unscaledDeltaTime)
            {
                m_group.alpha = 1f - t / k_LeaveSeconds;
                yield return null;
            }

            m_leaving = false;

            if (m_nextData != null)
            {
                Show(m_nextData, m_nextIcon, m_nextProduct);
            }

            yield return UiFx.Appear(m_group, null, default, 0f);
        }

        private static Color BadgeColor(ClerkBadge badge)
        {
            switch (badge)
            {
                case ClerkBadge.Working: return k_Working;
                case ClerkBadge.Idling: return k_Idling;
                case ClerkBadge.Away: return k_Away;
                default: return k_Empty;
            }
        }
    }
}
