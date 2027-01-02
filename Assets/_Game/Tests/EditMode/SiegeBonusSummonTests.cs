using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeBonusSummonTests
    {
        private string _json;
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void Load()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            _balance = SiegeBalance.Parse(_json);
        }

        private SiegeRun Start(int seed, int openingSeed, int relic)
        {
            var run = SiegeRun.Create(seed, _json, null, openingSeed);
            Assert.That(run.Offer[0], Is.EqualTo(relic));
            run.Choose(relic);
            return run;
        }

        private void CheckStats(SiegeRun run, SiegeUnit unit, int percent)
        {
            var stats = _balance[unit.Key];
            int level = run.Levels[unit.Clan];
            double hp = stats.Hp * (1 + _balance.HpGrowth[unit.Clan] * level / 100.0) * (percent / 100.0);
            double attack = stats.Attack * (1 + _balance.AttackGrowth[unit.Clan] * level / 100.0) * (percent / 100.0);
            Assert.That(unit.MaxHp, Is.EqualTo(Math.Max(1, (int)Math.Floor(hp + .5))), unit.Key);
            Assert.That(unit.Attack, Is.EqualTo((float)attack).Within(.0001f), unit.Key);
        }

        [TestCase(0, 6, 3, "s3", 1)]
        [TestCase(1, 17, 1, "d2", 1)]
        [TestCase(10, 53, 2, "h3", 1)]
        [TestCase(11, 35, 1, "c3", 1)]
        [TestCase(12, 39, 3, "d3", 1)]
        [TestCase(13, 112, 2, "s3", 1)]
        [TestCase(17, 18, 1, "d3", 1)]
        [TestCase(15, 8, 1, "s2", 1)]
        [TestCase(29, 1, 1, "d3", 1)]
        [TestCase(30, 16, 1, "d3", 1)]
        public void OnlyGrantedUnitsScaleWithOrWithoutListeners(int relic, int openingSeed, int wave, string key, int count)
        {
            var run = Start(0, openingSeed, relic);
            var silent = Start(0, openingSeed, relic);
            var cues = new List<SiegeRelicCue>();
            run.RelicTriggered += cues.Add;
            int percent = relic switch
            {
                0 => _balance.BellSummonPercent,
                1 => _balance.MirrorSummonPercent,
                >= 10 and <= 13 => _balance.SuitSummonPercent[relic - 10],
                15 => _balance.WingSummonPercent,
                17 => _balance.SwordSummonPercent,
                29 => _balance.HornSummonPercent,
                30 => _balance.LensSummonPercent,
                _ => 100
            };
            Assert.That(percent, Is.InRange(1, 99));
            Assert.That(run.SummonStatPercent(relic), Is.EqualTo(percent));
            for (int n = 1; n <= wave; n++)
            {
                cues.Clear();
                foreach (int slot in new[] { 3, 4, 1, 2 }) run.Reveal(slot);
                Assert.That(cues, Is.Empty);
                run.Reveal(0);
                silent.Reveal(-1);
                Assert.That(run.Summons, Is.EqualTo(silent.Summons));
                if (n == wave)
                {
                    var granted = run.Units.Where(u => u.SummonRelicId == relic).ToArray();
                    Assert.That(granted.Length, Is.EqualTo(count));
                    Assert.That(cues.Where(c => c.RelicId == relic).Select(c => c.UnitId),
                        Is.EquivalentTo(granted.Select(u => u.Id)));
                    if (key != null) Assert.That(granted.All(u => u.Key == key), Is.True);
                    if (relic == 1 || relic == 13)
                        Assert.That(run.Units.Any(u => u.Key == key && u.SummonRelicId == -1), Is.True);
                    int clan = granted[0].Clan;
                    foreach (var unit in run.Units.Where(u => u.Ally))
                        CheckStats(run, unit, unit.SummonRelicId == relic ? percent : 100);
                    run.Upgrade(clan);
                    silent.Upgrade(clan);
                    Assert.That(run.Levels[clan], Is.EqualTo(1));
                    foreach (var unit in run.Units.Where(u => u.Ally))
                        CheckStats(run, unit, unit.SummonRelicId == relic ? percent : 100);
                }
                Assert.That(State(run), Is.EqualTo(State(silent)));
                run.Fight();
                silent.Fight();
                run.Tick(120);
                silent.Tick(120);
                Assert.That(State(run), Is.EqualTo(State(silent)));
                Assert.That((run.Wave, run.Phase, run.Mana, run.Survivors),
                    Is.EqualTo((silent.Wave, silent.Phase, silent.Mana, silent.Survivors)));
            }
        }

        private static object[] State(SiegeRun run) => run.Units.Select(u =>
            (object)(u.Id, u.Key, u.SummonRelicId, u.Hp, u.MaxHp, u.Attack)).ToArray();

        [Test]
        public void WoundedKnightKeepsItsDeficitAndUsesItsOwnHealingCap()
        {
            var run = Start(0, 35, 11);
            for (int wave = 1; wave <= 4; wave++)
            {
                run.Reveal(-1);
                run.Fight();
                run.Tick(120);
            }
            Assert.That(run.Wave, Is.EqualTo(5));
            run.Choose(-1);
            var knight = run.Units.First(u => u.SummonRelicId == 11 && u.Hp < u.MaxHp);
            int missing = knight.MaxHp - knight.Hp;
            run.Reveal(-1);
            run.Upgrade(1);
            CheckStats(run, knight, _balance.SuitSummonPercent[1]);
            Assert.That(knight.MaxHp - knight.Hp, Is.EqualTo(missing));
            int before = knight.Hp;
            run.Heal();
            Assert.That(knight.Hp, Is.EqualTo(Math.Min(knight.MaxHp,
                before + (int)Math.Ceiling(knight.MaxHp * _balance.Heal))));
        }

        [Test]
        public void ReviveUsesTheGrantedKnightsMaximumHealth()
        {
            var run = Start(0, 35, 11);
            bool seen = false;
            run.Cue += cue =>
            {
                if (cue.Kind != "revive") return;
                var unit = run.Units.Single(u => u.Id == cue.ActorId);
                if (unit.SummonRelicId != 11) return;
                CheckStats(run, unit, _balance.SuitSummonPercent[1]);
                Assert.That(unit.Hp, Is.EqualTo((int)Math.Ceiling(unit.MaxHp * _balance.ReviveHp)));
                seen = true;
            };
            for (int wave = 1; wave <= 6; wave++)
            {
                if (wave == 5) run.Choose(-1);
                run.Reveal(-1);
                run.Fight();
                run.Tick(120);
            }
            Assert.That(seen, Is.True);
        }

        [TestCase(33, 1)]
        [TestCase(38, 2)]
        public void FirstDeathCreatesOnlyOneScaledSkeletonWhereTheAllyFell(int seed, int fallen)
        {
            // Both shops offer relic 8 at full price. A second death must not grant a second summon.
            var run = SiegeRun.Create(seed, _json);
            run.Choose(run.Offer[0]);
            for (int w = 1; w < 5; w++)
            {
                run.Reveal(-1);
                run.Fight();
                run.Tick(120);
            }
            Assert.That(run.Offer, Has.Member(8));
            Assert.That(run.RelicPrice(8), Is.EqualTo(_balance.Prices[8]));
            int mana = run.Mana;
            run.Choose(8);
            Assert.That(run.Mana, Is.EqualTo(mana - _balance.Prices[8]));
            run.Reveal(-1);
            var originals = run.Units.Where(u => u.Ally).ToArray();
            int count = 0;
            run.RelicTriggered += cue =>
            {
                if (cue.RelicId != 8) return;
                count++;
                var skeleton = run.Units.Single(u => u.Id == cue.UnitId);
                Assert.That(skeleton.Key, Is.EqualTo("c1"));
                Assert.That(skeleton.SummonRelicId, Is.EqualTo(8));
                Assert.That(skeleton.Hp, Is.EqualTo(skeleton.MaxHp));
                CheckStats(run, skeleton, _balance.BoneSummonPercent);
                Assert.That(originals.Any(u => u.Hp <= 0 && u.X == skeleton.X && u.Y == skeleton.Y), Is.True);
            };
            run.Fight();
            run.Tick(120);
            Assert.That(originals.Count(u => u.Hp <= 0), Is.EqualTo(fallen));
            Assert.That(count, Is.EqualTo(1));
        }

        [TestCase(8, 70)]
        [TestCase(15, 85)]
        [TestCase(29, 60)]
        [TestCase(30, 70)]
        public void BonusMultipliersLeaveAnOrdinarySummonAtFullStrength(int id, int expected)
        {
            var run = SiegeRun.Create(0, _json);
            Assert.That(run.SummonStatPercent(id), Is.EqualTo(expected));
            Assert.That(run.SummonStatPercent(-1), Is.EqualTo(100));
        }

        [TestCase("h")]
        [TestCase("c")]
        [TestCase("d")]
        [TestCase("s")]
        public void LensNeverLowersHealthOrAttackAndKeepsQuadScale(string suit)
        {
            // A flush cannot contain four suits. Every remaining rank is checked against its original unit.
            var run = Start(0, 16, 30);
            int[] promoted = { 1, 3, 3, 5, 5, -1, 7, 8 };
            for (int rank = 0; rank < promoted.Length; rank++)
            {
                if (rank == 5) continue;
                string key = suit + promoted[rank];
                int percent = run.SummonStatPercent(30, key);
                Assert.That(percent, Is.EqualTo(rank == 7 ? 85 : 70));
                var original = _balance[suit + rank];
                Assert.That(_balance[key].Hp * percent, Is.GreaterThanOrEqualTo(original.Hp * 100), key);
                Assert.That(_balance[key].Attack * percent, Is.GreaterThanOrEqualTo(original.Attack * 100), key);
            }

            var cards = new[] { "A" + suit }.Concat(SiegeHand.Clans.Where(c=>c!=suit[0]).Select(c=>"A"+c))
                .Concat(new[] { "2" + suit }).ToArray();
            typeof(SiegeRun).GetField("_hand", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).SetValue(run, cards);
            run.Reveal(-1);
            var upgraded = run.Units.Single(u=>u.Ally);
            Assert.That(upgraded.Key, Is.EqualTo(suit + "8"));
            Assert.That(upgraded.SummonRelicId, Is.EqualTo(30));
            CheckStats(run, upgraded, 85);
            run.Upgrade(upgraded.Clan);
            CheckStats(run, upgraded, 85);
            Assert.That(run.SummonStatPercent(1, upgraded.Key), Is.EqualTo(_balance.MirrorSummonPercent));
        }

        [TestCase("RewindHeal", "0")]
        [TestCase("RewindHeal", "1.1")]
        [TestCase("RewindCount", "0")]
        [TestCase("RewindTargets", "0")]
        [TestCase("RewindInterval", "0")]
        [TestCase("BoneSummonPercent", "0")]
        [TestCase("WingSummonPercent", "101")]
        [TestCase("HornSummonPercent", "-1")]
        [TestCase("LensSummonPercent", "125")]
        [TestCase("LensLegendPercent", "101")]
        [TestCase("DiscountUpgradeLevels", "0")]
        [TestCase("DiscountUpgrade", "50")]
        [TestCase("BoneLimit", "0")]
        [TestCase("DiceInterval", "1")]
        public void InvalidRelicDataCannotStart(string field, string value)
        {
            var marker = $"\"{field}\"";
            int start = _json.IndexOf(':', _json.IndexOf(marker, StringComparison.Ordinal)) + 1;
            int end = _json.IndexOf(',', start);
            string invalid = _json.Remove(start, end - start).Insert(start, value);
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(invalid));
        }

        [TestCase("[50,60,70]")]
        [TestCase("[50,60,70,0]")]
        [TestCase("[50,60,101,30]")]
        [TestCase("null")]
        public void InvalidSuitRatesCannotStart(string value)
        {
            int start = _json.IndexOf('[', _json.IndexOf("\"SuitSummonPercent\"", StringComparison.Ordinal));
            int end = _json.IndexOf(']', start);
            string invalid = _json.Remove(start, end - start + 1).Insert(start, value);
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(invalid));
        }
    }
}
