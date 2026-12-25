using System;
using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>Which of a clan's news need an answer from this player. No Unity objects, so it can be tested.</summary>
    internal static class ClanNews
    {
        /// <summary>Invitations for someone without a clan, requests for a leader.</summary>
        public static int Waiting(ClientGame game)
        {
            if (game.Faction == 0) { return 0; }
            ClanInfo mine = game.MyClan;
            if (mine != null) { return mine.Leader == game.Faction ? mine.Requests.Length : 0; }
            int count = 0;
            foreach (ClanInfo clan in game.Clans.Values) { if (clan.InvitedMe) { count++; } }
            return count;
        }

        /// <summary>The same rules as the server, so most mistakes are explained before anything is sent.</summary>
        public static string WhyNotName(string name, string tag)
        {
            name = (name ?? "").Trim();
            tag = (tag ?? "").Trim();
            if (name.Length < 3) { return "The name needs at least 3 letters."; }
            if (name.Length > ProtocolInfo.MaxClanName) { return "The name can have at most " + ProtocolInfo.MaxClanName + " letters."; }
            if (tag.Length < 2 || tag.Length > ProtocolInfo.MaxClanTag) { return "The tag needs 2 to " + ProtocolInfo.MaxClanTag + " letters or digits."; }
            foreach (char c in tag) { if (!char.IsLetterOrDigit(c)) { return "The tag can only have letters and digits."; } }
            return null;
        }
    }

    /// <summary>Everything about clans in one window: find, found, join and lead one.</summary>
    internal sealed class ClanWindow : Overlay
    {
        // The server doesn't say who is invited, so the button remembers it for as long as an answer usually takes
        private const float InviteSeconds = 30f;

        private readonly HudState hud;
        private readonly Label title, count, problemText, listEmpty, rightHeading, listHeading, note;
        private readonly VisualElement problem, invitations, requests, create, own, right, leaveRow, confirmRow, openRow;
        private readonly ScrollView members, clans, players;
        private readonly UiInput nameInput, tagInput;
        private readonly UiChoice access;
        private readonly Dictionary<int, float> invited = new Dictionary<int, float>();
        private readonly List<ClanInfo> order = new List<ClanInfo>();
        private bool dirty = true;
        private float problemUntil, nextInviteCheck;
        private int asking;

        public ClanWindow(HudState hud, Action close) : base("window--clan")
        {
            this.hud = hud;
            title = Ui.Text("Clans", "window__title");
            count = Ui.Text("", "clan__count");
            problemText = Ui.Text("", "clan__problemtext");
            problem = Ui.Box("clan__problem").With(new IconView(Icon.Warning), problemText);
            problem.Show(false);

            invitations = Ui.Box("clan__section");
            requests = Ui.Box("clan__section");
            clans = List("clan__list");
            members = List("clan__list");
            players = List("clan__list");
            listHeading = Ui.Text("All clans", "heading");
            listEmpty = Ui.Text("", "clan__empty");
            rightHeading = Ui.Text("Invite players", "heading");

            nameInput = new UiInput("", ProtocolInfo.MaxClanName, "Name", "clan__name");
            tagInput = new UiInput("", ProtocolInfo.MaxClanTag, "Tag", "clan__tag");
            nameInput.Submitted += _ => Found();
            tagInput.Submitted += _ => Found();
            tagInput.Tip("Tag", "2 to 4 letters or digits. It stands before the name of every member.");
            create = Ui.Box("clan__section clan__create").With(
                Ui.Text("Create a clan", "heading"),
                Ui.Box("clan__form").With(nameInput, tagInput, UiButton.WithText("Create clan", "button--primary", Found)));

            access = new UiChoice(new[] { "Open to everyone", "By request" }, 0, i => hud.Game.SendClan(ClanAction.SetOpen, i == 0 ? 1 : 0));
            openRow = Ui.Box("clan__access").With(Ui.Text("New members", "field__name"), access);
            leaveRow = Ui.Box("clan__buttons").With(UiButton.WithText("Leave clan", null, () => AskToLeave(true)));
            confirmRow = Ui.Box("clan__buttons").With(
                Ui.Text("", "clan__question"),
                UiButton.WithText("Stay", null, () => AskToLeave(false)),
                UiButton.WithText("Leave", "button--danger", () => { AskToLeave(false); hud.Game.SendClan(ClanAction.Leave); }));
            confirmRow.Q<Label>(className: "clan__question").text = "You stop sharing sight and can be attacked. You can't join another clan for a minute.";
            own = Ui.Box("clan__left").With(Ui.Text("Members", "heading"), members, openRow, leaveRow, confirmRow);
            right = Ui.Box("clan__right").With(requests, rightHeading, players);
            note = Ui.Text("", "clan__note");

            Window.With(
                Ui.Box("window__head").With(title, count, Ui.Box("grow"), UiButton.WithIcon(Icon.Close, "window__close", close)),
                problem, invitations,
                Ui.Box("clan__columns").With(own, right),
                listHeading, clans, listEmpty, create, note);

            hud.Game.ClansChanged += OnChanged;
            hud.Game.PlayersChanged += OnChanged;
            hud.Game.ClanRefused += OnRefused;
        }

        public void Dispose()
        {
            hud.Game.ClansChanged -= OnChanged;
            hud.Game.PlayersChanged -= OnChanged;
            hud.Game.ClanRefused -= OnRefused;
        }

        /// <summary>The player is writing a name, so letters are not hotkeys.</summary>
        public bool IsWriting => IsOpen && focusController?.focusedElement is TextField;

        private static ScrollView List(string classes)
        {
            var list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            return list.AddClasses(classes);
        }

        private void OnChanged() => dirty = true;

        private void OnRefused(ClanResult result)
        {
            // Nothing was sent to that player after all
            if (asking != 0) { invited.Remove(asking); asking = 0; }
            string why = Words.Refusal(result);
            if (why == null) { return; }
            dirty = true;
            if (IsOpen) { Complain(why); } else { hud.Refuse(why); }
        }

        private void Complain(string why)
        {
            UiSounds.Play(UiSound.Error);
            problemText.text = why;
            problem.Show(true);
            problemUntil = Time.unscaledTime + 6f;
        }

        public override void Open()
        {
            problem.Show(false);
            AskToLeave(false);
            Rebuild();
            base.Open();
        }

        public override void Close()
        {
            nameInput.Blur();
            tagInput.Blur();
            base.Close();
        }

        public void Refresh()
        {
            if (!IsOpen) { return; }
            float now = Time.unscaledTime;
            if (problem.IsShown() && now > problemUntil) { problem.Show(false); }
            if (invited.Count > 0 && now > nextInviteCheck) { nextInviteCheck = now + 5f; dirty = true; }
            if (dirty) { Rebuild(); }
        }

        private void AskToLeave(bool sure)
        {
            leaveRow.Show(!sure);
            confirmRow.Show(sure);
        }

        private void Found()
        {
            string why = ClanNews.WhyNotName(nameInput.value, tagInput.value);
            if (why != null) { Complain(why); return; }
            problem.Show(false);
            hud.Game.SendClan(ClanAction.Create, 0, nameInput.value.Trim(), tagInput.value.Trim().ToUpperInvariant());
        }

        // Clans change a few times per match, so the lists are simply built again when they do
        private void Rebuild()
        {
            dirty = false;
            ClientGame game = hud.Game;
            ClanInfo mine = game.MyClan;
            bool member = mine != null, plays = hud.IsPlaying, leads = member && mine.Leader == hud.Faction && plays;

            title.text = member ? mine.Name : "Clans";
            count.text = member ? "[" + mine.Tag + "]   " + mine.Members.Length + " of " + game.MaxClanSize + " members" : "";
            count.Show(member);

            own.Show(member);
            right.Show(leads);
            openRow.Show(leads);
            if (leads) { access.Select(mine.Open ? 0 : 1); }
            if (!plays && member) { leaveRow.Show(false); confirmRow.Show(false); }
            create.Show(!member && plays);
            note.Show(member || !plays);
            note.text = !plays ? "Only players who are still in the match can join a clan." : "Members share sight, can't harm each other and win together.";

            ShowInvitations(member || !plays);
            ShowClans(mine, plays);
            members.Clear();
            requests.Clear();
            players.Clear();
            if (member) { foreach (int faction in Sorted(mine)) { members.Add(MemberRow(mine, faction, leads)); } }
            requests.Show(leads && mine.Requests.Length > 0);
            if (!leads) { return; }

            if (mine.Requests.Length > 0)
            {
                requests.Add(Ui.Text("Asking to join", "heading"));
                foreach (int faction in mine.Requests)
                {
                    int f = faction;
                    requests.Add(PlayerRow(f).With(
                        UiButton.WithText("Accept", "clan__action button--primary", () => game.SendClan(ClanAction.Invite, f)),
                        UiButton.WithText("Decline", "clan__action", () => game.SendClan(ClanAction.Decline, f))));
                }
            }
            ShowCandidates(mine);
        }

        private void ShowInvitations(bool none)
        {
            invitations.Clear();
            if (!none)
            {
                foreach (ClanInfo clan in hud.Game.Clans.Values)
                {
                    if (!clan.InvitedMe) { continue; }
                    if (invitations.childCount == 0) { invitations.Add(Ui.Text("You are invited", "heading")); }
                    int id = clan.Id;
                    invitations.Add(ClanRow(clan, "clan__row--invited").With(Ui.Box("clan__actions").With(
                        UiButton.WithText("Join", "clan__action button--primary", () => hud.Game.SendClan(ClanAction.Join, id)),
                        UiButton.WithText("Decline", "clan__action", () => hud.Game.SendClan(ClanAction.Decline, id)))));
                }
            }
            invitations.Show(invitations.childCount > 0);
        }

        private void ShowClans(ClanInfo mine, bool plays)
        {
            clans.Clear();
            order.Clear();
            foreach (ClanInfo clan in hud.Game.Clans.Values) { if (clan != mine && (mine != null || !plays || !clan.InvitedMe)) { order.Add(clan); } }
            order.Sort((a, b) => a.Members.Length != b.Members.Length ? b.Members.Length.CompareTo(a.Members.Length) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            // A leader needs the room for requests and invitations
            bool room = mine == null || order.Count > 0;
            listHeading.text = mine != null ? "Other clans" : "All clans";
            listHeading.Show(room);
            clans.Show(order.Count > 0);
            clans.EnableInClassList("clan__list--short", mine != null);
            listEmpty.Show(order.Count == 0 && mine == null);
            listEmpty.text = invitations.IsShown() ? "No other clans yet." : plays ? "No clans yet. Create the first one below." : "No clans in this match.";
            foreach (ClanInfo clan in order)
            {
                VisualElement row = ClanRow(clan);
                if (mine == null && plays) { row.Add(Ui.Box("clan__actions").With(JoinButton(clan))); }
                clans.Add(row);
            }
        }

        private UiButton JoinButton(ClanInfo clan)
        {
            int id = clan.Id;
            bool full = clan.Members.Length >= hud.Game.MaxClanSize;
            UiButton button = UiButton.WithText(full ? "Full" : clan.AskedByMe ? "Asked" : clan.Open ? "Join" : "Ask to join", "clan__action clan__action--wide");
            button.Blocked = full || clan.AskedByMe;
            button.Clicked += c =>
            {
                if (c.Right) { return; }
                if (button.Blocked) { Complain(full ? Words.Refusal(ClanResult.ClanFull) : "The leader has not answered yet."); return; }
                hud.Game.SendClan(ClanAction.Join, id);
            };
            return button;
        }

        private void ShowCandidates(ClanInfo mine)
        {
            bool full = mine.Members.Length >= hud.Game.MaxClanSize;
            int shown = 0;
            foreach (PlayerInfo p in hud.Game.Players.Values)
            {
                int f = p.Faction;
                if (p.State != FactionState.Alive || f == hud.Faction || hud.Game.ClanOf(f) != null || Array.IndexOf(mine.Requests, f) >= 0) { continue; }
                shown++;
                bool waits = invited.TryGetValue(f, out float at) && Time.unscaledTime - at < InviteSeconds;
                UiButton button = UiButton.WithText(waits ? "Invited" : "Invite", "clan__action");
                button.Blocked = full || waits;
                button.Clicked += c =>
                {
                    if (c.Right) { return; }
                    if (button.Blocked) { Complain(full ? Words.Refusal(ClanResult.ClanFull) : hud.NameOf(f) + " has not answered yet."); return; }
                    invited[f] = Time.unscaledTime;
                    asking = f;
                    nextInviteCheck = Time.unscaledTime + 5f;
                    dirty = true;
                    hud.Game.SendClan(ClanAction.Invite, f);
                };
                players.Add(PlayerRow(f).With(button));
            }
            if (shown == 0) { players.Add(Ui.Text("Everyone else is in a clan already.", "clan__empty")); }
        }

        private int[] Sorted(ClanInfo clan)
        {
            var sorted = (int[])clan.Members.Clone();
            Array.Sort(sorted, (a, b) => Rank(a).CompareTo(Rank(b)));
            return sorted;
            int Rank(int f) => f == clan.Leader ? -2 : f == hud.Faction ? -1 : f;
        }

        private VisualElement PlayerRow(int faction)
        {
            var mark = new RelationMark();
            mark.Set(hud.RelationTo(faction), hud.ColorOf(faction));
            hud.Game.Players.TryGetValue(faction, out PlayerInfo p);
            string kind = faction == hud.Faction ? "You" : p.Controller == FactionController.Ai ? "AI" : p.Connected ? "" : "Away";
            return Ui.Box("clan__row").With(mark, Ui.Text(hud.NameOf(faction), "clan__player"), Ui.Text(kind, "clan__kind"));
        }

        private VisualElement MemberRow(ClanInfo clan, int faction, bool leads)
        {
            VisualElement row = PlayerRow(faction);
            if (faction == clan.Leader) { row.Add(Ui.Text("Leader", "tag")); return row; }
            if (!leads) { return row; }
            // A second click on the same button is the confirmation
            row.With(Twice("Make leader", "Hand over?", null, () => hud.Game.SendClan(ClanAction.Promote, faction)),
                Twice("Remove", "Remove?", "button--danger", () => hud.Game.SendClan(ClanAction.Kick, faction)));
            return row;
        }

        private static UiButton Twice(string text, string question, string sureClass, Action act)
        {
            UiButton button = UiButton.WithText(text, "clan__action");
            Label label = button.Q<Label>();
            bool sure = false;
            void Reset() { sure = false; label.text = text; button.On = false; if (sureClass != null) { button.RemoveFromClassList(sureClass); } }
            button.Clicked += c =>
            {
                if (c.Right) { return; }
                if (sure) { Reset(); act(); return; }
                sure = true;
                label.text = question;
                if (sureClass != null) { button.AddToClassList(sureClass); } else { button.On = true; }
            };
            button.RegisterCallback<PointerLeaveEvent>(_ => { if (sure) { Reset(); } });
            return button;
        }

        private VisualElement ClanRow(ClanInfo clan, string classes = null)
        {
            string about = clan.Members.Length + " of " + hud.Game.MaxClanSize;
            VisualElement row = Ui.Box("clan__row " + classes).With(
                Ui.Text(clan.Tag, "clan__chip"), Ui.Text(clan.Name, "clan__player"),
                Ui.Text("Led by " + hud.NameOf(clan.Leader), "clan__leader"),
                Ui.Text(about, "clan__size number"));
            row.pickingMode = PickingMode.Position;
            row.Tip(t =>
            {
                t.Title = clan.Name;
                var names = new List<string>();
                foreach (int f in clan.Members) { names.Add(hud.NameOf(f)); }
                t.Body = string.Join(", ", names) + (clan.Open ? ". Open to everyone." : ". The leader decides who joins.");
            });
            return row;
        }
    }
}
