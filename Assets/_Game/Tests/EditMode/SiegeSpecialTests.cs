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
    public sealed class SiegeSpecialTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string _json;
        private static readonly string[] Hand = { "2h", "3d", "5c", "8s", "Ah" };

        [OneTimeSetUp]
        public void Load() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private static T Field<T>(SiegeRun run, string name) =>
            (T)typeof(SiegeRun).GetField(name, Private).GetValue(run);

        private SiegeRun Draw(SiegePotion item, string[] hand = null, bool veterans = false)
        {
            var run = SiegeRun.Create(678, _json, null, 3).EnableAdventures();
            if (veterans) run.EnableVeterans();
            run.Choose(run.Offer[0]);
            // Isolate the edit from the seeded deal. Real inventory paths are exercised below.
            var relics = Field<List<int>>(run, "_relics");
            relics.Clear();
            Field<SiegePotion[]>(run, "_potions")[1] = item;
            typeof(SiegeRun).GetField("_hand", Private).SetValue(run, (hand ?? Hand).ToArray());
            return run;
        }

        [TestCase(SiegePotion.Glove, 0, 3)]
        [TestCase(SiegePotion.Copy, 1, 0)]
        [TestCase(SiegePotion.Redraw, 2, 0)]
        [TestCase(SiegePotion.RedInk, 2, 0)]
        [TestCase(SiegePotion.BlackInk, 3, 0)]
        [TestCase(SiegePotion.Stone, 0, 1)]
        [TestCase(SiegePotion.Oracle, 4, 1)]
        [TestCase(SiegePotion.Joker, 2, 51)]
        public void ForecastMatchesCommittedRelicPlanWithoutChangingRun(SiegePotion item, int target, int choice)
        {
            SiegeRun Fixture()
            {
                var run = Draw(item, veterans: true);
                Field<List<int>>(run, "_relics").AddRange(new[] { 0, 1, 10, 15, 17, 29, 30 });
                run.Reveal(-1);
                return run;
            }
            var edit = Fixture();
            var direct = Fixture();
            var before = edit.CaptureProgress();
            var original = edit.Summons.ToArray();
            var sources = edit.SummonSources.ToArray();
            var synergies = Enumerable.Range(0, 8).Select(edit.SynergyCount).ToArray();
            Assert.That(edit.TryPreviewSummons(1, target, choice, out int rank, out var plan), Is.True);
            for (int pass = 0; pass < 3; ++pass)
                for (int candidate = -1; candidate <= 52; ++candidate)
                    Assert.That(edit.TryPreviewSummons(1, target, candidate, out _, out _),
                        Is.EqualTo(edit.CanUseSpecial(1, target, candidate)));
            Assert.That(edit.CaptureProgress(), Is.EqualTo(before));
            Assert.That(edit.Summons, Is.EqualTo(original));
            Assert.That(edit.SummonSources, Is.EqualTo(sources));
            Assert.That(Enumerable.Range(0, 8).Select(edit.SynergyCount), Is.EqualTo(synergies));
            Assert.That(edit.Units.Count, Is.EqualTo(direct.Units.Count));
            Assert.That(edit.MagicUses, Is.All.Zero);
            Assert.That(edit.BestHandRank, Is.EqualTo(-1));
            Assert.That(edit.SpecialRoyal, Is.False);
            Assert.That(edit.UseSpecial(1, target, choice), Is.True);
            Assert.That(edit.Rank, Is.EqualTo(rank));
            Assert.That(edit.Summons, Is.EqualTo(plan));
            Assert.That(edit.TryPreviewSummons(1, target, choice, out int invalid, out var empty), Is.False);
            Assert.That(invalid, Is.EqualTo(-1));
            Assert.That(empty, Is.Empty);
            Assert.That(direct.UseSpecial(1, target, choice), Is.True);
            edit.ConfirmSummon();
            direct.ConfirmSummon();
            Assert.That(edit.Summons, Is.EqualTo(plan));
            Assert.That(edit.CaptureProgress(), Is.EqualTo(direct.CaptureProgress()));
            Assert.That(edit.MagicUses.Sum(), Is.EqualTo(1));
            Assert.That(edit.BestHandRank, Is.EqualTo(rank));
        }

        [Test]
        public void MarketCardForecastSurvivesResumeBeforeAndAfterConsumption()
        {
            var run = SiegeRun.Create(26, _json).EnableAdventures().EnableVeterans();
            run.Choose(run.Offer[0]);
            for (int i = 1; i < 5; i++) { run.Reveal(-1); run.Fight(); run.Tick(120); }
            Assert.That(run.ShopPotionAt(2), Is.EqualTo(SiegePotion.Redraw));
            Assert.That(run.BuyPotion(2), Is.True);
            run.Choose(-1);
            run.Reveal(-1);
            var before = run.CaptureProgress();
            Assert.That(run.TryPreviewSummons(1, 3, 0, out int rank, out var plan), Is.True);
            Assert.That(run.CaptureProgress(), Is.EqualTo(before));
            Assert.That(SiegeRun.TryRestoreProgress(_json, before, out var resumed), Is.True);
            Assert.That(resumed.UseSpecial(1, 3, 0), Is.True);
            Assert.That(SiegeRun.TryRestoreProgress(_json, resumed.CaptureProgress(), out var edited), Is.True);
            Assert.That(edited.Rank, Is.EqualTo(rank));
            Assert.That(edited.Summons, Is.EqualTo(plan));
            Assert.That(edited.TryPreviewSummons(1, 3, 0, out _, out _), Is.False);
            Assert.That(edited.MagicUses.Sum(), Is.Zero);
            edited.ConfirmSummon();
            Assert.That(edited.MagicUses.Sum(), Is.EqualTo(1));
        }

        [Test]
        public void EffectCountersIncludeThisRoundAndExpireAtTheMerchant()
        {
            var run = Draw(SiegePotion.Stone);
            void Set(string field, int value) => typeof(SiegeRun).GetField(field, Private).SetValue(run, value);
            Set("_shopWave", 5);
            Set("_shopPercent", -20);
            foreach (string name in new[] { "_healTaxUntil", "_healLockUntil", "_sealUntil", "_curseUntil" })
                Set(name, 4);
            for (int wave = 3; wave <= 5; ++wave)
            {
                typeof(SiegeRun).GetProperty("Wave").SetValue(run, wave);
                Assert.That(new[] { run.HealTaxRounds, run.HealLockRounds, run.SpecialSealRounds, run.AttackEffectRounds },
                    Is.All.EqualTo(5 - wave));
                Assert.That(run.NextMerchantWave, Is.EqualTo(wave < 5 ? 5 : 0));
                Assert.That(run.NextMerchantModifier, Is.EqualTo(wave < 5 ? -20 : 0));
                Assert.That(run.MerchantModifier, Is.EqualTo(wave < 5 ? 0 : -20));
            }
            Set("_coinWave", 5);
            Assert.That(run.AttackEffectRounds, Is.EqualTo(1));
            Set("_sealUntil", 51);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run, 50);
            Assert.That(run.SpecialSealRounds, Is.EqualTo(1));
        }

        [TestCase(SiegePotion.Glove, 0, 3, "8s")]
        [TestCase(SiegePotion.Copy, 1, 0, "2d")]
        [TestCase(SiegePotion.RedInk, 2, 0, "5h")]
        [TestCase(SiegePotion.RedInk, 3, 1, "8d")]
        [TestCase(SiegePotion.BlackInk, 3, 0, "8c")]
        [TestCase(SiegePotion.BlackInk, 0, 1, "2s")]
        [TestCase(SiegePotion.Stone, 0, 1, "3h")]
        [TestCase(SiegePotion.Stone, 4, -1, "Kh")]
        [TestCase(SiegePotion.Joker, 2, 51, "As")]
        public void LegalEditUpdatesPreviewOnlyUntilOneConfirmation(SiegePotion item, int target, int choice, string expected)
        {
            var run = Draw(item);
            Field<SiegePotion[]>(run, "_potions")[2] = SiegePotion.Joker;
            int mana = run.Mana;
            foreach (int i in new[] { 4, 0, 2, 1 })
            {
                run.Reveal(i);
                Assert.That(run.AwaitingSummon, Is.False);
                Assert.That(run.UseSpecial(1, target, choice), Is.False);
                run.ConfirmSummon();
                Assert.That(run.Phase, Is.EqualTo("draw"));
            }
            run.Reveal(3);
            Assert.That(run.AwaitingSummon, Is.True);
            Assert.That(run.CanUseSpecial(1, target, choice), Is.True);
            Assert.That(run.SpecialPreview(1, target, choice), Is.EqualTo(expected));
            Assert.That(run.Cards, Is.EqualTo(Hand));
            Assert.That(run.UseSpecial(1, target, choice), Is.True);
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.None));
            Assert.That(run.SpecialUsed, Is.EqualTo(item));
            Assert.That(run.AwaitingSummon, Is.True);
            Assert.That(run.UseSpecial(2, 0, 50), Is.False);
            Assert.That(run.PotionAt(2), Is.EqualTo(SiegePotion.Joker));
            run.Reveal(-1);
            run.Reveal(target);
            Assert.That(Field<string[]>(run, "_hand"), Is.EqualTo(Hand));
            var edited = Hand.ToArray();
            edited[target] = expected;
            if (item == SiegePotion.Glove) edited[choice] = Hand[target];
            Assert.That(run.Cards, Is.EqualTo(edited));
            Assert.That(run.Mana, Is.EqualTo(mana));
            Assert.That(run.Participants.Count, Is.Zero);
            Assert.That(run.Survivors, Is.Zero);
            int rank = SiegeHand.Evaluate(edited);
            Assert.That(run.Rank, Is.EqualTo(rank));
            Assert.That(run.SummonCards, Is.EqualTo(SiegeHand.SummonCards(edited, rank)));
            Assert.That(run.Clan, Is.EqualTo(SiegeHand.Faction(edited)));
            var planned = run.Summons.ToArray();
            run.ConfirmSummon();
            run.ConfirmSummon();
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Assert.That(run.AwaitingSummon, Is.False);
            Assert.That(run.Participants.Select(u => u.Key), Is.EqualTo(planned));
            Assert.That(run.TogglePotionReservation(2), Is.False);
            run.Fight();
            Assert.That(run.CanUsePotionAt(2), Is.False);
            Assert.That(run.UsePotion(2), Is.False);
            Assert.That(run.PotionAt(2), Is.EqualTo(SiegePotion.Joker));
        }

        [TestCase(SiegePotion.Glove, 2, 2)]
        [TestCase(SiegePotion.Copy, 0, 1)]
        [TestCase(SiegePotion.Copy, 0, 2)]
        [TestCase(SiegePotion.RedInk, 0, 0)]
        [TestCase(SiegePotion.BlackInk, 0, 0)]
        [TestCase(SiegePotion.Stone, 0, -1)]
        [TestCase(SiegePotion.Stone, 0, 1)]
        [TestCase(SiegePotion.Stone, 4, 1)]
        [TestCase(SiegePotion.Stone, 3, 0)]
        [TestCase(SiegePotion.Oracle, 3, 1)]
        [TestCase(SiegePotion.Oracle, 4, 2)]
        [TestCase(SiegePotion.Redraw, 1, 1)]
        [TestCase(SiegePotion.Joker, 1, 0)]
        [TestCase(SiegePotion.Joker, 0, 52)]
        public void NoChangeDuplicatesAndBadArgumentsLeaveEverySlotAlone(SiegePotion item, int target, int choice)
        {
            string[] hand = { "2h", "3h", "2c", "8s", "Ad" };
            var run = Draw(item, hand);
            run.Reveal(-1);
            foreach (var (slot, index, value) in new[] { (1,target,choice), (-1,0,1), (3,0,1), (0,0,1),
                (1,-1,0), (1,5,0), (1,1,int.MinValue), (1,2,int.MaxValue) })
            {
                Assert.That(run.SpecialPreview(slot, index, value), Is.Null);
                Assert.That(run.CanUseSpecial(slot, index, value), Is.False);
                Assert.That(run.UseSpecial(slot, index, value), Is.False);
            }
            Assert.That(run.Cards, Is.EqualTo(hand));
            Assert.That(run.PotionAt(1), Is.EqualTo(item));
            Assert.That(run.SpecialUsed, Is.EqualTo(SiegePotion.None));
            run.ConfirmSummon();
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Assert.That(run.PotionAt(1), Is.EqualTo(item));
        }

        [Test]
        public void JokerMapsExactlyFortySevenUnusedCardsInPickerOrder()
        {
            var run = Draw(SiegePotion.Joker);
            run.Reveal(-1);
            const string suits = "hdcs", ranks = "23456789TJQKA";
            for (int i = 0; i < 52; i++)
            {
                string expected = $"{ranks[i % 13]}{suits[i / 13]}";
                Assert.That(run.SpecialPreview(1, 2, i), Is.EqualTo(Hand.Contains(expected) ? null : expected));
            }
        }

        [TestCase(SiegePotion.Redraw, 0)]
        [TestCase(SiegePotion.Oracle, 0)]
        [TestCase(SiegePotion.Oracle, 1)]
        public void RandomChoicesAreIndependentOfRevealsTargetSlotAndPreviewCount(SiegePotion item, int choice)
        {
            var a = Draw(item);
            var b = Draw(item);
            Field<SiegePotion[]>(a, "_potions")[2] = item;
            a.Reveal(-1);
            foreach (int slot in new[] { 2, 4, 0, 1, 3 }) b.Reveal(slot);
            int state = Field<SiegeRandom>(a, "_combat").State;
            string result = b.SpecialPreview(1, 4, choice);
            Assert.That(result, Is.Not.Null);
            Assert.That(Hand, Has.No.Member(result));
            if (item == SiegePotion.Oracle)
                Assert.That(a.SpecialPreview(1, 4, 1 - choice), Is.Not.EqualTo(result));
            for (int i = 0; i < 30; i++)
                Assert.That(a.SpecialPreview(1 + i % 2, item == SiegePotion.Redraw ? i % 5 : 4, choice), Is.EqualTo(result));
            Assert.That(a.UseSpecial(2, 4, choice), Is.True);
            Assert.That(a.Cards[4], Is.EqualTo(result));
            Assert.That(Field<SiegeRandom>(a, "_combat").State, Is.EqualTo(state));
        }

        [Test]
        public void FinalHandPaysOnceAndRoundTransitionResetsUsage()
        {
            var run = Draw(SiegePotion.Stone, new[] { "9s", "Js", "Qs", "Ks", "As" });
            Field<List<int>>(run, "_relics").Add(25);
            var triggers = new List<int>();
            run.RelicTriggered += e => triggers.Add(e.RelicId);
            int before = run.Mana;
            run.Reveal(-1);
            Assert.That(run.UseSpecial(1, 0, 1), Is.True);
            Assert.That(run.Rank, Is.EqualTo(9));
            Assert.That(run.Summons, Is.EqualTo(new[] { "s9" }));
            Assert.That(run.Mana, Is.EqualTo(before));
            Assert.That(triggers, Is.Empty);
            run.ConfirmSummon();
            run.ConfirmSummon();
            Assert.That(run.Mana, Is.EqualTo(before + SiegeBalance.Parse(_json).TripleMana));
            Assert.That(triggers, Is.EqualTo(new[] { 25 }));
            Assert.That(run.Participants.Count, Is.EqualTo(1));
            run.Fight();
            run.Tick(240);
            Assert.That(run.Wave, Is.EqualTo(2));
            Assert.That(run.SpecialUsed, Is.EqualTo(SiegePotion.None));
            foreach (string key in new[] { "_specialSlot", "_specialTarget", "_specialChoice" })
                Assert.That(Field<int>(run, key), Is.EqualTo(-1));
        }

        [Test]
        public void ClassicAndUnassistedAdventureHandsStillDeployImmediately()
        {
            var classic = SiegeRun.Create(876, _json);
            var adventure = SiegeRun.Create(876, _json).EnableAdventures();
            foreach (var run in new[] { classic, adventure })
            {
                run.Choose(run.Offer[0]);
                run.Reveal(-1);
                Assert.That(run.Phase, Is.EqualTo("prepare"));
                Assert.That(run.AwaitingSummon, Is.False);
            }
            Assert.That(adventure.Cards, Is.EqualTo(classic.Cards));
            Assert.That(adventure.Mana, Is.EqualTo(classic.Mana));
            Assert.That(adventure.Summons, Is.EqualTo(classic.Summons));
            var lesson = SiegeRun.CreatePractice(_json);
            lesson.Choose(lesson.Offer[0]);
            lesson.Reveal(-1);
            Assert.That(lesson.Cards[0], Is.EqualTo("Ts"));
            Assert.That(lesson.Phase, Is.EqualTo("prepare"));
        }

        [Test]
        public void SwappedDealReportsTheOriginalRelicOnlyAtConfirmation()
        {
            var run = Draw(SiegePotion.Glove, new[] { "7h", "5d", "5c", "7s", "Ad" });
            Field<List<int>>(run, "_relics").Add(40);
            typeof(SiegeRun).GetField("_swappedRelic", Private).SetValue(run, 40);
            var triggers = new List<int>();
            run.RelicTriggered += e => triggers.Add(e.RelicId);
            run.Reveal(-1);
            Assert.That(run.Summons, Is.EqualTo(new[] { "h2", "d2" }));
            Assert.That(run.UseSpecial(1, 0, 1), Is.True);
            Assert.That(run.Summons, Is.EqualTo(new[] { "d2", "h2" }));
            Assert.That(run.Clan, Is.EqualTo(SiegeHand.Clans.IndexOf('d')));
            Assert.That(triggers, Is.Empty);
            run.ConfirmSummon();
            run.ConfirmSummon();
            Assert.That(triggers, Is.EqualTo(new[] { 40 }));
        }

        [Test]
        public void SealedHandAutomaticallyDeploysAndKeepsSpecial()
        {
            var run = Draw(SiegePotion.Stone);
            typeof(SiegeRun).GetField("_sealUntil", Private).SetValue(run, run.Wave);
            Assert.That(run.SpecialsBlocked, Is.True);
            run.Reveal(-1);
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Assert.That(run.AwaitingSummon, Is.False);
            Assert.That(run.UseSpecial(1, 0, 1), Is.False);
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.Stone));
        }

        private static void Visit(SiegeRun run, int wave)
        {
            if (run.Wave == 1) run.Choose(run.Offer[0]);
            typeof(SiegeRun).GetProperty("Wave").SetValue(run, wave);
            typeof(SiegeRun).GetProperty("Mana").SetValue(run, 200);
            typeof(SiegeRun).GetMethod("BeginWave", Private).Invoke(run, null);
        }

        [Test]
        public void MerchantKeepsTwoBottlesAtOldPricesAndOnlyBottlesCanBeFree()
        {
            var old = SiegeRun.Create(26, _json);
            var run = SiegeRun.Create(26, _json).EnableAdventures();
            Visit(old, 5);
            Visit(run, 5);
            run.EnableMobileRewards();
            Assert.That(run.Offer, Is.EqualTo(old.Offer));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(SiegeRun.IsSpecial(old.ShopPotionAt(i)), Is.False);
                Assert.That(old.StockBasePrice(i), Is.EqualTo(25));
                if (i == 2) continue;
                Assert.That(run.ShopPotionAt(i), Is.EqualTo(old.ShopPotionAt(i)));
                Assert.That(run.StockBasePrice(i), Is.EqualTo(25));
                Assert.That(run.PotionPriceAt(i), Is.EqualTo(old.PotionPriceAt(i)));
            }
            var special = run.ShopPotionAt(2);
            Assert.That(SiegeRun.IsSpecial(special), Is.True);
            int free = run.FreePotionLeft;
            Assert.That(run.CanFreePotionAt(2), Is.False);
            Assert.That(run.TryFreePotion(2), Is.False);
            Assert.That(run.FreePotionLeft, Is.EqualTo(free));
            Assert.That(run.TryReroll(), Is.True);
            Assert.That(run.ShopPotionAt(2), Is.EqualTo(special));
            int before = run.Mana, price = run.PotionPriceAt(2);
            Assert.That(run.BuyPotion(2), Is.True);
            Assert.That(run.PotionAt(1), Is.EqualTo(special));
            Assert.That(run.TryFreePotion(0), Is.True);
            Assert.That(run.FreePotionLeft, Is.EqualTo(free - 1));
            Assert.That(run.Mana, Is.EqualTo(before - price));
            Assert.That(run.Potions, Is.EqualTo(3));
            Assert.That(run.BottleCount, Is.EqualTo(2));
            Assert.That(run.CanBuyPotionAt(1), Is.False);
            Assert.That(run.PotionSellPriceAt(0), Is.EqualTo(12));
            Assert.That(run.PotionSellPriceAt(2), Is.EqualTo(12));
            int refund = run.StockBasePrice(2) / 2;
            Assert.That(run.PotionSellPriceAt(1), Is.EqualTo(refund));
            Assert.That(run.SellPotion(1), Is.True);
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.None));
            Assert.That(run.PotionAt(2), Is.EqualTo(run.ShopPotionAt(0)));
            Assert.That(run.Mana, Is.EqualTo(before - price + refund));
            Assert.That(run.BuyPotion(2), Is.False);
            Assert.That(run.CanBuyPotionAt(1), Is.True);
        }

        [TestCase(SiegePotion.Glove, 25, 12)]
        [TestCase(SiegePotion.Copy, 60, 30)]
        [TestCase(SiegePotion.Redraw, 40, 20)]
        [TestCase(SiegePotion.RedInk, 30, 15)]
        [TestCase(SiegePotion.BlackInk, 30, 15)]
        [TestCase(SiegePotion.Stone, 55, 27)]
        [TestCase(SiegePotion.Oracle, 45, 22)]
        [TestCase(SiegePotion.Joker, 90, 45)]
        public void CardPricesUseTheStockForBuyingAndTheBeltForResale(SiegePotion card, int price, int refund)
        {
            var run = SiegeRun.Create(26, _json).EnableAdventures();
            Visit(run, 5);
            typeof(SiegeRun).GetProperty("SaleSlot").SetValue(run, -1);
            Field<SiegePotion[]>(run, "_shopPotions")[2] = card;
            Assert.That(run.StockBasePrice(2), Is.EqualTo(price));
            Assert.That(run.PotionPriceAt(2), Is.EqualTo(price));
            var mana = typeof(SiegeRun).GetProperty("Mana");
            mana.SetValue(run, price - 1);
            Assert.That(run.BuyPotion(2), Is.False);
            Assert.That(run.Mana, Is.EqualTo(price - 1));
            mana.SetValue(run, price);
            Assert.That(run.BuyPotion(2), Is.True);
            Assert.That(run.Mana, Is.Zero);
            Assert.That(run.PotionAt(1), Is.EqualTo(card));
            Assert.That(run.PotionSellPriceAt(1), Is.EqualTo(refund));
            Assert.That(run.PotionSellPriceAt(2), Is.Zero);
            mana.SetValue(run, int.MaxValue - refund + 1);
            Assert.That(run.CanSellPotionAt(1), Is.False);
            Assert.That(run.SellPotion(1), Is.False);
            Assert.That(run.PotionAt(1), Is.EqualTo(card));
            mana.SetValue(run, int.MaxValue - refund);
            Assert.That(run.CanSellPotionAt(1), Is.True);
            Assert.That(run.SellPotion(1), Is.True);
            Assert.That(run.Mana, Is.EqualTo(int.MaxValue));
            Assert.That(run.PotionSellPriceAt(1), Is.Zero);
            Assert.That(run.SellPotion(1), Is.False);
        }

        [TestCase(-20, 44, 33, 20)]
        [TestCase(0, 55, 41, 25)]
        [TestCase(20, 66, 49, 30)]
        public void VisitAdjustmentPrecedesSlotSaleAndNeitherChangesResale(int modifier, int visit, int cost, int bottle)
        {
            var run = SiegeRun.Create(26, _json).EnableAdventures();
            Visit(run, 5);
            Field<SiegePotion[]>(run, "_shopPotions")[2] = SiegePotion.Stone;
            typeof(SiegeRun).GetField("_shopWave", Private).SetValue(run, run.Wave);
            typeof(SiegeRun).GetField("_shopPercent", Private).SetValue(run, modifier);
            typeof(SiegeRun).GetProperty("SaleSlot").SetValue(run, run.Offer.Count + 2);
            Assert.That(run.StockBasePrice(2), Is.EqualTo(55));
            Assert.That(run.VisitPrice(55), Is.EqualTo(visit));
            Assert.That(run.PotionPriceAt(2), Is.EqualTo(cost));
            Assert.That(run.PotionPriceAt(0), Is.EqualTo(bottle));
            int before = run.Mana;
            Assert.That(run.BuyPotion(2), Is.True);
            Assert.That(run.Mana, Is.EqualTo(before - cost));
            Assert.That(run.PotionSellPriceAt(0), Is.EqualTo(12));
            Assert.That(run.PotionSellPriceAt(1), Is.EqualTo(27));
            Assert.That(run.SellPotion(1), Is.True);
            Assert.That(run.Mana, Is.EqualTo(before - cost + 27));
        }

        [TestCase(73, SiegePotion.Copy, 60, 30)]
        [TestCase(21, SiegePotion.Oracle, 45, 22)]
        public void MarketResumePreservesPriceAndRefundAfterPassingAnEvent(int seed, SiegePotion card, int price, int refund)
        {
            var run = SiegeRun.CreateForProfile(seed, _json, null, null, difficulty: 0).EnableAdventures();
            run.Choose(run.Offer[0]);
            for (int wave = 1; wave < 5; wave++)
            {
                if (run.HasPendingEvent)
                    Assert.That(run.ResolveEvent(run.EventChoices - 1), Is.True);
                run.Reveal(-1);
                run.Fight();
                run.Tick(240);
            }
            Assert.That(run.ShopPotionAt(2), Is.EqualTo(card));
            int before = run.Mana, cost = run.PotionPriceAt(2);
            Assert.That(run.BuyPotion(2), Is.True);
            Assert.That(SiegeRun.TryRestoreProgress(_json, run.CaptureProgress(), out var restored), Is.True);
            Assert.That(restored.StockBasePrice(2), Is.EqualTo(price));
            Assert.That(restored.PotionPriceAt(2), Is.EqualTo(cost));
            Assert.That(restored.PotionSellPriceAt(1), Is.EqualTo(refund));
            Assert.That(restored.SellPotion(1), Is.True);
            Assert.That(restored.Mana, Is.EqualTo(before - cost + refund));
            Assert.That(restored.BuyPotion(2), Is.False);
        }

        [Test]
        public void AllEightSpecialsAppearAndJokerIsRarerThanEveryOtherCard()
        {
            var counts = new int[8];
            for (int seed = 0; seed < 64; seed++)
            {
                var run = SiegeRun.Create(seed, _json).EnableAdventures();
                for (int wave = 5; wave <= 50; wave += 5)
                {
                    Visit(run, wave);
                    var item = run.ShopPotionAt(2);
                    Assert.That(SiegeRun.IsSpecial(item), Is.True);
                    counts[(int)item - (int)SiegePotion.Glove]++;
                    run.Choose(-1);
                }
            }
            Assert.That(counts[7], Is.Positive.And.LessThan(counts.Take(7).Min()));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void PracticeRequiresTheOfferedStoneAndTheFirstNine(int opening)
        {
            var run = SiegeRun.CreatePractice(_json).EnableAdventures();
            run.Choose(run.Offer[opening]);
            Assert.That(run.HasPendingEvent, Is.True);
            Assert.That(run.EventTitle, Is.EqualTo("떠돌이 마술사"));
            Assert.That(run.EventChoices, Is.EqualTo(1));
            Assert.That(run.EventCard(0), Is.EqualTo(SiegePotion.Stone));
            Assert.That(run.ResolveEvent(1), Is.False);
            run.Reveal(-1);
            Assert.That(run.Cards.All(c => c == null), Is.True);
            Assert.That(run.ResolveEvent(0), Is.True);
            Assert.That(run.PotionAt(1), Is.EqualTo(SiegePotion.Stone));
            run.Reveal(-1);
            Assert.That(run.Cards, Is.EqualTo(new[] { "9s", "Js", "Qs", "Ks", "As" }));
            run.ConfirmSummon();
            Assert.That(run.AwaitingSummon, Is.True);
            Assert.That(run.UseSpecial(1, 0, -1), Is.False);
            Assert.That(run.UseSpecial(1, 1, -1), Is.False);
            Assert.That(run.UseSpecial(1, 0, 1), Is.True);
            Assert.That(run.PotionAt(0), Is.EqualTo(SiegePotion.Guard));
            run.ConfirmSummon();
            Assert.That(run.Rank, Is.EqualTo(9));
            Assert.That(run.Survivors, Is.EqualTo(1));
            run.Fight();
            run.Tick(240);
            run.Choose(run.Offer[0]);
            Assert.That(run.IsMarket, Is.True);
            Assert.That(Enumerable.Range(0, 3).Any(i => SiegeRun.IsSpecial(run.ShopPotionAt(i))), Is.False);
        }
    }
}
