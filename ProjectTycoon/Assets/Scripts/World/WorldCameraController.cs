using System;
using UnityEngine;

namespace ZooTycoon.World
{
    // 설계 09: 직교 카메라가 웜뱃을 부드럽게 따라가고, 가게 경계(판 칸 + 둘레 흙 한 칸) 밖을 비추지 않게 가둔다.
    // 오른쪽 메뉴 버튼 줄이 덮는 폭은 빼고 본다: 웜뱃은 남은 폭의 가운데, 경계도 오른쪽으로 그 폭만큼 더 간다.
    // 위쪽 카드 띠(할 일 · 평가 카드)가 덮는 높이만큼 경계 위로도 더 간다(2026-10-12 사용자: 위쪽 벽 칠판 · 길잡이 화살표가 카드 밑에 깔렸다)
    // 설계 18: 편집 모드에서는 따라가지 않고 빈 곳 드래그로 팬(같은 경계 안)
    // 비추기(Spot): 잠깐 다른 곳을 당겨서 보여 주고 웜뱃에게 돌아온다(점원이 굴에서 나올 때). 조작하면 바로 돌아온다
    // 설계 49 넓게 보기(Wide): 낚시판 보기 동안 절반 배율로 물러나 경계 가운데에 선다(낚시터 전체가 한 화면)
    [RequireComponent(typeof(Camera))]
    public sealed class WorldCameraController : MonoBehaviour
    {
        private const float k_Depth = -10f;
        // 넓게 보기 배율(정수 배라야 픽셀이 고르다)
        private const float k_WideZoom = 2f;

        [Tooltip("웜뱃을 따라잡는 시간(초). 작을수록 딱 붙는다")]
        [SerializeField] private float m_followSeconds = 0.15f;
        [Tooltip("비추기: 당겨 보는 배율(정수 배라야 픽셀이 고르다)과 당기고 푸는 시간(초)")]
        [SerializeField] private float m_spotZoom = 2f;
        [SerializeField] private float m_spotSeconds = 0.25f;
        [Tooltip("오른쪽 메뉴 버튼 줄이 덮는 화면 폭 비율. 카메라가 경계 오른쪽으로 그만큼 더 가서 오른쪽 끝 사물이 버튼 밑에서 나온다")]
        [SerializeField] private float m_rightInset = 0.13f;
        [Tooltip("위쪽 카드 띠(할 일 · 평가 카드)가 덮는 화면 높이 비율. 카메라가 경계 위로 그만큼 더 가서 위쪽 벽 사물이 카드 밑에서 나온다")]
        [SerializeField] private float m_topInset = 0.09f;

        internal ZooTycoon.Core.StoryScene Story { private get; set; }
        private Camera m_camera;
        private Transform m_target;
        private Func<Vector2, Vector2> m_framing;
        private Rect m_bounds;
        private Vector2 m_velocity;
        private Vector2 m_focus;
        private bool m_following = true;
        private float m_size;
        private float m_sizeVelocity;
        private Func<Vector2> m_spot;
        private Func<bool> m_spotCancel;
        private float m_spotLeft;
        private float m_spotZoomNow = 1f;
        private bool m_wide;
        private bool m_mill;
#if UNITY_STANDALONE
        private bool m_workshop;
#endif

        private void Awake()
        {
            m_camera = GetComponent<Camera>();
#if UNITY_STANDALONE
            m_rightInset = 0f;
#endif
            m_size = m_camera.orthographicSize;
        }

        // seconds 동안 at을 당겨서(zoom 배, 0이면 기본 당김) 따라간다. cancel이 참이 되면 그만둔다. 편집 모드에서는 하지 않는다
        public void Spot(Func<Vector2> at, float seconds, Func<bool> cancel, float zoom = 0f)
        {
            if (m_following)
            {
                m_spot = at;
                m_spotCancel = cancel;
                m_spotLeft = seconds;
                m_spotZoomNow = zoom > 0f ? zoom : m_spotZoom;
            }
        }

        public void Follow(Transform target, Rect bounds, Func<Vector2, Vector2> framing = null, bool workshop = false, bool mill = false)
        {
            m_target = target;
            m_framing = framing;
            m_mill = mill;
            m_bounds = bounds;
#if UNITY_STANDALONE
            m_workshop = workshop;
            m_size = DesktopSize();
            m_camera.orthographicSize = m_size;
            m_sizeVelocity = 0f;
#endif
            m_spotLeft = 0f;
            Apply(Clamp(Frame(target.position)));
        }

        // 굴을 넓히면 경계가 바뀐다
        public void SetBounds(Rect bounds)
        {
            m_bounds = bounds;
#if UNITY_STANDALONE
            m_size = DesktopSize();
#endif
        }

#if UNITY_STANDALONE
        private float DesktopSize()
        {
            // 가게 경계에는 좌우 한 칸씩 아직 파지 않은 흙이 포함된다.
            if (m_workshop && m_bounds.width <= 14f && m_bounds.height <= 7f)
            {
                return 2.7f;
            }
            bool small = m_workshop ? m_bounds.width <= 14f : m_bounds.width <= 10f;
            return small ? 3.375f : 4.5f;
        }
#endif

