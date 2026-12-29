using System;
using System.Linq;
using GameKit.Tables;
using ZooTycoon.Core;
using static ZooTycoon.Core.NeighborStories;

namespace ZooTycoon.UI
{
    public sealed class StoryPresenter : IDisposable
    {
        private enum Page { Lesson, Arrival, Task, Reply, After, CallDew, Joined, Closing, Invitation, Supper, Album }
        private readonly StoryView m_view;
        private readonly Mall m_mall;
        private readonly TableSet m_tables;
        private readonly NeighborStories m_stories;
        private readonly string[] m_faces;
        private Resident m_notice;
        private float m_noticeLeft;
        private Resident m_owner;
        private Resident m_note;
        private Page m_page;
        private StoryStage m_stage;
        private int m_taps;
        private int m_dinner;
        private bool m_retry;
        private bool m_editing;
        private string m_noteKey;
        private Resident m_labelOwner;

        public StoryPresenter(StoryView view, Mall mall, TableSet tables)
        {
            m_view = view;
            m_mall = mall;
            m_tables = tables;
            m_stories = mall.Stories;
            if (!m_stories.Open && mall.Village.Count > 0)
            {
                Stories_Welcomed(mall.Village.Residents[0]);
            }
            m_faces = mall.Village.Roster.Select(r => r.Look.Sprite).ToArray();
            view.NotePressed += View_NotePressed;
            view.MainPressed += View_MainPressed;
            view.OtherPressed += View_OtherPressed;
            view.ClosePressed += view.Close;
            view.Closed += mall.Restaurant.EndMeal;
            m_stories.Welcomed += Stories_Welcomed;
            m_stories.Completed += Stories_Completed;
        }

        public void Dispose()
        {
            m_view.NotePressed -= View_NotePressed;
            m_view.MainPressed -= View_MainPressed;
            m_view.OtherPressed -= View_OtherPressed;
            m_view.ClosePressed -= m_view.Close;
            m_view.Closed -= m_mall.Restaurant.EndMeal;
            m_mall.Restaurant.EndMeal();
            m_stories.Welcomed -= Stories_Welcomed;
            m_stories.Completed -= Stories_Completed;
        }

        public void SetEditing(bool value)
        {
            m_editing = value;
            if (value) m_view.Close();
        }

        private void Stories_Welcomed(Resident r)
        {
            if (!m_stories.Open && m_notice != null) return;
            m_notice = r;
            m_noticeLeft = 4f;
        }

        private void Stories_Completed(Resident r)
        {
            m_notice = r;
            m_noticeLeft = 7f;
            if (m_view.Visible && m_owner == r && m_page == Page.Task) After();
        }

        private string Text(string id) => m_tables.Text(id);
        private string Own(string suffix) => Text(m_owner.Id + suffix);
        private string Title => m_tables.Format("s_note", m_owner.Name);
        private string Progress => m_tables.Format("s_all", m_stories.Finished);

