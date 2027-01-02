using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeExpansionTests
    {
        private string _json;
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void Load()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            _balance = SiegeBalance.Parse(_json);
        }

        [Test]
        public void UnlocksAreSequentialPersistentAndSeparateFromHistory()
        {
            var file = Path.Combine("Logs", Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var store = new SiegeCodexStore(file);
                var book = store.Load();
                Assert.That(book.HighestDifficulty, Is.Zero);
                for (int level = 0; level < 12; level++)
                {
                    Assert.That(book.CompleteDifficulty(level + 1), Is.False);
                    Assert.That(book.CompleteDifficulty(level), Is.True);
                    Assert.That(book.CompleteDifficulty(level), Is.False);
                    Assert.That(store.Save(book), Is.True);
                    book = store.Load();
                    Assert.That(book.HighestDifficulty, Is.EqualTo(level + 1));
                }
                Assert.That(book.CompleteDifficulty(12), Is.False);
            }
            finally
            {
                File.Delete(file);
                File.Delete(file + ".bak");
            }
        }

        [TestCase(48,"89T",1)]
        [TestCase(49,"JQK",1)]
        [TestCase(50,"JQK",-1)]
        [TestCase(51,"89T",-1)]
        public void RankCharmsBiasOnlyWithinTheChosenHand(int id,string targets,int direction)
        {
            int changed = 0;
            for (int seed = 0; seed < 320; seed++)
            {
                int wave = seed % 50 + 1;
                string[] Hand(int[] items) => SiegeHand.Deal(new SiegeRandom(seed*73313), _balance, wave, 0, items);
                var original = Hand(Array.Empty<int>());
                var chosen = Hand(new[]{id});
                Assert.That(chosen.Distinct().Count(), Is.EqualTo(5));
                Assert.That(SiegeHand.Evaluate(chosen), Is.EqualTo(SiegeHand.Evaluate(original)));
                if (wave == 1) Assert.That(chosen, Is.EqualTo(original));
                int Count(string[] hand) => hand.Count(c => targets.IndexOf(c[0]) >= 0);
                int delta = direction * (Count(chosen)-Count(original));
                Assert.That(delta, Is.GreaterThanOrEqualTo(0));
                if (delta > 0) changed++;
            }
            Assert.That(changed, Is.GreaterThan(30));
        }

        [Test]
        public void SpecialistWavesPreserveEnemyAndBossCounts()
        {
            var hard = SiegeRun.CreateForProfile(17, _json, null, null, difficulty:2);
            var regular = SiegeRun.Create(17,_json);
            for (int wave=1;wave<=50;wave++)
            {
                string layout=hard.Layout(wave);
                Assert.That(regular.Layout(wave), Is.EqualTo(_balance.Layouts[wave-1]));
                Assert.That(layout.Length, Is.EqualTo(regular.Layout(wave).Length));
                Assert.That(layout.Count(c => "abp".Contains(c)), Is.EqualTo(wave < 4 || wave%10==0 ? 0 : 1));
                Assert.That(layout.Count(c => c=='r'), Is.EqualTo(wave%10==0 ? 1 : 0));
                Assert.That(layout.Distinct().Count(), Is.LessThanOrEqualTo(4));
            }
        }
    }
}
