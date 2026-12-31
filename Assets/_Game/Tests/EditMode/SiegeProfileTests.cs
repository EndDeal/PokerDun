using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeProfileTests
    {
        private string _json;
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void LoadBalance()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            _balance = SiegeBalance.Parse(_json);
        }

        private SiegeCodex Profile(int offset)
        {
            var profile = new SiegeCodex();
            for (int clan = 0; clan < 4; clan++)
                profile.AddTraits(clan, _balance.TraitGoals[clan] + offset);
            return profile;
        }

        [TestCase(0, 30)]
        [TestCase(1, 5)]
        [TestCase(2, 30)]
        [TestCase(3, 20)]
        public void OnlyTheClanReachingItsGoalJoinsTheNextPool(int clan, int goal)
        {
            var profile = Profile(-1);
            Assert.That(profile.TraitTotal(clan), Is.EqualTo(goal - 1));
            var before = SiegeRun.CreateForProfile(7, _json, null, profile, 3);
            var opening = before.Opening.ToArray();
            Assert.That(opening.All(id => profile.CanOfferRelic(id, _balance)), Is.True);
            Assert.That(opening.Any(id => id is >= 44 and <= 47), Is.False);
            profile.AddTraits(clan, 1);
            before.Choose(44 + clan);
            Assert.That(before.Offer, Is.EqualTo(opening));
            Assert.That(before.Relics, Is.Empty);

            // Seed 3 draws the newly unlocked favorite first in each 29-item pool.
            var next = SiegeRun.CreateForProfile(7, _json, null, profile, 3);
            Assert.That(next.Offer[0], Is.EqualTo(44 + clan));
            Assert.That(next.Offer.Count(id => id is >= 44 and <= 47), Is.EqualTo(1));
            Assert.That(profile.Observe(next), Is.False);
            next.Choose(44 + clan);
            Assert.That(profile.Observe(next), Is.True);
            Assert.That(profile.CopyRelicIds(), Is.EqualTo(new[] { 44 + clan }));
        }

        private static void PlayToFirstReward(SiegeRun run, int clan)
        {
            for (int wave = 1; wave <= 10; wave++)
            {
                Assert.That(run.Wave, Is.EqualTo(wave));
                if (wave % 5 == 0) run.Choose(-1);
                run.Reveal(-1);
                run.Upgrade(clan);
                run.Fight();
                run.Tick(120);
            }
            Assert.That(run.EliteReward, Is.True);
        }

        [Test]
        public void UnlockDuringARunDoesNotChangeTheMarketOrElitePoolUntilRestart()
        {
            const int seed = 1;
            var profile = Profile(-1);
            var active = SiegeRun.CreateForProfile(seed, _json, null, profile, 6);
            var baseline = SiegeRun.Create(seed, _json, null, 6);
            active.Choose(0);
            baseline.Choose(0);
            for (int clan = 0; clan < 4; clan++) profile.AddTraits(clan, 1);
            for (int wave = 1; wave <= 10; wave++)
            {
                Assert.That(active.Offer, Is.EqualTo(baseline.Offer));
                foreach (var run in new[] { active, baseline })
                {
                    if (wave % 5 == 0) run.Choose(-1);
                    run.Reveal(-1);
                    run.Upgrade(0);
                    run.Fight();
                    run.Tick(120);
                }
                Assert.That(active.Cards, Is.EqualTo(baseline.Cards));
                Assert.That(active.Phase, Is.EqualTo(baseline.Phase));
                Assert.That(active.Survivors, Is.EqualTo(baseline.Survivors));
                Assert.That(active.Mana, Is.EqualTo(baseline.Mana));
                Assert.That(active.Units.Select(u => (u.Id, u.Key, u.Hp)),
                    Is.EqualTo(baseline.Units.Select(u => (u.Id, u.Key, u.Hp))));
            }
            Assert.That(active.EliteReward, Is.True);
            Assert.That(active.Offer, Is.EqualTo(baseline.Offer));
            Assert.That(active.Offer, Is.EqualTo(new[] { 57, 41, 9 }));
            var next = SiegeRun.CreateForProfile(seed, _json, active.Opening, profile, 3);
            Assert.That(next.Opening.Intersect(active.Opening), Is.Empty);
            Assert.That(next.Opening[0], Is.EqualTo(47));

            var unlocked = SiegeRun.CreateForProfile(seed, _json, null, profile, 6);
            unlocked.Choose(0);
            PlayToFirstReward(unlocked, 0);
            Assert.That(unlocked.Offer, Is.EqualTo(new[] { 57, 45, 9 }));
            unlocked.Choose(45);
            unlocked.Choose(57);
            Assert.That(unlocked.Relics, Is.EqualTo(new[] { 0, 45 }));
        }

        [Test]
        public void FullyUnlockedOffersCoverAllFreeRelicsWithoutDuplicatesOrCrown()
        {
            var profile = Profile(1);
            var seen = new HashSet<int>();
            for (int seed = 0; seed < 128; seed++)
            {
                var run = SiegeRun.CreateForProfile(seed, _json, null, profile);
                Assert.That(run.Offer.Count, Is.EqualTo(3));
                Assert.That(run.Offer.Distinct().Count(), Is.EqualTo(3));
                Assert.That(run.Offer.All(id => id != 9 && !_balance.MarketOnlyRelics.Contains(id) &&
                    run.RelicPrice(id) == 0), Is.True);
                seen.UnionWith(run.Offer);
                var opening = run.Opening.ToArray();
                foreach (int id in opening) run.Choose(id);
                Assert.That(run.Relics, Is.EqualTo(new[] { opening[0] }));
            }
            Assert.That(seen.Count, Is.EqualTo(32));
            Assert.That(profile.CopyRelicIds(), Is.Empty);
        }

        [TestCase(40, 155)]
        [TestCase(44, 11)]
        [TestCase(45, 101)]
        [TestCase(46, 24)]
        [TestCase(47, 14)]
        public void OwnedFavoriteExcludesEveryOtherFavoriteFromEliteRewards(int id, int openingSeed)
        {
            // Every starting favorite must block the entire family at the first elite reward.
            var run = SiegeRun.CreateForProfile(7, _json, null, Profile(0), openingSeed);
            Assert.That(run.Offer[0], Is.EqualTo(id));
            run.Choose(id);
            PlayToFirstReward(run, id % 4);
            Assert.That(run.Offer.Any(x => x is >= 40 and <= 47), Is.False);
            Assert.That(run.Offer.Distinct().Count(), Is.EqualTo(3));
            run.Choose(id == 40 ? 44 : 40);
            Assert.That(run.EliteReward, Is.True);
            run.Choose(run.Offer[0]);
            Assert.That(run.Relics.Where(x => x is >= 40 and <= 47), Is.EqualTo(new[] { id }));
        }

        [TestCase(0, 70, 11, 4)]
        [TestCase(1, 80, 101, 4)]
        [TestCase(2, 90, 24, 4)]
        [TestCase(3, 70, 14, 21)]
        public void OnlyTheMatchingUpgradeChangesTheNextDeal(int clan, int original, int openingSeed, int seed)
        {
            int id = 44 + clan;
            foreach (int level in new[] { -1, 0, 1, 2, 4, 5, 6, int.MaxValue })
            {
                Assert.That(_balance.FavoritePercent(40 + clan, level), Is.EqualTo(original));
                Assert.That(_balance.FavoritePercent(id, level), Is.EqualTo(75 + 3 * Math.Max(0, Math.Min(5, level))));
            }

            // These seeds roll between the base and first-upgrade conversion thresholds.
            var results = new string[2][];
            for (int match = 0; match < 2; match++)
            {
                var run = SiegeRun.CreateForProfile(seed, _json, null, Profile(0), openingSeed);
                run.Choose(id);
                run.Reveal(-1);
                var first = run.Cards.ToArray();
                run.Upgrade(match == 1 ? clan : (clan + 1) % 4);
                Assert.That(run.SuitFavoritePercent(id), Is.EqualTo(match == 1 ? 78 : 75));
                Assert.That(run.SuitFavoritePercent(40 + clan), Is.EqualTo(original));
                Assert.That(run.Cards, Is.EqualTo(first));
                run.Fight();
                run.Tick(120);
                Assert.That(run.Wave, Is.EqualTo(2));
                run.Reveal(-1);
                results[match] = run.Cards.ToArray();
            }
            Assert.That(SiegeHand.Faction(results[0]), Is.Not.EqualTo(clan));
            Assert.That(SiegeHand.Faction(results[1]), Is.EqualTo(clan));
            Assert.That(SiegeHand.Evaluate(results[0]), Is.EqualTo(SiegeHand.Evaluate(results[1])));
        }

        [Test]
        public void FavoriteRollPreservesFacesRankUniqueCardsAndRandomStream()
        {
            var random = new Random(340981);
            for (int i = 0; i < 400; i++)
            {
                int seed = random.Next(), wave = i % 50 + 1, cold = i % 3;
                var reference = new SiegeRandom(seed);
                var plain = SiegeHand.Deal(reference, _balance, wave, cold, Array.Empty<int>());
                double roll = reference.Next();
                double next = reference.Next();
                int natural = SiegeHand.Faction(plain);
                for (int id = 40; id <= 47; id++)
                {
                    int clan = id % 4;
                    var levels = new[] { 0, 0, 0, 0 };
                    levels[clan] = (i / 50) % 8;
                    var stream = new SiegeRandom(seed);
                    var cards = SiegeHand.Deal(stream, _balance, wave, cold, new[] { id }, out _, out int swapped, levels);
                    int percent = id < 44 ? _balance.SuitFavoritePercent[clan] : 75 + 3 * Math.Min(5, levels[clan]);
                    bool changed = natural != clan && roll * 75 < percent - 25;
                    Assert.That(swapped, Is.EqualTo(changed ? id : -1));
                    Assert.That(SiegeHand.Faction(cards), Is.EqualTo(changed ? clan : natural));
                    Assert.That(cards.Select(c => c[0]), Is.EqualTo(plain.Select(c => c[0])));
                    Assert.That(cards.Distinct().Count(), Is.EqualTo(5));
                    Assert.That(SiegeHand.Evaluate(cards), Is.EqualTo(SiegeHand.Evaluate(plain)));
                    Assert.That(stream.Next(), Is.EqualTo(next));
                }
            }
        }
    }
}