        public void Tick(float delta)
        {
            if (m_page == Page.Closing && m_view.Visible && !m_mall.Restaurant.Closing) m_view.Close();
            if (m_editing || m_view.Visible || (m_mall.Active == m_mall.Fishing && m_mall.Fishing.Phase != FishingPhase.Idle))
            {
                Note(null, null);
                return;
            }

            if (m_mall.Restaurant.CanBeginMeal && (m_stories.Tracked == null || !m_stories.Here(m_stories.Tracked)))
            {
                Note(m_stories.Dew, "s_close_shop");
                return;
            }
            if (!m_stories.Open)
            {
                CheckoutLesson lesson = m_stories.Lesson;
                if (lesson == CheckoutLesson.None) Note(null, null);
                else Note(m_stories.Cloud, lesson == CheckoutLesson.FirstSale ? "s_trade" : "s_sold");
                return;
            }

            m_noticeLeft -= delta;
            if (m_stories.CanInviteDew)
            {
                Note(m_stories.Dew, "s_call");
                return;
            }
            if (m_noticeLeft > 0)
            {
                Note(m_notice, m_notice.Story == StoryStage.Done ? "s_done_hint" : "s_just");
                return;
            }
            m_notice = null;
            if (m_stories.AtTable && m_stories.SupperReady && !m_stories.SupperSeen)
            {
                Note(null, "s_invite");
                return;
            }
            Resident r = m_stories.Tracked;
            if (r != null)
            {
                string key = m_stories.NeedsShelf(r) ? "s_shelf" : r.Story == StoryStage.Waiting ? WaitKey(r) : m_stories.CanAct(r) ? "s_near"
                    : r.Id + (r.Story == StoryStage.First ? "_where1" : "_where2");
                Note(r, key);
                return;
            }
            if (m_mall.Active == m_mall.Bakery)
            {
                Resident cloud = m_stories.Cloud;
                if (m_stories.InvitationPending) Note(cloud, "s_door");
                else if (cloud.Story != StoryStage.Done && m_stories.Unlocked(cloud)) Note(cloud, "s_bag");
                else Note(null, null);
                return;
            }
            if (m_mall.Active.Target is HomeInteractable house && m_stories.Available(house.Owner)
                && house.Owner.Story != StoryStage.Done)
            {
                Note(house.Owner, "s_note");
                return;
            }
            Note(null, null);
        }

        private void Note(Resident r, string key)
        {
            if (m_noteKey == key && m_labelOwner == r) return;
            m_noteKey = key;
            m_labelOwner = r;
            m_note = r;
            string label = key == null ? null : r == null ? Text(key) : m_tables.Format(key, r.Name);
            m_view.Note(label, key == null ? null : r?.Look.Sprite ?? "Sprites/Interiors/dining_table");
        }

        private void View_NotePressed()
        {
            if (m_noteKey == "s_close_shop")
            {
                if (m_mall.Restaurant.TryBeginMeal()) Closing();
            }
            else if (m_noteKey == "s_invite") Show(null);
            else if (m_noteKey == "s_trade" || m_noteKey == "s_sold")
            {
                if (!m_stories.TryReadLesson(m_noteKey == "s_trade" ? CheckoutLesson.FirstSale : CheckoutLesson.Hire)) return;
                m_page = Page.Lesson;
                bool hire = m_noteKey == "s_sold" && m_mall.Village.Count > 0;
                m_view.Picture(m_stories.Cloud.Look.Sprite, "Sprites/Quests/checkout");
                m_view.Show(Text(m_noteKey), m_stories.Cloud.Name, Text(m_noteKey + "_line"),
                    Text(hire ? "quest_q31" : m_noteKey + "_hint"), Text("s_exit"), null);
            }
            else if (m_noteKey == "s_call")
            {
                if (!m_stories.CanInviteDew) return;
                m_page = Page.CallDew;
                m_view.Picture(m_stories.Cloud.Look.Sprite, Prop(m_stories.Cloud), m_stories.Dew.Look.Sprite, friends: true);
                m_view.Show(Text("s_call"), m_stories.Cloud.Name, Text("s_shy"), Text("s_door"),
                    Text("s_call"), Text("s_later"));
            }
            else if (m_note != null)
            {
                if (m_stories.Tracked == m_note && m_note != m_notice)
                {
                    m_owner = m_note;
                    Task();
                }
                else Show(m_note);
            }
        }

