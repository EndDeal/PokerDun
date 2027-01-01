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
    public sealed class SiegeMobileRewardTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly ConstructorInfo Constructor = typeof(SiegeRun).GetConstructor(Private, null,
            new[] { typeof(int), typeof(SiegeBalance), typeof(IReadOnlyList<int>), typeof(int?),
                typeof(SiegeCodex), typeof(bool), typeof(int) }, null);
        private static readonly MethodInfo Begin = typeof(SiegeRun).GetMethod("BeginWave", Private);
        private static readonly MethodInfo Elite = typeof(SiegeRun).GetMethod("OfferEliteReward", Private);
        private static readonly PropertyInfo Wave = typeof(SiegeRun).GetProperty("Wave");
        private static readonly PropertyInfo Mana = typeof(SiegeRun).GetProperty("Mana");
        private string _json;
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void Load()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            _balance = SiegeBalance.Parse(_json);
        }

        private SiegeRun Mobile(int seed, SiegeCodex book = null)
        {
            var run = (SiegeRun)Constructor.Invoke(new object[] { seed, _balance, null, null, book, false, 0 });
            run.EnableMobileRewards();
            return run;
        }

        // Exercise all offers even on seeds that would not survive to a particular visit.
        private static void Visit(SiegeRun run, int wave = 5, int mana = 250)
        {
            if (run.Wave == 1 && run.Phase == "offer") run.Choose(run.Offer[0]);
            Wave.SetValue(run, wave);
            Mana.SetValue(run, mana);
            Begin.Invoke(run, null);
        }

        private static void Left(SiegeRun run, int opening, int shop, int elite, int potion)
        {
            Assert.That(run.MobileRewardsEnabled, Is.True);
            Assert.That(new[] { run.FreeOpeningLeft, run.FreeMarketLeft, run.FreeEliteLeft, run.FreePotionLeft },
                Is.EqualTo(new[] { opening, shop, elite, potion }));
        }

        private SiegeRun Resume(SiegeRun run)
        {
            var bytes = run.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(_json, bytes, out var resumed), Is.True);
            resumed.EnableMobileRewards();
            resumed.EnableMobileRewards();
            Assert.That(resumed.CaptureProgress(), Is.EqualTo(bytes));
            Left(resumed, run.FreeOpeningLeft, run.FreeMarketLeft, run.FreeEliteLeft, run.FreePotionLeft);
            return resumed;
        }

        private static void RefusePotion(SiegeRun run, int slot)
        {
            Assert.That(run.CanFreePotionAt(slot), Is.False);
            Assert.That(run.TryFreePotion(slot), Is.False);
        }

        private static void RefuseReroll(SiegeRun run)
        {
            var stock = run.Offer.ToArray();
            int mana = run.Mana;
            Assert.That(run.CanFreeReroll, Is.False);
            Assert.That(run.TryFreeReroll(), Is.False);
            Assert.That(run.Offer, Is.EqualTo(stock));
            Assert.That(run.Mana, Is.EqualTo(mana));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DesktopAndPracticeCannotRedeemEvenInTheShop(bool practice)
        {
            var run = practice ? SiegeRun.CreatePractice(_json) : SiegeRun.Create(14, _json);
            if (practice) run.EnableMobileRewards();
            Assert.That(run.MobileRewardsEnabled, Is.False);
            RefuseReroll(run);
            Visit(run, 10);
            Assert.That(run.IsMarket, Is.True);
            RefuseReroll(run);
            for (int slot = 0; slot < 3; slot++) RefusePotion(run, slot);
            if (practice) return;
            Assert.That(run.TryReroll(), Is.True);
            run.Choose(-1);
            Elite.Invoke(run, null);
            RefuseReroll(run);
        }

        [Test]
        public void OpeningReplacesAllThreeOnceAndOnlyTheChosenRelicCounts()
        {
            var book = new SiegeCodex();
            var run = Mobile(187, book);
            Left(run, 1, 2, 1, 1);
            RefusePotion(run, 0);
            int mana = run.Mana;
            var old = run.Opening.ToArray();
            Assert.That(run.CanFreeReroll, Is.True);
            Assert.That(run.TryFreeReroll(), Is.True);
            Assert.That(run.Opening, Is.EqualTo(run.Offer));
            Assert.That(run.Opening.Intersect(old), Is.Empty);
            Assert.That(run.Mana, Is.EqualTo(mana));
            book.Observe(run);
            Assert.That(book.CopyRelicIds(), Is.Empty);
            run = Resume(run);
            Left(run, 0, 2, 1, 1);
            RefuseReroll(run);
            run.Choose(old[0]);
            Assert.That(run.Phase, Is.EqualTo("offer"));
            int chosen = run.Offer[1];
            run.Choose(chosen);
            book.Observe(run);
            Assert.That(book.CopyRelicIds(), Is.EqualTo(new[] { chosen }));
            Assert.That(run.Relics, Is.EqualTo(new[] { chosen }));
            Assert.That(run.Phase, Is.EqualTo("draw"));
            RefuseReroll(run);
            run.Reveal(-1);
            RefuseReroll(run);
            RefusePotion(run, 1);
            run.Fight();
            RefuseReroll(run);
            RefusePotion(run, 2);
        }

        [Test]
        public void ShopSharesOneRerollPerVisitAndNeverChargesForEitherFreeDraw()
        {
            var run = Mobile(911);
            Visit(run, 5, 0);
            Assert.That(run.TryReroll(), Is.False);
            Assert.That(run.TryFreeReroll(), Is.True);
            Assert.That(run.Mana, Is.Zero);
            Left(run, 1, 1, 1, 1);
            Mana.SetValue(run, 250);
            Assert.That(run.Rerolled, Is.True);
            Assert.That(run.TryReroll(), Is.False);
            RefuseReroll(run);
            run.Choose(-1);
            Visit(run, 10, 20);
            Assert.That(run.TryReroll(), Is.True);
            Assert.That(run.Mana, Is.Zero);
            RefuseReroll(run);
            Left(run, 1, 1, 1, 1);
            run.Choose(-1);
            Visit(run, 15);
            Assert.That(run.BuyRelic(run.Offer[0]), Is.True);
            RefuseReroll(run);
            Assert.That(run.TryFreePotion(1), Is.True);
            run.Choose(-1);
            Visit(run, 20);
            Assert.That(run.TryFreeReroll(), Is.True);
            Assert.That(run.Mana, Is.EqualTo(250));
            Left(run, 1, 0, 1, 0);
            run.Choose(-1);
            Visit(run, 25);
            RefuseReroll(run);
            Assert.That(run.TryReroll(), Is.True);
            Assert.That(run.Mana, Is.EqualTo(230));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void FreeBottleNeedsOneEmptyBeltSlotAndAnUnsoldBottleButNoMana(int slot)
        {
            var run = Mobile(357);
            Visit(run);
            int paid = (slot + 1) % 3;
            var kind = run.ShopPotionAt(slot);
            RefusePotion(run, -1);
            RefusePotion(run, 3);
            Assert.That(run.BuyPotion(paid), Is.True);
            RefusePotion(run, paid);
            Assert.That(run.BuyPotion((slot + 2) % 3), Is.True);
            RefusePotion(run, slot);
            Left(run, 1, 2, 1, 1);
            Assert.That(run.SellPotion(1), Is.True);
            Mana.SetValue(run, 0);
            Assert.That(run.BuyPotion(slot), Is.False);
            Assert.That(run.CanFreePotionAt(slot), Is.True);
            Assert.That(run.TryFreePotion(slot), Is.True);
            Assert.That(run.Mana, Is.Zero);
            Assert.That(run.PotionAt(1), Is.EqualTo(kind));
            Assert.That(run.Potions, Is.EqualTo(3));
            Assert.That(run.BoughtPotionAt(slot), Is.True);
            RefusePotion(run, slot);
            Assert.That(run.SellPotion(1), Is.True);
            Assert.That(run.Mana, Is.EqualTo(_balance.PotionSellPrice));
            Assert.That(run.SellPotion(1), Is.False);
            Mana.SetValue(run, 250);
            Assert.That(run.BuyPotion(slot), Is.False);
            RefusePotion(run, slot);
            run.Choose(-1);
            Visit(run, 10);
            RefusePotion(run, slot);
            Assert.That(run.BuyPotion(slot), Is.True);
            Left(run, 1, 2, 1, 0);
        }

        [Test]
        public void SameSeedFreeRerollMatchesPaidStockWithoutPerturbingCardsCombatOrElite()
        {
            var paid = Mobile(3);
            var free = Mobile(3);
            foreach (var run in new[] { paid, free }) run.Choose(run.Offer[0]);
            for (int wave = 1; wave <= 10; wave++)
            {
                if (wave % 5 == 0)
                {
                    var old = free.Offer.ToArray();
                    var bottles = Enumerable.Range(0, 3).Select(free.ShopPotionAt).ToArray();
                    var prices = Enumerable.Range(0, 3).Select(free.PotionPriceAt).ToArray();
                    int sale = free.SaleSlot;
                    if (wave == 5)
                    {
                        Assert.That(free.TryFreePotion(0), Is.True);
                        Assert.That(paid.BuyPotion(0), Is.True);
                    }
                    Assert.That(paid.TryReroll(), Is.True);
                    Assert.That(free.TryFreeReroll(), Is.True);
                    Assert.That(free.Offer.Intersect(old), Is.Empty);
                    Assert.That(free.Offer, Is.EqualTo(paid.Offer));
                    Assert.That(free.SaleSlot, Is.EqualTo(sale));
                    Assert.That(Enumerable.Range(0, 3).Select(free.ShopPotionAt), Is.EqualTo(bottles));
                    Assert.That(Enumerable.Range(0, 3).Select(free.PotionPriceAt), Is.EqualTo(prices));
                    for (int slot = 0; slot < 3; slot++)
                    {
                        int id = free.Offer[slot], price = _balance.Prices[id];
                        if (slot == sale) price = price * (100 - _balance.SalePercent) / 100;
                        Assert.That(free.RelicPrice(id), Is.EqualTo(price));
                    }
                    free = Resume(free);
                    Assert.That(free.BoughtPotionAt(0), Is.EqualTo(wave == 5));
                    Assert.That(free.TryReroll(), Is.False);
                    RefuseReroll(free);
                    RefusePotion(free, 1);
                    Mana.SetValue(paid, free.Mana);
                    paid.Choose(-1);
                    free.Choose(-1);
                }
                foreach (var run in new[] { paid, free })
                {
                    run.Reveal(-1);
                    run.Fight();
                    run.Tick(240f);
                }
                Assert.That(free.Cards, Is.EqualTo(paid.Cards));
                Assert.That(free.Phase, Is.EqualTo(paid.Phase));
                Assert.That(free.Units.Select(u => (u.Id, u.Hp, u.X, u.Y)),
                    Is.EqualTo(paid.Units.Select(u => (u.Id, u.Hp, u.X, u.Y))));
                Assert.That(free.Mana, Is.EqualTo(paid.Mana));
            }
            Assert.That(free.EliteReward, Is.True);
            Assert.That(free.Offer, Is.EqualTo(paid.Offer));
            var before = Resume(free);
            Assert.That(free.TryFreeReroll(), Is.True);
            Assert.That(before.TryFreeReroll(), Is.True);
            Assert.That(before.Offer, Is.EqualTo(free.Offer));
            Assert.That(free.Offer.Intersect(paid.Offer), Is.Empty);
            Assert.That(free.Mana, Is.EqualTo(paid.Mana));
            free = Resume(free);
            Left(free, 1, 0, 0, 0);
            RefuseReroll(free);
            free.Choose(free.Offer[2]);
            Assert.That(free.Wave, Is.EqualTo(11));
            Left(Resume(free), 1, 0, 0, 0);
        }

        private static SiegeCodex Profile(bool full)
        {
            var book = new SiegeCodex();
            if (full)
            {
                for (int id = 0; id < 21; id++) book.DiscoverRelic(id);
                for (int clan = 0; clan < 4; clan++) book.AddTraits(clan, 1000);
            }
            return book;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MixedPaidAndFreeDrawsRespectStockUnlocksAndOneEliteUseThroughFifty(bool full)
        {
            var book = Profile(full);
            var pool = Enumerable.Range(0, SiegeBalance.RelicCount).Where(id => book.CanOfferRelic(id, _balance)).ToArray();
            var seeds = new Random(894713);
            int recycled = 0;
            for (int sample = 0; sample < 64; sample++)
            {
                int seed = seeds.Next();
                var run = Mobile(seed, book);
                var seen = new HashSet<int>();
                void CheckOffer(int[] previous = null)
                {
                    var available = new HashSet<int>(pool);
                    available.ExceptWith(run.Relics);
                    if (run.Relics.Any(id => id is >= 40 and <= 47)) available.ExceptWith(Enumerable.Range(40, 8));
                    if (run.Relics.Any(id => id is >= 48 and <= 51)) available.ExceptWith(Enumerable.Range(48, 4));
                    if (!run.IsMarket) available.ExceptWith(_balance.MarketOnlyRelics);
                    if (run.Wave == 1) available.Remove(9);
                    if (run.Offer.Count != 3 || run.Offer.Distinct().Count() != 3 || !run.Offer.All(available.Contains)
                        || previous != null && run.Offer.Intersect(previous).Any())
                        Assert.Fail($"Seed {seed}, wave {run.Wave}, invalid stock {string.Join(",", run.Offer)}");
                    if (!run.IsMarket) return;
                    int fresh = run.Offer.Count(id => !seen.Contains(id));
                    if (fresh != Math.Min(3, available.Count(id => !seen.Contains(id))))
                        Assert.Fail($"Seed {seed}, wave {run.Wave} recycled stock early");
                    seen.UnionWith(run.Offer);
                    recycled += 3 - fresh;
                }
                CheckOffer();
                var old = run.Offer.ToArray();
                Assert.That(run.TryFreeReroll(), Is.True);
                CheckOffer(old);
                run.Choose(run.Offer[0]);
                int eliteWave = 10 * (1 + sample % 4);
                for (int wave = 5; wave <= 50; wave += 5)
                {
                    Visit(run, wave);
                    CheckOffer();
                    old = run.Offer.ToArray();
                    bool free = wave == 5 || wave == 50;
                    Assert.That(free ? run.TryFreeReroll() : run.TryReroll(), Is.True);
                    CheckOffer(old);
                    Assert.That(run.BuyRelic(run.Offer[sample % 3]), Is.True);
                    run.Choose(-1);
                    if (wave % 10 != 0 || wave == 50) continue;
                    Elite.Invoke(run, null);
                    CheckOffer();
                    Assert.That(run.CanFreeReroll, Is.EqualTo(wave <= eliteWave));
                    if (wave == eliteWave)
                    {
                        old = run.Offer.ToArray();
                        Assert.That(run.TryFreeReroll(), Is.True);
                        CheckOffer(old);
                        RefuseReroll(run);
                    }
                    run.Choose(run.Offer[0]);
                }
                Assert.That(run.Relics.Count, Is.EqualTo(15));
                Left(run, 0, 0, 0, 1);
            }
            Assert.That(recycled, Is.Positive);
        }

        [Test]
        public void EliteRedrawStillDoublesEpicAndHigherWeightAfterRemovingPreviousThree()
        {
            var book = Profile(true);
            var pool = Enumerable.Range(0, SiegeBalance.RelicCount).Except(_balance.MarketOnlyRelics).ToArray();
            var seeds = new Random(125807);
            int observed = 0, crowns = 0;
            double expected = 0, variance = 0;
            Assert.That(_balance.EliteHighGradeWeight, Is.EqualTo(2));
            for (int i = 0; i < 3072; i++)
            {
                var run = Mobile(seeds.Next(), book);
                // Isolate redraw weights from previously acquired relics and their family exclusions.
                Wave.SetValue(run, 10 * (1 + i % 4));
                Elite.Invoke(run, null);
                var remaining = pool.Except(run.Offer).ToArray();
                int high = remaining.Count(id => SiegeBalance.RelicGrade(id) >= 3);
                double probability = 2.0 * high / (remaining.Length + high);
                expected += probability;
                variance += probability * (1 - probability);
                if (!run.TryFreeReroll() || run.Offer.Any(id => !remaining.Contains(id)))
                    Assert.Fail($"Invalid redraw at sample {i}");
                if (SiegeBalance.RelicGrade(run.Offer[0]) >= 3) observed++;
                if (run.Offer[0] == 9) crowns++;
            }
            Assert.That(observed, Is.EqualTo(expected).Within(5 * Math.Sqrt(variance)));
            Assert.That(crowns, Is.Positive);
        }

        [Test]
        public void LegacyShopRetainsItsPaidRerollAndStartsWithUnspentMobileAllowances()
        {
            // v21 CaptureProgress from Easy seed 1. Choose offer[0], fight four waves without
            // purchases or upgrades, then pay 20 mana to reroll the first shop before saving.
            const string checkpoint =
                "UERSAQEAAAAAAAAABQAAAAAAAADoPZaqIgAAANwAAAAAAAAAAAAAAAYAAAAAAAAAAAAAAEsAAAAAAAAAAAAAAAAWAAAAAAAAAAAA" +
                "AAAAAAAAEQAAAAAAAAABAAAAAwAAAAsBDywAAAAhCAMRAiQXDRgTBgEZKwUjJhUnIgwHDyUpKhQgGx8AHTkEOCgQEh4LFg4KCQYA" +
                "AAABAAAACwMAAAARAiQCAAAAAQAAAAAAAAAAAAEAAAAAAAAAAAAABwAAAAEAAABLAQAAVwAAAC0AAAAJAAAABQAAAAL/////AAAA" +
                "AAEAAADnAAAARAAAAD4AAAADAAAABgAAABb/////PgAAAIIAAAAAAAAAAAAuQJqZmZmZmck/XI/SPGFH7z8BAAAAAAAAAAAAAAAA" +
                "AIBoQAAAAAAAQFRAAAIAAADDAAAAFAAAABAAAAAEAAAADAAAABf/////4wAAAPcAAAAAAAAAAAA5QJqZmZmZmck/4XoMUMIq7T8B" +
                "AAAAAAAAAAAAAAAAAIBoQAAAAAAAADFAAAMAAAAPAAAAAAAAAAAAAAABAAAAEgAAAB7/////LQAAAC0AAAAAAAAAAAAmQJqZmZmZ" +
                "mck/H4UrxbbO7D8BAAAAAAAA0D8AAAAAAABZQAAAAAAAQFRAAAQAAABIAAAAHwAAABIAAAABAAAAGQAAAAz/////RwAAAGYAAAAA" +
                "AAAAAAAyQJqZmZmZmck/4nrMTxVN7j8BAAAAAAAAAAAAAAAAAIBpQAAAAAAAQFxAAAQAAAAgAAAAAAAAAAAAAAACAAAAGgAAACD/" +
                "////SQAAAEkAAAAAAAAAAAAxQJqZmZmZmck/H4XP116f8T8BAAAAAAAA4L8AAAAAAABXQAAAAAAAgEhAAAQAAABCAAAAEQAAAAkA" +
                "AAAAAAAAGwAAAA0LAAAAWgAAAGsAAAAAAAAAAIAwQJqZmZmZmck/w/WALJfi7j8BAAAAAAAAAAAAAAAAAIBpQAAAAAAAgEhAABwA" +
                "AAAo/////zoAAAA6AAAAAAAAAAAAKEAzM1P/OvHPP65HwZdKUu4/AAAAAAAAAAAAAAAAAACwdEAAAAAAAAA4QAAdAAAAKf////+G" +
                "AAAAhgAAAAAAAAAAADJAMzOTmrnkyz9cj1pSzYXwPwAAAAAAAAAAAAAAAAAAQHRAAAAAAACAUEAAHgAAACj/////OgAAADoAAAAA" +
                "AAAAAAAoQDMz0xcZ2cU/Urge2grO8D8AAAAAAAAAAAAAAAAAALB0QAAAAAAAAFtAAB8AAAAo/////zoAAAA6AAAAAAAAAAAAKECa" +
                "mYnjklHXPwrXSyKQ2fA/AAAAAAAAAAAAAAAAAAAAd0AAAAAAAAA4QAAgAAAAKP////86AAAAOgAAAAAAAAAAAChAmpkpPEDV1j/2" +
                "KOzLCYTwPwAAAAAAAAAAAAAAAAAAkHZAAAAAAACAUEAAIQAAACr/////OgAAADoAAAAAAAAAAAAuQJqZyT2J0dg/zcyEHC+H8D8A" +
                "AAAAAAAAAAAAAAAAAAB3QAAAAAAAAFtAACIAAAAq/////zoAAAA6AAAAAAAAAAAALkCamWnQUFXQP0jhmmmSo/A/AAAAAAAAAAAA" +
                "AAAAAABQeUAAAAAAAAA4QACiyNfE";
            Assert.That(SiegeRun.TryRestoreProgress(_json, Convert.FromBase64String(checkpoint), out var run), Is.True);
            Assert.That(run.MobileRewardsEnabled, Is.False);
            RefuseReroll(run);
            RefusePotion(run, 0);
            Assert.That(run.Wave, Is.EqualTo(5));
            Assert.That(run.Offer, Is.EqualTo(new[] { 17, 2, 36 }));
            Assert.That(run.Mana, Is.EqualTo(220));
            Assert.That(run.SaleSlot, Is.EqualTo(2));
            run.EnableMobileRewards();
            Left(run, 1, 2, 1, 1);
            Assert.That(run.Rerolled, Is.True);
            RefuseReroll(run);
            Assert.That(run.TryFreePotion(2), Is.True);
            Assert.That(run.SellPotion(1), Is.True);
            run = Resume(run);
            Left(run, 1, 2, 1, 0);
            Assert.That(run.BoughtPotionAt(2), Is.True);
            Assert.That(run.BuyPotion(2), Is.False);
            Assert.That(run.TryReroll(), Is.False);
            RefuseReroll(run);
        }
    }
}
