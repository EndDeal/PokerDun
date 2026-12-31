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
    public sealed class SiegeRerollTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly ConstructorInfo Constructor = typeof(SiegeRun).GetConstructor(Private, null,
            new[] { typeof(int), typeof(SiegeBalance), typeof(IReadOnlyList<int>), typeof(int?),
                typeof(SiegeCodex), typeof(bool), typeof(int) }, null);
        private static readonly MethodInfo Begin = typeof(SiegeRun).GetMethod("BeginWave", Private);
        private static readonly MethodInfo Elite = typeof(SiegeRun).GetMethod("OfferEliteReward", Private);
        private static readonly PropertyInfo Wave = typeof(SiegeRun).GetProperty("Wave");
        private static readonly PropertyInfo Mana = typeof(SiegeRun).GetProperty("Mana");
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void Load() => _balance = SiegeBalance.Parse(File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json"));

        private SiegeRun Run(int seed, SiegeCodex profile = null, bool practice = false) =>
            (SiegeRun)Constructor.Invoke(new object[] { seed, _balance, null, null, profile, practice, 1 });

        // Skip combat to test every visit, including the last shop of a losing seed.
        private static void Visit(SiegeRun run, int wave = 5, int mana = 250)
        {
            if (run.Wave == 1 && run.Phase == "offer") run.Choose(run.Offer[0]);
            Wave.SetValue(run, wave);
            Mana.SetValue(run, mana);
            Begin.Invoke(run, null);
        }

        private static void Refused(SiegeRun run)
        {
            int mana = run.Mana;
            bool used = run.Rerolled;
            var stock = run.Offer.ToArray();
            Assert.That(run.CanReroll, Is.False);
            Assert.That(run.TryReroll(), Is.False);
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.Offer, Is.EqualTo(stock));
            Assert.That(run.Rerolled, Is.EqualTo(used));
        }

        [Test]
        public void OnlyMainGameShopsBeforeRelicPurchaseAllowRerolls()
        {
            var practice = Run(678, practice: true);
            Visit(practice);
            Assert.That(practice.IsMarket, Is.True);
            Refused(practice);
            var run = Run(123);
            Refused(run);
            run.Choose(run.Offer[0]);
            Refused(run);
            Visit(run, 10);
            Assert.That(run.CanReroll, Is.True);
            Assert.That(run.BuyRelic(run.Offer[0]), Is.True);
            Refused(run);
            run.Choose(-1);
            Refused(run);
            Elite.Invoke(run, null);
            Assert.That(run.EliteReward, Is.True);
            Refused(run);
            run.Choose(run.Offer[0]);
            Visit(run, 15);
            Assert.That(run.CanReroll, Is.True);
        }

        [Test]
        public void NineteenFailsWithoutConsumingStockTwentySucceedsOnceAndVisitResets()
        {
            var run = Run(129);
            var control = Run(129);
            Visit(run, mana: 19);
            Visit(control, mana: 20);
            Assert.That(_balance.RerollCost, Is.EqualTo(20));
            Assert.That(run.RerollCost, Is.EqualTo(20));
            Refused(run);
            Mana.SetValue(run, 20);
            Assert.That(run.CanReroll, Is.True);
            Assert.That(run.TryReroll(), Is.True);
            Assert.That(control.TryReroll(), Is.True);
            Assert.That(run.Offer, Is.EqualTo(control.Offer));
            Assert.That(run.Mana, Is.Zero);
            Assert.That(run.Rerolled, Is.True);
            Mana.SetValue(run, 150);
            Refused(run);
            run.Choose(-1);
            control.Choose(-1);
            Assert.That(run.Rerolled, Is.False);
            Refused(run);
            Visit(run, 10);
            Visit(control, 10);
            Assert.That(run.Offer, Is.EqualTo(control.Offer));
            Assert.That(run.Rerolled, Is.False);
            Assert.That(run.TryReroll(), Is.True);
        }

        [Test]
        public void RerollKeepsSaleSlotPotionPricesAndIndependentTransactions()
        {
            var slots = new HashSet<int>();
            var seeds = new Random(84371);
            for (int i = 0; i < 512 && slots.Count < 7; i++)
            {
                var run = Run(seeds.Next());
                Visit(run);
                int sale = run.SaleSlot;
                if (!slots.Add(sale)) continue;
                var old = run.Offer.ToArray();
                var potions = Enumerable.Range(0, 3).Select(run.ShopPotionAt).ToArray();
                var prices = Enumerable.Range(0, 3).Select(run.PotionPriceAt).ToArray();
                Assert.That(run.BuyPotion(1), Is.True);
                Assert.That(run.SellPotion(0), Is.True);
                int mana = run.Mana;
                Assert.That(run.TryReroll(), Is.True);
                Assert.That(run.Mana, Is.EqualTo(mana - 20));
                Assert.That(run.SaleSlot, Is.EqualTo(sale));
                Assert.That(run.Offer.Intersect(old), Is.Empty);
                Assert.That(run.BoughtRelic, Is.False);
                Assert.That(run.BoughtPotionAt(1), Is.True);
                Assert.That(run.PotionAt(1), Is.EqualTo(potions[1]));
                Assert.That(run.PotionAt(0), Is.EqualTo(SiegePotion.None));
                Assert.That(run.BuyPotion(1), Is.False);
                for (int slot = 0; slot < 3; slot++)
                {
                    Assert.That(run.ShopPotionAt(slot), Is.EqualTo(potions[slot]));
                    Assert.That(run.PotionPriceAt(slot), Is.EqualTo(prices[slot]));
                    int id = run.Offer[slot];
                    int price = _balance.Prices[id];
                    if (sale == slot) price = price * (100 - _balance.SalePercent) / 100;
                    Assert.That(run.RelicPrice(id), Is.EqualTo(price));
                    Assert.That(run.BuyRelic(old[slot]), Is.False);
                }
                int selected = run.Offer[sale >= 0 && sale < 3 ? sale : 0];
                int cost = run.RelicPrice(selected);
                Assert.That(run.BuyRelic(selected), Is.True);
                Assert.That(run.Mana, Is.EqualTo(mana - 20 - cost));
                Assert.That(run.BuyRelic(run.Offer[2]), Is.False);
                Assert.That(run.BuyPotion(2), Is.True);
                Assert.That(run.SellPotion(1), Is.True);
                Refused(run);
            }
            Assert.That(slots, Is.EquivalentTo(Enumerable.Range(-1, 7)));
        }

        [Test]
        public void OnlyPurchasedRelicContributesToDiscoveryAndSynergy()
        {
            var book = new SiegeCodex();
            var run = Run(771, book);
            Visit(run);
            book.Observe(run);
            var known = book.CopyRelicIds();
            var tags = Enumerable.Range(0, 8).Select(run.SynergyCount).ToArray();
            Assert.That(run.TryReroll(), Is.True);
            book.Observe(run);
            Assert.That(book.CopyRelicIds(), Is.EqualTo(known));
            Assert.That(Enumerable.Range(0, 8).Select(run.SynergyCount), Is.EqualTo(tags));
            int chosen = run.Offer[1];
            Assert.That(run.BuyRelic(chosen), Is.True);
            book.Observe(run);
            Assert.That(book.CopyRelicIds(), Is.EquivalentTo(known.Append(chosen)));
            foreach (int tag in _balance.RelicSynergies[chosen]) tags[tag]++;
            Assert.That(Enumerable.Range(0, 8).Select(run.SynergyCount), Is.EqualTo(tags));
        }

        [Test]
        public void UnpurchasedRerollDoesNotChangeCardsCombatRewardsOrFuturePotions()
        {
            var left = Run(357);
            var right = Run(357);
            Visit(left, 10);
            Visit(right, 10);
            Assert.That(left.TryReroll(), Is.True);
            Mana.SetValue(right, left.Mana);
            foreach (var run in new[] { left, right })
            {
                run.Choose(-1);
                run.Reveal(-1);
                run.Fight();
            }
            Assert.That(left.Cards, Is.EqualTo(right.Cards));
            Assert.That(left.Summons, Is.EqualTo(right.Summons));
            for (int tick = 0; tick < 100 && left.Phase == "battle"; tick++)
            {
                left.Tick(.1f);
                right.Tick(.1f);
                Assert.That(left.Phase, Is.EqualTo(right.Phase));
                Assert.That(left.Survivors, Is.EqualTo(right.Survivors));
                Assert.That(left.Units.Select(u => u.Hp), Is.EqualTo(right.Units.Select(u => u.Hp)));
            }
            foreach (var run in new[] { left, right })
            {
                if (!run.EliteReward) Elite.Invoke(run, null);
            }
            Assert.That(left.Offer, Is.EqualTo(right.Offer));
            foreach (var run in new[] { left, right })
            {
                run.Choose(run.Offer[0]);
                Visit(run, 15);
            }
            Assert.That(left.SaleSlot, Is.EqualTo(right.SaleSlot));
            Assert.That(Enumerable.Range(0, 3).Select(left.ShopPotionAt),
                Is.EqualTo(Enumerable.Range(0, 3).Select(right.ShopPotionAt)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EveryVisitThroughFiftyUsesFreshEligibleStockBeforeRecycling(bool full)
        {
            var book = new SiegeCodex();
            if (full)
            {
                for (int i = 0; i < 21; i++) book.DiscoverRelic(i);
                for (int clan = 0; clan < 4; clan++) book.AddTraits(clan, 1000);
            }
            var eligible = Enumerable.Range(0, _balance.Prices.Length).Where(id => book.CanOfferRelic(id, _balance)).ToArray();
            var seeds = new Random(930361);
            int recycled = 0;
            for (int sample = 0; sample < 96; sample++)
            {
                int seed = seeds.Next();
                var run = Run(seed, book);
                var seen = new HashSet<int>();
                for (int wave = 5; wave <= 50; wave += 5)
                {
                    Visit(run, wave);
                    var available = new HashSet<int>(eligible);
                    available.ExceptWith(run.Relics);
                    if (run.Relics.Any(id => id is >= 40 and <= 47)) available.ExceptWith(Enumerable.Range(40, 8));
                    if (run.Relics.Any(id => id is >= 48 and <= 51)) available.ExceptWith(Enumerable.Range(48, 4));
                    void CheckOffer()
                    {
                        int expected = Math.Min(3, available.Count(id => !seen.Contains(id)));
                        int fresh = run.Offer.Count(id => !seen.Contains(id));
                        if (run.Offer.Count != 3 || run.Offer.Distinct().Count() != 3 ||
                            !run.Offer.All(available.Contains) || fresh != expected)
                            Assert.Fail($"Seed {seed}, wave {wave}, expected {expected} fresh, got {string.Join(",", run.Offer)}");
                        seen.UnionWith(run.Offer);
                        recycled += 3 - fresh;
                    }
                    CheckOffer();
                    var old = run.Offer.ToArray();
                    if (!run.TryReroll() || run.Offer.Intersect(old).Any())
                        Assert.Fail($"Reroll at seed {seed}, wave {wave} reused a card from this visit");
                    CheckOffer();
                    Assert.That(run.BuyRelic(run.Offer[sample % 3]), Is.True);
                    run.Choose(-1);
                    if (wave % 10 == 0 && wave < 50)
                    {
                        Elite.Invoke(run, null);
                        run.Choose(run.Offer[0]);
                    }
                }
                Assert.That(run.Relics.Count, Is.EqualTo(15));
            }
            Assert.That(recycled, Is.Positive);
        }
    }
}
