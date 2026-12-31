using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeRedMoonTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly int[] MoonRelics = { 7, 12, 26, 30, 36, 33, 52 };
        private string _json;

        [OneTimeSetUp]
        public void LoadBalance()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
        }

        [TestCase(0, 0, 10)]
        [TestCase(1, 0, 10)]
        [TestCase(2, 10, 11)]
        [TestCase(3, 10, 11)]
        [TestCase(4, 20, 12)]
        [TestCase(5, 20, 12)]
        [TestCase(6, 30, 13)]
        [TestCase(7, 30, 13)]
        public void OnlyBeastsReceiveTheHighestActiveTier(int count, int percent, int damage)
        {
            var run = Prepare(_json, count);
            var beast = Spawn(run, "h0", 200);
            var knight = Spawn(run, "knight", 218);
            var undead = Spawn(run, "c0", 70);
            var golem = Spawn(run, "d0", 100);
            var demon = Spawn(run, "s0", 130);
            Assert.That(run.SynergyCount(4), Is.EqualTo(count));
            Assert.That(run.RedMoonAttackPercent, Is.EqualTo(percent));
            run.Fight();
            Assert.That(Factor(run, beast), Is.EqualTo(1 + percent / 100.0).Within(1e-9));
            foreach (var unit in new[] { undead, golem, demon, knight })
                Assert.That(Factor(run, unit), Is.EqualTo(1d), unit.Key);
            AssertFirstHit(run, beast, knight, damage);
            Assert.That(beast.Attack, Is.EqualTo(10f));
        }

        [Test]
        public void UpgradePreservesWoundsAndAppliesSixPercentToNewBeastsToo()
        {
            var balance = SiegeBalance.Parse(_json);
            Assert.That(balance.HpGrowth, Is.EqualTo(new[] { 6, 12, 15, 4 }));
            Assert.That(balance.AttackGrowth, Is.EqualTo(new[] { 5, 5, 4, 12 }));
            Assert.That(balance.ColorWeight, Is.EqualTo(new[] { 1.45, 2d, 2.5d }));
            var run = Prepare(_json, 0); // Relic 7 would heal the survivor on upgrade.
            var beast = Spawn(run, "h2", 200);
            var other = Spawn(run, "c0", 100);
            int hp = other.MaxHp;
            float attack = other.Attack;
            Assert.That(beast.MaxHp, Is.EqualTo(87));
            typeof(SiegeUnit).GetProperty("Hp").SetValue(beast, 80);
            run.Upgrade(0);
            Assert.That(run.Levels[0], Is.EqualTo(1));
            Assert.That(beast.MaxHp, Is.EqualTo(92));
            Assert.That(beast.Hp, Is.EqualTo(85));
            Assert.That(beast.Attack, Is.EqualTo(16.8f).Within(.001f));
            var fresh = Spawn(run, "h2", 160);
            Assert.That(fresh.MaxHp, Is.EqualTo(beast.MaxHp));
            Assert.That(fresh.Hp, Is.EqualTo(fresh.MaxHp));
            Assert.That(fresh.Attack, Is.EqualTo(beast.Attack));
            Assert.That(other.MaxHp, Is.EqualTo(hp));
            Assert.That(other.Attack, Is.EqualTo(attack));
        }

        [Test]
        public void FourRelicsMultiplyTheUpgradedAttackOnceBeforeRounding()
        {
            var run = Prepare(_json, 4);
            var beast = Spawn(run, "h2", 200);
            var knight = Spawn(run, "knight", 218);
            run.Upgrade(0);
            Assert.That(beast.Attack, Is.EqualTo(16.8f).Within(.001f));
            run.Fight();
            AssertFirstHit(run, beast, knight, 20); // Round(16 * 1.05 * 1.20)
        }

        [TestCase(2, 7)]
        [TestCase(4, 13)]
        [TestCase(6, 19)]
        public void AttackTiersReadTheLoadedTable(int count, int percent)
        {
            var run = Prepare(WithRates("[7,13,19]"), count);
            var beast = Spawn(run, "h0", 200);
            Spawn(run, "knight", 218);
            run.Fight();
            Assert.That(run.RedMoonAttackPercent, Is.EqualTo(percent));
            Assert.That(Factor(run, beast), Is.EqualTo(1 + percent / 100.0).Within(1e-9));
        }

        [TestCase("null")]
        [TestCase("[10]")]
        [TestCase("[10,20]")]
        [TestCase("[10,20,19]")]
        [TestCase("[0,20,30]")]
        [TestCase("[-1,20,30]")]
        [TestCase("[10,20,101]")]
        [TestCase("[20,10,30]")]
        public void InvalidAttackTiersFailAtLoad(string rates)
        {
            var error = Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(WithRates(rates)));
            StringAssert.Contains("RedMoonAttackPercent", error.Message);
        }

        private string WithRates(string rates)
        {
            int field = _json.IndexOf("\"RedMoonAttackPercent\"", StringComparison.Ordinal);
            int start = _json.IndexOf('[', field);
            int end = _json.IndexOf(']', start);
            return _json.Remove(start, end - start + 1).Insert(start, rates);
        }

        private static SiegeRun Prepare(string json, int count)
        {
            var run = SiegeRun.Create(10, json);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            var owned = (List<int>)typeof(SiegeRun).GetField("_relics", Private).GetValue(run);
            owned.Clear();
            for (int i = 0; i < count; i++) owned.Add(MoonRelics[i]);
            ((List<SiegeUnit>)typeof(SiegeRun).GetField("_units", Private).GetValue(run)).Clear();
            return run;
        }

        private static SiegeUnit Spawn(SiegeRun run, string key, double x)
        {
            var unit = (SiegeUnit)typeof(SiegeRun).GetMethod("Spawn", Private)
                .Invoke(run, new object[] { key, -1 });
            typeof(SiegeUnit).GetProperty("PosX", Private).SetValue(unit, x);
            typeof(SiegeUnit).GetProperty("PosY", Private).SetValue(unit, 60d);
            return unit;
        }

        private static double Factor(SiegeRun run, SiegeUnit unit) =>
            (double)typeof(SiegeRun).GetMethod("StrikeFactor", Private).Invoke(run, new object[] { unit });

        private static void AssertFirstHit(SiegeRun run, SiegeUnit beast, SiegeUnit knight, int damage)
        {
            int before = knight.Hp;
            typeof(SiegeUnit).GetProperty("Cooldown", Private).SetValue(beast, 0d);
            run.Tick(1f / 60f);
            Assert.That(beast.AttackTime, Is.GreaterThan(0f));
            Assert.That(before - knight.Hp, Is.EqualTo(damage));
        }
    }
}
