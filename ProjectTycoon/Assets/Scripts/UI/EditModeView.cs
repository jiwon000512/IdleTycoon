using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GameKit.UI;

namespace ZooTycoon.UI
{
    // 설계 18 편집 모드 화면: 편집 버튼(늘 보임) · 편집 중에는 아래 패널(상점 카드 줄 + 완료)과 화면 전체 터치 판.
    // 화면 좌표는 카메라로 월드 좌표로 바꿔 넘긴다(곳 좌표로 바꾸는 것은 Presenter). 패널 위에 놓으면 보관.
    // 설계 20: 카드는 탭. 패널 위 화면 가운데의 월드 점을 같이 넘긴다
    public sealed class EditModeView : UIView
    {
        [Serializable]
        private struct KindIcon
        {
            public string Id;
            public Sprite Sprite;
        }

        public sealed class CardData
        {
            public string KindId;
            public string IconPath;
            public string Label;
            public string Sub;
            // 값 앞에 코인(살 수 있는 값일 때) · 별 조건으로 잠김
            public bool Coin;
            public bool Locked;
            public bool Enabled;
        }

        [SerializeField] private Button m_editButton;
        [SerializeField] private Button m_doneButton;
        [SerializeField] private GameObject m_panel;
        [SerializeField] private RectTransform m_panelRect;
        [SerializeField] private CanvasGroup m_panelGroup;
        [SerializeField] private RectTransform m_cardsRoot;
        [SerializeField] private EditCardView m_cardTemplate;
        [SerializeField] private PointerRelay m_dragArea;
        [SerializeField] private TextMeshProUGUI m_storeHint;
        [SerializeField] private GameObject m_warning;
        [SerializeField] private TextMeshProUGUI m_reason;
        [SerializeField] private Button m_keep;
        [SerializeField] private Button m_store;
        [SerializeField] private TextMeshProUGUI m_keepText;
        [SerializeField] private TextMeshProUGUI m_storeText;
        [SerializeField] private GameObject m_score;
        [SerializeField] private TextMeshProUGUI[] m_scoreLabels;
        [SerializeField] private TextMeshProUGUI m_doneLabel;
        [Tooltip("Resources에 없는 종류(진열대·오븐·계산대)의 카드 그림. 굽기가 채운다")]
        [SerializeField] private List<KindIcon> m_kindIcons = new List<KindIcon>();

        private readonly List<EditCardView> m_cards = new List<EditCardView>();
        private readonly Dictionary<string, Sprite> m_icons = new Dictionary<string, Sprite>();
        private Camera m_camera;
        private Vector2 m_panelRest;
        // 패널 높이: 카드 줄이 있을 때(프리팹 값)와 없을 때(카드 줄 높이 + 아래 여백만큼 줄인 안내 한 줄, 설계 27 QA)
        private float m_panelFull;
        private float m_panelCompact;
        private Coroutine m_panelFx;

        private bool m_editable = true;
        private int? m_pointer;
        public event Action DragCancelled;

        public event Action<bool> StoreAnswered;
        public event Action EditClicked;
        public event Action DoneClicked;
        // 카드 종류와 패널 위 화면 가운데의 월드 점
        public event Action<string, System.Numerics.Vector2> CardClicked;
        public event Action<System.Numerics.Vector2> WorldPointerDown;
        public event Action<System.Numerics.Vector2> WorldPointerMoved;
        public event Action<System.Numerics.Vector2, bool> WorldPointerUp;

        private void Awake()
        {
            m_keep.onClick.AddListener(() => StoreAnswered?.Invoke(false));
            m_store.onClick.AddListener(() => StoreAnswered?.Invoke(true));
            m_editButton.onClick.AddListener(() => EditClicked?.Invoke());
            m_doneButton.onClick.AddListener(() =>
            {
                if (!m_pointer.HasValue && !m_warning.activeSelf) DoneClicked?.Invoke();
            });
            m_dragArea.PointerDown += data =>
            {
                if (m_pointer.HasValue || m_warning.activeSelf) return;
                // 끄는 동안 다른 손가락이 카드를 누르고 나중에 떼도 구매되지 않게 한다.
                m_panelGroup.blocksRaycasts = false;
                m_pointer = data.pointerId;
                WorldPointerDown?.Invoke(World(data));
            };
            m_dragArea.Dragged += data =>
            {
                if (m_pointer == data.pointerId) WorldPointerMoved?.Invoke(World(data));
            };
            m_dragArea.PointerUp += data =>
            {
                if (m_pointer != data.pointerId) return;
                ReleasePointer();
                WorldPointerUp?.Invoke(World(data), OverPanel(data));
            };
            m_cardTemplate.gameObject.SetActive(false);
            m_panelRest = m_panelRect.anchoredPosition;
            m_panelFull = m_panelRect.sizeDelta.y;
            // 카드 줄만 뺀 높이(카드 아래 여백은 안내 줄 아래 여백으로 남는다)
            m_panelCompact = m_panelFull - m_cardsRoot.sizeDelta.y;
            m_panel.SetActive(false);
            SetEditing(false);
        }

        // 설계 55: 오른쪽 메뉴 줄에 들어가는 편집 단추(행동 단추 위에 두었다가 되돌림, 2026-10-12 사용자)
        public RectTransform MenuButton => (RectTransform)m_editButton.transform;

        // 패널은 공용 등장·퇴장(UiFx)
        // 설계 54: 할 일 알약의 「가기」가 이 메뉴 버튼을 가리킨다(세 번 톡톡)
        public void PointButton()
        {
            StartCoroutine(UiFx.Point((RectTransform)m_editButton.transform));
        }

