using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeBossTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<SiegeCue> _cues = new List<SiegeCue>();
        private string _json;
        private SiegeRun _run;
        private SiegeUnit _king;
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void ReadBalance() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        [SetUp]
        public void SetUp()
        {
            _cues.Clear();
            _run = SiegeRun.Create(0, _json);
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            _balance = Field<SiegeBalance>("_balance");
            Field<List<SiegeUnit>>("_units").Clear();
            Field<List<int>>("_relics").Clear();
            _run.Cue += _cues.Add;
        }

        private T Field<T>(string key) => (T)typeof(SiegeRun).GetField(key, Private).GetValue(_run);

        private object Invoke(string name, params object[] args) =>
            typeof(SiegeRun).GetMethod(name, Private).Invoke(_run, args);

        private static void Set(SiegeUnit unit, string key, object value) =>
            typeof(SiegeUnit).GetProperty(key, Private | BindingFlags.Public).SetValue(unit, value);

        private SiegeUnit Spawn(string key, double x, double y)
        {
            var unit = (SiegeUnit)Invoke("Spawn", key, -1);
            Set(unit, "PosX", x);
            Set(unit, "PosY", y);
            Set(unit, "Cooldown", unit.Ally ? 120d : 0d);
            return unit;
        }

        private void Begin(int wave)
        {
            typeof(SiegeRun).GetProperty("Wave").SetValue(_run, wave);
            _king = Spawn("king", 300, 60);
            _run.Fight();
            Assert.That(_run.Phase, Is.EqualTo("battle"));
        }

        // Advance only the caster for hitbox tests. The full battle loop moves the other actors.
        private void Cast(int ticks)
        {
            for (int i = 0; i < ticks; i++) Invoke("AdvanceBoss");
        }

        private void Steps(int count)
        {
            for (int i = 0; i < count; i++) Invoke("SimulateStep");
        }

        [TestCase(10)]
        [TestCase(20)]
        [TestCase(40)]
        public void OriginalKingsStillCleaveNearbyUnits(int wave)
        {
            var first = Spawn("h9", 275, 60);
            var second = Spawn("h9", 260, 60);
            Begin(wave);
            Assert.That(_run.BossTelegraph, Is.Null);
            Invoke("Act", _king, false);
            Assert.That(_cues.Single().Kind, Is.EqualTo("cleave"));
            Assert.That(first.Hp, Is.LessThan(first.MaxHp));
            Assert.That(second.Hp, Is.LessThan(second.MaxHp));
        }

        [Test]
        public void LancePiercesTheEntireDisplayedStripThenThrustsAtOneUnit()
        {
            var nearest = Spawn("h9", 275, 60);
            var rear = Spawn("h9", 42, 73);
            var outside = Spawn("h9", 200, 46.9);
            var behind = Spawn("h9", 350, 60);
            var delayed = Spawn("h9", 125, 60);
            Set(delayed, "SpawnDelay", 1d);
            Begin(30);
            Assert.That(_run.BossTelegraph, Is.EqualTo("lance"));
            Assert.That(_run.BossSourceX, Is.EqualTo(300));
            Assert.That(_run.BossTargetX, Is.EqualTo(42));
            Assert.That(_run.BossTargetY, Is.EqualTo(60));
            Assert.That(_run.BossRadius, Is.EqualTo(13));
            Assert.That(_run.BossProgress, Is.Zero);
            Cast(71);
            Assert.That(_cues, Is.Empty);
            Assert.That(_run.BossProgress, Is.EqualTo(71f / 72).Within(1e-6));
            Cast(1);
            var cue = _cues.Single();
            Assert.That(cue.Kind, Is.EqualTo("lance"));
            Assert.That(cue.TargetX, Is.EqualTo(42));
            Assert.That(cue.TargetY, Is.EqualTo(60));
            Assert.That(cue.Amount, Is.EqualTo(1));
            Assert.That(_run.BossTelegraph, Is.Null);
            Assert.That(nearest.Hp, Is.LessThan(nearest.MaxHp));
            Assert.That(rear.Hp, Is.EqualTo(nearest.Hp));
            foreach (var safe in new[] { outside, behind, delayed }) Assert.That(safe.Hp, Is.EqualTo(safe.MaxHp));

            var beside = Spawn("h9", 270, 61);
            int firstDamage = nearest.MaxHp - nearest.Hp;
            Set(_king, "Cooldown", 0d);
            Invoke("Act", _king, false);
            Assert.That(rear.Hp - nearest.Hp, Is.InRange(1, firstDamage - 1));
            Assert.That(beside.Hp, Is.EqualTo(beside.MaxHp));
            Assert.That(_run.BossTelegraph, Is.Null);
            Set(_king, "Cooldown", 0d);
            Invoke("Act", _king, false);
            Assert.That(_run.BossTelegraph, Is.EqualTo("lance"));
            Assert.That(_cues.Count, Is.EqualTo(1));
        }

        [Test]
        public void ThreeSunStrikesKeepTheMarkedCenterAndExpandOnlyAtTheEnd()
        {
            var marked = Spawn("h9", 275, 60);
            var rim = Spawn("h9", 237, 60);
            var finalRim = Spawn("h9", 223, 60);
            var outside = Spawn("h9", 222.9, 60);
            Begin(50);
            Assert.That(_run.BossTelegraph, Is.EqualTo("sun"));
            Assert.That(_run.BossRadius, Is.EqualTo(38));
            Set(marked, "PosY", 120d);
            for (int hit = 0; hit < 3; hit++)
            {
                Assert.That(_run.BossTargetX, Is.EqualTo(275));
                Assert.That(_run.BossTargetY, Is.EqualTo(60));
                Assert.That(_run.BossProgress, Is.Zero);
                Assert.That(_run.BossHit, Is.EqualTo(hit));
                Assert.That(_run.BossRadius, Is.EqualTo(hit == 2 ? 52 : 38));
                Cast(hit == 0 ? 56 : 20);
                Assert.That(_cues.Count, Is.EqualTo(hit));
                int before = rim.Hp;
                Assert.That(finalRim.Hp, Is.EqualTo(finalRim.MaxHp));
                Cast(1);
                Assert.That(_cues[hit].Kind, Is.EqualTo("sun"));
                Assert.That(_cues[hit].Amount, Is.EqualTo(hit + 1));
                Assert.That(_cues[hit].TargetX, Is.EqualTo(275));
                Assert.That(_cues[hit].TargetY, Is.EqualTo(60));
                Assert.That(rim.Hp, Is.LessThan(before));
            }
            Assert.That(finalRim.Hp, Is.LessThan(finalRim.MaxHp));
            Assert.That(marked.Hp, Is.EqualTo(marked.MaxHp));
            Assert.That(outside.Hp, Is.EqualTo(outside.MaxHp));
            Assert.That(_run.BossTelegraph, Is.Null);
            Assert.That(_run.BossProgress, Is.Zero);
        }

        [TestCase(30, 72)]
        [TestCase(50, 57)]
        public void MidCastFrostStopsClockAndCollisionPushUntilThaw(int wave, int windup)
        {
            var ally = Spawn("h9", 275, 60);
            Begin(wave);
            Steps(12);
            float progress = _run.BossProgress;
            Assert.That(progress, Is.Positive);
            Set(_king, "Cooldown", 2d);
            Set(ally, "PosX", (double)_king.X);
            Field<SiegePotion[]>("_potions")[0] = SiegePotion.Frost;
            Assert.That(_run.UsePotion(0), Is.True);
            _run.Tick(0);
            Assert.That(_run.FrostSecondsLeft, Is.EqualTo(1.5));
            Steps(90);
            Assert.That(_run.FrostSecondsLeft, Is.Zero);
            Assert.That(_run.BossProgress, Is.EqualTo(progress));
            Assert.That(_king.X, Is.EqualTo(300));
            Assert.That(_king.Y, Is.EqualTo(60));
            Assert.That(typeof(SiegeUnit).GetProperty("Cooldown", Private).GetValue(_king), Is.EqualTo(2d));
            float x = ally.X, y = ally.Y;
            Steps(1);
            Assert.That(_run.BossProgress, Is.GreaterThan(progress));
            Assert.That(Math.Abs(_king.X - 300) + Math.Abs(_king.Y - 60), Is.LessThan(1));
            Assert.That(Math.Abs(ally.X - x) + Math.Abs(ally.Y - y), Is.LessThan(1));
            Steps(windup - 14);
            Assert.That(_cues.Count, Is.EqualTo(1));
            Steps(1);
            Assert.That(_cues.Last().Kind, Is.EqualTo(wave == 30 ? "lance" : "sun"));
        }

        [Test]
        public void GuardArmorHealingAndNaturalReviveUseTheNormalCombatRules()
        {
            var golem = Spawn("d7", 275, 60);
            var undead = Spawn("c1", 260, 60);
            typeof(SiegeBalance).GetProperty("ReviveChance").SetValue(_balance, 1d);
            Set(undead, "Hp", 1);
            Field<SiegePotion[]>("_potions")[1] = SiegePotion.Heal;
            Begin(50);
            Assert.That(_run.UsePotion(0), Is.True);
            Cast(57);
            double raw = _king.Attack * _balance.SunDamage[0] * _balance.FrontDamage;
            int damage = (int)Math.Floor(raw * (1 - _balance.PotionReduction) * _balance.GolemDamage + .5);
            Assert.That(golem.MaxHp - golem.Hp, Is.EqualTo(damage));
            Assert.That(_run.TraitCount(2), Is.EqualTo(1));
            Assert.That(_run.TraitCount(1), Is.EqualTo(1));
            Assert.That(undead.Hp, Is.GreaterThan(1));
            Assert.That(_run.UsePotion(1), Is.True);
            Assert.That(golem.Hp, Is.EqualTo(golem.MaxHp));
            Assert.That(_cues.Count(c => c.Kind == "revive"), Is.EqualTo(1));
        }

        [Test]
        public void KillingTheEmperorBetweenSwingsCancelsTheComboAndAwardsOnce()
        {
            var ally = Spawn("h9", 275, 60);
            Field<List<int>>("_relics").AddRange(new[] { 9, 20 });
            Field<SiegePotion[]>("_potions")[0] = SiegePotion.Fire;
            Begin(50);
            Steps(57);
            Assert.That(_run.BossHit, Is.EqualTo(1));
            int hp = ally.Hp, mana = _run.Mana;
            Set(_king, "Hp", 1);
            Assert.That(_run.UsePotion(0), Is.True);
            Assert.That(_run.BossTelegraph, Is.Null);
            Assert.That(_run.CrownActive, Is.True);
            _run.Tick(10);
            Assert.That(ally.Hp, Is.EqualTo(hp));
            Assert.That(_cues.Count(c => c.Kind == "sun"), Is.EqualTo(1));
            Assert.That(_run.Mana, Is.EqualTo(mana + _balance.KingMana));
            Assert.That(_run.EliteReward, Is.False);
            Assert.That(_run.Offer, Is.Empty);
            Assert.That(_run.Phase, Is.EqualTo("won"));
            Assert.That(_run.Wave, Is.EqualTo(50));
        }

        [TestCase("LanceWindup", "0")]
        [TestCase("ThrustDamage", "3")]
        [TestCase("SunGap", "0")]
        [TestCase("SunFinishRadius", "1")]
        [TestCase("SunDamage", "[0.1,0.1]")]
        [TestCase("SunDamage", "[0.1,0,-1]")]
        public void InvalidPatternsFailAtLoad(string key, string replacement)
        {
            var value = new Regex("(\"" + key + "\"\\s*:\\s*)(\\[[^\\]]*\\]|[0-9.]+)");
            string json = value.Replace(_json, m => m.Groups[1].Value + replacement);
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(json));
        }
    }
}
