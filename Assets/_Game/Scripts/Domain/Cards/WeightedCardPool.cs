using System;
using System.Collections.Generic;

namespace PokerDungeon.Domain.Cards
{
    public sealed class WeightedCardPool
    {
        private readonly (CardData Card, int Weight, int UpperBound)[] _entries;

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

            _entries = new (CardData Card, int Weight, int UpperBound)[entries.Count];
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
                _entries[index] = (card, entry.Weight, totalWeight);
            }

            if (totalWeight == 0)
            {
                throw new ArgumentException("A weighted card pool must have at least one positive weight.", nameof(entries));
            }

            TotalWeight = totalWeight;
        }

        public int TotalWeight { get; }

        public IEnumerable<CardPoolEntry> GetEntries()
        {
            foreach (var entry in _entries)
            {
                yield return new CardPoolEntry(entry.Card.CardId, entry.Weight);
            }
        }

        public IEnumerable<CardData> GetPositiveCandidates()
        {
            foreach (var entry in _entries)
            {
                if (entry.Weight > 0)
                {
                    yield return entry.Card;
                }
            }
        }

        internal int GetAvailableWeight(ISet<string> excludedCardIds)
        {
            var total = 0;
            foreach (var entry in _entries)
            {
                if (!excludedCardIds.Contains(entry.Card.CardId))
                {
                    total += entry.Weight;
                }
            }
            return total;
        }

        internal CardData SelectAvailable(int roll, ISet<string> excludedCardIds)
        {
            foreach (var entry in _entries)
            {
                if (excludedCardIds.Contains(entry.Card.CardId))
                {
                    continue;
                }
                if (roll < entry.Weight)
                {
                    return entry.Card;
                }
                roll -= entry.Weight;
            }
            throw new ArgumentOutOfRangeException(nameof(roll), "The roll is outside the available card pool.");
        }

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
