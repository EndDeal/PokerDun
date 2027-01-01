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
    public sealed class SiegeRetryTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private SiegeRun _run;
        private SiegeUnit _hero, _enemy;
        private string _json;

        [OneTimeSetUp]
        public void Load() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private T Read<T>(string field) => (T)typeof(SiegeRun).GetField(field, Private).GetValue(_run);

        private static void Set(object obj, string name, object value) =>
            obj.GetType().GetProperty(name, Private | BindingFlags.Public).SetValue(obj, value);

        private SiegeUnit Spawn(string key, double x)
        {
            var unit = (SiegeUnit)typeof(SiegeRun).GetMethod("Spawn", Private)
                .Invoke(_run, new object[] { key, -1 });
            Set(unit, "PosX", x);
            Set(unit, "PosY", 68d);
            Set(unit, "Cooldown", 0d);
            return unit;
        }

        // Drive real fights in a tiny arena. Only the initial roster and combat stream are fixed.
        private void Arena(int wave, params int[] relics)
        {
            _run = SiegeRun.Create(10, _json);
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            Read<List<SiegeUnit>>("_units").Clear();
            Read<List<SiegeUnit>>("_participants").Clear();
            Read<List<int>>("_relics").Clear();
            Read<List<int>>("_relics").AddRange(relics);
            Set(_run, "Wave", wave);
            _hero = Spawn("s7", 185);
            _enemy = Spawn(wave % 10 == 0 ? "king" : "knight", 215);
            Set(_enemy, "MaxHp", 100000);
            Set(_enemy, "Hp", 100000);
            Set(_enemy, "Damage", 100000d);
            typeof(SiegeRun).GetField("_combat", Private).SetValue(_run, new SiegeRandom(1));
        }

        [Test]
        public void OrdinaryWipeDoesNotCreateARetry()
        {
            Arena(1);
            _run.Fight();
            Assert.That(_run.RetryPending, Is.False);
            _run.Tick(120);
            Assert.That(_run.Phase, Is.EqualTo("lost"));
            Assert.That(_run.PhoenixUsed, Is.False);
        }

        [TestCase(1)]
        [TestCase(10)]
        [TestCase(50)]
        public void MobileRetryReturnsToTheSamePreparationExactlyOnce(int wave)
        {
            Arena(wave);
            _run.EnableMobileRewards();
            var hand = _run.Cards.ToArray();
            var before = (_hero.Hp, _hero.X, _hero.Y, _run.Mana, _hero.DamageTaken, _hero.DamageDealt);
            _run.TogglePotionReservation(0);
            _run.Fight();
            Assert.That(_run.TryMobileRevive(), Is.False);
            _run.Tick(120);
            Assert.That(_run.CanMobileRevive, Is.True);
            Assert.That(_run.Phase, Is.EqualTo("revive"));
            Assert.That(new SiegeHistory().Add(_run, DateTime.Now), Is.False);
            _run.Tick(100);
            Assert.That(_run.TryMobileRevive(), Is.True);
            Assert.That(_run.Phase, Is.EqualTo("prepare"));
            Assert.That(_run.Wave, Is.EqualTo(wave));
            Assert.That(_run.Cards, Is.EqualTo(hand));
            Assert.That((_hero.Hp, _hero.X, _hero.Y, _run.Mana, _hero.DamageTaken, _hero.DamageDealt), Is.EqualTo(before));
            Assert.That(_run.PotionAt(0), Is.EqualTo(SiegePotion.Guard));
            Assert.That(_run.ConfirmMobileDefeat(), Is.False);
            Assert.That(_run.TryMobileRevive(), Is.False);
            _run.EnableMobileRewards();
            _run.Fight();
            Assert.That(_run.OpeningPotionAt(0), Is.EqualTo(SiegePotion.Guard));
            _run.Tick(120);
            Assert.That(_run.Phase, Is.EqualTo("lost"));
            Assert.That(_run.MobileReviveUsed, Is.True);
            Assert.That(_run.PhoenixUsed, Is.False);
        }

        [Test]
        public void FeatherPrecedesOptionalRetryAndLossIsRecordedOnlyOnce()
        {
            Arena(30, 39);
            _run.EnableMobileRewards();
            var history = new SiegeHistory();
            var codex = new SiegeCodex();
            _run.Fight();
            _run.Tick(120);
            Assert.That(_run.PhoenixUsed, Is.True);
            Assert.That(_run.MobileReviveUsed, Is.False);
            Assert.That(_run.Phase, Is.EqualTo("prepare"));
            _run.Fight();
            _run.Tick(120);
            Assert.That(_run.CanMobileRevive, Is.True);
            Assert.That(codex.Observe(_run), Is.False);
            Assert.That(history.Add(_run, DateTime.Now), Is.False);
            Assert.That(_run.ConfirmMobileDefeat(), Is.True);
            Assert.That(_run.ConfirmMobileDefeat(), Is.False);
            Assert.That(_run.TryMobileRevive(), Is.False);
            Assert.That(_run.Phase, Is.EqualTo("lost"));
            Assert.That(codex.Observe(_run), Is.True);
            Assert.That(history.Add(_run, DateTime.Now), Is.True);
            Assert.That(history.Add(_run, DateTime.Now), Is.False);
            Assert.That(history.Records.Count, Is.EqualTo(1));
        }

        [Test]
        public void FailedAttemptRollsBackInventoryTotalsReinforcementsAndCombatStreamOnce()
        {
            Arena(1, 39, 8, 55, 37);
            Assert.That(_run.PlaceUnit(_hero.Id, 198.25, 68), Is.True);
            _run.Upgrade(3);
            Assert.That(_run.Levels[3], Is.EqualTo(1));
            int mana = _run.Mana, hp = _hero.MaxHp;
            Set(_hero, "Hp", hp - 11);
            var belt = Read<SiegePotion[]>("_potions");
            belt[0] = SiegePotion.Fire;
            belt[1] = SiegePotion.Rage;
            _run.TogglePotionReservation(0);
            var cards = _run.Cards.ToArray();
            var codex = new SiegeCodex();
            var history = new SiegeHistory();
            int retries = 0;
            var cues = new List<(string, int, int, int)>();
            _run.Cue += e => cues.Add((e.Kind, e.ActorId, e.TargetId, e.Amount));
            _run.RelicTriggered += e =>
            {
                if (e.RelicId == 39)
                {
                    retries++;
                    Assert.That(_run.Phase, Is.EqualTo("prepare"));
                    Assert.That(_run.PhoenixUsed, Is.True);
                }
                else cues.Add(("relic", e.RelicId, e.UnitId, 0));
            };
            void Attack()
            {
                _run.Fight();
                Assert.That(_run.OpeningPotionAt(0), Is.EqualTo(SiegePotion.Fire));
                Assert.That(_run.UsePotion(1), Is.True);
                Assert.That(_run.Mana, Is.GreaterThan(mana));
                _run.Tick(1f / 60);
                Assert.That(_run.TraitCount(3), Is.EqualTo(1));
                Assert.That(_run.Units.Any(u => u.Key == "c1"), Is.True);
            }
            Attack();
            Assert.That(_run.RetryPending, Is.True);
            Assert.That(codex.Observe(_run), Is.False);
            _run.Tick(120);
            Assert.That(_run.Phase, Is.EqualTo("prepare"));
            Assert.That(retries, Is.EqualTo(1));
            Assert.That(_run.RetryPending, Is.False);
            Assert.That(history.Add(_run, DateTime.Today), Is.False);
            Assert.That(_run.Units, Is.EqualTo(new[] { _hero, _enemy }));
            Assert.That(_run.IsPlaced(_hero.Id), Is.True);
            Assert.That((_hero.X, _hero.Y), Is.EqualTo((198.25f, 68f)));
            Assert.That(_hero.Hp, Is.EqualTo(hp - 11));
            Assert.That(_hero.MaxHp, Is.EqualTo(hp));
            Assert.That(_enemy.Hp, Is.EqualTo(100000));
            Assert.That(_run.Mana, Is.EqualTo(mana));
            Assert.That(_run.Levels[3], Is.EqualTo(1));
            Assert.That(_run.Cards, Is.EqualTo(cards));
            Assert.That(_run.TraitCount(3), Is.Zero);
            Assert.That(_run.PotionAt(0), Is.EqualTo(SiegePotion.Fire));
            Assert.That(_run.IsPotionReserved(0), Is.True);
            Assert.That(_run.PotionAt(1), Is.EqualTo(SiegePotion.Rage));
            Assert.That(_run.IsPotionReserved(1), Is.False);
            Assert.That(_run.RageSecondsLeft, Is.Zero);
            codex.Observe(_run);
            Assert.That(codex.KnowsUnit("c1"), Is.False);
            Assert.That(codex.KnowsUnit("knight"), Is.False);
            var attempt = cues.ToArray();
            cues.Clear();
            Attack();
            Assert.That(_run.RetryPending, Is.False);
            _run.Tick(120);
            Assert.That(_run.Phase, Is.EqualTo("lost"));
            Assert.That(retries, Is.EqualTo(1));
            Assert.That(cues, Is.EqualTo(attempt));
            Assert.That(history.Add(_run, DateTime.Today), Is.True);
            var record = history.Records.Single();
            Assert.That(record.PotionDamage, Is.EqualTo(45000));
            Assert.That(record.Fighters.Select(f => f.Key), Is.EqualTo(new[] { "s7", "c1" }));
            Assert.That(record.Fighters[1].Id, Is.EqualTo(_enemy.Id + 1));
            Assert.That(record.Fighters[0].Taken, Is.EqualTo(hp - 11));
            Assert.That(record.Fighters.Sum(f => f.Dealt), Is.EqualTo(100000 - 45000 - _enemy.Hp));
        }

        [TestCase(10)]
        [TestCase(30)]
        [TestCase(40)]
        [TestCase(50)]
        public void BossWipeResetsTheOpeningAndAllowsAChangedFormation(int wave)
        {
            Arena(wave, 39, 2);
            Assert.That(_run.SynergyCount(6), Is.EqualTo(2));
            _run.Fight();
            _run.Tick(120);
            Assert.That(_run.Phase, Is.EqualTo("prepare"));
            Assert.That(_run.Wave, Is.EqualTo(wave));
            Assert.That(_run.EliteStrikeState, Is.Zero);
            Assert.That(_run.BossTelegraph, Is.Null);
            Assert.That(_run.BossHit, Is.Zero);
            Assert.That(Read<bool>("_timeUsed"), Is.False);
            Assert.That(_run.PlaceUnit(_hero.Id, 130, 100), Is.True);
            _run.Fight();
            _run.Tick(1f / 60);
            if (wave == 10 || wave == 40)
                Assert.That(_run.EliteStrikeState, Is.EqualTo(1));
            else
            {
                Assert.That(_run.BossTelegraph, Is.EqualTo(wave == 30 ? "lance" : "sun"));
                Assert.That(_run.BossTargetY, Is.EqualTo(100));
            }
            _run.Tick(120);
            Assert.That(_run.Phase, Is.EqualTo("lost"));
            Assert.That(Read<bool>("_timeUsed"), Is.True);
        }

        [TestCase(1, "knight")]
        [TestCase(30, "midboss")]
        [TestCase(50, "finalboss")]
        public void WinningCommitsTheEncounterWithoutSpendingTheFeather(int wave, string key)
        {
            Arena(wave, 39);
            Set(_enemy, "Hp", 1);
            var codex = new SiegeCodex();
            _run.Fight();
            Assert.That(_run.RetryPending, Is.True);
            Assert.That(codex.Observe(_run), Is.False);
            _run.Tick(120);
            Assert.That(_run.RetryPending, Is.False);
            Assert.That(_run.PhoenixUsed, Is.False);
            Assert.That(codex.Observe(_run), Is.True);
            Assert.That(codex.KnowsUnit(key), Is.True);
            Assert.That(_run.TraitCount(3), Is.EqualTo(1));
            Assert.That(_run.Phase, Is.EqualTo(wave == 1 ? "draw" : wave == 30 ? "offer" : "won"));
        }

        [Test]
        public void RetryPreservesThePreviousWaveAndCanBeWonWithAnotherPotionChoice()
        {
            Arena(1, 39);
            Set(_enemy, "Hp", 10);
            _run.Fight();
            _run.Tick(120);
            Assert.That(_run.Wave, Is.EqualTo(2));
            Assert.That(_run.TraitCount(3), Is.EqualTo(1));
            _run.Reveal(-1);
            var army = _run.Units.Where(u => u.Ally).ToArray();
            Assert.That(army, Does.Contain(_hero));
            foreach (var ally in army) Set(ally, "Cooldown", 10d);
            foreach (var enemy in _run.Units.Where(u => !u.Ally))
            {
                Set(enemy, "Hp", 1);
                Set(enemy, "Damage", 100000d);
            }
            Read<SiegePotion[]>("_potions")[0] = SiegePotion.Acid;
            _run.Fight();
            _run.Tick(120);
            Assert.That(_run.Phase, Is.EqualTo("prepare"));
            Assert.That(_run.Wave, Is.EqualTo(2));
            Assert.That(_run.Units.Where(u => u.Ally), Is.EqualTo(army));
            Assert.That(_run.TraitCount(3), Is.EqualTo(1));
            Assert.That(_run.TogglePotionReservation(0), Is.True);
            _run.Fight();
            _run.Tick(120);
            Assert.That(_run.Wave, Is.EqualTo(3));
            Assert.That(_run.PhoenixUsed, Is.True);
            Assert.That(_run.Potions, Is.Zero);
            Set(_run, "Phase", "lost");
            var history = new SiegeHistory();
            Assert.That(history.Add(_run, DateTime.Today), Is.True);
            var record = history.Records.Single().Fighters.Single(f => f.Id == _hero.Id);
            Assert.That(record.Wave, Is.EqualTo(1));
            Assert.That(record.Dealt, Is.EqualTo(10));
            Assert.That(record.Kills, Is.EqualTo(1));
            Assert.That(record.Taken, Is.Zero);
        }

        [Test]
        public void VictoryConfirmsEvenAReinforcementThatDiedBeforeTheWaveEnded()
        {
            Arena(1, 39, 8);
            var reserve = Spawn("s7", 55);
            Set(_hero, "PosX", 198d);
            Set(reserve, "Cooldown", 15d);
            Set(_enemy, "Hp", 10000);
            Read<SiegePotion[]>("_potions")[0] = SiegePotion.Fire;
            var codex = new SiegeCodex();
            _run.Fight();
            _run.Tick(1f / 60);
            Assert.That(_run.Units.Any(u => u.Key == "c1"), Is.True);
            Assert.That(codex.Observe(_run), Is.False);
            for (int i = 0; i < 300 && _run.Units.Any(u => u.Key == "c1"); i++) _run.Tick(1f / 60);
            Assert.That(_run.Units.Any(u => u.Key == "c1"), Is.False);
            Assert.That(_run.UsePotion(0), Is.True);
            _run.Tick(120);
            Assert.That(_run.Wave, Is.EqualTo(2));
            Assert.That(_run.PhoenixUsed, Is.False);
            Assert.That(codex.Observe(_run), Is.True);
            Assert.That(codex.KnowsUnit("c1"), Is.True);
            Assert.That(codex.Observe(_run), Is.False);
        }
    }
}
