using System;
using System.Collections.Generic;
using System.Linq;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.UI
{
    public sealed partial class ObjectSheetPresenter
    {
        private int m_bookPage;
        private string m_selected;
        private const string k_Story = "story";
        public event Action<Resident> StoryRequested;

        private void AddStory(List<SheetRow> rows, Resident owner, bool movedIn)
        {
            string effect = movedIn ? m_tables.Text(owner.Id + "_title") : m_tables.Text(owner.Id + "_line");
            rows.Add(new SheetRow
            {
                Name = m_tables.Text(movedIn ? "s_story" : "s_pocket"),
                Effect = effect,
                State = SheetRowState.Enabled,
            });
            m_rows.Add((k_Story, owner.Id));
        }

        private void ShowHome(HomeInteractable home, List<SheetChip> chips, List<SheetRow> rows)
        {
            Village village = home.Village;
            IReadOnlyList<SheetOption> options = home.Area.SheetActions(home).Single().Options(home.Area.Wombat.Worker, home);
            if (home.Index == HomeInteractable.k_Book)
            {
                List<Resident> page = village.Roster.Skip(m_bookPage * VillageArea.k_Lots).Take(VillageArea.k_Lots).ToList();
                Resident selected = ShowNeighbors(village, page, chips, true);
                string bookTitle = village.WishesOpen
                    ? m_tables.Format("v_wishes", village.GrantedCount, village.Count)
                    : m_tables.Format("v_book", village.Count, village.Roster.Count);
                m_view.SetHeader(bookTitle, Status(village, selected));
                rows.Add(new SheetRow
                {
                    Name = m_tables.Text(m_bookPage == 0 ? "v_next" : "v_prev"),
                    Effect = m_tables.Format("v_book_page", m_bookPage + 1),
                    State = SheetRowState.Enabled,
                });
                m_rows.Add((ActionTable.k_Settle, null));
                AddStory(rows, selected, village.Find(selected.Id) != null);
                rows.Add(new SheetRow
                {
                    Name = m_tables.Text("s_supper"),
                    Effect = village.Stories.SupperReady ? m_tables.Text(village.Stories.SupperSeen ? "s_watch" : "s_soon")
                        : m_tables.Format("s_all", village.Stories.Finished),
                    State = SheetRowState.Enabled,
                });
                m_rows.Add((k_Story, null));
                return;
            }

            if (home.Index == HomeInteractable.k_Tunnel)
            {
                m_view.SetHeader(m_tables.Text("v_tunnel"), m_tables.Text("v_tunnel_hint"));
                if (options.Count > 0)
                {
                    AddHomeRow(rows, options[0], "v_dig", m_tables.Format("v_families", village.Count, VillageArea.k_Lots));
                }
                return;
            }

            if (home.Owner != null)
            {
                Resident owner = home.Owner;
                ShowNeighbors(village, new[] { owner }, chips, true);
                string message = village.WishesOpen
                    ? m_tables.Text(owner.Id + (owner.WishGranted ? "_thanks" : "_wish"))
                    : Status(village, owner);
                m_view.SetHeader(m_tables.Format("v_home", owner.Name, owner.Level + 1), message);
                AddHomeRow(rows, options[0], "v_improve", options[0].State == SheetOptionState.Max
                    ? m_tables.Text("row_max") : m_tables.Format("v_bonus", village.Config.SkillStep));
                if (village.WishesOpen)
                {
                    AddHomeRow(rows, options[1], owner.WishGranted ? "v_given" : "v_give", m_tables.Text(owner.Id + "_gift"));
                }

                AddHomeRow(rows, options[options.Count - 1], "room_visit", m_tables.Format("room_likes", m_tables.Text("item_" + owner.FavoriteFurniture)));
                AddStory(rows, owner, true);
                return;
            }

            string title = m_tables.Text("v_lot");
            if (options.Count == 0)
            {
                m_view.SetHeader(title, m_tables.Text("v_first"));
                return;
            }

            Resident invite = ShowNeighbors(village, village.Waiting, chips, false);
            LotData lot = village.Config.Lots[home.Index];
            string hint = lot.Stars > village.Stars ? m_tables.Format("v_stars", lot.Stars)
                : lot.Restaurant && !village.RestaurantOpen ? m_tables.Text("v_fish")
                : m_tables.Format("v_skill", invite.Name, invite.Skill, m_tables.Text("trait_" + invite.Trait.Id));
            m_view.SetHeader(title, hint);
            AddHomeRow(rows, options.Single(o => o.Option == invite.Id), "v_invite", m_tables.Format("v_welcome", invite.Name));
            AddStory(rows, invite, false);
        }

        private Resident ShowNeighbors(Village village, IEnumerable<Resident> people, List<SheetChip> chips, bool book)
        {
            Resident selected = people.FirstOrDefault(r => r.Id == m_selected) ?? people.First();
            foreach (Resident person in people)
            {
                BreadTable bread = m_tables.GetAll<BreadTable>().FirstOrDefault(b => b.Id == person.Favorite);
                DishTable dish = bread == null ? m_tables.Get<DishTable>(person.Favorite) : null;
                bool known = village.Find(person.Id) != null;
                SheetChip chip = new SheetChip
                {
                    SpritePath = person.Look.Sprite,
                    Label = person.Name,
                    Highlighted = person == selected,
                    Portrait = true,
                    Seconds = village.WishesOpen ? m_tables.Text(person.WishGranted ? "v_given" : "v_wait_gift")
                        : book ? m_tables.Text(known ? "v_lives" : "v_waits") : m_tables.Format("v_ability", person.Skill),
                };
                chip.Ingredients.Add(new ChipIngredient { IconPath = bread?.Sprite ?? dish.Sprite, Count = bread?.Name ?? dish.Name });
                chips.Add(chip);
                m_chips.Add((ActionTable.k_Settle, person.Id));
            }

            return selected;
        }

        private void ShowFurniture(FurnitureInteractable site, List<SheetChip> chips, List<SheetRow> rows)
        {
            RoomArea room = site.Room;
            Resident owner = room.Owner;
            FurnitureData current = site.Item;
            List<FurnitureData> catalog = room.Village.Config.Furniture;
            IReadOnlyList<SheetOption> options = room.SheetActions(site).Single().Options(room.Wombat.Worker, site);
            if (m_bookPage < 0)
            {
                m_selected = current?.Id ?? owner.FavoriteFurniture;
                m_bookPage = catalog.FindIndex(f => f.Id == m_selected) / VillageArea.k_Lots;
            }

            m_selected ??= catalog[m_bookPage * VillageArea.k_Lots].Id;
            room.Preview(site, m_selected);
            string favorite = m_tables.Text("item_" + owner.FavoriteFurniture);
            string status = !room.IsResting ? m_tables.Text(owner.IsWorking ? "room_work" : "v_out")
                : room.FavoritePlaced ? m_tables.Text(owner.Id + "_happy") : m_tables.Format("room_likes", favorite);
            m_view.SetHeader(m_tables.Format("loc_room", owner.Name), status);
            foreach (FurnitureData item in catalog.Skip(m_bookPage * VillageArea.k_Lots).Take(VillageArea.k_Lots))
            {
                SheetOption option = options.Single(o => o.Option == item.Id);
                bool owned = owner.Owns(item.Id);
                chips.Add(new SheetChip
                {
                    SpritePath = item.Sprite,
                    Label = m_tables.Text("item_" + item.Id),
                    Highlighted = m_selected == item.Id,
                    Portrait = true,
                    Count = item.Id == owner.FavoriteFurniture ? m_tables.Text("room_favorite") : null,
                    Seconds = owned ? m_tables.Text(owner.Displays(item.Id) ? "room_displayed" : "room_stored") : null,
                    Cost = owned ? null : BigNumberFormatter.Format(option.Cost),
                    CostPoor = option.State != SheetOptionState.Enabled,
                });
                m_chips.Add((ActionTable.k_Settle, item.Id));
            }

            SheetOption choice = options.Single(o => o.Option == m_selected);
            if (current?.Id != m_selected)
            {
                string label = choice.Cost > 0 ? "room_buy" : owner.Displays(m_selected) ? "room_move" : "room_place";
                string effect = current == null ? m_tables.Text("item_" + m_selected)
                    : m_tables.Format(owner.Displays(m_selected) ? "room_swap" : "room_replace", m_tables.Text("item_" + current.Id));
                AddHomeRow(rows, choice, label, effect);
            }

            if (current != null)
            {
                AddHomeRow(rows, options[options.Count - 1], "room_store", m_tables.Text("item_" + current.Id));
            }

            rows.Add(new SheetRow
            {
                Name = m_tables.Text(m_bookPage == 0 ? "v_next" : "v_prev"),
                Effect = m_tables.Format("v_book_page", m_bookPage + 1),
                State = SheetRowState.Enabled,
            });
            m_rows.Add((ActionTable.k_Settle, null));
        }

        private string Status(Village village, Resident person)
        {
            Clerk job = village.Job(person.Id);
            string state = job != null ? job.Role.Name : m_tables.Text(person.IsShopping ? "v_out"
                : village.Find(person.Id) == null ? "v_waits" : "v_rest");
            int skill = job?.Skill ?? Math.Min(100, person.Skill + person.Bonus);
            return m_tables.Format("v_status", person.Name, state, skill);
        }

        private void AddHomeRow(List<SheetRow> rows, SheetOption option, string label, string effect)
        {
            rows.Add(new SheetRow
            {
                Name = m_tables.Text(label),
                Effect = effect,
                Cost = option.State == SheetOptionState.Max ? null : option.Cost == 0d ? m_tables.Text("v_free") : BigNumberFormatter.Format(option.Cost),
                State = RowState(option.State),
            });
            m_rows.Add((ActionTable.k_Settle, option.Option));
        }
    }
}
