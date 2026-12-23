using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GameKit.UI;
using GameKit.Audio;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    // 연출 1차: 상단 바는 코인만. 값이 바뀌면 0.25초 동안 숫자가 오른다(첫 표시는 즉시)
    // 숫자는 공용 코인 캡슐(Prefabs/UI/CoinPill) 안의 금색 글자.
    // 설계 30: 석상 축복이 걸린 동안 코인 아래 축복 알약(아이콘 · 효과 · 남은 시간, 마지막 10초는 깜빡임). 그동안 쓴 코인 표시는 그 아래로 내려간다.
    // 설계 40 · 41: 별 평가 중에는 화면 위 가운데에 평가 카드 하나(별 · 「★7 평가」 · 남은 시간과 줄어드는 막대 · 조건 칸: 아이콘 + 진행/목표, 채우면 초록 체크 · 실망이 상한에 닿으면 빨강). 왼쪽 알약 줄과 따로다.
    // 설계 31 · 32 · 55: 떠돌이 행상은 왼쪽 소식 줄에 늘 보인다(얼굴 + 시간 이름표, 와 있으면 「!」, 없으면 회색 얼굴. 단추가 아니라 오른쪽 줄에서 옮김, 2026-10-12 사용자).
    // 왼쪽 알약은 코인 아래로 위에서부터 쌓이고(축복 → 물때), 그 아래 간격을 두고 소식 줄(행상, 뒤에 광고 · 상점)
    // 설계 49: 낚시터에 있는 동안 물때 알약(「물때 7/10」, 대물 물때에는 「대물!」만, 2026-10-06 사용자)
    // 설계 54 · 55: 할 일 카드(QuestCard)는 위 가운데. 위 가운데는 「지금 목표」 자리라 평가 카드가 뜨면 카드는 숨는다(2026-10-08 사용자)
    public sealed class TopBarView : UIView
    {
        private const float k_CountSeconds = 0.25f;
        private const float k_SpentSeconds = 0.8f;
        private const float k_SpentFade = 0.3f;
        private const double k_BlinkSeconds = 10d;
        private const float k_BlinkSpeed = 4f;
        private const float k_BlinkMin = 0.45f;
        // 왼쪽 알약끼리 · 평가 카드 밑과 첫 알약 사이(코인 알약과 첫 알약 사이와 같다)
        private const float k_Gap = 8f;
        // 재화 알약과 소식 줄(행상) 사이: 재화와 섞여 보이지 않게 띄운다(2026-10-12 사용자)
        private const float k_NewsGap = 32f;
        // 설계 41 조건 칸 하나: 아이콘(아이콘 목록 id 또는 Resources 경로) · 값(진행/목표) · 상태. 매 프레임 읽는다
        public sealed class GoalData
        {
            public string Icon;
            public Func<string> Value;
            public Func<InfoTile.State> State;
        }

        [SerializeField] private TMP_Text m_coinsText;
        [Tooltip("코인을 쓴 순간 캡슐 아래에 잠깐 뜨는 「-24」(작은 코인 캡슐)")]
        [SerializeField] private CanvasGroup m_spent;
        [SerializeField] private TMP_Text m_spentText;
        [Tooltip("설계 30 축복 알약(코인 캡슐 바로 아래)")]
        [SerializeField] private CanvasGroup m_blessing;
        [SerializeField] private Image m_blessingIcon;
        [SerializeField] private TMP_Text m_blessingText;
        [SerializeField] private TMP_Text m_blessingTime;
        [Tooltip("설계 55 행상(오른쪽 메뉴 줄): 얼굴 단추 · 아래 남은 시간 · 와 있으면 「!」. 누르지 않는다(2026-10-09 사용자)")]
        [SerializeField] private CanvasGroup m_merchant;
        [SerializeField] private Image m_merchantIcon;
        [Tooltip("행상이 없을 때 얼굴(색을 뺀 회색 그림, 2026-10-09 사용자). 있을 때 얼굴은 m_merchantIcon의 그림")]
        [SerializeField] private Sprite m_merchantAway;
        [SerializeField] private TMP_Text m_merchantTime;
        [Tooltip("설계 57: 와 있고 아직 좌판을 안 열었으면 레드닷")]
        [SerializeField] private RedDot m_merchantBadge;
        [Tooltip("설계 59 · 63: 편지 단추(오른쪽 메뉴 줄 맨 아래, MainScene이 MenuRail에 넣는다). 레드닷 = 안 읽은 편지 수, 누르면 편지 카드")]
        [SerializeField] private CanvasGroup m_mail;
        [SerializeField] private Button m_mailButton;
        [SerializeField] private RedDot m_mailBadge;
        [Tooltip("설계 63: 안 읽은 편지가 있는 동안 단추 뒤에서 숨쉬는 금빛 테")]
        [SerializeField] private Image m_mailGlow;
        [Tooltip("설계 49 물때 알약(행상 알약 아래): 물고기 아이콘 · 「물때」 · 「7/10」")]
        [SerializeField] private CanvasGroup m_wave;
        [SerializeField] private TMP_Text m_waveText;
        [SerializeField] private TMP_Text m_waveValue;
        [Tooltip("설계 41 평가 카드(화면 위 가운데): 별 · 「★7 평가」 · 남은 시간 · 시간 막대 · 조건 칸")]
        [SerializeField] private CanvasGroup m_evaluation;
        [SerializeField] private Image m_evaluationIcon;
        [Tooltip("별 그림(EvaluationView와 같은 다섯 장)")]
        [SerializeField] private Sprite[] m_stars;
        [SerializeField] private TMP_Text m_evaluationText;
        [SerializeField] private TMP_Text m_evaluationTime;
        [Tooltip("남은 시간 막대(Filled)")]
        [SerializeField] private Image m_evaluationBar;
        [Tooltip("조건 칸(큰 평가는 넷)")]
        [SerializeField] private InfoTile[] m_goals;
        [Tooltip("이름으로 찾는 조건 아이콘(말풍선 ♥ · !!). 빵은 Resources 경로")]
        [SerializeField] private List<InfoTile.IconRef> m_icons = new List<InfoTile.IconRef>();
        [Tooltip("설계 55 할 일 카드(위 가운데)")]
        [SerializeField] private QuestCard m_quest;

        private Func<double, string> m_format;
        private double m_from;
        private double m_target;
        private double m_shown;
        private float m_t = 1f;
        private bool m_first = true;
        private float m_spentLeft;
        private Vector2 m_spentRest;
        private Func<double> m_blessingLeft;
        private float m_blessingDelay;
        private Func<double> m_merchantLeft;
        private Sprite m_merchantHere;
        private Func<double> m_evaluationLeft;
        private double m_evaluationTotal;
        private IReadOnlyList<GoalData> m_goalData;
        private float m_pillTop;
        // 설계 62 · 63: 안 읽은 편지 되풀이 톡 · 빛 테 숨쉬기(주기 · 알파) · 봉투 날아오기(초 · 옆으로 휘는 폭 · 기울기)
        private const float k_MailNagSeconds = 10f;
        private const float k_MailGlowSeconds = 1.2f;
        private const float k_MailGlowMin = 0.25f;
        private const float k_MailGlowMax = 0.9f;
        private const float k_MailFlightSeconds = 0.6f;
        private const float k_MailFlightArc = 40f;
        private const float k_MailFlightTilt = 12f;
        private Coroutine m_mailNag;

        public bool SpentVisible => m_spentLeft > 0f;
        public QuestCard Quest => m_quest;
        // 설계 63: 메뉴 줄에 넣을 편지 단추
        internal Button MailShortcut => m_mailButton;
        public RectTransform MailButton => (RectTransform)m_mail.transform;
        public event Action MailClicked;

        private void Awake()
        {
            m_spent.gameObject.SetActive(false);
            m_blessing.gameObject.SetActive(false);
            m_merchant.gameObject.SetActive(false);
            m_mailButton.onClick.AddListener(() => MailClicked?.Invoke());
            m_mailGlow.gameObject.SetActive(false);
            m_wave.gameObject.SetActive(false);
            m_evaluation.gameObject.SetActive(false);

            foreach (InfoTile goal in m_goals)
            {
                goal.gameObject.SetActive(false);
            }
            m_spentRest = ((RectTransform)m_spent.transform).anchoredPosition;
            m_pillTop = ((RectTransform)m_blessing.transform).anchoredPosition.y;
            m_quest.VisibilityChanged += Stack;
            m_merchantHere = m_merchantIcon.sprite;
        }

        // delay: 석상 팝업에서 이름이 도는 동안은 결과를 미리 보이지 않는다
        // remaining: 남은 초를 읽는 함수(모델 시간을 그대로 보인다)
        public void ShowBlessing(string iconPath, string text, Func<double> remaining, float delay)
        {
            m_blessingIcon.sprite = Resources.Load<Sprite>(iconPath);
            m_blessingText.text = text;
            m_blessingLeft = remaining;
            m_blessingDelay = delay;

            if (delay <= 0f)
            {
                Reveal();
            }
        }

        // 걸려 있던 축복이 풀리면 은은한 소리
        public void HideBlessing()
        {
            m_blessingDelay = 0f;

            if (!m_blessing.gameObject.activeSelf)
            {
                return;
            }

            m_blessing.gameObject.SetActive(false);
            Stack();
            SoundManager.Instance.Play(SoundTable.k_BlessingEnd);
        }

        // 설계 31 · 32 · 55: remaining = 남은 시간(떠날 때까지 · 다음에 올 때까지). 없으면 회색 얼굴, 와 있으면 레드닷(좌판을 열면 꺼짐, 설계 57), arrived면 톡 튀며 소리
        public void ShowMerchant(bool present, Func<double> remaining, bool arrived)
        {
            m_merchantBadge.Set(present);
            m_merchantIcon.sprite = present ? m_merchantHere : m_merchantAway;
            m_merchantLeft = remaining;
            m_merchantTime.text = BigNumberFormatter.Clock(remaining());
            m_merchant.gameObject.SetActive(true);
            Stack();

            if (arrived)
            {
                StartCoroutine(UiFx.Pulse((RectTransform)m_merchant.transform));
                SoundManager.Instance.Play(SoundTable.k_MerchantArrive);
            }
        }

        // 설계 57: 좌판을 열어 봤다 — 떠날 때까지 레드닷을 끈다(다시 오면 ShowMerchant가 켠다)
        public void SetMerchantSeen()
        {
            m_merchantBadge.Set(false);
        }

        // 설계 59: 편지 단추 — 안 읽은 편지 수(0이면 점 없음)
        public void ShowMail(int unread)
        {
            m_mailBadge.Set(unread);
            m_mail.gameObject.SetActive(true);
        }

        // 할 일 「가기」가 우편함을 가리킨다
        public void PointMail()
        {
            StartCoroutine(UiFx.Pulse((RectTransform)m_mail.transform));
        }

        // 설계 62 · 63: 안 읽은 편지가 있는 동안 단추 뒤 금빛 테가 숨쉬고 k_MailNagSeconds마다 단추가 톡(사용자 「알림이 왔는지 알기 힘듦」)
        public void SetMailNag(bool on)
        {
            if (m_mailNag != null)
            {
                StopCoroutine(m_mailNag);
                m_mailNag = null;
            }

            m_mailGlow.gameObject.SetActive(on);

            if (on && isActiveAndEnabled)
            {
                m_mailNag = StartCoroutine(MailNag());
            }
        }

        private IEnumerator MailNag()
        {
            float nag = 0f;

            while (true)
            {
                float k = (Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / k_MailGlowSeconds) + 1f) * 0.5f;
                Color color = m_mailGlow.color;
                color.a = Mathf.Lerp(k_MailGlowMin, k_MailGlowMax, k);
                m_mailGlow.color = color;
                nag += Time.unscaledDeltaTime;

                if (nag >= k_MailNagSeconds)
                {
                    nag = 0f;
                    yield return UiFx.Pulse((RectTransform)m_mail.transform);
                }

                yield return null;
            }
        }

        // 설계 62 · 63: 편지가 왔다 — 단추 그림 복사본이 화면 위 가운데에서 단추로 날아와 꽂히고 톡
        public void FlyMailIn()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            StartCoroutine(MailFlight());
        }

        private IEnumerator MailFlight()
        {
            RectTransform tile = (RectTransform)m_mail.transform;
            GameObject copy = Instantiate(m_mail.gameObject, tile.parent);
            copy.name = "MailFlight";

            foreach (Button button in copy.GetComponentsInChildren<Button>(true))
            {
                button.enabled = false;
            }

            foreach (RedDot dot in copy.GetComponentsInChildren<RedDot>(true))
            {
                dot.gameObject.SetActive(false);
            }

            Transform glow = copy.transform.Find(m_mailGlow.name);

            if (glow != null)
            {
                glow.gameObject.SetActive(false);
            }

            RectTransform flyer = (RectTransform)copy.transform;
            flyer.SetAsLastSibling();
            RectTransform canvas = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
            Vector3 top = canvas.TransformPoint(new Vector3(0f, canvas.rect.yMax, 0f));
            Vector3 from = tile.parent.InverseTransformPoint(top) + Vector3.up * tile.rect.height;
            // 설계 63: 단추가 오른쪽 메뉴 줄에 있어 왼쪽으로 휜다
            from.x = tile.localPosition.x - k_MailFlightArc;
            Vector3 to = tile.localPosition;

            for (float t = 0f; t < k_MailFlightSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / k_MailFlightSeconds;
                float ease = 1f - (1f - k) * (1f - k);
                flyer.localPosition = Vector3.Lerp(from, to, ease) - Vector3.right * (Mathf.Sin(k * Mathf.PI) * k_MailFlightArc);
                flyer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * Mathf.PI * 2f) * k_MailFlightTilt);
                yield return null;
            }

            Destroy(copy);
            yield return UiFx.Pulse(tile);
        }

        // 설계 49: 물때 알약. value가 null이면 값 칸을 숨긴다(대물 물때의 「대물!」), pulse면 톡 튄다
        public void ShowWave(string text, string value, bool pulse)
        {
            m_waveText.text = text;
            m_waveValue.gameObject.SetActive(value != null);
            m_waveValue.text = value;

            if (!m_wave.gameObject.activeSelf)
            {
                m_wave.gameObject.SetActive(true);
                Stack();
            }

            if (pulse)
            {
                StartCoroutine(UiFx.Pulse((RectTransform)m_wave.transform));
            }
        }

        public void HideWave()
        {
            if (m_wave.gameObject.activeSelf)
            {
                m_wave.gameObject.SetActive(false);
                Stack();
            }
        }

        // 설계 41: 평가 카드를 켠다(남은 시간 · 조건 값은 매 프레임 읽기 함수로). total = 평가 전체 초(막대)
        public void ShowEvaluation(int star, string header, Func<double> remaining, double total, IReadOnlyList<GoalData> goals)
        {
            m_evaluationIcon.sprite = EvaluationView.StarSprite(m_stars, star);
            m_evaluationText.text = header;
            m_evaluationLeft = remaining;
            m_evaluationTotal = total;
            m_goalData = goals;
            m_evaluation.gameObject.SetActive(true);

            for (int i = 0; i < m_goals.Length; i++)
            {
                bool shown = i < goals.Count;
                m_goals[i].gameObject.SetActive(shown);

                if (shown)
                {
                    m_goals[i].SetIcon(InfoTile.Find(m_icons, goals[i].Icon));
                }
            }

            RefreshEvaluation();
            Stack();
            m_quest.SetBlocked(true);
            StartCoroutine(UiFx.Pulse((RectTransform)m_evaluation.transform));
        }

        public void HideEvaluation()
        {
            m_evaluationLeft = null;
            m_evaluation.gameObject.SetActive(false);
            Stack();
            m_quest.SetBlocked(false);
        }

        private void RefreshEvaluation()
        {
            double left = m_evaluationLeft();
            m_evaluationTime.text = BigNumberFormatter.Clock(left);
            m_evaluationBar.fillAmount = m_evaluationTotal > 0d ? Mathf.Clamp01((float)(left / m_evaluationTotal)) : 0f;

            for (int i = 0; i < m_goalData.Count && i < m_goals.Length; i++)
            {
                m_goals[i].SetValue(m_goalData[i].Value(), m_goalData[i].State());
            }
        }

        private void Reveal()
        {
            m_blessingTime.text = BigNumberFormatter.Clock(m_blessingLeft());
            m_blessing.alpha = 1f;
            m_blessing.gameObject.SetActive(true);
            Stack();
        }

        // 켜진 알약을 위에서부터 붙여 놓고, 그 아래 간격을 두고 소식 줄(행상 칸. 뒤에 광고 · 상점이 같은 줄에), 쓴 코인 표시는 맨 아래로. 평가 카드가 떠 있으면 그 아래부터
        private void Stack()
        {
            float y = m_pillTop;

            if (m_evaluation.gameObject.activeSelf)
            {
                RectTransform card = (RectTransform)m_evaluation.transform;
                LayoutRebuilder.ForceRebuildLayoutImmediate(card);
                y = Mathf.Min(y, card.anchoredPosition.y - card.rect.height - k_Gap);
            }
            else if (m_quest.gameObject.activeSelf && (m_blessing.gameObject.activeSelf || m_wave.gameObject.activeSelf))
            {
                // 긴 축복 이름과 남은 시간이 가운데 할 일 카드 뒤에 숨지 않도록 아래로 내린다.
                RectTransform card = (RectTransform)m_quest.transform;
                y = Mathf.Min(y, card.anchoredPosition.y - card.rect.height - k_Gap);
            }

            foreach (CanvasGroup pill in new[] { m_blessing, m_wave })
            {
                if (!pill.gameObject.activeSelf)
                {
                    continue;
                }

                RectTransform rect = (RectTransform)pill.transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
                y -= rect.sizeDelta.y + k_Gap;
            }

            bool news = false;

            foreach (CanvasGroup group in new[] { m_merchant })
            {
                if (group == null || !group.gameObject.activeSelf)
                {
                    continue;
                }

                RectTransform tile = (RectTransform)group.transform;
                y -= news ? 0f : k_NewsGap - k_Gap;
                news = true;
                tile.anchoredPosition = new Vector2(tile.anchoredPosition.x, y);
                y -= tile.sizeDelta.y + k_Gap;
            }

            ((RectTransform)m_spent.transform).anchoredPosition = new Vector2(m_spentRest.x, Mathf.Min(m_spentRest.y, y));
        }

        public void ShowSpent(string text)
        {
            m_spentText.text = text;
            m_spent.alpha = 1f;
            m_spent.gameObject.SetActive(true);
            m_spentLeft = k_SpentSeconds;
        }

        public void SetCoins(double target, Func<double, string> format)
        {
            m_format = format;
            m_from = m_first ? target : m_shown;
            m_target = target;
            m_t = m_first ? 1f : 0f;
            m_first = false;
            Apply();
        }

        private void Update()
        {
            if (m_blessingDelay > 0f)
            {
                m_blessingDelay -= Time.deltaTime;

                if (m_blessingDelay <= 0f)
                {
                    Reveal();
                }
            }
            else if (m_blessing.gameObject.activeSelf)
            {
                double left = m_blessingLeft();
                m_blessingTime.text = BigNumberFormatter.Clock(left);
                m_blessing.alpha = left > k_BlinkSeconds ? 1f : Mathf.Lerp(k_BlinkMin, 1f, Mathf.PingPong(Time.time * k_BlinkSpeed, 1f));
            }

            if (m_merchant.gameObject.activeSelf)
            {
                m_merchantTime.text = BigNumberFormatter.Clock(m_merchantLeft());
            }

            if (m_evaluationLeft != null)
            {
                RefreshEvaluation();
            }

            if (m_spentLeft > 0f)
            {
                m_spentLeft -= Time.unscaledDeltaTime;
                m_spent.alpha = Mathf.Clamp01(m_spentLeft / k_SpentFade);
                m_spent.gameObject.SetActive(m_spentLeft > 0f);
            }

            if (m_t >= 1f)
            {
                return;
            }

            m_t = Mathf.Min(1f, m_t + Time.deltaTime / k_CountSeconds);
            Apply();
        }

        private void Apply()
        {
            m_shown = m_from + (m_target - m_from) * m_t;
            m_coinsText.text = m_format(m_shown);
        }
    }
}
