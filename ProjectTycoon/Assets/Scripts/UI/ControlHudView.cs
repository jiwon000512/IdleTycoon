using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using GameKit.UI;
using TMPro;

namespace ZooTycoon.UI
{
    // 설계 08 → 설계 09 · 리뷰 R2: 조작 HUD = 조이스틱 + 상호작용 버튼(글자 없이 행동 아이콘. v0.4: 아이콘 경로는 ActionTable). 웜뱃이 있는 곳을 따라간다.
    // 설계 11: 곳을 옮기면 화면 전체 검은 이미지가 사라지며 새 곳이 드러난다
    public sealed class ControlHudView : UIView
    {
        private static readonly Color k_DisabledIcon = new Color(1f, 1f, 1f, 0.4f);

        [SerializeField] private Joystick m_joystick;
        [SerializeField] private Button m_interactButton;
        [SerializeField] private Image m_interactIcon;
        [Tooltip("할 수 있는 행동이 있으면 숨쉬듯 커졌다 작아지는 버튼 부모(누름 PressScale은 버튼 자체라 곱해진다)")]
        [SerializeField] private RectTransform m_interactBreath;
        [SerializeField] private float m_breathScale = 0.06f;
        [SerializeField] private float m_breathSeconds = 1.2f;
        [Tooltip("설계 56: 단추 아랫변에 걸친 값 알약(CoinPill: 어두운 알약 + 코인 + 금색 값). 값이 없으면 숨김, 모자라면 값이 빨강")]
        [SerializeField] private GameObject m_cost;
        [SerializeField] private TMP_Text m_costText;
        [SerializeField] private Color m_costPoor = new Color32(0xA6, 0x4B, 0x3C, 0xFF);
        [Tooltip("화면 전환 페이드(검은 전체 화면, 평소 알파 0)")]
        [SerializeField] private Image m_fade;
        [SerializeField] private float m_fadeSeconds = 0.3f;

        private readonly Dictionary<string, Sprite> m_icons = new Dictionary<string, Sprite>();
        private float m_breathTime;
        // 값 알약 글자의 원래 색(CoinPill의 금색). 모자라면 m_costPoor
        private Color m_costInk;
        private PointerEventData m_press;
        private int m_pointerId;
        private bool m_keyHeld;
        private bool m_desktop;
        public bool Editing { get; private set; }

        public event Action<System.Numerics.Vector2> JoystickMoved;
        public event Action InteractClicked;
        public event Action<Vector2> WorldTapped;
        public event Func<Vector2, UnityEngine.TouchPhase, bool> WorldDrag;
        // 설계 52 우물 낚시: 누르고 있는 동안(줄다리기 감기)을 위해 누름 · 뗌도 알린다
        public event Func<bool> InteractPressed;
        public event Action InteractReleased;

        private void Awake()
        {
            m_costInk = m_costText.color;
            m_interactButton.onClick.AddListener(InteractButton_Clicked);
            m_joystick.Moved += Joystick_Moved;
            m_joystick.Tapped += at => WorldTapped?.Invoke(at);
            m_joystick.WorldDrag += (at, phase) => WorldDrag?.Invoke(at, phase) == true;
            PointerRelay relay = m_interactButton.gameObject.AddComponent<PointerRelay>();
            relay.PointerDown += InteractButton_PointerDown;
            relay.PointerUp += InteractButton_PointerUp;
        }

        private void InteractButton_PointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            ReleaseLostPointer();
            if (m_keyHeld || m_press != null || !m_interactButton.IsInteractable())
            {
                data.eligibleForClick = false;
                return;
            }

            m_press = data;
            m_pointerId = data.pointerId;
            if (InteractPressed?.Invoke() == true)
            {
                // Input System은 손을 떼는 이벤트를 보내기 전에 클릭 여부를 정한다.
                data.eligibleForClick = false;
            }
        }

        private void InteractButton_PointerUp(PointerEventData data)
        {
            if (m_press != null && data.pointerId == m_pointerId && data.button == PointerEventData.InputButton.Left)
            {
                ReleaseInteract();
            }
        }

