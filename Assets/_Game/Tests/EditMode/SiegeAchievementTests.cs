using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeAchievementTests
    {
        private string _json;
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void LoadBalance()
        {
            _json=File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            _balance=SiegeBalance.Parse(_json);
        }

        [Test]
        public void OnlyConfirmedDiscoveriesAdvanceTheBook()
        {
            var book=new SiegeCodex();
            var practice=SiegeRun.CreatePractice(_json);
            practice.Choose(practice.Offer[0]);
            for (int i=0; i<5; i++) practice.Reveal(i);
            practice.Fight();
            Assert.That(book.Observe(practice),Is.False);
            Assert.That(new SiegeAchievements(book,_balance).Completed,Is.Zero);
            var run=SiegeRun.CreateForProfile(678,_json,null,book,difficulty:0);
            run.Choose(run.Offer[0]);
            run.Reveal(0);
            book.Observe(run);
            Assert.That(book.DiscoveredMonsters,Is.Zero);
            Assert.That(book.DiscoveredInvaders,Is.Zero);
            Assert.That(book.DiscoveredRelics,Is.EqualTo(1));
            var before=new SiegeAchievements(book,_balance);
            run.Reveal(-1);
            book.Observe(run);
            Assert.That(before[0].Complete,Is.False);
            Assert.That(new SiegeAchievements(book,_balance)[0].Complete,Is.True);
            Assert.That(book.DiscoveredInvaders,Is.Zero);
            run.Fight();
            Assert.That(book.Observe(run),Is.True);
            Assert.That(book.Observe(run),Is.False);
            Assert.That(book.DiscoveredInvaders,Is.Positive);
            Assert.That(book.DiscoveredMonsters,Is.EqualTo(run.Summons.Distinct().Count()));
        }

        [Test]
        public void TheNextDiscoveryUsesOldEntitlementsAndShowsBothTiedGoals()
        {
            var book=new SiegeCodex();
            book.DiscoverRelic(26);
            for (int i=0; i<4; i++) book.DiscoverRelic(i);
            var old=new SiegeAchievements(book,_balance);
            Assert.That(old.NextGoal,Is.EqualTo(7));
            Assert.That(old.NextRelics,Is.EqualTo(new[] {50}));
            Assert.That(old.DiscoveryUnlocks,Is.EqualTo(3));
            for (int i=4; i<16; i++) book.DiscoverRelic(i);
            var locked=new SiegeAchievements(book,_balance);
            Assert.That(locked.NextGoal,Is.EqualTo(18));
            Assert.That(locked.NextRelics,Is.EqualTo(new[] {54,59}));
            book.DiscoverRelic(16);
            var open=new SiegeAchievements(book,_balance);
            Assert.That(open.NextGoal,Is.EqualTo(21));
            Assert.That(open.DiscoveryUnlocks,Is.EqualTo(locked.DiscoveryUnlocks+2));
            Assert.That(book.KnowsRelic(54) || book.KnowsRelic(59),Is.False);
            Assert.That(open[3].Value,Is.EqualTo(18));
        }

        [Test]
        public void AllTwelveAreReachableAndUnlockingDoesNotGrantAUnitOrARelic()
        {
            var book=new SiegeCodex();
            foreach (char clan in SiegeHand.Clans)
                for (int i=0; i<10; i++) book.DiscoverUnit(clan.ToString()+i);
            foreach (string key in new[] {"guard","knight","mage","raider","bastion","bomber","king","midboss","finalboss"})
                book.DiscoverUnit(key);
            Assert.That(book.DiscoverUnit("h9"),Is.False);
            Assert.That(book.DiscoverUnit("king"),Is.False);
            for (int clan=0; clan<4; clan++)
            {
                book.AddTraits(clan,_balance.TraitGoals[clan]-1);
                Assert.That(new SiegeAchievements(book,_balance)[4+clan].Complete,Is.False);
                book.AddTraits(clan,int.MaxValue);
                Assert.That(new SiegeAchievements(book,_balance)[4+clan].Percent,Is.EqualTo(100));
            }
            Assert.That(book.DiscoveredMonsters,Is.EqualTo(40));
            Assert.That(book.DiscoveredInvaders,Is.EqualTo(9));
            Assert.That(book.DiscoveredRelics,Is.Zero);
            for (int id=0; id<SiegeBalance.RelicCount; id++) book.DiscoverRelic(id);
            Assert.That(book.CompleteDifficulty(2),Is.False);
            for (int d=0; d<12; d++)
            {
                Assert.That(new SiegeAchievements(book,_balance)[11].Complete,Is.False);
                Assert.That(book.CompleteDifficulty(d),Is.True);
            }
            var all=new SiegeAchievements(book,_balance);
            Assert.That(all.Completed,Is.EqualTo(12));
            Assert.That(all.NextGoal,Is.Zero);
            Assert.That(all.NextRelics,Is.Empty);
        }

        [Test]
        public void LegacySnapshotAndItsFallbackRebuildTheSameAchievements()
        {
            string directory=Path.Combine(Path.GetTempPath(),"SiegeAchievement-"+Guid.NewGuid().ToString("N"));
            string path=Path.Combine(directory,"book.json");
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(path,"{\"Version\":1,\"Units\":[\"h0\",\"king\"],\"Relics\":[28],\"Traits\":[30,0,0,0],\"HighestDifficulty\":1}");
                var store=new SiegeCodexStore(path);
                var book=store.Load();
                var original=new SiegeAchievements(book,_balance);
                Assert.That(original.Completed,Is.EqualTo(3));
                Assert.That(original[8].Value,Is.EqualTo(1));
                Assert.That(original[9].Complete,Is.True);
                Assert.That(original.DiscoveryUnlocks,Is.EqualTo(1));
                book.AddTraits(1,5);
                Assert.That(store.Save(book),Is.True);
                Assert.That(new SiegeAchievements(store.Load(),_balance).Completed,Is.EqualTo(4));
                File.WriteAllText(path,"{");
                var restored=new SiegeAchievements(store.Load(),_balance);
                Assert.That(restored.Completed,Is.EqualTo(original.Completed));
                Assert.That(restored.DiscoveryUnlocks,Is.EqualTo(original.DiscoveryUnlocks));
                Assert.That(restored[5].Complete,Is.False);
            }
            finally
            {
                foreach (var file in Directory.GetFiles(directory)) File.Delete(file);
                Directory.Delete(directory);
            }
        }
    }
}
