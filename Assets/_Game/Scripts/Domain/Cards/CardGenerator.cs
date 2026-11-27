using System;
using System.Collections.Generic;

namespace PokerDungeon.Domain.Cards
{
    public sealed class CardGenerator
    {
        private readonly CardCatalog _catalog;
        private readonly IRandomSource _random;

        public CardGenerator(CardCatalog catalog, IRandomSource random)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public CardData GenerateFixed(string cardId)
        {
            return _catalog.GetCard(cardId);
        }

        public CardData GenerateWeighted(WeightedCardPool pool)
        {
            if (pool == null)
            {
                throw new ArgumentNullException(nameof(pool));
            }

            return pool.Select(_random.NextInt(pool.TotalWeight));
        }

        public bool TryGenerateWeighted(WeightedCardPool pool, ISet<string> excludedCardIds, out CardData card)
        {
            if (pool == null)
            {
                throw new ArgumentNullException(nameof(pool));
            }
            if (excludedCardIds == null)
            {
                throw new ArgumentNullException(nameof(excludedCardIds));
            }

            var totalWeight = pool.GetAvailableWeight(excludedCardIds);
            card = default;
            if (totalWeight == 0)
            {
                return false;
            }

            var roll = _random.NextInt(totalWeight);
            if (roll < 0 || roll >= totalWeight)
            {
                throw new ArgumentOutOfRangeException(nameof(roll), roll, "The roll is outside the available card pool.");
            }

            card = pool.SelectAvailable(roll, excludedCardIds);
            return true;
        }
    }
}
