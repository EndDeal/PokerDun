using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Infrastructure.Data;
using UnityEditor;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class BasicDungeonDataTests
    {
        [Test]
        public void NewRunStartsWithFiveEmptySlotsAndThreeDrawsOfGold()
        {
            var asset = AssetDatabase.LoadAssetAtPath<BasicDungeonDataAsset>("Assets/_Game/Data/ScriptableObjects/BasicDungeonData.asset");
            var run = asset.CreateRun(asset.LoadDefinition());
            Assert.That(run.SlotCount, Is.EqualTo(5));
            Assert.That(run.InspectLayout().Rooms, Is.Empty);
            Assert.That(run.Gold, Is.EqualTo(36));
            Assert.That(run.CurrentDrawPrice, Is.EqualTo(10));
            Assert.That(run.TryStartCombat(out _), Is.False);
            for (var slot = 0; slot < 3; slot++)
            {
                Assert.That(run.TryDrawRoom(out var room), Is.EqualTo(GrowthResult.Success));
                Assert.That(run.TryPlace(room.Id, slot), Is.EqualTo(GrowthResult.Success));
            }
            Assert.That(run.Gold, Is.Zero);
            Assert.That(run.CurrentDrawPrice, Is.EqualTo(16));

            var otherRun = asset.CreateRun(asset.LoadDefinition(), runSeed: 99999);
            Assert.That(otherRun.TryDrawRoom(out var otherRoom), Is.EqualTo(GrowthResult.Success));
            Assert.That((otherRoom.Name, otherRoom.FixedCardId), Is.Not.EqualTo((run.Rooms[0].Name, run.Rooms[0].FixedCardId)));
            Assert.That(run.TryStartCombat(out var dungeon), Is.True);
            Assert.That(dungeon.Rooms.Count, Is.EqualTo(3));
            var attacked = false;
            while (run.ActiveCombat.TryAdvance(run.ActiveCombat.Step))
                attacked |= run.ActiveCombat.Events.Any(item => item.Kind == CombatEventKind.ZoneAttacked);
            Assert.That(attacked, Is.False);
            Assert.That(run.TrySettleCombat(), Is.True);
            Assert.That(run.CoreHealth, Is.GreaterThan(0));
            Assert.That(run.Gold, Is.GreaterThan(0));
            Assert.That(run.HasMerchant, Is.False);
        }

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
            Assert.That(definition.SuitEffects.CloverWeightBasisPoints, Is.EqualTo(1000));
            Assert.That(definition.Rooms.Where(room => room.Pool != null).All(room =>
                room.Pool.GetPositiveCandidates().Count() == 4 && room.EffectiveAttack == room.BaseAttack * 1.20m), Is.True);

            var combat = asset.CreateCombat(definition);
            for (var i = 0; i < 30 && combat.TryAdvance(combat.Step); i++)
            {
            }
            Assert.That(combat.IsFinished, Is.True);
            Assert.That(combat.IsDefeated, Is.False);
            Assert.That(combat.CoreHealth, Is.EqualTo(definition.CoreHealth));
            Assert.That(combat.Heroes, Has.Count.EqualTo(definition.HeroCount));
            Assert.That(combat.Heroes.All(hero => hero.Outcome == HeroOutcome.Killed), Is.True);
            Assert.That(combat.ZoneCards.Select(card => card.CardId).Distinct().Count(), Is.EqualTo(5));
            Assert.That(combat.Gold, Is.GreaterThan((long)definition.Hero.BaseGold * definition.HeroCount));
        }
    }
}
