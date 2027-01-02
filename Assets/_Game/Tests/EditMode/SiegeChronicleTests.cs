using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeChronicleTests
    {
        private string _json;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [OneTimeSetUp]
        public void ReadData() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private SiegeRun Start(int seed = 218) =>
            SiegeRun.CreateForProfile(seed, _json, null, null, difficulty: 0).EnableAdventures().EnableVeterans();

        private static FieldInfo Field(string name) => typeof(SiegeRun).GetField(name, Private);
        private static void Call(SiegeRun run, string name) =>
            typeof(SiegeRun).GetMethod(name, Private).Invoke(run, null);

        private SiegeRun Resume(SiegeRun run)
        {
            var data = run.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(_json, data, out var copy), Is.True,
                $"wave {run.Wave} phase {run.Phase}, events {run.EncounterLog.Count}");
            Assert.That(copy.CaptureProgress(), Is.EqualTo(data));
            return copy;
        }

        private static void Prepare(SiegeRun run)
        {
            while (run.Phase == "offer") run.Choose(run.IsMarket ? -1 : run.Offer[0]);
            if (run.HasPendingEvent) Assert.That(run.ResolveEvent(run.EventChoices - 1), Is.True);
            run.Reveal(-1);
            run.ConfirmSummon();
            Assert.That(run.Phase, Is.EqualTo("prepare"));
        }

        // Force only the outcome. Use the real victory, offer, next wave and checkpoint handlers.
        private static void Win(SiegeRun run)
        {
            run.Fight();
            // SimulateStep removes fallen fighters before entering the victory delay.
            ((System.Collections.Generic.List<SiegeUnit>)Field("_units").GetValue(run)).RemoveAll(u => !u.Ally || u.Hp <= 0);
            if (run.Wave % 10 == 0) Field("_kingDefeated").SetValue(run, true);
            Call(run, "FinishWave");
        }

        [Test]
        public void LegacyAndPracticeKeepTheirRulesAndOriginalCheckpointVersion()
        {
            var old = SiegeRun.Create(1, _json).EnableAdventures();
            Assert.That(old.CaptureProgress()[3], Is.EqualTo(4));
            Prepare(old);
            old = Resume(old).EnableVeterans();
            Assert.That(old.Veterans, Is.False);
            Win(old);
            Assert.That(Resume(old).Participants[0].BestSurvival, Is.Zero);
            Assert.That(SiegeRun.CreatePractice(_json).EnableAdventures().EnableVeterans().Veterans, Is.False);
            var current = Resume(Start());
            Assert.That(current.CaptureProgress()[3], Is.EqualTo(5));
            Assert.That(current.Veterans, Is.True);
        }

        [Test]
        public void EachCompletedWaveCountsOnceEvenAtEliteOffersAndFinalVictory()
        {
            var run = Start();
            int best = -1;
            for (int wave = 1; wave <= 50; wave++)
            {
                Prepare(run);
                best = Math.Max(best, run.Rank);
                run = Resume(run);
                Assert.That(run.BestHandRank, Is.EqualTo(best));
                Assert.That(run.Participants[0].Survived, Is.EqualTo(wave - 1));
                Win(run);
                Assert.That(run.Participants[0].Survived, Is.EqualTo(wave));
                if (wave < 50) run = Resume(run);
            }
            Assert.That(run.Phase, Is.EqualTo("won"));
            Assert.That(run.Participants[0].BestSurvival, Is.EqualTo(50));
            Assert.That(run.EncounterLog.Count, Is.EqualTo(5));
            Assert.That(run.EncounterLog.All(v => v.Passed && !v.Positive && v.Option == "지나가기"), Is.True);
        }

        [Test]
        public void DifferentRoundRevivalKeepsPersonalBestButRestartsStreak()
        {
            var run = Start();
            for (int i = 0; i < 3; i++) { Prepare(run); Win(run); }
            Prepare(run);
            int id = run.Participants[0].Id;
            typeof(SiegeUnit).GetProperty("Hp").SetValue(run.Participants[0], 0);
            Win(run);
            run = Resume(run);
            Assert.That(run.Participants[0].Survived, Is.Zero);
            Call(run, "ReturnFallen");
            Prepare(run);
            run = Resume(run);
            Win(run);
            var ally = run.Participants.Single(unit => unit.Id == id);
            Assert.That((ally.Survived, ally.BestSurvival), Is.EqualTo((1, 3)));
        }

        [Test]
        public void MobileRetryReplaysNeitherHandNorSurvival()
        {
            var run = Start();
            run.EnableMobileRewards();
            Prepare(run);
            Win(run);
            Prepare(run);
            int best = run.BestHandRank;
            run.Fight();
            foreach (var ally in run.Participants) typeof(SiegeUnit).GetProperty("Hp").SetValue(ally, 0);
            Call(run, "FinishWave");
            Assert.That(run.TryMobileRevive(), Is.True);
            run = Resume(run);
            Assert.That(run.Participants[0].Survived, Is.EqualTo(1));
            Assert.That(run.BestHandRank, Is.EqualTo(best));
            Win(run);
            Assert.That(run.Participants[0].Survived, Is.EqualTo(2));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RoyalCountsOnlyWhenSpecialChangesTheHandAndSummonIsConfirmed(bool changed)
        {
            var run = Start();
            run.Choose(run.Offer[0]);
            ((SiegePotion[])Field("_potions").GetValue(run))[2] = SiegePotion.Stone;
            Field("_hand").SetValue(run, new[] { changed ? "9s" : "Ts", "Js", "Qs", "Ks", "As" });
            run.Reveal(-1);
            if (changed) Assert.That(run.UseSpecial(2, 0, 1), Is.True);
            run = Resume(run);
            Assert.That((run.BestHandRank, run.SpecialRoyal, run.MagicUses.Sum()), Is.EqualTo((-1, false, 0)));
            run.ConfirmSummon();
            run = Resume(run);
            run.ConfirmSummon();
            Assert.That(run.MagicUses.Sum(), Is.EqualTo(changed ? 1 : 0));
            Assert.That(run.MagicUses[(int)SiegePotion.Stone - (int)SiegePotion.Glove], Is.EqualTo(changed ? 1 : 0));
            Assert.That((run.BestHandRank, run.SpecialRoyal), Is.EqualTo((9, changed)));
        }

        [Test]
        public void AllEncounterChoicesRetainTheirLabelsAndOutcomeWithoutRepaying()
        {
            var seen = new bool[22];
            for (int seed = 1; seed <= 360 && seen.Any(v => !v); ++seed)
            {
                var run = Start(seed);
                int id = ((int[])Field("_eventIds").GetValue(run))[0];
                if (seen[id]) continue;
                while (run.Wave < run.EventWave(0)) { Prepare(run); Win(run); }
                int option = Enumerable.Range(0, run.EventChoices).First(run.CanResolveEvent);
                string name = run.EventTitle, label = run.EventChoiceTitle(option);
                Assert.That(run.ResolveEvent(option), Is.True);
                var restored = Resume(run);
                Assert.That(restored.ResolveEvent(option), Is.False);
                var visit = restored.EncounterLog.Single();
                Assert.That((visit.Id, visit.Wave, visit.Choice), Is.EqualTo((id, run.Wave, option)));
                Assert.That((visit.Title, visit.Option, visit.Result, visit.Positive),
                    Is.EqualTo((name, label, run.EventResult, run.EventPositive)));
                Assert.That(restored.Mana, Is.EqualTo(run.Mana));
                seen[id] = true;
            }
            Assert.That(seen.All(x => x), Is.True);
        }

        [Test]
        public void RejectsImpossibleStreakEvenWhenChecksumMatches()
        {
            var run = Start();
            Prepare(run);
            var data = run.CaptureProgress();
            data[data.Length - 5] = 50;
            var checksum = (uint)typeof(SiegeRun).GetMethod("Checksum", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { data, data.Length - 4 });
            BitConverter.GetBytes(checksum).CopyTo(data, data.Length - 4);
            Assert.That(SiegeRun.TryRestoreProgress(_json, data, out _), Is.False);
        }
    }
}
