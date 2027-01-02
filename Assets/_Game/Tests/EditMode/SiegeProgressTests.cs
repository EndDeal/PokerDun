using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeProgressTests
    {
        private static string Json => File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
        private static SiegeRun Start(int seed) => SiegeRun.CreateForProfile(seed, Json, null, null, difficulty: 0);

        private static SiegeRun Resume(SiegeRun original)
        {
            Assert.That(original.CanSaveProgress, Is.True);
            var bytes = original.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(Json, bytes, out var result), Is.True);
            Assert.That(result.CaptureProgress(), Is.EqualTo(bytes));
            Assert.That(result.Opening, Is.EqualTo(original.Opening));
            Assert.That(result.Cards, Is.EqualTo(original.Cards));
            Assert.That(result.Summons, Is.EqualTo(original.Summons));
            Assert.That(result.SummonSources, Is.EqualTo(original.SummonSources));
            Assert.That(result.SummonCards, Is.EqualTo(original.SummonCards));
            Assert.That(result.Units.Select(u => (u.Id, u.Key, u.Hp, u.X, u.Y)),
                Is.EqualTo(original.Units.Select(u => (u.Id, u.Key, u.Hp, u.X, u.Y))));
            return result;
        }

        private static void Fight(SiegeRun run)
        {
            if (run.Phase == "draw") run.Reveal(-1);
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            run.Fight();
            run.Tick(240);
            Assert.That(run.Phase, Is.Not.EqualTo("battle"));
        }

        private static SiegeRun FifthRound(int seed)
        {
            var run = Start(seed);
            run.Choose(run.Offer[0]);
            for (int i = 1; i < 5; i++) Fight(run);
            Assert.That(run.IsMarket, Is.True);
            return run;
        }

        [Test]
        public void IndependentOpeningAndNonSequentialRevealKeepTheFrozenUnlockPool()
        {
            var profile = new SiegeCodex();
            for (int i = 0; i < 25; i++) profile.DiscoverRelic(i);
            for (int i = 0; i < 4; i++) profile.AddTraits(i, 10000);
            var run = SiegeRun.CreateForProfile(-172, Json, new[] { 10, 11, 12 }, profile, 978, 0);
            var resumed = Resume(run);
            foreach (var copy in new[] { run, resumed })
            {
                copy.Choose(copy.Offer[0]);
                copy.Reveal(4);
                copy.Reveal(1);
            }
            resumed = Resume(resumed);
            Assert.That(resumed.Cards.Select(c => c != null), Is.EqualTo(new[] { false, true, false, false, true }));
            for (int i = 1; i < 5; i++)
            {
                Fight(run);
                Fight(resumed);
                Assert.That(resumed.CaptureProgress(), Is.EqualTo(run.CaptureProgress()));
            }
            Assert.That(resumed.IsMarket, Is.True);
        }

        [Test]
        public void RerolledDiscountPurchasedRelicAndSoldPotionDoNotReset()
        {
            var run = FifthRound(1);
            Assert.That(run.SaleSlot, Is.GreaterThanOrEqualTo(0));
            Assert.That(run.TryReroll(), Is.True);
            var rerolled = Resume(run);
            Assert.That(rerolled.TryReroll(), Is.False);
            Assert.That(rerolled.SaleSlot, Is.EqualTo(run.SaleSlot));
            Assert.That(rerolled.BuyPotion(2), Is.True);
            Assert.That(rerolled.SellPotion(1), Is.True);
            Assert.That(rerolled.BuyRelic(rerolled.Offer[0]), Is.True);
            var after = Resume(rerolled);
            Assert.That(after.BoughtPotionAt(2) && after.BoughtRelic, Is.True);
            Assert.That(after.BuyPotion(2) || after.SellPotion(1) || after.BuyRelic(after.Offer[1]), Is.False);
            for (int i = 0; i < 3; i++)
            {
                Assert.That(after.ShopPotionAt(i), Is.EqualTo(run.ShopPotionAt(i)));
                Assert.That(after.PotionPriceAt(i), Is.EqualTo(run.PotionPriceAt(i)));
            }
            Assert.That(after.Mana, Is.EqualTo(rerolled.Mana));
        }

        [Test]
        public void PinnedFighterLevelsAndReservedPotionShareTheSameCombatAndNextHand()
        {
            var run = Start(3);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            int id = run.Units.First(u => u.Ally).Id;
            Assert.That(run.PlaceUnit(id, 119.125, 12.25), Is.True);
            run.Upgrade(run.Clan);
            Assert.That(run.Levels[run.Clan], Is.EqualTo(1));
            Assert.That(run.TogglePotionReservation(0), Is.True);
            var resumed = Resume(run);
            Assert.That(resumed.IsPlaced(id) && resumed.IsPotionReserved(0), Is.True);
            Fight(run);
            Fight(resumed);
            Assert.That(resumed.Phase, Is.EqualTo("draw"));
            Assert.That(resumed.PotionAt(0), Is.EqualTo(SiegePotion.None));
            run.Reveal(-1);
            resumed.Reveal(-1);
            Assert.That(resumed.CaptureProgress(), Is.EqualTo(run.CaptureProgress()));
        }

        [Test]
        public void FreeRewardDoesNotRepeatVictoryOrSkipTheFollowingWave()
        {
            var run = FifthRound(3);
            for (int wave = 5; wave <= 10; wave++)
            {
                if (run.IsMarket) run.Choose(-1);
                Fight(run);
            }
            Assert.That(run.EliteReward, Is.True);
            var resumed = Resume(run);
            Assert.That(resumed.IsMarket || resumed.CanReroll, Is.False);
            run.Choose(run.Offer[1]);
            resumed.Choose(resumed.Offer[1]);
            Assert.That(resumed.Wave, Is.EqualTo(11));
            Assert.That(resumed.CaptureProgress(), Is.EqualTo(run.CaptureProgress()));
        }

        [Test]
        public void SpentFeatherAndCasualtiesRemainInTheSameRunLedger()
        {
            var run = FifthRound(2);
            Assert.That(run.BuyRelic(39), Is.True);
            for (int i = 0; i < 46 && !run.PhoenixUsed && run.CanSaveProgress; i++)
            {
                if (run.IsMarket) run.Choose(-1);
                if (run.EliteReward) run.Choose(run.Offer[0]);
                Fight(run);
            }
            Assert.That(run.PhoenixUsed, Is.True);
            var resumed = Resume(run);
            Assert.That(resumed.PhoenixUsed, Is.True);
            Fight(run);
            Fight(resumed);
            Assert.That(resumed.Phase, Is.EqualTo("lost"));
            Assert.That(resumed.CaptureProgress(), Is.Null);
            SiegeRecord End(SiegeRun r)
            {
                var history = new SiegeHistory();
                Assert.That(history.Add(r, DateTime.Today), Is.True);
                Assert.That(history.Add(r, DateTime.Today), Is.False);
                return history.Records[0];
            }
            var a = End(run);
            var b = End(resumed);
            Assert.That(a.Fighters.Length, Is.GreaterThan(5));
            Assert.That(b.Fighters.Select(f => (f.Id, f.Wave, f.Key, f.Dealt, f.Taken, f.Blocked, f.Kills)),
                Is.EqualTo(a.Fighters.Select(f => (f.Id, f.Wave, f.Key, f.Dealt, f.Taken, f.Blocked, f.Kills))));
            Assert.That(b.PotionDamage, Is.EqualTo(a.PotionDamage));
        }

        [Test]
        public void AbsoluteBattleCursorReplaysPotionAtRecordedStepAndFinishesIdentically()
        {
            var original = FifthRound(1);
            int slot = Enumerable.Range(0, SiegeRun.ShopPotionCount)
                .First(i => original.ShopPotionAt(i) != SiegePotion.Guard);
            Assert.That(original.BuyPotion(slot), Is.True);
            original.Choose(-1);
            original.Reveal(-1);
            Assert.That(original.TogglePotionReservation(1), Is.True);
            var replay = Resume(original);
            original.Fight();
            original.Tick(.137f);
            int at = original.BattleSteps;
            Assert.That(at, Is.EqualTo(9));
            Assert.That(original.UsePotion(0), Is.True);
            original.Tick(.439f);
            replay.Fight();
            Assert.That(replay.BattleSteps, Is.Zero);
            Assert.That(replay.ResumeSteps(at, 0), Is.True);
            Assert.That(replay.UsePotion(0), Is.True);
            void Compare()
            {
                Assert.That(replay.BattleSteps, Is.EqualTo(original.BattleSteps));
                Assert.That(replay.BattleRemainder, Is.EqualTo(original.BattleRemainder));
                Assert.That(replay.PotionSecondsLeft, Is.EqualTo(original.PotionSecondsLeft));
                Assert.That(replay.Mana, Is.EqualTo(original.Mana));
                Assert.That(replay.Units.Select(u => (u.Id, u.Hp, u.X, u.Y, u.AttackTime)),
                    Is.EqualTo(original.Units.Select(u => (u.Id, u.Hp, u.X, u.Y, u.AttackTime))));
            }
            Assert.That(replay.ResumeSteps(original.BattleSteps, original.BattleRemainder), Is.True);
            Compare();
            // Stop after the last enemy is gone, while the result delay is still active.
            for (int i = 0; i < 4000 && original.Units.Any(u => !u.Ally); i++) original.Tick(.03f);
            Assert.That(original.Units.Any(u => !u.Ally), Is.False);
            original.Tick(.83f);
            Assert.That(original.Phase, Is.EqualTo("battle"));
            Assert.That(replay.ResumeSteps(original.BattleSteps, original.BattleRemainder), Is.True);
            Compare();
            original.Tick(1.1f);
            replay.Tick(1.1f);
            Assert.That(original.Phase, Is.EqualTo("draw"));
            Assert.That(replay.CaptureProgress(), Is.EqualTo(original.CaptureProgress()));
            replay.Reveal(-1);
            replay.Fight();
            Assert.That(replay.BattleSteps, Is.Zero);
            Assert.That(replay.BattleRemainder, Is.Zero);
        }

        [Test]
        public void CursorRejectsBackwardOutOfRangeAndPastEndRequests()
        {
            var run = Start(1);
            Assert.That(run.ResumeSteps(0, 0), Is.False);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            run.Fight();
            Assert.That(run.CaptureProgress(), Is.Null);
            Assert.That(run.ResumeSteps(7, .001), Is.True);
            Assert.That(run.ResumeSteps(7, .002), Is.True);
            Assert.That(run.ResumeSteps(6, 0), Is.False);
            Assert.That(run.ResumeSteps(36001, 0), Is.False);
            foreach (double invalid in new[] { double.NaN, -1, 1d / 60, double.PositiveInfinity })
                Assert.That(run.ResumeSteps(8, invalid), Is.False);
            Assert.That(run.BattleSteps, Is.EqualTo(7));
            Assert.That(run.BattleRemainder, Is.EqualTo(.002));
            Assert.That(run.ResumeSteps(36000, 0), Is.False);
            Assert.That(run.Phase, Is.Not.EqualTo("battle"));
        }

        [Test]
        public void RejectsDamageTruncationUnknownVersionOversizeAndPractice()
        {
            Assert.That(SiegeRun.CreatePractice(Json).CaptureProgress(), Is.Null);
            string json = Json;
            void Reject(byte[] bytes)
            {
                Assert.That(SiegeRun.TryRestoreProgress(json, bytes, out var run), Is.False);
                Assert.That(run, Is.Null);
            }
            Reject(null);
            Reject(new byte[SiegeRun.MaxProgressBytes + 1]);
            var data = Start(1).CaptureProgress();
            for (int n = 0; n < data.Length; n++) Reject(data.Take(n).ToArray());
            for (int n = 0; n < data.Length; n++)
            {
                data[n] ^= 0x80;
                Reject(data);
                data[n] ^= 0x80;
            }
            // A valid envelope must not disguise a malformed object graph.
            var invalid = Start(1);
            invalid.Levels[0] = -5;
            Reject(invalid.CaptureProgress());
        }
    }
}