        // 마우스와 터치 사이를 바꾸면 Input System이 뗌을 보내지 않고 포인터를 비우거나 재사용한다.
        private void ReleaseLostPointer()
        {
            if (m_press is ExtendedPointerEventData input && (input.device == null || input.pointerId != m_pointerId))
            {
                ReleaseInteract();
            }
        }

        private void ReleaseInteract()
        {
            if (m_press != null || m_keyHeld)
            {
                m_keyHeld = false;
                m_press = null;
                InteractReleased?.Invoke();
            }
        }

        internal void CancelAction()
        {
            if (m_press != null) m_press.eligibleForClick = false;
            ReleaseInteract();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                CancelAction();
                CancelWorldDrag();
            }
        }

        private void OnDisable()
        {
            CancelWorldDrag();
            ReleaseInteract();
        }

        // 설계 54: 길잡이가 닿으면 행동 단추를 세 번 톡톡(메뉴 단추 가리키기와 같다). 숨쉬기 부모와 다른 Rect라 배율이 곱해질 뿐 겹치지 않는다
        internal void UseDesktop(RectTransform key)
        {
            m_desktop = true;
            m_joystick.gameObject.SetActive(false);
            m_interactBreath.anchorMin = m_interactBreath.anchorMax = Vector2.right;
            m_interactBreath.anchoredPosition = new Vector2(-152f, 172f);
            key.SetParent(m_interactBreath, false);
        }

        internal void Move(Vector2 direction)
        {
            Joystick_Moved(direction);
        }

        // 클릭과 동일하게 먼저 낚싯줄을 잡아 보고, 일반 행동은 키를 누른 순간 한 번만 보낸다.
        internal void ActionKey(bool down, bool held)
        {
            if (m_keyHeld && !held)
            {
                ReleaseInteract();
            }
            if (!down || Editing || m_press != null || m_keyHeld || !m_interactButton.IsInteractable())
            {
                return;
            }

            if (InteractPressed?.Invoke() == true)
            {
                m_keyHeld = true;
                if (!held) ReleaseInteract();
            }
            else
            {
                InteractButton_Clicked();
            }
        }

        public void PointInteract()
        {
            StartCoroutine(UiFx.Point((RectTransform)m_interactButton.transform));
        }

        // 설계 18 편집 모드: 조이스틱·상호작용 버튼을 숨긴다
        public void SetEditing(bool editing)
        {
            if (editing)
            {
                CancelAction();
            }

            Editing = editing;
            m_joystick.gameObject.SetActive(!editing && !m_desktop);
            m_interactBreath.gameObject.SetActive(!editing);
        }

        // iconPath: Resources/ 기준. null이면 아이콘은 그대로 두고 흐리게만. cost: 값 알약 글(null이면 숨김), poor면 빨강
        public void SetInteract(string iconPath, bool enabled, string cost, bool poor, bool worldProp = false, Color? tint = null)
        {
            m_cost.SetActive(cost != null);
            m_costText.text = cost;
            m_costText.color = poor ? m_costPoor : m_costInk;

            if (iconPath != null)
            {
                if (!m_icons.TryGetValue(iconPath, out Sprite sprite))
                {
                    sprite = Resources.Load<Sprite>(iconPath);
                    m_icons[iconPath] = sprite;
                }

                m_interactIcon.sprite = sprite;
                // 그림 크기 × 4(행동 아이콘 PPU 25). 원본 그대로라 18칸이 아닌 아이콘도 줄이지 않는다(2026-10-05 그림 규칙)
                m_interactIcon.SetNativeSize();
                if (worldProp && sprite != null)
                {
                    // 가게 간판과 의자, 그릇은 월드 소품이므로 행동 단추 안에서 비율을 보존한다.
                    Vector2 size = sprite.rect.size;
                    m_interactIcon.rectTransform.sizeDelta = size * (72f / Mathf.Max(size.x, size.y));
                }
            }

            m_interactIcon.color = enabled ? tint ?? Color.white : k_DisabledIcon;
            m_interactButton.interactable = enabled;
        }

        // 2026-09-24 사용자 요청: 행동을 할 수 있을 때 버튼이 숨쉰다(1 → 1 + breathScale → 1, breathSeconds 주기). 켜질 때마다 1배부터
        private UnityEngine.InputSystem.Pointer m_worldPointer;
        private Vector2 m_worldDown;
        private bool m_worldDrag;

        private void CancelWorldDrag()
        {
            if (m_worldDrag) WorldDrag?.Invoke(Vector2.zero, UnityEngine.TouchPhase.Canceled);
            m_worldDrag = false;
            m_worldPointer = null;
        }

        // 월드에서 잡은 물체는 투명 조이스틱 위에서 손을 떼도 놓는다. 실제 버튼·팝업 위는 취소한다.
        private bool BlockedDrop(int pointerId)
        {
            EventSystem events = EventSystem.current;
            if (!events.IsPointerOverGameObject(pointerId)) return false;
            if (!(events.currentInputModule is InputSystemUIInputModule input)) return true;
            GameObject hit = input.GetLastRaycastResult(pointerId).gameObject;
            return hit == null || !hit.transform.IsChildOf(m_joystick.transform);
        }

        // 아래쪽은 조이스틱이 탭과 드래그를 구분한다. 그 밖의 월드와 PC 클릭도 같은 동작으로 보낸다.
        private void LateUpdate()
        {
            var pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer == null || Editing || !Application.isFocused || m_worldPointer != null && m_worldPointer != pointer)
            {
                CancelWorldDrag();
                return;
            }
            Vector2 at = pointer.position.ReadValue();
            if (pointer is Touchscreen touch && touch.primaryTouch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled)
            {
                CancelWorldDrag();
                return;
            }
            int id = pointer is Touchscreen screen ? screen.primaryTouch.touchId.ReadValue() : pointer.deviceId;
            if (pointer.press.wasPressedThisFrame)
            {
                CancelWorldDrag();
                m_worldPointer = EventSystem.current.IsPointerOverGameObject(id) ? null : pointer;
                m_worldDrag = m_worldPointer != null && WorldDrag?.Invoke(at, UnityEngine.TouchPhase.Began) == true;
                m_worldDown = at;
            }
            if (m_worldPointer == null) return;
            if (m_worldDrag)
            {
                if (pointer.press.wasReleasedThisFrame)
                {
                    WorldDrag?.Invoke(at, BlockedDrop(id)
                        ? UnityEngine.TouchPhase.Canceled : UnityEngine.TouchPhase.Ended);
                    m_worldPointer = null;
                    m_worldDrag = false;
                }
                else if (!pointer.press.isPressed) CancelWorldDrag();
                else WorldDrag?.Invoke(at, UnityEngine.TouchPhase.Moved);
                return;
            }
            if ((at - m_worldDown).sqrMagnitude > 9f)
                m_worldPointer = null;
            else if (pointer.press.wasReleasedThisFrame)
            {
                m_worldPointer = null;
                if (!EventSystem.current.IsPointerOverGameObject(id)) WorldTapped?.Invoke(at);
            }
        }

        private void Update()
        {
            ReleaseLostPointer();
            if (!m_interactButton.interactable)
            {
                m_breathTime = 0f;
                m_interactBreath.localScale = Vector3.one;
                return;
            }

            m_breathTime += Time.unscaledDeltaTime;
            float k = 0.5f - 0.5f * Mathf.Cos(m_breathTime / m_breathSeconds * 2f * Mathf.PI);
            m_interactBreath.localScale = Vector3.one * (1f + m_breathScale * k);
        }

        public void FadeIn()
        {
            StopAllCoroutines();
            StartCoroutine(FadeRoutine());
        }

        private IEnumerator FadeRoutine()
        {
            for (float t = 0f; t < m_fadeSeconds; t += Time.unscaledDeltaTime)
            {
                m_fade.color = new Color(0f, 0f, 0f, 1f - t / m_fadeSeconds);
                yield return null;
            }

            m_fade.color = Color.clear;
        }

        private void InteractButton_Clicked()
        {
            InteractClicked?.Invoke();
        }

        private void Joystick_Moved(Vector2 value)
        {
            JoystickMoved?.Invoke(new System.Numerics.Vector2(value.x, value.y));
        }
    }
}
