using System;
using System.Collections.Generic;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Poker;
using UnityEngine;

namespace PokerDungeon.Infrastructure.Data
{
    [CreateAssetMenu(fileName = "PokerData", menuName = "PokerDungeon/Poker Data")]
    public sealed class PokerDataAsset : ScriptableObject
    {
        [SerializeField] private CardRow[] _cards = Array.Empty<CardRow>();
        [SerializeField] private PoolRow[] _cardPools = Array.Empty<PoolRow>();
        [SerializeField] private HandMultiplierRow[] _handMultipliers = Array.Empty<HandMultiplierRow>();

        public PokerData Load()
        {
            var cards = Array.ConvertAll(_cards, row => new CardData(row.CardId, row.Rank, row.Suit));
            var catalog = new CardCatalog(cards);
            var pools = LoadCardPools(catalog);
            return new PokerData(catalog, pools, LoadHandMultipliers());
        }

        private Dictionary<string, WeightedCardPool> LoadCardPools(CardCatalog catalog)
        {
            var pools = new Dictionary<string, WeightedCardPool>(StringComparer.Ordinal);
            foreach (var pool in _cardPools)
            {
                if (string.IsNullOrWhiteSpace(pool.PoolId))
                {
                    throw new InvalidOperationException("A card pool ID is required.");
                }

                if (pools.ContainsKey(pool.PoolId))
                {
                    throw new InvalidOperationException($"Duplicate card pool ID '{pool.PoolId}'.");
                }

                if (pool.Entries == null)
                {
                    throw new InvalidOperationException($"Card pool '{pool.PoolId}' is missing its entries.");
                }

                var entries = Array.ConvertAll(pool.Entries, row => new CardPoolEntry(row.CardId, row.Weight));
                try
                {
                    pools.Add(pool.PoolId, new WeightedCardPool(catalog, entries));
                }
                catch (ArgumentException exception)
                {
                    throw new InvalidOperationException($"Invalid card pool '{pool.PoolId}': {exception.Message}", exception);
                }
            }

            return pools;
        }

        private Dictionary<PokerHand, float> LoadHandMultipliers()
        {
            var multipliers = new Dictionary<PokerHand, float>();
            foreach (var row in _handMultipliers)
            {
                if (!Enum.IsDefined(typeof(PokerHand), row.Hand))
                {
                    throw new InvalidOperationException($"Unknown poker hand value '{row.Hand}'.");
                }

                if (row.BaseMultiplier <= 0 || float.IsNaN(row.BaseMultiplier) || float.IsInfinity(row.BaseMultiplier))
                {
                    throw new InvalidOperationException($"Invalid base multiplier '{row.BaseMultiplier}' for '{row.Hand}'.");
                }

                if (!multipliers.TryAdd(row.Hand, row.BaseMultiplier))
                {
                    throw new InvalidOperationException($"Duplicate multiplier for '{row.Hand}'.");
                }
            }

            foreach (PokerHand hand in Enum.GetValues(typeof(PokerHand)))
            {
                if (!multipliers.ContainsKey(hand))
                {
                    throw new InvalidOperationException($"Missing base multiplier for '{hand}'.");
                }
            }

            return multipliers;
        }

        [Serializable]
        private struct CardRow
        {
            public string CardId;
            public CardRank Rank;
            public CardSuit Suit;
        }

        [Serializable]
        private struct PoolRow
        {
            public string PoolId;
            public PoolEntryRow[] Entries;
        }

        [Serializable]
        private struct PoolEntryRow
        {
            public string CardId;
            public int Weight;
        }

        [Serializable]
        private struct HandMultiplierRow
        {
            public PokerHand Hand;
            public float BaseMultiplier;
        }
    }
}
