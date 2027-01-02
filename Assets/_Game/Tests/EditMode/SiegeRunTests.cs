using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Poker;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeRunTests
    {
        internal const int CrownSeed = 32;
        private const float Step = 1f / 60f;
        private string _json;

        [OneTimeSetUp]
        public void LoadBalance()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
        }

        [Test]
        public void OpeningIsMandatoryAndOnlyTheOfferedRelicCanBeTakenOnce()
        {
            var run = SiegeRun.Create(0, _json);
            run.Choose(-1);
            run.Choose(9);
            run.Reveal(-1);
            run.Fight();
            Assert.That(run.Phase, Is.EqualTo("offer"));
            Assert.That(run.Wave, Is.EqualTo(1));
            Assert.That(run.Survivors, Is.Zero);
            Assert.That(run.Offer, Is.EqualTo(new[] { 18, 17, 42 }));
            Assert.That(run.Relics, Is.Empty);
            AssertHidden(run);
            Assert.That(run.Units.Select(u => u.Key), Is.EquivalentTo(new[] { "knight", "knight", "knight", "mage" }));

            run.Choose(41); // Free but not offered.
            Assert.That(run.Phase, Is.EqualTo("offer"));
            run.Choose(42);
            run.Choose(17);
            Assert.That(run.Phase, Is.EqualTo("draw"));
            Assert.That(run.Offer, Is.Empty);
            Assert.That(run.Relics, Is.EqualTo(new[] { 42 }));
            Assert.That(run.Mana, Is.EqualTo(80));
        }

        [TestCase(false, 28)]
        [TestCase(true, 44)]
        public void OpeningPoolIncludesAllAndOnlyEligibleFreeRelics(bool unlocked, int expectedCount)
        {
            var balance = SiegeBalance.Parse(_json);
            var profile = new SiegeCodex();
            if (unlocked)
                for (int clan = 0; clan < 4; clan++) profile.AddTraits(clan, balance.TraitGoals[clan]);
            if (unlocked)
                for (int i=0; i<balance.UnlockGoals.Max(); i++) profile.DiscoverRelic(i);
            var prices = balance.Prices;
            var eligible = Enumerable.Range(0, prices.Length)
                .Where(i => i != 9 && !balance.MarketOnlyRelics.Contains(i) && profile.CanOfferRelic(i, balance)).ToArray();
            Assert.That(eligible.Length, Is.EqualTo(expectedCount));
            var seen = new bool[prices.Length];
            for (int seed = 0; seed < 256; seed++)
            {
                var run = unlocked ? SiegeRun.CreateForProfile(seed, _json, null, profile) : SiegeRun.Create(seed, _json);
                Assert.That(run.Offer, Is.EqualTo(run.Opening));
                Assert.That(run.Offer.Count, Is.EqualTo(3));
                Assert.That(run.Offer.Distinct().Count(), Is.EqualTo(3));
                Assert.That(run.Offer.Except(eligible), Is.Empty);
                foreach (int id in run.Offer) seen[id] = true;
            }
            Assert.That(eligible.All(id => seen[id]), Is.True);
        }

        [Test]
        public void ReplaysExcludeAllThreePreviousChoicesWithoutForcingASuit()
        {
            var previous = new[] { 40, 41, 42 };
            for (int seed = 0; seed < 64; seed++)
            {
                var run = SiegeRun.Create(seed, _json, previous);
                if (seed == 0) Assert.That(run.Opening, Is.EqualTo(new[] { 56, 13, 17 }));
                Assert.That(run.Opening.Count, Is.EqualTo(3));
                Assert.That(run.Opening.Distinct().Count(), Is.EqualTo(3));
                Assert.That(run.Opening.Intersect(previous), Is.Empty);
                Assert.That(SiegeRun.Create(seed, _json, previous).Opening, Is.EqualTo(run.Opening));
                var independent = SiegeRun.Create(seed, _json, previous, 31);
                Assert.That(independent.Opening.Intersect(previous), Is.Empty);
                previous = run.Opening.ToArray();
            }
        }

        [Test]
        public void OpeningSeedChangesOnlyTheOpeningStream()
        {
            var first = SiegeRun.Create(17, _json, null, 42);
            var other = SiegeRun.Create(1, _json, null, 42);
            Assert.That(first.Opening, Is.EqualTo(new[] { 57, 40, 29 }));
            Assert.That(other.Opening, Is.EqualTo(first.Opening));
            Assert.That(SiegeRun.Create(17, _json, null, 89).Opening[0], Is.EqualTo(2));
            Assert.That(SiegeRun.Create(17, _json, null, 16).Opening[0], Is.EqualTo(30));
            var standard = SiegeRun.Create(17, _json);
            Assert.That(standard.Opening, Is.EqualTo(new[] { 30, 29, 17 }));
            Assert.That(SiegeRun.Create(17, _json, null, 17 ^ 91221).Opening, Is.EqualTo(standard.Opening));
        }

        [Test]
        public void MarketKeepsItsSeededOrderWithAndWithoutAnIndependentOpening()
        {
            var suits = new[] { 40, 41, 42 };
            var mixed = new[] { 13, 30, 43 };
            foreach (var previous in new[] { null, suits, mixed })
            {
                int[] expected = previous == null ? new[] { 36, 19, 24 } : new[] { 27, 29, 15 };
                foreach (var run in new[] { SiegeRun.Create(0, _json, previous),
                    SiegeRun.Create(0, _json, previous, 83) })
                {
                    run.Choose(run.Offer[0]);
                    for (int wave = 1; wave <= 4; wave++)
                    {
                        run.Reveal(-1);
                        FinishBattle(run);
                    }
                    Assert.That(run.Wave, Is.EqualTo(5));
                    Assert.That(run.Offer, Is.EqualTo(expected));
                }
            }
        }

        [Test]
        public void SuitRelicsPreserveRankAndCardUniquenessAcrossEveryWave()
        {
            var balance = SiegeBalance.Parse(_json);
            Assert.That(balance.SuitFavoritePercent, Is.EqualTo(new[] { 70, 80, 90, 70 }));
            var random = new Random(340981);
            for (int clan = 0; clan < 4; clan++)
            {
                int favored = 0;
                for (int i = 0; i < 2000; i++)
                {
                    int wave = i % balance.Layouts.Length + 1, seed = random.Next(), cold = i % 3;
                    var original = SiegeHand.Deal(new SiegeRandom(seed), balance, wave, cold, Array.Empty<int>());
                    var hand = SiegeHand.Deal(new SiegeRandom(seed), balance, wave, cold, new[] { 40 + clan });
                    Assert.That(SiegeHand.Evaluate(hand), Is.EqualTo(SiegeHand.Evaluate(original)));
                    Assert.That(hand.Distinct().Count(), Is.EqualTo(5));
                    if (wave == 1) Assert.That(hand.Select(card => card[1]).Distinct().Count(), Is.EqualTo(4));
                    if (SiegeHand.Faction(hand) == clan) favored++;
                }
                Assert.That(favored / 2000.0, Is.EqualTo(balance.SuitFavoritePercent[clan] / 100.0).Within(.035));
            }
        }

        [TestCase("Kh 7h 4h Ac 2s", 0, 0, "Ac")]
        [TestCase("2d 9h 2c Jh 4h", 1, 1, "2d")]
        [TestCase("8s Jd Js 8h Ac", 2, 1, "8s Jd")]
        [TestCase("8s Js Jd 8h Ac", 2, 1, "8s Js")]
        [TestCase("3s As 3h Ts 3c", 3, 2, "3s")]
        [TestCase("3h As 5d 4h 2c", 4, 2, "5d 4h")]
        [TestCase("Jh Ac Qs Td Kh", 4, 2, "Ac Kh")]
        [TestCase("2c 4s 6d 3c 5s", 4, 2, "6d 5s")]
        [TestCase("3c Kc Qc 6c 4c", 5, 3, "3c")]
        [TestCase("9d 3h 3s 9h 3c", 6, 3, "3h 9d")]
        [TestCase("3c 5h 5d 5s 5c", 7, 4, "5h")]
        [TestCase("5d 6d 7d 8d 9d", 8, 5, "5d")]
        [TestCase("Ts Js Qs Ks As", 9, 6, "Ts")]
        public void HandUsesOnlyItsDecidingCardsInSlotOrder(string sample, int rank, int grade, string selected)
        {
            var balance = SiegeBalance.Parse(_json);
            string[] Shift(string text, int offset) => text.Split(' ').Select(card =>
                card.Substring(0, 1) + "hcds"[("hcds".IndexOf(card[1]) + offset) % 4]).ToArray();

            for (int shift = 0; shift < 4; shift++)
            {
                var cards = Shift(sample, shift);
                var picks = Shift(selected, shift);
                int firstClan = "hcds".IndexOf(picks[0][1]);
                Assert.That(SiegeHand.Evaluate(cards), Is.EqualTo(rank));
                Assert.That(SiegeHand.Faction(cards), Is.EqualTo(firstClan));
                Assert.That(SiegeHand.SummonCards(cards, rank), Is.EqualTo(picks));
                Assert.That(SiegeHand.SummonCount(rank), Is.EqualTo(picks.Length));
                Assert.That(SiegeHand.Grade(rank), Is.EqualTo(grade));

                var summons = new List<string>();
                var sources = new List<int>();
                SiegeHand.Plan(cards, rank, firstClan, 0, Array.Empty<int>(), balance, summons, sources);
                Assert.That(summons, Is.EqualTo(picks.Select(card => card[1].ToString() + rank)));
                Assert.That(sources, Is.EqualTo(Enumerable.Repeat(-1, picks.Length)));
                foreach (string key in summons)
                    Assert.That(balance[key].Count, Is.EqualTo(picks.Length), key);
            }
        }

        [TestCase("Kh 7d 4h Ac 2s", "c1 c1")]
        [TestCase("2d 9h 2c Js 4h", "d3 d3")]
        [TestCase("8s Jd Js 8h Ac", "s3 d2 s3")]
        [TestCase("3d As 3h Ts 3c", "d5 d5")]
        [TestCase("3h As 5d 4h 2c", "d5 h4 d5")]
        [TestCase("9d 3h 3s 9h 3c", "h7 d6 h7")]
        [TestCase("3c 5h 5d 5s 5c", "h8 h8")]
        [TestCase("2d 9h 2c Jh 4h", "d1 d1")]
        public void LensPromotesOnlyTheFirstSummonWithFourSuitsAndMirrorCopiesItsFinalRank(
            string sample, string expected)
        {
            var cards = sample.Split(' ');
            var summons = new List<string>();
            var sources = new List<int>();
            SiegeHand.Plan(cards, SiegeHand.Evaluate(cards), SiegeHand.Faction(cards), 0, new[] { 30, 1 },
                SiegeBalance.Parse(_json), summons, sources);
            Assert.That(summons, Is.EqualTo(expected.Split(' ')));
            Assert.That(sources[0], Is.EqualTo(cards.Select(c => c[1]).Distinct().Count() == 4 ? 30 : -1));
            if (summons.Count == 3) Assert.That(sources[1], Is.EqualTo(-1));
            Assert.That(sources.Last(), Is.EqualTo(1));
        }

        [Test]
        public void InconsistentDataCannotSilentlyIncreaseOrDropAHandSummon()
        {
            int key = _json.IndexOf("\"h2\"", StringComparison.Ordinal);
            int field = _json.IndexOf("\"Count\"", key, StringComparison.Ordinal);
            int value = _json.IndexOf('2', field);
            Assert.That(value, Is.LessThan(_json.IndexOf('}', key)));
            string invalid = _json.Remove(value, 1).Insert(value, "1");
            var error = Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(invalid));
            Assert.That(error.Message, Does.Contain("h2"));
        }

        [TestCase("[70,80,90]")]
        [TestCase("[24,80,90,70]")]
        [TestCase("[70,80,101,70]")]
        public void SuitBiasRejectsInvalidTables(string rates)
        {
            var bad = _json.Replace("[70,80,90,70]", rates);
            Assert.That(bad, Is.Not.EqualTo(_json));
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(bad));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void OnlyTargetableFrontUnitsProtectTheBackLine(bool waiting, bool fallsThisTick)
        {
            var run = Start(13, 43);
            run.Reveal(-1);
            run.Fight();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var units = (List<SiegeUnit>)typeof(SiegeRun).GetField("_units", flags).GetValue(run);
            units.Clear();
            var spawn = typeof(SiegeRun).GetMethod("Spawn", flags);
            SiegeUnit Place(string key, double x, double delay = 0)
            {
                var unit = (SiegeUnit)spawn.Invoke(run, new object[] { key, -1 });
                void Set(string name, double value) => typeof(SiegeUnit).GetProperty(name, flags).SetValue(unit, value);
                Set("PosX", x);
                Set("PosY", 50);
                Set("Cooldown", unit.Ally ? 10 : 0);
                Set("SpawnDelay", delay);
                return unit;
            }

            var front = Place("h0", fallsThisTick ? 215 : 170, waiting ? 1 : 0);
            var rear = Place("s0", 210);
            if (fallsThisTick)
            {
                typeof(SiegeUnit).GetProperty("Hp").SetValue(front, 1);
                Place("knight", 225);
            }
            Place("knight", 225);
            typeof(SiegeRun).GetMethod("SimulateStep", flags).Invoke(run, null);
            Assert.That(units.Contains(front), Is.EqualTo(!fallsThisTick));
            Assert.That(rear.Hp < rear.MaxHp, Is.EqualTo(waiting || fallsThisTick));
        }

        [TestCase("h0", 48, true, false, true)]  // Exactly four units short with an ally in the way.
        [TestCase("h0", 49, true, false, false)]
        [TestCase("h0", 48, false, false, false)]
        [TestCase("h0", 50, false, true, true)]   // Reachable second knight, high assignment penalty.
        [TestCase("s0", 54, true, false, false)]  // Back line never extends its range.
        public void PursuitRescueRequiresContinuousMeleeObstruction(string key, int distance, bool blocked,
            bool alternative, bool expectHit)
        {
            var run = Start(2, 43);
            run.Reveal(-1);
            run.Fight();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var spawn = typeof(SiegeRun).GetMethod("Spawn", flags);
            var unit = (SiegeUnit)spawn.Invoke(run, new object[] { key, -1 });
            var ally = run.Units.First(u => u.Key == "d2");
            var enemies = run.Units.Where(u => u.Key == "knight").ToArray();
            void Set(SiegeUnit u, string property, object value) =>
                typeof(SiegeUnit).GetProperty(property, flags).SetValue(u, value);
            void Place(SiegeUnit u, double x)
            {
                Set(u, "PosX", x);
                Set(u, "PosY", 50.0);
                Set(u, "SpawnDelay", 0.0);
            }
            var act = typeof(SiegeRun).GetMethod("Act", flags);
            // Hold the formation in place and isolate one unit's target selection for 25 simulation steps.
            foreach (var u in run.Units) Place(u, 410);
            if (blocked) Place(ally, 218);
            Place(enemies[0], 200 + distance);
            if (alternative) Place(enemies[1], 243);
            Set(unit, "Cooldown", 0.0);
            for (int tick = 0; tick <= 24; tick++)
            {
                Place(unit, 200);
                Set(enemies[0], "Assigned", 0);
                Set(enemies[1], "Assigned", 4);
                act.Invoke(run, new object[] { unit, true });
                Assert.That(unit.AttackTime > 0, Is.EqualTo(expectHit && tick == 24), $"tick {tick}");
            }
            Assert.That(enemies[0].Hp < enemies[0].MaxHp, Is.EqualTo(expectHit && !alternative));
            Assert.That(enemies[1].Hp < enemies[1].MaxHp, Is.EqualTo(expectHit && alternative));
        }

        [Test]
        public void DamageSignalsReportActualHealthLossAndPreventedDamage()
        {
            var run = Start(13, 43);
            run.Reveal(-1);
            var demon = run.Units.Single(u => u.Key == "s2");
            var golem = run.Units.Single(u => u.Key == "d2");
            int beforeShot = 0, shotTarget = 0, guards = 0;
            var criticals = new List<int>();
            run.Cue += cue =>
            {
                if (cue.Kind == "guard")
                {
                    Assert.That(cue.ActorId, Is.EqualTo(golem.Id));
                    Assert.That(cue.TargetId, Is.EqualTo(golem.Id));
                    Assert.That(cue.Amount, Is.Positive);
                    guards++;
                }
                if (cue.ActorId != demon.Id) return;
                var target = run.Units.Single(u => u.Id == cue.TargetId);
                if (cue.Kind == "bolt")
                {
                    beforeShot = target.Hp;
                    shotTarget = target.Id;
                }
                if (cue.Kind != "crit") return;
                Assert.That(target.Ally, Is.False);
                Assert.That(target.Id, Is.EqualTo(shotTarget));
                Assert.That(target.Key, Is.EqualTo("knight"));
                Assert.That(target.Hp, Is.LessThan(0), "The hit must overkill its target.");
                Assert.That(cue.Amount, Is.EqualTo(beforeShot - Math.Max(0, target.Hp)));
                criticals.Add(cue.Amount);
            };
            FinishBattle(run);
            Assert.That(guards, Is.Positive);
            // The two knights start at 36 HP and lose 30 and 21 before the final shots.
            Assert.That(criticals, Is.EqualTo(new[] { 6, 15 }), string.Join(",", criticals));
        }

        [Test]
        public void OutOfOrderRevealPreviewsOnlyVisibleCardsAndSpawnsOnce()
        {
            var run = Start(0, 40);
            run.Reveal(4);
            run.Reveal(4);
            run.Fight();
            run.Upgrade(2);
            Assert.That(run.Phase, Is.EqualTo("draw"));
            Assert.That(run.Cards[4], Is.EqualTo("3c"));
            Assert.That(run.Cards.Take(4).All(string.IsNullOrEmpty), Is.True);
            Assert.That(run.Rank, Is.Zero);
            Assert.That(run.Clan, Is.EqualTo(1));
            Assert.That(run.SummonCards, Is.EqualTo(new[] { "3c" }));
            Assert.That(run.Summons, Is.EqualTo(new[] { "c0" }));

            run.Reveal(3);
            Assert.That(run.Clan, Is.EqualTo(1), "The visible three beats the two.");
            run.Reveal(0);
            run.Reveal(1);
            Assert.That(run.Rank, Is.EqualTo(1));
            Assert.That(run.Clan, Is.EqualTo(2));
            Assert.That(run.SummonCards, Is.EqualTo(new[] { "2d" }));
            Assert.That(run.Summons, Is.EqualTo(new[] { "d1" }));
            Assert.That(run.Units.Count, Is.EqualTo(4));
            Assert.That(run.Mana, Is.EqualTo(80));

            run.Reveal(2);
            var ids = run.Units.Select(u => u.Id).ToArray();
            run.Reveal(-1);
            run.Reveal(2);
            Assert.That(run.Units.Select(u => u.Id), Is.EqualTo(ids));
            Assert.That(ids.Distinct().Count(), Is.EqualTo(6));
            Assert.That(run.Cards, Is.EqualTo("2d Jc 3h 2s 3c".Split(' ')));
            var all = Start(0, 40);
            all.Reveal(-1);
            Assert.That(run.Cards, Is.EqualTo(all.Cards));
            Assert.That(run.Summons, Is.EqualTo(all.Summons));
            Assert.That(run.SummonCards, Is.EqualTo(new[] { "2d", "3h" }));
            AssertHand(run, 2, 2, "d2 h2");
            Assert.That(run.Units.Where(u => u.Key.Length == 2).Select(u => u.Key), Is.EqualTo(run.Summons));
        }

        // Fixed seeds cover all ten standard ranks with the current suit preference.
        [TestCase(907, 40, "Kc Jc Ah 3d Tc", 0, 0, "h0")]
        [TestCase(1294, 41, "4c 9c 4s 8d Jh", 1, 1, "c1")]
        [TestCase(1965, 42, "Jh 6s Jc Qh Qd", 2, 0, "h2 h2")]
        [TestCase(0, 40, "4h Th Js 4d 4s", 3, 0, "h3")]
        [TestCase(262, 43, "Ah 2d 3h 4d 5s", 4, 3, "s4 d4")]
        [TestCase(494, 41, "8d 6d 5d 7d Jd", 5, 2, "d5")]
        [TestCase(675, 41, "Jd Ah As Ac Jh", 6, 0, "h6 d6")]
        [TestCase(793, 41, "9c 5d 9h 9s 9d", 7, 1, "c7")]
        [TestCase(881, 43, "8s 9s Ts Js Qs", 8, 3, "s8")]
        [TestCase(902, 43, "Ts Js Qs Ks As", 9, 3, "s9")]
        public void SecondWaveMatchesSuitPreferenceAndStandardPoker(int seed, int relic, string cards,
            int rank, int clan, string summons)
        {
            var run = Start(seed, relic);
            Assert.That(run.Relics.Single(), Is.EqualTo(relic));
            run.Reveal(-1);
            Assert.That(run.Rank, Is.EqualTo(2));
            Assert.That(run.Cards.Select(c => c[1]).Distinct().Count(), Is.EqualTo(4));
            FinishBattle(run);
            Assert.That(run.Wave, Is.EqualTo(2));
            AssertHidden(run);
            run.Reveal(-1);
            Assert.That(run.Cards, Is.EqualTo(cards.Split(' ')));
            AssertHand(run, rank, clan, summons);
        }

        [Test]
        public void ReplayRotatesOffersAndPromotesOnlyTheFirstHandSummon()
        {
            var first = SiegeRun.Create(0, _json);
            var run = SiegeRun.Create(0, _json, first.Offer, 11);
            Assert.That(run.Offer, Is.EqualTo(new[] { 30, 16, 14 }));
            Assert.That(run.Offer.Intersect(first.Offer), Is.Empty);
            run.Choose(30);
            run.Reveal(-1);
            Assert.That(run.Summons, Is.EqualTo(new[] { "d3", "h2" }));
            Assert.That(run.Units.Count, Is.EqualTo(6));
        }

        [Test]
        public void UpgradeAppliesImmediatelyAndHealthAndManaCarryOver()
        {
            var run = Start(0, 40);
            run.Reveal(-1);
            Assert.That(run.HealCost, Is.EqualTo(30));
            run.Heal();
            Assert.That(run.Mana, Is.EqualTo(80), "No charge at full health.");
            var unit = run.Units.First(u => u.Key == "d2");
            var hp = unit.MaxHp;
            var attack = unit.Attack;
            Assert.That(run.UpgradeCost(2), Is.EqualTo(50));
            run.Upgrade(2);
            run.Upgrade(2);
            Assert.That(run.Levels, Is.EqualTo(new[] { 0, 0, 1, 0 }));
            Assert.That(run.UpgradeCost(2), Is.EqualTo(70));
            Assert.That(run.Mana, Is.EqualTo(30));
            Assert.That(unit.MaxHp, Is.GreaterThan(hp));
            Assert.That(unit.Hp, Is.EqualTo(unit.MaxHp));
            Assert.That(unit.Attack, Is.GreaterThan(attack));

            var ids = run.Units.Where(u => u.Key.Length == 2).Select(u => u.Id).ToArray();
            FinishBattle(run);
            Assert.That(run.Mana, Is.EqualTo(62), "Four kills at 8 mana each.");
            Assert.That(run.Survivors, Is.Positive);
            Assert.That(run.Levels[2], Is.EqualTo(1));
            var wounded = run.Units.First(u => ids.Contains(u.Id) && u.Hp < u.MaxHp);
            var expected = Math.Min(wounded.MaxHp, wounded.Hp + (int)Math.Ceiling(wounded.MaxHp * .3));
            run.Reveal(-1);
            run.Heal();
            Assert.That(wounded.Hp, Is.EqualTo(expected));
            Assert.That(run.Mana, Is.EqualTo(32));
        }

        [Test]
        public void PotionTradesDoNotRerollHandsInvadersCombatOrEliteRewards()
        {
            var traded = Start(CrownSeed, 43);
            var baseline = Start(CrownSeed, 43);
            var actualHits = new List<SiegeCue>();
            var expectedHits = new List<SiegeCue>();
            traded.Cue += actualHits.Add;
            baseline.Cue += expectedHits.Add;
            for (int wave = 1; wave <= 10; wave++)
            {
                Assert.That(traded.Wave, Is.EqualTo(wave));
                if (wave == 5)
                {
                    // Two sales pay 24 for a 25-mana bottle. Match the control budget before comparing combat.
                    Assert.That(traded.SellPotion(0), Is.True);
                    Assert.That(traded.PotionPriceAt(2), Is.EqualTo(25));
                    Assert.That(traded.BuyPotion(2), Is.True);
                    Assert.That(traded.SellPotion(0), Is.True);
                    Assert.That(traded.Mana, Is.EqualTo(baseline.Mana - 1));
                    typeof(SiegeRun).GetProperty("Mana").SetValue(baseline, baseline.Mana - 1);
                    Assert.That(traded.Potions, Is.Zero);
                    Assert.That(baseline.Potions, Is.EqualTo(1));
                }
                Assert.That(traded.Mana, Is.EqualTo(baseline.Mana));
                Assert.That(traded.Offer, Is.EqualTo(baseline.Offer));
                Assert.That(traded.SaleSlot, Is.EqualTo(baseline.SaleSlot));
                if (traded.IsMarket)
                {
                    traded.Choose(traded.Offer[0]);
                    baseline.Choose(baseline.Offer[0]);
                }
                traded.Reveal(-1);
                baseline.Reveal(-1);
                Assert.That(traded.Cards, Is.EqualTo(baseline.Cards));
                Assert.That(traded.Summons, Is.EqualTo(baseline.Summons));
                Assert.That(traded.Units.Select(u => (u.Id, u.Key, u.Hp, u.X, u.Y)),
                    Is.EqualTo(baseline.Units.Select(u => (u.Id, u.Key, u.Hp, u.X, u.Y))));
                UpgradeArmy(traded, true);
                UpgradeArmy(baseline, true);
                FinishBattle(traded);
                FinishBattle(baseline);
                Assert.That(actualHits, Is.EqualTo(expectedHits), $"Combat events in wave {wave}");
                Assert.That(traded.Survivors, Is.EqualTo(baseline.Survivors));
                actualHits.Clear();
                expectedHits.Clear();
            }
            Assert.That(traded.EliteReward && baseline.EliteReward, Is.True);
            Assert.That(traded.Offer, Is.EqualTo(baseline.Offer));
            Assert.That(traded.Mana, Is.EqualTo(baseline.Mana));
        }

        [Test]
        public void TenPurchasesFourMandatoryRewardsAndACrownStartingAtTheSecondKing()
        {
            var cues = new List<SiegeRelicCue>();
            var run = PlayFifty(_json, true, false, cues);
            Assert.That(run.Survivors, Is.Positive);
            Assert.That(run.Mana, Is.EqualTo(207));
            Assert.That(run.Levels, Is.EqualTo(new[] { 0, 0, 0, 18 }));
            Assert.That(run.Relics, Has.Member(9));
            Assert.That(cues.Count(c => c.RelicId == 9), Is.EqualTo(4));
        }

        [Test]
        public void DistributedUpgradesCanWinWithoutRollingTheCrown()
        {
            var events = new List<SiegeRelicCue>();
            var run = PlayFifty(_json, false, false, events);
            Assert.That(run.Survivors, Is.Positive);
            // Seed 20 skips healing only on waves 1, 4 and 7. Purchases and upgrades are unchanged.
            Assert.That(run.Mana, Is.EqualTo(4618 - 2570 - 481 - 47 * run.HealCost));
            Assert.That(run.Levels, Is.EqualTo(new[] { 1, 0, 0, 14 }));
            Assert.That(run.Levels.Count(level => level > 0), Is.GreaterThan(1));
            Assert.That(run.Relics, Has.No.Member(9));
            Assert.That(events.Any(e => e.RelicId == 9), Is.False);
        }

        internal static SiegeRun PlayFifty(string json, bool takeCrown, bool single,
            List<SiegeRelicCue> events = null, List<string> history = null)
        {
            var balance = SiegeBalance.Parse(json);
            var run = WithSuit(takeCrown ? CrownSeed : 20, json, 43);
            var stock = new HashSet<int>();
            var kings = new List<int>();
            var purchases = new List<int>();
            var rewards = new List<int>();
            if (events != null)
                run.RelicTriggered += e =>
                {
                    events.Add(e);
                    if (e.RelicId != 9) return;
                    Assert.That(run.CrownActive, Is.True);
                    Assert.That(run.Phase, Is.EqualTo("battle"));
                    Assert.That(run.Units.Single(u => u.Id == e.UnitId).Key, Is.EqualTo("king"));
                };
            run.Choose(43);
            for (int wave = 1; wave <= 50; wave++)
            {
                Assert.That(run.Wave, Is.EqualTo(wave));
                Assert.That(run.CrownActive || run.EliteReward, Is.False);
                AssertHidden(run);
                if (wave % 5 == 0)
                {
                    var choices = run.Offer.ToArray();
                    Assert.That(run.Phase, Is.EqualTo("offer"));
                    Assert.That(choices.Distinct().Count(), Is.EqualTo(3));
                    Assert.That(choices.Intersect(run.Relics), Is.Empty);
                    Assert.That(run.IsMarket, Is.True);
                    Assert.That(SiegeRun.ShopPotionCount, Is.EqualTo(3));
                    Assert.That(run.SaleSlot, Is.InRange(-1, choices.Length + SiegeRun.ShopPotionCount - 1));
                    for (int index = 0; index < choices.Length; index++)
                    {
                        int id = choices[index];
                        int price = balance.Prices[id];
                        Assert.That(price, Is.Positive);
                        Assert.That(run.RelicPrice(id), Is.EqualTo(index == run.SaleSlot ? price * 75 / 100 : price));
                        Assert.That(stock.Add(id), Is.True, $"Repeated stock at wave {wave}");
                    }
                    Assert.That(Enumerable.Range(0, 3).Select(run.ShopPotionAt).Distinct().Count(), Is.EqualTo(3));
                    for (int index = 0; index < SiegeRun.ShopPotionCount; index++)
                    {
                        Assert.That(run.ShopPotionAt(index), Is.Not.EqualTo(SiegePotion.None));
                        Assert.That(run.PotionPriceAt(index), Is.EqualTo(run.SaleSlot == choices.Length + index
                            ? balance.PotionPrice * 75 / 100 : balance.PotionPrice));
                    }
                    Assert.That(run.CurrentPotionPrice, Is.EqualTo(run.PotionPriceAt(0)));
                    int charge = run.RelicPrice(choices[0]);
                    int mana = run.Mana;
                    int count = run.Relics.Count;
                    run.Choose(-2);
                    Assert.That(run.Offer, Is.EqualTo(choices));
                    run.Choose(choices[0]);
                    run.Choose(choices[1]);
                    Assert.That(run.Relics.Count, Is.EqualTo(count + 1));
                    Assert.That(run.Relics.Last(), Is.EqualTo(choices[0]));
                    Assert.That(run.Mana, Is.EqualTo(mana - charge));
                    Assert.That(run.SaleSlot, Is.EqualTo(-1));
                    purchases.Add(run.Relics.Last());
                }
                Assert.That(run.Phase, Is.EqualTo("draw"));
                Assert.That(run.Offer, Is.Empty);
                Assert.That(run.Units.Count(u => u.Key == "king"), Is.EqualTo(wave % 10 == 0 ? 1 : 0));
                if (wave % 10 == 0) kings.Add(run.Units.Single(u => u.Key == "king").Id);
                if (single) for (int i = 4; i >= 0; i--) run.Reveal(i);
                else run.Reveal(-1);
                UpgradeArmy(run, takeCrown);
                history?.Add(string.Join(" ", run.Cards));
                FinishBattle(run);
                history?.Add($"{run.Phase}/{run.Survivors}/{run.Mana}/" +
                    string.Join(",", run.Units.Select(u => $"{u.Id}:{u.Key}:{u.Hp}")));
                if (wave % 10 != 0) continue;

                Assert.That(run.Wave, Is.EqualTo(wave));
                if (wave == 50)
                {
                    Assert.That(run.Phase, Is.EqualTo("won"));
                    Assert.That(run.Offer, Is.Empty);
                    Assert.That(run.EliteReward || run.IsMarket, Is.False);
                    var final = run.Relics.ToArray();
                    run.Choose(9);
                    Assert.That(run.Relics, Is.EqualTo(final));
                    break;
                }
                Assert.That(run.Phase, Is.EqualTo("offer"));
                Assert.That(run.EliteReward, Is.True);
                Assert.That(run.IsMarket, Is.False);
                Assert.That(run.SaleSlot, Is.EqualTo(-1));
                var reward = run.Offer.ToArray();
                Assert.That(reward.All(id => run.RelicPrice(id) == 0), Is.True);
                Assert.That(reward.Distinct().Count(), Is.EqualTo(3));
                Assert.That(reward.Intersect(run.Relics), Is.Empty);
                Assert.That(reward.Any(id => id is >= 40 and <= 47), Is.False, "A second suit favorite could not take effect.");
                Assert.That(reward.Intersect(balance.MarketOnlyRelics), Is.Empty);
                Assert.That(run.Relics.Contains(9), Is.EqualTo(takeCrown && wave > 10));
                if (takeCrown && wave == 10) Assert.That(reward[0], Is.EqualTo(9));
                else Assert.That(reward, Has.No.Member(9));

                int before = run.Mana;
                int owned = run.Relics.Count;
                run.Choose(-1);
                run.Choose(43);
                run.Reveal(-1);
                run.Fight();
                run.Tick(120);
                Assert.That(run.EliteReward, Is.True);
                Assert.That(run.Offer, Is.EqualTo(reward));
                Assert.That(run.Relics.Count, Is.EqualTo(owned));
                int pick = takeCrown ? reward[0] : reward.First(id => id != 9);
                run.Choose(pick);
                run.Choose(pick);
                Assert.That(run.Mana, Is.EqualTo(before));
                Assert.That(run.Relics.Last(), Is.EqualTo(pick));
                Assert.That(run.Relics.Count, Is.EqualTo(owned + 1));
                Assert.That(run.EliteReward, Is.False);
                Assert.That(run.Offer, Is.Empty);
                rewards.Add(pick);
                Assert.That(run.Phase, Is.EqualTo("draw"));
            }
            Assert.That(stock.Count, Is.EqualTo(30));
            Assert.That(purchases, Is.EqualTo(takeCrown
                ? new[] { 4, 13, 6, 29, 0, 2, 17, 11, 21, 31 }
                : new[] { 21, 57, 11, 31, 24, 37, 19, 22, 34, 2 }));
            Assert.That(rewards, Is.EqualTo(takeCrown
                ? new[] { 9, 23, 12, 25 }
                : new[] { 56, 0, 17, 14 }));
            Assert.That(kings.Distinct().Count(), Is.EqualTo(5));
            Assert.That(run.Relics.Distinct().Count(), Is.EqualTo(15));
            for (int tag = 0; tag < 8; tag++)
                Assert.That(run.SynergyCount(tag), Is.EqualTo(run.Relics.Count(id => balance.RelicSynergies[id].Contains(tag))));
            if (takeCrown && events != null)
                Assert.That(events.Where(e => e.RelicId == 9).Select(e => e.UnitId), Is.EqualTo(kings.Skip(1)));
            var finalMana = run.Mana;
            run.Tick(5f);
            run.Fight();
            run.Reveal(-1);
            Assert.That(run.Phase, Is.EqualTo("won"));
            Assert.That(run.Mana, Is.EqualTo(finalMana));
            Assert.That(run.Wave, Is.EqualTo(50));
            return run;
        }

        private static void UpgradeArmy(SiegeRun run, bool focusDemons)
        {
            int reserve = run.Wave % 5 == 4 ? 70 : 0;
            int clan = 3;
            if (!focusDemons)
            {
                var army = run.Units.Where(u => u.Ally).ToArray();
                if (army.Sum(u => u.MaxHp - u.Hp) > 40 && run.Mana >= run.HealCost + reserve) run.Heal();
                clan = army.GroupBy(u => u.Clan).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
            }
            if (run.Mana >= run.UpgradeCost(clan) + reserve) run.Upgrade(clan);
        }

        [TestCase(0, 25)]
        [TestCase(11, 40)]
        [TestCase(2, 41)]
        [TestCase(31, 42)]
        [TestCase(3, 43)]
        public void EliteRewardsCanGrantTheFirstSuitFavoriteButNeverASecond(int openingSeed, int starter)
        {
            var run = SiegeRun.Create(1, _json, null, openingSeed);
            Assert.That(run.Offer[0], Is.EqualTo(starter));
            run.Choose(starter);
            for (int wave = 1; wave <= 10; wave++)
            {
                Assert.That(run.Wave, Is.EqualTo(wave));
                if (wave % 5 == 0) run.Choose(-1);
                run.Reveal(-1);
                UpgradeArmy(run, false);
                FinishBattle(run);
            }
            Assert.That(run.EliteReward, Is.True);
            Assert.That(run.Offer.Distinct().Count(), Is.EqualTo(3));
            var favorites = run.Offer.Where(id => id >= 40 && id <= 43).ToArray();
            if (starter == 25)
            {
                Assert.That(favorites, Has.Member(41));
                run.Choose(41);
                Assert.That(run.Relics, Has.Member(41));
                Assert.That(run.Wave, Is.EqualTo(11));
            }
            else Assert.That(favorites, Is.Empty);
        }

        [Test]
        public void UnaffordableOfferDoesNotCloseTheShopOrChargeMana()
        {
            var run = Start(2, 40);
            for (int wave = 1; wave <= 4; wave++)
            {
                run.Reveal(-1);
                run.Upgrade(wave - 1);
                if (wave == 4) run.Heal();
                FinishBattle(run);
            }
            Assert.That(run.Wave, Is.EqualTo(5));
            int before = run.Mana;
            Assert.That(before, Is.LessThan(run.RelicPrice(18)));
            run.Choose(18);
            Assert.That(run.Phase, Is.EqualTo("offer"));
            Assert.That(run.Offer, Is.EqualTo(new[] { 18, 33, 39 }));
            Assert.That(run.Mana, Is.EqualTo(before));
            Assert.That(run.Relics, Is.EqualTo(new[] { 40 }));
            run.Choose(-1);
            Assert.That(run.Phase, Is.EqualTo("draw"));
            Assert.That(run.Mana, Is.EqualTo(before));
        }

        [Test]
        public void NoSpendRouteEndsAtTheFirstWipe()
        {
            var run = Start(0, 40);
            for (int wave = 1; wave <= 50 && run.Phase != "lost"; wave++)
            {
                if (wave % 5 == 0)
                {
                    int balance = run.Mana;
                    run.Choose(-1);
                    Assert.That(run.Mana, Is.EqualTo(balance));
                }
                run.Reveal(-1);
                FinishBattle(run);
                if (run.EliteReward) run.Choose(run.Offer[1]);
            }
            Assert.That(run.Phase, Is.EqualTo("lost"));
            Assert.That(run.Survivors, Is.Zero);
            Assert.That(run.EliteReward, Is.False);
            Assert.That(run.Offer, Is.Empty);
            Assert.That(run.Relics, Has.No.Member(9));
        }

        [Test]
        public void FastForwardPreservesBattleResultsAndAttackIndicatorsDecay()
        {
            var normal = Start(17, 43);
            var fast = Start(17, 43);
            normal.Reveal(-1);
            fast.Reveal(2);
            fast.Reveal(-1);
            Assert.That(fast.Cards, Is.EqualTo(normal.Cards));
            normal.Fight();
            fast.Fight();
            var sawDecay = false;
            for (var i = 0; i < 3600 && normal.Phase == "battle"; i++)
            {
                var attacker = normal.Units.FirstOrDefault(u => u.AttackTime > 0);
                var before = attacker?.AttackTime ?? 0f;
                normal.Tick(Step);
                if (attacker != null && attacker.AttackTime < before)
                    sawDecay = true;
                normal.Tick(Step);
                fast.Tick(Step * 2);
                Assert.That(fast.Phase, Is.EqualTo(normal.Phase));
                Assert.That(normal.Units.All(u => u.X >= 0 && u.X <= 480 && u.Y >= 0 && u.Y <= 136 &&
                    u.AttackTime >= 0 && u.AttackTime <= .21f), Is.True);
            }
            Assert.That(sawDecay, Is.True);
            Assert.That(normal.Wave, Is.EqualTo(2));
            Assert.That(fast.Wave, Is.EqualTo(normal.Wave));
            Assert.That(fast.Mana, Is.EqualTo(normal.Mana));
            Assert.That(fast.Survivors, Is.EqualTo(normal.Survivors));
            Assert.That(fast.Units.Select(u => (u.Id, u.Key, u.Hp)),
                Is.EqualTo(normal.Units.Select(u => (u.Id, u.Key, u.Hp))));
        }

        // Each seed really shuffles the complete free pool with the requested suit in slot zero.
        internal static SiegeRun WithSuit(int seed, string json, int relic)
        {
            int openingSeed = relic switch
            {
                40 => 11, 41 => 2, 42 => 31, 43 => 3,
                _ => throw new ArgumentOutOfRangeException(nameof(relic))
            };
            var run = SiegeRun.Create(seed, json, null, openingSeed);
            Assert.That(run.Offer[0], Is.EqualTo(relic));
            return run;
        }

        private SiegeRun Start(int seed, int relic)
        {
            var run = WithSuit(seed, _json, relic);
            run.Choose(relic);
            return run;
        }

        private static void FinishBattle(SiegeRun run)
        {
            var wave = run.Wave;
            run.Fight();
            Assert.That(run.Phase, Is.EqualTo("battle"));
            for (var i = 0; i < 120 * 60 && run.Phase == "battle"; i++)
                run.Tick(Step);
            Assert.That(run.Phase, Is.Not.EqualTo("battle"), $"Wave {wave} timed out.");
        }

        private static void AssertHidden(SiegeRun run)
        {
            Assert.That(run.Cards.Count, Is.EqualTo(5));
            Assert.That(run.Cards.All(string.IsNullOrEmpty), Is.True);
            Assert.That(run.Rank, Is.EqualTo(-1));
            Assert.That(run.Clan, Is.EqualTo(-1));
            Assert.That(run.SummonCards, Is.Empty);
            Assert.That(run.Summons, Is.Empty);
        }

        private static void AssertHand(SiegeRun run, int rank, int clan, string summons)
        {
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Assert.That(run.Rank, Is.EqualTo(rank));
            Assert.That(run.Clan, Is.EqualTo(clan));
            var cards = run.Cards.Select(c => new CardData(c,
                (CardRank)("A23456789TJQK".IndexOf(c[0]) + 1), (CardSuit)"sdhc".IndexOf(c[1]))).ToArray();
            Assert.That((int)PokerEvaluator.Evaluate(cards), Is.EqualTo(rank));
            Assert.That(run.Summons, Is.EqualTo(summons.Split(' ')));
        }
    }
}
