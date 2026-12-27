using System;
using System.Collections.Generic;
using GameKit.Tables;
using GameKit.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    // PC의 키는 기존 HUD의 동작과 팝업의 바깥 클릭을 그대로 사용한다.
    public sealed class DesktopView : UIView
    {
        [SerializeField] private GameObject m_pause;
        [SerializeField] private GameObject m_hints;
        [SerializeField] private RectTransform m_key;
        [SerializeField] private Button m_menu;
        [SerializeField] private Button m_resume;
        [SerializeField] private Button m_display;
        [SerializeField] private Button m_quit;
        [SerializeField] private TMP_Text m_title;
        [SerializeField] private TMP_Text m_controls;
        [SerializeField] private TMP_Text m_move;

        private readonly List<Button> m_dims = new List<Button>();
        private ControlHudView m_hud;
        private EditModeView m_edit;
        private InventoryView m_bag;
        private ClerkPopupView m_staff;
        private Button m_mail;
        private Vector2 m_direction;
        private float m_speed;
        private bool m_unfocused;
        private TableSet m_tables;
        private bool m_full;

        public void Bind(TableSet tables, ControlHudView hud, EditModeView edit, ClerkPopupView staff,
            InventoryView bag, TopBarView top, Action save)
        {
            m_hud = hud;
            m_edit = edit;
            m_bag = bag;
            m_staff = staff;
            m_mail = top.MailShortcut;
            m_tables = tables;
            m_pause.SetActive(false);
            m_key.GetComponentInChildren<TMP_Text>().text = tables.Text("pc_action");
            m_title.text = tables.Text("pc_pause");
            m_move.text = tables.Text("pc_move");
            m_controls.text = tables.Text("pc_controls");
            m_menu.GetComponentInChildren<TMP_Text>().text = tables.Text("pc_menu");
            m_resume.GetComponentInChildren<TMP_Text>(true).text = tables.Text("pc_resume");
            m_quit.GetComponentInChildren<TMP_Text>(true).text = tables.Text("pc_quit");
            m_menu.onClick.AddListener(() => SetPaused(true));
            m_resume.onClick.AddListener(() => SetPaused(false));
            m_display.onClick.AddListener(ToggleScreen);
            m_quit.onClick.AddListener(() =>
            {
                save();
                Application.Quit();
            });

            var scaler = GetComponentInParent<Canvas>().rootCanvas.GetComponent<CanvasScaler>();
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            // 가로 화면의 하단 편집기와 큰 팝업도 한 화면에 들어오도록 세로 기준을 둔다.
            scaler.referenceResolution = new Vector2(1560f, 1920f);
            hud.UseDesktop(m_key);
            m_edit.FitDesktop();
            // 팝업은 UiFx가 여는 순서로 앞에 놓는다. 시트만 별도 루트 없이 Dim을 둔다.
            foreach (Transform view in transform.parent)
            {
                Transform dim = view.Find("Popup/Dim") ?? view.Find("Dim");
                if (dim != null && dim.TryGetComponent(out Button button)) m_dims.Add(button);
            }
            UpdateDisplay();
        }

        private void Start()
        {
            // 방향키로 이동할 때 마지막으로 클릭한 단추의 포커스까지 옮겨지지 않도록 한다.
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
        }

        private void UpdateDisplay()
        {
            m_full = Screen.fullScreen;
            m_display.GetComponentInChildren<TMP_Text>(true).text = m_tables.Text(m_full ? "pc_window" : "pc_full");
        }

        private void ToggleScreen()
        {
            if (Screen.fullScreen)
            {
                Screen.SetResolution(Mathf.Min(1280, Screen.currentResolution.width),
                    Mathf.Min(720, Screen.currentResolution.height), FullScreenMode.Windowed);
            }
            else
            {
                Screen.SetResolution(Screen.currentResolution.width, Screen.currentResolution.height, FullScreenMode.FullScreenWindow);
            }
        }

        private void SetPaused(bool pause)
        {
            if (pause == m_pause.activeSelf) return;
            if (pause)
            {
                if (m_hud.Editing || TopDim() != null) return;
                StopInput();
                transform.SetAsLastSibling();
                m_speed = Time.timeScale;
            }
            m_pause.SetActive(pause);
            Time.timeScale = pause ? 0f : m_speed;
        }

        private Button TopDim()
        {
            Button top = null;
            int index = -1;
            foreach (Button dim in m_dims)
            {
                if (!dim.gameObject.activeInHierarchy) continue;
                int order = dim.GetComponentInParent<UIView>().transform.GetSiblingIndex();
                if (order <= index) continue;
                index = order;
                top = dim;
            }
            return top;
        }

        private static bool Click(Button button)
        {
            if (!button.isActiveAndEnabled || !button.IsInteractable()) return false;
            button.onClick.Invoke();
            return true;
        }

        private void Back(Button dim)
        {
            if (m_pause.activeSelf) SetPaused(false);
            else if (dim != null)
            {
                if (dim.transform.IsChildOf(m_staff.transform)) m_staff.Back();
                else if (dim.transform.IsChildOf(m_bag.transform)) Click(m_bag.BackButton);
                else Click(dim);
            }
            else if (m_hud.Editing) m_edit.Back();
            else SetPaused(true);
        }

        private void Update()
        {
            if (m_hud == null) return;
            if (Screen.fullScreen != m_full) UpdateDisplay();
            Button dim = TopDim();
            bool playing = dim == null && !m_hud.Editing && !m_pause.activeSelf;
            if (m_hints.activeSelf != playing) m_hints.SetActive(playing);
            Keyboard keys = Keyboard.current;
            if (keys == null || m_unfocused)
            {
                StopInput();
                return;
            }
            if (keys.f11Key.wasPressedThisFrame) ToggleScreen();
            if (keys.escapeKey.wasPressedThisFrame)
            {
                StopInput();
                Back(dim);
                return;
            }
            if (!playing)
            {
                StopInput();
                return;
            }
            if ((keys.bKey.wasPressedThisFrame && Click(m_bag.MenuButton.GetComponent<Button>())) ||
                (keys.cKey.wasPressedThisFrame && Click(m_staff.MenuButton.GetComponent<Button>())) ||
                (keys.mKey.wasPressedThisFrame && Click(m_mail)) ||
                (keys.tabKey.wasPressedThisFrame && Click(m_edit.MenuButton.GetComponent<Button>())))
            {
                StopInput();
                return;
            }

            SetDirection(Joystick.Direction(keys));
            m_hud.ActionKey(keys.eKey.wasPressedThisFrame, keys.eKey.isPressed);
        }

        private void SetDirection(Vector2 direction)
        {
            if (m_direction == direction) return;
            m_direction = direction;
            if (direction != Vector2.zero) m_move.transform.parent.gameObject.SetActive(false);
            m_hud.Move(direction);
        }

        private void StopInput()
        {
            SetDirection(Vector2.zero);
            m_hud.CancelAction();
        }

        private void OnApplicationFocus(bool focused)
        {
            m_unfocused = !focused;
            if (!focused && m_hud != null) StopInput();
        }

        private void OnDisable()
        {
            if (m_hud == null) return;
            StopInput();
            if (m_pause.activeSelf) SetPaused(false);
        }
    }
}
