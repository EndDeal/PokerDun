using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeDiscoveryItemTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string _json;

        [OneTimeSetUp]
        public void Load() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private static void Set(object target, string name, object value) =>
            target.GetType().GetProperty(name, Private | BindingFlags.Public).SetValue(target, value);

        private SiegeRun Prepare(params SiegePotion[] items)
        {
            var run = SiegeRun.Create(17, _json);
            run.Choose(run.Offer[0]);
            ((List<int>)run.Relics).Clear();
            var belt = (SiegePotion[])typeof(SiegeRun).GetField("_potions", Private).GetValue(run);
            Array.Clear(belt, 0, belt.Length);
            items.CopyTo(belt, 0);
            run.Reveal(-1);
            foreach (var u in run.Units)
            {
                Set(u, "MaxHp", 100);
                Set(u, "Hp", 100);
                Set(u, "Cooldown", 100d);
                Set(u, "SpawnDelay", 100d);
            }
            return run;
        }

        [TestCase(-1)] // Out of range
        [TestCase(60)]
        [TestCase(49)] // Duplicate
        [TestCase(3)]  // Merchant only
        [TestCase(9)]  // Crown
        [TestCase(16)] // Practice
        [TestCase(44)] // Clan progression
        public void InvalidDiscoveryGatesAreRejectedWhenLoadingBalance(int id)
        {
            var changed = System.Text.RegularExpressions.Regex.Replace(_json,
                @"(""DiscoveryRelics""\s*:\s*\[\s*)48\b", "${1}" + id);
            Assert.That(changed, Is.Not.EqualTo(_json));
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(changed));
        }

        [Test]
        public void DiscoveryGateAndThresholdListsMustMatch()
        {
            var changed = System.Text.RegularExpressions.Regex.Replace(_json,
                @"(""UnlockGoals""\s*:\s*\[\s*)3\s*,", "${1}");
            Assert.That(changed, Is.Not.EqualTo(_json));
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(changed));
        }

        [Test]
        public void DifficultyAndDiscoveryTablesHaveTheApprovedSteps()
        {
            var b = SiegeBalance.Parse(_json);
            Assert.That(b.DifficultyLife, Is.EqualTo(new[] { 77,85,90,94,97,100,102,106,107,108,109,110,113 }));
            Assert.That(b.DifficultyPower, Is.EqualTo(new[] { 77,85,90,94,97,99,102,105,106,107,108,109,112 }));
            Assert.That(b.DiscoveryRelics, Is.EqualTo(new[] { 48,49,50,51,52,53,54,55,26,28,58,59 }));
            Assert.That(b.UnlockGoals.Skip(8), Is.EqualTo(new[] { 6,10,14,18 }));
            Assert.That(b.Prices.Skip(56), Is.EqualTo(new[] { 50,60,60,50 }));
        }

        [Test]
        public void PracticeDoesNotInheritNormalDifficulty()
        {
            var practice = SiegeRun.CreatePractice(_json);
            var knight = practice.Units.Single(u => u.Key == "knight");
            var king = practice.Units.Single(u => u.Key == "king");
            Assert.That((knight.MaxHp, knight.Attack), Is.EqualTo((38, 9f)));
            Assert.That((king.MaxHp, king.Attack), Is.EqualTo((1450, 48f)));
        }

        [TestCase(0)]
        [TestCase(301)]
        public void RejectInvalidPracticeEnemyPercent(int value)
        {
            string changed = System.Text.RegularExpressions.Regex.Replace(_json,
                @"(""PracticeEnemyPercent""\s*:\s*)\d+", "${1}" + value);
            Assert.That(changed, Is.Not.EqualTo(_json));
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(changed));
        }

        [Test]
        public void ExistingEnemiesKeepTheirSavedStatsUntilNextWave()
        {
            // Load the previous normal multipliers without changing any current item or card data.
            string previous = System.Text.RegularExpressions.Regex.Replace(_json,
                @"(""Difficulty(?:Life|Power)""\s*:\s*\[)[^\]]+\]", match => match.Groups[1].Value +
                    (match.Groups[1].Value.Contains("Life")
                        ? "78,91,98,101,103,104,105,106,107,108,109,110,113]"
                        : "78,91,98,100,102,103,104,105,106,107,108,109,112]"));
            var run = SiegeRun.CreateForProfile(17, previous, null, null, difficulty: 1);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            var save = run.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(_json, save, out var restored), Is.True);
            Assert.That(restored.CaptureProgress(), Is.EqualTo(save));
            Assert.That(restored.Difficulty, Is.EqualTo(1));
            var oldKnight = restored.Units.First(u => u.Key == "knight");
            Assert.That((oldKnight.MaxHp, oldKnight.Attack), Is.EqualTo((38, 9f)));
            restored.Fight();
            restored.Tick(240);
            Assert.That(restored.Wave, Is.EqualTo(2));
            var nextKnight = restored.Units.First(u => u.Key == "knight");
            Assert.That((nextKnight.MaxHp, nextKnight.Attack), Is.EqualTo((42, 9f)));
        }

        [TestCase(26, 6)]
        [TestCase(28, 10)]
        [TestCase(58, 14)]
        [TestCase(59, 18)]
        public void DiscoveryRelicOnlyEntersThePoolInTheNextRun(int item, int threshold)
        {
            var profile = new SiegeCodex();
            for (int i = 0; i < threshold - 1; i++) profile.DiscoverRelic(i);
            var first = SiegeRun.CreateForProfile(100, _json, null, profile);
            var pool = typeof(SiegeRun).GetField("_eligibleRelics", Private);
            profile.DiscoverRelic(threshold - 1);
            Assert.That((int[])pool.GetValue(first), Has.No.Member(item));
            var next = SiegeRun.CreateForProfile(100, _json, null, profile);
            Assert.That((int[])pool.GetValue(next), Has.Member(item));
        }

        [Test]
        public void CoinPaysOnTheSecondLowHandAndDoesNotChangeTheNextDeal()
        {
            var run = SiegeRun.Create(1451, _json);
            var baseline = SiegeRun.Create(1451, _json);
            foreach (var r in new[] { run, baseline })
            {
                r.Choose(r.Offer[0]);
                // Isolate the coin from the two-relic mana synergy.
                ((List<int>)r.Relics).Clear();
            }
            ((List<int>)run.Relics).Add(56);
            int cues = 0;
            run.RelicTriggered += e => { if (e.RelicId == 56) cues++; };
            for (int wave = 1; wave <= 3; wave++)
            {
                foreach (var r in new[] { run, baseline })
                {
                    if (wave > 1)
                    {
                        Set(r, "Wave", wave);
                        typeof(SiegeRun).GetMethod("BeginWave", Private).Invoke(r, null);
                    }
                    foreach (int slot in new[] { 4, 3, 2, 0 }) r.Reveal(slot);
                    if (r == run) Assert.That(cues, Is.EqualTo(wave == 3 ? 1 : 0));
                    r.Reveal(1);
                    r.Reveal(-1);
                }
                Assert.That(run.Cards, Is.EqualTo(baseline.Cards));
                if (wave <= 2) Assert.That(run.Rank, Is.LessThanOrEqualTo(2));
                Assert.That(cues, Is.EqualTo(wave >= 2 ? 1 : 0));
                Assert.That(run.Mana - baseline.Mana, Is.EqualTo(wave >= 2 ? 18 : 0));
            }
        }

        [Test]
        public void DuelBonusAppliesToTheLastLivingEnemyAndStacksWithRage()
        {
            var run = Prepare(SiegePotion.Rage);
            ((List<int>)run.Relics).Add(57);
            run.Fight();
            var ally = run.Units.First(u => u.Ally);
            var enemies = run.Units.Where(u => !u.Ally).ToArray();
            var method = typeof(SiegeRun).GetMethod("StrikeFactor", Private);
            double Factor(SiegeUnit u) => (double)method.Invoke(run, new object[] { u });
            Assert.That(Factor(ally), Is.EqualTo(1));
            foreach (var u in enemies.Skip(1)) Set(u, "Hp", 0);
            Assert.That(Factor(ally), Is.EqualTo(1.2).Within(1e-9));
            Assert.That(run.UsePotion(0), Is.True);
            Assert.That(Factor(ally), Is.EqualTo(1.56).Within(1e-9));
            Assert.That(Factor(enemies[0]), Is.EqualTo(1));
        }

        [TestCase(SiegePotion.Rage, 3)]
        [TestCase(SiegePotion.Regen, 4)]
        public void ExactDurationAndDuplicateProtection(SiegePotion item, int seconds)
        {
            var run = Prepare(item, item);
            Assert.That(run.TogglePotionReservation(1), Is.True);
            Assert.That(run.TogglePotionReservation(0), Is.True);
            run.Fight();
            Assert.That(run.OpeningPotionAt(0), Is.EqualTo(item));
            Assert.That(run.OpeningPotionAt(1), Is.EqualTo(SiegePotion.None));
            Assert.That(run.EffectSecondsLeft(item), Is.EqualTo(seconds));
            var step = typeof(SiegeRun).GetMethod("SimulateStep", Private);
            for (int i = 1; i < seconds * 60; i++) step.Invoke(run, null);
            Assert.That(run.UsePotion(1), Is.False);
            Assert.That(run.PotionAt(1), Is.EqualTo(item));
            step.Invoke(run, null);
            Assert.That(run.EffectSecondsLeft(item), Is.Zero);
            Assert.That(run.UsePotion(1), Is.True);
            typeof(SiegeRun).GetMethod("BeginEndDelay", Private).Invoke(run, null);
            Assert.That(run.EffectSecondsLeft(item), Is.Zero);
        }

        [Test]
        public void HerbBagOnlyTriggersOnFirstConsumedBottleAndRegenPulsesFourTimes()
        {
            var run = Prepare(SiegePotion.Regen, SiegePotion.Rage, SiegePotion.Heal);
            ((List<int>)run.Relics).Add(58);
            var allies = run.Units.Where(u => u.Ally).ToArray();
            run.Fight();
            Assert.That(run.UsePotion(2), Is.False);
            Set(allies[0], "Hp", 40);
            Set(allies[1], "Hp", 0);
            Assert.That(run.UsePotion(0), Is.True);
            Assert.That(allies[0].Hp, Is.EqualTo(46));
            Assert.That(run.UsePotion(1), Is.True);
            Assert.That(allies[0].Hp, Is.EqualTo(46));
            var step = typeof(SiegeRun).GetMethod("SimulateStep", Private);
            for (int tick = 1; tick <= 300; tick++)
            {
                step.Invoke(run, null);
                Assert.That(allies[0].Hp, Is.EqualTo(46 + 6 * Math.Min(tick / 60, 4)));
                Assert.That(allies[1].Hp, Is.Zero);
            }
        }

        [Test]
        public void HistoryWithAllFourNewIdsRoundTripsOnce()
        {
            var run = Prepare();
            ((List<int>)run.Relics).AddRange(new[] { 56,57,58,59 });
            Set(run, "Phase", "lost");
            var history = new SiegeHistory();
            Assert.That(history.Add(run, DateTime.Now), Is.True);
            string path = Path.Combine("Logs", Guid.NewGuid().ToString("N") + ".json");
            var store = new SiegeHistoryStore(path);
            try
            {
                Assert.That(store.Save(history), Is.True);
                Assert.That(store.Load().Records.Single().Relics, Is.EqualTo(run.Relics));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }
}
