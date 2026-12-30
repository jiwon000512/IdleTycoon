using System;
using System.Numerics;
using GameKit.Events;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    // 설계 09: 조이스틱 → 웜뱃 걷기, 상호작용 버튼 → 대상의 manual 행동, 시트가 필요하면 SheetRequested.
    // v0.4: 버튼 아이콘은 행동 표(ActionTable)의 icon. 대상이나 그 행동이 바뀔 때(TargetChanged)만 갱신한다.
    // 설계 11: 웜뱃이 있는 곳(Mall.Active, 빵집·광장)의 대상을 보고, 곳을 옮기면 검은 화면에서 페이드 인
    public sealed class ControlHudPresenter : IDisposable
    {
        private readonly ControlHudView m_view;
        private readonly Mall m_mall;
        private readonly IDisposable m_target;
        private readonly IDisposable m_area;
        private readonly IDisposable m_guide;
        private readonly IDisposable m_coins;
        private readonly IDisposable m_run;

        public event Action<Interactable> SheetRequested;

        public ControlHudPresenter(ControlHudView view, Mall mall, EventBus bus)
        {
            m_view = view;
            m_mall = mall;
            m_view.JoystickMoved += View_JoystickMoved;
            m_view.InteractClicked += View_InteractClicked;
            m_view.InteractPressed += View_InteractPressed;
            m_view.InteractReleased += View_InteractReleased;
            m_target = bus.Subscribe<Events.TargetChanged>(Bus_TargetChanged);
            m_area = bus.Subscribe<Events.AreaChanged>(Bus_AreaChanged);
            m_guide = bus.Subscribe<Events.GuideChanged>(Bus_GuideChanged);
            m_coins = bus.Subscribe<Events.CoinsChanged>(_ => Refresh());
            m_run = bus.Subscribe<Events.RunChanged>(e =>
            {
                if (m_mall.Active == e.Fishing)
                {
                    Refresh();
                }
            });
            Refresh();
        }

        public void Dispose()
        {
            m_view.JoystickMoved -= View_JoystickMoved;
            m_view.InteractClicked -= View_InteractClicked;
            m_view.InteractPressed -= View_InteractPressed;
            m_view.InteractReleased -= View_InteractReleased;
            m_target.Dispose();
            m_area.Dispose();
            m_guide.Dispose();
            m_coins.Dispose();
            m_run.Dispose();
        }

        // 할 수 있는 행동이 없으면 마지막 아이콘을 흐리게 둔다. 설계 56: 값이 드는 대상이면 단추 아래 값 알약(모자라면 빨강)
        private StoryAction m_action;
        private BakeryTask m_errand;
        private string m_workIcon;
        private bool m_push;
        private StoryBeat m_beat;
        private bool m_right;

        public void Tick()
        {
            StoryScene scene = m_mall.Scene;
            if (m_push != m_mall.Chapter.PushCart || m_workIcon != m_mall.Chapter.WorkIcon || m_action != scene.Action || m_errand != m_mall.Chapter.Task || m_beat != scene.Beat || m_action == StoryAction.Stamp && m_right != scene.RightStamp)
                Refresh();
        }

        private void Refresh()
        {
            StoryScene scene = m_mall.Scene;
            m_action = scene.Action;
            m_errand = m_mall.Chapter.Task;
            m_push = m_mall.Chapter.PushCart;
            m_workIcon = m_mall.Chapter.WorkIcon;
            m_beat = scene.Beat;
            m_right = m_action == StoryAction.Stamp && scene.RightStamp;
            if (m_action != StoryAction.None || scene.AtStand || scene.Sharing || scene.BlockingCafeAction || scene.Dining || scene.AtSupper || scene.Helping || scene.Outside && m_beat != StoryBeat.Waiting)
            {
                string icon = m_action switch
                {
                    StoryAction.Errand when m_errand == BakeryTask.Cart && !m_push => m_mall.Chapter.Look(3).Sprite,
                    StoryAction.Errand => m_workIcon ?? StoryPresenter.ErrandIcon(m_errand),
                    StoryAction.Unfold => "Sprites/Stories/bread_bag",
                    StoryAction.Stamp => m_right ? "Sprites/Shop/Breads/b02" : "Sprites/Shop/Breads/b01",
                    StoryAction.Wave => "Sprites/Actions/talk",
                    StoryAction.Flip => "Sprites/Waymarks/restaurant",
                    StoryAction.Sit => "Sprites/Stories/stool",
                    StoryAction.Knock => "Sprites/Stories/bowl",
                    StoryAction.Help => scene.Neighbor.Resident.Id switch
                    {
                        NeighborStories.k_Moss => scene.RequestStage == StoryStage.First ? "Sprites/Interiors/watering_can" : "Sprites/Decor/plant_pot",
                        NeighborStories.k_Pebble => "Sprites/Stories/plank",
                        NeighborStories.k_Dew => "Sprites/Stories/bowl",
                        NeighborStories.k_Acorn => "Sprites/Items/wheat",
                        _ => "Sprites/Decor/lamp_globe"
                    },
                    StoryAction.BrookKnot => "Sprites/Stories/orchard_knot_creek",
                    StoryAction.PineKnot => "Sprites/Stories/orchard_knot_hill",
                    StoryAction.OpenRoof => "Sprites/Stories/orchard_glass",
                    StoryAction.TakeBranch => "Sprites/Stories/orchard_fruit_scion",
                    StoryAction.GraftBrook => "Sprites/Stories/orchard_knot_creek",
                    StoryAction.GraftPine => "Sprites/Stories/orchard_knot_hill",
                    StoryAction.PlaceChair => "Sprites/Stories/cafe_chair",
                    StoryAction.CarryChair => "Sprites/Stories/cafe_chair",
                    StoryAction.KeepSeat => "Sprites/Stories/cafe_badge",
                    StoryAction.GiveSapling => "Sprites/Stories/orchard_gift",
                    StoryAction.AddApple => "Sprites/Stories/orchard_fruit",
                    StoryAction.AddBerry => "Sprites/Stories/orchard_strawberry",
                    StoryAction.Taste => "Sprites/Stories/orchard_juice",
                    StoryAction.GiveFruit => scene.Mixing ? "Sprites/Stories/orchard_juice" : "Sprites/Stories/orchard_basket",
                    StoryAction.Gather => "Sprites/Interiors/dining_table",
                    StoryAction.SitTogether => "Sprites/Stories/stool",
                    StoryAction.Unwrap => "Sprites/Stories/bread_bag",
                    StoryAction.Eat => "Sprites/Shop/Breads/" + m_mall.Stories.Bread,
                    _ => null
                };
                bool prop = m_action == StoryAction.Sit || m_action == StoryAction.Knock || m_action == StoryAction.Flip
                    || scene.Helping || scene.AtSupper || scene.InOrchard || scene.AtCafe || m_action == StoryAction.Gather;
                UnityEngine.Color? tint = null;
                if (m_action == StoryAction.AddApple)
                    tint = scene.Mixing ? new UnityEngine.Color(0.56f, 0.94f, 0.58f) : new UnityEngine.Color(0.97f, 0.4f, 0.47f);
                m_view.SetInteract(icon, icon != null, null, false, prop, tint);
                return;
            }

            WombatArea area = m_mall.Active;
            ActionTable action = area.TargetAction;
            double cost = area.TargetCost;
            bool release = area is FishingArea fishing && fishing.Phase == FishingPhase.Tug && fishing.Running;
            m_view.SetInteract(release ? "Sprites/Actions/release" : action?.Icon, action != null,
                cost > 0d ? BigNumberFormatter.Format(cost) : null, cost > m_mall.Wombat.Worker.Wallet.Coins);
        }

        private void View_JoystickMoved(Vector2 value)
        {
            m_mall.Wombat.SetInput(value);
        }

        private void View_InteractClicked()
        {
            StoryScene scene = m_mall.Scene;
            if (m_action != StoryAction.None || scene.AtStand || scene.Sharing || scene.BlockingCafeAction || scene.Dining || scene.Helping || scene.AtSupper || scene.Action != StoryAction.None
                || scene.Outside && scene.Beat != StoryBeat.Waiting)
            {
                scene.TryAction(m_action);
                Refresh();
                return;
            }
            WombatArea area = m_mall.Active;

            if (!area.TryInteract() && area.TargetAction != null)
            {
                OnSheetRequested(area.Target);
            }
        }

        private bool View_InteractPressed()
        {
            return !m_mall.Scene.Helping && m_mall.Active is FishingArea fishing && fishing.TryPressLine();
        }

        private void View_InteractReleased()
        {
            m_mall.Wombat.SetHolding(false);
        }

        private void Bus_TargetChanged(Events.TargetChanged e)
        {
            if (e.Area == m_mall.Active)
            {
                Refresh();
            }
        }

        // 설계 54: 길잡이가 사물 곁에 닿으면 눌러야 할 행동 단추를 톡톡 가리킨다(2026-10-12 사용자). 할 수 있는 행동이 없으면(점원이 하는 중) 가리키지 않는다
        private void Bus_GuideChanged(Events.GuideChanged e)
        {
            if (e.Guide.PointButton)
            {
                m_view.PointInteract();
            }
        }

        private void Bus_AreaChanged(Events.AreaChanged e)
        {
            m_mall.Wombat.SetHolding(false);
            Refresh();
            m_view.FadeIn();
        }

        private void OnSheetRequested(Interactable target)
        {
            SheetRequested?.Invoke(target);
        }
    }
}
