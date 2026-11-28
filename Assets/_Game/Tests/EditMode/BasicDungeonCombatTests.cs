using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;
using PokerDungeon.Infrastructure.Random;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class BasicDungeonCombatTests
    {
        private static readonly string[] HighCardIds = { "AS", "2H", "5C", "9D", "KD" };
        private CardCatalog _cards;

        [SetUp]
        public void LoadCatalog()
        {
            var rankCodes = new[] { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };
            var suitCodes = new[] { "S", "D", "H", "C" };
            var cards = from CardRank rank in Enum.GetValues(typeof(CardRank))
                        from CardSuit suit in Enum.GetValues(typeof(CardSuit))
                        select new CardData(rankCodes[(int)rank - 1] + suitCodes[(int)suit], rank, suit);
            _cards = new CardCatalog(cards);
        }

        [Test]
        public void VisitsEachRoomOnceAndAttacksWithTheHandAfterTheFifthRoomAttack()
        {
            var combat = CreateCombat(heroHealth: 90);
            var events = Run(combat);
            var combatEvents = events.Where(result => result.Kind != CombatEventKind.HeroSpawned).ToArray();
            Assert.That(combatEvents.Take(10).Select(result => (result.Kind, result.RoomIndex)),
                Is.EqualTo(Enumerable.Range(0, 5).SelectMany(index => new[]
                {
                    (CombatEventKind.CardRevealed, index), (CombatEventKind.RoomAttacked, index)
                })));
            Assert.That(combatEvents.Skip(10).Select(result => result.Kind), Is.EqualTo(new[]
            {
                CombatEventKind.ZoneAttacked, CombatEventKind.HeroKilled, CombatEventKind.GoldGranted
            }));
            Assert.That(combatEvents[10].Hand, Is.EqualTo(PokerHand.HighCard));
            Assert.That(combatEvents[10].Amount, Is.EqualTo(50));
            Assert.That(combat.Heroes[0].Health, Is.Zero);
            Assert.That(combat.Gold, Is.EqualTo(14));
        }

        [TestCase(10, 1)]
        [TestCase(25, 3)]
        [TestCase(50, 5)]
        public void DefeatedHeroStopsMovingButCompletesTheDiamondReward(int health, int attacks)
        {
            var combat = CreateCombat(heroHealth: health);
            var events = Run(combat);
            Assert.That(events.Count(e => e.Kind == CombatEventKind.RoomAttacked), Is.EqualTo(attacks));
            Assert.That(events.Where(e => e.Kind == CombatEventKind.CardRevealed).Select(e => e.Card.CardId),
                Is.EqualTo(HighCardIds));
            Assert.That(events.Count(e => e.Kind == CombatEventKind.GoldGranted), Is.EqualTo(1));
            Assert.That(events.Last().Kind, Is.EqualTo(CombatEventKind.GoldGranted));
            Assert.That(events.Any(e => e.Kind == CombatEventKind.ZoneAttacked || e.Kind == CombatEventKind.CoreHit), Is.False);
            Assert.That(combat.Heroes[0].RoomIndex, Is.EqualTo(attacks - 1));
            Assert.That(combat.Gold, Is.EqualTo(14));
            Assert.That(combat.TryAdvance(combat.Step), Is.False);
            Assert.That(combat.Gold, Is.EqualTo(14));
        }

        [Test]
        public void UsesUnroundedUpgradedAttacksForTheHandAndRoundsEachFinalDamageOnce()
        {
            var ids = new[] { "AS", "2H", "2S", "9D", "KD" };
            var rooms = MakeRooms(ids);
            rooms[0] = new RoomDefinition("room-1", 11, 1.5m, "AS");
            var combat = CreateCombat(rooms, heroHealth: 200);
            var events = Run(combat);
            Assert.That(events.First(e => e.Kind == CombatEventKind.RoomAttacked).Amount, Is.EqualTo(17));
            var zone = events.Single(e => e.Kind == CombatEventKind.ZoneAttacked);
            Assert.That(zone.Hand, Is.EqualTo(PokerHand.OnePair));
            Assert.That(zone.Amount, Is.EqualTo(85));
        }

        [TestCase(40, 20, false)]
        [TestCase(20, 0, true)]
        [TestCase(8, 0, true)]
        public void SurvivorHitsTheCoreOnceAndLeaves(int coreHealth, int remainingCoreHealth, bool defeated)
        {
            var combat = CreateCombat(heroHealth: 101, coreHealth: coreHealth);
            var events = Run(combat);
            Assert.That(events.Count(e => e.Kind == CombatEventKind.CoreHit), Is.EqualTo(1));
            Assert.That(events.Count(e => e.Kind == CombatEventKind.Defeated), Is.EqualTo(defeated ? 1 : 0));
            Assert.That(combat.IsDefeated, Is.EqualTo(defeated));
            Assert.That(combat.CoreHealth, Is.EqualTo(remainingCoreHealth));
            Assert.That(combat.Heroes[0].Outcome, Is.EqualTo(HeroOutcome.Escaped));
            Assert.That(combat.Gold, Is.Zero);
            Assert.That(combat.TryAdvance(combat.Step), Is.False);
        }

        [Test]
        public void IncompleteZoneDoesNotResolveAHand()
        {
            var combat = CreateCombat(MakeRooms(HighCardIds.Take(4)), heroHealth: 150);
            var events = Run(combat);
            Assert.That(events.Count(e => e.Kind == CombatEventKind.RoomAttacked), Is.EqualTo(4));
            Assert.That(events.Any(e => e.Kind == CombatEventKind.ZoneAttacked), Is.False);
            Assert.That(combat.CoreHealth, Is.EqualTo(20));
        }

        [Test]
        public void FixedZoneForecastMatchesTheActualHandAndDamage()
        {
            var definition = Define(MakeRooms(HighCardIds), heroHealth: 150);
            var forecast = definition.PreviewZone(0, new FixedRandom(0));
            var eventResult = Run(new DungeonCombat(definition, new FixedRandom(0)))
                .Single(result => result.Kind == CombatEventKind.ZoneAttacked);

            Assert.That(forecast.HasValue, Is.True);
            Assert.That(forecast.Value.LikelyHand, Is.EqualTo(eventResult.Hand));
            Assert.That(forecast.Value.ExpectedDamage, Is.EqualTo(eventResult.Amount));
            Assert.That(forecast.Value.Probability, Is.EqualTo(1m));
            Assert.That(forecast.Value.Estimated, Is.False);
            Assert.That(forecast.Value.Probabilities[(int)eventResult.Hand.Value], Is.EqualTo(1m));
            Assert.That(forecast.Value.MinimumDamage, Is.EqualTo(100));
            Assert.That(forecast.Value.AverageDamage, Is.EqualTo(100));
            Assert.That(forecast.Value.MaximumDamage, Is.EqualTo(100));
        }

        [Test]
        public void MixedWavePaysAtTheFirstRoomAndOnlyTheEliteActsAfterward()
        {
            var dungeon = Define(MakeRooms(HighCardIds), heroHealth: 10, heroCount: 3,
                elite: new HeroDefinition(110, 35, 20));
            var combat = new DungeonCombat(dungeon, new FixedRandom(0));
            Assert.That(combat.TryAdvance(0), Is.True);
            Assert.That(combat.Heroes.Select(hero => hero.MaxHealth), Is.EqualTo(new[] { 10, 10, 110 }));
            Assert.That(combat.TryAdvance(1), Is.True);
            Assert.That(combat.Events.Single(item => item.Kind == CombatEventKind.RoomAttacked).Hits, Has.Count.EqualTo(3));
            Assert.That(combat.Events.Count(item => item.Kind == CombatEventKind.CardRevealed), Is.EqualTo(1));
            Assert.That(combat.Events.Count(item => item.Kind == CombatEventKind.GoldGranted), Is.EqualTo(2));
            Assert.That(combat.Gold, Is.EqualTo(28));

            var remaining = Run(combat);
            Assert.That(remaining.Where(item => item.Kind == CombatEventKind.RoomAttacked || item.Kind == CombatEventKind.ZoneAttacked)
                .All(item => item.Hits.Single().HeroId == 3), Is.True);
            Assert.That(remaining.Count(item => item.Kind == CombatEventKind.ZoneAttacked), Is.EqualTo(1));
            Assert.That(remaining.Count(item => item.Kind == CombatEventKind.CardRevealed), Is.EqualTo(4));
            Assert.That(remaining.Single(item => item.Kind == CombatEventKind.CoreHit).Amount, Is.EqualTo(35));
            Assert.That(combat.CoreHealth, Is.EqualTo(5));
            Assert.That(combat.Heroes[0].RoomIndex, Is.Zero);
            Assert.That(combat.Heroes[1].RoomIndex, Is.Zero);
            Assert.That(combat.Gold, Is.EqualTo(28));
        }

        [TestCase(5, 3, 8)]
        [TestCase(10, 1, 5)]
        public void ExplosionUsesTheSurvivorCountAfterTheBasicHit(int attack, int targets, int damage)
        {
            var rooms = new[] { new RoomDefinition("blast", attack, 1, "2H", new RoomEffect(RoomEffectKind.Explosion, 0.5m)) };
            var combat = new DungeonCombat(Define(rooms, heroHealth: 10, heroCount: 3, elite: new HeroDefinition(50, 35, 20)),
                new FixedRandom(0));
            var events = Run(combat);
            var explosion = events.Single(item => item.Kind == CombatEventKind.Explosion);
            Assert.That(explosion.Hits, Has.Count.EqualTo(targets));
            Assert.That(explosion.Hits.All(hit => hit.Damage == damage), Is.True);
            Assert.That(events.Count(item => item.Kind == CombatEventKind.RoomAttacked), Is.EqualTo(1));
            Assert.That(events.Count(item => item.Kind == CombatEventKind.CardRevealed), Is.EqualTo(1));
            Assert.That(events.Count(item => item.Kind == CombatEventKind.GoldGranted), Is.EqualTo(2));
        }

        [Test]
        public void WaveMovesTogetherAndDrawsOneSharedCardAndAttackPerRoom()
        {
            var pool = Pool(("5C", 1), ("9D", 1));
            var rooms = MakeRooms(HighCardIds);
            rooms[0] = new RoomDefinition("room-1", 10, 1m, "test-pool", pool);
            rooms[2] = new RoomDefinition("room-3", 10, 1m, "test-pool", pool);
            rooms[3] = new RoomDefinition("room-4", 10, 1m, "AS");
            var random = new FixedRandom(0);
            var combat = new DungeonCombat(Define(rooms, heroHealth: 150, heroCount: 2), random);

            Assert.That(combat.TryAdvance(0), Is.True);
            Assert.That(combat.Events.Select(e => e.Kind), Is.EqualTo(Enumerable.Repeat(CombatEventKind.HeroSpawned, 2)));
            Assert.That(combat.Heroes.Select(hero => hero.RoomIndex), Is.EqualTo(new[] { -1, -1 }));
            Assert.That(combat.TryAdvance(0), Is.False);
            Assert.That(combat.TryAdvance(1), Is.True);
            Assert.That(combat.Events.Select(e => e.Kind),
                Is.EqualTo(new[] { CombatEventKind.CardRevealed, CombatEventKind.RoomAttacked }));
            Assert.That(combat.Events[1].Hits.Select(hit => (hit.HeroId, hit.Health)),
                Is.EqualTo(new[] { (1, 140L), (2, 140L) }));
            Assert.That(combat.Heroes.Select(hero => hero.RoomIndex), Is.EqualTo(new[] { 0, 0 }));
            Assert.That(random.Calls, Is.EqualTo(1));
            Assert.That(combat.TryAdvance(2), Is.True);
            Assert.That(combat.ZoneCards.Select(card => card.CardId), Is.EqualTo(new[] { "5C", "2H" }));

            var rest = Run(combat);
            Assert.That(combat.ZoneCards[2].CardId, Is.EqualTo("9D"));
            Assert.That(random.Calls, Is.EqualTo(2));
            var hand = rest.Single(e => e.Kind == CombatEventKind.ZoneAttacked);
            Assert.That(hand.RoomIndex, Is.EqualTo(4));
            Assert.That(hand.Hits.Select(hit => hit.HeroId), Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void CoreReceivesOneHitPerSurvivorAndDefeatIsEmittedOnce()
        {
            var combat = CreateCombat(heroHealth: 101, coreHealth: 20, heroCount: 3);
            var events = Run(combat);
            Assert.That(combat.Heroes.Select(hero => hero.Outcome), Is.EqualTo(Enumerable.Repeat(HeroOutcome.Escaped, 3)));
            Assert.That(events.Last().Kind, Is.EqualTo(CombatEventKind.Defeated));
            Assert.That(events.Where(e => e.Kind == CombatEventKind.CoreHit).Select(e => e.HeroId), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(events.Count(e => e.Kind == CombatEventKind.Defeated), Is.EqualTo(1));
            Assert.That(combat.Gold, Is.Zero);
        }

        [Test]
        public void EarlyWaveKillCompletesRewardCardsOnceAndPaysEachHeroOnce()
        {
            var combat = CreateCombat(heroHealth: 10, heroCount: 3);
            var events = Run(combat);
            Assert.That(events.Single(e => e.Kind == CombatEventKind.RoomAttacked).Hits.Count, Is.EqualTo(3));
            Assert.That(events.Count(e => e.Kind == CombatEventKind.CardRevealed && !e.RewardOnly), Is.EqualTo(1));
            Assert.That(events.Count(e => e.Kind == CombatEventKind.CardRevealed && e.RewardOnly), Is.EqualTo(4));
            Assert.That(events.Where(e => e.Kind == CombatEventKind.GoldGranted).Select(e => e.HeroId), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(events.Any(e => e.Kind == CombatEventKind.ZoneAttacked || e.Kind == CombatEventKind.CoreHit), Is.False);
            Assert.That(combat.Gold, Is.EqualTo(42));
        }

        [Test]
        public void FiltersReservedAndZeroWeightCardsAndUsesRemainingWeightBoundaries()
        {
            var pool = Pool(("AS", 100), ("3D", 0), ("5C", 2), ("9D", 3));
            var rooms = new[]
            {
                new RoomDefinition("draw", 10, 1m, "test-pool", pool),
                new RoomDefinition("fixed", 10, 1m, "AS")
            };
            var source = new FixedRandom(2);
            var combat = new DungeonCombat(Define(rooms), source);
            Run(combat);
            Assert.That(source.LastBound, Is.EqualTo(5));
            Assert.That(combat.ZoneCards.Select(card => card.CardId), Is.EqualTo(new[] { "9D", "AS" }));
        }

        [Test]
        public void ImmediateRewardDrawsAreTheSameAsAnUninterruptedRunWithTheSameSeed()
        {
            var pool = Pool(("3D", 5), ("5C", 3), ("9D", 2));
            var rooms = MakeRooms(HighCardIds);
            rooms[2] = new RoomDefinition("room-3", 10, 1m, "test-pool", pool);
            rooms[3] = new RoomDefinition("room-4", 10, 1m, "test-pool", pool);
            var early = CreateCombat(rooms, heroHealth: 10);
            var late = CreateCombat(rooms, heroHealth: 90);
            Run(early);
            Run(late);
            Assert.That(early.ZoneCards.Select(card => card.CardId),
                Is.EqualTo(late.ZoneCards.Select(card => card.CardId)));
            Assert.That(early.Gold, Is.EqualTo(late.Gold));
        }

        [Test]
        public void RejectsFixedCollisionWithBothRoomIds()
        {
            var error = Assert.Throws<ArgumentException>(() => Define(new[]
            {
                new RoomDefinition("left", 10, 1m, "AS"), new RoomDefinition("right", 10, 1m, "AS")
            }));
            Assert.That(error.Message, Does.Contain("AS").And.Contain("left").And.Contain("right"));
        }

        [Test]
        public void RejectsAReachableButNotInevitablePoolExhaustionBeforeSpawning()
        {
            var first = Pool(("3D", 1), ("5C", 1));
            var later = Pool(("3D", 1), ("9D", 0));
            var error = Assert.Throws<ArgumentException>(() => Define(new[]
            {
                new RoomDefinition("first", 10, 1m, "first-pool", first),
                new RoomDefinition("later", 10, 1m, "later-pool", later)
            }));
            Assert.That(error.Message, Does.Contain("later-pool"));
        }

        [Test]
        public void RejectsPoolWithOnlyReservedPositiveCandidate()
        {
            var pool = Pool(("AS", 1), ("5C", 0));
            Assert.Throws<ArgumentException>(() => Define(new[]
            {
                new RoomDefinition("draw", 10, 1m, "test-pool", pool),
                new RoomDefinition("fixed", 10, 1m, "AS")
            }));
        }

        [Test]
        public void SupportsLongDamageAboveIntMaxAndFormatsCompactWithTwoDecimals()
        {
            Assert.That(CombatMath.FormatCompact(999L), Is.EqualTo("999"));
            Assert.That(CombatMath.FormatCompact(1_000L), Is.EqualTo("1K"));
            Assert.That(CombatMath.FormatCompact(1_254L), Is.EqualTo("1.25K"));
            Assert.That(CombatMath.FormatCompact(2_345_678L), Is.EqualTo("2.35M"));
            Assert.That(CombatMath.FormatCompact(3_100_000_000L), Is.EqualTo("3.1B"));
            Assert.That(CombatMath.FormatCompact(1_500_000_000_000L), Is.EqualTo("1.5T"));
            Assert.That(CombatMath.FormatCompact(12.345m), Is.EqualTo("12.35"));

            var huge = CombatMath.AttackDamage(3_000_000_000m, 1.5m, 1m);
            Assert.That(huge, Is.EqualTo(4_500_000_000L));
            Assert.That(CombatMath.RemainingHealth(5_000_000_000L, huge), Is.EqualTo(500_000_000L));
        }

        private DungeonCombat CreateCombat(RoomDefinition[] rooms = null, int heroHealth = 90, int coreHealth = 40,
            int heroCount = 1)
        {
            return new DungeonCombat(Define(rooms ?? MakeRooms(HighCardIds), heroHealth, coreHealth, heroCount),
                new SeededRandomSource(42));
        }

        private DungeonDefinition Define(RoomDefinition[] rooms, int heroHealth = 90, int coreHealth = 40,
            int heroCount = 1, HeroDefinition elite = null)
        {
            return new DungeonDefinition(rooms, _cards, hand => hand == PokerHand.OnePair ? 1.5m : 1m,
                new HeroDefinition(heroHealth, 20, 10), coreHealth, heroCount, new SuitEffectRules(0, 0.2m, 0, 0), elite: elite);
        }

        private WeightedCardPool Pool(params (string Id, int Weight)[] entries)
        {
            return new WeightedCardPool(_cards, entries.Select(entry => new CardPoolEntry(entry.Id, entry.Weight)).ToArray());
        }

        private static RoomDefinition[] MakeRooms(IEnumerable<string> ids)
        {
            return ids.Select((id, index) => new RoomDefinition($"room-{index + 1}", 10, 1m, id)).ToArray();
        }

        private static List<CombatEvent> Run(DungeonCombat combat)
        {
            var events = new List<CombatEvent>();
            for (var i = 0; i < 20 && combat.TryAdvance(combat.Step); i++)
            {
                events.AddRange(combat.Events);
            }
            Assert.That(combat.IsFinished, Is.True);
            return events;
        }

        private sealed class FixedRandom : IRandomSource
        {
            private readonly int _roll;

            public FixedRandom(int roll) => _roll = roll;

            public int LastBound { get; private set; }
            public int Calls { get; private set; }

            public int NextInt(int exclusiveUpperBound)
            {
                LastBound = exclusiveUpperBound;
                Calls++;
                return Math.Min(_roll, exclusiveUpperBound - 1);
            }
        }
    }
}
