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
    public sealed class SiegeHistoryTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly DateTime End = new DateTime(2026, 12, 31, 15, 10, 40, DateTimeKind.Local);
        private string _json;
        private SiegeRun _run;
        private SiegeHistory _history;

        [OneTimeSetUp]
        public void Load() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        [SetUp]
        public void Start()
        {
            _history = new SiegeHistory();
            _run = SiegeRun.CreateForProfile(11, _json, null, null, difficulty: 12);
            Field<List<SiegeUnit>>("_units").Clear();
        }

        private T Field<T>(string name) => (T)typeof(SiegeRun).GetField(name, Private).GetValue(_run);
        private object Invoke(string name, params object[] args) =>
            typeof(SiegeRun).GetMethod(name, Private).Invoke(_run, args);
        private static void Set(object subject, string property, object value) =>
            subject.GetType().GetProperty(property, Private | BindingFlags.Public).SetValue(subject, value);
        private SiegeUnit Spawn(string key) => (SiegeUnit)Invoke("Spawn", key, -1);

        private SiegeRecord Finish()
        {
            Set(_run, "Phase", "lost");
            Assert.That(_history.Add(_run, End), Is.True);
            Assert.That(_history.IsValid(), Is.True);
            return _history.Records[0];
        }

        [Test]
        public void FinalBattleSettlesOnceWithoutAnExtraRelic()
        {
            Assert.That(_history.Add(null, End), Is.False);
            Assert.That(_history.Add(_run, End), Is.False);
            var lesson = SiegeRun.CreatePractice(_json);
            Set(lesson, "Phase", "lost");
            Assert.That(_history.Add(lesson, End), Is.False);
            int last = _run.Offer[0];
            _run.Choose(last);
            Set(_run, "Wave", 50);
            Assert.That(_history.Add(_run, End), Is.False);
            typeof(SiegeRun).GetField("_kingDefeated", Private).SetValue(_run, true);
            Spawn("h3");
            Invoke("FinishWave");
            Assert.That(_run.Offer, Is.Empty);
            Assert.That(_history.Add(_run, End), Is.True);
            Assert.That(_history.Add(_run, End), Is.False);
            var result = _history.Records.Single();
            Assert.That(result.Won, Is.True);
            Assert.That(result.Wave, Is.EqualTo(50));
            Assert.That(result.Difficulty, Is.EqualTo(12));
            Assert.That(result.Relics, Is.EqualTo(new[] { last }));
            Assert.That(result.Survivors, Is.EqualTo(_run.Survivors));
        }

        [Test]
        public void SplashKillsUseActualHpAndPotionsAreSeparate()
        {
            // Golems do not rely on the red moon multiplier set by StartBattle.
            var attacker = Spawn("d3");
            var sameKind = Spawn("d3");
            var first = Spawn("knight");
            var other = Spawn("mage");
            Set(first, "Hp", 2);
            Set(other, "Hp", 1);
            Invoke("Strike", attacker, first);
            var third = Spawn("guard");
            Set(third, "Hp", 4);
            Invoke("DamageWithPotion", third, 1d, "potionFire");
            var result = Finish();
            Assert.That(result.PotionDamage, Is.EqualTo(4));
            Assert.That(result.Fighters.Length, Is.EqualTo(2));
            Assert.That(result.Fighters[0].Id, Is.EqualTo(attacker.Id));
            Assert.That(result.Fighters[0].Dealt, Is.EqualTo(3));
            Assert.That(result.Fighters[0].Kills, Is.EqualTo(2));
            Assert.That(result.Fighters[1].Id, Is.EqualTo(sameKind.Id));
            Assert.That(result.Fighters[1].Dealt, Is.Zero);
        }

        [Test]
        public void FrontGuardPotionBossAndShieldCountHpAtRiskExactlyOnce()
        {
            Set(_run, "Wave", 30);
            var boss = Spawn("king");
            Set(boss, "Damage", 100d);
            typeof(SiegeRun).GetField("_boss", Private).SetValue(_run, boss);
            var golem = Spawn("d9");
            typeof(SiegeRun).GetField("_potionTicks", Private).SetValue(_run, 20);
            Invoke("BossDamage", boss, golem, 1d);
            int lost = golem.MaxHp - golem.Hp;
            Assert.That(lost, Is.EqualTo(36));
            Field<List<int>>("_relics").Add(4);
            Set(golem, "Hp", 3);
            Invoke("Strike", boss, golem);
            Invoke("Strike", boss, golem);
            Assert.That(golem.Hp, Is.EqualTo(3));
            var row = Finish().Fighters.Single();
            Assert.That(row.Wave, Is.EqualTo(30));
            Assert.That(row.Taken, Is.EqualTo(lost));
            Assert.That(row.Blocked, Is.EqualTo(100 - lost + 3 + 3));
        }

        [Test]
        public void AnchorProtectsOneAllyPerBattleAndRecordsOnlyActualDamage()
        {
            Field<List<int>>("_relics").Add(32);
            var first = Spawn("h2");
            var second = Spawn("h3");
            var saves = new List<int>();
            _run.RelicTriggered += e => { if (e.RelicId == 32) saves.Add(e.UnitId); };
            Set(first, "Hp", 5);
            Set(second, "Hp", 3);
            Invoke("Receive", first, 2d);
            Assert.That(saves, Is.Empty);
            Invoke("Receive", first, 3d);
            Assert.That(first.Hp, Is.EqualTo(1));
            Invoke("Receive", second, 1000d);
            Assert.That(second.Hp, Is.LessThanOrEqualTo(0));
            Assert.That(saves, Is.EqualTo(new[] { first.Id }));
            new[] { "2h", "3h", "4d", "5d", "6h" }.CopyTo(Field<string[]>("_cards"), 0);
            Invoke("StartBattle");
            Invoke("Receive", first, 1000d);
            Assert.That(first.Hp, Is.EqualTo(1));
            Assert.That(saves, Is.EqualTo(new[] { first.Id, first.Id }));
            var result = Finish();
            Assert.That(result.Fighters[0].Taken, Is.EqualTo(4));
            Assert.That(result.Fighters[0].Blocked, Is.EqualTo(2));
            Assert.That(result.Fighters[1].Taken, Is.EqualTo(3));
        }

        [Test]
        public void ShieldBlocksBeforeAnchorAndAnchorBeforeUndeadRevival()
        {
            Field<List<int>>("_relics").AddRange(new[] { 32, 4 });
            Set(Field<SiegeBalance>("_balance"), "ReviveChance", 1d);
            var ally = Spawn("c1");
            var order = new List<int>();
            _run.RelicTriggered += e => order.Add(e.RelicId);
            Invoke("Receive", ally, 10000d);
            Assert.That(ally.Hp, Is.EqualTo(ally.MaxHp));
            typeof(SiegeRun).GetField("_elapsed", Private).SetValue(_run, 60d);
            Invoke("Receive", ally, 10000d);
            Assert.That(ally.Hp, Is.EqualTo(1));
            Assert.That(_run.TraitCount(1), Is.Zero);
            Invoke("Receive", ally, 10000d);
            Assert.That(ally.Hp, Is.GreaterThan(1));
            Assert.That(_run.TraitCount(1), Is.EqualTo(1));
            Assert.That(order, Is.EqualTo(new[] { 4, 32 }));
        }

        [Test]
        public void OldRecordsKeepUnknownSurvivorsAlongsideNewWipes()
        {
            var serializer = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(SiegeHistory));
            Finish();
            using var original = new MemoryStream();
            serializer.WriteObject(original, _history);
            var json = System.Text.Encoding.UTF8.GetString(original.ToArray());
            var legacy = json.Replace("\"Survivors\":0", "\"CastleHp\":38");
            Assert.That(legacy, Is.Not.EqualTo(json));
            using var input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(legacy));
            var mixed = (SiegeHistory)serializer.ReadObject(input);
            Assert.That(mixed.IsValid(), Is.True);
            Assert.That(mixed.Records[0].Survivors, Is.EqualTo(-1));
            var wipe = SiegeRun.Create(17, _json);
            Set(wipe, "Phase", "lost");
            Assert.That(mixed.Add(wipe, End.AddDays(1)), Is.True);
            using var output = new MemoryStream();
            serializer.WriteObject(output, mixed);
            output.Position = 0;
            var saved = (SiegeHistory)serializer.ReadObject(output);
            Assert.That(saved.IsValid(), Is.True);
            Assert.That(saved.Records.Select(r => r.Survivors), Is.EqualTo(new[] { 0, -1 }));
        }

        [Test]
        public void LethalDamageBeforeReviveAndRemovedCasualtiesStayOnOriginalFighter()
        {
            var undead = Spawn("c1");
            Set(Field<SiegeBalance>("_balance"), "ReviveChance", 1d);
            Set(undead, "Hp", 2);
            Invoke("Receive", undead, 2000d);
            int revived = undead.Hp;
            Assert.That(revived, Is.Positive);
            Invoke("Receive", undead, 2000d);
            Field<List<SiegeUnit>>("_units").Clear();
            var row = Finish().Fighters.Single();
            Assert.That(row.Taken, Is.EqualTo(revived + 2));
            Assert.That(row.Blocked, Is.Zero);
            Assert.That(row.Id, Is.EqualTo(undead.Id));
        }

        [Test]
        public void RecentFiftyRoundTripAndCorruptMainDoesNotReplaceHealthyBackup()
        {
            string directory = Path.Combine(Path.GetTempPath(), "SiegeHistory-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(directory, "history.json");
            try
            {
                var store = new SiegeHistoryStore(path);
                Assert.That(store.Load().Records, Is.Empty);
                for (int i = 0; i < 51; i++)
                {
                    if (i > 0) _run = SiegeRun.Create(i, _json);
                    _run.Choose(_run.Offer[0]);
                    _run.Reveal(-1);
                    Set(_run, "Phase", "lost");
                    Assert.That(_history.Add(_run, End.AddMinutes(i)), Is.True);
                }
                Assert.That(store.Save(_history), Is.True);
                string json = File.ReadAllText(path);
                Assert.That(json, Does.Not.Contain("CastleHp"));
                Assert.That(json, Does.Contain("\"Survivors\""));
                var loaded = new SiegeHistoryStore(path).Load();
                Assert.That(loaded.Records.Count, Is.EqualTo(50));
                Assert.That(loaded.Records.First().Ended, Is.EqualTo(End.AddMinutes(50)));
                Assert.That(loaded.Records.Last().Ended, Is.EqualTo(End.AddMinutes(1)));
                Assert.That(loaded.Records[0].Fighters[0].Key, Is.EqualTo(_history.Records[0].Fighters[0].Key));
                Assert.That(loaded.Records[0].Relics, Is.EqualTo(_history.Records[0].Relics));
                File.WriteAllText(path, "{");
                Assert.That(store.Load().Records.Count, Is.EqualTo(50));
                Assert.That(store.Save(new SiegeHistory()), Is.True);
                File.WriteAllText(path, "{\"Version\":1,\"Records\":[null]}");
                Assert.That(store.Load().Records.Count, Is.EqualTo(50));
                const string future = "{\"Version\":2,\"Records\":[]}";
                File.WriteAllText(path, future);
                Assert.That(store.Save(loaded), Is.False);
                Assert.That(File.ReadAllText(path), Is.EqualTo(future));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
                if (Directory.Exists(directory)) Directory.Delete(directory);
            }
        }

        [Test]
        public void BattleMasksAndHourglassPreserveTiesInFieldOrderAcrossUses()
        {
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            Field<List<SiegeUnit>>("_units").Clear();
            var relics = Field<List<int>>("_relics");
            relics.Clear();
            relics.AddRange(new[] { 2, 6 });
            new[] { "2h", "3h", "4d", "5d", "6h" }.CopyTo(Field<string[]>("_cards"), 0);
            var first = Spawn("h3");
            var second = Spawn("d2");
            var third = Spawn("c1");
            var fourth = Spawn("s3");
            var enemy = Spawn("guard");
            Set(enemy, "Hp", 1);
            _run.Fight();
            Assert.That(Field<int>("_missing"), Is.EqualTo(2));
            Assert.That(Field<bool>("_banner"), Is.True);
            var healed = new List<int>();
            _run.RelicTriggered += cue => { if (cue.RelicId == 2) healed.Add(cue.UnitId); };
            Set(first, "Hp", first.MaxHp - 12);
            Set(second, "Hp", second.MaxHp - 12);
            Set(third, "Hp", third.MaxHp - 33);
            Set(fourth, "Hp", 0);
            Invoke("RewindWounds");
            Assert.That(healed, Is.EqualTo(new[] { third.Id, first.Id }));
            healed.Clear();
            Set(third, "Hp", third.MaxHp);
            Invoke("RewindWounds");
            Assert.That(healed, Is.EqualTo(new[] { second.Id }));
            Assert.That(fourth.Hp, Is.Zero);
            Assert.That(enemy.Hp, Is.EqualTo(1));
        }

        [Test]
        public void RepeatedHitAccountingUsesNoManagedAllocationsOnSupportedEditor()
        {
            var target = Spawn("d9");
            Set(target, "Hp", 1000000);
            var receive = (Action<SiegeUnit, double>)typeof(SiegeRun).GetMethod("Receive", Private)
                .CreateDelegate(typeof(Action<SiegeUnit, double>), _run);
            var counter = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", Type.EmptyTypes);
            var bytes = (Func<long>)counter?.CreateDelegate(typeof(Func<long>));
            for (int i = 0; i < 64; i++) receive(target, 10);
            long before = bytes?.Invoke() ?? 0;
            for (int i = 0; i < 1024; i++) receive(target, 10);
            if (bytes != null) Assert.That(bytes() - before, Is.Zero);
            else TestContext.WriteLine("GC counter unavailable. Checked totals only.");
            var row = Finish().Fighters.Single();
            Assert.That(row.Taken + row.Blocked, Is.EqualTo(10880));
        }
    }
}
