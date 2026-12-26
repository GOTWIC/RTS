using System.Collections.Generic;
using Rts.Protocol;
using Rts.Session;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>A unit as it should look right now.</summary>
    public struct UnitView
    {
        public uint Id;
        public int Type;
        public int Owner;
        public Vector3 Position;
        /// <summary>Degrees, clockwise from +Z.</summary>
        public float Yaw;
        /// <summary>Lean into turns, degrees.</summary>
        public float Bank;
        public Vector3 Velocity;
        public float Hp;
        /// <summary>1 right after a hit, then fades.</summary>
        public float Flash;
        public byte Flags;
        public byte Extra;
        /// <summary>How far its cloak covers it, 0 to 1. Only ever above 0 for ships of the player's own side.</summary>
        public float Cloak;
        public bool IsDisabled => UnitBits.IsDisabled(Flags);
        /// <summary>Seconds since it was first seen. Large for everything that was there from the start.</summary>
        public float Age;
    }

    /// <summary>
    /// Turns the 10 snapshots a second into smooth motion. Draws slightly in the past, so there are nearly always
    /// two snapshots to blend between; the clock speeds up or slows down a little to hold that distance.
    /// </summary>
    public sealed class UnitTracker
    {
        private struct Memory
        {
            public float Bank;
            public float Flash;
            public float Cloak;
            public float Hp;
            public int Seen;
            public float Age;
            public UnitView View;
        }

        // World units per second. The fastest ships do about a hundred
        private const float JumpSpeed = 400f;

        private readonly ClientGame game;
        private readonly List<UnitView> units = new List<UnitView>();
        private readonly Dictionary<uint, int> indexById = new Dictionary<uint, int>();
        private readonly Dictionary<uint, Memory> memory = new Dictionary<uint, Memory>();
        private readonly List<uint> forgotten = new List<uint>();
        private double renderTick;
        private bool started, hasDrawn;
        private int frame;

        /// <summary>How far behind the newest snapshot to draw, in simulation ticks.</summary>
        public float DelayTicks { get; set; } = 4.5f;

        public IReadOnlyList<UnitView> Units => units;
        public double RenderTick => renderTick;

        public UnitTracker(ClientGame game) { this.game = game; }

        public bool TryGet(uint id, out UnitView view)
        {
            if (indexById.TryGetValue(id, out int index)) { view = units[index]; return true; }
            view = default;
            return false;
        }

        /// <summary>Also finds a unit that was drawn until a moment ago, such as one that just died.</summary>
        public bool TryGetLast(uint id, out UnitView view)
        {
            bool known = memory.TryGetValue(id, out Memory last);
            view = last.View;
            return known;
        }

        public void Update(float deltaTime)
        {
            units.Clear();
            indexById.Clear();
            IReadOnlyList<ClientGame.Frame> frames = game.Frames;
            if (frames.Count == 0) { return; }

            Advance(frames[frames.Count - 1].Tick, deltaTime);

            // Newest frame that is not ahead of the drawn moment, and the one after it
            int from = 0;
            for (int i = frames.Count - 1; i > 0; i--)
            {
                if (frames[i].Tick <= renderTick) { from = i; break; }
            }
            ClientGame.Frame a = frames[from];
            ClientGame.Frame b = frames[Mathf.Min(from + 1, frames.Count - 1)];
            float span = b.Tick - (float)a.Tick;
            float t = span > 0f ? Mathf.Clamp01((float)(renderTick - a.Tick) / span) : 1f;
            float seconds = span > 0f ? span / game.TickRate : 1f;

            Blend(a.Units, b.Units, t, seconds, deltaTime);
            Forget();
            hasDrawn |= units.Count > 0;
        }

        private void Advance(uint newest, float deltaTime)
        {
            double target = newest - DelayTicks;
            if (!started) { started = true; renderTick = target; return; }

            renderTick += deltaTime * game.TickRate;
            double error = target - renderTick;
            if (error > 30 || error < -30) { renderTick = target; return; }
            renderTick += error * Mathf.Clamp01(deltaTime * 1.5f);
            // Never past the newest snapshot: units would stop and jump
            if (renderTick > newest) { renderTick = newest; }
        }

        // Both lists are sorted by id
        private void Blend(List<EntityState> from, List<EntityState> to, float t, float seconds, float deltaTime)
        {
            frame++;
            int i = 0;
            for (int j = 0; j < to.Count; j++)
            {
                EntityState b = to[j];
                while (i < from.Count && from[i].Id < b.Id) { DrawLeaving(from[i++], t, seconds, deltaTime); }
                if (i < from.Count && from[i].Id == b.Id) { Draw(from[i++], b, t, seconds, deltaTime); }
                // Just came into view: wait until the drawn moment reaches it
                else if (t >= 1f) { Draw(b, b, t, seconds, deltaTime); }
            }
            while (i < from.Count) { DrawLeaving(from[i++], t, seconds, deltaTime); }
        }

        // Died or went out of sight between the two snapshots: it flies on until then instead of vanishing early
        private void DrawLeaving(in EntityState last, float t, float seconds, float deltaTime)
        {
            if (t >= 1f) { return; }
            Vector3 velocity = memory.TryGetValue(last.Id, out Memory m) ? m.View.Velocity : Vector3.zero;
            Draw(last, last, t, seconds, deltaTime);
            UnitView view = units[units.Count - 1];
            view.Velocity = velocity;
            view.Position += velocity * (t * seconds);
            units[units.Count - 1] = view;
            m = memory[view.Id];
            m.View = view;
            memory[view.Id] = m;
        }

        private void Draw(in EntityState a, in EntityState b, float t, float seconds, float deltaTime)
        {
            Quantizer q = game.Quantizer;
            var start = new Vector3(q.Position(a.X), 0f, q.Position(a.Z));
            var end = new Vector3(q.Position(b.X), 0f, q.Position(b.Z));
            float yawA = Quantizer.Angle(a.Heading) * Mathf.Rad2Deg;
            float turn = Mathf.DeltaAngle(yawA, Quantizer.Angle(b.Heading) * Mathf.Rad2Deg);
            // Nothing flies this fast: it went through a wormhole and is at one end or the other, never in between
            if ((end - start).sqrMagnitude > JumpSpeed * JumpSpeed * seconds * seconds)
            {
                if (t < 1f) { end = start; turn = 0f; } else { start = end; yawA += turn; turn = 0f; }
            }

            var view = new UnitView
            {
                Id = b.Id,
                Type = b.Kind,
                Owner = b.Owner,
                Position = Vector3.LerpUnclamped(start, end, t) + Vector3.up * UnitLayout.Height(b.Kind, b.Id),
                Yaw = yawA + turn * t,
                Velocity = (end - start) / seconds,
                Hp = Mathf.Lerp(Quantizer.Fraction(a.Hp), Quantizer.Fraction(b.Hp), t),
                Flags = b.Flags, Extra = b.Extra
            };

            bool known = memory.TryGetValue(b.Id, out Memory m);
            float cloak = UnitBits.IsCloaked(b.Flags) ? 1f : 0f;
            if (!known) { m.Hp = view.Hp; m.Age = hasDrawn ? 0f : 1000f; m.Cloak = cloak; }
            else { m.Age += deltaTime; }
            view.Age = m.Age;
            if (view.Hp < m.Hp - 0.002f) { m.Flash = 1f; }
            m.Hp = view.Hp;
            m.Flash = Mathf.Max(0f, m.Flash - deltaTime * 6f);
            float bankTarget = Mathf.Clamp(-turn / seconds * 0.16f, -28f, 28f);
            m.Bank = Mathf.Lerp(m.Bank, bankTarget, 1f - Mathf.Exp(-5f * deltaTime));
            m.Seen = frame;
            view.Bank = m.Bank;
            view.Flash = m.Flash;
            m.Cloak = Mathf.MoveTowards(m.Cloak, cloak, deltaTime * (cloak > 0f ? 0.8f : 3f));
            view.Cloak = m.Cloak;
            m.View = view;
            memory[b.Id] = m;

            indexById[view.Id] = units.Count;
            units.Add(view);
        }

        private void Forget()
        {
            if (frame % 64 != 0) { return; }
            forgotten.Clear();
            foreach (KeyValuePair<uint, Memory> pair in memory)
            {
                if (frame - pair.Value.Seen > 64) { forgotten.Add(pair.Key); }
            }
            foreach (uint id in forgotten) { memory.Remove(id); }
        }
    }
}
