using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeRelicCueTests
    {
        private string _json;

        [OneTimeSetUp]
        public void LoadBalance()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
        }

        // Seed 2 rolls a swap, but the leftmost pair already starts with clubs. Seed 0 misses the roll.
        [TestCase(2, 43, "6s 9d 6h 4c 9h", true)]
        [TestCase(2, 42, "6d 9c 6h 4s 9h", true)]
        [TestCase(5, 41, "7c 6c 7s 9d 9h", true)]
        [TestCase(6, 40, "Ah Ad 8d 7s 7c", true)]
        [TestCase(2, 41, "6c 9d 6h 4s 9h", false)]
        [TestCase(0, 40, "2d Jc 3h 2s 3c", false)]
        public void SuitCueRequiresAnActualSwapAndFiveVisibleCards(int seed, int relic, string cards, bool swapped)
        {
            var run = SiegeRunTests.WithSuit(seed, _json, relic);
            var events = new List<SiegeRelicCue>();
            run.RelicTriggered += cue =>
            {
                Assert.That(run.Cards, Is.EqualTo(cards.Split(' ')));
                Assert.That(run.Phase, Is.EqualTo("prepare"));
                events.Add(cue);
            };
            run.Choose(relic);
            foreach (int slot in new[] { 4, 2, 4, 0, 3 })
            {
                run.Reveal(slot);
                Assert.That(events, Is.Empty, $"slot {slot}");
            }
            run.Reveal(1);
            Assert.That(run.Cards, Is.EqualTo(cards.Split(' ')));
            Assert.That(events.Count, Is.EqualTo(swapped ? 1 : 0));
            if (swapped)
            {
                Assert.That(events.Single().RelicId, Is.EqualTo(relic));
                Assert.That(events.Single().UnitId, Is.Zero);
            }
            run.Reveal(1);
            run.Reveal(-1);
            Assert.That(events.Count, Is.EqualTo(swapped ? 1 : 0));
        }

        private SiegeRun Replay(int seed, int relic, int openingSeed, List<SiegeRelicCue> events)
        {
            var opening = SiegeRun.Create(seed, _json).Opening;
            var profile = new SiegeCodex();
            if (relic == 26)
                for (int id = 0; id < 6; id++) profile.DiscoverRelic(id);
            var run = SiegeRun.CreateForProfile(seed, _json, opening, profile, openingSeed);
            Assert.That(run.Offer[0], Is.EqualTo(relic));
            Assert.That(run.Offer.Intersect(opening), Is.Empty);
            run.RelicTriggered += events.Add;
            run.Choose(relic);
            Assert.That(events, Is.Empty);
            return run;
        }

        [Test]
        public void OnlyTheFirstHandSummonReceivesTheLensCue()
        {
            var events = new List<SiegeRelicCue>();
            var run = Replay(0, 30, 11, events);
            for (int slot = 0; slot < 4; slot++) run.Reveal(slot);
            Assert.That(run.Summons.Count, Is.GreaterThan(0));
            Assert.That(events, Is.Empty, "The preview already has four suits.");
            run.Reveal(-1);
            var promoted = run.Units.Where(u => u.Ally && u.Key == "d3").Select(u => u.Id).ToArray();
            Assert.That(promoted.Length, Is.EqualTo(1));
            Assert.That(run.Summons, Is.EqualTo(new[] { "d3", "h2" }));
            Assert.That(events.Select(e => e.RelicId), Is.EqualTo(new[] { 30 }));
            Assert.That(events.Select(e => e.UnitId), Is.EquivalentTo(promoted));

            events.Clear();
            var unmet = Replay(0, 13, 1, events);
            unmet.Reveal(-1);
            Assert.That(unmet.Cards.Count(c => c[1] == 's'), Is.EqualTo(1));
            Assert.That(unmet.Summons, Does.Not.Contain("s3"));
            Assert.That(events, Is.Empty);
        }

        [TestCase(18, 27, 25)]
        [TestCase(11, 26, 57)]
        public void ReadingPricesAndRejectedActionsNeverSpendOrTrigger(int seed, int relic, int openingSeed)
        {
            var events = new List<SiegeRelicCue>();
            var run = Replay(seed, relic, openingSeed, events);
            run.Upgrade(0);
            run.Heal();
            run.Reveal(-1);
            for (int i = 0; i < 3; i++)
            {
                Assert.That(run.HealCost, Is.EqualTo(relic == 26 ? 5 : 30));
                Assert.That(run.UpgradeCost(0), Is.EqualTo(relic == 27 ? 10 : 50));
                run.Heal(); // All allies are at full health.
            }
            Assert.That(run.Mana, Is.EqualTo(80));
            Assert.That(events, Is.Empty);
            if (relic == 26)
            {
                var member = run.Units.First(u => u.Ally);
                typeof(SiegeUnit).GetProperty("Hp").SetValue(member, member.MaxHp - 5);
                run.Heal();
                Assert.That(run.Mana, Is.EqualTo(75));
                Assert.That(member.Hp, Is.EqualTo(member.MaxHp));
                Assert.That(run.HealCost, Is.EqualTo(30));
                Assert.That(events.Single().RelicId, Is.EqualTo(26));
                return;
            }

            run.Upgrade(0);
            Assert.That(run.Mana, Is.EqualTo(70));
            Assert.That(events.Single().RelicId, Is.EqualTo(27));
            Assert.That(events.Single().UnitId, Is.Zero);
            Assert.That(run.UpgradeCost(0), Is.EqualTo(30));
            run.Upgrade(0);
            Assert.That(run.UpgradeCost(0), Is.EqualTo(90));
            run.Upgrade(0); // Not enough for the undiscounted third level.
            Assert.That(run.Levels[0], Is.EqualTo(2));
            Assert.That(run.Mana, Is.EqualTo(40));
            Assert.That(events.Count, Is.EqualTo(2));
            Assert.That(run.UpgradeCost(1), Is.EqualTo(10));
            run.Upgrade(1);
            run.Upgrade(1);
            Assert.That(run.Mana, Is.Zero);
            Assert.That(events.Select(e=>e.RelicId), Is.EqualTo(new[] { 27, 27, 27, 27 }));
            typeof(SiegeRun).GetProperty("Mana").SetValue(run, 90);
            run.Upgrade(0);
            Assert.That(run.Mana, Is.Zero);
            Assert.That(run.UpgradeCost(0), Is.EqualTo(110));
            Assert.That(events, Has.Count.EqualTo(4));
        }

        [Test]
        public void HourglassHealsTheTwoLargestDeficitsTwiceAndNeverOverheals()
        {
            var balance = SiegeBalance.Parse(_json);
            Assert.That(balance.RewindHeal, Is.EqualTo(.20));
            Assert.That(balance.RewindInterval, Is.EqualTo(4));
            Assert.That(balance.RewindCount, Is.EqualTo(2));
            Assert.That(balance.RewindTargets, Is.EqualTo(2));
            var run = SiegeRun.Create(10, _json, new[] { 40, 43, 41 }, 7);
            run.Choose(2);
            run.Reveal(-1);
            var events = new List<int>();
            run.RelicTriggered += cue => { if (cue.RelicId == 2) events.Add(cue.UnitId); };
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(SiegeRun).GetMethod("Spawn", flags).Invoke(run, new object[] { "d2", -1 });
            var units = run.Units.Where(u => u.Ally).ToArray();
            Assert.That(units.Length, Is.EqualTo(3));
            // Prevent other combat actions. Inject deficits at consecutive rewind boundaries.
            foreach (var u in run.Units)
                typeof(SiegeUnit).GetProperty("SpawnDelay", flags).SetValue(u, 100d);
            run.Fight();
            var clock = typeof(SiegeRun).GetField("_elapsed", flags);
            var step = typeof(SiegeRun).GetMethod("SimulateStep", flags);
            void AdvanceTo(double t)
            {
                clock.SetValue(run, t - 1d / 60);
                step.Invoke(run, null);
            }
            for (int i = 1; i <= 3; i++)
            {
                int[] missing = { 2, 55, 9 };
                for (int n = 0; n < 3; n++)
                    typeof(SiegeUnit).GetProperty("Hp").SetValue(units[n], units[n].MaxHp - missing[n]);
                events.Clear();
                AdvanceTo(i * 4 - .02);
                Assert.That(events, Is.Empty);
                AdvanceTo(i * 4);
                if (i <= 2)
                {
                    Assert.That(events, Is.EqualTo(new[] { units[1].Id, units[2].Id }));
                    missing[1] -= (int)Math.Ceiling(units[1].MaxHp * .20);
                    missing[2] = 0;
                }
                else Assert.That(events, Is.Empty);
                Assert.That(units.Select(u => u.MaxHp - u.Hp), Is.EqualTo(missing));
            }
        }

        [Test]
        public void SameSeedReplaysCuesAndListeningDoesNotChangeTheBattle()
        {
            var first = new List<SiegeRelicCue>();
            var second = new List<SiegeRelicCue>();
            var baseline = PlayToCrown(null, false);
            Assert.That(PlayToCrown(first, false), Is.EqualTo(baseline));
            Assert.That(PlayToCrown(second, true), Is.EqualTo(baseline));
            Assert.That(second, Is.EqualTo(first));
        }

        private List<string> PlayToCrown(List<SiegeRelicCue> events, bool oneByOne)
        {
            var history = new List<string>();
            SiegeRunTests.PlayFifty(_json, true, oneByOne, events, history);
            Assert.That(history.Count, Is.EqualTo(100), "One hand and one battle result per wave.");
            return history;
        }
    }
}
