using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using GameKit.UI;
using GameKit.Audio;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    // 설계 26 창고(인벤토리): 점원 버튼 아래 창고 버튼(편집 모드에서 숨음) → 팝업(점원 팝업과 같은 틀)은 재료 칸 격자 4열만.
    // 칸을 누르면 그 위에 정보 창(점원 팝업의 「고용할까」 창처럼)이 떠서 이름 · 개수 · 설명 · 획득처 · 사용처를 보인다. 표시와 입력만, 규칙은 InventoryPresenter
    public sealed class InventoryView : UIView
    {
        // 칸 하나. IconPath가 null이면 빈 칸(자리만 보인다)
        public sealed class SlotData
        {
            public string IconPath;
            public string Count;
            public string Name;
            public bool Dim;
            public bool Hidden;
        }

        // 획득처 한 줄: 곳 · 걸리는 초 · 한 번에 얻는 개수(재료 아이콘 + 개수)
        public sealed class SourceData
        {
            public string Place;
            public string Seconds;
            public string IconPath;
            public string Yield;
        }

        // 사용처 하나: 쓰는 것(빵) 그림 · 이름 · 한 번에 드는 개수
        public sealed class UseData
        {
            public string IconPath;
            public string Name;
            public string Count;
        }

        // 월드 그림(한 칸 2px)을 정수 배로(UI 규칙 8): 칸 아이콘은 한 칸 = 캔버스 10px(칸을 채우게, QA 2026-09-30), 정보 아이콘 8px, 줄 아이콘 4px.
        // 그림이 커서 프리팹의 아이콘 상자를 넘치면 상자에 드는 정수 배로 줄인다(밀 아이콘은 밭의 포기 그대로 12×20칸, 2026-09-30)
        private const float k_SlotIconScale = 5f;
        private const float k_BigIconScale = 4f;
        private const float k_LineIconScale = 2f;
        private const float k_IconBoxSlack = 0.25f;
        // 빈 칸만 통째로 흐린다. 미발견은 차분한 색으로, 재고가 없으면 원래 색을 남기되 바탕과 구분한다.
        private const float k_FadedAlpha = 0.6f;
        private static readonly Color k_Undiscovered = new Color32(154, 176, 194, 199);
        private static readonly Color k_OutOfStock = new Color32(220, 211, 202, 190);
        private const int k_UseRowsVisible = 3;

        [SerializeField] private Button m_openButton;
        [SerializeField] private BagTabs m_bagTabs;
        [SerializeField] private GameObject m_grid;
        [SerializeField] private GameObject m_rod;
        [SerializeField] private Image m_rodIcon;
        [SerializeField] private TextMeshProUGUI[] m_rodLabels;
        [SerializeField] private Button m_upgradeRod;
        [SerializeField] private GameObject m_settings;
        [SerializeField] private TextMeshProUGUI[] m_settingLabels;
        [SerializeField] private Button[] m_settingButtons;
        [SerializeField] private GameObject m_root;
        [Tooltip("등장 · 퇴장: 팝업 전체가 나타나고 패널이 올라온다(UiFx)")]
        [SerializeField] private CanvasGroup m_rootGroup;
        [SerializeField] private RectTransform m_panel;
        [SerializeField] private Button m_dim;
        [SerializeField] private Button m_closeButton;
        [SerializeField] private TextMeshProUGUI m_title;
        [SerializeField] private Button m_slotTemplate;
        [Tooltip("정보 창: 창고 패널 위 딤 + 상자. 상자 = 아이콘 · 이름 · 개수 · 닫기 / 설명 / 획득처 틀 / 사용처 틀")]
        [SerializeField] private GameObject m_info;
        [SerializeField] private CanvasGroup m_infoGroup;
        [SerializeField] private RectTransform m_infoBox;
        [SerializeField] private Button m_infoDim;
        [SerializeField] private Button m_infoClose;
        [SerializeField] private Image m_infoIcon;
        [SerializeField] private TextMeshProUGUI m_infoName;
        [SerializeField] private TextMeshProUGUI m_infoCount;
        [SerializeField] private GameObject m_countRow;
        [SerializeField] private GameObject m_usesBox;
        [SerializeField] private TextMeshProUGUI m_infoDesc;
        [SerializeField] private TextMeshProUGUI m_sourceLabel;
        [SerializeField] private RectTransform m_sourceTemplate;
        [SerializeField] private TextMeshProUGUI m_sourceNone;
        [SerializeField] private TextMeshProUGUI m_usesLabel;
        [Tooltip("사용처는 세로 한 줄씩(그림 · 이름 · 개수 칸을 맞춘다). 보이는 창은 k_UseRowsVisible줄까지, 그 아래는 스크롤(2026-09-30 사용자)")]
        [SerializeField] private ScrollRect m_usesScroll;
        [SerializeField] private LayoutElement m_usesViewport;
        [SerializeField] private RectTransform m_useTemplate;
        [SerializeField] private TextMeshProUGUI m_usesNone;

        private readonly List<Button> m_slots = new List<Button>();
        // 칸마다 마지막에 보인 개수 글(열린 채 바뀌면 그 칸이 부푼다)
        private readonly List<string> m_counts = new List<string>();
        private readonly List<RectTransform> m_sources = new List<RectTransform>();
        private readonly List<RectTransform> m_uses = new List<RectTransform>();
        private readonly Dictionary<string, Sprite> m_sprites = new Dictionary<string, Sprite>();
        private Vector2 m_panelRest;
        private Vector2 m_infoRest;
        private Coroutine m_fx;
        // 닫히는 0.1초 동안도 켜져 있다. 그사이 다시 열면 닫기를 멈추고 다시 띄운다(가방 탭, 2026-10-09 리뷰)
        private bool m_closing;
        private Coroutine m_infoFx;
        // 프리팹의 아이콘 상자 한 변(칸 · 정보 · 획득처 줄 · 사용처 줄)
        private float m_slotIconBox;
        private float m_infoIconBox;
        private float m_sourceIconBox;
        private float m_useIconBox;

        public event Action OpenClicked;
        public event Action UpgradeClicked;
        public event Action<int> SettingClicked;
        public event Action CloseRequested;
        public event Action<int> SlotClicked;
        public event Action InfoCloseRequested;

        public bool IsOpen => m_root.activeSelf;
        public bool IsInfoOpen => m_info.activeSelf;
        internal Button BackButton => IsInfoOpen ? m_infoDim : m_dim;
        // 설계 55: 여는 단추 = 가방 단추(오른쪽 메뉴 줄) · 머리의 가방 탭
        public RectTransform MenuButton => (RectTransform)m_openButton.transform;
        public BagTabs BagTabs => m_bagTabs;

        private void Awake()
        {
#if UNITY_STANDALONE
            var grid = m_grid.GetComponent<GridLayoutGroup>();
            float stride = grid.cellSize.x + grid.spacing.x;
            m_panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, m_panel.sizeDelta.x + 2f * stride);
            grid.constraintCount += 2;
            m_bagTabs.FitGrid(m_panel.rect.width - m_panel.GetComponent<VerticalLayoutGroup>().padding.horizontal);
#endif
            m_openButton.onClick.AddListener(() => OpenClicked?.Invoke());
            m_upgradeRod.onClick.AddListener(() =>
            {
                SoundManager.Instance.Play(SoundTable.k_UiTap);
                UpgradeClicked?.Invoke();
            });
            for (int i = 0; i < m_settingButtons.Length; i++)
            {
                int index = i;
                m_settingButtons[i].onClick.AddListener(() =>
                {
                    SettingClicked?.Invoke(index);
                    SoundManager.Instance.Play(SoundTable.k_UiTap);
                });
            }
            m_dim.onClick.AddListener(() => CloseRequested?.Invoke());
            m_closeButton.onClick.AddListener(() => CloseRequested?.Invoke());
            m_infoDim.onClick.AddListener(() => InfoCloseRequested?.Invoke());
            m_infoClose.onClick.AddListener(() => InfoCloseRequested?.Invoke());
            m_slotTemplate.gameObject.SetActive(false);
            m_sourceTemplate.gameObject.SetActive(false);
            m_useTemplate.gameObject.SetActive(false);
            m_panelRest = m_panel.anchoredPosition;
            m_infoRest = m_infoBox.anchoredPosition;
            m_slotIconBox = Box(m_slotTemplate.transform);
            m_infoIconBox = m_infoIcon.rectTransform.sizeDelta.y;
            m_sourceIconBox = Box(m_sourceTemplate);
            m_useIconBox = Box(m_useTemplate.Find("IconCell"));
            m_info.SetActive(false);
            m_root.SetActive(false);
        }

        private static float Box(Transform template)
        {
            return ((RectTransform)template.Find("Icon")).sizeDelta.y;
        }

        // 설계 37: 재료가 들어왔다(거름 등) — 창고 버튼이 한 번 톡
        public void Bump()
        {
            if (m_openButton.gameObject.activeInHierarchy)
            {
                StartCoroutine(UiFx.Pulse((RectTransform)m_openButton.transform));
            }
        }

        // 설계 54: 할 일 알약의 「가기」가 이 메뉴 버튼을 가리킨다(세 번 톡톡)
        public void PointButton()
        {
            StartCoroutine(UiFx.Point((RectTransform)m_openButton.transform));
        }

        public void SetButtonVisible(bool visible)
        {
            m_openButton.gameObject.SetActive(visible);
        }

        public void SelectPage(bool book, bool settings)
        {
            m_rod.SetActive(book);
            m_grid.SetActive(!settings);
            m_settings.SetActive(settings);
            m_info.SetActive(false);
        }

        public void ShowRod(string icon, string level, string reel, string wait, string coins, string action, bool enabled)
        {
            Sprite sprite = Resources.Load<Sprite>(icon);
            m_rodIcon.sprite = sprite;
            m_rodIcon.rectTransform.sizeDelta = sprite.rect.size * 2f;
            m_rodLabels[0].text = level;
            m_rodLabels[1].text = reel;
            m_rodLabels[2].text = wait;
            m_rodLabels[3].text = coins;
            m_rodLabels[4].text = action;
            m_upgradeRod.interactable = enabled;
        }

        public void ShowSettings(string title, string music, string effects, string vibration, int bgm, int sfx, string toggle)
        {
            m_title.text = title;
            m_settingLabels[0].text = music;
            m_settingLabels[1].text = effects;
            m_settingLabels[2].text = vibration;
            m_settingLabels[3].text = bgm + "%";
            m_settingLabels[4].text = sfx + "%";
            m_settingLabels[5].text = toggle;
            m_settingButtons[0].interactable = bgm > 0;
            m_settingButtons[1].interactable = bgm < 100;
            m_settingButtons[2].interactable = sfx > 0;
            m_settingButtons[3].interactable = sfx < 100;
        }

        public void SetLabels(string title, string source, string uses, string none)
        {
            m_title.text = title;
            m_sourceLabel.text = source;
            m_usesLabel.text = uses;
            m_sourceNone.text = none;
            m_usesNone.text = none;
        }

        public void Open()
        {
            if (m_root.activeSelf && !m_closing)
            {
                return;
            }

            m_closing = false;
            m_info.SetActive(false);
            m_root.SetActive(true);
            Run(ref m_fx, UiFx.Appear(m_rootGroup, m_panel, m_panelRest, 0f));
            SoundManager.Instance.Play(SoundTable.k_UiOpen);
        }

        public void Close()
        {
            if (!m_root.activeSelf || m_closing)
            {
                return;
            }

            m_closing = true;
            Run(ref m_fx, UiFx.Vanish(m_rootGroup, m_root));
            SoundManager.Instance.Play(SoundTable.k_UiClose);
        }

        // 칸: 아이콘(5배) + 오른쪽 아래 개수 배지(빈 칸은 숨김) + 이름. 열린 채 개수가 바뀐 칸은 한 번 부푼다
        public void SetSlots(IReadOnlyList<SlotData> slots)
        {
            while (m_slots.Count < slots.Count)
            {
                int index = m_slots.Count;
                Button slot = Instantiate(m_slotTemplate, m_slotTemplate.transform.parent);
                slot.onClick.AddListener(() => SlotClicked?.Invoke(index));
                m_slots.Add(slot);
                m_counts.Add(null);
            }

            for (int i = 0; i < m_slots.Count; i++)
            {
                Button slot = m_slots[i];
                slot.gameObject.SetActive(i < slots.Count);

                if (i >= slots.Count)
                {
                    continue;
                }

                SlotData data = slots[i];
                bool empty = data.IconPath == null;
                slot.interactable = !empty;
                // 미발견·미보유는 그림으로 구분하고 이름과 개수는 선명하게 둔다.
                slot.GetComponent<CanvasGroup>().alpha = empty ? k_FadedAlpha : 1f;
                Image icon = slot.transform.Find("Icon").GetComponent<Image>();
                icon.color = data.Hidden ? k_Undiscovered : data.Dim ? k_OutOfStock : Color.white;
                SetIcon(icon, data.IconPath, k_SlotIconScale, m_slotIconBox, true);
                slot.transform.Find("CountBadge").gameObject.SetActive(!empty && data.Count != null);
                slot.transform.Find("CountBadge/Count").GetComponent<TMP_Text>().text = data.Count;
                slot.transform.Find("Name").GetComponent<TMP_Text>().text = data.Name;

                if (!empty && m_root.activeSelf && m_counts[i] != null && m_counts[i] != data.Count)
                {
                    StartCoroutine(UiFx.Pulse((RectTransform)slot.transform));
                }

                m_counts[i] = empty ? null : data.Count;
            }
        }

        // 정보 창 내용. 열려 있지 않으면 연다
        public void ShowInfo(string iconPath, string name, string count, string desc, IReadOnlyList<SourceData> sources, IReadOnlyList<UseData> uses, bool dim = false)
        {
            m_countRow.SetActive(!string.IsNullOrEmpty(count));
            m_usesBox.SetActive(!dim || uses.Count > 0);
            SetIcon(m_infoIcon, iconPath, k_BigIconScale, m_infoIconBox, true);
            m_infoIcon.color = dim ? k_Undiscovered : Color.white;
            m_infoName.text = name;
            m_infoCount.text = count;
            m_infoDesc.text = desc;

            Fill(m_sources, m_sourceTemplate, sources.Count);
            m_sourceNone.gameObject.SetActive(sources.Count == 0);

            for (int i = 0; i < sources.Count; i++)
            {
                // 글만 있는 획득처(설계 28: 똥 치우기 등)는 시계 · 초 · 아이콘 · 개수 칸을 숨긴다
                Transform line = m_sources[i];
                line.Find("Place").GetComponent<TMP_Text>().text = sources[i].Place;
                line.Find("Clock").gameObject.SetActive(sources[i].Seconds != null);
                line.Find("Seconds").gameObject.SetActive(sources[i].Seconds != null);
                line.Find("Seconds").GetComponent<TMP_Text>().text = sources[i].Seconds;
                line.Find("Icon").gameObject.SetActive(sources[i].IconPath != null);
                SetIcon(line.Find("Icon").GetComponent<Image>(), sources[i].IconPath, k_LineIconScale, m_sourceIconBox);
                line.Find("Yield").gameObject.SetActive(sources[i].Yield != null);
                line.Find("Yield").GetComponent<TMP_Text>().text = sources[i].Yield;
            }

            Fill(m_uses, m_useTemplate, uses.Count);
            m_usesNone.gameObject.SetActive(uses.Count == 0);

            // 보이는 창 높이 = 앞에서 k_UseRowsVisible줄까지의 줄 높이 + 사이. 줄 높이 · 사이는 프리팹 값, 글만 있는 줄은 획득처 줄 높이
            float row = m_useTemplate.GetComponent<LayoutElement>().preferredHeight;
            float textRow = m_sourceTemplate.GetComponent<LayoutElement>().preferredHeight;
            float gap = m_useTemplate.parent.GetComponent<VerticalLayoutGroup>().spacing;
            float height = 0f;

            for (int i = 0; i < uses.Count; i++)
            {
                // 그림은 고정 폭 칸 가운데(이름 시작을 맞춘다), 글만 있는 사용처는 칸째 숨긴다. 줄 사이 구분선은 둘째 줄부터
                Transform use = m_uses[i];
                bool pictured = uses[i].IconPath != null;
                float rowHeight = pictured ? row : textRow;
                use.GetComponent<LayoutElement>().preferredHeight = rowHeight;
                use.Find("IconCell").gameObject.SetActive(pictured);
                SetIcon(use.Find("IconCell/Icon").GetComponent<Image>(), uses[i].IconPath, k_LineIconScale, m_useIconBox);
                use.Find("Divider").gameObject.SetActive(i > 0);
                use.Find("Name").GetComponent<TMP_Text>().text = uses[i].Name;
                use.Find("Count").GetComponent<TMP_Text>().text = uses[i].Count;

                if (i < k_UseRowsVisible)
                {
                    height += rowHeight + (i > 0 ? gap : 0f);
                }
            }

            m_usesViewport.preferredHeight = height;
            m_usesViewport.gameObject.SetActive(uses.Count > 0);
            m_usesScroll.verticalNormalizedPosition = 1f;

            if (!m_info.activeSelf)
            {
                m_info.SetActive(true);
                Run(ref m_infoFx, UiFx.Appear(m_infoGroup, m_infoBox, m_infoRest, 0f));
                SoundManager.Instance.Play(SoundTable.k_UiOpen);
            }
        }

        public void HideInfo()
        {
            if (m_info.activeSelf)
            {
                Run(ref m_infoFx, UiFx.Vanish(m_infoGroup, m_info));
                SoundManager.Instance.Play(SoundTable.k_UiClose);
            }
        }

        private static void Fill(List<RectTransform> pool, RectTransform template, int count)
        {
            while (pool.Count < count)
            {
                pool.Add(Instantiate(template, template.parent));
            }

            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].gameObject.SetActive(i < count);
            }
        }

        // 배율은 정수(픽셀). 칸과 상세는 긴 변을, 가로로 넓은 줄은 높이를 상자 안에 맞춘다.
        // 상자보다 조금(배율 1/4까지) 큰 정수 배는 봐준다(케이크 2배 104 > 줄 92): k_IconBoxSlack
        private void SetIcon(Image icon, string path, float scale, float box, bool square = false)
        {
            Sprite sprite = path == null ? null : Load(path);
            icon.sprite = sprite;
            icon.enabled = sprite != null;

            if (sprite == null)
            {
                return;
            }

            float span = square ? Mathf.Max(sprite.rect.width, sprite.rect.height) : sprite.rect.height;
            // 명물 원본은 한 칸이 2px라서 원본보다 작은 틀에서는 한 칸을 화면 1px로 그린다.
            float fit = square && span > box
                ? 0.5f
                : Mathf.Max(1f, Mathf.Min(scale, Mathf.Floor(box / span + k_IconBoxSlack)));
            Vector2 size = sprite.rect.size * fit;
            icon.rectTransform.sizeDelta = size;

            if (icon.TryGetComponent(out LayoutElement layout))
            {
                layout.preferredWidth = size.x;
                layout.preferredHeight = size.y;
            }
        }

        private Sprite Load(string path)
        {
            if (!m_sprites.TryGetValue(path, out Sprite sprite))
            {
                sprite = Resources.Load<Sprite>(path);
                m_sprites[path] = sprite;
            }

            return sprite;
        }

        private void Run(ref Coroutine slot, IEnumerator routine)
        {
            if (slot != null)
            {
                StopCoroutine(slot);
            }

            slot = StartCoroutine(routine);
        }
    }
}
