using System;
using System.IO;
using System.Security.Cryptography;
using Rts.Net;
using Rts.Session;
using Rts.Sim;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>The root of the game: main menu, starting and leaving matches, saving, settings.</summary>
    public sealed partial class GameApp : MonoBehaviour, IAppControl
    {
        private const string TokenKey = "rts.token";

        private AudioDirector sound;
        private ServerHost host;
        private MatchView match;
        private string status;
        private bool connecting;

        public MatchView Match => match;
        public ServerHost Host => host;
        public AudioDirector Sound => sound;
        public string Status => status;
        public event Action StatusChanged;

        private static string SavePath => Path.Combine(Application.persistentDataPath, "match.save");
        public bool HasSavedMatch => File.Exists(SavePath) && File.Exists(SavePath + ".json");

        /// <summary>What a save can't tell by itself: how to build the world around it.</summary>
        [Serializable]
        private sealed class SavedOptions
        {
            public int Opponents, Difficulty, Bases, Mode;
            public string Seed;
        }

        private void Awake()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 1;
            // Other players must not wait while this window is in the background
            Application.runInBackground = true;
            sound = new GameObject("Audio").AddComponent<AudioDirector>();
            sound.transform.SetParent(transform, false);
            GameSettings.Changed += ApplySettings;
            ApplySettings();
        }

        private void Start() => ShowMenu();

        private void OnDestroy()
        {
            GameSettings.Changed -= ApplySettings;
            EndMatch();
        }

        private static void ApplySettings()
        {
            int quality = Mathf.Clamp(GameSettings.Quality, 0, QualitySettings.names.Length - 1);
            if (QualitySettings.GetQualityLevel() != quality) { QualitySettings.SetQualityLevel(quality, true); QualitySettings.vSyncCount = 1; }
            if (!Application.isEditor && Screen.fullScreen != GameSettings.Fullscreen)
            {
                Resolution native = Screen.currentResolution;
                if (GameSettings.Fullscreen) { Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow); }
                else { Screen.SetResolution(native.width * 3 / 4, native.height * 3 / 4, FullScreenMode.Windowed); }
            }
        }

        private void SetStatus(string text)
        {
            status = text;
            StatusChanged?.Invoke();
        }

        /// <summary>A secret of this installation, so a server recognises the player after a lost connection.</summary>
        private static string Token()
        {
            string token = PlayerPrefs.GetString(TokenKey, "");
            if (token.Length >= 32) { return token; }
            var bytes = new byte[24];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create()) { random.GetBytes(bytes); }
            token = Convert.ToBase64String(bytes);
            PlayerPrefs.SetString(TokenKey, token);
            PlayerPrefs.Save();
            return token;
        }

        // Matches --------------------------------------------------------------------------------

        public static HostOptions MakeHost(MatchOptions options)
        {
            ulong seed = options.Seed != 0 ? options.Seed : (ulong)UnityEngine.Random.Range(1, int.MaxValue);
            int bases = Mathf.Clamp(options.Bases, options.Opponents + 1, 400);
            int humans = options.Spectate ? 0 : 1;
            bool open = options.Port != 0;
            return new HostOptions
            {
                Port = options.Port,
                HumanSlots = humans,
                Difficulty = options.Difficulty,
                Session = new ServerGame.Settings { AllowSpectators = options.Spectate, AllowLateJoin = open, MaxConnections = open ? 64 : 2 },
                World = new WorldConfig
                {
                    Seed = seed,
                    FactionCount = options.Opponents + humans,
                    MaxFactions = options.Opponents + humans + (open ? 32 : 0),
                    MapHalfSize = Mathf.Max(700f, 2400f * Mathf.Sqrt(bases / 150f)),
                    MapSettings = new MapSettings { BaseCount = bases, AsteroidFields = Mathf.Max(4, bases / 4) },
                    Match = new MatchRules { Mode = options.Mode }
                }
            };
        }

        public void StartMatch(MatchOptions options)
        {
            EndMatch();
            HostOptions setup = MakeHost(options);
            if (!options.Spectate && options.Port == 0)
            {
                setup.SavePath = SavePath;
                var saved = new SavedOptions { Opponents = options.Opponents, Difficulty = options.Difficulty, Bases = options.Bases, Mode = (int)options.Mode, Seed = setup.World.Seed.ToString() };
                File.WriteAllText(SavePath + ".json", JsonUtility.ToJson(saved));
            }
            Launch(setup, null, options.PlayerName, options.Spectate);
        }

        public void ContinueSavedMatch()
        {
            EndMatch();
            try
            {
                var saved = JsonUtility.FromJson<SavedOptions>(File.ReadAllText(SavePath + ".json"));
                HostOptions setup = MakeHost(new MatchOptions
                {
                    Opponents = saved.Opponents, Difficulty = saved.Difficulty, Bases = saved.Bases, Mode = (MatchMode)saved.Mode, Seed = ulong.Parse(saved.Seed)
                });
                setup.SavePath = SavePath;
                Launch(setup, File.ReadAllBytes(SavePath), GameSettings.PlayerName, false);
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is FormatException || e is ArgumentException)
            {
                Debug.LogWarning("saved match: " + e.Message);
                ShowMenu();
                SetStatus("This saved match can't be read.");
            }
        }

        private void Launch(HostOptions setup, byte[] save, string playerName, bool spectate)
        {
            try { host = new ServerHost(setup, save, line => Debug.Log("[server] " + line)); }
            catch (System.Net.Sockets.SocketException)
            {
                ShowMenu();
                SetStatus($"Port {setup.Port} is already in use.");
                return;
            }
            Open(host.ConnectLocally(), playerName, spectate);
        }

        public void Join(string address, ushort port, string playerName)
        {
            EndMatch();
            SetStatus($"Connecting to {address}...");
            Open(new NetworkLink(address, port), playerName, false);
        }

        private void Open(ILink link, string playerName, bool spectate)
        {
            connecting = true;
            match = new GameObject("Match").AddComponent<MatchView>();
            match.transform.SetParent(transform, false);
            link.Disconnected += OnDisconnected;
            match.Started += OnStarted;
            match.LeaveRequested += ShowMenu;
            match.Begin(link, host, string.IsNullOrWhiteSpace(playerName) ? "Commander" : playerName, Token(), spectate, sound);
        }

        private void OnStarted()
        {
            connecting = false;
            SetStatus(null);
            HideMenu();
            ShowInterface();
            sound.SetMood(MusicMood.Match);
            sound.Play("AlertMatchStart");
        }

        private void OnDisconnected()
        {
            string reason = match == null ? null : match.Game.Refused != RefuseReason.None ? Describe(match.Game.Refused) : match.Link.Error;
            // Not from inside the callback: the link is still busy with it
            pending = () => { ShowMenu(); SetStatus(reason); };
        }

        private Action pending;

        private static string Describe(RefuseReason reason)
        {
            switch (reason)
            {
                case RefuseReason.WrongVersion: return "The server runs another version of the game.";
                case RefuseReason.ServerFull: return "The server is full.";
                case RefuseReason.NameTaken: return "Someone on the server already uses this name.";
                case RefuseReason.NoSpectators: return "This server does not allow spectators.";
                default: return "The server refused the connection.";
            }
        }

        private void Update()
        {
            Action action = pending;
            pending = null;
            action?.Invoke();
        }

        private void EndMatch()
        {
            connecting = false;
            HideInterface();
            if (match != null)
            {
                match.Link.Disconnected -= OnDisconnected;
                match.gameObject.SetActive(false);
                Destroy(match.gameObject);
                match = null;
            }
            // Saves on the way out
            host?.Dispose();
            host = null;
        }

        private void ShowMenu()
        {
            EndMatch();
            SetStatus(null);
            sound.SetMood(MusicMood.Menu);
            OpenMenu();
        }

        public void Quit()
        {
            EndMatch();
            Application.Quit();
        }

        // Filled in by GameApp.Interface.cs
        partial void OpenMenu();
        partial void HideMenu();
        partial void ShowInterface();
        partial void HideInterface();
    }
}
