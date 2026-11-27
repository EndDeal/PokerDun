namespace PokerDungeon.Domain.Poker
{
    // IDs and standard hand order are independent of balance multipliers.
    public enum PokerHand
    {
        HighCard = 0,
        OnePair = 1,
        TwoPair = 2,
        ThreeOfAKind = 3,
        Straight = 4,
        Flush = 5,
        FullHouse = 6,
        FourOfAKind = 7,
        StraightFlush = 8,
        RoyalFlush = 9,
        FiveOfAKind = 10,
        FlushHouse = 11,
        FlushFive = 12
    }
}
