using System;

namespace PokerDungeon.Domain.Cards
{
    public readonly struct CardData
    {
        public CardData(string cardId, CardRank rank, CardSuit suit)
        {
            if (string.IsNullOrWhiteSpace(cardId))
            {
                throw new ArgumentException("A card ID is required.", nameof(cardId));
            }

            if ((int)rank < (int)CardRank.Ace || (int)rank > (int)CardRank.King)
            {
                throw new ArgumentOutOfRangeException(nameof(rank), rank, "Unknown card rank.");
            }

            if ((int)suit < (int)CardSuit.Spades || (int)suit > (int)CardSuit.Clubs)
            {
                throw new ArgumentOutOfRangeException(nameof(suit), suit, "Unknown card suit.");
            }

            CardId = cardId;
            Rank = rank;
            Suit = suit;
        }

        public string CardId { get; }
        public CardRank Rank { get; }
        public CardSuit Suit { get; }
    }
}