        public void Show(Resident r)
        {
            m_noticeLeft = 0;
            m_notice = null;
            m_owner = r;
            if (r == null)
            {
                if (!m_stories.SupperReady)
                {
                    m_page = Page.Album;
                    m_view.Album(m_faces, m_mall.Village.Roster.Select(n => n.Story == StoryStage.Done).ToArray());
                    m_view.Show(Text("s_supper"), Progress, Text("s_album"), Text("s_soon"), Text("s_exit"), null);
                    return;
                }
                if (m_stories.SupperSeen || m_stories.AtTable)
                {
                    m_dinner = 0;
                    Supper();
                    return;
                }
                m_page = Page.Invitation;
                m_view.Picture("Sprites/Neighborhood/meadow_home", "Sprites/Interiors/dining_table");
                m_view.Show(Text("s_supper"), Progress, Text("s_last"), Text("s_soon"), Text("s_go"), Text("s_later"));
                return;
            }
            if (r.Story == StoryStage.Done)
            {
                After();
                return;
            }
            if (r.Story != StoryStage.First)
            {
                Task();
                return;
            }
            m_page = Page.Arrival;
            m_view.Picture(r.Look.Sprite, Prop(r));
            bool lives = m_mall.Village.Find(r.Id) == r;
            string caption = r == m_stories.Cloud && m_stories.Open ? r.Name : m_tables.Format("s_just", r.Name);
            m_view.Show(Own("_title"), caption, Own("_arrival"),
                lives && !m_stories.Available(r) ? Text("s_first") : Own("_line"),
                m_stories.Available(r) ? Text("s_help") : Text("s_exit"), null);
        }

        private static string Prop(Resident r)
        {
            switch (r.Id)
            {
                case k_Cloud: return "Sprites/Stories/bread_bag";
                case k_Moss: return "Sprites/Decor/plant_pot";
                case k_Pebble: return "Sprites/Stories/plank";
                case k_Dew: return "Sprites/Interiors/teapot";
                case k_Acorn: return "Sprites/Stories/farm_prop_sack";
                default: return "Sprites/Stories/bank_bucket";
            }
        }

        private static string WaitKey(Resident r)
        {
            switch (r.Id)
            {
                case k_Moss: return "s_wait_harvest";
                case k_Dew: return "s_wait_serve";
                case k_Acorn: return "s_wait_walk";
                default: return "s_wait_cast";
            }
        }

        private void Task()
        {
            m_taps = 0;
            m_retry = false;
            m_page = Page.Task;
            m_stage = m_owner.Story;
            RenderTask();
        }

        private void RenderTask()
        {
            Resident r = m_owner;
            bool first = m_stage == StoryStage.First;
            bool here = m_stories.CanAct(r);
            bool wait = m_stage == StoryStage.Waiting;
            string words = Own(first ? "_first" : "_second");
            string hint = Own(first ? "_where1" : "_where2");
            string act = Text("s_go");
            string other = Text(m_stories.Tracked == r ? "s_stop" : "s_later");
            string item = Prop(r);
            string extra = null;
            if (wait)
            {
                words = Text(r.Id == k_Moss ? "s_cup" : r.Id == k_Dew ? "s_meal" : r.Id == k_Acorn ? "s_walk" : "s_cast");
                hint = Text(WaitKey(r));
                if (m_stories.Here(r)) act = Text("s_stay");
            }
            else if (m_stories.NeedsShelf(r) && m_stories.Unlocked(r))
            {
                hint = Text("s_shelf");
                act = Text("s_exit");
                other = null;
            }
            else if (!m_stories.Unlocked(r))
            {
                hint = Own("_unlock");
                act = Text("s_exit");
                other = null;
            }
            else if (here)
            {
                act = Own(first ? "_act1" : "_act2");
                int count = m_stories.Actions(r);
                if (count > 1) act = m_tables.Format("s_tap", act, m_taps, count);
                if (r.Id == k_Cloud && !first)
                {
                    item = "Sprites/Shop/Breads/b01";
                    extra = "Sprites/Shop/Breads/b02";
                    act = Text("s_b01");
                    other = Text("s_b02");
                }
                if (r.Id == k_Mist && first)
                {
                    item = "Sprites/Decor/lamp_globe";
                    extra = "Sprites/Landings/ripple";
                    act = Text("s_right");
                    other = Text("s_left");
                    if (m_retry) words = Text("s_retry");
                }
                if (r.Id == k_Acorn) extra = first ? "Sprites/Items/wheat" : "Sprites/Stories/sparrow";
                if (r.Id == k_Dew) extra = "Sprites/Interiors/dining_table";
                if (r.Id == k_Moss) extra = first ? "Sprites/Interiors/watering_can" : "Sprites/Items/strawberry";
                if (r.Id == k_Pebble && !first) extra = "Sprites/Shop/Breads/b03";
            }
            m_view.Picture(r.Look.Sprite, item, extra);
            m_view.Show(Own("_title"), Title, words, hint, act, other);
        }

