using System;
using NUnit.Framework;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Poker;
using PokerDungeon.Infrastructure.Data;
using UnityEditor;
using Object = UnityEngine.Object;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class PokerDataTests
    {
        private const string BaseDataPath = "Assets/_Game/Data/ScriptableObjects/BasePokerData.asset";

        private PokerDataAsset _asset;

        [SetUp]
        public void CreateIsolatedAsset()
        {
            var source = AssetDatabase.LoadAssetAtPath<PokerDataAsset>(BaseDataPath);
            Assert.That(source, Is.Not.Null);
            _asset = Object.Instantiate(source);
        }

        [TearDown]
        public void DestroyIsolatedAsset()
        {
            if (_asset != null)
            {
                Object.DestroyImmediate(_asset);
            }
        }

        [Test]
        public void ContainsAllFiftyTwoCardsAndTheGddBaseMultipliers()
        {
            var data = _asset.Load();
            var rankCodes = new[] { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };
            var suitCodes = new[] { "S", "D", "H", "C" };
            var expectedMultipliers = new[] { 1f, 1.5f, 2f, 3f, 4f, 5f, 8f, 15f, 30f, 50f, 65f, 80f, 100f };
            Assert.That(data.Cards.Count, Is.EqualTo(52));

            for (var suitIndex = 0; suitIndex < suitCodes.Length; suitIndex++)
            {
                for (var rankIndex = 0; rankIndex < rankCodes.Length; rankIndex++)
                {
                    var card = data.Cards.GetCard(rankCodes[rankIndex] + suitCodes[suitIndex]);
                    Assert.That(card.Rank, Is.EqualTo((CardRank)(rankIndex + 1)));
                    Assert.That(card.Suit, Is.EqualTo((CardSuit)suitIndex));
                }
            }

            foreach (PokerHand hand in Enum.GetValues(typeof(PokerHand)))
            {
                Assert.That(data.GetBaseMultiplier(hand), Is.EqualTo(expectedMultipliers[(int)hand]));
            }
        }

        [Test]
        public void MultiplierChangesDoNotAffectClassification()
        {
            var serialized = new SerializedObject(_asset);
            var onePair = serialized.FindProperty("_handMultipliers").GetArrayElementAtIndex((int)PokerHand.OnePair);
            onePair.FindPropertyRelative("BaseMultiplier").floatValue = 100f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var data = _asset.Load();
            var hand = new[]
            {
                data.Cards.GetCard("AS"), data.Cards.GetCard("AH"), data.Cards.GetCard("AD"),
                data.Cards.GetCard("5H"), data.Cards.GetCard("5S")
            };

            Assert.That(data.GetBaseMultiplier(PokerHand.OnePair), Is.GreaterThan(data.GetBaseMultiplier(PokerHand.FullHouse)));
            Assert.That(PokerEvaluator.Evaluate(hand), Is.EqualTo(PokerHand.FullHouse));
        }

        [Test]
        public void LoadsWeightedCardPoolsFromTheDataAsset()
        {
            SetExamplePool("AS");

            var data = _asset.Load();

            Assert.That(data.GetCardPool("example").TotalWeight, Is.EqualTo(100));
        }

        [Test]
        public void IdentifiesThePoolWithAnUnknownCard()
        {
            SetExamplePool("missing");

            var exception = Assert.Throws<InvalidOperationException>(() => _asset.Load());

            Assert.That(exception.Message, Does.Contain("example").And.Contain("missing"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RejectsADuplicateCardIdOrFace(bool useSameId)
        {
            var serialized = new SerializedObject(_asset);
            var cards = serialized.FindProperty("_cards");
            var first = cards.GetArrayElementAtIndex(0);
            var second = cards.GetArrayElementAtIndex(1);
            if (useSameId)
            {
                second.FindPropertyRelative("CardId").stringValue = first.FindPropertyRelative("CardId").stringValue;
            }
            else
            {
                second.FindPropertyRelative("Rank").enumValueIndex = first.FindPropertyRelative("Rank").enumValueIndex;
                second.FindPropertyRelative("Suit").enumValueIndex = first.FindPropertyRelative("Suit").enumValueIndex;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();

            var exception = Assert.Throws<ArgumentException>(() => _asset.Load());
            Assert.That(exception.Message, Does.Contain(useSameId ? "Duplicate card ID" : "Duplicate rank and suit"));
        }

        [Test]
        public void RejectsAMissingMultiplier()
        {
            var serialized = new SerializedObject(_asset);
            serialized.FindProperty("_handMultipliers").arraySize--;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var exception = Assert.Throws<InvalidOperationException>(() => _asset.Load());
            Assert.That(exception.Message, Does.Contain("Missing base multiplier"));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void RejectsAnInvalidMultiplier(float multiplier)
        {
            var serialized = new SerializedObject(_asset);
            var first = serialized.FindProperty("_handMultipliers").GetArrayElementAtIndex(0);
            first.FindPropertyRelative("BaseMultiplier").floatValue = multiplier;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var exception = Assert.Throws<InvalidOperationException>(() => _asset.Load());
            Assert.That(exception.Message, Does.Contain("Invalid base multiplier"));
        }

        private void SetExamplePool(string firstCardId)
        {
            var serialized = new SerializedObject(_asset);
            var pools = serialized.FindProperty("_cardPools");
            pools.arraySize = 1;
            var pool = pools.GetArrayElementAtIndex(0);
            pool.FindPropertyRelative("PoolId").stringValue = "example";
            var entries = pool.FindPropertyRelative("Entries");
            entries.arraySize = 3;
            SetPoolEntry(entries.GetArrayElementAtIndex(0), firstCardId, 50);
            SetPoolEntry(entries.GetArrayElementAtIndex(1), "KD", 30);
            SetPoolEntry(entries.GetArrayElementAtIndex(2), "QH", 20);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetPoolEntry(SerializedProperty entry, string cardId, int weight)
        {
            entry.FindPropertyRelative("CardId").stringValue = cardId;
            entry.FindPropertyRelative("Weight").intValue = weight;
        }
    }
}
