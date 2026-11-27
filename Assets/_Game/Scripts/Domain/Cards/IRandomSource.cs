namespace PokerDungeon.Domain.Cards
{
    public interface IRandomSource
    {
        // Returns a value from zero (inclusive) to the supplied upper bound (exclusive).
        int NextInt(int exclusiveUpperBound);
    }
}
