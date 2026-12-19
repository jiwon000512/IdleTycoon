using System;
using System.Collections.Generic;
using UnityEngine;
using GameKit.Events;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    // 설계 11: PlazaArea 손님 사건 → 손님 개체 생성·삭제. 그림은 빵집 손님과 같은 VisitorView 프리팹이고, 걷기·판단은 Core가 한다.
    // 설계 22: 외출한 점원의 광장 그림도 같은 개체. 그 점원의 대화 줄은 광장 그림 위에, 웜뱃 줄은 광장 웜뱃 위에
    public sealed class PlazaVisitorSpawner : MonoBehaviour
    {
        [SerializeField] private VisitorView m_prefab;

        private readonly Dictionary<PlazaVisitor, VisitorView> m_units = new Dictionary<PlazaVisitor, VisitorView>();
        private PlazaArea m_plaza;
        private PlazaView m_view;
        private TableSet m_tables;
        private FrameCache m_frames;
        private IDisposable[] m_subscriptions;

        public void Initialize(PlazaArea plaza, PlazaView view, EventBus bus, TableSet tables, FrameCache frames)
        {
            m_plaza = plaza;
            m_view = view;
            m_tables = tables;
            m_frames = frames;
            m_subscriptions = new[]
            {
                bus.Subscribe<Events.PlazaVisitorArrived>(Bus_VisitorArrived),
                bus.Subscribe<Events.PlazaVisitorLeft>(Bus_VisitorLeft),
                bus.Subscribe<Events.DialogueLine>(Bus_DialogueLine),
                bus.Subscribe<Events.MerchantTalked>(Bus_MerchantTalked),
            };
        }

        // 설계 34: 말을 건 행상이 인사 한 줄
        private void Bus_MerchantTalked(Events.MerchantTalked e)
        {
            if (m_units.TryGetValue(e.Thing.Merchant.Figure, out VisitorView unit))
            {
                unit.Say(m_tables.Text(e.TextId), (float)e.Seconds);
            }
        }

        private void Bus_DialogueLine(Events.DialogueLine e)
        {
            string text = m_tables.Text(e.TextId);

            // 설계 59: 손님 소문(말하는 이가 광장 손님)
            if (e.SpeakerObject is PlazaVisitor speaker && m_units.TryGetValue(speaker, out VisitorView who))
            {
                who.Say(text, (float)e.Seconds);
                return;
            }

            if (e.SpeakerObject is Clerk clerk && clerk.Away)
            {
                foreach (KeyValuePair<PlazaVisitor, VisitorView> pair in m_units)
                {
                    if (pair.Key.Clerk == clerk)
                    {
                        pair.Value.Say(text, (float)e.Seconds);
                    }
                }
            }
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

        private void Bus_VisitorArrived(Events.PlazaVisitorArrived e)
        {
            if (e.Visitor.Plaza != m_plaza)
            {
                return;
            }

            VisitorView unit = Instantiate(m_prefab, transform);
            unit.Initialize(e.Visitor, m_frames, transform);
            if (e.Visitor.ArrivesByBoat)
            {
                m_view.Board(unit, e.Visitor);
            }

            m_units[e.Visitor] = unit;
        }

        private void Bus_VisitorLeft(Events.PlazaVisitorLeft e)
        {
            if (e.Visitor.Plaza == m_plaza)
            {
                Destroy(m_units[e.Visitor].gameObject);
                m_units.Remove(e.Visitor);
            }
        }
    }
}
