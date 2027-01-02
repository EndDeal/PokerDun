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
    public sealed class SiegeSignatureTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const float Tick = 1f / 60f;
        private readonly List<SiegeCue> _cues = new List<SiegeCue>();
        private SiegeRun _run;
        private string _json;
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void LoadBalance()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            _balance = SiegeBalance.Parse(_json);
        }

        [SetUp]
        public void Prepare()
        {
            _run = SiegeRun.Create(10, _json);
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            Assert.That(_run.Phase, Is.EqualTo("prepare"));
            ((List<int>)_run.Relics).Clear();
            ((List<SiegeUnit>)_run.Units).Clear();
            ((List<SiegeUnit>)typeof(SiegeRun).GetField("_participants", Private).GetValue(_run)).Clear();
            _cues.Clear();
            _run.Cue += _cues.Add;
        }

        private static int Round(double value) => (int)Math.Floor(value + .5);

        [Test]
        public void OrdinaryAllySplashReachesTheNewRingAndOnlyTwoExtraTargets()
        {
            Assert.That(_balance.AllySplashRadius, Is.EqualTo(20));
            Assert.That(_balance.AllySplash, Is.EqualTo(.15));
            var hero = Spawn("h6", 200);
            var direct = Enemy(218);
            var edge = Enemy(238);
            var outside = Enemy(218);
            Set(outside, "PosY", 87.1); // 27.1 * .74 > 20
            var ring = Enemy(237.9);
            var vertical = Enemy(218);
            Set(vertical, "PosY", 87d); // 27 * .74 < 20
            var extra = Enemy(219);
            Begin(hero);
            double splash = 53 * _balance.AllySplash;
            int first = Round(splash);
            int second = Round(splash + (splash - first));
            Assert.That(5000 - direct.Hp, Is.EqualTo(53));
            Assert.That(edge.Hp, Is.EqualTo(5000));
            Assert.That(outside.Hp, Is.EqualTo(5000));
            Assert.That(5000 - ring.Hp, Is.EqualTo(first));
            Assert.That(5000 - vertical.Hp, Is.EqualTo(second));
            Assert.That(extra.Hp, Is.EqualTo(5000));
            Assert.That(Settle(hero).Dealt, Is.EqualTo(53 + first + second));
        }

        [TestCase("king", 32, 78, 78)]
        [TestCase("bomber", 18, 60, 0)]
        public void EnemyCleaveAndBomberKeepTheirOriginalSplash(string key, int radius, int damage, int third)
        {
            Assert.That(_balance.StrongSplash, Is.EqualTo(.78));
            Assert.That(_balance.Splash, Is.EqualTo(.6));
            var attacker = Spawn(key, 200);
            Set(attacker, "Damage", 100d);
            var targets = new[] { 0, radius, radius - 1, 2, 3, 4 }.Select(dx => Spawn("s8", 218 + dx)).ToArray();
            Begin(attacker);
            Assert.That(targets.Select(u => u.MaxHp - u.Hp),
                Is.EqualTo(new[] { 100, 0, damage, damage, third, 0 }));
        }

        [TestCase("AllySplashRadius", "0")]
        [TestCase("AllySplashRadius", "33")]
        [TestCase("AllySplash", "0")]
        [TestCase("AllySplash", "-0.01")]
        [TestCase("AllySplash", "1.01")]
        public void RejectInvalidOrdinarySplash(string field, string value)
        {
            string json = Regex.Replace(_json, $"(\"{field}\"\\s*:\\s*)[0-9.]+", m => m.Groups[1].Value + value);
            Assert.That(json, Is.Not.EqualTo(_json));
            Assert.Throws<InvalidDataException>(() => SiegeBalance.Parse(json));
        }

        // Exact per-victim rounding includes fractional damage carried between hits.
        // The enemy at the radius precedes all splash candidates in field order.
        [TestCase("h7", 113, 56, 57, 0, 0, 0)]
        [TestCase("h8", 150, 100, 75, 0, 0, 0)]
        [TestCase("h9", 160, 101, 102, 0, 180, 180)]
        [TestCase("c7", 124, 96, 97, 96, 240, 240)]
        [TestCase("c8", 201, 121, 120, 0, 0, 0)]
        [TestCase("c9", 256, 154, 154, 0, 0, 0)]
        [TestCase("d7", 97, 58, 58, 0, 300, 0)]
        [TestCase("d8", 142, 114, 113, 0, 0, 0)]
        [TestCase("d9", 155, 93, 93, 0, 0, 0)]
        [TestCase("s7", 126, 100, 99, 100, 0, 0)]
        [TestCase("s8", 263, 131, 131, 0, 0, 0)]
        [TestCase("s9", 301, 145, 146, 0, 0, 0)]
        public void FirstStrikeUsesOnlyInRangeVictimsAndDelaysTheirOwnTimers(string key,
            int direct, int first, int second, int third, int delay, int splashDelay)
        {
            var actor = Spawn(key, 200);
            int radius = key == "c7" || key == "s7" ? 32 : 18;
            int[] offsets = { 0, radius, radius - 1, 2, 3, 4 };
            var enemies = offsets.Select(x => Enemy(218 + x)).ToArray();
            int[] damage = { direct, 0, first, second, third, 0 };
            Begin(actor);
            Assert.That(enemies.Select(u => 5000 - u.Hp), Is.EqualTo(damage));
            var signature = _cues.Single(c => c.Kind == "signature");
            Assert.That(signature.ActorId, Is.EqualTo(actor.Id));
            bool heals = key == "c8" || key == "c9" || key == "d9";
            Assert.That(signature.TargetId, Is.EqualTo(heals ? actor.Id : enemies[0].Id));
            Assert.That(_cues.Where(c => c.Kind == "chain").Select(c => c.TargetId),
                Is.EqualTo(key == "h8" ? new[] { enemies[2].Id } : Array.Empty<int>()));
            for (int i = 0; i < enemies.Length; i++)
            {
                int ms = i == 0 ? delay : damage[i] > 0 ? splashDelay : 0;
                Assert.That(Cooldown(enemies[i]), Is.EqualTo(2 + ms / 1000d - 1d / 60).Within(1e-8), $"slot {i}");
            }

            var record = Settle(actor);
            Assert.That(record.Dealt, Is.EqualTo(damage.Sum()));
            Assert.That(record.Kills, Is.Zero);
        }

        [TestCase("s8", 438, 306, 262)]
        [TestCase("s9", 485, 291, 349)]
        public void RatioSelectsTheBonusBeforeImpactAndCriticalDoesNotDoubleIt(string key,
            int direct, int high, int low)
        {
            var actor = Spawn(key, 200);
            var target = Enemy(218, 3000, 5000);
            var healthiest = Enemy(220, 900, 1000);
            var weakest = Enemy(222, 3500, 10000);
            Begin(actor, 1);
            Assert.That(_cues.Single(c => c.Kind == "signature").TargetId,
                Is.EqualTo(key == "s8" ? healthiest.Id : weakest.Id));
            Assert.That(_cues.Where(c => c.Kind == "crit").Select(c => c.Amount),
                Is.EqualTo(new[] { direct, high, low }));
            Assert.That(3000 - target.Hp, Is.EqualTo(direct));
            Assert.That(900 - healthiest.Hp, Is.EqualTo(high));
            Assert.That(3500 - weakest.Hp, Is.EqualTo(low));
        }

        [Test]
        public void ChainDoesNotJumpToAnotherEnemyOnTheSecondSwing()
        {
            var actor = Spawn("h8", 200);
            var direct = Enemy(218);
            var next = Enemy(220);
            Begin(actor);
            Assert.That(5000 - direct.Hp, Is.EqualTo(150));
            Assert.That(5000 - next.Hp, Is.EqualTo(100));
            Set(actor, "PosX", 200d);
            Set(direct, "PosX", 218d);
            Set(next, "PosX", 237d); // The second swing reaches the new 19-unit ring.
            Swing(actor);
            Assert.That(5000 - direct.Hp, Is.EqualTo(150 + 125));
            Assert.That(5000 - next.Hp, Is.EqualTo(100 + Round(125 * _balance.AllySplash)));
            Assert.That(_cues.Count(c => c.Kind == "signature"), Is.EqualTo(1));
            Assert.That(_cues.Single(c => c.Kind == "chain").TargetId, Is.EqualTo(next.Id));
        }

        [Test]
        public void LoneEnemyNeverCreatesAChainOrExcessDamageInHistory()
        {
            var actor = Spawn("h8", 200);
            Enemy(218, 130);
            Begin(actor);
            Assert.That(_cues.Any(c => c.Kind == "chain"), Is.False);
            var record = Settle(actor);
            Assert.That(record.Dealt, Is.EqualTo(130));
            Assert.That(record.Kills, Is.EqualTo(1));
        }

        [TestCase(7, 500, 507)]
        [TestCase(500, 500, 578)]
        [TestCase(500, 1299, 1300)]
        public void DrainUsesOnlyActualDirectDamageAndCapsHealing(int hp, int before, int after)
        {
            var actor = Spawn("c8", 200);
            Set(actor, "Hp", before);
            Enemy(218, hp);
            Enemy(220, 5);
            Begin(actor);
            Assert.That(actor.Hp, Is.EqualTo(after));
            var record = Settle(actor);
            Assert.That(record.Dealt, Is.EqualTo(Math.Min(201, hp) + 5));
            Assert.That(record.Kills, Is.EqualTo(hp <= 201 ? 2 : 1));
        }

        [TestCase("c9", 800, 158, 100, 649)]
        [TestCase("d9", 844, 129, 120, 650)]
        public void HealingUsesLivingActiveAlliesAndTheirIndividualMaxHp(string key,
            int self, int weakest, int other, int almostFull)
        {
            var actor = Spawn(key, 200);
            var large = Spawn("s8", 80);
            var small = Spawn("h7", 110);
            var full = Spawn("h7", 140);
            var reviving = Spawn("c8", 160);
            var dead = Spawn("h7", 90);
            Set(actor, "Hp", 800);
            Set(large, "Hp", 100);
            Set(small, "Hp", 100);
            Set(full, "Hp", 649);
            Set(reviving, "Hp", 1);
            Set(reviving, "SpawnDelay", .32d);
            Set(dead, "Hp", 0);
            Enemy(218);
            Begin(actor);
            Assert.That(_cues.Single(c => c.Kind == "signature").TargetId,
                Is.EqualTo(key == "c9" ? large.Id : actor.Id));
            Assert.That(actor.Hp, Is.EqualTo(self));
            Assert.That(large.Hp, Is.EqualTo(weakest));
            Assert.That(small.Hp, Is.EqualTo(other));
            Assert.That(full.Hp, Is.EqualTo(almostFull));
            Assert.That(reviving.Hp, Is.EqualTo(1));
            Assert.That(dead.Hp, Is.Zero);
        }

        [Test]
        public void NaturalRevivalKeepsTheSpentDrainAndARealWaveTransitionRenewsIt()
        {
            var actor = Spawn("c8", 200);
            var knight = Enemy(218);
            Begin(actor, 1);
            Set(actor, "Hp", 1);
            Swing(knight);
            Assert.That(_cues.Single(c => c.Kind == "revive").ActorId, Is.EqualTo(actor.Id));
            Assert.That(actor.Hp, Is.EqualTo(520));
            _run.Tick(.35f);
            Set(knight, "Hp", 1);
            Swing(actor);
            Assert.That(knight.Hp, Is.LessThanOrEqualTo(0));
            Assert.That(actor.Hp, Is.EqualTo(520));
            Assert.That(_cues.Count(c => c.Kind == "signature"), Is.EqualTo(1));

            _run.Tick(2f);
            Assert.That(_run.Wave, Is.EqualTo(2));
            _run.Reveal(-1);
            Assert.That(_run.Units, Does.Contain(actor));
            var enemy = _run.Units.First(u => !u.Ally);
            Set(enemy, "MaxHp", 5000);
            Set(enemy, "Hp", 5000);
            Set(actor, "PosX", (double)enemy.X - 18);
            Set(actor, "PosY", (double)enemy.Y);
            Begin(actor);
            Assert.That(actor.Hp, Is.EqualTo(598));
            Assert.That(_cues.Count(c => c.Kind == "signature" && c.ActorId == actor.Id), Is.EqualTo(2));
            var record = Settle(actor);
            Assert.That(record.Wave, Is.EqualTo(1));
            Assert.That(record.Taken, Is.EqualTo(1));
            Assert.That(record.Dealt, Is.EqualTo(201 + 1 + 201));
            Assert.That(record.Kills, Is.EqualTo(1));
        }

        private SiegeUnit Spawn(string key, double x)
        {
            var unit = (SiegeUnit)typeof(SiegeRun).GetMethod("Spawn", Private)
                .Invoke(_run, new object[] { key, -1 });
            Set(unit, "PosX", x);
            Set(unit, "PosY", 60d);
            Set(unit, "Cooldown", 2d);
            return unit;
        }

        private SiegeUnit Enemy(double x, int hp = 5000, int maximum = 5000)
        {
            var unit = Spawn("knight", x);
            Set(unit, "MaxHp", maximum);
            Set(unit, "Hp", hp);
            return unit;
        }

        private void Begin(SiegeUnit actor, int seed = 1000)
        {
            _run.Fight();
            Assert.That(_run.Phase, Is.EqualTo("battle"));
            // Isolate the first critical/revival roll from random draws during spawning.
            typeof(SiegeRun).GetField("_combat", Private).SetValue(_run, new SiegeRandom(seed));
            Swing(actor);
        }

        private void Swing(SiegeUnit unit)
        {
            Set(unit, "Cooldown", 0d);
            _run.Tick(Tick);
            Assert.That(unit.AttackTime, Is.GreaterThan(0f));
        }

        private SiegeFighterRecord Settle(SiegeUnit actor)
        {
            typeof(SiegeRun).GetProperty("Phase").SetValue(_run, "lost");
            var history = new SiegeHistory();
            Assert.That(history.Add(_run, DateTime.Today), Is.True);
            Assert.That(history.IsValid(), Is.True);
            return history.Records.Single().Fighters.Single(f => f.Id == actor.Id);
        }

        private static void Set(SiegeUnit unit, string name, object value) =>
            typeof(SiegeUnit).GetProperty(name, Private | BindingFlags.Public).SetValue(unit, value);

        private static double Cooldown(SiegeUnit unit) =>
            (double)typeof(SiegeUnit).GetProperty("Cooldown", Private).GetValue(unit);
    }
}
