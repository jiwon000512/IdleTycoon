using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ZooTycoon.UI
{
    // 설계 09: 플로팅 조이스틱. 이 영역(투명 이미지)을 누른 곳에 받침이 옮겨 오고, 손잡이는 반지름 안에서 손가락을 따라간다.
    // 쉬는 동안은 제자리에 흐리게 보인다. 값은 3px 밖에서 길이 1, 놓으면 0.
    // PC: 누르지 않는 동안 WASD · 방향키도 같은 값으로 보낸다(손잡이가 그쪽으로 기운다)
    public sealed class Joystick : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private Image m_baseImage;
        [SerializeField] private Image m_knobImage;
        [SerializeField] private Sprite m_idleBase;
        [Tooltip("손잡이가 받침 가운데에서 움직이는 최대 거리(캔버스 px)")]
        [SerializeField] private float m_radius = 96f;
        [Tooltip("쉬는 동안 손잡이의 불투명도")]
        [SerializeField] private float m_idleAlpha = 0.45f;

        private RectTransform m_area;
        private Vector2 m_rest;
        private const float k_DeadZone = 3f;
        private const float k_Travel = 0.5f;
        private int m_pointerId;
        private bool m_pressed;
        private Vector2 m_keys;

        public event Action<Vector2> Moved;
        public event Action<Vector2> Tapped;
        internal event Func<Vector2, UnityEngine.TouchPhase, bool> WorldDrag;
        private bool m_worldDrag;
        private bool m_dragged;

        private void Awake()
        {
            m_area = (RectTransform)transform;
            m_rest = m_baseImage.rectTransform.anchoredPosition;
            SetIdle(true);
        }

        private void SetIdle(bool idle)
        {
            // 받침은 대기 중에도 테두리가 보이도록 안쪽만 흐린 그림으로 바꾼다.
            m_baseImage.overrideSprite = idle ? m_idleBase : null;
            m_knobImage.color = new Color(1f, 1f, 1f, idle ? m_idleAlpha : 1f);
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            eventData.useDragThreshold = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (m_pressed)
            {
                return;
            }

            m_dragged = false;
            m_pointerId = eventData.pointerId;
            m_pressed = true;
            m_worldDrag = WorldDrag?.Invoke(eventData.position, UnityEngine.TouchPhase.Began) == true;
            if (m_worldDrag)
            {
                OnMoved(Vector2.zero);
                return;
            }
            m_baseImage.rectTransform.anchoredPosition = Local(eventData);
            SetIdle(false);
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!m_pressed || eventData.pointerId != m_pointerId)
            {
                return;
            }

            if (m_worldDrag)
            {
                WorldDrag?.Invoke(eventData.position, UnityEngine.TouchPhase.Moved);
                return;
            }

            // 짧게 밀어도 바로 걷고, 길게 밀면 받침도 따라와서 되돌리기 쉽다.
            Vector2 finger = Local(eventData);
            float reach = m_radius * k_Travel;
            Vector2 offset = Vector2.ClampMagnitude(finger - m_baseImage.rectTransform.anchoredPosition, reach);
            m_baseImage.rectTransform.anchoredPosition = finger - offset;
            Vector2 move = offset.sqrMagnitude > k_DeadZone * k_DeadZone ? offset.normalized : Vector2.zero;
            m_knobImage.rectTransform.anchoredPosition = move * m_radius;
            if (move != Vector2.zero) m_dragged = true;
            OnMoved(move);
        }

        private static bool Canceled(PointerEventData data)
        {
            if (!(data is ExtendedPointerEventData input) || !(input.device is Touchscreen screen)) return false;
            foreach (var touch in screen.touches)
            {
                if (touch.touchId.ReadValue() == input.touchId)
                    return touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled;
            }
            // 손가락을 잃었을 때 마지막 위치에 가지를 붙이지 않는다.
            return true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (m_pressed && eventData.pointerId == m_pointerId)
            {
                if (Canceled(eventData))
                {
                    Release();
                    return;
                }
                if (m_worldDrag)
                {
                    m_worldDrag = false;
                    WorldDrag?.Invoke(eventData.position, UnityEngine.TouchPhase.Ended);
                    Release();
                    return;
                }
                bool tap = !m_dragged && (eventData.pressPosition - eventData.position).sqrMagnitude <= k_DeadZone * k_DeadZone;
                Release();
                if (tap) Tapped?.Invoke(eventData.position);
            }
        }

        private void OnDisable()
        {
            Release();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                Release();
            }
        }

        // 누른 채 앱이 포커스를 잃으면 떼는 신호가 오지 않아 웜뱃이 계속 걷는다. 포커스를 잃을 때도 뗀다
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                Release();
            }
        }

        private void Release()
        {
            if (!m_pressed && m_keys == Vector2.zero)
            {
                return;
            }

            if (m_worldDrag)
            {
                m_worldDrag = false;
                WorldDrag?.Invoke(Vector2.zero, UnityEngine.TouchPhase.Canceled);
            }
            m_pressed = false;
            m_keys = Vector2.zero;
            m_baseImage.rectTransform.anchoredPosition = m_rest;
            m_knobImage.rectTransform.anchoredPosition = Vector2.zero;
            SetIdle(true);
            OnMoved(Vector2.zero);
        }

        // 키보드 방향이 바뀔 때만 보낸다(누르고 있는 조이스틱이 먼저)
        private void Update()
        {
            Keyboard keyboard = Keyboard.current;

            if (m_pressed || keyboard == null)
            {
                return;
            }

            Vector2 keys = Direction(keyboard);

            if (keys == m_keys)
            {
                return;
            }

            m_keys = keys;
            m_knobImage.rectTransform.anchoredPosition = keys * m_radius;
            SetIdle(keys == Vector2.zero);
            OnMoved(keys);
        }

        internal static Vector2 Direction(Keyboard keyboard)
        {
            return new Vector2(
                Axis(keyboard.dKey, keyboard.rightArrowKey) - Axis(keyboard.aKey, keyboard.leftArrowKey),
                Axis(keyboard.wKey, keyboard.upArrowKey) - Axis(keyboard.sKey, keyboard.downArrowKey)).normalized;
        }

        private static float Axis(UnityEngine.InputSystem.Controls.KeyControl key, UnityEngine.InputSystem.Controls.KeyControl arrow)
        {
            return key.isPressed || arrow.isPressed ? 1f : 0f;
        }

        // 영역 피벗 기준 좌표. 받침 앵커가 영역 피벗과 같은 점이라 그대로 받침 위치가 된다
        private Vector2 Local(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_area, eventData.position, eventData.pressEventCamera, out Vector2 local);
            return local;
        }

        private void OnMoved(Vector2 value)
        {
            Moved?.Invoke(value);
        }
    }
}
