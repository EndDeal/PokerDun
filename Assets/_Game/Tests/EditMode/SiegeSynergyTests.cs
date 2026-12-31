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
    public sealed class SiegeSynergyTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string _json;
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void Load()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            _balance = SiegeBalance.Parse(_json);
        }

        [Test]
        public void EnemyHealthRampsAfterTheFirstKingAndStopsIncreasingItsBonusAtThirty()
        {
            double[] original = { .92,1.08,1.17,1.37,1.64,1.94,2.34,2.8,3.32,3.78,
                3.81,4.04,4.44,4.76,5.14,5.46,5.8,6.1,6.46,6.88,
                6.95,7.28,7.81,8.41,9.04,9.66,10.23,10.84,11.43,12.1,
                12.18,12.54,13,13.5,14.02,14.5,15,15.56,16.04,16.71,
                16.86,17.36,17.92,18.48,19.06,19.64,20.24,20.84,21.46,28.5 };
            for (int wave = 1; wave <= original.Length; ++wave)
            {
                int increments = Math.Min(20, Math.Max(0, wave - 10));
                Assert.That(_balance.LifeScale[wave - 1],
                    Is.EqualTo(original[wave - 1] * (1 + .004 * increments)).Within(.000051), $"Wave {wave}");
            }
        }

        [Test]
        public void EveryRelicHasTwoDistinctTagsAndAllEightTopTiersAreReachable()
        {
            Assert.That(_balance.RelicSynergies.Length, Is.EqualTo(60));
            Assert.That(_balance.Prices.Length, Is.EqualTo(_balance.RelicSynergies.Length));
            foreach (int[] pair in _balance.RelicSynergies)
            {
                Assert.That(pair.Length, Is.EqualTo(2));
                Assert.That(pair[0], Is.Not.EqualTo(pair[1]));
                Assert.That(pair, Is.All.InRange(0, 7));
            }
            for (int tag = 0; tag < 8; tag++)
                Assert.That(_balance.RelicSynergies.Count(p => p.Contains(tag)), Is.GreaterThanOrEqualTo(6));
            for (int clan = 0; clan < 4; clan++)
            {
                int growthRelic = 44 + clan;
                Assert.That(_balance.RelicSynergies[growthRelic], Has.Member(clan));
                var fixture = WithRelics(growthRelic);
                for (int tag = 0; tag < 8; tag++)
                    Assert.That(fixture.SynergyCount(tag),
                        Is.EqualTo(_balance.RelicSynergies[growthRelic].Contains(tag) ? 1 : 0));
            }
        }

        [TestCase("[0,0]")]
        [TestCase("[0,8]")]
        [TestCase("[-1,1]")]
        [TestCase("[0]")]
        [TestCase("[0,1,2]")]
        [TestCase("null")]
        public void BadRelicTagPairsFailAtLoad(string pair)
        {
            int table = _json.IndexOf("\"RelicSynergies\"", StringComparison.Ordinal);
            int start = _json.IndexOf('[', _json.IndexOf('[', table) + 1);
            int end = _json.IndexOf(']', start);
            string invalid = _json.Remove(start, end - start + 1).Insert(start, pair);
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(invalid));
        }

        [TestCase("ClanWeight", "[1]")]
        [TestCase("ColorWeight", "[0,2,2.5]")]
        [TestCase("TimeHeal", "[0.2,0.45,1.2]")]
        [TestCase("InterestCap", "[0,25,40]")]
        [TestCase("LifeScale", "[1,1]")]
        [TestCase("PowerScale", "[1,1]")]
        [TestCase("Layouts", "[\"kkk\"]")]
        public void BadSynergyValuesAndIncompleteWavesFailAtLoad(string field, string value)
        {
            int start = _json.IndexOf('[', _json.IndexOf($"\"{field}\"", StringComparison.Ordinal));
            int end = _json.IndexOf(']', start);
            string invalid = _json.Remove(start, end - start + 1).Insert(start, value);
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(invalid));
        }

        [Test]
        public void EliteAndBossWavesHaveOneKingAndMisplacedKingsFailAtLoad()
        {
            Assert.That(_balance.Layouts.Length, Is.EqualTo(50));
            Assert.That(_balance.LifeScale.Length, Is.EqualTo(50));
            Assert.That(_balance.PowerScale.Length, Is.EqualTo(50));
            for (int index = 0; index < _balance.Layouts.Length; index++)
            {
                Assert.That(_balance.Layouts[index].Count(c => c == 'r'),
                    Is.EqualTo((index + 1) % 10 == 0 ? 1 : 0));
            }

            int start = _json.IndexOf('[', _json.IndexOf("\"Layouts\"", StringComparison.Ordinal));
            int first = _json.IndexOf('"', start) + 1;
            int king = _json.IndexOf('r', start);
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(_json.Insert(first, "r")));
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(_json.Remove(king, 1)));
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(_json.Insert(king, "r")));
        }

        // Isolate ownership from market RNG. The full 50-wave test uses the actual stores and rewards.
        private SiegeRun WithRelics(params int[] ids)
        {
            var run = SiegeRun.Create(10, _json);
            run.Choose(run.Offer[0]);
            var owned = (List<int>)typeof(SiegeRun).GetField("_relics", Private).GetValue(run);
            owned.Clear();
            owned.AddRange(ids);
            return run;
        }

        [Test]
        public void PreviewNeverCountsAsOwnershipAndEveryTagCountsOnlyItsItems()
        {
            var run = SiegeRun.Create(10, _json);
            for (int tag = 0; tag < 8; tag++) Assert.That(run.SynergyCount(tag), Is.Zero);
            int pick = run.Offer[0];
            run.Choose(pick);
            for (int tag = 0; tag < 8; tag++)
                Assert.That(run.SynergyCount(tag), Is.EqualTo(_balance.RelicSynergies[pick].Contains(tag) ? 1 : 0));

            for (int tag = 0; tag < 8; tag++)
            {
                var matches = Enumerable.Range(0, _balance.RelicSynergies.Length).Where(id => _balance.RelicSynergies[id].Contains(tag));
                int unrelated = Enumerable.Range(0, _balance.RelicSynergies.Length).First(id => !_balance.RelicSynergies[id].Contains(tag));
                for (int count = 0; count <= Math.Min(matches.Count(), 7); count++)
                {
                    var selected = matches.Take(count).Concat(new[] { unrelated }).ToArray();
                    var fixture = WithRelics(selected);
                    Assert.That(fixture.SynergyCount(tag), Is.EqualTo(count), $"Tag {tag}");
                }
            }
        }

        [TestCase(-1)]
        [TestCase(8)]
        public void UnknownSynergyIsRejected(int tag)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SiegeRun.Create(10, _json).SynergyCount(tag));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void SuitSetsIncreaseTheirShareAtTwoFourAndSixWithoutChangingTheHand(int tag)
        {
            // No die, preferred suits or rank charms. The fifth item never triggers another suit set.
            int[] ids = tag switch
            {
                0 => new[] { 5, 7, 17, 19, 22, 24 },
                1 => new[] { 0, 1, 3, 5, 8, 21 },
                2 => new[] { 9, 12, 16, 17, 38, 29 },
                3 => new[] { 1, 13, 24, 25, 38, 28 },
                4 => new[] { 6, 7, 12, 26, 58, 14 },
                _ => new[] { 2, 6, 8, 13, 4, 35 }
            };
            Assert.That(SiegeHand.SynergyCount(_balance, ids, tag), Is.EqualTo(6));
            var tiers = Enumerable.Range(0, 7).Select(n => ids.Take(n).ToArray()).ToArray();
            var hits = new int[7];
            var rng = new Random(483726);
            for (int sample = 0; sample < 640; sample++)
            {
                int seed = rng.Next();
                int wave = sample % _balance.Layouts.Length + 1;
                var control = SiegeHand.Deal(new SiegeRandom(seed), _balance, wave, 0, tiers[0]);
                int rank = SiegeHand.Evaluate(control);
                string[] lower = null;
                for (int tier = 0; tier <= 6; tier++)
                {
                    var cards = SiegeHand.Deal(new SiegeRandom(seed), _balance, wave, 0, tiers[tier]);
                    if (tier == 1) Assert.That(cards, Is.EqualTo(control));
                    if (tier == 2 || tier == 4) lower = cards;
                    if (tier == 3 || tier == 5) Assert.That(cards, Is.EqualTo(lower));
                    Assert.That(SiegeHand.Evaluate(cards), Is.EqualTo(rank));
                    Assert.That(cards.Distinct().Count(), Is.EqualTo(5));
                    for (int i = 0; i < cards.Length; i++)
                    {
                        if (cards[i][0] != control[i][0]) Assert.Fail("A suit replacement changed the face value");
                        int clan = "hcds".IndexOf(cards[i][1]);
                        if (tag < 4 ? clan == tag : clan % 2 == tag - 4) hits[tier]++;
                    }
                }
            }
            Assert.That(hits[2], Is.GreaterThan(hits[0]), $"Tag {tag} should favor its suits at two");
            Assert.That(hits[4], Is.GreaterThan(hits[2]), $"Tag {tag} should favor its suits at four");
            Assert.That(hits[6], Is.GreaterThan(hits[4]), $"Tag {tag} should favor its suits at six");
        }

        [Test]
        public void APreferredSummoningCardKeepsItsSuitEvenWithAnOpposingSet()
        {
            int checkedCount = 0;
            for (int seed = 0; seed < 256; seed++)
            {
                var before = SiegeHand.Deal(new SiegeRandom(seed), _balance, 7, 0, new[] { 40 });
                if (SiegeHand.Faction(before) != 0) continue;
                var after = SiegeHand.Deal(new SiegeRandom(seed), _balance, 7, 0, new[] { 40, 1, 13, 24, 35 });
                Assert.That(SiegeHand.Faction(after), Is.Zero);
                Assert.That(SiegeHand.Evaluate(after), Is.EqualTo(SiegeHand.Evaluate(before)));
                checkedCount++;
            }
            Assert.That(checkedCount, Is.Positive);
        }

        [TestCase(1, 257)]
        [TestCase(2, 257)]
        [TestCase(3, 257)]
        [TestCase(4, 257)]
        [TestCase(5, 257)]
        [TestCase(6, 257)]
        [TestCase(6, 457)]
        [TestCase(7, 457)]
        [TestCase(4, 79)]
        [TestCase(4, 0)]
        public void InterestPaysOnceOnTheLastCardAndUsesTheOpeningBalance(int count, int amount)
        {
            var run = WithRelics(new[] { 3, 19, 26, 27, 32, 16, 28 }.Take(count).ToArray());
            typeof(SiegeRun).GetProperty("Mana").SetValue(run, amount);
            for (int slot = 4; slot > 0; slot--) run.Reveal(slot);
            Assert.That(run.InterestEarned, Is.Zero);
            Assert.That(run.Mana, Is.EqualTo(amount));
            int cap = count < 2 ? 0 : count < 4 ? 10 : count < 6 ? 25 : 40;
            int expected = Math.Min(cap, amount * _balance.InterestPercent / 100);
            run.Reveal(0);
            run.Reveal(-1);
            Assert.That(run.InterestEarned, Is.EqualTo(expected));
            Assert.That(run.Mana, Is.EqualTo(amount + expected));
            run.Fight();
            run.Tick(120);
            Assert.That(run.Wave, Is.EqualTo(2));
            Assert.That(run.InterestEarned, Is.Zero);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void TimeSetRestoresOnlyTheFirstCasualtyEachWave(int count)
        {
            var run = WithRelics(new[] { 21, 22, 29, 31, 39, 34, 53 }.Take(count).ToArray());
            var fallen = typeof(SiegeRun).GetMethod("Fallen", Private);
            int revivals = 0;
            run.Cue += e => { if (e.Kind == "revive") revivals++; };
            for (int wave = 1; wave <= 2; wave++)
            {
                Assert.That(run.Wave, Is.EqualTo(wave));
                run.Reveal(-1);
                run.Fight();
                var foe = run.Units.First(u => !u.Ally);
                var victim = run.Units.First(u => u.Ally);
                int hp = victim.MaxHp;
                int expected = count < 2 ? 0 : (int)Math.Ceiling(hp * (count < 4 ? .2 : count < 6 ? .45 : .7));
                void Defeat()
                {
                    typeof(SiegeUnit).GetProperty("Hp").SetValue(victim, 0);
                    fallen.Invoke(run, new object[] { foe, victim });
                }
                int before = revivals;
                Defeat();
                Assert.That(victim.Hp, Is.EqualTo(expected));
                Defeat();
                Assert.That(victim.Hp, Is.Zero);
                Assert.That(revivals - before, Is.EqualTo(count < 2 ? 0 : 1));
                if (wave == 1) run.Tick(120);
            }
        }
    }
}
