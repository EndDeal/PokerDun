using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Domain.Cards;

namespace PokerDungeon.Application.Growth
{
    internal sealed class CardReforge
    {
        private readonly CardCatalog _cards;
        private readonly IRandomSource _random;

        public CardReforge(CardCatalog cards, IRandomSource random)
        {
            _cards = cards;
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public IEnumerable<RoomInstance> FixedOptions(RoomInstance room, HashSet<string> excluded, bool suitOnly = false)
        {
            var original = _cards.GetCard(room.FixedCardId);
            var options = ShuffledCards(excluded);
            return options.Where(card => suitOnly ? card.Rank == original.Rank && card.Suit != original.Suit
                : IsFullChange(original, card)).Select(card => room.Reforge(card.CardId));
        }

        public RoomInstance WeightedOption(RoomInstance room, HashSet<string> excluded)
        {
            var entries = room.Pool.GetEntries().ToArray();
            var previousCards = entries.Select(entry => _cards.GetCard(entry.CardId)).ToArray();
            excluded.UnionWith(entries.Select(entry => entry.CardId));
            var available = ShuffledCards(excluded);
            if (available.Count < entries.Length)
            {
                return null;
            }

            var owners = Enumerable.Repeat(-1, available.Count).ToArray();
            for (var oldIndex = 0; oldIndex < previousCards.Length; oldIndex++)
            {
                if (!Match(oldIndex, previousCards, available, owners, new bool[available.Count]))
                {
                    return null;
                }
            }

            var next = new CardPoolEntry[entries.Length];
            for (var index = 0; index < owners.Length; index++)
            {
                var owner = owners[index];
                if (owner >= 0)
                {
                    next[owner] = new CardPoolEntry(available[index].CardId, entries[owner].Weight);
                }
            }
            return room.Reforge(new WeightedCardPool(_cards, next));
        }

        private List<CardData> ShuffledCards(HashSet<string> excluded)
        {
            var cards = _cards.Cards.Where(card => !excluded.Contains(card.CardId)).ToList();
            for (var index = cards.Count - 1; index > 0; index--)
            {
                var other = _random.NextInt(index + 1);
                (cards[index], cards[other]) = (cards[other], cards[index]);
            }
            return cards;
        }

        private static bool IsFullChange(CardData original, CardData replacement)
            => original.Rank != replacement.Rank && original.Suit != replacement.Suit;

        private static bool Match(int oldIndex, IReadOnlyList<CardData> originals, IReadOnlyList<CardData> available,
            int[] owners, bool[] visited)
        {
            for (var index = 0; index < available.Count; index++)
            {
                if (visited[index] || !IsFullChange(originals[oldIndex], available[index]))
                {
                    continue;
                }
                visited[index] = true;
                if (owners[index] < 0 || Match(owners[index], originals, available, owners, visited))
                {
                    owners[index] = oldIndex;
                    return true;
                }
            }
            return false;
        }
    }
}
