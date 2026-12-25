using System;
using System.Collections.Generic;
using System.Linq;
using Rts.Ai;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using EntityId = Rts.Sim.EntityId;

namespace Rts.Client.Ui.Editor
{
    /// <summary>
    /// A real match in this process: a server, AI opponents and one client connected through memory. The player's
    /// own faction is also played by an AI, so there is something to look at.
    /// </summary>
    internal sealed class PreviewMatch : IGameContext
    {
        private static readonly Color[] Colors =
        {
            new Color(0.62f, 0.66f, 0.70f), new Color(0.31f, 0.60f, 0.93f), new Color(0.88f, 0.34f, 0.29f), new Color(0.93f, 0.66f, 0.24f),
            new Color(0.36f, 0.74f, 0.48f), new Color(0.65f, 0.46f, 0.88f), new Color(0.28f, 0.75f, 0.75f), new Color(0.90f, 0.50f, 0.70f), new Color(0.76f, 0.79f, 0.36f)
        };

        private readonly List<(bool ToServer, byte[] Data)> wire = new List<(bool, byte[])>();
        private readonly CommanderBrain autopilot;
        private readonly byte[] fogCells;
        private readonly Texture2D fog;
        private float clock;

        public readonly ServerGame Server;
        public World World => Server.World;
        public bool Autopilot = true;
        public bool Left;

        public PreviewMatch(ulong seed, int factions, int bases, string player, RtsCamera camera, bool allied = false)
        {
            var config = new WorldConfig { Seed = seed, FactionCount = factions, MaxFactions = factions };
            config.MapSettings.BaseCount = bases;
            Data = config.Data;
            Server = new ServerGame(new World(config), (_, data, delivery) => wire.Add((false, data.ToArray())));
            for (int f = 2; f <= factions; f++) { Server.SetBrain(f, new CommanderBrain((Difficulty)(f % 4), Personality.Create(seed, f), seed + (ulong)f)); }
            autopilot = new CommanderBrain(Difficulty.Brutal, Personality.Create(seed, 1), seed);
            if (allied) { World.SetAlliance(1, 1); World.SetAlliance(3, 1); }

            Game = new ClientGame((data, delivery) => wire.Add((true, data.ToArray())));
            Units = new UnitTracker(Game);
            Selection = new Selection();
            Camera = camera;
            Server.OnConnected(1);
            Game.SendHello(player, "preview-token");
            Deliver();
            camera.SetMapHalfSize(Game.MapHalfSize);
            fogCells = new byte[World.FogWidth * World.FogWidth];
            fog = new Texture2D(World.FogWidth, World.FogWidth, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
        }

        public ClientGame Game { get; }
        public GameData Data { get; }
        public UnitTracker Units { get; }
        public RtsCamera Camera { get; }
        public Selection Selection { get; }
        public OrderMode PendingOrder { get; set; }
        public Texture FogTexture => fog;
        public bool CanPause => true;
        public bool Paused { get; set; }

        public Color ColorOf(int faction) => Colors[faction % Colors.Length];
        public string NameOf(int faction) => Game.Players.TryGetValue(faction, out PlayerInfo p) ? p.Name : "";
        public void Send(in Command command) { Game.SendCommand(command); }
        public void StopSelected() => Send(Command.Stop(Ids(), Selection.Units.Count));
        public void HoldSelected() => Send(Command.HoldPosition(Ids(), Selection.Units.Count));
        public FogState FogAt(Vector3 position) => World.GetFog(Game.Faction, new Vec2(position.x, position.z));
        public void Leave() => Left = true;

        private EntityId[] Ids() => Selection.Units.Select(u => new EntityId(u)).ToArray();

        private void Deliver()
        {
            for (int i = 0; i < wire.Count; i++)
            {
                if (wire[i].ToServer) { Server.Receive(1, new ArraySegment<byte>(wire[i].Data)); }
                else { Game.Receive(new ArraySegment<byte>(wire[i].Data)); }
            }
            wire.Clear();
        }

        public void Tick(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (Autopilot) { autopilot.Think(World, 1); }
                Deliver();
                Server.Step();
                Deliver();
            }
        }

        public void Update(float dt)
        {
            if (!Paused)
            {
                clock += dt * World.TickRate;
                while (clock >= 1f) { clock -= 1f; Tick(1); }
            }
            Units.Update(Paused ? 0f : dt);
            Selection.Prune(id => World.TryGetUnit(World.ServerView, new EntityId(id), out _));
            World.CopyFog(Game.Faction, fogCells);
            var pixels = new Color32[fogCells.Length];
            for (int i = 0; i < pixels.Length; i++) { pixels[i] = new Color32((byte)(fogCells[i] == 2 ? 255 : 0), (byte)(fogCells[i] >= 1 ? 255 : 0), 0, 255); }
            fog.SetPixels32(pixels);
            fog.Apply(false);
        }

        // Helpers for staging a scene ----------------------------------------------------------

        public int BaseOf(int faction, int skip = 0)
        {
            for (int i = 0; i < Game.Bases.Length; i++)
            {
                World.TryGetBase(World.ServerView, i, out BaseInfo info);
                if (info.Owner == faction && skip-- == 0) { return i; }
            }
            return -1;
        }

        public uint[] Spawn(UnitType type, int faction, int count, Vec2 around)
        {
            var ids = new uint[count];
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.4f, r = 12f * Mathf.Sqrt(i + 1);
                ids[i] = World.SpawnUnit(type, faction, around + new Vec2(Mathf.Sin(angle) * r, Mathf.Cos(angle) * r)).Value;
            }
            return ids;
        }
    }
}
