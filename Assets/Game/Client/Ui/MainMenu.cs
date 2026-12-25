using System;
using System.Globalization;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>
    /// Everything before a match: name, match setup, hosting, joining, settings, credits. Draws no background of
    /// its own beyond a shade for readability, so the scene behind it stays visible.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        /// <summary>Working title.</summary>
        public const string GameTitle = "RTS";
        public const ushort DefaultPort = 7777;

        internal enum Page { None, Solo, Host, Join, Watch, Settings, Credits }

        private UiRoot ui;
        private IAppControl app;
        private VisualElement stage, statusBox;
        private Label statusText;
        private UiInput playerName;
        private UiButton continueButton;
        private readonly UiButton[] entries = new UiButton[7];
        private Page page;
        private string joinAddress = "";

        /// <summary>The interface wants a sound.</summary>
        public event Action<UiSound> SoundRequested;

        public bool IsPointerOverUi => ui != null && ui.PointerOver();

        public void Show(IAppControl control)
        {
            Hide();
            app = control;
            ui = new UiRoot(gameObject, 20);
            UiSounds.Requested += OnSound;
            app.StatusChanged += ShowStatus;
            Build();
            Open(Page.None);
            ShowStatus();
        }

        public void Hide()
        {
            if (ui == null) { return; }
            UiSounds.Requested -= OnSound;
            app.StatusChanged -= ShowStatus;
            SaveName();
            ui.Destroy();
            ui = null;
            app = null;
        }

        private void OnDestroy() => Hide();
        private void OnSound(UiSound sound) => SoundRequested?.Invoke(sound);

        private void Update()
        {
            if (ui == null) { return; }
            ui.Rescale();
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame && page != Page.None) { Open(Page.None); }
        }

        private void Build()
        {
            ui.Root.AddToClassList("menuroot");
            playerName = new UiInput(GameSettings.PlayerName, ProtocolInfo.MaxNameLength, "Your name", "menuroot__name");
            playerName.RegisterCallback<FocusOutEvent>(_ => SaveName());
            playerName.Submitted += _ => { SaveName(); playerName.Blur(); };

            continueButton = Entry(Page.None, Icon.Resume, "Continue saved match", () => app.ContinueSavedMatch());
            continueButton.Show(app.HasSavedMatch);
            VisualElement list = Ui.Box("menuroot__list").With(
                continueButton,
                Entry(Page.Solo, Icon.Play, "Play against AIs"),
                Entry(Page.Host, Icon.Host, "Host an online match"),
                Entry(Page.Join, Icon.Join, "Join a match"),
                Entry(Page.Watch, Icon.Watch, "Watch AIs play"),
                Ui.Line("menuroot__line"),
                Entry(Page.Settings, Icon.Settings, "Settings"),
                Entry(Page.Credits, Icon.Credits, "Credits"),
                Entry(Page.None, Icon.Quit, "Quit", () => app.Quit()));

            statusText = Ui.Text("", "status__text");
            UiButton dismiss = UiButton.WithIcon(Icon.Close, "status__close", () => statusBox.Show(false));
            statusBox = Ui.Panel("status").With(new IconView(Icon.Info, "status__icon"), statusText, dismiss);

            stage = Ui.Box("menuroot__pages");
            ui.Root.With(
                Ui.Box("menuroot__shade"),
                Ui.Box("menuroot__left").With(
                    Ui.Text(GameTitle, "menuroot__title"),
                    Ui.Text("Take the map, one base at a time", "menuroot__tagline"),
                    Ui.Text("Player name", "field__name"), playerName, list),
                Ui.Box("menuroot__stage").With(stage, statusBox),
                Ui.Text("Version " + Application.version, "menuroot__version"));
        }

        private UiButton Entry(Page target, Icon icon, string text, Action act = null)
        {
            UiButton button = UiButton.WithText(text, "menuroot__entry", act ?? (() => Open(page == target ? Page.None : target)));
            button.Insert(0, new IconView(icon));
            if (target != Page.None) { entries[(int)target] = button; }
            return button;
        }

        private void SaveName()
        {
            string name = (playerName.value ?? "").Trim();
            if (name.Length == 0) { name = "Commander"; }
            if (name != GameSettings.PlayerName) { GameSettings.PlayerName = name; }
            playerName.SetValueWithoutNotify(name);
        }

        internal void Open(Page next)
        {
            page = next;
            for (int i = 0; i < entries.Length; i++) { if (entries[i] != null) { entries[i].On = i == (int)next; } }
            stage.Clear();
            if (next == Page.None) { return; }
            VisualElement window = Ui.Panel("window stagewindow");
            switch (next)
            {
                case Page.Solo: new MatchSetup(MatchSetup.Kind.Solo, Launch).AddTo(window); break;
                case Page.Host: new MatchSetup(MatchSetup.Kind.Host, Launch).AddTo(window); break;
                case Page.Watch: new MatchSetup(MatchSetup.Kind.Watch, Launch).AddTo(window); break;
                case Page.Join: BuildJoin(window); break;
                case Page.Settings:
                    window.AddToClassList("window--settings");
                    window.With(Title("Settings"), new SettingsView());
                    break;
                case Page.Credits: BuildCredits(window); break;
            }
            stage.Add(window);
            window.AddToClassList("stagewindow--entering");
            window.schedule.Execute(() => window.RemoveFromClassList("stagewindow--entering")).StartingIn(20);
        }

        private static VisualElement Title(string text) => Ui.Box("window__head").With(Ui.Text(text, "window__title"));

        private void Launch(MatchOptions options)
        {
            SaveName();
            options.PlayerName = GameSettings.PlayerName;
            app.StartMatch(options);
        }

        private void BuildJoin(VisualElement window)
        {
            string last = joinAddress.Length > 0 ? joinAddress : PlayerPrefs.GetString("rts.address", "");
            var address = new UiInput(last, 120, "Name or IP address", "input--wide");
            var port = new UiInput(PlayerPrefs.GetInt("rts.port", DefaultPort).ToString(CultureInfo.InvariantCulture), 5, "Port", "input--number");
            Label problem = Ui.Text("", "field__problem");
            problem.Show(false);

            void Go()
            {
                if (!TryParseAddress(address.value, port.value, out string host, out ushort number, out string why))
                {
                    problem.text = why;
                    problem.Show(true);
                    UiSounds.Play(UiSound.Error);
                    return;
                }
                problem.Show(false);
                joinAddress = host;
                PlayerPrefs.SetString("rts.address", host);
                PlayerPrefs.SetInt("rts.port", number);
                SaveName();
                app.Join(host, number, GameSettings.PlayerName);
            }

            address.Submitted += _ => Go();
            port.Submitted += _ => Go();
            VisualElement form = Ui.Box("form");
            SettingsView.Row(form, "Address", address);
            SettingsView.Row(form, "Port", port);
            window.With(Title("Join a match"), Ui.Text("On this network", "heading"), new ServerList(server =>
                {
                    SaveName();
                    app.Join(server.Address, server.Port, GameSettings.PlayerName);
                }),
                Ui.Text("Somewhere else", "heading"),
                Ui.Text("Ask the host for both. You can also paste them together, as address:port.", "form__about"),
                form, problem,
                Ui.Box("form__buttons").With(UiButton.WithText("Join", "button--primary form__start", Go)));
        }

        /// <summary>Accepts "host" with a separate port, or "host:port" in the first field.</summary>
        internal static bool TryParseAddress(string address, string portText, out string host, out ushort port, out string why)
        {
            host = (address ?? "").Trim();
            why = null;
            port = 0;
            string number = (portText ?? "").Trim();
            int colon = host.LastIndexOf(':');
            // More than one colon is an IPv6 address, which only has a port when it is in brackets
            if (colon > 0 && (host.IndexOf(':') == colon || host[colon - 1] == ']'))
            {
                number = host.Substring(colon + 1);
                host = host.Substring(0, colon);
            }
            host = host.Trim('[', ']');
            if (host.Length == 0) { why = "Enter the address of the host."; return false; }
            foreach (char c in host) { if (char.IsWhiteSpace(c) || c == '/') { why = "That doesn't look like an address."; return false; } }
            if (!ushort.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out port) || port == 0) { why = "The port is a number from 1 to 65535."; return false; }
            return true;
        }

        private static void BuildCredits(VisualElement window)
        {
            window.With(Title("Credits"));
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("credits");
            var text = Resources.Load<TextAsset>("Ui/Credits");
            foreach (string raw in (text != null ? text.text : "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) { continue; }
                scroll.Add(line[0] == '#' ? Ui.Text(line.TrimStart('#', ' '), "heading credits__heading") : Ui.Text(line, "credits__line"));
            }
            window.Add(scroll);
        }

        private void ShowStatus()
        {
            string status = app.Status;
            statusText.text = status ?? "";
            statusBox.Show(!string.IsNullOrEmpty(status));
            continueButton.Show(app.HasSavedMatch);
        }
    }

    /// <summary>The form for a new match, for all three ways to start one.</summary>
    internal sealed class MatchSetup
    {
        internal enum Kind { Solo, Host, Watch }

        private static readonly string[] Levels = { "Easy", "Normal", "Hard", "Brutal", "Mixed" };
        private static readonly string[] LevelNotes =
        {
            "Slow to decide and rarely attacks.", "A fair opponent for a first match.", "Counters your fleet and attacks on two fronts.",
            "Reacts at once and never wastes anything.", "Every opponent plays at a different level."
        };

        private readonly Kind kind;
        private readonly Action<MatchOptions> start;
        private readonly MatchOptions options = new MatchOptions();
        private readonly Label levelNote = Ui.Text("", "field__note"), modeNote = Ui.Text("", "field__note"), summary = Ui.Text("", "form__summary");
        private readonly Label problem = Ui.Text("", "field__problem");
        private readonly UiInput seed, port;
        private readonly UiSlider bases;

        public MatchSetup(Kind kind, Action<MatchOptions> start)
        {
            this.kind = kind;
            this.start = start;
            options.Spectate = kind == Kind.Watch;
            seed = new UiInput("", 19, "Random", "input--seed");
            port = new UiInput(MainMenu.DefaultPort.ToString(CultureInfo.InvariantCulture), 5, "Port", "input--number");
            bases = new UiSlider(20f, 200f, 5f, options.Bases, v => Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture), v => { options.Bases = Mathf.RoundToInt(v); Describe(); });
            problem.Show(false);
        }

        public void AddTo(VisualElement window)
        {
            VisualElement form = Ui.Box("form");
            string who = kind == Kind.Watch ? "AI players" : "AI opponents";
            SettingsView.Row(form, who, new UiSlider(kind == Kind.Host ? 0f : kind == Kind.Watch ? 2f : 1f, 31f, 1f, options.Opponents,
                v => Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture), v => { options.Opponents = Mathf.RoundToInt(v); Describe(); }));
            SettingsView.Row(form, "Difficulty", new UiChoice(Levels, options.Difficulty, i => { options.Difficulty = i == 4 ? -1 : i; Describe(); }));
            form.Add(levelNote);
            SettingsView.Row(form, "Bases on the map", bases);
            SettingsView.Row(form, "Goal", new UiChoice(new[] { Words.Name(MatchMode.LastStanding), Words.Name(MatchMode.Domination), Words.Name(MatchMode.Endless) }, (int)options.Mode, i => { options.Mode = (MatchMode)i; Describe(); }));
            form.Add(modeNote);
            SettingsView.Row(form, "Map number", seed);
            if (kind == Kind.Host) { SettingsView.Row(form, "Port", port); }

            seed.Tip("Map number", "The same number always makes the same map. Leave it empty for a new one.");
            string title = kind == Kind.Solo ? "Play against AIs" : kind == Kind.Host ? "Host an online match" : "Watch AIs play";
            window.With(Ui.Box("window__head").With(Ui.Text(title, "window__title")));
            if (kind == Kind.Host) { window.Add(Ui.Text("Others join with your address and this port. Your router must let the port through.", "form__about")); }
            window.With(form, problem,
                Ui.Box("form__buttons").With(summary, Ui.Box("grow"),
                    UiButton.WithText(kind == Kind.Solo ? "Start match" : kind == Kind.Host ? "Open match" : "Start watching", "button--primary form__start", Go)));
            Describe();
        }

        private void Describe()
        {
            levelNote.text = LevelNotes[options.Difficulty < 0 ? 4 : options.Difficulty];
            modeNote.text = Words.About(options.Mode);
            int players = options.Opponents + (kind == Kind.Watch ? 0 : 1);
            // Everyone needs somewhere to start and something to conquer
            int least = Mathf.CeilToInt(players * 2.5f / 5f) * 5;
            if (options.Bases < least) { options.Bases = least; bases.SetWithoutNotify(least); }
            summary.text = players + " " + Words.Plural(players, "player") + ", " + options.Bases + " bases";
        }

        private void Go()
        {
            string text = seed.value.Trim();
            ulong number = 0;
            string why = null;
            if (text.Length > 0 && !ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number)) { why = "The map number can only have digits."; }
            ushort portNumber = 0;
            if (kind == Kind.Host && (!ushort.TryParse(port.value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out portNumber) || portNumber == 0))
            {
                why = "The port is a number from 1 to 65535.";
            }
            problem.Show(why != null);
            if (why != null) { problem.text = why; UiSounds.Play(UiSound.Error); return; }
            options.Seed = number;
            options.Port = portNumber;
            start(options);
        }
    }
}
