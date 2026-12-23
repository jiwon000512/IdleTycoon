using System;
using System.Collections.Generic;
using System.Numerics;
using GameKit.Events;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    // 설계 18: 편집 모드. 들어가면 웜뱃은 서고 조이스틱이 숨는다(EditingChanged로 HUD·월드가 따라온다).
    // 카드를 탭하면 화면 가운데 근처 빈 자리에 사기(보관함에 있으면 꺼내기, 설계 20), 놓인 사물을 끌면 옮기기, 패널 위에 놓으면 보관, 빈 곳을 끌면 카메라 팬, 팔 수 있는 흙을 누르면 파기 시트.
    // 규칙(놓을 수 있나·값)은 전부 곳(WombatArea.Placement)이 정하고 여기는 손가락을 그 호출로 바꾼다
    public sealed class EditModePresenter : IDisposable
    {
        // 누른 자리에서 이만큼(유닛) 안 벗어났으면 손가락이 밀린 누르기로 본다
        private const float k_TapSlack = 0.5f;

        private readonly EditModeView m_view;
        private readonly Mall m_mall;
        private readonly TableSet m_tables;
        private readonly Func<WombatArea, Vector2> m_originOf;
        private readonly IDisposable[] m_subscriptions;
        private readonly List<EditModeView.CardData> m_cards = new List<EditModeView.CardData>();

        private bool m_editing;
        // 끌고 있는 사물
        private IPlaced m_dragThing;
        private IPlaced m_pending;
        private StoreCheck m_warning;
        private string m_hint;
        // 빈 곳을 누른 뒤 팬 기준점(월드). 누른 채 움직이지 않고 떼면 파기 시트
        private bool m_panning;
        private bool m_moved;
        private Vector2 m_panFrom;
        private DigInteractable m_pressedDig;

        public bool Editing => m_editing;

        public event Action<bool> EditingChanged;
        public event Action<IPlacedKind, Vector2, bool> GhostChanged;
        public event Action GhostHidden;
        public event Action<Vector2> Panned;
        public event Action<Interactable> SheetRequested;
        // 잡은 사물(null = 놓음)
        public event Action<IPlaced> HeldChanged;

        public EditModePresenter(EditModeView view, Mall mall, EventBus bus, TableSet tables, Func<WombatArea, Vector2> originOf)
        {
            m_view = view;
            m_mall = mall;
            m_tables = tables;
            m_originOf = originOf;
            m_view.DragCancelled += EndDrag;
            m_view.StoreAnswered += View_StoreAnswered;
            m_view.EditClicked += View_EditClicked;
            m_view.DoneClicked += View_DoneClicked;
            m_view.CardClicked += View_CardClicked;
            m_view.WorldPointerDown += View_WorldPointerDown;
            m_view.WorldPointerMoved += View_WorldPointerMoved;
            m_view.WorldPointerUp += View_WorldPointerUp;
            m_view.SetTexts(tables.Text("edit_store_hint"), tables.Text("edit_done"));
            m_subscriptions = new[]
            {
                bus.Subscribe<Events.CoinsChanged>(_ => RefreshCards()),
                bus.Subscribe<Events.LayoutChanged>(_ =>
                {
                    RefreshCards();
                    m_view.SetEditable(Area.Editable);
                }),
                bus.Subscribe<Events.StarsChanged>(_ => RefreshCards()),
                bus.Subscribe<Events.AreaChanged>(_ =>
                {
                    if (m_editing) SetEditing(false);
                    RefreshCards();
                    m_view.SetEditable(Area.Editable);
                }),
            };
        }

        public void Dispose()
        {
            m_view.DragCancelled -= EndDrag;
            m_view.StoreAnswered -= View_StoreAnswered;
            m_view.EditClicked -= View_EditClicked;
            m_view.DoneClicked -= View_DoneClicked;
            m_view.CardClicked -= View_CardClicked;
            m_view.WorldPointerDown -= View_WorldPointerDown;
            m_view.WorldPointerMoved -= View_WorldPointerMoved;
            m_view.WorldPointerUp -= View_WorldPointerUp;

            foreach (IDisposable subscription in m_subscriptions)
            {
                subscription.Dispose();
            }
        }

        private WombatArea Area => m_mall.Active;

        private void SetEditing(bool editing)
        {
            m_editing = editing;
            m_pending = null;
            m_hint = null;
            m_view.HideWarning();
            m_mall.Wombat.SetInput(Vector2.Zero);
            m_view.SetEditing(editing);
            EndDrag();

            if (editing)
            {
                // 설계 54: 「가기」로 걷던 웜뱃이 편집 중에 문을 지나 곳이 바뀌지 않게(2026-10-09 리뷰)
                m_mall.Guide.Stop();
                RefreshCards();
            }

            EditingChanged?.Invoke(editing);
        }

        // 카드: 종류마다 하나. 보관함에 있으면 「보관 n」(무료), 아니면 값. 최대면 MAX, 코인이 모자라면 흐리게
        private void RefreshCards()
        {
            if (!m_editing)
            {
                return;
            }

            if (Area is BakeryArea || Area is RestaurantArea)
            {
                StarConfigTable config = m_mall.Wombat.Worker.Wallet.Stars.Config(Area.Id);
                m_view.ShowScore(m_tables.Format("layout_total", Area.LayoutPoints), m_tables.Format("layout_decor", Area.DecorPoints),
                    m_tables.Format("layout_route", Area.RoutePoints), Area.TipChance > 0d
                        ? m_tables.Format("layout_tip", Math.Round(Area.LayoutTip * 100d))
                        : m_tables.Format("layout_locked", config.TipFrom));
            }
            else
            {
                m_view.HideScore();
            }

            m_cards.Clear();
            double coins = m_mall.Wombat.Worker.Wallet.Coins;

            foreach (IPlacedKind kind in Area.ShopKinds)
            {
                int stored = Area.StoredCount(kind.Id);
                bool maxed = Area.IsMaxed(kind.Id);
                int star = Area.StarNeeded(kind.Id);
                double price = Area.PriceOf(kind.Id);
                string sub = stored > 0 ? m_tables.Format("edit_stored", stored) : maxed ? m_tables.Text("row_max")
                    : star >= 0 ? m_tables.Format("row_star_needed", star) : BigNumberFormatter.Format(price);
                m_cards.Add(new EditModeView.CardData
                {
                    KindId = kind.Id,
                    IconPath = kind.Icon,
                    Label = m_tables.Text("kind_" + kind.Id),
                    Sub = sub,
                    Coin = stored == 0 && !maxed && star < 0,
                    Locked = stored == 0 && !maxed && star >= 0,
                    Enabled = stored > 0 || !maxed && star < 0 && coins >= price,
                });
            }

            m_view.SetCards(m_cards);
            // 설계 27: 놓을 것이 없는 곳(농장)에서는 보관 안내 대신 파기 안내
            SetHint(m_hint);
        }

        private void SetHint(string key)
        {
            m_hint = key;
            m_view.SetStoreHint(m_tables.Text(key ?? (m_cards.Count == 0 ? "edit_dig_hint" : "edit_store_hint")));
        }

        private void Store(IPlaced thing, StoreCheck? approved = null)
        {
            StoreCheck check = Area.CheckStore(thing);
            if (check.Blocked())
            {
                SetHint(check == StoreCheck.LastCounter ? "edit_counter" : check == StoreCheck.LastTank ? "edit_tank"
                    : check == StoreCheck.LastBoard ? "edit_board" : "edit_busy");
                return;
            }

            // 확인 중 빵이 새로 들어오거나 점원이 바뀐 경우에도 손실 종류를 다시 살핀다.
            if (check != StoreCheck.Ok && check != approved)
            {
                m_pending = thing;
                m_warning = check;
                string key = check == StoreCheck.Bread ? "edit_bread" : check == StoreCheck.Clerk ? "edit_clerk" : "edit_both";
                m_view.ShowWarning(m_tables.Text(key), m_tables.Text("edit_keep"), m_tables.Text("edit_store"));
                return;
            }

            if (!Area.TryStore(thing)) SetHint("edit_busy");
        }

        private void View_StoreAnswered(bool store)
        {
            IPlaced thing = m_pending;
            m_pending = null;
            m_view.HideWarning();
            if (store && thing != null)
            {
                Store(thing, m_warning);
            }
        }

        private Vector2 ToArea(Vector2 world)
        {
            return world - m_originOf(Area);
        }

        private void View_EditClicked()
        {
            SetEditing(true);
        }

        private void View_DoneClicked()
        {
            SetEditing(false);
        }

        // 카드 탭: 화면 가운데에서 가장 가까운 빈 자리에 놓는다.
        private void View_CardClicked(string kindId, Vector2 world)
        {
            if (!m_editing || m_pending != null || m_dragThing != null || m_panning) return;
            if (!Area.TryFindSpot(kindId, ToArea(world), out Vector2 at))
            {
                SetHint("edit_space");
                return;
            }

            bool placed = Area.StoredCount(kindId) > 0 ? Area.TryPlaceStored(kindId, at) : Area.TryBuy(kindId, at);
            SetHint(placed ? null : "edit_failed");
        }

        private void ShowGhost(Vector2 world)
        {
            Vector2 at = Area.Snap(ToArea(world));
            GhostChanged?.Invoke(m_dragThing.Kind, at, Area.CanMove(m_dragThing, at) == PlacementCheck.Ok);
        }

        private void View_WorldPointerDown(Vector2 world)
        {
            if (!m_editing || m_pending != null) return;
            SetHint(null);
            Vector2 at = ToArea(world);
            m_moved = false;

            m_dragThing = Area.ThingAt(at);
            m_pressedDig = null;
            m_panning = false;

            if (m_dragThing != null)
            {
                HeldChanged?.Invoke(m_dragThing);
                return;
            }

            m_pressedDig = Area.DigAt(at);
            m_panning = true;
            m_panFrom = world;
        }

        private void View_WorldPointerMoved(Vector2 world)
        {
            m_moved = true;

            if (m_dragThing != null)
            {
                ShowGhost(world);
                return;
            }

            if (m_panning)
            {
                // 카메라가 delta만큼 가면 손가락 밑 월드 점은 다시 m_panFrom이 된다
                Panned?.Invoke(m_panFrom - world);
            }
        }

        private void View_WorldPointerUp(Vector2 world, bool overPanel)
        {
            if (m_dragThing != null)
            {
                if (overPanel)
                {
                    Store(m_dragThing);
                }
                else if (m_moved)
                {
                    Vector2 at = Area.Snap(ToArea(world));
                    if (!Area.TryMove(m_dragThing, at))
                    {
                        PlacementCheck reason = Area.CanMove(m_dragThing, at);
                        SetHint(reason == PlacementCheck.OutsideFloor ? "edit_floor" : reason == PlacementCheck.Overlaps
                            ? "edit_overlap" : "edit_path");
                    }
                }
            }
            else if (!m_moved && m_pressedDig != null)
            {
                SheetRequested?.Invoke(m_pressedDig);
            }

            EndDrag();
        }

        private void EndDrag()
        {
            bool wasHolding = m_dragThing != null;
            m_dragThing = null;
            m_panning = false;
            m_pressedDig = null;
            GhostHidden?.Invoke();

            if (wasHolding)
            {
                HeldChanged?.Invoke(null);
            }
        }
    }
}
