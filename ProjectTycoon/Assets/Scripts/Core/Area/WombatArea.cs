using System;
using System.Collections.Generic;
using System.Numerics;
using GameKit.Events;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    // 설계 13: 웜뱃이 걷는 곳 하나(빵집·광장 공통). 곳이 조립한 사물 중 range 안 가장 가까운 것을 대상으로 고르고,
    // range 안 사물의 auto 행동은 할 수 있으면 바로 하고, 버튼으로 대상의 manual 행동을, 시트 줄로 sheet 행동을 한다(설계 09 v0.4 11장).
    // v0.5: 행동은 ActionTable 행마다 행동 객체(ActionFactory). 굴은 모른다: 걷는 땅(WombatNav)과 들어오는 곳(Entrance)만 곳이 알려 준다
    public abstract partial class WombatArea
    {
        // 웜뱃이 끼인 자리(배치가 바뀜)에서 걷는 땅을 찾는 거리(맨해튼)
        private const float k_UnstuckDistance = 3f;

        private readonly Dictionary<string, InteractAction> m_actions = new Dictionary<string, InteractAction>();
        private readonly Dictionary<string, int> m_upgradeLevels = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<Interactable> m_inRange = new List<Interactable>();
        private Interactable m_target;
        private Interactable m_lastTarget;
        private ActionTable m_lastAction;

        public TableSet Tables { get; }
        // 곳의 난수(손님 · 똥 · 덤 등)
        internal IRandom Random { get; }
        // 설계 16: 곳의 사건 버스. 사물·손님이 이걸로 사건을 낸다
        public EventBus Bus { get; }
        public Wombat Wombat { get; }
        public bool WombatPresent { get; private set; }
        // range 안 사물 중 가장 가까운 것. 없으면 null
        public Interactable Target => m_target;
        // 곳이 조립한 사물. 순서 = 거리가 같을 때와 auto 행동의 우선순위
        public IReadOnlyList<Interactable> Things => Placed;

        // 대상의 actions를 순서대로 보고 지금 할 수 있는 첫 manual 행동(버튼). 없으면 null
        public ActionTable TargetAction
        {
            get
            {
                if (m_target == null)
                {
                    return null;
                }

                foreach (string id in m_target.Table.Actions)
                {
                    InteractAction action = m_actions[id];

                    if (action.Table.Mode == ActionMode.Manual && action.CanDo(Wombat.Worker, m_target))
                    {
                        return action.Table;
                    }
                }

                return null;
            }
        }

        // 설계 56: 대상에 드는 코인(받는 행동 중 값이 있는 첫 것, 모자라도. 굴 칸은 시트를 여는 open_dig 뒤의 dig). 없으면 0 — 행동 단추 아래 값 알약(2026-10-12 사용자 「흰 카드 대신 단추에 소모 재화」)
        public double TargetCost
        {
            get
            {
                if (m_target == null)
                {
                    return 0d;
                }

                foreach (string id in m_target.Table.Actions)
                {
                    InteractAction action = m_actions[id];
                    double cost = action.Accepts(m_target) ? action.CostOf(Wombat.Worker, m_target) : 0d;

                    if (cost > 0d)
                    {
                        return cost;
                    }
                }

                return 0d;
            }
        }

        protected List<Interactable> Placed { get; } = new List<Interactable>();

        // 설계 25: 곳 id(통로가 가는 곳 · BgmTable 행). 곳 클래스의 k_Id
        public abstract string Id { get; }
        // 이 굴에서 첫 수확 · 판매 · 서빙을 끝냈는지. 설치 · 개업 조건에는 쓰지 않는다.
        public bool Restored { get; internal set; }
        // 설계 44: 광장에서 이 곳으로 가는 문의 id(PlazaConfigTable doors). 농장 아래층은 맨 위층 문
        public virtual string PlazaGate => Id;

        protected abstract BurrowNav WombatNav { get; }
        protected abstract Vector2 Entrance { get; }

        // 설계 25: 편집 배치가 막으면 안 되는 문 아래 바닥들. 기본은 입구 하나(광장은 문이 둘)
        protected virtual IEnumerable<Vector2> Doors
        {
            get
            {
                yield return Entrance;
            }
        }

        // 손님·점원이 곳을 드나드는 바닥 점(구멍·문·계단 아래). 웜뱃이 여기 서 있어도 드나드는 길은 막지 않는다
        internal abstract bool IsPassage(Vector2 p);

        // 설계 44: 편집 모드가 할 일이 있나(놓는 사물이 있거나 파는 곳). 낚시터는 없다(편집 버튼을 숨긴다)
        public virtual bool Editable => ShopKinds.Count > 0;

        // 설계 40: 웜뱃 · 점원이 이 곳을 나갈 수 있나(빵집은 평가 중에 가게를 지킨다)
        public virtual bool CanLeave => true;

        // 설계 25: 온 곳(from)에서 들어설 때 서는 바닥. 기본은 입구(광장은 그 곳의 문 앞)
        protected virtual Vector2 EntranceFrom(WombatArea from)
        {
            return Entrance;
        }

        protected WombatArea(TableSet tables, IRandom random, Wombat wombat, EventBus bus)
        {
            Tables = tables;
            Random = random;
            Wombat = wombat;
            Bus = bus;
            PlaceCell = (float)tables.Get<ConfigTable>(ConfigTable.k_PlaceCell).Value;
            InitPoops(tables);
            InitClerks();

            foreach (ActionTable action in tables.GetAll<ActionTable>())
            {
                m_actions[action.Id] = ActionFactory.Create(action);
            }
        }

        // 매 프레임. 순서: 웜뱃(걷기 → 대상·auto 행동 → 똥) → 곳 고유(손님) → 점원 → 사물(계산대 타이머·오븐 · 밭)
        public void Tick(double dt)
        {
            TickWombat(dt);
            TickPoops();
            TickArea(dt);
            TickClerks(dt);

            foreach (Interactable thing in Placed)
            {
                thing.Tick(dt);
            }
        }

        // 웜뱃이 이 사물의 range 안에 있나(이번 프레임 기준)
        public bool IsInRange(Interactable thing)
        {
            return m_inRange.Contains(thing);
        }

        // 버튼: 대상의 manual 행동을 한다. 시트 열기는 화면 몫이라 false
        public bool TryInteract()
        {
            ActionTable table = TargetAction;

            if (table == null || m_actions[table.Id].OpensSheet)
            {
                return false;
            }

            m_actions[table.Id].Do(Wombat.Worker, m_target);
            return true;
        }

        // 사물의 시트 행동들(actions 순서 = 시트 줄 순서)
        public IEnumerable<SheetAction> SheetActions(Interactable target)
        {
            foreach (string id in target.Table.Actions)
            {
                if (m_actions[id] is SheetAction action)
                {
                    yield return action;
                }
            }
        }

        // 설계 21: 점원이 행동(꺼내기·채우기)을 자기 손으로 한다. 할 수 없으면 false
        internal bool TryDo(string actionId, Worker worker, Interactable target)
        {
            InteractAction action = m_actions[actionId];

            if (!action.CanDo(worker, target))
            {
                return false;
            }

            action.Do(worker, target);
            return true;
        }

        // 시트 줄 누르기
        public bool TryChoose(string actionId, Interactable target, string option)
        {
            return TryChoose(actionId, Wombat.Worker, target, option);
        }

        // 설계 38: 점원이 시트 줄을 자기 손으로 고른다(농장 점원의 심기)
        internal bool TryChoose(string actionId, Worker worker, Interactable target, string option)
        {
            return ((SheetAction)m_actions[actionId]).TryChoose(worker, target, option);
        }

        // v0.6: 업그레이드 단계는 사물 종류 공통이라 곳이 센다
        public int UpgradeLevel(string interactableId)
        {
            m_upgradeLevels.TryGetValue(interactableId, out int level);
            return level;
        }

        // 설계 43: 저장할 업그레이드 단계(사물 종류 id → 단계)
        internal IReadOnlyDictionary<string, int> UpgradeLevels => m_upgradeLevels;

        internal void RestoreUpgrades(IReadOnlyDictionary<string, int> levels)
        {
            foreach (KeyValuePair<string, int> pair in levels)
            {
                m_upgradeLevels[pair.Key] = pair.Value;
            }
        }

        internal void LevelUp(string interactableId)
        {
            m_upgradeLevels[interactableId] = UpgradeLevel(interactableId) + 1;
            Bus.Publish(new Events.Upgraded(this, interactableId));
        }

        // 설계 11: 다른 곳에서 들어온다. 입구 아래 바닥(통로 띠 바로 밑)에 서고, 누르고 있던 조이스틱을 놓을 때까지 걷지 않는다(굴을 등진 채. 놓기 전에 띠로 되돌아가지 않게).
        // 설계 25: 온 곳(from)의 문 앞에 선다(없으면 입구)
        public void Enter(WombatArea from = null)
        {
            EnterAt(from == null ? Entrance : EntranceFrom(from));
            Wombat.WaitRelease();
        }

        // 다른 곳으로 나갔다: 걷기·자동 행동이 멈추고 대상이 없다
        public void Leave()
        {
            WombatPresent = false;
            Wombat.Stop();
            OnWombatLeft();
            RefreshTarget();
        }

        // 웜뱃이 나간 뒤(낚시터는 들고 있던 대를 제자리에 둔다)
        protected virtual void OnWombatLeft()
        {
        }

        protected void EnterAt(Vector2 position)
        {
            Wombat.Mover.Place(position);
            Wombat.Mover.Facing = Facing.Down;
            WombatPresent = true;
            Wombat.Worker.Hands.SetKitchen(this is RestaurantArea);
            RefreshTarget();
        }

        protected virtual void TickArea(double dt)
        {
        }

        // 설계 54: 길잡이가 가리키는 사물. range 안이면 대상으로 붙잡는다(곁의 흙 칸이 오븐 · 밭을 가로채던 것, 2026-10-09 리뷰).
        // 길잡이가 데려가지는 않는다(2026-10-12 사용자 「자동 이동을 다 없애버리자」 — 걷기만, 계산대 · 도마 자리 붙기는 그대로)
        public Interactable Preferred { get; set; }

        // 새 사물이 웜뱃 발밑에 놓이면 가까운 걷는 땅으로 비켜 선다(배치를 다시 만든 뒤)
        protected void Unstick()
        {
            Vector2 wombat = Wombat.Mover.Position;

            if (WombatPresent && !WombatNav.IsWalkable(wombat) && WombatNav.TryNearestFree(wombat, _ => false, k_UnstuckDistance, out Vector2 free))
            {
                Wombat.Mover.Place(free);
            }
        }

        // 조이스틱으로 걸은 뒤 대상을 다시 고른다
        private void TickWombat(double dt)
        {
            if (!WombatPresent)
            {
                return;
            }

            Wombat.Walk(WombatNav, dt);
            RefreshTarget();
        }

        private void RefreshTarget()
        {
            m_target = WombatPresent ? GatherInRange() : null;
            ActionTable action = TargetAction;

            if (m_target != m_lastTarget || action != m_lastAction)
            {
                m_lastTarget = m_target;
                m_lastAction = action;
                Bus.Publish(new Events.TargetChanged(this));
            }
        }

        // range 안 사물을 모으고, 그 사물들의 auto 행동을 할 수 있으면 하고, 대상(TargetPriority가 작은 것 중 가장 가까운 것)을 돌려준다
        private Interactable GatherInRange()
        {
            Vector2 p = Wombat.Mover.Position;
            float best = float.MaxValue;
            int bestPriority = int.MaxValue;
            Interactable found = null;
            m_inRange.Clear();

            foreach (Interactable thing in Placed)
            {
                float distance = thing.DistanceTo(p);

                if (distance > (float)thing.Table.Range)
                {
                    continue;
                }

                m_inRange.Add(thing);

                if (thing.TargetPriority < bestPriority || thing.TargetPriority == bestPriority && distance < best)
                {
                    best = distance;
                    bestPriority = thing.TargetPriority;
                    found = thing;
                }
            }

            if (Preferred != null && m_inRange.Contains(Preferred))
            {
                found = Preferred;
            }

            foreach (Interactable thing in m_inRange)
            {
                // 점원 자리에서도 주인이 수조에서 먼저 꺼낸 물고기는 도마에 넘긴다.
                if (!(thing is CuttingBoardInteractable) && ClerkOf(thing) != null)
                {
                    continue;
                }

                foreach (string id in thing.Table.Actions)
                {
                    InteractAction action = m_actions[id];

                    if (action.Table.IsAuto && action.CanDo(Wombat.Worker, thing))
                    {
                        action.Do(Wombat.Worker, thing);
                    }
                }
            }

            return found;
        }
    }
}