        private void After()
        {
            m_page = Page.After;
            string item = m_owner.Id == k_Cloud ? "Sprites/Shop/Breads/" + m_stories.Bread : Prop(m_owner);
            if (m_owner == m_stories.Cloud && m_stories.InvitationPending)
            {
                m_page = Page.Invitation;
                m_view.Picture(m_owner.Look.Sprite, item, m_stories.Dew.Look.Sprite, friends: true);
                m_view.Show(Own("_title"), m_owner.Name, Text("s_share_bread"), Text("s_door"), Text("s_go"), Text("s_later"));
                return;
            }
            m_view.Picture(m_owner.Look.Sprite, item, m_owner.Id == k_Acorn ? "Sprites/Stories/sparrow" : null);
            m_view.Show(Own("_title"), Title, Own("_habit"), m_owner.WishGranted ? Own("_extra") : Progress,
                m_stories.SupperReady ? Text(m_stories.SupperSeen ? "s_watch" : "s_invite") : Text("s_exit"), null);
        }

        private void Closing()
        {
            m_page = Page.Closing;
            RestaurantArea shop = m_mall.Restaurant;
            string dew = m_stories.Dew.Look.Sprite;
            string cloud = m_stories.Cloud.Look.Sprite;
            const string k_Table = "Sprites/Interiors/dining_table";
            const string k_Hero = "Sprites/Stories/wombat_front";
            string speaker = m_stories.Dew.Name;
            string words;
            string next;
            switch (shop.Scene)
            {
                case MealScene.Guest:
                    m_view.Picture("Sprites/Visitors/Rabbit/Rabbit", "Sprites/Dishes/dish_crucian", dew, friends: true);
                    words = "s_last_guest";
                    next = Text("s_bye");
                    break;
                case MealScene.Sign:
                    m_view.Picture(dew, "Sprites/Interiors/restaurant_noren");
                    words = "s_after_hours";
                    next = Text("s_flip");
                    break;
                case MealScene.Chair:
                    m_view.Picture(dew, k_Table);
                    words = "s_chair_dew";
                    next = Text("s_sit_dew");
                    break;
                case MealScene.Knock:
                    m_view.Picture(k_Hero, k_Table, dew, friends: true);
                    words = shop.Knocks == 0 ? "s_knock_dew" : "s_quiet";
                    next = m_tables.Format("s_tap", Text(k_Dew + "_act1"), shop.Knocks, m_mall.Village.Config.Knocks);
                    break;
                case MealScene.Answer:
                    m_view.Picture(dew, k_Table, cloud, friends: true);
                    speaker = m_stories.Cloud.Name;
                    words = "s_kitchen";
                    next = Text("s_together_dew");
                    m_view.AnswerKnocks();
                    break;
                case MealScene.Orchard:
                    Resident moss = m_mall.Village.Roster.First(r => r.Id == k_Moss);
                    m_view.Picture(moss.Look.Sprite, "Sprites/Stories/paper", dew, friends: true);
                    speaker = moss.Name;
                    words = "s_seed";
                    next = Text("s_resume_shop");
                    break;
                default:
                    m_view.Close();
                    return;
            }
            string hint = shop.Scene == MealScene.Orchard ? m_tables.Format("s_note", speaker) : Text(k_Dew + "_title");
            m_view.Show(Text("s_close_shop"), speaker, Text(words), hint, next,
                shop.Scene == MealScene.Orchard ? null : Text("s_later"));
        }

