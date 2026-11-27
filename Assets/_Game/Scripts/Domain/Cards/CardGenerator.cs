using System;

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
    }
}
