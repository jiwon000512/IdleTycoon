using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GameKit.Audio;
using GameKit.Events;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    // 설계 10·23·25: 월드 사건 → 효과음 이름(SoundTable). 소리의 음량·간격·연속 피치는 표가, 재생은 GameKit SoundManager가 맡는다.
    // 2026-09-30 사용자: 곳에 매인 소리(사물 · 파기 · 밭 · 똥 · 점원 수다)는 웜뱃이 있는 곳의 것만 낸다. 곳과 무관한 소리(고용 · 해고 · 월급날 · 이동)는 늘.
    // WorldManager가 붙인다
    public sealed class WorldSound : MonoBehaviour
    {
        private readonly Dictionary<OvenInteractable, (bool Baking, int Ready)> m_ovens = new Dictionary<OvenInteractable, (bool, int)>();
        private readonly Dictionary<ShelfInteractable, int> m_shelves = new Dictionary<ShelfInteractable, int>();
        // 설계 25: 밭이 빈 밭이었나(심을 때만 소리)
        private readonly Dictionary<PlotInteractable, bool> m_plots = new Dictionary<PlotInteractable, bool>();
        private Mall m_mall;
        private IDisposable[] m_subscriptions;
        private int m_dugFrame = -1;

        public void Initialize(Mall mall, EventBus bus)
        {
            m_mall = mall;
            m_subscriptions = new[]
            {
                bus.Subscribe<Events.BakeryVisitorPaid>(_ => PlayIn(m_mall.Bakery, SoundTable.k_Pay)),
                bus.Subscribe<Events.BakeryVisitorPicked>(_ => PlayIn(m_mall.Bakery, SoundTable.k_Pick)),
                bus.Subscribe<Events.ThingChanged>(Bus_ThingChanged),
                // 설계 62: 편지가 우체통에 꽂히는 소리(빌림)
                bus.Subscribe<Events.LetterArrived>(_ => PlayIn(m_mall.Plaza, SoundTable.k_Put)),
                // 설계 47: 횟집(칼질 cut은 RestaurantView, 다 떠서 손에 dish, 문 열기 shop_open — 아트방. 담기 · 놓기 put, 꺼내기 pick, 값 pay는 빵집 소리)
                // 설계 52 우물 낚시(소리는 그림이 올 때까지 빌린다, 털썩은 WombatView): 던지기 put · 가짜 입질 draw_tap_0 · 물었다 rod_star · 달리기 whirl · 낚음 fish_catch · 끊김 · 놓침 fish_escape
                bus.Subscribe<Events.CastThrown>(e => PlayIn(e.Fishing, SoundTable.k_Put)),
                bus.Subscribe<Events.Nibbled>(e => PlayIn(e.Fishing, SoundTable.k_DrawTap0)),
                bus.Subscribe<Events.Bitten>(e => PlayIn(e.Fishing, SoundTable.k_RodStar)),
                bus.Subscribe<Events.RunChanged>(e => { if (e.Running) { PlayIn(e.Fishing, SoundTable.k_Whirl); } }),
                bus.Subscribe<Events.FishLanded>(e => PlayIn(e.Fishing, SoundTable.k_FishCatch)),
                bus.Subscribe<Events.FishingEnded>(e => { if (e.Reason != FishingEnd.Retrieved) { PlayIn(e.Fishing, SoundTable.k_FishEscape); } }),
                bus.Subscribe<Events.IslandReached>(e => PlayIn(e.Fishing, SoundTable.k_Dig)),
                bus.Subscribe<Events.CratePulled>(e => PlayIn(e.Fishing, SoundTable.k_Put)),
                bus.Subscribe<Events.ShadowShown>(e => PlayIn(e.Fishing, SoundTable.k_BossAppear)),
                bus.Subscribe<Events.SeatPlaced>(e => PlayIn(e.Fishing, SoundTable.k_Place)),
                bus.Subscribe<Events.FishingVisitorCaught>(e => PlayIn(e.Visitor.Fishing, SoundTable.k_Pay)),
                bus.Subscribe<Events.TankFilled>(e => PlayIn(e.Tank.Area, SoundTable.k_Put)),
                bus.Subscribe<Events.FishTaken>(e => PlayIn(e.Tank.Area, SoundTable.k_Pick)),
                bus.Subscribe<Events.FishPlaced>(e => PlayIn(e.Board.Area, SoundTable.k_Put)),
                bus.Subscribe<Events.DishCut>(e => PlayIn(e.Board.Area, SoundTable.k_Dish)),
                bus.Subscribe<Events.DishServed>(e => PlayIn(e.Table.Area, SoundTable.k_Put)),
                bus.Subscribe<Events.RestaurantVisitorPaid>(e => PlayIn(e.Visitor.Restaurant, SoundTable.k_Pay)),
                bus.Subscribe<Events.ShopOpened>(_ => Play(SoundTable.k_ShopOpen)),
                bus.Subscribe<Events.Dug>(Bus_Dug),
                bus.Subscribe<Events.DamStruck>(Bus_DamStruck),
                bus.Subscribe<Events.LayoutChanged>(Bus_LayoutChanged),
                bus.Subscribe<Events.Upgraded>(e => PlayIn(e.Area, SoundTable.k_Upgrade)),
                bus.Subscribe<Events.ClerkHired>(_ => Play(SoundTable.k_ClerkHired)),
                bus.Subscribe<Events.ClerkFired>(_ => Play(SoundTable.k_ClerkFired)),
                bus.Subscribe<Events.ClerkWoke>(e => PlayIn(e.Clerk.Home, SoundTable.k_Wake)),
                bus.Subscribe<Events.Payday>(_ => Play(SoundTable.k_Payday)),
                bus.Subscribe<Events.AreaChanged>(_ => Play(SoundTable.k_Passage)),
                bus.Subscribe<Events.DialogueLine>(e => PlayIn((e.SpeakerObject as Clerk)?.Home, SoundTable.k_Say)),
                bus.Subscribe<Events.PoopDropped>(e => PlayIn(e.Poop.Area, SoundTable.k_Poop)),
                bus.Subscribe<Events.PoopCleaned>(e => PlayIn(e.Poop.Area, SoundTable.k_Clean)),
                // 설계 37: 거름이 창고로(거두기와 같은 소리)
                bus.Subscribe<Events.PoopsCleaned>(e => PlayIn(e.Area, SoundTable.k_Harvest)),
                bus.Subscribe<Events.Harvested>(e => PlayIn(e.Plot.Area, SoundTable.k_Harvest)),
                bus.Subscribe<Events.BonusFound>(e => StartCoroutine(PlayLater(FarmView.k_BonusDelay, e.Plot.Area, SoundTable.k_Bonus))),
                // 설계 27: 갈기는 파기 소리(더미)
                bus.Subscribe<Events.Tilled>(e => PlayIn(e.Plot.Area, SoundTable.k_Dig)),
                bus.Subscribe<Events.FloorOpened>(Bus_FloorOpened),
                // 설계 40: 평가 시작(종) · 팁. 통과 · 실패 소리는 소식지가 낸다
                bus.Subscribe<Events.EvaluationStarted>(_ => PlayIn(m_mall.Bakery, SoundTable.k_EvalStart)),
                bus.Subscribe<Events.Tipped>(e => PlayIn(e.Visitor.Bakery, SoundTable.k_Tip)),
            };
        }

        private void OnDestroy()
        {
            if (m_subscriptions != null)
            {
                foreach (IDisposable subscription in m_subscriptions)
                {
                    subscription.Dispose();
                }
            }
        }

        private static void Play(string id)
        {
            SoundManager.Instance.Play(id);
        }

        // 그 곳에 웜뱃이 있을 때만. area가 null이면 곳과 무관한 소리
        private void PlayIn(WombatArea area, string id)
        {
            if (id != null && (area == null || area == m_mall.Active))
            {
                Play(id);
            }
        }

        // 덤 소리는 덤 팝업이 뜨는 때에(FarmView)
        private IEnumerator PlayLater(float seconds, WombatArea area, string id)
        {
            yield return new WaitForSeconds(seconds);
            PlayIn(area, id);
        }

        // 오븐: 굽기 시작 · 다 구운 빵이 없다가 생김 · 꺼냄. 진열대: 빵이 늘어남. 상태는 곳 밖에서도 따라간다(돌아왔을 때 헛소리가 안 나게)
        private void Bus_ThingChanged(Events.ThingChanged e)
        {
            if (e.Thing is OvenInteractable oven)
            {
                m_ovens.TryGetValue(oven, out (bool Baking, int Ready) was);
                bool baking = !oven.IsEmpty;

                if (oven.Ready > 0 && was.Ready == 0)
                {
                    PlayIn(oven.Area, SoundTable.k_OvenDone);
                }
                else if (oven.Ready < was.Ready)
                {
                    PlayIn(oven.Area, SoundTable.k_TakeOut);
                }
                else if (baking && !was.Baking)
                {
                    PlayIn(oven.Area, SoundTable.k_BakeStart);
                }

                m_ovens[oven] = (baking, oven.Ready);
            }
            else if (e.Thing is PlotInteractable plot)
            {
                // 처음 보는 밭은 빈 밭(밭의 첫 사건은 심기다)
                bool wasEmpty = !m_plots.TryGetValue(plot, out bool empty) || empty;

                if (wasEmpty && !plot.IsEmpty)
                {
                    PlayIn(plot.Area, SoundTable.k_Plant);
                }

                m_plots[plot] = plot.IsEmpty;
            }
            else if (e.Thing is ShelfInteractable shelf)
            {
                m_shelves.TryGetValue(shelf, out int was);

                if (shelf.Stock > was)
                {
                    PlayIn(shelf.Area, SoundTable.k_Put);
                }

                m_shelves[shelf] = shelf.Stock;
            }
        }

        private void Bus_Dug(Events.Dug e)
        {
            m_dugFrame = Time.frameCount;
            if (e.Grid == m_mall.Plaza.Grid && m_mall.Plaza.InShaft(e.Cell))
            {
                return;
            }

            // 설계 64 · 65: 광장 칸도 판다(전엔 빵집 소리로 들어가 광장에서는 안 났다)
            PlayIn((WombatArea)m_mall.Farms.FirstOrDefault(farm => farm.Grid == e.Grid) ?? (m_mall.Plaza.Grid == e.Grid ? m_mall.Plaza : (WombatArea)m_mall.Bakery), SoundTable.k_Dig);
        }

        // 첫 칸의 LayoutChanged가 여기의 Dug보다 먼저 온다. 둑 소리는 PlazaView가 타격에 맞춰 한 번 낸다.
        private void Bus_DamStruck(Events.DamStruck e)
        {
            if (e.Dam.Left == 0)
            {
                m_dugFrame = Time.frameCount;
            }
        }

        // 설계 39: 계단 파기도 파기 소리(배치가 바뀐 소리는 빼고)
        private void Bus_FloorOpened(Events.FloorOpened e)
        {
            m_dugFrame = Time.frameCount;
            PlayIn(e.Floor.Upper, SoundTable.k_Dig);
        }

        // 놓기·옮기기·치우기. 파기도 배치를 바꾸므로 같은 프레임의 파기는 뺀다
        private void Bus_LayoutChanged(Events.LayoutChanged e)
        {
            if (Time.frameCount != m_dugFrame)
            {
                PlayIn(e.Area, SoundTable.k_Place);
            }
        }
    }
}
