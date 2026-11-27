using System;
using PokerDungeon.Domain.Cards;

namespace PokerDungeon.Infrastructure.Random
{
    public sealed class SnapshotRandomSource : ISnapshotRandomSource
    {
        private ulong _state;

        public SnapshotRandomSource(int seed) => _state = unchecked((uint)seed) + 0x9E3779B97F4A7C15UL;

        public long State
        {
            get => unchecked((long)_state);
            set => _state = unchecked((ulong)value);
        }

        public int NextInt(int exclusiveUpperBound)
        {
            if (exclusiveUpperBound <= 0) throw new ArgumentOutOfRangeException(nameof(exclusiveUpperBound));
            var range = (ulong)exclusiveUpperBound;
            var threshold = unchecked(0UL - range) % range;
            ulong value;
            do
            {
                value = _state = unchecked(_state + 0x9E3779B97F4A7C15UL);
                value = unchecked((value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL);
                value = unchecked((value ^ (value >> 27)) * 0x94D049BB133111EBUL);
                value ^= value >> 31;
            }
            while (value < threshold);
            return (int)(value % range);
        }
    }
}
