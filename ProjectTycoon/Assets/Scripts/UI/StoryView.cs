using System;
using System.Collections;
using GameKit.UI;
using GameKit.Audio;
using ZooTycoon.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZooTycoon.UI
{
    // 쪽지는 HUD에 남고, 누를 때만 책장이 열린다.
    public sealed class StoryView : UIView
    {
        private Button m_note;
        private CanvasGroup m_root;
        private RectTransform m_page;
        private RectTransform m_picture;
        private RectTransform m_supper;
        private Image m_portrait;
        private Image m_item;
        private Image m_pair;
        private Vector2 m_portraitAt;
        private Vector2 m_itemAt;
        private Vector2 m_pairAt;
        private TMP_Text m_heading;
        private TMP_Text m_caption;
        private TMP_Text m_words;
        private TMP_Text m_footer;
        private Button m_main;
        private Button m_other;
        private Coroutine m_knocks;
        private Vector2 m_rest;
        private Coroutine m_motion;
        private string m_lastNote;
        private string m_lastIcon;

        public event Action NotePressed;
        public event Action MainPressed;
        public event Action OtherPressed;
        public event Action ClosePressed;
        public event Action Closed;
        public RectTransform NoteAnchor => (RectTransform)m_note.transform;
        public bool Visible => m_root.gameObject.activeSelf;

        private void Awake()
        {
            m_note = transform.Find("Note").GetComponent<Button>();
            m_root = transform.Find("Popup").GetComponent<CanvasGroup>();
            m_page = (RectTransform)m_root.transform.Find("Page");
            m_rest = m_page.anchoredPosition;
            m_picture = (RectTransform)m_page.Find("Picture");
            m_supper = (RectTransform)m_page.Find("Supper");
            m_portrait = m_picture.Find("Resident").GetComponent<Image>();
            m_item = m_picture.Find("Item").GetComponent<Image>();
            m_pair = m_picture.Find("Pair").GetComponent<Image>();
            m_portraitAt = m_portrait.rectTransform.anchoredPosition;
            m_itemAt = m_item.rectTransform.anchoredPosition;
            m_pairAt = m_pair.rectTransform.anchoredPosition;
            m_heading = m_page.Find("Heading").GetComponent<TMP_Text>();
            m_caption = m_page.Find("Caption").GetComponent<TMP_Text>();
            m_words = m_page.Find("Words").GetComponent<TMP_Text>();
            m_footer = m_page.Find("Footer").GetComponent<TMP_Text>();
            m_main = m_page.Find("Main").GetComponent<Button>();
            m_other = m_page.Find("Other").GetComponent<Button>();
            m_note.onClick.AddListener(() => NotePressed?.Invoke());
            m_main.onClick.AddListener(() => MainPressed?.Invoke());
            m_other.onClick.AddListener(() => OtherPressed?.Invoke());
            m_page.Find("Close").GetComponent<Button>().onClick.AddListener(() => ClosePressed?.Invoke());
            m_root.transform.Find("Dim").GetComponent<Button>().onClick.AddListener(() => ClosePressed?.Invoke());
            m_root.gameObject.SetActive(false);
            m_note.gameObject.SetActive(false);
        }

        public void Note(string label, string path)
        {
            if (label == m_lastNote && path == m_lastIcon) return;
            m_lastNote = label;
            m_lastIcon = path;
            m_note.gameObject.SetActive(label != null);
            if (label == null) return;
            m_note.transform.Find("Label").GetComponent<TMP_Text>().text = label;
            Put(m_note.transform.Find("Icon").GetComponent<Image>(), path);
        }

        public void Show(string title, string caption, string words, string footer, string main, string other)
        {
            if (!Visible)
            {
                if (!m_supper.gameObject.activeSelf) m_root.transform.Find("Dim").GetComponent<Image>().color = new Color32(58, 36, 34, 142);
                m_root.gameObject.SetActive(true);
                m_motion = StartCoroutine(UiFx.Appear(m_root, m_page, m_rest, 0));
            }
            m_heading.text = title;
            m_caption.text = caption;
            m_words.text = words;
            m_footer.text = footer;
            Label(m_main, main);
            Label(m_other, other);
        }

        private static void Label(Button button, string text)
        {
            button.gameObject.SetActive(text != null);
            button.transform.Find("Label").GetComponent<TMP_Text>().text = text ?? "";
        }

        public void Picture(string actor, string icon, string extra = null, bool friends = false)
        {
            m_supper.gameObject.SetActive(false);
            m_picture.gameObject.SetActive(true);
            // 두 사람이 마주 보는 장면에는 둘 다 초상화 크기를 쓴다. 빵 선택은 원래 배치다.
            Vector2 side = Vector2.right * (m_picture.rect.width * 0.30f);
            m_portrait.rectTransform.anchoredPosition = friends ? -side : m_portraitAt;
            m_item.rectTransform.anchoredPosition = friends ? Vector2.zero : m_itemAt;
            m_pair.rectTransform.anchoredPosition = friends ? side : m_pairAt;
            Put(m_portrait, actor);
            Put(m_item, icon, width: friends ? m_picture.rect.width / 4f : 0f);
            Put(m_pair, extra, friends ? m_portrait : null);
            Pulse(m_item.rectTransform);
        }

        public void Album(string[] faces, bool[] finished)
        {
            Supper(-1, null, faces);
            for (int i = 0; i < faces.Length; i++)
                m_supper.Find("Seat" + i).GetComponent<Image>().color = finished[i] ? Color.white : new Color(0.31f, 0.27f, 0.32f, 0.6f);
        }

        public void Supper(int page, string bread, string[] faces)
        {
            m_supper.gameObject.SetActive(true);
            m_picture.gameObject.SetActive(false);
            for (int i = 0; i < faces.Length; i++)
            {
                Image face = m_supper.Find("Seat" + i).GetComponent<Image>();
                Put(face, faces[i]);
                face.color = Color.white;
            }
            m_supper.Find("Hero").gameObject.SetActive(page >= 2);
            m_supper.Find("Crumbs").gameObject.SetActive(page >= 2);
            m_supper.Find("Bird").gameObject.SetActive(page >= 1);
            m_supper.Find("Friend").gameObject.SetActive(page >= 2);
            if (page == 0) m_knocks = StartCoroutine(SupperKnocks());
            m_supper.Find("Berry").gameObject.SetActive(page >= 3);
            Image loaf = m_supper.Find("Bread").GetComponent<Image>();
            Put(loaf, page < 0 ? null : page >= 3 ? bread : "Sprites/Stories/bread_bag");
            if (page >= 0) m_root.transform.Find("Dim").GetComponent<Image>().color = new Color32(86, 44, 34, 180);
            loaf.rectTransform.anchoredPosition = new Vector2(0, page == 4 ? -92 : 5);
            if (page == 4) loaf.rectTransform.sizeDelta *= 0.64f;
            Pulse((RectTransform)m_supper.Find(page == 0 ? "Lamp" : page == 1 ? "Stool" : "Bread"));
        }

        public void AnswerKnocks()
        {
            if (m_knocks != null) StopCoroutine(m_knocks);
            m_knocks = StartCoroutine(SupperKnocks(true));
        }

        private IEnumerator SupperKnocks(bool fromKitchen = false)
        {
            for (int beat = 0; beat < 2; beat++)
            {
                yield return new WaitForSecondsRealtime(0.27f);
                SoundManager.Instance.Play(beat == 0 ? SoundTable.k_DrawTap0 : SoundTable.k_DrawTap1);
                Pulse(fromKitchen ? m_pair.rectTransform : (RectTransform)m_supper.Find(beat == 0 ? "Plate" : "Cup"));
            }
            m_knocks = null;
        }

        public void Knock(int beat)
        {
            SoundManager.Instance.Play(beat == 0 ? SoundTable.k_DrawTap0 : SoundTable.k_DrawTap1);
            Pulse(m_item.rectTransform);
        }

        private void Pulse(RectTransform art)
        {
            StartCoroutine(Nod(art));
        }

        private static IEnumerator Nod(RectTransform art)
        {
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                art.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 21f) * 6f);
                yield return null;
            }
            art.localRotation = Quaternion.identity;
        }

        private static void Put(Image image, string path, Image sizeLike = null, float width = 0f)
        {
            Sprite sprite = path == null ? null : Resources.Load<Sprite>(path);
            image.enabled = sprite != null;
            if (sprite == null) return;
            image.sprite = sprite;
            RectTransform rect = image.rectTransform;
            // 원본 그림이 바뀌어도 프리팹의 상자 안에서 정수 배로 맞춘다.
            Vector2 bounds = ((RectTransform)rect.parent).rect.size;
            if ((sizeLike ?? image).GetComponent<LayoutElement>() is LayoutElement box)
                bounds = new Vector2(box.preferredWidth, box.preferredHeight);
            if (width > 0f) bounds.x = width;
            float scale = Mathf.Max(1, Mathf.Floor(Mathf.Min(bounds.x / sprite.rect.width, bounds.y / sprite.rect.height)));
            rect.sizeDelta = sprite.rect.size * scale;
        }

        public void Close()
        {
            if (!Visible) return;
            if (m_motion != null) StopCoroutine(m_motion);
            m_root.gameObject.SetActive(false);
            m_page.anchoredPosition = m_rest;
            if (m_knocks != null) StopCoroutine(m_knocks);
            m_knocks = null;
            Closed?.Invoke();
        }
    }
}
