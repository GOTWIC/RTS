namespace Rts.Sim
{
    /// <summary>
    /// Hands out array slots with generations. Freed slots are reused oldest first, so a generation takes as long
    /// as possible to wrap around and stale ids stay invalid.
    /// </summary>
    internal sealed class SlotPool
    {
        public readonly byte[] Alive;
        public readonly ushort[] Generation;
        /// <summary>Every used slot is below this.</summary>
        public int High;
        public int Count;

        private readonly EntityKind _kind;
        private readonly int[] _free; // Ring buffer
        private int _freeHead;
        private int _freeCount;

        public SlotPool(EntityKind kind, int capacity)
        {
            _kind = kind;
            Alive = new byte[capacity];
            Generation = new ushort[capacity];
            _free = new int[capacity];
        }

        public int Capacity => Alive.Length;

        /// <summary>Returns -1 when every slot is taken.</summary>
        public int Allocate()
        {
            int slot;
            if (_freeCount > 0)
            {
                slot = _free[_freeHead];
                _freeHead = _freeHead + 1 == _free.Length ? 0 : _freeHead + 1;
                _freeCount--;
            }
            else if (High < Alive.Length)
            {
                slot = High++;
                Generation[slot] = 1;
            }
            else
            {
                return -1;
            }
            Alive[slot] = 1;
            Count++;
            return slot;
        }

        public void Free(int slot)
        {
            Alive[slot] = 0;
            Generation[slot] = EntityId.NextGeneration(Generation[slot]);
            int tail = _freeHead + _freeCount;
            _free[tail >= _free.Length ? tail - _free.Length : tail] = slot;
            _freeCount++;
            Count--;
        }

        public EntityId IdOf(int slot) => new EntityId(_kind, slot, Generation[slot]);

        /// <summary>Slot of a living entity, or -1 for anything else, including garbage ids.</summary>
        public int Resolve(EntityId id)
        {
            int slot = id.Index;
            return id.Kind == _kind && slot < High && Alive[slot] != 0 && Generation[slot] == id.Generation ? slot : -1;
        }

        public void Sync(StateStream s)
        {
            s.Sync(ref High);
            s.Check(High >= 0);
            // A larger world was saved than this config has room for.
            if (High > Capacity) throw new StateFormatException(LoadError.IncompatibleConfig);
            s.Sync(Alive, High);
            s.Sync(Generation, High);
            s.SyncRange(ref _freeCount, 0, High);

            if (s.IsWriting)
            {
                // Written from the head, so equal pools give equal bytes wherever the ring happens to start.
                for (int k = 0; k < _freeCount; k++) s.Sync(ref _free[(_freeHead + k) % _free.Length]);
                return;
            }

            _freeHead = 0;
            Count = 0;
            for (int i = 0; i < High; i++)
            {
                s.Check(Alive[i] <= 1 && Generation[i] >= 1 && Generation[i] <= EntityId.MaxGeneration);
                Count += Alive[i];
            }
            s.Check(Count + _freeCount == High);
            var seen = new bool[High];
            for (int k = 0; k < _freeCount; k++)
            {
                s.SyncRange(ref _free[k], 0, High - 1);
                s.Check(Alive[_free[k]] == 0 && !seen[_free[k]]);
                seen[_free[k]] = true;
            }
        }
    }
}