        private void View_MainPressed()
        {
            switch (m_page)
            {
                case Page.Closing:
                    RestaurantArea shop = m_mall.Restaurant;
                    if (shop.Scene == MealScene.Knock) m_view.Knock(shop.Knocks);
                    if (shop.TryAdvanceMeal(shop.Scene)) Closing();
                    else m_view.Close();
                    break;
                case Page.CallDew:
                    if (!m_stories.TryInviteDew())
                    {
                        m_view.Close();
                        return;
                    }
                    m_page = Page.Joined;
                    m_view.Picture(m_stories.Dew.Look.Sprite, "Sprites/Shop/Breads/" + m_stories.Bread, m_stories.Cloud.Look.Sprite, friends: true);
                    m_view.Show(Text("s_together"), m_stories.Cloud.Name, Text("s_answer"), Text("s_two_bowls"), Text("s_exit"), null);
                    break;
                case Page.Lesson:
                case Page.Joined:
                case Page.Album:
                    m_view.Close();
                    break;
                case Page.Arrival:
                    if (m_stories.Available(m_owner)) Task();
                    else m_view.Close();
                    break;
                case Page.Task:
                    if (m_owner.Story == StoryStage.Done) After();
                    else if (m_stories.NeedsShelf(m_owner)) m_view.Close();
                    else if (m_stories.CanAct(m_owner)) Act("b01");
                    else
                    {
                        m_stories.Track(m_owner);
                        m_view.Close();
                    }
                    break;
                case Page.Reply:
                    Task();
                    break;
                case Page.After:
                    if (m_stories.SupperReady) Show(null);
                    else m_view.Close();
                    break;
                case Page.Invitation:
                    m_stories.Stop();
                    m_mall.Guide.TryStart(PlazaArea.k_Id, null, null, null);
                    m_view.Close();
                    break;
                case Page.Supper:
                    if (++m_dinner > 4) m_view.Close();
                    else Supper();
                    break;
            }
        }

        private void View_OtherPressed()
        {
            if (m_page == Page.Task && m_stories.CanAct(m_owner))
            {
                if (m_owner.Id == k_Cloud && m_stage == StoryStage.Second)
                {
                    Act("b02");
                    return;
                }
                if (m_owner.Id == k_Mist && m_stage == StoryStage.First)
                {
                    m_retry = true;
                    RenderTask();
                    return;
                }
            }
            if (m_page == Page.Task && m_owner != null && m_stories.Tracked == m_owner) m_stories.Stop();
            m_view.Close();
        }

        private void Act(string bread)
        {
            if (m_owner.Id == k_Dew) m_view.Knock(m_taps);
            if (++m_taps < m_stories.Actions(m_owner))
            {
                RenderTask();
                return;
            }
            if (!m_stories.TryAct(m_owner, m_stage, bread)) return;
            if (m_owner.Story == StoryStage.Done) After();
            else if (m_owner.Story == StoryStage.Waiting) Task();
            else
            {
                m_page = Page.Reply;
                bool empty = m_owner.Id == k_Dew && !m_mall.Village.Room.IsResting;
                m_view.Picture(m_owner.Look.Sprite, Prop(m_owner));
                m_view.Show(Own("_title"), Title, empty ? Text("s_guest") : Own("_reply"), Progress, Text("s_next"), Text("s_later"));
            }
        }

        private void Supper()
        {
            m_page = Page.Supper;
            if (m_dinner == 4) m_stories.TryFinishSupper();
            string action = m_dinner switch { 0 => "s_next", 1 => "s_chair", 2 => "s_envelope", 3 => "s_take", _ => "s_rest" };
            m_view.Supper(m_dinner, "Sprites/Shop/Breads/" + m_stories.Bread, m_faces);
            m_view.Show(Text("s_sit"), Text("s_supper"), Text(m_dinner == 4 ? "s_done" : "s_dinner" + m_dinner),
                Progress, Text(action), null);
        }
    }
}
