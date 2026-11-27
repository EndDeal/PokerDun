using System;
using System.Collections.Generic;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Poker;

namespace PokerDungeon.Infrastructure.Data
{
    public sealed class PokerData
    {
        private readonly Dictionary<string, WeightedCardPool> _pools;
        private readonly Dictionary<PokerHand, float> _baseMultipliers;

        internal PokerData(
            CardCatalog cards,
            Dictionary<string, WeightedCardPool> pools,
            Dictionary<PokerHand, float> baseMultipliers)
        {
            Cards = cards;
            _pools = pools;
            _baseMultipliers = baseMultipliers;
        }

        public CardCatalog Cards { get; }

        public WeightedCardPool GetCardPool(string poolId)
        {
            if (poolId == null || !_pools.TryGetValue(poolId, out var pool))
            {
                throw new ArgumentException($"Unknown card pool ID '{poolId}'.", nameof(poolId));
            }

            return pool;
        }

        public float GetBaseMultiplier(PokerHand hand)
        {
            if (!_baseMultipliers.TryGetValue(hand, out var baseMultiplier))
            {
                throw new ArgumentOutOfRangeException(nameof(hand), hand, "Unknown poker hand.");
            }

            return baseMultiplier;
        }
    }
}