        // 편집 모드: 멈춰 서서 팬만 받는다. 다시 따라갈 때는 제자리에서 부드럽게 붙는다
        public void SetFollowing(bool following)
        {
            m_following = following;
            m_velocity = Vector2.zero;
            m_spotLeft = 0f;
#if UNITY_STANDALONE
            if (!following)
            {
                // 아래 작업대를 제외한 70%에 파기 표식까지 맞춘다. 큰 굴은 기존처럼 끌어서 본다.
                float half = Mathf.Max(m_bounds.height / 1.4f, m_bounds.width / (2f * m_camera.aspect));
                m_camera.orthographicSize = Mathf.Clamp(half, m_size, m_size * 1.5f);
                m_sizeVelocity = 0f;
                Apply(Clamp(m_focus + Vector2.down * m_camera.orthographicSize * 0.3f));
            }
#endif
        }

        public void Pan(Vector2 delta)
        {
            if (!m_wide)
            {
                Apply(Clamp(m_focus + delta));
            }
        }

        public void SetWide(bool wide)
        {
            m_wide = wide;
            m_velocity = Vector2.zero;
        }

        private void LateUpdate()
        {
            m_spotLeft = m_spotLeft > 0f && !m_spotCancel() ? m_spotLeft - Time.unscaledDeltaTime : 0f;
            bool spot = m_spotLeft > 0f;
            float wideSize = m_size * k_WideZoom;
#if UNITY_STANDALONE
            wideSize = Mathf.Max(wideSize, m_bounds.height * 0.5f, m_bounds.width * 0.5f / m_camera.aspect);
            if (!m_following && !m_wide) return;
#endif
            float goal = spot ? m_size / m_spotZoomNow : m_wide ? wideSize : m_size;
            // 좁은 밭에서 얼굴과 대사를 담을 너비를 남긴다. 추적 대상은 계속 주인공이다.
            bool neighbors = Story != null && (Story.Helping || Story.AtSupper || Story.InOrchard || Story.AtCafe);
            // 세로로 긴 물길에서도 양쪽 수문과 부표가 함께 보이게 한다.
            if (m_mill) goal = Mathf.Max(goal, 3.02f / m_camera.aspect);
            if (neighbors) goal = Mathf.Max(goal, (Story.InOrchard || Story.AtCafe ? 2.52f : 2.15f) / m_camera.aspect);
            m_camera.orthographicSize = Mathf.SmoothDamp(m_camera.orthographicSize, goal, ref m_sizeVelocity, m_spotSeconds, Mathf.Infinity,
                Time.unscaledDeltaTime);

            if (m_wide)
            {
                Apply(Vector2.SmoothDamp(m_focus, m_bounds.center, ref m_velocity, m_spotSeconds, Mathf.Infinity, Time.unscaledDeltaTime));
                return;
            }

            if (m_target == null || !m_following)
            {
                return;
            }

            Vector2 focus = spot ? m_spot() : (Vector2)m_target.position;
            Vector2 next = Vector2.SmoothDamp(m_focus, Clamp(Frame(focus)), ref m_velocity, spot ? m_spotSeconds : m_followSeconds, Mathf.Infinity, spot ? Time.unscaledDeltaTime : Time.deltaTime);
            Apply(next);
        }

        private void Apply(Vector2 focus)
        {
            // 추적은 소수 좌표로 계속하고, 그릴 때만 화면의 한 픽셀에 맞춰 이름표 획이 떨리지 않게 한다.
            m_focus = focus;
            float step = 2f * m_camera.orthographicSize / Mathf.Max(1, m_camera.pixelHeight);
            transform.position = new Vector3(Mathf.Round(focus.x / step) * step, Mathf.Round(focus.y / step) * step, k_Depth);
        }

        // 따라가는 것을 버튼 줄이 덮지 않는 폭의 가운데에 둔다(카메라를 버튼 줄 반 폭만큼 오른쪽으로)
        private Vector2 Frame(Vector2 at)
        {
            // 마을 중앙 고정보다 온실 앞 세 사람을 우선한다.
            if (m_spotLeft <= 0f && Story?.Sharing == true) return at + Vector2.right * Story.GiftPan;
            Vector2 frame = at + new Vector2(m_camera.orthographicSize * m_camera.aspect * m_rightInset, 0f);
            return m_framing != null && m_spotLeft <= 0f ? m_framing(frame) : frame;
        }

        private Vector2 Clamp(Vector2 focus)
        {
            float hh = m_camera.orthographicSize;
            float hw = hh * m_camera.aspect;
            Rect frame = m_bounds;
#if UNITY_STANDALONE
            if (!m_following)
            {
                // 맨 아래 파기 표식도 작업대 위까지 끌어올릴 수 있어야 한다.
                frame.yMin -= 0.62f * hh;
            }
            else if (m_workshop && m_spotLeft <= 0f && Story?.Helping != true)
            {
                // 평소에는 파기 여백을 줄이고 입구와 양쪽 작업대를 함께 비춘다.
                frame.xMin += 0.44f * hh;
                frame.xMax -= 0.44f * hh;
                frame.yMin += 0.42f * hh;
            }
#endif
            return new Vector2(ClampAxis(focus.x, frame.xMin + hw, frame.xMax - hw + 2f * hw * m_rightInset),
                ClampAxis(focus.y, frame.yMin + hh, frame.yMax - hh + 2f * hh * m_topInset));
        }

        // 경계가 화면보다 좁으면 가운데
        private static float ClampAxis(float value, float min, float max)
        {
            return min > max ? (min + max) * 0.5f : Mathf.Clamp(value, min, max);
        }
    }
}
