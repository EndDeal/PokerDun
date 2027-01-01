using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeAdventureTests
    {
        private string _json;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [OneTimeSetUp]
        public void ReadData() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
        private SiegeRun Start(int seed) => SiegeRun.CreateForProfile(seed, _json, null, null, difficulty: 0).EnableAdventures();
        private static T Field<T>(SiegeRun run, string name) => (T)typeof(SiegeRun).GetField(name, Private).GetValue(run);
        private SiegeRun Resume(SiegeRun run)
        {
            byte[] bytes = run.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(_json, bytes, out var restored), Is.True,
                $"restore W{run.Wave} {run.Phase} event {run.PendingEvent} special {run.SpecialUsed}");
            Assert.That(restored.CaptureProgress(), Is.EqualTo(bytes));
            Assert.That(restored.Cards, Is.EqualTo(run.Cards));
            Assert.That(restored.Summons, Is.EqualTo(run.Summons));
            Assert.That(restored.SummonCards, Is.EqualTo(run.SummonCards));
            Assert.That((restored.Adventures, restored.PendingEvent, restored.AwaitingSummon, restored.SpecialUsed),
                Is.EqualTo((run.Adventures, run.PendingEvent, run.AwaitingSummon, run.SpecialUsed)));
            Assert.That((restored.EventAttackPercent, restored.MerchantModifier, restored.HealCost, restored.HealingLocked,
                restored.SpecialsBlocked, restored.HatchWave), Is.EqualTo((run.EventAttackPercent, run.MerchantModifier,
                run.HealCost, run.HealingLocked, run.SpecialsBlocked, run.HatchWave)));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(restored.PotionAt(i), Is.EqualTo(run.PotionAt(i)));
                Assert.That(restored.ShopPotionAt(i), Is.EqualTo(run.ShopPotionAt(i)));
                Assert.That(restored.PotionPriceAt(i), Is.EqualTo(run.PotionPriceAt(i)));
            }
            return restored;
        }

        [Test]
        public void OneOptionalEncounterPerChapterWithoutRepeatsOrMarketOverlap()
        {
            var seen = new bool[22];
            for (int seed = 0; seed < 160; seed++)
            {
                var run = Start(seed);
                var ids = Field<int[]>(run, "_eventIds");
                Assert.That(ids.Distinct().Count(), Is.EqualTo(5));
                for (int i = 0; i < 5; i++)
                {
                    int wave = run.EventWave(i);
                    Assert.That(wave, Is.InRange(i * 10 + 1, i * 10 + 9));
                    Assert.That(wave % 5, Is.Not.Zero);
                    Assert.That(wave, Is.GreaterThan(1));
                    if (ids[i] == 6) Assert.That(wave + 5, Is.LessThanOrEqualTo(50));
                    seen[ids[i]] = true;
                }
            }
            Assert.That(seen.All(x => x), Is.True);
        }

        [Test]
        public void PassingAlwaysLeavesResourcesAndEffectsUntouched()
        {
            var run = Start(678);
            run.Choose(run.Opening[0]);
            for (int id = 0; id < 22; id++)
            {
                Field<int[]>(run, "_eventIds")[0] = id;
                Field<int[]>(run, "_eventWaves")[0] = 1;
                int last = run.EventChoices - 1;
                Assert.That(last, Is.InRange(1,3));
                Assert.That(run.EventChoiceTitle(last), Is.EqualTo("지나가기"));
                Assert.That(run.CanResolveEvent(last), Is.True);
                Assert.That(run.CanResolveEvent(-1) || run.CanResolveEvent(last + 1), Is.False);
                var before = (run.Mana, run.Relics.Count, run.Potions, run.Units.Count, run.HealCost);
                run.Reveal(-1);
                Assert.That(run.Cards.All(c => c == null), Is.True);
                Assert.That(run.ResolveEvent(last), Is.True);
                Assert.That(run.ResolveEvent(last), Is.False);
                Assert.That(run.EventPositive, Is.False);
                Assert.That((run.Mana, run.Relics.Count, run.Potions, run.Units.Count, run.HealCost), Is.EqualTo(before));
                Assert.That(run.EventAttackPercent, Is.EqualTo(100));
                Assert.That(run.HatchWave, Is.Zero);
                Assert.That(run.SpecialsBlocked || run.HealingLocked, Is.False);
                typeof(SiegeRun).GetField("_resolvedEvents", Private).SetValue(run, 0);
            }
        }

        [Test]
        public void RealSeededEncounterSurvivesClosingBeforeAndAfterTheChoice()
        {
            var seen = new bool[22];
            for (int seed = 1; seed <= 360 && seen.Any(v => !v); seed++)
            {
                var run = Start(seed);
                int id = Field<int[]>(run, "_eventIds")[0];
                if (seen[id]) continue;
                run.Choose(run.Offer[0]);
                // Jump only to the first scheduled wave. Have the production path populate the enemy roster.
                typeof(SiegeRun).GetProperty("Wave").SetValue(run, run.EventWave(0));
                typeof(SiegeRun).GetMethod("BeginWave", Private).Invoke(run, null);
                Assert.That(run.PendingEvent, Is.EqualTo(id));
                var restored = Resume(run);
                int option = Enumerable.Range(0, run.EventChoices).First(run.CanResolveEvent);
                Assert.That(restored.ResolveEvent(option) && run.ResolveEvent(option), Is.True);
                Assert.That(restored.CaptureProgress(), Is.EqualTo(run.CaptureProgress()));
                Assert.That(restored.EventResult, Is.EqualTo(run.EventResult));
                var done = Resume(restored);
                Assert.That(done.ResolveEvent(option), Is.False);
                done.Reveal(-1);
                if (done.AwaitingSummon) done.ConfirmSummon();
                Assert.That(done.Phase, Is.EqualTo("prepare"));
                Resume(done);
                seen[id] = true;
            }
            Assert.That(seen.All(x => x), Is.True);
        }

        [TestCase(SiegePotion.Glove, 0, 1)]
        [TestCase(SiegePotion.Copy, 0, 1)]
        [TestCase(SiegePotion.Redraw, 0, 0)]
        [TestCase(SiegePotion.RedInk, 0, 1)]
        [TestCase(SiegePotion.BlackInk, 0, 1)]
        [TestCase(SiegePotion.Stone, 1, -1)]
        [TestCase(SiegePotion.Oracle, 4, 1)]
        [TestCase(SiegePotion.Joker, 0, 12)]
        public void EditsAndConfirmationsAreExactlyOnceAcrossEveryCheckpoint(SiegePotion item, int target, int choice)
        {
            var run = Start(218);
            run.Choose(run.Opening[0]);
            Field<SiegePotion[]>(run, "_potions")[2] = item;
            typeof(SiegeRun).GetField("_hand", Private).SetValue(run, new[] {"2h","3d","5c","8s","As"});
            run.Reveal(4);
            run = Resume(run);
            run.Reveal(-1);
            Assert.That(run.Survivors, Is.Zero);
            string expected = run.SpecialPreview(2, target, choice);
            Assert.That(expected, Is.Not.Null);
            run = Resume(run);
            Assert.That(run.UseSpecial(2, target, choice), Is.True);
            run = Resume(run);
            Assert.That(run.Cards[target], Is.EqualTo(expected));
            Assert.That(run.UseSpecial(2, target, choice), Is.False);
            Assert.That(run.PotionAt(2), Is.EqualTo(SiegePotion.None));
            run.ConfirmSummon();
            Assert.That(run.Survivors, Is.GreaterThan(0));
            var before = run.CaptureProgress();
            run = Resume(run);
            run.ConfirmSummon();
            Assert.That(run.CaptureProgress(), Is.EqualTo(before));
        }

        [Test]
        public void CemeteryKeepsIndividualPaceAndDamageRemainderThroughAResume()
        {
            var run = Start(1836437668);
            run.Choose(run.Opening[0]);
            run.Reveal(-1);
            var fallen = run.Units.First(u => u.Ally);
            var pace = typeof(SiegeUnit).GetProperty("Pace", Private);
            var carry = typeof(SiegeUnit).GetProperty("Carry", Private);
            typeof(SiegeUnit).GetProperty("Hp").SetValue(fallen, 0);
            carry.SetValue(fallen, -.408);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run, 2);
            typeof(SiegeRun).GetMethod("BeginWave", Private).Invoke(run, null);
            var resumed = Resume(run);
            foreach (var state in new[] { run, resumed })
            {
                typeof(SiegeRun).GetMethod("ReturnFallen", Private).Invoke(state, null);
                var revived = state.Units.Single(u => u.Id == fallen.Id);
                Assert.That(revived.Hp, Is.EqualTo(revived.MaxHp).And.Positive);
                Assert.That(pace.GetValue(revived), Is.EqualTo(pace.GetValue(fallen)));
                Assert.That(carry.GetValue(revived), Is.EqualTo(-.408));
            }
            Assert.That(resumed.CaptureProgress(), Is.EqualTo(run.CaptureProgress()));
        }

        [Test]
        public void ExistingCampaignDoesNotStartDrawingSpecialsOrEventsMidRun()
        {
            var old = SiegeRun.Create(32, _json);
            old.Choose(old.Opening[0]);
            var run = Resume(old).EnableAdventures();
            Assert.That(run.Adventures || run.HasPendingEvent, Is.False);
            run.Reveal(-1);
            Assert.That(run.Phase, Is.EqualTo("prepare"));
        }
    }
}
