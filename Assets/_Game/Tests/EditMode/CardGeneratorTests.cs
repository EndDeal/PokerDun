using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Infrastructure.Random;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class CardGeneratorTests
    {
        private const string AceOfSpades = "Ace-Spades";
        private const string KingOfDiamonds = "King-Diamonds";
        private const string QueenOfHearts = "Queen-Hearts";

        private static readonly CardCatalog Catalog =
            new CardCatalog(
                from CardRank rank in Enum.GetValues(typeof(CardRank))
                from CardSuit suit in Enum.GetValues(typeof(CardSuit))
                select new CardData($"{rank}-{suit}", rank, suit));

        [Test]
        public void FixedCardDoesNotConsumeRandomness()
        {
            var random = new FixedRandomSource(0);
            var generator = new CardGenerator(Catalog, random);

            Assert.That(generator.GenerateFixed(AceOfSpades), Is.EqualTo(Catalog.GetCard(AceOfSpades)));
            Assert.That(random.LastUpperBound, Is.Zero);
            Assert.Throws<ArgumentException>(() => generator.GenerateFixed("missing"));
        }

        [TestCase(0, AceOfSpades)]
        [TestCase(49, AceOfSpades)]
        [TestCase(50, KingOfDiamonds)]
        [TestCase(79, KingOfDiamonds)]
        [TestCase(80, QueenOfHearts)]
        [TestCase(99, QueenOfHearts)]
        public void WeightedDrawUsesHalfOpenWeightIntervals(int roll, string expectedCardId)
        {
            var random = new FixedRandomSource(roll);
            var generator = new CardGenerator(Catalog, random);

            var card = generator.GenerateWeighted(CreateExamplePool());

            Assert.That(card.CardId, Is.EqualTo(expectedCardId));
            Assert.That(random.LastUpperBound, Is.EqualTo(100));
        }

        [TestCase(0)]
        [TestCase(6)]
        public void ZeroWeightsAreSkippedAndTheOnlyPositiveCandidateAlwaysWins(int roll)
        {
            var generator = new CardGenerator(Catalog, new FixedRandomSource(roll));
            var pool = new WeightedCardPool(Catalog, new[]
            {
                new CardPoolEntry(AceOfSpades, 0),
                new CardPoolEntry(KingOfDiamonds, 7),
                new CardPoolEntry(QueenOfHearts, 0)
            });

            Assert.That(generator.GenerateWeighted(pool).CardId, Is.EqualTo(KingOfDiamonds));
        }

        [Test]
        public void SingleCandidateIsReturned()
        {
            var generator = new CardGenerator(Catalog, new FixedRandomSource(0));
            var pool = new WeightedCardPool(Catalog, new[] { new CardPoolEntry(AceOfSpades, 1) });

            Assert.That(generator.GenerateWeighted(pool).CardId, Is.EqualTo(AceOfSpades));
        }

        [Test]
        public void EqualSeedsReproduceTheSequenceWithinTheCandidatePool()
        {
            const int seed = 833;
            var first = new CardGenerator(Catalog, new SeededRandomSource(seed));
            var second = new CardGenerator(Catalog, new SeededRandomSource(seed));
            var pool = CreateExamplePool();
            var candidateIds = new[] { AceOfSpades, KingOfDiamonds, QueenOfHearts };

            for (var index = 0; index < 128; index++)
            {
                var firstCard = first.GenerateWeighted(pool);
                Assert.That(firstCard, Is.EqualTo(second.GenerateWeighted(pool)));
                Assert.That(candidateIds, Does.Contain(firstCard.CardId));
            }
        }

        [TestCaseSource(nameof(InvalidPools))]
        public void RejectsInvalidCandidateData(CardPoolEntry[] entries, string errorFragment)
        {
            var exception = Assert.Throws<ArgumentException>(() => new WeightedCardPool(Catalog, entries));
            Assert.That(exception.Message, Does.Contain(errorFragment));
        }

        private static IEnumerable<TestCaseData> InvalidPools()
        {
            yield return new TestCaseData(Array.Empty<CardPoolEntry>(), "empty").SetName("EmptyPoolIsRejected");
            yield return new TestCaseData(
                new[] { new CardPoolEntry(AceOfSpades, 0) }, "positive weight").SetName("ZeroTotalWeightIsRejected");
            yield return new TestCaseData(
                new[] { new CardPoolEntry(AceOfSpades, -1) }, AceOfSpades).SetName("NegativeWeightIsRejected");
            yield return new TestCaseData(
                new[] { new CardPoolEntry("missing", 1) }, "missing").SetName("UnknownCardIdIsRejected");
            yield return new TestCaseData(
                new[] { new CardPoolEntry(AceOfSpades, 1), new CardPoolEntry(AceOfSpades, 0) },
                "Duplicate candidate").SetName("DuplicateCandidateIsRejected");
            yield return new TestCaseData(
                new[] { new CardPoolEntry(AceOfSpades, int.MaxValue), new CardPoolEntry(KingOfDiamonds, 1) },
                KingOfDiamonds).SetName("TotalWeightOverflowIsRejected");
        }

        private static WeightedCardPool CreateExamplePool()
        {
            return new WeightedCardPool(Catalog, new[]
            {
                new CardPoolEntry(AceOfSpades, 50),
                new CardPoolEntry(KingOfDiamonds, 30),
                new CardPoolEntry(QueenOfHearts, 20)
            });
        }

        private sealed class FixedRandomSource : IRandomSource
        {
            private readonly int _value;

            public FixedRandomSource(int value)
            {
                _value = value;
            }

            public int LastUpperBound { get; private set; }

            public int NextInt(int exclusiveUpperBound)
            {
                LastUpperBound = exclusiveUpperBound;
                return _value;
            }
        }
    }
}
