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
    public sealed class SiegeEliteStrikeTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private SiegeRun _run;
        private SiegeUnit _king;
        private SiegeBalance _balance;
        private string _json;

        [OneTimeSetUp]
        public void Load() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private T Field<T>(string key) => (T)typeof(SiegeRun).GetField(key, Private).GetValue(_run);

        private static void Set(object target, string key, object value) =>
            target.GetType().GetProperty(key, Private | BindingFlags.Public).SetValue(target, value);

        private SiegeUnit Spawn(string key, double x, double y)
        {
            var unit = (SiegeUnit)typeof(SiegeRun).GetMethod("Spawn", Private).Invoke(_run, new object[] { key, -1 });
            Set(unit, "PosX", x);
            Set(unit, "PosY", y);
            Set(unit, "Cooldown", 120d);
            return unit;
        }

        private void Prepare(int wave, bool practice = false)
        {
            _run = practice ? SiegeRun.CreatePractice(_json) : SiegeRun.Create(678, _json);
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            _balance = Field<SiegeBalance>("_balance");
            Field<List<int>>("_relics").Clear();
            Field<List<SiegeUnit>>("_units").Clear();
            Field<List<SiegeUnit>>("_participants").Clear();
            Set(_run, "Wave", wave);
            _king = Spawn("king", 315, 24);
            Assert.That(_run.Phase, Is.EqualTo("prepare"));
            Assert.That(_run.EliteStrikeState, Is.Zero);
        }

        private SiegeFighterRecord Finish(SiegeUnit unit)
        {
            Set(_run, "Phase", "lost");
            var history = new SiegeHistory();
            Assert.That(history.Add(_run, DateTime.Now), Is.True);
            return history.Records.Single().Fighters.Single(f => f.Id == unit.Id);
        }

        private static int Rounded(double value) => (int)Math.Floor(value + .5);

        [TestCase(10)]
        [TestCase(20)]
        [TestCase(40)]
        public void WarningAndBattleAgreeIncludingEdgesAndExcludingGaps(int wave)
        {
            Prepare(wave);
            Spawn("s9", 72, 15);
            Assert.That(_balance.EliteStrikeDamage, Is.EqualTo(.35).Within(.000001));
            Assert.That(SiegeRun.EliteHalfWidth, Is.EqualTo(10));
            Assert.That(SiegeRun.EliteCenterY, Is.EqualTo(68));
            Assert.That(SiegeRun.EliteUpperY, Is.EqualTo(36));
            Assert.That(SiegeRun.EliteLowerY, Is.EqualTo(100));
            Assert.That(SiegeRun.EliteFrontX, Is.EqualTo(196));
            for (int phase = 0; phase < 2; phase++)
            {
                if (phase == 1) _run.Fight();
                Assert.That(_run.ElitePattern, Is.EqualTo(wave));
                foreach (double x in new[] { 44d, 185.99, 186, 196, 206, 206.01, 240 })
                foreach (double y in new[] { 25.99, 26, 36, 46, 46.01, 57.99, 58, 68, 78, 78.01, 89.99, 90, 100, 110, 110.01 })
                {
                    bool inside = wave == 20 ? y >= 26 && y <= 46 || y >= 90 && y <= 110 :
                        y >= 58 && y <= 78 || wave == 40 && x >= 186 && x <= 206;
                    Assert.That(_run.InEliteStrike(x, y), Is.EqualTo(inside), $"{_run.Phase} at {x}, {y}");
                }
            }
        }

        [TestCase(1, true)]
        [TestCase(10, true)]
        [TestCase(9, false)]
        [TestCase(30, false)]
        [TestCase(50, false)]
        public void LessonsAndOtherWavesHaveNoOpeningStrike(int wave, bool practice)
        {
            Prepare(wave, practice);
            var ally = Spawn("s9", 196, 68);
            Assert.That(_run.ElitePattern, Is.Zero);
            Assert.That(_run.InEliteStrike(196, 68), Is.False);
            _run.Fight();
            _run.Tick(.014f);
            Assert.That(_run.EliteStrikeState, Is.Zero);
            Assert.That(ally.Hp, Is.EqualTo(ally.MaxHp));
        }

        [TestCase(10, 160, 58)]
        [TestCase(20, 160, 36)]
        [TestCase(20, 160, 100)]
        [TestCase(40, 196, 68)]
        [TestCase(40, 206, 25)]
        public void OneHitUsesFeetBeforeMovementAndCannotRepeat(int wave, int x, int y)
        {
            Prepare(wave);
            var ally = Spawn("s9", x, y);
            int expected = ally.MaxHp - Rounded(_king.Attack * .35);
            _run.Fight();
            _run.Tick(.005f);
            Assert.That(_run.EliteStrikeState, Is.Zero);
            Assert.That(ally.Hp, Is.EqualTo(ally.MaxHp));
            _run.Tick(.009f);
            Assert.That(_run.EliteStrikeState, Is.EqualTo(1));
            Assert.That(ally.Hp, Is.EqualTo(expected));
            if (wave == 10) Assert.That(ally.Y, Is.LessThan(58), "The first movement leaves the strike area.");
            _run.Tick(.15f);
            Assert.That(ally.Hp, Is.EqualTo(expected));
            var record = Finish(ally);
            Assert.That(record.Taken, Is.EqualTo(ally.MaxHp - expected));
            Assert.That(record.Blocked, Is.Zero);
        }

        [TestCase(10, 68)]
        [TestCase(20, 100)]
        [TestCase(40, 68)]
        public void OccupiedSafeSpotCannotTransferTheStrikeToAnotherAlly(int wave, int y)
        {
            Prepare(wave);
            var moving = Spawn("s9", 196, y);
            var safe = Spawn("s9", 90, 15);
            Assert.That(_run.CanPlaceUnit(moving.Id, 90, 15), Is.False);
            Assert.That(_run.PlaceUnit(moving.Id, 90, 15), Is.False);
            Assert.That((moving.X, moving.Y), Is.EqualTo((196f, (float)y)));
            Assert.That((safe.X, safe.Y), Is.EqualTo((90f, 15f)));
            Assert.That(_run.InEliteStrike(moving.X, moving.Y), Is.True);
            Assert.That(_run.InEliteStrike(safe.X, safe.Y), Is.False);
            _run.Fight();
            Assert.That(_run.PlaceUnit(safe.Id, 45, 15), Is.False);
            _run.Tick(.014f);
            Assert.That(moving.Hp, Is.EqualTo(moving.MaxHp - Rounded(_king.Attack * .35)));
            Assert.That(safe.Hp, Is.EqualTo(safe.MaxHp));
        }

        [Test]
        public void SafePlacementAvoidsTheCrossAndTheNextWaveClearsItsState()
        {
            Prepare(40);
            var ally = Spawn("s9", 196, 68);
            Assert.That(_run.PlaceUnit(ally.Id, 181, 53), Is.True);
            Assert.That(_run.InEliteStrike(ally.X, ally.Y), Is.False);
            Field<SiegePotion[]>("_potions")[0] = SiegePotion.Fire;
            Set(_king, "Hp", 1);
            _run.Fight();
            _run.Tick(.014f);
            Assert.That(_run.EliteStrikeState, Is.EqualTo(1));
            Assert.That(ally.Hp, Is.EqualTo(ally.MaxHp));
            Assert.That(_run.UsePotion(0), Is.True);
            _run.Tick(2f);
            Assert.That(_run.EliteReward, Is.True);
            _run.Choose(_run.Offer[0]);
            Assert.That(_run.Wave, Is.EqualTo(41));
            Assert.That(_run.EliteStrikeState, Is.Zero);
            Assert.That(_run.ElitePattern, Is.Zero);
            _run.Reveal(-1);
            Assert.That(_run.IsPlaced(ally.Id), Is.True);
            Assert.That(_run.ResetFormation(), Is.True);
            Assert.That(_run.HasPlacements, Is.False);
        }

        [TestCase(10, 68)]
        [TestCase(20, 36)]
        [TestCase(40, 68)]
        public void ScarShieldAndGuardPreserveBlockedDamage(int wave, int y)
        {
            Prepare(wave);
            Field<List<int>>("_relics").Add(59);
            var ally = Spawn("d9", 196, y);
            int triggers = 0;
            _run.RelicTriggered += e => { if (e.RelicId == 59) triggers++; };
            _run.TogglePotionReservation(0);
            _run.Fight();
            _run.Tick(.014f);
            double raw = _king.Attack * .35;
            int taken = Math.Max(1, Rounded(raw * _balance.FrontDamage * .5 * .7 * _balance.GolemDamage));
            Assert.That(ally.Hp, Is.EqualTo(ally.MaxHp - taken));
            Assert.That(triggers, Is.EqualTo(1));
            var record = Finish(ally);
            Assert.That(record.Taken, Is.EqualTo(taken));
            Assert.That(record.Blocked, Is.EqualTo(Rounded(raw) - taken));
        }

        [Test]
        public void ReservedGuardStacksWithFrontAndGolemReductionAndCreditsBlockedDamage()
        {
            Prepare(40);
            var ally = Spawn("d9", 196, 68);
            Assert.That(_run.TogglePotionReservation(0), Is.True);
            _run.Fight();
            Assert.That(_run.OpeningPotionAt(0), Is.EqualTo(SiegePotion.Guard));
            _run.Tick(.014f);
            double raw = _king.Attack * .35;
            int taken = Rounded(raw * _balance.FrontDamage * (1 - _balance.PotionReduction) * _balance.GolemDamage);
            Assert.That(ally.Hp, Is.EqualTo(ally.MaxHp - taken));
            var record = Finish(ally);
            Assert.That(record.Taken, Is.EqualTo(taken));
            Assert.That(record.Blocked, Is.EqualTo(Rounded(raw) - taken));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FrostBeforeFirstStepCancelsRatherThanDelaysTheStrike(bool reserved)
        {
            Prepare(20);
            var ally = Spawn("s9", 125, 36);
            Field<SiegePotion[]>("_potions")[0] = SiegePotion.Frost;
            if (reserved) Assert.That(_run.TogglePotionReservation(0), Is.True);
            _run.Fight();
            if (!reserved) Assert.That(_run.UsePotion(0), Is.True);
            _run.Tick(.014f);
            Assert.That(_run.EliteStrikeState, Is.EqualTo(-1));
            _run.Tick(2f);
            Assert.That(_run.FrostSecondsLeft, Is.Zero);
            Assert.That(_run.EliteStrikeState, Is.EqualTo(-1));
            Assert.That(ally.Hp, Is.EqualTo(ally.MaxHp));
        }

        [Test]
        public void KillingTheKingWithAnOpeningPotionPreventsStrikeEvenWithOtherEnemies()
        {
            Prepare(10);
            var ally = Spawn("s9", 120, 68);
            Spawn("knight", 375, 90);
            Set(_king, "Hp", 1);
            Field<SiegePotion[]>("_potions")[0] = SiegePotion.Fire;
            Assert.That(_run.TogglePotionReservation(0), Is.True);
            _run.Fight();
            Assert.That(_king.Hp, Is.Zero);
            _run.Tick(.014f);
            Assert.That(_run.EliteStrikeState, Is.Zero);
            Assert.That(ally.Hp, Is.EqualTo(ally.MaxHp));
        }

        [Test]
        public void FatalCrossHitCapsDamageAndLeavesTheNewSkeletonUntouched()
        {
            Prepare(40);
            Field<List<int>>("_relics").Add(8);
            var ally = Spawn("h0", 196, 68);
            Set(ally, "Hp", 1);
            _run.Fight();
            _run.Tick(.014f);
            Assert.That(_run.Units.Contains(ally), Is.False);
            var skeleton = _run.Units.Single(u => u.SummonRelicId == 8);
            Assert.That(skeleton.Hp, Is.EqualTo(skeleton.MaxHp));
            var record = Finish(ally);
            Assert.That(record.Taken, Is.EqualTo(1));
            Assert.That(record.Blocked, Is.Zero);
        }
    }
}
