using System;
using System.Collections.Generic;

namespace PokerDungeon.Domain.Cards
{
    public sealed class WeightedCardPool
    {
        private readonly (CardData Card, int UpperBound)[] _entries;

        public WeightedCardPool(CardCatalog catalog, IReadOnlyList<CardPoolEntry> entries)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            if (entries.Count == 0)
            {
                throw new ArgumentException("A weighted card pool cannot be empty.", nameof(entries));
            }

            _entries = new (CardData Card, int UpperBound)[entries.Count];
            var cardIds = new HashSet<string>(StringComparer.Ordinal);
            var totalWeight = 0;
            for (var index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                var card = catalog.GetCard(entry.CardId);
                if (!cardIds.Add(card.CardId))
                {
                    throw new ArgumentException($"Duplicate candidate '{card.CardId}'.", nameof(entries));
                }

                if (entry.Weight < 0 || entry.Weight > int.MaxValue - totalWeight)
                {
                    throw new ArgumentException($"Invalid weight '{entry.Weight}' for candidate '{card.CardId}'.", nameof(entries));
                }

                totalWeight += entry.Weight;
                _entries[index] = (card, totalWeight);
            }

            if (totalWeight == 0)
            {
                throw new ArgumentException("A weighted card pool must have at least one positive weight.", nameof(entries));
            }

            TotalWeight = totalWeight;
        }

        public int TotalWeight { get; }

        internal CardData Select(int roll)
        {
            if (roll < 0 || roll >= TotalWeight)
            {
                throw new ArgumentOutOfRangeException(nameof(roll), roll, "The roll is outside the card pool.");
            }

            foreach (var entry in _entries)
            {
                if (roll < entry.UpperBound)
                {
                    return entry.Card;
                }
            }

            throw new InvalidOperationException("The roll did not match a validated card pool entry.");
        }
    }
}
