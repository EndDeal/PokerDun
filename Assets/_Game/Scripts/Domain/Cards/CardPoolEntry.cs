namespace PokerDungeon.Domain.Cards
{
    public readonly struct CardPoolEntry
    {
        public CardPoolEntry(string cardId, int weight)
        {
            CardId = cardId;
            Weight = weight;
        }

        public string CardId { get; }
        public int Weight { get; }
    }
}
