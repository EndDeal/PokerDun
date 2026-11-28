using System.Diagnostics;
using NUnit.Framework;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Poker;
using PokerDungeon.Infrastructure.Data;
using UnityEditor;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class DungeonBalanceTests
    {
        [Test]
        public void TwentyFiveRoundScenarioMeasuresTheGrowthLoop()
        {
            var data = AssetDatabase.LoadAssetAtPath<BasicDungeonDataAsset>(
                "Assets/_Game/Data/ScriptableObjects/BasicDungeonData.asset");
            var timing = Stopwatch.StartNew();
            var unspent = Simulate(data, false);
            var growth = Simulate(data, true);
            timing.Stop();
            TestContext.Out.WriteLine($"No spend: round {unspent.Round}, core {unspent.Core}, gold {unspent.Gold}");
            TestContext.Out.WriteLine($"Growth: round {growth.Round}, core {growth.Core}, gold {growth.Gold}");
            TestContext.Out.WriteLine($"Combined in-editor simulation: {timing.Elapsed.TotalMilliseconds:0.00} ms");
            Assert.That(growth.Round, Is.GreaterThanOrEqualTo(unspent.Round));
        }

        private static (int Round, int Core, long Gold) Simulate(BasicDungeonDataAsset data, bool invest)
        {
            var run = data.CreateRun(data.LoadDefinition());
            for (var slot = 0; slot < 3; slot++)
            {
                Assert.That(run.TryDrawRoom(out var room), Is.EqualTo(GrowthResult.Success));
                Assert.That(run.TryPlace(room.Id, slot), Is.EqualTo(GrowthResult.Success));
            }
            var rounds = 0;
            while (run.CoreHealth > 0 && run.Round <= 25)
            {
                if (run.RelicChoices.Count != 0) run.TryChooseRelic(run.RelicChoices[0]);
                if (invest && run.Round > 1)
                {
                    for (var slot = 0; slot < run.SlotCount; slot++)
                    {
                        if (run.GetRoomAt(slot) == null && run.TryDrawRoom(out var room) == GrowthResult.Success)
                            run.TryPlace(room.Id, slot);
                    }
                    for (var slot = 0; slot < run.SlotCount; slot++)
                        if (run.GetRoomAt(slot) is var room && room != null) run.TryPromote(room.Id);
                    run.TryUpgradeHand(PokerHand.HighCard);
                }
                Assert.That(run.TryStartCombat(out _), Is.True);
                DungeonCombat battle = run.ActiveCombat;
                for (var step = 0; step < 128 && battle.TryAdvance(step); step++) { }
                Assert.That(run.TrySettleCombat(), Is.True);
                rounds++;
            }
            return (rounds, run.CoreHealth, run.Gold);
        }
    }
}
