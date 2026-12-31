using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeRewardTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly ConstructorInfo Constructor = typeof(SiegeRun).GetConstructor(Private, null,
            new[] { typeof(int), typeof(SiegeBalance), typeof(IReadOnlyList<int>), typeof(int?),
                typeof(SiegeCodex), typeof(bool), typeof(int) }, null);
        private static readonly MethodInfo Market = typeof(SiegeRun).GetMethod("BeginWave", Private);
        private static readonly MethodInfo Elite = typeof(SiegeRun).GetMethod("OfferEliteReward", Private);
        private static readonly PropertyInfo Wave = typeof(SiegeRun).GetProperty("Wave");
        private static readonly int[] ShopOnly = { 3, 4, 5, 6, 7, 8, 31, 32, 33, 34, 35, 36, 37, 38, 39 };
        private static readonly int[] Prices = { 35, 40, 45, 50, 60, 70, 90 };
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void Load() => _balance = SiegeBalance.Parse(File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json"));

        // The production constructor accepts an already parsed balance. Keep one copy for all seed sweeps.
        private SiegeRun Run(int seed, SiegeCodex profile) => (SiegeRun)Constructor.Invoke(
            new object[] { seed, _balance, null, null, profile, false, 1 });

        private static SiegeCodex FullBook()
        {
            var profile = new SiegeCodex();
            for (int clan = 0; clan < 4; clan++) profile.AddTraits(clan, 100);
            for (int id = 0; id < 22; id++) profile.DiscoverRelic(id);
            return profile;
        }

        private static void Visit(SiegeRun run, int wave, MethodInfo offer)
        {
            // Simulate an encounter before making a selection, so the sampled pool has no forced starting item.
            ((List<int>)run.Offer).Clear();
            Wave.SetValue(run, wave);
            offer.Invoke(run, null);
        }

        [Test]
        public void EachGradeDefinesAPositiveShopPriceIncludingTheCrown()
        {
            Assert.That(_balance.GradePrices, Is.EqualTo(Prices));
            Assert.That(_balance.MarketOnlyRelics, Is.EquivalentTo(ShopOnly));
            Assert.That(_balance.EliteHighGradeWeight, Is.EqualTo(2));
            Assert.That(_balance.Prices.Length, Is.EqualTo(60));
            Assert.That(SiegeBalance.RelicGrade(9), Is.EqualTo(6));
            for (int id = 0; id < 60; id++)
                Assert.That(_balance.Prices[id], Is.EqualTo(Prices[SiegeBalance.RelicGrade(id)]), $"Relic {id}");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void OpeningsShopsAndRewardsRespectIndividualUnlocks(int progress)
        {
            SiegeCodex profile = null;
            var unlocked = new HashSet<int>(Enumerable.Range(0, 44)) { 56, 57 };
            unlocked.ExceptWith(new[] { 26, 28 });
            if (progress == 1)
            {
                profile = new SiegeCodex();
                profile.AddTraits(0, _balance.TraitGoals[0]);
                for (int id = 0; id < 5; id++) profile.DiscoverRelic(id);
                unlocked.UnionWith(new[] { 44, 48, 49 });
            }
            if (progress == 2)
            {
                profile = FullBook();
                unlocked.UnionWith(Enumerable.Range(0, 60));
            }
            if (progress is 3 or 4)
            {
                // A pre-update profile keeps each previously discovered relic independently.
                profile = new SiegeCodex();
                int known = progress == 3 ? 26 : 28;
                profile.DiscoverRelic(known);
                unlocked.Add(known);
            }
            if (progress is 5 or 6)
            {
                profile = new SiegeCodex();
                int discoveries = progress == 5 ? 6 : 10;
                for (int id = 0; id < discoveries; id++) profile.DiscoverRelic(id);
                unlocked.UnionWith(new[] { 26, 48, 49 });
                if (discoveries == 10) unlocked.UnionWith(new[] { 28, 50, 51 });
            }

            var openings = new HashSet<int>();
            var market = new HashSet<int>();
            var rewards = new HashSet<int>();
            var seeds = new Random(120849);
            int discounted = 0;
            for (int sample = 0; sample < 512; sample++)
            {
                var run = Run(seeds.Next(), profile);
                CheckThree(run);
                openings.UnionWith(run.Offer);
                Visit(run, 5 + sample % 10 * 5, Market);
                CheckThree(run);
                market.UnionWith(run.Offer);
                for (int slot = 0; slot < 3; slot++)
                {
                    int id = run.Offer[slot];
                    int price = Prices[SiegeBalance.RelicGrade(id)];
                    if (slot == run.SaleSlot)
                    {
                        price = price * (100 - _balance.SalePercent) / 100;
                        discounted++;
                    }
                    if (run.RelicPrice(id) != price)
                        Assert.Fail($"Shop wave {run.Wave}, relic {id}, sale slot {run.SaleSlot}, expected {price}");
                }
                Visit(run, 10 + sample % 4 * 10, Elite);
                CheckThree(run);
                rewards.UnionWith(run.Offer);
                if (!run.EliteReward || run.IsMarket || run.SaleSlot != -1 || run.Offer.Any(id => run.RelicPrice(id) != 0))
                    Assert.Fail($"Elite reward incorrectly treated as merchandise at wave {run.Wave}");
            }
            Assert.That(discounted, Is.Positive);
            Assert.That(market, Is.EquivalentTo(unlocked));
            Assert.That(rewards, Is.EquivalentTo(unlocked.Except(ShopOnly)));
            Assert.That(openings, Is.EquivalentTo(unlocked.Except(ShopOnly).Where(id => id != 9)));
        }

        private static void CheckThree(SiegeRun run)
        {
            var ids = run.Offer;
            if (ids.Count != 3 || ids[0] == ids[1] || ids[0] == ids[2] || ids[1] == ids[2])
                Assert.Fail($"Wave {run.Wave} needs three distinct relics, got {string.Join(",", ids)}");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TenVisitsShowThirtyDifferentItemsEvenWhenBuyingEveryTime(bool complete)
        {
            var profile = complete ? FullBook() : new SiegeCodex();
            var initial = complete ? FullBook() : new SiegeCodex();
            var run = Run(23917, profile);
            run.Choose(run.Offer[0]);
            // A discovery during play should only affect the next run.
            for (int id = 0; id < 22; id++) profile.DiscoverRelic(id);
            for (int clan = 0; clan < 4; clan++) profile.AddTraits(clan, 100);
            var seen = new HashSet<int>();
            for (int wave = 5; wave <= 50; wave += 5)
            {
                Visit(run, wave, Market);
                CheckThree(run);
                foreach (int id in run.Offer)
                {
                    Assert.That(seen.Add(id), Is.True, $"Repeated relic {id} at wave {wave}");
                    Assert.That(run.Relics.Contains(id), Is.False);
                    Assert.That(initial.CanOfferRelic(id, _balance), Is.True);
                }
                typeof(SiegeRun).GetProperty("Mana").SetValue(run, 200);
                int selected = run.Offer[wave % 3];
                int price = run.RelicPrice(selected);
                Assert.That(run.BuyRelic(selected), Is.True);
                Assert.That(run.BuyRelic(run.Offer[(wave + 1) % 3]), Is.False);
                Assert.That(run.Mana, Is.EqualTo(200 - price));
                run.Choose(-1);
            }
            Assert.That(seen.Count, Is.EqualTo(30));
        }

        [TestCase(40, 48)]
        [TestCase(47, 51)]
        public void OwnedRelicsAndBothExclusiveFamiliesAreRemovedFromBothPools(int suit, int rank)
        {
            var profile = FullBook();
            var seeds = new Random(634512);
            var excluded = new HashSet<int>(Enumerable.Range(40, 12)) { 0, 9, 31, 55 };
            for (int sample = 0; sample < 128; sample++)
            {
                var run = Run(seeds.Next(), profile);
                ((List<int>)run.Relics).AddRange(new[] { 0, 9, 31, 55, suit, rank });
                Visit(run, 5 + 5 * (sample % 10), Market);
                CheckThree(run);
                Assert.That(run.Offer.Any(excluded.Contains), Is.False, "Shop contains an owned or incompatible relic");
                Visit(run, 10 + 10 * (sample % 4), Elite);
                CheckThree(run);
                Assert.That(run.Offer.Any(excluded.Contains), Is.False, "Elite contains an owned or incompatible relic");
            }
        }

        [TestCase(10)]
        [TestCase(20)]
        [TestCase(30)]
        [TestCase(40)]
        public void IdenticalSeedsReproduceShopsAndFreeEliteOffers(int wave)
        {
            var first = Run(-421759, FullBook());
            var replay = Run(-421759, FullBook());
            foreach (var stage in new[] { Market, Elite })
            {
                Visit(first, wave, stage);
                Visit(replay, wave, stage);
                Assert.That(first.Offer, Is.EqualTo(replay.Offer));
                Assert.That(first.SaleSlot, Is.EqualTo(replay.SaleSlot));
                Assert.That(first.IsMarket, Is.EqualTo(stage == Market));
                Assert.That(first.EliteReward, Is.EqualTo(stage == Elite));
            }
            int mana = first.Mana, selected = first.Offer[1];
            first.Choose(selected);
            Assert.That(first.Relics, Does.Contain(selected));
            Assert.That(first.Mana, Is.EqualTo(mana));
            Assert.That(first.Wave, Is.EqualTo(wave + 1));
        }

        [Test]
        public void FirstEliteSlotGivesEachEpicOrHigherRelicTwiceTheWeight()
        {
            // Later slots are drawn without replacement and have different marginal probabilities.
            const int samples = 4096;
            var profile = FullBook();
            var grades = Enumerable.Range(0, 60).Select(SiegeBalance.RelicGrade).ToArray();
            var expected = new int[7];
            foreach (int id in Enumerable.Range(0, 60).Except(ShopOnly))
                expected[grades[id]] += grades[id] >= 3 ? 2 : 1;
            var counts = new int[4, 7];
            var seeds = new Random(740513);
            for (int trial = 0; trial < samples; trial++)
            {
                var run = Run(seeds.Next(), profile);
                for (int index = 0; index < 4; index++)
                {
                    Visit(run, (index + 1) * 10, Elite);
                    CheckThree(run);
                    counts[index, grades[run.Offer[0]]]++;
                }
            }
            int total = expected.Sum();
            for (int index = 0; index < 4; index++)
            {
                int wave = (index + 1) * 10;
                var observed = Enumerable.Range(0, 7).Select(g => counts[index, g]).ToArray();
                TestContext.WriteLine($"Wave {wave}, first slot by grade: {string.Join(",", observed)} of {samples}");
                for (int grade = 0; grade < 7; grade++)
                    CheckWeight(observed[grade], samples, expected[grade] / (double)total, $"Wave {wave}, grade {grade}");
                CheckWeight(observed.Skip(3).Sum(), samples, expected.Skip(3).Sum() / (double)total, $"Wave {wave}, epic+");
            }
        }

        private static void CheckWeight(int count, int samples, double probability, string label)
        {
            double mean = probability * samples;
            double deviation = Math.Sqrt(mean * (1 - probability));
            Assert.That(count, Is.EqualTo(mean).Within(5 * deviation), label);
        }
    }
}
