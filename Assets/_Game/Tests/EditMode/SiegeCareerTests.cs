using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeCareerTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly DateTime Ended = new DateTime(2027, 1, 1);
        private string _json;
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void Load()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            _balance = SiegeBalance.Parse(_json);
        }

        private static void Set(object target, string name, object value) =>
            target.GetType().GetProperty(name, Private | BindingFlags.Public).SetValue(target, value);

        private static void AddFighter(SiegeRun run, string key, int damage, int survival, bool alive)
        {
            var unit = (SiegeUnit)typeof(SiegeRun).GetMethod("Spawn", Private)
                .Invoke(run, new object[] { key, -1 });
            typeof(SiegeUnit).GetField("Dealt", Private).SetValue(unit, damage);
            Set(unit, "BestSurvival", survival);
            if (!alive) Set(unit, "Hp", 0);
        }

        // Exercise real visit, settlement and validation code with controlled combat totals.
        private SiegeRecord Settle(SiegeHistory history, int streak, bool royal = false, bool won = true)
        {
            var run = SiegeRun.Create(11, _json).EnableAdventures().EnableVeterans();
            run.Choose(run.Offer[0]);
            AddFighter(run, "h0", int.MaxValue, streak, won);
            AddFighter(run, "h0", 5, 1, false);
            AddFighter(run, "s9", 70, 2, false);
            Set(run, "Wave", run.EventWave(0));
            Assert.That(run.ResolveEvent(run.EventChoices - 1), Is.True);
            Assert.That(run.EncounterLog.Single().Passed, Is.True);
            run.MagicUses[(int)SiegePotion.Stone - (int)SiegePotion.Glove] = 2;
            Set(run, "BestHandRank", 9);
            Set(run, "SpecialRoyal", royal);
            Set(run, "Wave", 50);
            Set(run, "Phase", won ? "won" : "lost");
            Assert.That(history.Add(run, Ended, 12, 15), Is.True);
            Assert.That(history.Add(run, Ended), Is.False);
            Assert.That(history.IsValid(), Is.True);
            return history.Records[0];
        }

        [Test]
        public void CareerOutlivesFiftyReportsAndCountsEachWinningSpeciesOnce()
        {
            var book = new SiegeCodex();
            var history = new SiegeHistory();
            for (int i = 0; i < 52; i++)
            {
                var row = Settle(history, 10, won: i % 2 == 0);
                Assert.That(book.RecordCareer(row), Is.True);
                Assert.That(book.RecordCareer(row), Is.False);
            }
            Assert.That(history.Records.Count, Is.EqualTo(50));
            Assert.That(book.RecoverCareer(history.Records), Is.False);
            var totals = book.Career;
            Assert.That(totals.Summons(0), Is.EqualTo(104));
            Assert.That(totals.Damage(0), Is.EqualTo(52 * ((long)int.MaxValue + 5)));
            Assert.That(totals.Wins(0), Is.EqualTo(26));
            Assert.That(totals.Summons(39), Is.EqualTo(52));
            Assert.That(totals.Damage(39), Is.EqualTo(52 * 70));
            Assert.That(totals.Wins(39), Is.EqualTo(26));
            Assert.That(totals.Summons(1), Is.Zero);
            Assert.That(totals.UsedCards, Is.EqualTo(1));
            Assert.That(totals.CardUses(5), Is.EqualTo(104));
            Assert.That(totals.VisitedEvents, Is.EqualTo(1));
            Assert.That(totals.Visits(history.Records[0].VisitIds.Single()), Is.EqualTo(52));
        }

        [Test]
        public void OneFightersLongestStreakUnlocksEachTierAndOnlyAnEditedRoyalQualifies()
        {
            var book = new SiegeCodex();
            var history = new SiegeHistory();
            foreach (int best in new[] { 9, 10, 19, 20, 29, 30 })
            {
                Assert.That(book.RecordCareer(Settle(history, best, won: false)), Is.True);
                var achievements = new SiegeAchievements(book, _balance);
                for (int tier = 1; tier <= 3; tier++)
                {
                    var progress = achievements[11 + tier];
                    Assert.That(progress.Value, Is.EqualTo(Math.Min(best, tier * 10)));
                    Assert.That(progress.Complete, Is.EqualTo(best >= tier * 10));
                }
                Assert.That(achievements[15].Complete, Is.False);
            }
            Assert.That(book.RecordCareer(Settle(history, 4, royal: true)), Is.True);
            Assert.That(new SiegeAchievements(book, _balance)[15].Complete, Is.True);
            Assert.That(book.Career.BestSurvival, Is.EqualTo(30));
        }

        [Test]
        public void PracticeAndOldReportsDoNotCreateNewObservations()
        {
            var book = new SiegeCodex();
            var history = new SiegeHistory();
            var practice = SiegeRun.CreatePractice(_json).EnableAdventures().EnableVeterans();
            Set(practice, "Phase", "won");
            Assert.That(history.Add(practice, Ended), Is.False);
            var old = SiegeRun.Create(11, _json).EnableAdventures();
            old.Choose(old.Offer[0]);
            AddFighter(old, "h0", 100, 0, false);
            Set(old, "Phase", "lost");
            Assert.That(history.Add(old, Ended), Is.True);
            Assert.That(book.RecordCareer(history.Records[0]), Is.False);
            Assert.That(book.RecoverCareer(history.Records), Is.False);
            Assert.That(book.Career.Summons(0), Is.Zero);
            Assert.That(book.DiscoveredMonsters, Is.Zero);
        }

        [Test]
        public void LegacyUpgradeAsyncSnapshotAndBackupReplayUseStableRunIds()
        {
            string directory = Path.Combine(Path.GetTempPath(), "SiegeCareer-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(directory, "book.json");
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(path, "{\"Version\":1,\"Units\":[\"c4\"],\"Relics\":[9],\"HighestDifficulty\":3}");
                var store = new SiegeCodexStore(path);
                var book = store.Load();
                var history = new SiegeHistory();
                Assert.That(book.Career.Summons(14), Is.Zero);
                Assert.That(book.RecordCareer(Settle(history, 12)), Is.True);
                var save = store.SaveAsync(book);
                var next = Settle(history, 30, royal: true);
                Assert.That(book.RecordCareer(next), Is.True);
                Assert.That(save.GetAwaiter().GetResult(), Is.True);
                Assert.That(store.Load().Career.Summons(0), Is.EqualTo(2));
                Assert.That(store.Save(book), Is.True);
                var valid = store.Load();
                Assert.That(valid.Career.SpecialRoyal, Is.True);
                Assert.That(valid.RecordCareer(next), Is.False);
                Assert.That(valid.Career.Damage(0), Is.EqualTo(book.Career.Damage(0)));
                var damaged = File.ReadAllText(path).Replace("\"BestSurvival\":30", "\"BestSurvival\":51");
                File.WriteAllText(path, damaged);
                var recovered = store.Load();
                Assert.That(recovered.Career.BestSurvival, Is.EqualTo(12));
                Assert.That(recovered.RecoverCareer(history.Records), Is.True);
                Assert.That(recovered.RecoverCareer(history.Records), Is.False);
                Assert.That(recovered.Career.Summons(0), Is.EqualTo(4));
                Assert.That(recovered.Career.SpecialRoyal, Is.True);
                Assert.That(recovered.KnowsUnit("c4") && recovered.KnowsRelic(9), Is.True);
                Assert.That(recovered.HighestDifficulty, Is.EqualTo(3));
                Assert.That(store.Save(recovered), Is.True);
                Assert.That(store.Load().RecoverCareer(history.Records), Is.False);
            }
            finally
            {
                foreach (var file in Directory.GetFiles(directory)) File.Delete(file);
                Directory.Delete(directory);
            }
        }
    }
}
