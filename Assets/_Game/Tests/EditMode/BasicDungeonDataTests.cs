using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Combat;
using PokerDungeon.Infrastructure.Data;
using UnityEditor;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class BasicDungeonDataTests
    {
        [Test]
        public void LoadsAndRunsTheShippedFiveRoomMixedDungeon()
        {
            const string assetPath = "Assets/_Game/Data/ScriptableObjects/BasicDungeonData.asset";
            var asset = AssetDatabase.LoadAssetAtPath<BasicDungeonDataAsset>(assetPath);
            Assert.That(asset, Is.Not.Null);
            var definition = asset.LoadDefinition();
            Assert.That(definition.Rooms, Has.Count.EqualTo(5));
            Assert.That(definition.Rooms.Count(room => room.FixedCardId != null), Is.GreaterThan(0));
            Assert.That(definition.Rooms.Count(room => room.Pool != null), Is.GreaterThan(0));
            Assert.That(definition.SuitEffects.SpadeBonus, Is.EqualTo(0.10m));
            Assert.That(definition.SuitEffects.DiamondBonus, Is.EqualTo(0.20m));
            Assert.That(definition.SuitEffects.HeartWeakness, Is.EqualTo(0.05m));
            Assert.That(definition.SuitEffects.CloverChanceBasisPoints, Is.EqualTo(500));

            var combat = asset.CreateCombat(definition);
            for (var i = 0; i < 30 && combat.TryAdvance(combat.Step); i++)
            {
            }
            Assert.That(combat.IsFinished, Is.True);
            Assert.That(combat.IsDefeated, Is.False);
            Assert.That(combat.CoreHealth, Is.EqualTo(definition.CoreHealth));
            Assert.That(combat.Heroes, Has.Count.EqualTo(definition.HeroCount));
            Assert.That(combat.Heroes.All(hero => hero.Outcome == HeroOutcome.Killed &&
                hero.Cards.Select(card => card.CardId).Distinct().Count() == 5), Is.True);
            Assert.That(combat.Gold, Is.GreaterThan((long)definition.Hero.BaseGold * definition.HeroCount));
        }
    }
}
