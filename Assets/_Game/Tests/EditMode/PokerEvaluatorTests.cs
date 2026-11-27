using System;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Poker;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class PokerEvaluatorTests
    {
        [TestCase(PokerHand.HighCard, "AS 3D 5C 9H JD")]
        [TestCase(PokerHand.OnePair, "AS AH 5C 9H JD")]
        [TestCase(PokerHand.TwoPair, "AS AH 5C 5H JD")]
        [TestCase(PokerHand.ThreeOfAKind, "AS AH AD 5H JD")]
        [TestCase(PokerHand.Straight, "4S 5H 6D 7H 8D")]
        [TestCase(PokerHand.Flush, "AS 3S 5S 9S JS")]
        [TestCase(PokerHand.FullHouse, "AS AH AD 5H 5S")]
        [TestCase(PokerHand.FourOfAKind, "AS AH AD AC 5S")]
        [TestCase(PokerHand.StraightFlush, "4S 5S 6S 7S 8S")]
        [TestCase(PokerHand.RoyalFlush, "10S JS QS KS AS")]
        public void EvaluatesAllStandardHands(PokerHand expected, string cardIds)
        {
            var hand = CreateHand(cardIds);

            Assert.That(PokerEvaluator.Evaluate(hand), Is.EqualTo(expected));
        }

        [TestCase("AS 2H 3D 4H 5D", PokerHand.Straight)]
        [TestCase("10S JH QD KH AD", PokerHand.Straight)]
        [TestCase("AS 2S 3S 4S 5S", PokerHand.StraightFlush)]
        [TestCase("KS AH 2D 3H 4D", PokerHand.HighCard)]
        [TestCase("KS AS 2S 3S 4S", PokerHand.Flush)]
        public void SupportsOnlyTheTwoAceStraightPositions(string cardIds, PokerHand expected)
        {
            Assert.That(PokerEvaluator.Evaluate(CreateHand(cardIds)), Is.EqualTo(expected));
        }

        [Test]
        public void HandOrderDoesNotChangeTheResult()
        {
            var hand = CreateHand("AS AH AD 5H 5S");
            var shuffled = new[] { hand[3], hand[1], hand[4], hand[0], hand[2] };

            Assert.That(PokerEvaluator.Evaluate(shuffled), Is.EqualTo(PokerEvaluator.Evaluate(hand)));
        }

        [TestCase("")]
        [TestCase("AS AH AD AC")]
        [TestCase("AS 2S 3S 4S 5S 6S")]
        public void RequiresExactlyFiveCards(string cardIds)
        {
            Assert.Throws<ArgumentException>(() => PokerEvaluator.Evaluate(CreateHand(cardIds)));
        }

        [TestCase("AS")]
        [TestCase("another-id")]
        public void RejectsAnIdenticalFaceEvenWhenItsIdDiffers(string duplicateId)
        {
            var hand = CreateHand("AS AH AD 5H 5S");
            hand[1] = new CardData(duplicateId, CardRank.Ace, CardSuit.Spades);

            var exception = Assert.Throws<ArgumentException>(() => PokerEvaluator.Evaluate(hand));

            Assert.That(exception.Message, Does.Contain("duplicate rank and suit"));
        }

        [Test]
        public void RejectsAnUninitializedCard()
        {
            var hand = CreateHand("AS 3D 5C 9H JD");
            hand[2] = default;

            Assert.Throws<ArgumentException>(() => PokerEvaluator.Evaluate(hand));
        }

        private static CardData[] CreateHand(string cardIds)
        {
            return cardIds.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(ParseTestCard)
                .ToArray();
        }

        private static CardData ParseTestCard(string cardId)
        {
            var suit = cardId[cardId.Length - 1] switch
            {
                'S' => CardSuit.Spades,
                'D' => CardSuit.Diamonds,
                'H' => CardSuit.Hearts,
                'C' => CardSuit.Clubs,
                _ => throw new ArgumentException("Unknown suit in a test card.", nameof(cardId))
            };
            var rankCode = cardId.Substring(0, cardId.Length - 1);
            var rank = rankCode switch
            {
                "A" => CardRank.Ace,
                "J" => CardRank.Jack,
                "Q" => CardRank.Queen,
                "K" => CardRank.King,
                _ => (CardRank)int.Parse(rankCode, CultureInfo.InvariantCulture)
            };
            return new CardData(cardId, rank, suit);
        }
    }
}
