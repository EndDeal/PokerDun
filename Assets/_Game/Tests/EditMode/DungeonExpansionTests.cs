using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;
using PokerDungeon.Infrastructure.Data;
using PokerDungeon.Infrastructure.Random;
using UnityEditor;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class DungeonExpansionTests
    {
        [Test]
        public void CompletedZonesResolveIndependentlyAndIncompleteZonesAreSkippedForPoker()
        {
            var cards = new[] { "AS", "2H", "5C", "9D", "KD", "AS", "AS", "2H", "5C", "9D", "KD" };
            var slots = new[] { 0, 1, 2, 3, 4, 7, 10, 11, 12, 13, 14 };
            var dungeon = Create(cards, slots, 420);
            var events = Play(dungeon);
            Assert.That(events.Where(e => e.Kind == CombatEventKind.ZoneAttacked).Select(e => e.RoomIndex),
                Is.EqualTo(new[] { 4, 10 }));
            Assert.That(events.Where(e => e.Kind == CombatEventKind.ZoneAttacked).Select(e => e.Hand),
                Is.EqualTo(new[] { PokerHand.HighCard, PokerHand.HighCard }));
            Assert.That(events.Where(e => e.Kind == CombatEventKind.ZoneAttacked).Select(e => e.Amount),
                Is.EqualTo(new[] { 58, 58 }));
            Assert.That(events.Count(e => e.Kind == CombatEventKind.CoreHit), Is.EqualTo(1));
            Assert.That(dungeon.ZoneCards.Count, Is.EqualTo(5));
        }

        [Test]
        public void EarlyKillCompletesOnlyItsOwnZoneAndExcludesPriorDiamonds()
        {
            var cards = new[] { "2D", "4D", "6D", "8D", "10D", "AH", "3D", "5C", "QD", "KS", "AD" };
            var slots = Enumerable.Range(0, cards.Length).ToArray();
            var dungeon = Create(cards, slots, 302);
            var events = Play(dungeon);
            Assert.That(dungeon.Heroes[0].RoomIndex, Is.EqualTo(5));
            Assert.That(events.Last(e => e.Kind == CombatEventKind.CardRevealed).RoomIndex, Is.EqualTo(9));
            Assert.That(events.Single(e => e.Kind == CombatEventKind.GoldGranted).Amount, Is.EqualTo(14));
        }

        [Test]
        public void NewZoneResetsLocalCloversButKeepsTheNextMaintenanceTotal()
        {
            var cards = new[] { "AS", "2H", "5C", "9D", "KD", "AH", "3C" };
            var combat = Create(cards, Enumerable.Range(0, cards.Length).ToArray(), 300, cloverWeight: 1000);
            for (var step = 0; step <= 5; step++) Assert.That(combat.TryAdvance(step), Is.True);
            Assert.That(combat.ZoneRevealedClovers, Is.EqualTo(1));
            Assert.That(combat.CloverWeightBonus, Is.EqualTo(0.1m));
            Assert.That(combat.TryAdvance(6), Is.True);
            Assert.That(combat.ZoneRevealedClovers, Is.Zero);
            Assert.That(combat.CloverWeightBonus, Is.EqualTo(0.1m));
            Assert.That(combat.TryAdvance(7), Is.True);
            Assert.That(combat.ZoneRevealedClovers, Is.EqualTo(1));
            Assert.That(combat.CloverWeightBonus, Is.EqualTo(0.2m));
        }

        private static DungeonCombat Create(string[] ids, int[] slots, int health, int cloverWeight = 0)
        {
            var data = AssetDatabase.LoadAssetAtPath<PokerDataAsset>(
                "Assets/_Game/Data/ScriptableObjects/BasePokerData.asset").Load();
            var rooms = ids.Select((id, index) => new RoomDefinition($"test-{index}", 10, 1m, id)).ToArray();
            var definition = new DungeonDefinition(rooms, data.Cards, hand => (decimal)data.GetBaseMultiplier(hand),
                new HeroDefinition(health, 20, 10), 40, 1, new SuitEffectRules(0.10m, 0.20m, 0.05m, cloverWeight),
                slots, 15);
            return new DungeonCombat(definition, new SeededRandomSource(1));
        }

        private static List<CombatEvent> Play(DungeonCombat combat)
        {
            var events = new List<CombatEvent>();
            while (combat.TryAdvance(combat.Step))
                events.AddRange(combat.Events);
            return events;
        }
    }
}
