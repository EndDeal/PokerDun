using PokerDungeon.Domain.Cards;

namespace PokerDungeon.Infrastructure.Random
{
    public sealed class SeededRandomSource : IRandomSource
    {
        private readonly System.Random _random;

        public SeededRandomSource(int seed)
        {
            _random = new System.Random(seed);
        }

        public int NextInt(int exclusiveUpperBound)
        {
            if (exclusiveUpperBound <= 0)
            {
                throw new System.ArgumentOutOfRangeException(nameof(exclusiveUpperBound));
            }

            return _random.Next(exclusiveUpperBound);
        }
    }
}