        public void SetEditing(bool editing)
        {
            if (!editing) ReleasePointer();
            // 닫는 동안에도 패널은 보이므로 실제 편집 상태(드래그 영역)까지 확인한다.
            if (editing != m_panel.activeSelf || (editing && !m_dragArea.gameObject.activeSelf))
            {
                if (m_panelFx != null)
                {
                    StopCoroutine(m_panelFx);
                }

                m_panel.SetActive(true);
                m_panelFx = StartCoroutine(editing ? UiFx.Appear(m_panelGroup, m_panelRect, m_panelRest, 0f) : UiFx.Vanish(m_panelGroup, m_panel));
            }

            m_dragArea.gameObject.SetActive(editing);
            m_editButton.gameObject.SetActive(!editing && m_editable);
        }

        // 설계 44: 편집할 것이 없는 곳(낚시터)은 편집 버튼을 숨긴다
        public void SetEditable(bool editable)
        {
            m_editable = editable;
            m_editButton.gameObject.SetActive(editable && !m_dragArea.gameObject.activeSelf);
        }

        public void ShowScore(string total, string decor, string route, string tip)
        {
            m_score.SetActive(true);
            m_scoreLabels[0].text = total;
            m_scoreLabels[1].text = decor;
            m_scoreLabels[2].text = route;
            m_scoreLabels[3].text = tip;
        }

        public void HideScore()
        {
            m_score.SetActive(false);
        }

        public void SetTexts(string storeHint, string done)
        {
            m_storeHint.text = storeHint;
            m_doneLabel.text = done;
        }

        public void ShowWarning(string reason, string keep, string store)
        {
            m_reason.text = reason;
            m_keepText.text = keep;
            m_storeText.text = store;
            m_warning.SetActive(true);
            transform.SetAsLastSibling();
        }

        internal void FitDesktop()
        {
            // 편집 카드가 화면 왼쪽 끝으로 밀리지 않게 작업대만 가운데에 모은다.
            m_panelRect.anchorMin = m_panelRect.anchorMax = new Vector2(0.5f, 0f);
            m_panelRect.sizeDelta = new Vector2(1080f, m_panelRect.sizeDelta.y);
        }

        internal void Back()
        {
            if (!m_pointer.HasValue)
            {
                if (m_warning.activeSelf) m_keep.onClick.Invoke();
                else m_doneButton.onClick.Invoke();
            }
        }

        public void HideWarning()
        {
            m_warning.SetActive(false);
        }

        public void SetStoreHint(string storeHint)
        {
            m_storeHint.text = storeHint;
        }

        // 놓을 것이 없는 곳(농장)은 카드 줄을 숨기고 패널을 안내 한 줄 높이로
        public void SetCards(IReadOnlyList<CardData> cards)
        {
            bool any = cards.Count > 0;
            m_cardsRoot.gameObject.SetActive(any);
            m_panelRect.sizeDelta = new Vector2(m_panelRect.sizeDelta.x, any ? m_panelFull : m_panelCompact);

            while (m_cards.Count < cards.Count)
            {
                EditCardView card = Instantiate(m_cardTemplate, m_cardsRoot);
                card.Clicked += Card_Clicked;
                m_cards.Add(card);
            }

            for (int i = 0; i < m_cards.Count; i++)
            {
                if (i >= cards.Count)
                {
                    m_cards[i].gameObject.SetActive(false);
                    continue;
                }

                CardData data = cards[i];
                m_cards[i].Show(data.KindId, Icon(data.KindId, data.IconPath), data.Label, data.Sub, data.Coin, data.Locked, data.Enabled);
            }
        }

        private Sprite Icon(string kindId, string path)
        {
            if (m_icons.TryGetValue(kindId, out Sprite sprite))
            {
                return sprite;
            }

            foreach (KindIcon icon in m_kindIcons)
            {
                if (icon.Id == kindId)
                {
                    sprite = icon.Sprite;
                }
            }

            if (sprite == null && path != null)
            {
                sprite = Resources.Load<Sprite>(path);
            }

            m_icons[kindId] = sprite;
            return sprite;
        }

        private void ReleasePointer()
        {
            m_pointer = null;
            m_panelGroup.blocksRaycasts = true;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && m_pointer.HasValue)
            {
                ReleasePointer();
                DragCancelled?.Invoke();
            }
        }

        private void Card_Clicked(EditCardView card)
        {
            if (m_pointer.HasValue || m_warning.activeSelf) return;
            Vector3[] corners = new Vector3[4];
            m_panelRect.GetWorldCorners(corners);
            float panelTop = RectTransformUtility.WorldToScreenPoint(null, corners[1]).y;
            Vector2 center = new Vector2(Screen.width * 0.5f, (panelTop + Screen.height) * 0.5f);
            CardClicked?.Invoke(card.KindId, World(center));
        }

        private bool OverPanel(PointerEventData data)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(m_panelRect, data.position, data.pressEventCamera);
        }

        private System.Numerics.Vector2 World(PointerEventData data)
        {
            return World(data.position);
        }

        private System.Numerics.Vector2 World(Vector2 screen)
        {
            if (m_camera == null)
            {
                m_camera = Camera.main;
            }

            Vector3 world = m_camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -m_camera.transform.position.z));
            return new System.Numerics.Vector2(world.x, world.y);
        }
    }
}
