using System;
using Rts.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>
    /// The interface of a running match. Add it to any object and call <see cref="Show"/>. Builds everything
    /// itself; the battle view only asks <see cref="IsPointerOverUi"/> and <see cref="IsTyping"/>.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        private const float SlowInterval = 0.1f;

        private UiRoot ui;
        private HudState hud;
        private TopBar top;
        private Minimap minimap;
        private CommandCard commands;
        private GroupTabs groups;
        private UnitCard unitCard;
        private BaseNames baseNames;
        private AfterCamera late;
        private FleetView fleet;
        private BasePanel basePanel;
        private VisualElement selection;
        private AlertStack alerts;
        private ChatPanel chat;
        private PlayerList players;
        private FirstSteps steps;
        private PauseMenu pause;
        private SettingsWindow settings;
        private HelpWindow help;
        private ResultScreen result;
        private ClanWindow clans;
        private Label notice, modeText;
        private VisualElement noticeBox, modeBox;
        private float nextSlow, noticeUntil;
        private bool selectionDirty, pausedByMenu, sawDefeat;
        private OrderMode shownMode;

        /// <summary>The interface wants a sound.</summary>
        public event Action<UiSound> SoundRequested;

        /// <summary>The pointer is on the interface, so clicks and the wheel are not for the map.</summary>
        public bool IsPointerOverUi => ui != null && ui.PointerOver();

        /// <summary>The player is writing, or a menu is open: letters are not hotkeys.</summary>
        public bool IsTyping => ui != null && (chat.IsTyping || AnyOverlayOpen);

        internal UiRoot Root => ui;
        private bool AnyOverlayOpen => pause.IsOpen || settings.IsOpen || help.IsOpen || result.IsOpen || clans.IsOpen;

        /// <summary>The game must be ready (welcome received), because the layout depends on the match.</summary>
        public void Show(IGameContext context)
        {
            Hide();
            hud = new HudState(context) { Notice = ShowNotice };
            ui = new UiRoot(gameObject, 10);
            UiSounds.Requested += OnSound;
            context.Selection.Changed += OnSelectionChanged;
            context.Game.EventArrived += OnEvent;
            Build();
            selectionDirty = true;
            sawDefeat = false;
            nextSlow = 0f;
            // Joined, or continued, a match that is already decided
            if (context.Game.Ended is SimEvent end) { OnEvent(end); }
        }

        public void Hide()
        {
            if (ui == null) { return; }
            UiSounds.Requested -= OnSound;
            hud.Context.Selection.Changed -= OnSelectionChanged;
            hud.Game.EventArrived -= OnEvent;
            if (pausedByMenu) { hud.Context.Paused = false; pausedByMenu = false; }
            if (hud.Context.Camera != null) { hud.Context.Camera.PointerOverUi = false; }
            minimap.Dispose();
            alerts.Dispose();
            chat.Dispose();
            players.Dispose();
            steps.Dispose();
            clans.Dispose();
            hud.Dispose();
            ui.Destroy();
            ui = null;
            hud = null;
        }

        private void OnDestroy() => Hide();
        private void OnSound(UiSound sound) => SoundRequested?.Invoke(sound);
        private void OnSelectionChanged() => selectionDirty = true;

        private void Build()
        {
            VisualElement root = ui.Root;
            root.AddToClassList("hud");
            // Below the panels, so menus that open from them can overlap everything else
            VisualElement popups = Ui.Box("popups");

            top = new TopBar(hud, OpenPause, () => help.Open(), TogglePlayers, ToggleClans);
            minimap = new Minimap(hud);
            chat = new ChatPanel(hud);
            groups = new GroupTabs(hud);
            unitCard = new UnitCard(hud);
            fleet = new FleetView(hud);
            basePanel = new BasePanel(hud, popups);
            selection = Ui.Panel("selection").With(unitCard, fleet, basePanel);
            commands = new CommandCard(hud);
            alerts = new AlertStack(hud, minimap.AddPing, () => clans.Open());
            players = new PlayerList(hud, faction => chat.Whisper(faction), TogglePlayers);

            steps = new FirstSteps(hud);

            notice = Ui.Text("", "notice__text");
            noticeBox = Ui.Box("notice").With(new IconView(Icon.Warning), notice);
            modeText = Ui.Text("", "notice__text");
            modeBox = Ui.Box("notice notice--mode").With(new IconView(Icon.Target), modeText);
            noticeBox.Show(false);
            modeBox.Show(false);

            pause = new PauseMenu(hud, ClosePause, () => settings.Open(), () => help.Open());
            settings = new SettingsWindow(() => settings.Close());
            help = new HelpWindow(() => help.Close());
            clans = new ClanWindow(hud, () => clans.Close());
            result = new ResultScreen(hud, () => result.Close());

            baseNames = new BaseNames(hud);
            late = late != null ? late : gameObject.AddComponent<AfterCamera>();
            late.Act = () => { if (ui != null) { baseNames.Refresh(); } };

            root.With(
                baseNames,
                top,
                Ui.Box("side side--left").With(steps),
                Ui.Box("side side--right").With(players, alerts),
                Ui.Box("bottom").With(
                    Ui.Box("bottom__left").With(chat, minimap),
                    Ui.Box("bottom__middle").With(modeBox, noticeBox, groups, selection),
                    Ui.Box("bottom__right").With(commands)),
                popups, clans, result, pause, settings, help);
            // Those who only watch want to see how everyone is doing
            if (hud.IsWatching) { TogglePlayers(); }
        }

        private void Update()
        {
            if (ui == null) { return; }
            ui.Rescale();
            HandleKeys();
            if (ui == null) { return; }

            bool over = IsPointerOverUi;
            if (hud.Context.Camera != null) { hud.Context.Camera.PointerOverUi = over; }

            minimap.Refresh();
            baseNames.Refresh();
            hud.Pictures.Refresh();
            commands.RefreshModes();
            ShowMode();
            float now = Time.unscaledTime;
            if (noticeUntil > 0f && now > noticeUntil) { noticeUntil = 0f; noticeBox.Show(false); }
            if (!selectionDirty && now < nextSlow) { return; }

            // Numbers don't change faster than the server sends them
            nextSlow = now + SlowInterval;
            selectionDirty = false;
            top.Refresh();
            RefreshSelection();
            commands.Refresh();
            groups.Refresh();
            alerts.Refresh();
            chat.Refresh();
            players.Refresh();
            clans.Refresh();
            steps.Refresh();
        }

        private void RefreshSelection()
        {
            Selection s = hud.Selection;
            bool one = s.BaseIndex < 0 && s.Units.Count == 1, many = s.Units.Count > 1, station = s.BaseIndex >= 0 && s.BaseIndex < hud.Bases.Length;
            selection.style.visibility = one || many || station ? Visibility.Visible : Visibility.Hidden;
            if (!station) { selection.RemoveFromClassList("selection--compact"); selection.RemoveFromClassList("selection--base"); selection.RemoveFromClassList("selection--home"); }
            selection.EnableInClassList("selection--ship", one);
            selection.EnableInClassList("selection--fleet", many);
            unitCard.Show(one);
            fleet.Show(many);
            basePanel.Show(station);
            if (one) { unitCard.Refresh(s.Units[0]); }
            if (many) { fleet.Refresh(); }
            if (station) { basePanel.Refresh(s.BaseIndex); } else { basePanel.ClosePicker(); }
        }

        private void ShowMode()
        {
            OrderMode mode = hud.Context.PendingOrder;
            if (mode == shownMode) { return; }
            shownMode = mode;
            modeBox.Show(mode != OrderMode.Default);
            switch (mode)
            {
                case OrderMode.Move: modeText.text = "Move"; break;
                case OrderMode.AttackMove: modeText.text = "Attack"; break;
                case OrderMode.Patrol: modeText.text = "Patrol"; break;
                case OrderMode.Capture: modeText.text = "Capture"; break;
                case OrderMode.Rally: modeText.text = "Rally point"; break;
                case OrderMode.Wormhole: modeText.text = "Wormhole"; break;
            }
        }

        private void ShowNotice(string text)
        {
            notice.text = text;
            noticeBox.EnableInClassList("notice--raised", basePanel.PickerOpen);
            noticeBox.Show(true);
            noticeUntil = Time.unscaledTime + 2.6f;
        }

        // Keys ---------------------------------------------------------------------------------

        private void HandleKeys()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) { return; }
            if (keys.escapeKey.wasPressedThisFrame) { Back(); return; }
            if (chat.IsTyping) { return; }
            if (keys.f1Key.wasPressedThisFrame) { if (help.IsOpen) { help.Close(); } else { help.Open(); } return; }
            if (keys.lKey.wasPressedThisFrame && !clans.IsWriting && (clans.IsOpen || !AnyOverlayOpen)) { ToggleClans(); return; }
            if (AnyOverlayOpen) { return; }
            if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) { chat.Open(); return; }
            if (keys.tabKey.wasPressedThisFrame && !keys.altKey.isPressed) { TogglePlayers(); }
            if (keys.spaceKey.wasPressedThisFrame) { alerts.JumpToLatest(); }
            commands.HandleKeys(keys);
            basePanel.HandleKeys(keys);
        }

        // Esc closes the innermost thing first and opens the menu when nothing is left
        private void Back()
        {
            if (chat.IsOpen) { chat.Close(); }
            else if (help.IsOpen) { help.Close(); }
            else if (settings.IsOpen) { settings.Close(); }
            else if (pause.IsOpen) { if (!pause.Back()) { ClosePause(); } }
            else if (clans.IsOpen) { clans.Close(); }
            else if (result.IsOpen) { result.Close(); }
            else if (hud.Context.PendingOrder != OrderMode.Default) { hud.Context.PendingOrder = OrderMode.Default; }
            else if (basePanel.PickerOpen) { basePanel.ClosePicker(); }
            else { OpenPause(); }
        }

        private void OpenPause()
        {
            if (pause.IsOpen) { return; }
            if (hud.Context.CanPause && !hud.Context.Paused) { hud.Context.Paused = true; pausedByMenu = true; }
            pause.Open();
        }

        private void ClosePause()
        {
            pause.Close();
            if (pausedByMenu) { hud.Context.Paused = false; pausedByMenu = false; }
        }

        private void ToggleClans()
        {
            if (clans.IsOpen) { clans.Close(); } else { clans.Open(); }
        }

        private void TogglePlayers()
        {
            players.SetOpen(!players.IsOpen);
            top.PlayersOpen = players.IsOpen;
        }

        private void OnEvent(SimEvent e)
        {
            if (e.Type == SimEventType.MatchEnded)
            {
                int me = hud.Faction;
                bool won = me > 0 && (e.Faction == me || (e.Faction > 0 && hud.Game.AreAllied(e.Faction, me)));
                ClosePause();
                clans.Close();
                result.Open(me == 0 ? MatchResult.Over : e.Faction == 0 ? MatchResult.Draw : won ? MatchResult.Victory : MatchResult.Defeat, e.Faction);
            }
            else if (e.Type == SimEventType.FactionEliminated && e.Faction == hud.Faction && hud.Faction > 0 && !sawDefeat)
            {
                sawDefeat = true;
                result.Open(MatchResult.Defeat, 0);
            }
        }

        // Previews and tests -------------------------------------------------------------------

        internal ChatPanel Chat => chat;
        internal AlertStack AlertCards => alerts;
        internal PauseMenu PauseScreen => pause;
        internal SettingsWindow SettingsScreen => settings;
        internal HelpWindow HelpScreen => help;
        internal ClanWindow ClanScreen => clans;
        internal void PressSlot(int slot) => basePanel.PressSlot(slot);
        internal void End(int winner, MatchResult how) => result.Open(how, winner);
        internal void PressMenu() => OpenPause();
        internal void PressPlayers() => TogglePlayers();
    }
}
