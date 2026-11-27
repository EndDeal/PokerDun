namespace PokerDungeon.Domain.Cards
{
    public interface ISnapshotRandomSource : IRandomSource
    {
        long State { get; set; }
    }
}
