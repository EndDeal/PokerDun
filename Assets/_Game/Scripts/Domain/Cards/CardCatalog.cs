using System;
using System.Collections.Generic;

namespace PokerDungeon.Domain.Cards
{
    public sealed class CardCatalog
    {
        private const int StandardCardCount = 52;

        private readonly Dictionary<string, CardData> _cards = new Dictionary<string, CardData>(StringComparer.Ordinal);

        public CardCatalog(IEnumerable<CardData> cards)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            var faces = new HashSet<(CardRank Rank, CardSuit Suit)>();
            var ordered = new List<CardData>(StandardCardCount);
            foreach (var card in cards)
            {
                if (card.CardId == null)
                {
                    throw new ArgumentException("The catalog contains an uninitialized card.", nameof(cards));
                }

                if (!_cards.TryAdd(card.CardId, card))
                {
                    throw new ArgumentException($"Duplicate card ID '{card.CardId}'.", nameof(cards));
                }

                if (!faces.Add((card.Rank, card.Suit)))
                {
                    throw new ArgumentException($"Duplicate rank and suit on card '{card.CardId}'.", nameof(cards));
                }
                ordered.Add(card);
            }

            if (_cards.Count != StandardCardCount)
            {
                throw new ArgumentException($"The card catalog must contain {StandardCardCount} distinct cards.", nameof(cards));
            }
            Cards = ordered.AsReadOnly();
        }

        public int Count => _cards.Count;
        public IReadOnlyList<CardData> Cards { get; }

        public CardData GetCard(string cardId)
        {
            if (cardId == null || !_cards.TryGetValue(cardId, out var card))
            {
                throw new ArgumentException($"Unknown card ID '{cardId}'.", nameof(cardId));
            }

            return card;
        }
    }
}
