using System;
using System.Collections.Generic;
using System.Linq;
using GameKit.Events;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    // 설계 59: 편지 카드. 편지가 오면 소식지 틀(FishingNewsView)에 보낸 이 · 글 · 동봉을 띄우고, 확인하면 읽은 편지가 된다(동봉은 Core가 준다).
    // 우편함 타일(소식 줄)은 안 읽은 수를 레드닷으로, 톡하면 안 읽은 첫 편지 또는 마지막 편지를 다시 보여 준다.
    // 설계 62 · 63: 편지가 오면 봉투가 오른쪽 메뉴 줄 편지 단추로 날아오고, 안 읽은 동안 단추 뒤 빛 테 + 10초마다 톡(우체통 사물은 설계 63에서 지움)
    public sealed class LetterPresenter : IDisposable
    {
#if UNITY_STANDALONE
        // 편지를 단축키와 같은 프레임에 열어 바로 누른 Esc도 닫기로 받는다.
        private const float k_OpenDelay = 0f;
#else
        private const float k_OpenDelay = 0.4f;
#endif
        // 도장 그림 Sprites/Letters/<from>. 점원 편지는 빈 테(stamp_ring) 위에 그 점원 대기 첫 칸
        private const string k_StampDir = "Sprites/Letters/";
        private const string k_StampRing = "stamp_ring";

        private readonly FishingNewsView m_view;
        private readonly TopBarView m_topBar;
        private readonly Mailbox m_mailbox;
        private readonly TableSet m_tables;
        private readonly IDisposable[] m_subscriptions;
        private Letter m_showing;

        public LetterPresenter(FishingNewsView view, TopBarView topBar, Mailbox mailbox, EventBus bus, TableSet tables)
        {
            m_view = view;
            m_topBar = topBar;
            m_mailbox = mailbox;
            m_tables = tables;
            m_view.Dismissed += View_Dismissed;
            m_view.Confirmed += View_Confirmed;
            m_topBar.MailClicked += TopBar_MailClicked;
            m_subscriptions = new[]
            {
                bus.Subscribe<Events.LetterArrived>(Bus_LetterArrived),
                bus.Subscribe<Events.LetterRead>(_ => RefreshTile()),
            };
            // 설계 62: 시작할 때도 카드를 띄우지 않는다. 안 읽은 편지는 단추 빛 테 · 톡이 알린다
            RefreshTile();
        }

        public void Dispose()
        {
            m_view.Dismissed -= View_Dismissed;
            m_view.Confirmed -= View_Confirmed;
            m_topBar.MailClicked -= TopBar_MailClicked;

            foreach (IDisposable subscription in m_subscriptions)
            {
                subscription.Dispose();
            }
        }

        // 편지가 왔다: 봉투가 단추로 날아온다. 카드는 바로 열지 않고 단추에서 읽는다(설계 62)
        private void Bus_LetterArrived(Events.LetterArrived e)
        {
            RefreshTile();
            m_topBar.FlyMailIn();
        }

        private void TopBar_MailClicked()
        {
            Letter letter = m_mailbox.Unread.FirstOrDefault() ?? m_mailbox.Letters.LastOrDefault();

            if (letter != null && m_showing == null && !m_view.IsOpen)
            {
                Show(letter);
            }
        }

        private void View_Confirmed()
        {
            Letter letter = m_showing;
            if (letter == null) return;

            View_Dismissed();
            m_mailbox.TryRead(letter);
        }

        private void View_Dismissed()
        {
            m_showing = null;
            m_view.Close();
            RefreshTile();
        }

        private void Show(Letter letter)
        {
            m_showing = letter;
            m_topBar.SetMailNag(false);
            bool read = m_mailbox.IsRead(letter);
            LetterTable row = letter.Row;
            // 점원 편지: 보낸 이는 점원 이름, 글에는 이름 · 사물 이름(kind_<사물>)
            Clerk clerk = letter.Clerk;
            List<InfoTile.Data> gifts = new List<InfoTile.Data>();
            InfoTile.State state = read ? InfoTile.State.Done : InfoTile.State.Normal;

            if (row.Coins > 0d)
            {
                gifts.Add(new InfoTile.Data
                {
                    FixedIcon = m_topBar.Quest.CoinIcon,
                    Value = BigNumberFormatter.Format(row.Coins),
                    State = state,
                });
            }

            if (row.Item != null && row.ItemCount > 0)
            {
                gifts.Add(new InfoTile.Data
                {
                    Icon = m_tables.Get<ItemTable>(row.Item).Icon,
                    Value = row.ItemCount.ToString(),
                    State = state,
                });
            }

            m_view.Show(new FishingNewsView.Data
            {
                Masthead = m_tables.Text("letter_masthead"),
                Title = clerk != null ? clerk.Name : m_tables.Text("sender_" + row.From),
                Picture = row.Id == LetterTable.k_MillOrder ? "Sprites/Waymarks/merchant" : k_StampDir + (clerk != null ? k_StampRing : row.From),
                Overlay = clerk?.Look.IdleSheet ?? clerk?.Look.Sprite,
                Line = string.Join("\n", row.Lines.Select(id => clerk != null ? m_tables.Format(id, clerk.Name, m_tables.Text("kind_" + clerk.Thing.Table.Id)) : m_tables.Text(id))),
                BoxLabel = gifts.Count > 0 ? m_tables.Text(read ? "quest_done" : "letter_box") : null,
                Rewards = gifts,
                Button = m_tables.Text(gifts.Count > 0 && !read ? "mission_claim" : "letter_button"),
            });
            m_view.Open(k_OpenDelay);
        }

        private void RefreshTile()
        {
            m_topBar.ShowMail(m_mailbox.UnreadCount);
            m_topBar.SetMailNag(m_mailbox.UnreadCount > 0 && m_showing == null);
        }
    }
}
