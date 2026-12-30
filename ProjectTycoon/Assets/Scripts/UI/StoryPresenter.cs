using System;
using System.Linq;
using GameKit.Tables;
using ZooTycoon.Core;
using static ZooTycoon.Core.NeighborStories;

namespace ZooTycoon.UI
{
    public sealed class StoryPresenter : IDisposable
    {
        private enum Page { Arrival, Task, After, Invitation, Album }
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
            m_stories.Welcomed += Stories_Welcomed;
            m_stories.Completed += Stories_Completed;
        }

        public void Dispose()
        {
            m_view.NotePressed -= View_NotePressed;
            m_view.MainPressed -= View_MainPressed;
            m_view.OtherPressed -= View_OtherPressed;
            m_view.ClosePressed -= m_view.Close;
            m_mall.Scene.Clear();
            m_stories.Welcomed -= Stories_Welcomed;
            m_stories.Completed -= Stories_Completed;
        }

        public void SetEditing(bool value)
        {
            m_editing = value;
            m_mall.Scene.SetEditing(value);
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
            if (m_editing || m_view.Visible || (m_mall.Active == m_mall.Fishing && m_mall.Fishing.Phase != FishingPhase.Idle))
            {
                Note(null, null);
                return;
            }

            StoryScene scene = m_mall.Scene;
            if (scene.BlockingCafeAction)
            {
                Note(scene.Acorn, scene.Action switch
                {
                    StoryAction.PlaceChair => "s_cafe_place",
                    StoryAction.CarryChair => "s_cafe_carry",
                    StoryAction.KeepSeat => "s_cafe_keep",
                    _ => null
                });
                return;
            }
            if (scene.InOrchard)
            {
                string next = scene.Action switch
                {
                    StoryAction.GiveSapling => "s_gift_give",
                    StoryAction.AddApple => scene.Mixing ? "s_fruit_press" : "s_fruit_add_apple",
                    StoryAction.AddBerry => scene.Mixing ? "s_fruit_mix" : "s_fruit_add_berry",
                    StoryAction.Taste => "s_fruit_taste",
                    StoryAction.GiveFruit => "s_fruit_give",
                    StoryAction.BrookKnot => "s_orchard_tree",
                    StoryAction.PineKnot => "s_orchard_tree",
                    StoryAction.OpenRoof => "s_orchard_open",
                    StoryAction.TakeBranch => "s_orchard_take",
                    StoryAction.GraftBrook => "s_orchard_graft",
                    StoryAction.GraftPine => "s_orchard_graft",
                    _ => null
                };
                Note(m_stories.Moss, next);
                return;
            }
            if (scene.Helping)
            {
                Resident friend = scene.Neighbor.Resident;
                string label = scene.Beat == StoryBeat.Request ? friend.Id + (scene.RequestStage == StoryStage.First ? "_act1" : "_act2") : null;
                Note(friend, label);
                return;
            }
            if (scene.AtSupper)
            {
                string label = scene.Beat switch
                {
                    StoryBeat.Bench => "s_chair",
                    StoryBeat.Bag => "s_envelope",
                    StoryBeat.Bite => "s_take",
                    _ => null
                };
                Note(null, label);
                return;
            }
            if (scene.Dining || scene.Outside && scene.Beat != StoryBeat.Waiting)
            {
                string key = scene.Beat == StoryBeat.Sign ? "s_flip" : scene.Beat == StoryBeat.Chair ? "s_sit_dew"
                    : scene.Beat == StoryBeat.Knock ? "s_quiet" : null;
                Note(m_stories.Dew, key);
                return;
            }
            if (scene.Action == StoryAction.Unfold || scene.Action == StoryAction.Stamp)
            {
                Note(m_stories.Cloud, scene.Action == StoryAction.Unfold ? "neighbor_cloud_act1" : scene.RightStamp ? "s_b02" : "s_b01");
                return;
            }
            if (!m_mall.Chapter.WaitingForInvitation && m_mall.Restaurant.CanBeginMeal && (m_stories.Tracked == null || !m_stories.Here(m_stories.Tracked)))
            {
                Note(m_stories.Dew, "s_close_shop");
                return;
            }
            Village village = m_mall.Village;
            if (scene.CafePending && m_stories.Tracked == null
                && (m_mall.Active is VillageArea || m_mall.Active == m_mall.Plaza))
            {
                Note(scene.Acorn, !scene.Carrying ? "s_cafe_shade" : scene.ShoreReady ? "s_cafe_pier" : "s_cafe_dam");
                return;
            }
            if (village.Open && village.Orchard != OrchardStage.Closed && (village.Orchard != OrchardStage.Sunlit || village.ShareReady)
                && m_stories.Tracked == null && !m_stories.CanInviteDew && !m_stories.AtTable
                && (m_mall.Active == m_mall.Restaurant && m_mall.Restaurant.Meal == MealMemory.Shared
                    || m_mall.Active == m_mall.Plaza && (m_mall.Wombat.Mover.Position
                        - m_mall.Plaza.Layout.StairsFloor).Length() <= village.Config.StoryRange
                    || m_mall.Active == village.First && m_mall.Active.Target == null))
            {
                Note(m_stories.Moss, village.Connected ? "loc_hill" : village.Count < VillageArea.k_Lots ? "v_tunnel_hint" : "v_tunnel");
                return;
            }
            if ((m_mall.Chapter.Stage < 8 || m_mall.Chapter.Work != null) && m_stories.Tracked == null && !scene.AtSupper && MillNote()) return;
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
            if (m_stories.AtTable && m_stories.SupperReady)
            {
                Note(null, m_stories.SupperSeen ? "s_watch" : "s_invite");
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

        internal static string ErrandIcon(BakeryTask task) => task switch
        {
            BakeryTask.Hinge => "Sprites/Stories/bank_bucket",
            BakeryTask.Repair => "Sprites/Waymarks/farm",
            BakeryTask.Grain => "Sprites/Items/wheat",
            BakeryTask.Sift => "Sprites/Stories/farm_prop_sack",
            BakeryTask.Plank or BakeryTask.Bridge => "Sprites/Stories/plank",
            BakeryTask.Window => "Sprites/Waymarks/bakery",
            BakeryTask.Accept => "Sprites/Stories/paper",
            BakeryTask.Dispatch or BakeryTask.Cart or BakeryTask.Mill => "Sprites/Interiors/cart",
            BakeryTask.Awning or BakeryTask.Wheel => "Sprites/Shop/Breads/b02",
            BakeryTask.Call => "Sprites/Actions/talk",
            _ => "Sprites/Stories/bread_bag"
        };

        private bool MillNote()
        {
            BakeryChapter chapter = m_mall.Chapter;
            BakeryTask task = chapter.Task;
            string key;
            string icon;
            int value = -1;
            if (task != BakeryTask.None)
            {
                key = task switch
                {
                    BakeryTask.Work => chapter.WorkLabel,
                    BakeryTask.Hinge => "mill_hinge",
                    BakeryTask.Repair => "mill_repair",
                    BakeryTask.Grain => "mill_grain",
                    BakeryTask.Sift => !chapter.Here ? "mill_sift" : m_mall.Wombat.Mover.Position.X < chapter.Axle.X ? "mill_rough" : "mill_fine",
                    BakeryTask.Plank => "mill_plank",
                    BakeryTask.Window => "mill_window",
                    BakeryTask.Wrap => chapter.WrapPaid ? "mill_wrap" : "mill_loaf",
                    BakeryTask.Accept => "mill_accept",
                    BakeryTask.Pack => chapter.Reserving ? "mill_count" : "mill_pack",
                    BakeryTask.Dispatch => "mill_dispatch",
                    BakeryTask.Bridge => "mill_bridge",
                    BakeryTask.Mill => chapter.Delegated ? "mill_return" : "mill_mill",
                    BakeryTask.Wheel => "mill_wheel",
                    BakeryTask.Awning => "mill_awning",
                    BakeryTask.Cart => chapter.PushCart ? "mill_mill" : "mill_cart",
                    _ => "mill_call"
                };
                icon = task == BakeryTask.Work ? chapter.WorkIcon : ErrandIcon(task);
                if (chapter.AtFieldJob && chapter.Area == m_mall.Active && chapter.WorkId != "specialty")
                {
                    key = chapter.FieldLabel(chapter.FieldNext);
                    icon = chapter.StationIcon(chapter.FieldNext);
                }
                if (chapter.Ticket != null && chapter.Area == m_mall.Active)
                {
                    key = chapter.OrderLabel;
                    icon = chapter.StationIcon(chapter.NextIngredient);
                }
                if (task == BakeryTask.Work && chapter.Area != m_mall.Active)
                {
                    if (chapter.Area == m_mall.Mill && m_mall.Active == m_mall.Plaza) key = "mill_enter";
                    else if (m_mall.Active == m_mall.Mill) key = "mill_back";
                }
                if (task == BakeryTask.Pack)
                {
                    icon = "Sprites/Shop/Breads/" + chapter.Product;
                    value = chapter.Need - chapter.Packed;
                    if (chapter.PackingLunch)
                    {
                        key = chapter.Product == "b01" ? "mill_picnic_loaf" : "mill_picnic_roll";
                        value = chapter.BagLeft;
                    }
                }
                if (task == BakeryTask.Call && chapter.Guest != 0)
                {
                    icon = chapter.Look(chapter.Guest).Sprite;
                    if (!chapter.Ready) key = chapter.Favorite(chapter.Guest) == "b02" ? "mill_roll" : "mill_loaf";
                }
            }
            else if (chapter.NeedsSale)
            {
                key = "mill_picnic_sale";
                icon = "Sprites/Relics/lucky_coin";
            }
            else if (chapter.Stage == 1 && chapter.Sold > 0 && !chapter.QueueSeen)
            {
                key = "mill_loaves";
                value = chapter.FirstTarget - chapter.Loaves;
                icon = "Sprites/Shop/Breads/b01";
            }
            else if (chapter.Stage == 2 && m_stories.Open)
            {
                key = "mill_clerk";
                icon = m_stories.Cloud.Look.Sprite;
            }
            else if (chapter.Stage == 3)
            {
                if (chapter.Sold < chapter.SaleTarget)
                {
                    key = "mill_sales";
                    value = chapter.SaleTarget - chapter.Sold;
                }
                else key = "mill_star";
                icon = "Sprites/Waymarks/bakery";
            }
            else if (chapter.Stage == 5)
            {
                icon = "Sprites/Waymarks/bakery";
                if (chapter.Farmland < chapter.Plots)
                {
                    key = "mill_plots";
                    value = chapter.Plots;
                    icon = "Sprites/Waymarks/farm";
                }
                else if (m_mall.Bakery.Ovens.Count < chapter.Ovens) { key = "mill_ovens"; value = chapter.Ovens; }
                else if (m_mall.Bakery.Shelves.Count < chapter.Shelves) { key = "mill_shelves"; value = chapter.Shelves; }
                else
                {
                    icon = "Sprites/Shop/Breads/b02";
                    key = !chapter.BothDisplayed ? "mill_display" : "mill_shop";
                }
            }
            else return false;

            m_noteKey = key;
            m_labelOwner = m_note = null;
            m_view.Note(value < 0 ? Text(key) : m_tables.Format(key, value), icon);
            return true;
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
            var scene = m_mall.Scene;
            if (m_noteKey != null && m_noteKey.StartsWith("mill_"))
            {
                if (m_mall.Chapter.AtFieldJob && m_mall.Chapter.WorkId != "specialty" && m_mall.Chapter.Area == m_mall.Active)
                {
                    if (!m_mall.Chapter.TryFieldStep()) m_mall.Chapter.Guide();
                }
                else if (m_mall.Chapter.Ticket != null && m_mall.Chapter.Area == m_mall.Active)
                {
                    if (!m_mall.Chapter.TryOrderStep()) m_mall.Chapter.Guide();
                }
                else if (scene.Action == StoryAction.Errand) scene.TryAction(scene.Action);
                else m_mall.Chapter.Guide();
                return;
            }
            if (m_noteKey == "s_cafe_shade" || m_noteKey == "s_cafe_pier" || m_noteKey == "s_cafe_dam")
            {
                m_mall.Guide.TryGuideCafe();
                return;
            }
            if (m_noteKey == "s_cafe_place" || m_noteKey == "s_cafe_carry" || m_noteKey == "s_cafe_keep")
            {
                if (scene.AtCafe) scene.TryAction(scene.Action);
                return;
            }
            if (m_noteKey == "loc_hill" || m_noteKey == "v_tunnel" || m_noteKey == "v_tunnel_hint")
            {
                m_mall.Guide.TryGuideOrchard();
                return;
            }
            if (scene.InOrchard)
            {
                if (m_noteKey == "s_gift_give" && scene.Sharing || scene.AtStand && m_noteKey != null && m_noteKey.StartsWith("s_fruit_")
                    || m_noteKey == "s_orchard_tree" || m_noteKey == "s_orchard_open"
                    || m_noteKey == "s_orchard_take" || m_noteKey == "s_orchard_graft") scene.TryAction(scene.Action);
                return;
            }
            if (scene.Helping || scene.AtSupper)
            {
                if (m_noteKey != null) scene.TryAction(scene.Action);
                return;
            }
            if (m_noteKey == "s_close_shop") m_mall.Scene.BeginMeal();
            else if (m_noteKey == "s_invite" || m_noteKey == "s_watch") Show(null);
            else if (m_noteKey == "s_trade" || m_noteKey == "s_sold")
                m_mall.Scene.Teach(m_noteKey == "s_trade" ? CheckoutLesson.FirstSale : CheckoutLesson.Hire);
            else if (m_noteKey == "s_call") m_mall.Scene.TryAction(StoryAction.Wave);
            else if (m_noteKey == "s_flip") m_mall.Scene.TryAction(StoryAction.Flip);
            else if (m_noteKey == "s_sit_dew") m_mall.Scene.TryAction(StoryAction.Sit);
            else if (m_noteKey == "s_quiet") m_mall.Scene.TryAction(StoryAction.Knock);
            else if (m_noteKey == "neighbor_cloud_act1") m_mall.Scene.TryAction(StoryAction.Unfold);
            else if (m_noteKey == "s_b01" || m_noteKey == "s_b02") m_mall.Scene.TryAction(StoryAction.Stamp);
            else if (m_noteKey == "s_door")
                m_mall.Guide.TryStart(PlazaArea.k_Id, null, null, null);
            else if (m_note == m_stories.Cloud && m_stories.Open && m_stories.Cloud.Story != StoryStage.Done)
                Show(m_note);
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
                if (m_mall.Scene.BeginSupper())
                {
                    m_view.Close();
                    return;
                }
                m_page = Page.Invitation;
                m_view.Picture("Sprites/Neighborhood/meadow_home", "Sprites/Interiors/dining_table");
                m_view.Show(Text("s_supper"), Progress, Text("s_last"), Text("s_soon"), Text("s_go"), Text("s_later"));
                return;
            }
            if (r == m_stories.Cloud && m_stories.Open && r.Story != StoryStage.Done && m_stories.Unlocked(r) && !m_stories.NeedsShelf(r))
            {
                m_stories.Track(r);
                m_view.Close();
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
            }
            m_view.Picture(r.Look.Sprite, item);
            m_view.Show(Own("_title"), Title, words, hint, act, other);
        }

        private void After()
        {
            m_page = Page.After;
            string item = m_owner.Id == k_Cloud ? "Sprites/Shop/Breads/" + m_stories.Bread : Prop(m_owner);
            if (m_owner == m_stories.Cloud && m_stories.InvitationPending)
            {
                m_stories.Stop();
                m_mall.Guide.TryStart(PlazaArea.k_Id, null, null, null);
                m_view.Close();
                return;
            }
            m_view.Picture(m_owner.Look.Sprite, item, m_owner.Id == k_Acorn ? "Sprites/Stories/sparrow" : null);
            m_view.Show(Own("_title"), Title, Own("_habit"), m_owner.WishGranted ? Own("_extra") : Progress,
                m_stories.SupperReady ? Text(m_stories.SupperSeen ? "s_watch" : "s_invite") : Text("s_exit"), null);
        }

        private void View_MainPressed()
        {
            switch (m_page)
            {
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
                    else
                    {
                        m_stories.Track(m_owner);
                        m_view.Close();
                    }
                    break;
                case Page.After:
                    if (m_stories.SupperReady) Show(null);
                    else m_view.Close();
                    break;
                case Page.Invitation:
                    m_stories.GuideToSupper();
                    m_view.Close();
                    break;
            }
        }

        private void View_OtherPressed()
        {
            if (m_page == Page.Task && m_owner != null && m_stories.Tracked == m_owner) m_stories.Stop();
            m_view.Close();
        }
    }
}
