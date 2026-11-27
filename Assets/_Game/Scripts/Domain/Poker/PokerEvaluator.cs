using System;
using System.Collections.Generic;
using PokerDungeon.Domain.Cards;

namespace PokerDungeon.Domain.Poker
{
    public static class PokerEvaluator
    {
        private const int HandSize = 5;

        public static PokerHand Evaluate(IReadOnlyList<CardData> cards, bool allowCopies = false)
        {
            if (cards == null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            if (cards.Count != HandSize)
            {
                throw new ArgumentException($"A poker hand must contain exactly {HandSize} cards.", nameof(cards));
            }

            var rankCounts = new int[(int)CardRank.King + 1];
            var faces = new HashSet<(CardRank Rank, CardSuit Suit)>();
            var firstSuit = cards[0].Suit;
            var flush = true;

            foreach (var card in cards)
            {
                if (card.CardId == null)
                {
                    throw new ArgumentException("The hand contains an uninitialized card.", nameof(cards));
                }

                if (!faces.Add((card.Rank, card.Suit)) && !allowCopies)
                {
                    // A standard hand must contain five distinct card faces.
                    throw new ArgumentException($"The hand contains duplicate rank and suit at card '{card.CardId}'.", nameof(cards));
                }

                rankCounts[(int)card.Rank]++;
                flush &= card.Suit == firstSuit;
            }

            var distinctRanks = 0;
            var pairCount = 0;
            var hasThree = false;
            var hasFour = false;
            var hasFive = false;
            var lowestRank = (int)CardRank.King;
            var highestRank = (int)CardRank.Ace;

            for (var rank = (int)CardRank.Ace; rank <= (int)CardRank.King; rank++)
            {
                var count = rankCounts[rank];
                if (count == 0)
                {
                    continue;
                }

                lowestRank = Math.Min(lowestRank, rank);
                highestRank = rank;
                distinctRanks++;
                pairCount += count == 2 ? 1 : 0;
                hasThree |= count == 3;
                hasFour |= count == 4;
                hasFive |= count == 5;
            }
            if (hasFive) return flush ? PokerHand.FlushFive : PokerHand.FiveOfAKind;
            if (flush && hasThree && pairCount == 1) return PokerHand.FlushHouse;

            var aceHigh = distinctRanks == HandSize
                && rankCounts[(int)CardRank.Ace] == 1
                && rankCounts[(int)CardRank.Ten] == 1
                && rankCounts[(int)CardRank.Jack] == 1
                && rankCounts[(int)CardRank.Queen] == 1
                && rankCounts[(int)CardRank.King] == 1;
            var straight = distinctRanks == HandSize && (highestRank - lowestRank == HandSize - 1 || aceHigh);

            if (flush && straight)
            {
                return aceHigh ? PokerHand.RoyalFlush : PokerHand.StraightFlush;
            }

            if (hasFour)
            {
                return PokerHand.FourOfAKind;
            }

            if (hasThree && pairCount == 1)
            {
                return PokerHand.FullHouse;
            }

            if (flush)
            {
                return PokerHand.Flush;
            }

            if (straight)
            {
                return PokerHand.Straight;
            }

            if (hasThree)
            {
                return PokerHand.ThreeOfAKind;
            }

            if (pairCount == 2)
            {
                return PokerHand.TwoPair;
            }

            return pairCount == 1 ? PokerHand.OnePair : PokerHand.HighCard;
        }
    }
}
