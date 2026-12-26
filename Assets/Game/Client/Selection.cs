using System;
using System.Collections.Generic;
using Rts.Sim;

namespace Rts.Client
{
    /// <summary>What the player has selected: either own units or one base. Also holds the ten control groups.</summary>
    public sealed class Selection
    {
        private readonly List<uint> units = new List<uint>();
        private readonly HashSet<uint> lookup = new HashSet<uint>();
        private readonly List<uint>[] groups = new List<uint>[10];

        public IReadOnlyList<uint> Units => units;
        /// <summary>-1 when no base is selected.</summary>
        public int BaseIndex { get; private set; } = -1;
        public bool IsEmpty => units.Count == 0 && BaseIndex < 0;
        public event Action Changed;
        /// <summary>Goes up when the player selects something else, but not when ships are lost.</summary>
        public int Version { get; private set; }

        public Selection()
        {
            for (int i = 0; i < groups.Length; i++) { groups[i] = new List<uint>(); }
        }

        public bool Contains(uint unit) => lookup.Contains(unit);

        public void Set(IEnumerable<uint> ids, bool add = false)
        {
            if (!add) { units.Clear(); lookup.Clear(); }
            BaseIndex = -1;
            foreach (uint id in ids) { if (lookup.Add(id)) { units.Add(id); } }
            Version++;
            Changed?.Invoke();
        }

        public void Toggle(uint id)
        {
            BaseIndex = -1;
            if (lookup.Remove(id)) { units.Remove(id); } else { lookup.Add(id); units.Add(id); }
            Version++;
            Changed?.Invoke();
        }

        public void SelectBase(int index)
        {
            units.Clear();
            lookup.Clear();
            BaseIndex = index;
            Version++;
            Changed?.Invoke();
        }

        public void Clear() => Set(Array.Empty<uint>());

        /// <summary>Drops units that are gone.</summary>
        public void Prune(Func<uint, bool> exists)
        {
            foreach (List<uint> group in groups) { group.RemoveAll(id => !exists(id)); }
            if (units.RemoveAll(id => !exists(id)) == 0) { return; }
            lookup.Clear();
            foreach (uint id in units) { lookup.Add(id); }
            Changed?.Invoke();
        }

        /// <summary>A new unit goes where another one belongs: into its control groups, and into the selection if that is a group.</summary>
        public void Join(uint unit, uint other)
        {
            bool changed = false;
            foreach (List<uint> group in groups)
            {
                if (!group.Contains(other) || group.Contains(unit)) { continue; }
                group.Add(unit);
                changed = true;
            }
            if (units.Count > 1 && lookup.Contains(other) && lookup.Add(unit)) { units.Add(unit); changed = true; }
            if (changed) { Changed?.Invoke(); }
        }

        public int GroupSize(int group) => groups[group].Count;

        public void StoreGroup(int group) { groups[group].Clear(); groups[group].AddRange(units); Changed?.Invoke(); }

        public bool RecallGroup(int group)
        {
            if (groups[group].Count == 0) { return false; }
            Set(groups[group].ToArray());
            return true;
        }

        public int CopyTo(ref EntityId[] buffer)
        {
            if (buffer.Length < units.Count) { Array.Resize(ref buffer, units.Count * 2); }
            for (int i = 0; i < units.Count; i++) { buffer[i] = new EntityId(units[i]); }
            return units.Count;
        }
    }
}
