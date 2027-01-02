using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegePersonalBestTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly DateTime Start = new DateTime(2027, 1, 2, 13, 45, 0);
        private string _json, _directory, _path;
        private SiegeHistory _history;
        private SiegeCodex _book;
        private SiegeCodexStore _store;

        [OneTimeSetUp]
        public void Load() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        [SetUp]
        public void Setup()
        {
            _history = new SiegeHistory();
            _book = new SiegeCodex();
            _directory = Path.Combine(Path.GetTempPath(), "SiegeBests-" + Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_directory, "codex.json");
            _store = new SiegeCodexStore(_path);
        }

        [TearDown]
        public void Cleanup()
        {
            if (!Directory.Exists(_directory)) return;
            foreach (var file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }

        private static void Set(object target, string key, object value) =>
            target.GetType().GetProperty(key, Private | BindingFlags.Public).SetValue(target, value);

        private SiegeRun Begin(bool legacy = false, int difficulty = 3)
        {
            var run = SiegeRun.CreateForProfile(11, _json, null, null, difficulty: difficulty).EnableAdventures();
            if (!legacy) run.EnableVeterans();
            run.Choose(run.Offer[0]);
            return run;
        }

        private static SiegeUnit Add(SiegeRun run, string key, int wave, int kills, int dealt,
            int taken = 0, int blocked = 0, int survival = 0)
        {
            Set(run, "Wave", wave);
            var unit = (SiegeUnit)typeof(SiegeRun).GetMethod("Spawn", Private).Invoke(run, new object[] { key, -1 });
            foreach (var (name, value) in new[] { ("Kills", kills), ("Dealt", dealt), ("Taken", taken), ("Blocked", blocked) })
                typeof(SiegeUnit).GetField(name, Private).SetValue(unit, value);
            Set(unit, "BestSurvival", survival);
            return unit;
        }

        private SiegeRecord Settle(SiegeRun run, int minute, bool won = false)
        {
            Set(run, "Wave", 50);
            if (!won) foreach (var unit in run.Participants) Set(unit, "Hp", 0);
            Set(run, "Phase", won ? "won" : "lost");
            Assert.That(_history.Add(run, Start.AddMinutes(minute)), Is.True);
            Assert.That(_history.IsValid(), Is.True);
            return _history.Records[0];
        }

        private SiegePersonalBest Best(SiegeBestStat kind, int species = 0) => _book.PersonalBests.Get(species, kind);

        [Test]
        public void SeparateIndividualsCanHoldEachMetricAcrossLossesAndWins()
        {
            var loss = Begin();
            var striker = Add(loss, "h0", 1, 12, 180, 40, 4, 8);
            var hitter = Add(loss, "h0", 3, 7, 320, 80, 2, 5);
            var defender = Add(loss, "h0", 9, 2, 20, 36, 52, 1);
            var other = Add(loss, "s9", 10, 0, 0);
            var first = Settle(loss, 0);
            Assert.That(_book.RecordResult(first), Is.True);
            Assert.That(_book.RecordResult(first), Is.False);
            var win = Begin(difficulty: 12);
            var survivor = Add(win, "h0", 11, 12, 210, 60, 15, 40);
            Assert.That(_book.RecordResult(Settle(win, 1, true)), Is.True);
            var kills = Best(SiegeBestStat.Kills);
            Assert.That((kills.Value, kills.FighterId, kills.Ended, kills.Won), Is.EqualTo((12, striker.Id, Start, false)));
            Assert.That(Best(SiegeBestStat.Damage).Value, Is.EqualTo(320));
            Assert.That(Best(SiegeBestStat.Damage).FighterId, Is.EqualTo(hitter.Id));
            Assert.That(Best(SiegeBestStat.Defense).Value, Is.EqualTo(88));
            Assert.That(Best(SiegeBestStat.Defense).FighterId, Is.EqualTo(defender.Id));
            var streak = Best(SiegeBestStat.Survival);
            Assert.That((streak.Value, streak.FighterId, streak.SummonedAt, streak.Difficulty, streak.Won),
                Is.EqualTo((40, survivor.Id, 11, 12, true)));
            Assert.That(Best(SiegeBestStat.Kills, 39).FighterId, Is.EqualTo(other.Id));
            Assert.That(Best(SiegeBestStat.Survival, 39).Value, Is.Zero);
            Assert.That(Best(SiegeBestStat.Survival, 1), Is.Null);
            Assert.That(_book.Career.Summons(0), Is.EqualTo(4));
            Assert.That(_book.Career.Damage(0), Is.EqualTo(730));
        }

        [Test]
        public void OldReportsAndReceiptedJourneysMigrateWithoutRecountingTotals()
        {
            var old = Begin(legacy: true);
            Add(old, "h0", 1, 25, 900);
            Add(old, "c3", 2, 3, 90);
            Settle(old, 0);
            var current = Begin();
            Add(current, "h0", 2, 25, 400, survival: 14);
            Assert.That(_book.RecordCareer(Settle(current, 1, true)), Is.True);
            Assert.That(_store.Save(_book), Is.True);
            // Remove only the optional field to mimic a real v28 profile with existing receipts.
            string json = File.ReadAllText(_path);
            string v28 = Regex.Replace(json, @"""PersonalBests"":\{""Holders"":\[[^\]]*\]\},", "");
            Assert.That(v28, Is.Not.EqualTo(json));
            File.WriteAllText(_path, v28);
            _book = _store.Load();
            Assert.That(_book.Career.Summons(0), Is.EqualTo(1));
            Assert.That(_book.RecoverResults(_history.Records), Is.True);
            Assert.That(_book.RecoverResults(_history.Records), Is.False);
            Assert.That(Best(SiegeBestStat.Kills).Ended, Is.EqualTo(Start));
            Assert.That(Best(SiegeBestStat.Damage).Value, Is.EqualTo(900));
            Assert.That(Best(SiegeBestStat.Survival).Value, Is.EqualTo(14));
            Assert.That(Best(SiegeBestStat.Survival, 13), Is.Null);
            Assert.That(Best(SiegeBestStat.Kills, 13).Value, Is.EqualTo(3));
            Assert.That(_book.Career.Summons(0), Is.EqualTo(1));
            Assert.That(_book.Career.Damage(0), Is.EqualTo(400));
            Assert.That(_book.Career.Summons(13), Is.Zero);
            Assert.That(_book.KnowsUnit("c3"), Is.True);
        }

        [Test]
        public void MaximaSurviveEvictionBackupAndAQueuedSave()
        {
            var high = Begin();
            Add(high, "h0", 1, 50, 5000, 41, 42, 37);
            _book.RecordResult(Settle(high, 0));
            var pending = _store.SaveAsync(_book);
            for (int i = 1; i <= 51; i++)
            {
                var later = Begin();
                Add(later, "h0", 2, 1, 50, 0, i + 40, 4);
                _book.RecordResult(Settle(later, i));
            }
            Assert.That(_history.Records.Count, Is.EqualTo(50));
            Assert.That(pending.GetAwaiter().GetResult(), Is.True);
            Assert.That(_store.Load().PersonalBests.Get(0, SiegeBestStat.Defense).Value, Is.EqualTo(83));
            Assert.That(_store.Save(_book), Is.True);
            _book = _store.Load();
            Assert.That(_book.RecoverResults(_history.Records), Is.False);
            Assert.That(Best(SiegeBestStat.Defense).Value, Is.EqualTo(91));
            Assert.That(Best(SiegeBestStat.Damage).Ended, Is.EqualTo(Start));
            Assert.That(Best(SiegeBestStat.Survival).Value, Is.EqualTo(37));
            Assert.That(_store.Save(_book), Is.True);
            var damaged = File.ReadAllText(_path).Replace("\"Value\":5000", "\"Value\":-1");
            Assert.That(damaged, Does.Contain("\"Value\":-1"));
            File.WriteAllText(_path, damaged);
            _book = _store.Load();
            Assert.That(Best(SiegeBestStat.Damage).Value, Is.EqualTo(5000));
            Assert.That(_book.Career.Summons(0), Is.EqualTo(52));
        }

        [Test]
        public void AllFortySpeciesAndLargestCountersFitTheSavedBook()
        {
            var run = Begin();
            foreach (char suit in "hcds")
                for (int rank = 0; rank < 10; rank++)
                    Add(run, suit.ToString() + rank, 1, int.MaxValue, int.MaxValue, int.MaxValue - 1, 1, 50);
            _book.RecordResult(Settle(run, 0, true));
            Assert.That(_store.Save(_book), Is.True);
            _book = _store.Load();
            for (int i = 0; i < 40; i++)
            {
                Assert.That(Best(SiegeBestStat.Kills, i).Value, Is.EqualTo(int.MaxValue));
                Assert.That(Best(SiegeBestStat.Damage, i).Value, Is.EqualTo(int.MaxValue));
                Assert.That(Best(SiegeBestStat.Defense, i).Value, Is.EqualTo(int.MaxValue));
                Assert.That(Best(SiegeBestStat.Survival, i).Value, Is.EqualTo(50));
            }
        }

        [Test]
        public void PracticeAndFailedRetryCountersCannotPublishABest()
        {
            var lesson = SiegeRun.CreatePractice(_json);
            Set(lesson, "Phase", "won");
            Assert.That(_history.Add(lesson, Start), Is.False);
            var run = Begin();
            run.Reveal(-1);
            run.EnableMobileRewards();
            foreach (var unit in run.Participants) Set(unit, "Hp", 1);
            run.Fight();
            Assert.That(_history.Add(run, Start), Is.False);
            var hero = run.Participants[0];
            typeof(SiegeUnit).GetField("Dealt", Private).SetValue(hero, 9999);
            foreach (var ally in run.Participants) Set(ally, "Hp", 0);
            run.Tick(5);
            Assert.That(run.CanMobileRevive, Is.True);
            Assert.That(_history.Add(run, Start), Is.False);
            Assert.That(run.TryMobileRevive(), Is.True);
            Assert.That(hero.DamageDealt, Is.Zero);
            Assert.That(_book.RecoverResults(_history.Records), Is.False);
            int id = "hcds".IndexOf(hero.Key[0]) * 10 + hero.Key[1] - '0';
            Assert.That(Best(SiegeBestStat.Damage, id), Is.Null);
            run.Fight();
            typeof(SiegeUnit).GetField("Dealt", Private).SetValue(hero, 3);
            foreach (var ally in run.Participants) Set(ally, "Hp", 0);
            run.Tick(5);
            Assert.That(run.Phase, Is.EqualTo("lost"));
            Assert.That(_history.Add(run, Start.AddMinutes(1)), Is.True);
            Assert.That(_book.RecordResult(_history.Records[0]), Is.True);
            Assert.That(Best(SiegeBestStat.Damage, id).Value, Is.EqualTo(3));
        }
    }
}
