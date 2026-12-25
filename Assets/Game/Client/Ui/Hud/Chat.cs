using System;
using System.Collections.Generic;
using Rts.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>
    /// Messages above the minimap. While closed, only recent ones show and then fade; Enter opens the full
    /// history and the input. Everything other players write is shown as plain text.
    /// </summary>
    internal sealed class ChatPanel : VisualElement
    {
        private const int MaxLines = 120, RecentLines = 5;
        private const float RecentSeconds = 9f, FadeSeconds = 1f;

        private sealed class Line : VisualElement
        {
            public readonly Label Channel = Ui.Text("", "chat__channel"), From = Ui.Text("", "chat__from"), Body = Ui.Text("", "chat__text");
            public readonly VisualElement Names;
            public float At;
            public string Clock = "";
            public int Sender;
            public bool Faded;

            public Line()
            {
                AddToClassList("chat__line");
                Names = Ui.Box("chat__names").With(Channel, From);
                this.With(Names, Body);
            }
        }

        private readonly HudState hud;
        private readonly ScrollView list;
        private readonly VisualElement bar;
        private readonly UiInput input;
        private readonly UiButton channelButton, moreButton, hint;
        private readonly Label channelName, moreText, unreadText;
        private readonly List<Line> lines = new List<Line>();
        private readonly Queue<int> whispers = new Queue<int>();
        private readonly List<int> others = new List<int>();
        private ChatChannel channel = ChatChannel.All;
        private int recipient, unread, below;
        private bool open, following = true;
        private int openedFrame = -9, closedFrame = -9;

        public ChatPanel(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("chat");
            pickingMode = PickingMode.Ignore;

            list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("chat__list");
            list.verticalScroller.valueChanged += _ => { if (AtEnd()) { following = true; below = 0; ShowBelow(); } };
            // Only the player can leave the end of the list; a new line that has no height yet doesn't count
            list.RegisterCallback<WheelEvent>(_ => list.schedule.Execute(() => following = AtEnd()), TrickleDown.TrickleDown);
            list.verticalScroller.RegisterCallback<PointerCaptureOutEvent>(_ => following = AtEnd(), TrickleDown.TrickleDown);

            moreText = Ui.Text("", "chat__moretext");
            moreButton = new UiButton("chat__more", _ => ScrollToEnd()).With(new IconView(Icon.ChevronDown), moreText);

            channelName = Ui.Text("", "chat__target");
            channelButton = new UiButton("chat__switch", c => { if (c.Right && channel == ChatChannel.Private) { NextRecipient(1); } else { NextChannel(); } }).With(channelName);
            channelButton.Tip(t =>
            {
                t.Title = channel == ChatChannel.All ? "Everyone reads this" : channel == ChatChannel.Team ? "Only your clan reads this" : "Only " + hud.NameOf(recipient) + " reads this";
                t.Key = "Tab";
                t.Body = channel == ChatChannel.Private ? "Arrow up and down pick another player." : "Click or press Tab to switch.";
            });
            input = new UiInput("", ProtocolInfo.MaxChatLength, "Message", "chat__input");
            input.Submitted += _ => { if (Time.frameCount - openedFrame > 1) { Send(); } };
            input.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            bar = new VisualElement().AddClasses("chat__bar").With(channelButton, input);

            unreadText = Ui.Text("", "chat__unread number");
            hint = new UiButton("chat__hint", _ => Open()).With(new IconView(Icon.Chat), Ui.Text("Enter", "key"), unreadText);
            hint.Tip("Chat", "Open the messages and write one.", "Enter");

            this.With(list, moreButton, bar, hint);
            ShowOpen();
            hud.Game.ChatArrived += OnMessage;
        }

        public void Dispose() => hud.Game.ChatArrived -= OnMessage;

        public bool IsOpen => open;

        /// <summary>
        /// Still true just after the chat closed, so its Enter or Esc does nothing else. One frame more, because panels
        /// and the keyboard can hear about the same key a frame apart.
        /// </summary>
        public bool IsTyping => open || Time.frameCount - closedFrame <= 1;

        public void Open()
        {
            if (open || hud.Faction == 0) { return; }
            open = true;
            if (channel == ChatChannel.Team && hud.Game.MyClan == null) { channel = ChatChannel.All; }
            openedFrame = Time.frameCount;
            unread = 0;
            ShowOpen();
            input.SetValueWithoutNotify("");
            // The field has to be laid out before it can take the focus
            schedule.Execute(() => { if (open) { input.Focus(); ScrollToEnd(); } });
        }

        public void Close()
        {
            if (!open) { return; }
            open = false;
            closedFrame = Time.frameCount;
            input.Blur();
            below = 0;
            ShowOpen();
            ScrollToEnd();
        }

        /// <summary>Opens the chat with one player as the reader.</summary>
        public void Whisper(int faction)
        {
            if (faction == 0 || faction == hud.Faction) { return; }
            channel = ChatChannel.Private;
            recipient = faction;
            ShowChannel();
            Open();
        }

        private void ShowOpen()
        {
            EnableInClassList("chat--open", open);
            list.verticalScrollerVisibility = open ? ScrollerVisibility.Auto : ScrollerVisibility.Hidden;
            list.pickingMode = open ? PickingMode.Position : PickingMode.Ignore;
            list.contentViewport.pickingMode = list.pickingMode;
            list.contentContainer.pickingMode = list.pickingMode;
            bar.Show(open);
            hint.Show(!open && hud.Faction != 0);
            ShowChannel();
            ShowBelow();
            ShowUnread();
            foreach (Line line in lines) { line.Faded = false; line.style.opacity = 1f; line.pickingMode = list.pickingMode; }
            Refresh(true);
        }

        private void ShowUnread()
        {
            unreadText.Show(unread > 0);
            if (unread > 0) { hud.Text.Clear().Add(unread > 99 ? 99 : unread).Add(unread > 99 ? "+" : "").To(unreadText); }
        }

        private void ShowBelow()
        {
            moreButton.Show(open && below > 0);
            if (below > 0) { moreText.text = below + " new " + Words.Plural(below, "message"); }
        }

        private void ShowChannel()
        {
            bool personal = channel == ChatChannel.Private;
            channelName.text = personal ? "To " + hud.NameOf(recipient) : Words.Name(channel);
            channelName.style.color = personal ? new StyleColor(hud.TextColorOf(recipient)) : new StyleColor(StyleKeyword.Null);
            channelButton.EnableInClassList("chat__switch--team", channel == ChatChannel.Team);
        }

        private void NextChannel()
        {
            channel = channel == ChatChannel.All && hud.Game.MyClan != null ? ChatChannel.Team : channel != ChatChannel.Private ? ChatChannel.Private : ChatChannel.All;
            if (channel == ChatChannel.Private)
            {
                CollectOthers();
                if (others.Count == 0) { channel = ChatChannel.All; }
                else if (!others.Contains(recipient)) { recipient = others[0]; }
            }
            ShowChannel();
            input.Focus();
        }

        // People first: talking to an AI is rarely the point
        private void CollectOthers()
        {
            others.Clear();
            foreach (KeyValuePair<int, PlayerInfo> p in hud.Game.Players) { if (p.Key != hud.Faction && p.Value.Connected) { others.Add(p.Key); } }
            foreach (KeyValuePair<int, PlayerInfo> p in hud.Game.Players) { if (p.Key != hud.Faction && !p.Value.Connected) { others.Add(p.Key); } }
        }

        private void NextRecipient(int step)
        {
            CollectOthers();
            if (others.Count == 0) { return; }
            int at = others.IndexOf(recipient);
            recipient = others[((at < 0 ? 0 : at + step) + others.Count) % others.Count];
            ShowChannel();
        }

        private void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Tab || e.character == '\t')
            {
                if (e.keyCode == KeyCode.Tab) { NextChannel(); }
                e.StopImmediatePropagation();
                focusController?.IgnoreEvent(e);
            }
            else if (channel == ChatChannel.Private && (e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.DownArrow))
            {
                NextRecipient(e.keyCode == KeyCode.UpArrow ? -1 : 1);
                e.StopImmediatePropagation();
            }
        }

        private void Send()
        {
            string text = input.value.Trim();
            if (text.Length > 0)
            {
                hud.Game.SendChat(channel, text, channel == ChatChannel.Private ? recipient : 0);
                if (channel == ChatChannel.Private) { whispers.Enqueue(recipient); }
            }
            Close();
        }

        private void OnMessage(ChatMessage message)
        {
            Line line = lines.Count < MaxLines ? new Line() : lines[0];
            if (lines.Count == MaxLines) { lines.RemoveAt(0); line.RemoveFromHierarchy(); }
            else
            {
                line.Tip(t => { t.Title = line.Clock; });
                line.RegisterCallback<PointerDownEvent>(e => { if (open && e.button == 0 && line.Sender != 0 && e.target == line) { Whisper(line.Sender); } });
            }

            bool own = message.From == hud.Faction, system = message.Channel == ChatChannel.System || message.From == 0;
            line.At = Time.unscaledTime;
            line.Clock = hud.Text.Clear().Add("Sent at ").AddClock((int)hud.MatchSeconds).Add(" match time, ").ToString() + DateTime.Now.ToString("HH:mm");
            line.Sender = system || own ? 0 : message.From;
            line.Faded = false;
            line.style.opacity = 1f;
            line.pickingMode = list.pickingMode;
            line.EnableInClassList("chat__line--system", system);

            string tag = message.Channel == ChatChannel.Team ? "Clan" : message.Channel == ChatChannel.Private ? "Private" : "";
            line.Channel.text = tag;
            line.Channel.Show(tag.Length > 0 && !system);
            line.Channel.EnableInClassList("chat__channel--team", message.Channel == ChatChannel.Team);
            string name = system ? "" : hud.TaggedNameOf(message.From);
            // The server echoes own private messages without the reader, so remember who that was
            if (own && message.Channel == ChatChannel.Private && whispers.Count > 0) { name = "You to " + hud.NameOf(whispers.Dequeue()); }
            line.From.text = name;
            line.Names.Show(!system);
            line.From.style.color = hud.TextColorOf(message.From);
            line.Body.text = message.Text;

            bool follow = !open || following;
            lines.Add(line);
            list.Add(line);
            if (follow || own) { ScrollToEnd(); } else { below++; ShowBelow(); }
            if (!open && !own && !system) { unread++; ShowUnread(); }
            Refresh(true);
            if (!own && !system) { UiSounds.Play(message.Channel == ChatChannel.All ? UiSound.ChatMessage : UiSound.ChatNotify); }
        }

        private bool AtEnd() => list.verticalScroller.highValue - list.verticalScroller.value < 12f || float.IsNaN(list.verticalScroller.highValue);

        private void ScrollToEnd()
        {
            following = true;
            // Layout has to settle first: the new line has no height yet
            list.schedule.Execute(() => list.scrollOffset = new Vector2(0f, float.MaxValue)).StartingIn(30);
        }

        /// <summary>Fades old lines while the chat is closed. Touches only lines whose state changes.</summary>
        public void Refresh(bool all = false)
        {
            if (open) { if (all) { foreach (Line line in lines) { line.Show(true); } } return; }
            float now = Time.unscaledTime;
            int first = Mathf.Max(0, lines.Count - RecentLines);
            for (int i = all ? 0 : Mathf.Max(0, first - 1); i < lines.Count; i++)
            {
                Line line = lines[i];
                if (line.Faded && !all) { continue; }
                float left = line.At + RecentSeconds - now;
                line.Faded = left <= 0f || i < first;
                line.Show(!line.Faded);
                if (!line.Faded && left < FadeSeconds) { line.style.opacity = left / FadeSeconds; }
            }
        }
    }
}
