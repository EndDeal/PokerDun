using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Infrastructure.Data;
using UnityEditor;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SuitEffectCombatTests
    {
        private static readonly SuitEffectRules GddSuits = new SuitEffectRules(0.10m, 0.20m, 0.05m, 500);
        private static readonly string[] TwoClovers = { "AS", "2C", "5C", "9H", "KD" };

        private CardCatalog _cardCatalog;

        [SetUp]
        public void LoadCatalog()
        {
            const string path = "Assets/_Game/Data/ScriptableObjects/BasePokerData.asset";
            _cardCatalog = AssetDatabase.LoadAssetAtPath<PokerDataAsset>(path).Load().Cards;
        }

        [Test]
        public void RoomSpadesStayLocalWhileZoneSpadesAndImmediateHeartWeaknessStack()
        {
            var random = new CountingRandom(0);
            var combat = CreateCombat(new[] { "AS", "2H", "5S", "9H", "KD" }, 150, random);
            var results = Run(combat);

            Assert.That(results.Where(e => e.Kind == CombatEventKind.RoomAttacked).Select(e => e.Amount),
                Is.EqualTo(new[] { 11, 11, 12, 11, 11 }));
            Assert.That(results.Single(e => e.Kind == CombatEventKind.ZoneAttacked).Amount, Is.EqualTo(66));
            Assert.That(results.Single(e => e.Kind == CombatEventKind.CoreHit).Amount, Is.EqualTo(20));
            Assert.That(random.Calls, Is.Zero);
            Assert.That(combat.Heroes[0].ZoneSuits, Is.EqualTo(default(ZoneSuitCounts)));
            Assert.That(combat.Heroes[0].DiamondCount, Is.Zero);
        }

        [TestCase(999, true)]
        [TestCase(1000, false)]
        public void TwoCloversAddTenPercentagePointsAndRollOnceAfterSurvival(int roll, bool retriggers)
        {
            var random = new CountingRandom(roll);
            var combat = CreateCombat(TwoClovers, 160, random);
            var results = Run(combat);

            Assert.That(random.Calls, Is.EqualTo(1));
            Assert.That(random.LastBound, Is.EqualTo(SuitEffectRules.FullChanceBasisPoints));
            Assert.That(results.Single(e => e.Kind == CombatEventKind.ZoneAttacked).Amount, Is.EqualTo(58));

            var finalSequence = results.SkipWhile(e => e.Kind != CombatEventKind.ZoneAttacked).Select(e => e.Kind);
            Assert.That(finalSequence, Is.EqualTo(retriggers
                ? new[] { CombatEventKind.ZoneAttacked, CombatEventKind.ZoneRetriggered, CombatEventKind.HeroKilled, CombatEventKind.GoldGranted }
                : new[] { CombatEventKind.ZoneAttacked, CombatEventKind.CoreHit }));
            if (retriggers)
            {
                Assert.That(results.Single(e => e.Kind == CombatEventKind.ZoneRetriggered).Amount, Is.EqualTo(58));
            }
            Assert.That(combat.Gold, Is.EqualTo(retriggers ? 12 : 0));
        }

        [Test]
        public void CloverDoesNotRollAfterTheFirstHandKills()
        {
            var random = new CountingRandom(0);
            var combat = CreateCombat(TwoClovers, 100, random);
            var results = Run(combat);

            Assert.That(random.Calls, Is.Zero);
            Assert.That(results.Count(e => e.Kind == CombatEventKind.ZoneAttacked), Is.EqualTo(1));
            Assert.That(results.Any(e => e.Kind == CombatEventKind.ZoneRetriggered), Is.False);
            Assert.That(results.Count(e => e.Kind == CombatEventKind.GoldGranted), Is.EqualTo(1));
        }

        [Test]
        public void GuaranteedCloverDoesNotChainEvenWhenTheHeroSurvivesTheExtraAttack()
        {
            var random = new CountingRandom(9999);
            var suits = new SuitEffectRules(0.10m, 0.20m, 0.05m, 6000);
            var combat = CreateCombat(TwoClovers, 250, random, suits);
            var results = Run(combat);

            Assert.That(suits.GetCloverChance(2), Is.EqualTo(10_000));
            Assert.That(random.Calls, Is.EqualTo(1));
            Assert.That(results.Count(e => e.Kind == CombatEventKind.ZoneRetriggered), Is.EqualTo(1));
            Assert.That(results.Count(e => e.Kind == CombatEventKind.CoreHit), Is.EqualTo(1));
            Assert.That(combat.Gold, Is.Zero);
        }

        [Test]
        public void EarlyKillRevealsTheRemainingCardsForDiamondGoldOnly()
        {
            var random = new CountingRandom(0);
            var combat = CreateCombat(new[] { "AS", "2H", "5C", "9D", "KD" }, 11, random);
            var results = Run(combat);
            var hero = combat.Heroes.Single();

            Assert.That(hero.RoomIndex, Is.Zero);
            Assert.That(hero.Cards, Has.Count.EqualTo(5));
            Assert.That(hero.ZoneSuits.Spades, Is.EqualTo(1));
            Assert.That(hero.ZoneSuits.Hearts, Is.Zero);
            Assert.That(hero.ZoneSuits.Clovers, Is.Zero);
            Assert.That(hero.DiamondCount, Is.EqualTo(2));
            Assert.That(random.Calls, Is.Zero);
            Assert.That(results.Count(e => e.Kind == CombatEventKind.RoomAttacked), Is.EqualTo(1));
            Assert.That(results.Count(e => e.Kind == CombatEventKind.GoldGranted), Is.EqualTo(1));
            Assert.That(combat.Gold, Is.EqualTo(14));
        }

        [Test]
        public void IncompleteZoneAppliesRoomSuitsWithoutRollingClover()
        {
            var random = new CountingRandom(0);
            var combat = CreateCombat(TwoClovers.Take(4), 250, random);
            var results = Run(combat);

            Assert.That(results.Where(e => e.Kind == CombatEventKind.RoomAttacked).Select(e => e.Amount),
                Is.EqualTo(new[] { 11, 10, 10, 11 }));
            Assert.That(results.Any(e => e.Kind == CombatEventKind.ZoneAttacked), Is.False);
            Assert.That(random.Calls, Is.Zero);
            Assert.That(combat.Heroes[0].ZoneSuits, Is.EqualTo(default(ZoneSuitCounts)));
        }

        [Test]
        public void SimultaneousHeroesKeepIndependentSuitCountsAndClearThemOnExit()
        {
            var pool = new WeightedCardPool(_cardCatalog, new[] { new CardPoolEntry("AS", 1), new CardPoolEntry("AH", 1) });
            var rooms = new[]
            {
                new RoomDefinition("draw", 10, 1, "suit-pool", pool),
                new RoomDefinition("gold", 10, 1, "2D")
            };
            var definition = new DungeonDefinition(rooms, _cardCatalog, _ => 1, new HeroDefinition(90, 20, 10),
                40, 2, 1, GddSuits);
            var combat = new DungeonCombat(definition, id => new CountingRandom(id - 1), _ => new CountingRandom(0));

            for (var step = 0; step <= 2; step++)
            {
                Assert.That(combat.TryAdvance(step), Is.True);
            }

            var first = combat.Heroes[0];
            var second = combat.Heroes[1];
            Assert.That(first.ZoneSuits.Spades, Is.EqualTo(1));
            Assert.That(first.ZoneSuits.Hearts, Is.Zero);
            Assert.That(first.DiamondCount, Is.EqualTo(1));
            Assert.That(second.ZoneSuits.Hearts, Is.EqualTo(1));
            Assert.That(second.ZoneSuits.Spades, Is.Zero);
            Assert.That(second.DiamondCount, Is.Zero);

            Assert.That(combat.TryAdvance(3), Is.True);
            Assert.That(first.ZoneSuits, Is.EqualTo(default(ZoneSuitCounts)));
            Assert.That(first.DiamondCount, Is.Zero);
            Assert.That(second.ZoneSuits.Hearts, Is.EqualTo(1));
            Assert.That(combat.Events.Single(e => e.Kind == CombatEventKind.CoreHit).Amount, Is.EqualTo(20));
        }

        [Test]
        public void UsesIndependentRandomSourcesForCardsAndClover()
        {
            var cardRandom = new CountingRandom(0);
            var cloverRandom = new CountingRandom(9000);
            var pool = new WeightedCardPool(_cardCatalog, new[] { new CardPoolEntry("AS", 1), new CardPoolEntry("AH", 1) });
            var rooms = MakeRooms(TwoClovers);
            rooms[0] = new RoomDefinition("room-1", 10, 1, "suit-pool", pool);
            var definition = new DungeonDefinition(rooms, _cardCatalog, _ => 1, new HeroDefinition(250, 20, 10),
                40, 1, 1, GddSuits);
            var combat = new DungeonCombat(definition, _ => cardRandom, _ => cloverRandom);

            Run(combat);

            Assert.That(combat.Heroes[0].Cards[0].CardId, Is.EqualTo("AS"));
            Assert.That(cardRandom.Calls, Is.EqualTo(1));
            Assert.That(cardRandom.LastBound, Is.EqualTo(2));
            Assert.That(cloverRandom.Calls, Is.EqualTo(1));
            Assert.That(cloverRandom.LastBound, Is.EqualTo(10_000));
        }

        [Test]
        public void SharedDamageMathAcceptsCapturedSpadeAndCurrentWeaknessMultipliers()
        {
            var zone = default(ZoneSuitCounts).WithCard(CardSuit.Spades);
            var capturedSpade = GddSuits.GetRoomSpadeMultiplier(CardSuit.Spades);
            Assert.That(CombatMath.AttackDamage(100, capturedSpade, GddSuits.GetWeaknessMultiplier(zone.Hearts)), Is.EqualTo(110));

            zone = zone.WithCard(CardSuit.Spades).WithCard(CardSuit.Hearts);
            Assert.That(CombatMath.AttackDamage(100, capturedSpade, GddSuits.GetWeaknessMultiplier(zone.Hearts)), Is.EqualTo(116));
            Assert.That(CombatMath.AttackDamage(100, GddSuits.GetZoneSpadeMultiplier(zone.Spades),
                GddSuits.GetWeaknessMultiplier(zone.Hearts)), Is.EqualTo(126));
        }

        private DungeonCombat CreateCombat(IEnumerable<string> cards, int health, CountingRandom cloverRandom,
            SuitEffectRules suits = null)
        {
            var definition = new DungeonDefinition(MakeRooms(cards), _cardCatalog, _ => 1, new HeroDefinition(health, 20, 10),
                40, 1, 1, suits ?? GddSuits);
            return new DungeonCombat(definition, _ => new CountingRandom(0), _ => cloverRandom);
        }

        private static RoomDefinition[] MakeRooms(IEnumerable<string> cards) =>
            cards.Select((card, index) => new RoomDefinition($"room-{index + 1}", 10, 1, card)).ToArray();

        private static List<CombatEvent> Run(DungeonCombat combat)
        {
            var results = new List<CombatEvent>();
            for (var step = 0; step < 10 && combat.TryAdvance(step); step++)
            {
                results.AddRange(combat.Events);
            }
            Assert.That(combat.IsFinished, Is.True);
            return results;
        }

        private sealed class CountingRandom : IRandomSource
        {
            private readonly int _roll;

            public CountingRandom(int roll) => _roll = roll;

            public int Calls { get; private set; }
            public int LastBound { get; private set; }

            public int NextInt(int exclusiveUpperBound)
            {
                Calls++;
                LastBound = exclusiveUpperBound;
                return _roll;
            }
        }
    }
}
