using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeCodexTests
    {
        private string _json;
        private string _directory;
        private string _path;
        private SiegeCodexStore _store;

        [OneTimeSetUp]
        public void LoadBalance() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "SiegeCodex-" + Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_directory, "codex.json");
            _store = new SiegeCodexStore(_path);
        }

        [TearDown]
        public void TearDown()
        {
            if (!Directory.Exists(_directory)) return;
            foreach (var file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }

        [Test]
        public void StableKeysAndTraitCountersRoundTripIndependently()
        {
            var book = _store.Load();
            Assert.That(Directory.Exists(_directory), Is.False);
            Assert.That(book.Observe(null), Is.False);
            foreach (var key in new[] { null, "", "H0", "s10", "d:", "h ", "k0", "boss", "king " })
                Assert.That(book.DiscoverUnit(key), Is.False);
            foreach (var clan in "hcds")
                for (int rank = 0; rank < 10; rank++)
                    Assert.That(book.DiscoverUnit(clan.ToString() + rank), Is.True);
            foreach (var key in new[] { "knight", "guard", "mage", "king", "midboss", "finalboss" })
                Assert.That(book.DiscoverUnit(key), Is.True);
            Assert.That(book.DiscoverUnit("king"), Is.False);
            Assert.That(book.DiscoverRelic(-1), Is.False);
            Assert.That(book.DiscoverRelic(48), Is.False);
            for (int id = 0; id < 48; id++) Assert.That(book.DiscoverRelic(id), Is.True);
            Assert.That(book.DiscoverRelic(47), Is.False);

            Assert.That(book.AddTraits(-1, 9) || book.AddTraits(4, 1), Is.False);
            Assert.That(book.AddTraits(0, -1) || book.AddTraits(0, 0), Is.False);
            for (int clan = 0; clan < 4; clan++) Assert.That(book.AddTraits(clan, clan + 1), Is.True);
            Assert.That(book.AddTraits(0, 5), Is.True);
            Assert.That(book.AddTraits(3, int.MaxValue), Is.True);
            Assert.That(book.AddTraits(3, 1), Is.False);
            Assert.That(_store.Save(book), Is.True);
            var loaded = new SiegeCodexStore(_path).Load();
            Assert.That(loaded.CopyUnitKeys().Length, Is.EqualTo(46));
            Assert.That(loaded.CopyUnitKeys(), Is.EqualTo(book.CopyUnitKeys()));
            Assert.That(loaded.CopyRelicIds(), Is.EqualTo(Enumerable.Range(0, 48)));
            Assert.That(Enumerable.Range(0, 4).Select(loaded.TraitTotal),
                Is.EqualTo(new[] { 6, 2, 3, int.MaxValue }));
        }

        [Test]
        public void OnlyOwnedRelicsDeployedAlliesAndEncounteredEnemiesCount()
        {
            var run = SiegeRun.Create(0, _json, null, 31);
            var book = new SiegeCodex();
            Assert.That(book.Observe(run), Is.False);
            Assert.That(run.Offer.Any(book.KnowsRelic), Is.False);
            run.Choose(40);
            Assert.That(book.Observe(run), Is.True);
            Assert.That(book.KnowsRelic(40), Is.True);
            run.Reveal(4);
            Assert.That(run.Summons.Count, Is.Positive);
            Assert.That(book.Observe(run), Is.False);
            Assert.That(book.CopyUnitKeys(), Is.Empty);
            run.Reveal(-1);
            Assert.That(book.Observe(run), Is.True);
            Assert.That(book.CopyUnitKeys(), Is.EquivalentTo(run.Units.Where(u => u.Ally).Select(u => u.Key).Distinct()));
            Assert.That(book.Observe(run), Is.False);
            run.Fight();
            Assert.That(book.Observe(run), Is.True);
            Assert.That(run.Units.All(u => book.KnowsUnit(u.Key)), Is.True);
            Assert.That(book.Observe(run), Is.False);
        }

        private SiegeRun AtShop(SiegeCodex book)
        {
            var run = SiegeRun.Create(4, _json);
            run.Choose(24);
            for (int wave = 1; wave <= 4; wave++)
            {
                run.Reveal(-1);
                run.Fight();
                book?.Observe(run);
                run.Tick(120);
            }
            Assert.That(run.Wave, Is.EqualTo(5));
            Assert.That(run.Offer, Does.Contain(8));
            return run;
        }

        [Test]
        public void RejectedAndSkippedOffersNeverBecomeDiscoveries()
        {
            var book = new SiegeCodex();
            var run = AtShop(book);
            var offers = run.Offer.ToArray();
            run.Choose(9);
            Assert.That(run.Phase, Is.EqualTo("offer"));
            Assert.That(book.Observe(run), Is.False);
            run.Choose(-1);
            Assert.That(run.Phase, Is.EqualTo("draw"));
            Assert.That(book.Observe(run), Is.False);
            Assert.That(offers.Any(book.KnowsRelic), Is.False);
            Assert.That(book.CopyRelicIds(), Is.EqualTo(new[] { 24 }));
        }

        [Test]
        public void MidBattleSkeletonIsRecordedAndObservationDoesNotChangeTheRun()
        {
            var book = new SiegeCodex();
            var observed = AtShop(book);
            var baseline = AtShop(null);
            foreach (var run in new[] { observed, baseline })
            {
                run.Choose(8);
                run.Reveal(-1);
                run.Fight();
            }
            Assert.That(book.Observe(observed), Is.True);
            Assert.That(book.KnowsRelic(8), Is.True);
            Assert.That(book.KnowsUnit("c1"), Is.False);
            bool added = false;
            for (int tick = 0; tick < 7200 && observed.Phase == "battle"; tick++)
            {
                baseline.Tick(1f / 60f);
                observed.Tick(1f / 60f);
                bool changed = book.Observe(observed);
                if (added || !observed.Units.Any(u => u.SummonRelicId == 8)) continue;
                Assert.That(changed && book.KnowsUnit("c1"), Is.True);
                Assert.That(book.Observe(observed), Is.False);
                added = true;
            }
            Assert.That(added, Is.True);
            Assert.That(observed.Phase, Is.Not.EqualTo("battle"));
            Assert.That(observed.Phase, Is.EqualTo(baseline.Phase));
            Assert.That(observed.Wave, Is.EqualTo(baseline.Wave));
            Assert.That(observed.Mana, Is.EqualTo(baseline.Mana));
            Assert.That(observed.CastleHp, Is.EqualTo(baseline.CastleHp));
            Assert.That(observed.Relics, Is.EqualTo(baseline.Relics));
            Assert.That(observed.Units.Select(u => (u.Id, u.Key, u.Hp)),
                Is.EqualTo(baseline.Units.Select(u => (u.Id, u.Key, u.Hp))));
            observed.Reveal(-1);
            baseline.Reveal(-1);
            Assert.That(observed.Cards, Is.EqualTo(baseline.Cards));
        }

        [Test]
        public void AllFiveBossEncountersAndFinalRewardUseActualRunState()
        {
            var book = new SiegeCodex();
            var run = SiegeRun.Create(678, _json, null, 42);
            run.Choose(43);
            for (int wave = 1; wave <= 50; wave++)
            {
                Assert.That(run.Wave, Is.EqualTo(wave));
                if (wave % 5 == 0) run.Choose(run.Offer[0]);
                run.Reveal(-1);
                int reserve = wave % 5 == 4 ? 70 : 0;
                if (run.Mana >= run.UpgradeCost(3) + reserve) run.Upgrade(3);

                // A fresh observer distinguishes the current appearance from previous kings.
                var encounter = new SiegeCodex();
                encounter.Observe(run);
                run.Fight();
                book.Observe(run);
                if (wave % 10 == 0)
                {
                    var king = run.Units.Single(u => u.Key == "king");
                    string key = wave == 30 ? "midboss" : wave == 50 ? "finalboss" : "king";
                    Assert.That(encounter.KnowsUnit(key), Is.False);
                    Assert.That(encounter.Observe(run), Is.True);
                    Assert.That(king.Key, Is.EqualTo("king"));
                    foreach (var candidate in new[] { "king", "midboss", "finalboss" })
                        Assert.That(encounter.KnowsUnit(candidate), Is.EqualTo(candidate == key));
                }
                run.Tick(120);
                if (wave % 10 != 0) continue;
                Assert.That(run.EliteReward, Is.True);
                book.Observe(run);
                Assert.That(run.Offer.Any(book.KnowsRelic), Is.False);
                int reward = run.Offer[0];
                run.Choose(reward);
                Assert.That(book.Observe(run), Is.True);
                Assert.That(book.KnowsRelic(reward), Is.True);
            }
            Assert.That(run.Phase, Is.EqualTo("won"));
            Assert.That(book.CopyRelicIds(), Is.EquivalentTo(run.Relics));
            Assert.That(book.KnowsUnit("king") && book.KnowsUnit("midboss") && book.KnowsUnit("finalboss"), Is.True);
        }

        [Test]
        public void TraitProgressDoesNotDiscoverLockedOrOfferedRelics()
        {
            var book = new SiegeCodex();
            for (int clan = 0; clan < 4; clan++) book.AddTraits(clan, int.MaxValue);
            Assert.That(_store.Save(book), Is.True);
            var loaded = _store.Load();
            var run = SiegeRun.CreateForProfile(4, _json, null, loaded);
            Assert.That(loaded.Observe(run), Is.False);
            Assert.That(loaded.CopyRelicIds(), Is.Empty);
            for (int clan = 0; clan < 4; clan++) Assert.That(loaded.TraitTotal(clan), Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void CorruptionFallsBackWithoutReplacingGoodBackupWithBrokenPrimary()
        {
            var book = new SiegeCodex();
            book.DiscoverUnit("s9");
            book.AddTraits(1, 12);
            Assert.That(_store.Save(book), Is.True);
            book.DiscoverRelic(44);
            Assert.That(_store.Save(book), Is.True);
            File.WriteAllText(_path, "{");
            var recovered = _store.Load();
            Assert.That(recovered.KnowsUnit("s9"), Is.True);
            Assert.That(recovered.TraitTotal(1), Is.EqualTo(12));
            recovered.DiscoverRelic(47);
            Assert.That(_store.Save(recovered), Is.True);
            Assert.That(_store.Load().KnowsRelic(47), Is.True);
            File.Delete(_path);
            Assert.That(_store.Load().KnowsUnit("s9"), Is.True);
            File.WriteAllText(_path + ".bak", "not a record");
            Assert.That(_store.Load().CopyUnitKeys(), Is.Empty);
        }

        [Test]
        public void OlderRecordsStartWithZeroTraitsAndInvalidOrFutureDataIsNotImported()
        {
            Directory.CreateDirectory(_directory);
            const string legacy = "{\"Version\":1,\"Units\":[\"h0\"],\"Relics\":[9]}";
            File.WriteAllText(_path, legacy);
            var book = _store.Load();
            Assert.That(book.KnowsUnit("h0") && book.KnowsRelic(9), Is.True);
            Assert.That(book.TraitTotal(0), Is.Zero);
            File.WriteAllText(_path, legacy.Replace("[9]", "[9,48]"));
            Assert.That(_store.Load().CopyUnitKeys(), Is.Empty);
            File.WriteAllText(_path, legacy.Replace("[9]", "[9],\"Traits\":[0,-1,0,0]"));
            Assert.That(_store.Load().CopyUnitKeys(), Is.Empty);
            string newer = legacy.Replace(":1,", ":2,");
            File.WriteAllText(_path, newer);
            Assert.That(_store.Save(book), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(newer));
        }

        [Test]
        public void FailedSaveLeavesPreviousDiscoveriesIntact()
        {
            var book = new SiegeCodex();
            book.DiscoverRelic(42);
            Assert.That(_store.Save(book), Is.True);
            book.DiscoverRelic(43);
            using (File.Open(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.That(_store.Save(book), Is.False);
            Assert.That(_store.Load().CopyRelicIds(), Is.EqualTo(new[] { 42 }));
            Assert.That(new SiegeCodexStore(Path.Combine(_path, "child")).Save(book), Is.False);
            Assert.That(Directory.GetFiles(_directory, "*.tmp"), Is.Empty);
        }
    }
}
