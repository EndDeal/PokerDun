using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;
using PokerDungeon.Infrastructure.Data;
using PokerDungeon.Infrastructure.Random;
using UnityEditor;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class DungeonContentTests
    {
        private PokerData _data;

        [SetUp]
        public void ReadPokerData()
        {
            _data = AssetDatabase.LoadAssetAtPath<PokerDataAsset>(
                "Assets/_Game/Data/ScriptableObjects/BasePokerData.asset").Load();
        }

        [Test]
        public void PeriodicDamageUsesSourceSpadeAndLiveWeaknessForAtMostThreeLaterAttacks()
        {
            var rooms = new[]
            {
                new RoomDefinition("fire", 10, 1, "AS", new RoomEffect(RoomEffectKind.Burn, 0.5m)),
                new RoomDefinition("heart", 10, 1, "AH"),
                new RoomDefinition("curse", 10, 1, "5D", new RoomEffect(RoomEffectKind.Curse, 0.1m)),
                new RoomDefinition("heart2", 10, 1, "9H"),
                new RoomDefinition("last", 10, 1, "KD")
            };
            var all = Play(rooms);
            var ticks = all.Where(item => item.Kind == CombatEventKind.PeriodicDamage).ToArray();
            Assert.That(ticks.Select(item => item.RoomIndex), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(ticks.Select(item => item.Amount), Is.EqualTo(new[] { 6, 6, 7 }));
            var room1Events = all.Where(item => item.RoomIndex == 1).Select(item => item.Kind).ToArray();
            Assert.That(room1Events, Is.EqualTo(new[] { CombatEventKind.CardRevealed, CombatEventKind.PeriodicDamage, CombatEventKind.RoomAttacked }));
        }

        private List<CombatEvent> Play(RoomDefinition[] rooms)
        {
            var definition = new DungeonDefinition(rooms, _data.Cards, hand => (decimal)_data.GetBaseMultiplier(hand),
                new HeroDefinition(2000, 20, 10), 40, 1, new SuitEffectRules(0.1m, 0.2m, 0.05m, 0));
            var combat = new DungeonCombat(definition, new SeededRandomSource(1));
            var events = new List<CombatEvent>();
            while (combat.TryAdvance(combat.Step)) events.AddRange(combat.Events);
            return events;
        }
    }
}
