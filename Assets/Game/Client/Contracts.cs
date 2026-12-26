using System;
using Rts.Session;
using Rts.Sim;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>What the next click on the map means.</summary>
    public enum OrderMode : byte { Default, Move, AttackMove, Patrol, Capture, Rally, Wormhole }

    /// <summary>Everything the in-match interface reads and controls. The match view implements it.</summary>
    public interface IGameContext
    {
        ClientGame Game { get; }
        GameData Data { get; }
        UnitTracker Units { get; }
        RtsCamera Camera { get; }
        Selection Selection { get; }
        /// <summary>Set by command buttons; the map click that follows uses it and resets it.</summary>
        OrderMode PendingOrder { get; set; }
        Color ColorOf(int faction);
        string NameOf(int faction);
        void Send(in Command command);
        void StopSelected();
        void HoldSelected();
        /// <summary>Seen now, seen before, or never.</summary>
        FogState FogAt(Vector3 position);
        /// <summary>Red = visible, green = explored, one texel per fog cell, map edge to map edge. For the minimap.</summary>
        Texture FogTexture { get; }
        /// <summary>Solo matches only.</summary>
        bool CanPause { get; }
        bool Paused { get; set; }
        void Leave();
    }

    public sealed class MatchOptions
    {
        public string PlayerName = "Commander";
        public int Opponents = 7;
        /// <summary>0 easy to 3 brutal, -1 mixed.</summary>
        public int Difficulty = 1;
        /// <summary>Number of bases on the map.</summary>
        public int Bases = 60;
        public MatchMode Mode = MatchMode.Domination;
        /// <summary>0 picks one at random.</summary>
        public ulong Seed;
        /// <summary>Only watch AIs play each other.</summary>
        public bool Spectate;
        /// <summary>Open the match to other players on this port. 0 for solo.</summary>
        public ushort Port;
    }

    /// <summary>What the main menu can start. The application root implements it.</summary>
    public interface IAppControl
    {
        void StartMatch(MatchOptions options);
        void Join(string address, ushort port, string playerName);
        bool HasSavedMatch { get; }
        void ContinueSavedMatch();
        void Quit();
        /// <summary>Connecting, refused, connection lost: text to show in the menu, or null.</summary>
        string Status { get; }
        event Action StatusChanged;
    }

    /// <summary>Settings the player can change, stored between sessions.</summary>
    public static class GameSettings
    {
        public static event Action Changed;
        public static float MasterVolume { get => Get("volume.master", 0.8f); set => Set("volume.master", value); }
        public static float MusicVolume { get => Get("volume.music", 0.6f); set => Set("volume.music", value); }
        public static float EffectsVolume { get => Get("volume.effects", 0.9f); set => Set("volume.effects", value); }
        public static float InterfaceVolume { get => Get("volume.interface", 0.8f); set => Set("volume.interface", value); }
        public static float CameraSpeed { get => Get("camera.speed", 1f); set => Set("camera.speed", value); }
        public static bool EdgeScroll { get => Get("camera.edge", 1f) > 0.5f; set => Set("camera.edge", value ? 1f : 0f); }
        public static float InterfaceScale { get => Get("interface.scale", 1f); set => Set("interface.scale", value); }
        public static bool ShowHealthBars { get => Get("view.bars", 0f) > 0.5f; set => Set("view.bars", value ? 1f : 0f); }
        public static int Quality { get => (int)Get("view.quality", 2f); set => Set("view.quality", value); }
        public static bool Fullscreen { get => Get("view.fullscreen", 1f) > 0.5f; set => Set("view.fullscreen", value ? 1f : 0f); }
        /// <summary>Show the list of first steps in a match. Turns itself off when all are done.</summary>
        public static bool FirstSteps { get => Get("help.steps", 1f) > 0.5f; set => Set("help.steps", value ? 1f : 0f); }
        /// <summary>Do computer players talk? 0 no, 1 prewritten lines, 2 with the language model if it is installed.</summary>
        public static int AiChat { get => (int)Get("chat.ai", 2f); set => Set("chat.ai", value); }
        public static string PlayerName { get => PlayerPrefs.GetString("rts.name", "Commander"); set { PlayerPrefs.SetString("rts.name", value); Changed?.Invoke(); } }

        private static float Get(string key, float fallback) => PlayerPrefs.GetFloat("rts." + key, fallback);
        private static void Set(string key, float value) { PlayerPrefs.SetFloat("rts." + key, value); Changed?.Invoke(); }
    }
}
