using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeVeteranHistoryTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly DateTime End = new DateTime(2027, 1, 1);
        private string _json;

        [OneTimeSetUp]
        public void Load() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private static void Set(object o, string key, object value) =>
            o.GetType().GetProperty(key, Private | BindingFlags.Public).SetValue(o, value);

        private static SiegeUnit Spawn(SiegeRun run, string key) =>
            (SiegeUnit)typeof(SiegeRun).GetMethod("Spawn", Private).Invoke(run, new object[] { key, -1 });

        private static SiegeHistory RoundTrip(SiegeHistory history)
        {
            Assert.That(history.IsValid(), Is.True);
            var serializer = new DataContractJsonSerializer(typeof(SiegeHistory));
            using var stream = new MemoryStream();
            serializer.WriteObject(stream, history);
            stream.Position = 0;
            var copy = (SiegeHistory)serializer.ReadObject(stream);
            Assert.That(copy.IsValid(), Is.True);
            return copy;
        }

        [Test]
        public void OnlyNewRunsHaveObservationsAndTheEarlierFighterWinsATie()
        {
            var history = new SiegeHistory();
            var old = SiegeRun.Create(7, _json).EnableAdventures();
            Set(old, "Phase", "lost");
            Assert.That(history.Add(old, End), Is.True);
            var run = SiegeRun.Create(7, _json).EnableAdventures().EnableVeterans();
            var a = Spawn(run, "s8");
            var b = Spawn(run, "s8");
            var c = Spawn(run, "h9");
            void Total(SiegeUnit unit, string key, int value) =>
                typeof(SiegeUnit).GetField(key, Private).SetValue(unit, value);
            Total(a, "Dealt", int.MaxValue);
            Total(a, "Taken", 8);
            Total(a, "Blocked", 12);
            Total(b, "Dealt", int.MaxValue);
            Total(b, "Taken", 20);
            Set(a, "BestSurvival", 7);
            Set(b, "BestSurvival", 21);
            Set(c, "BestSurvival", 21);
            foreach (var u in run.Participants) Set(u, "Hp", 0);
            Set(run, "Wave", 30);
            Set(run, "Phase", "lost");
            Assert.That(history.Add(run, End, SiegeAchievements.Count, 0), Is.False);
            Assert.That(history.Add(run, End, 15, 14), Is.True);
            Assert.That(history.Add(run, End), Is.False);
            var records = RoundTrip(history).Records;
            Assert.That(records.Count, Is.EqualTo(2));
            Assert.That(records[0].JourneyId, Is.EqualTo(history.Records[0].JourneyId));
            Assert.That(records[0].TitleId, Is.EqualTo(15));
            Assert.That(records[0].BackId, Is.EqualTo(14));
            Assert.That(records[0].Mvp.Id, Is.EqualTo(a.Id));
            Assert.That(records[0].Mvp.Contribution, Is.EqualTo((long)int.MaxValue + 20));
            Assert.That(records[0].LongestSurvivor.Id, Is.EqualTo(b.Id));
            Assert.That(records[0].LongestSurvivor.BestSurvival, Is.EqualTo(21));
            Assert.That(records[1].HasJourney, Is.False);
            Assert.That(records[1].JourneyId, Is.Null);
            Assert.That(records[1].BestHandRank, Is.EqualTo(-1));
            Assert.That(records[1].Mvp, Is.Null);
            Assert.That(records[1].LongestSurvivor, Is.Null);
        }

        [Test]
        public void RecordsVisitedEventsIncludingPassesAndOnlyConfirmedSpecials()
        {
            var run = SiegeRun.Create(7, _json).EnableAdventures().EnableVeterans();
            run.Choose(run.Offer[0]);
            var ids = (int[])typeof(SiegeRun).GetField("_eventIds", Private).GetValue(run);
            ids[0] = 5;
            ids[1] = 20;
            Set(run, "Wave", run.EventWave(0));
            Assert.That(run.ResolveEvent(0), Is.True);
            string result = run.EventResult;
            Set(run, "Wave", run.EventWave(1));
            Assert.That(run.ResolveEvent(3), Is.True);
            var potions = (SiegePotion[])typeof(SiegeRun).GetField("_potions", Private).GetValue(run);
            potions[0] = SiegePotion.Stone;
            typeof(SiegeRun).GetField("_hand", Private).SetValue(run, new[] { "9s", "Js", "Qs", "Ks", "As" });
            run.Reveal(-1);
            Assert.That(run.UseSpecial(0, 0, 1), Is.True);
            Assert.That(run.MagicUses.Sum(), Is.Zero);
            run.ConfirmSummon();
            Set(run, "Phase", "lost");
            var relics = (List<int>)run.Relics;
            relics.Clear();
            relics.AddRange(Enumerable.Range(0, 18));
            var history = new SiegeHistory();
            Assert.That(history.Add(run, End), Is.True);
            Array.Clear(run.MagicUses, 0, run.MagicUses.Length);
            var saved = RoundTrip(history);
            var r = saved.Records[0];
            Assert.That(r.VisitIds, Is.EqualTo(new[] { 5, 20 }));
            Assert.That(r.Visits[0].Wave, Is.EqualTo(run.EventWave(0)));
            Assert.That(r.Visits[0].Result, Is.EqualTo(result));
            Assert.That(r.Visits[0].Passed, Is.False);
            Assert.That(r.Visits[1].Passed, Is.True);
            Assert.That(r.Visits[1].Option, Is.EqualTo("지나가기"));
            Assert.That(r.Visits[1].Choice, Is.EqualTo(3));
            Assert.That(r.BestHandRank, Is.EqualTo(9));
            Assert.That(r.SpecialRoyal, Is.True);
            Assert.That(r.MagicUses.Sum(), Is.EqualTo(1));
            int stone = (int)SiegePotion.Stone - (int)SiegePotion.Glove;
            Assert.That(r.MagicUses[stone], Is.EqualTo(1));
            Assert.That(r.SynergyTiers, Is.EqualTo(Enumerable.Range(0, 8).Select(i => SiegeHand.SynergyTier(run.SynergyCount(i)))));
            r.MagicUses[stone] = 51;
            Assert.That(saved.IsValid(), Is.False);
            r.MagicUses[stone] = 1;
            Set(r.Visits[0], "Wave", r.Visits[1].Wave);
            Assert.That(saved.IsValid(), Is.False);
        }

        [TestCase(20, false)]
        [TestCase(30, false)]
        [TestCase(30, true)]
        [TestCase(40, false)]
        public void ReviewPersistsTheOpeningThatWasActuallyPlayed(int wave, bool freeze)
        {
            var run = SiegeRun.Create(11, _json).EnableAdventures().EnableVeterans();
            run.Choose(run.Offer[0]);
            Set(run, "Wave", wave);
            typeof(SiegeRun).GetMethod("BeginWave", Private).Invoke(run, null);
            run.Choose(-1);
            run.Reveal(-1);
            ((List<int>)run.Relics).Clear();
            foreach (var unit in run.Units.Where(u => u.Ally))
            {
                Set(unit, "Hp", 1);
                Set(unit, "PosX", SiegeRun.StormRearX);
                Set(unit, "PosY", SiegeRun.EliteCenterY);
            }
            if (freeze)
            {
                var potions = (SiegePotion[])typeof(SiegeRun).GetField("_potions", Private).GetValue(run);
                potions[0] = SiegePotion.Frost;
                Assert.That(run.TogglePotionReservation(0), Is.True);
            }
            run.Fight();
            run.Tick(240);
            var history = new SiegeHistory();
            Assert.That(history.Add(run, End), Is.True, run.Phase);
            var review = RoundTrip(history).Records[0].LastBattle;
            Assert.That(review.VeteranPattern, Is.EqualTo(wave));
            Assert.That(review.Allies.Any(a => a.InDanger), Is.True);
            Assert.That(review.OpeningFrozen, Is.EqualTo(freeze));
            Assert.That(review.DangerHits, Is.LessThanOrEqualTo(review.Allies.Count(a => a.InDanger)));
            if (freeze) Assert.That(review.DangerHits, Is.Zero);
            if (wave == 30)
            {
                Assert.That(review.DangerHits, Is.EqualTo(run.AmbushHits));
                Assert.That(review.AmbushHalfWidth, Is.EqualTo(run.AmbushHalfWidth));
            }
            else Assert.That(review.DangerHits, Is.Positive);
        }
    }
}
