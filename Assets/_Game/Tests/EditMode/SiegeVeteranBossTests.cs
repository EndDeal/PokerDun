using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeVeteranBossTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private SiegeRun _run;
        private SiegeUnit _king;
        private string _json;
        private readonly List<SiegeCue> _casts = new();

        [OneTimeSetUp]
        public void Read() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private static void Set(object target, string key, object value) =>
            target.GetType().GetProperty(key, Private | BindingFlags.Public).SetValue(target, value);

        private T Field<T>(string key) => (T)typeof(SiegeRun).GetField(key, Private).GetValue(_run);
        private object Call(string key, params object[] args) =>
            typeof(SiegeRun).GetMethod(key, Private).Invoke(_run, args);

        private SiegeUnit Spawn(double x, double y, string key = "s9")
        {
            var u = (SiegeUnit)Call("Spawn", key, -1);
            Set(u, "PosX", x);
            Set(u, "PosY", y);
            Set(u, "Cooldown", 120d);
            return u;
        }

        private void Arrange(int wave, bool veterans = true, bool percent = false)
        {
            _casts.Clear();
            _run = SiegeRun.CreateForProfile(678, _json, null, null).EnableAdventures();
            if (veterans) _run.EnableVeterans();
            if (percent) _run.EnableTactics().EnablePercentOpenings();
            _run.Choose(_run.Offer[0]);
            _run.Reveal(-1);
            Field<List<int>>("_relics").Clear();
            Field<List<SiegeUnit>>("_units").Clear();
            Field<List<SiegeUnit>>("_participants").Clear();
            Set(_run, "Wave", wave);
            _king = Spawn(301, 65, "king");
            _run.Cue += c => { if (c.Kind == "lance" || c.Kind == "sun") _casts.Add(c); };
        }

        private void ResolveOpening()
        {
            _run.Fight();
            if (_run.Wave != 30) _run.Tick(.014f);
            else
            {
                for (int i = 0; i < 71; ++i) Call("AdvanceBoss");
                Assert.That(_run.OpeningMissed, Is.False);
                Call("AdvanceBoss");
                Assert.That(_run.RearAmbush, Is.False);
            }
        }

        [TestCase(10, 40)]
        [TestCase(20, 70)]
        [TestCase(30, 75)]
        [TestCase(40, 80)]
        public void EachMarkedAllyLosesItsOwnMaxHpShareOnlyOnce(int wave, int rate)
        {
            Arrange(wave, percent: true);
            var first = Spawn(92, 68, "s4");
            var second = Spawn(106, 68, "s9");
            var safe = Spawn(48, 14, "s4");
            Set(second, "Hp", second.MaxHp - 12);
            int hp = second.Hp;
            Assert.That(_run.OpeningHpPercent, Is.EqualTo(rate));
            Assert.That(first.MaxHp, Is.Not.EqualTo(second.MaxHp));
            ResolveOpening();
            Assert.That(_run.OpeningMissed, Is.False);
            Assert.That(first.Hp, Is.EqualTo(first.MaxHp - (int)Math.Floor(first.MaxHp * rate / 100d + .5)));
            Assert.That(second.Hp, Is.EqualTo(hp - (int)Math.Floor(second.MaxHp * rate / 100d + .5)));
            Assert.That(safe.Hp, Is.EqualTo(safe.MaxHp));
            int taken = second.DamageTaken;
            _run.Tick(.05f);
            Assert.That(second.DamageTaken, Is.EqualTo(taken));
            if (wave != 30) return;

            // Regular lances still use the king's attack after the opening ambush.
            Call("AimPattern", false);
            int before = second.Hp, fragile = first.Hp, previous = first.DamageTaken;
            for (int i = 0; i < 72; ++i) Call("AdvanceBoss");
            int lance = (int)Math.Floor(.65 * _king.Attack + .5);
            Assert.That(second.Hp, Is.EqualTo(before - lance));
            Assert.That(first.DamageTaken - previous, Is.EqualTo(Math.Min(fragile, lance)));
        }

        [TestCase(10)]
        [TestCase(20)]
        [TestCase(30)]
        [TestCase(40)]
        public void AnEmptyZoneMustActuallyFireAndGrantsNothing(int wave)
        {
            Arrange(wave, percent: true);
            var safe = Spawn(48, 14, "s4");
            int mana = _run.Mana;
            double attack = safe.Attack;
            ResolveOpening();
            Assert.That(_run.OpeningMissed, Is.True);
            Assert.That(_run.Mana, Is.EqualTo(mana));
            Assert.That(safe.Attack, Is.EqualTo(attack));
            Assert.That(safe.Hp, Is.EqualTo(safe.MaxHp));
            Assert.That(_run.LastBattle.DangerHits, Is.Zero);

            Arrange(wave, percent: true);
            Spawn(48, 14, "s4");
            Field<SiegePotion[]>("_potions")[0] = SiegePotion.Frost;
            Assert.That(_run.TogglePotionReservation(0), Is.True);
            _run.Fight();
            _run.Tick(1.1f);
            Assert.That(wave == 30 ? _run.AmbushCancelled : _run.EliteStrikeState == -1, Is.True);
            Assert.That(_run.OpeningMissed, Is.False);
        }

        [TestCase(20, 70, .5)]
        [TestCase(30, 75, 1)]
        public void OpeningKeepsGuardAndOnlyReducesSwordDamageForScarShield(int wave, int rate, double shield)
        {
            Arrange(wave, percent: true);
            var ally = Spawn(92, 68, "s4");
            Field<List<int>>("_relics").Add(59);
            Field<SiegePotion[]>("_potions")[0] = SiegePotion.Guard;
            Assert.That(_run.TogglePotionReservation(0), Is.True);
            ResolveOpening();
            double baseHit = ally.MaxHp * (rate / 100d);
            int damage = (int)Math.Floor(baseHit * shield * .7 + .5);
            Assert.That(ally.DamageTaken, Is.EqualTo(damage));
            Assert.That(ally.DamageBlocked + damage, Is.EqualTo((int)Math.Floor(baseHit + .5)));
            Assert.That(_run.OpeningMissed, Is.False);
        }

        [TestCase(true, 7)]
        [TestCase(false, 6)]
        public void OpeningRulesSurviveEveryCheckpointWithoutUpgradingOldSaves(bool percent, int version)
        {
            var run = SiegeRun.Create(19, _json).EnableAdventures().EnableVeterans().EnableTactics();
            if (percent) run.EnablePercentOpenings();
            foreach (string phase in new[] { "offer", "draw", "prepare" })
            {
                Assert.That(run.Phase, Is.EqualTo(phase));
                var bytes = run.CaptureProgress();
                Assert.That(bytes[3], Is.EqualTo(version));
                Assert.That(SiegeRun.TryRestoreProgress(_json, bytes, out var restored), Is.True);
                Assert.That(restored.PercentOpenings, Is.EqualTo(percent));
                Assert.That(restored.TacticsEnabled, Is.True);
                CollectionAssert.AreEqual(bytes, restored.CaptureProgress());
                run = restored;
                if (phase == "offer") run.Choose(run.Offer[0]);
                else if (phase == "draw") run.Reveal(-1);
            }
            run.EnablePercentOpenings();
            Assert.That(run.PercentOpenings, Is.EqualTo(percent));
            foreach (int wave in new[] { 1, 15, 25, 35, 45, 50 })
            {
                Set(run, "Wave", wave);
                Assert.That(run.OpeningHpPercent, Is.Zero);
            }
        }

        [Test]
        public void MissingOrUnsafeOpeningRatesAreRejected()
        {
            foreach (string value in new[] { "null", "[]", "[40,70,75]", "[40,70,75,80,90]", "[0,70,75,80]", "[40,70,75,101]" })
                Assert.Throws<InvalidDataException>(() => SiegeRun.Create(19, _json.Replace("[40, 70, 75, 80]", value)));
        }

        [TestCase(20, 93, 94, 94.001)]
        [TestCase(20, 221, 58, 57.999)]
        [TestCase(40, 92, 90, 90.001)]
        [TestCase(40, 196, 14, 13.999)]
        [TestCase(40, 196, 122, 122.001)]
        public void WarningAndFirstTickAgreeAtEveryEdge(int wave, int x, double edge, double outside)
        {
            Arrange(wave);
            var inside = Spawn(x, edge);
            var safe = Spawn(x, outside);
            Assert.That(_run.InOpeningAttack(x, edge), Is.True);
            Assert.That(_run.InOpeningAttack(x, outside), Is.False);
            _run.Fight();
            _run.Tick(0);
            Assert.That(_run.EliteStrikeState, Is.Zero);
            _run.Tick(.014f);
            Assert.That(_run.EliteStrikeState, Is.EqualTo(1));
            Assert.That(inside.MaxHp - inside.Hp, Is.EqualTo((int)Math.Floor(.35 * _king.Attack + .5)));
            Assert.That(safe.Hp, Is.EqualTo(safe.MaxHp));
            Assert.That(_run.LastBattle.DangerHits, Is.EqualTo(1));
            _run.Tick(.10f);
            Assert.That(_run.LastBattle.DangerHits, Is.EqualTo(1));
            Assert.That(_casts, Is.Empty);
        }

        [TestCase(20, 92, 68)]
        [TestCase(40, 196, 36)]
        public void PlacementAndReservedFrostAvoidAnInstantStrike(int wave, int x, int y)
        {
            Arrange(wave);
            var mover = Spawn(x, y);
            Assert.That(_run.PlaceUnit(mover.Id, 48, 12), Is.True);
            Assert.That(_run.InOpeningAttack(mover.X, mover.Y), Is.False);
            _run.Fight();
            _run.Tick(.014f);
            Assert.That(mover.Hp, Is.EqualTo(mover.MaxHp));
            Assert.That(_run.LastBattle.DangerHits, Is.Zero);

            Arrange(wave);
            var frozen = Spawn(x, y);
            Field<SiegePotion[]>("_potions")[0] = SiegePotion.Frost;
            Assert.That(_run.TogglePotionReservation(0), Is.True);
            _run.Fight();
            _run.Tick(.014f);
            Assert.That(_run.EliteStrikeState, Is.EqualTo(-1));
            Assert.That(frozen.Hp, Is.EqualTo(frozen.MaxHp));
            Assert.That(_run.LastBattle.DangerHits, Is.Zero);
        }

        [Test]
        public void RearOpeningLocksThePreparationRosterAndReplacesOneLance()
        {
            Arrange(30);
            var near = Spawn(278, 60, "h9");
            var rear = Spawn(166, 81);
            var escape = Spawn(85, 68);
            var enter = Spawn(114, 90);
            var safe = Spawn(166.001, 68);
            Assert.That(_run.InOpeningAttack(166, 81), Is.True);
            Assert.That(_run.InOpeningAttack(166, 81.001), Is.False);
            Assert.That(_run.InOpeningAttack(166.001, 68), Is.False);
            Assert.That(_run.InOpeningAttack(44, 55), Is.True);
            Assert.That(_run.ElitePattern, Is.Zero);
            _run.Fight();
            Assert.That(_run.RearAmbush, Is.True);
            Assert.That((_run.BossSourceX, _run.BossTargetX, _run.BossTargetY, _run.BossRadius),
                Is.EqualTo((166f, 42f, 68f, 13f)));
            for (int i = 0; i < 71; i++) Call("AdvanceBoss");
            Assert.That(_casts, Is.Empty);
            Set(escape, "PosY", 90d);
            Set(enter, "PosY", 55d);
            var reinforcement = Spawn(99, 68);
            Assert.That(_run.IsAmbushTarget(escape), Is.True);
            Assert.That(_run.IsAmbushTarget(enter), Is.False);
            Assert.That(_run.IsAmbushTarget(reinforcement), Is.False);
            Call("AdvanceBoss");
            Assert.That(_casts.Single().Kind, Is.EqualTo("lance"));
            Assert.That(_run.AmbushHits, Is.EqualTo(2));
            Assert.That(_run.RearAmbush, Is.False);
            Assert.That(_run.BossTelegraph, Is.Null);
            Assert.That(_run.IsAmbushTarget(escape), Is.False);
            foreach (var u in new[] { near, enter, safe, reinforcement }) Assert.That(u.Hp, Is.EqualTo(u.MaxHp));
            foreach (var u in new[] { rear, escape })
                Assert.That(u.MaxHp - u.Hp, Is.EqualTo((int)Math.Floor(_king.Attack * .65 + .5)));
            Set(_king, "Cooldown", 0d);
            Call("Act", _king, false);
            Assert.That(near.Hp, Is.LessThan(near.MaxHp));
            Set(_king, "Cooldown", 0d);
            Call("Act", _king, false);
            Assert.That(_run.RearAmbush, Is.False);
            Assert.That(_run.BossTelegraph, Is.EqualTo("lance"));
            Assert.That(_run.BossTargetY, Is.EqualTo(near.Y));
            Assert.That(_run.BossSourceX, Is.EqualTo(_king.X));
            Assert.That(_casts.Count, Is.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FrostClearsMarksAndSpendsTheAmbushWithoutReplacingTheNextThrust(bool reserve)
        {
            Arrange(30);
            var marked = Spawn(92, 68);
            var near = Spawn(278, 60, "h9");
            Field<SiegePotion[]>("_potions")[0] = SiegePotion.Frost;
            if (reserve) Assert.That(_run.TogglePotionReservation(0), Is.True);
            _run.Fight();
            if (!reserve)
            {
                Assert.That(_run.IsAmbushTarget(marked), Is.True);
                Call("AdvanceBoss");
                Assert.That(_run.UsePotion(0), Is.True);
            }
            Assert.That(_run.AmbushCancelled, Is.True);
            Assert.That(_run.RearAmbush, Is.False);
            Assert.That(_run.IsAmbushTarget(marked), Is.False);
            Assert.That(_run.BossTelegraph, Is.Null);
            Assert.That(_run.AmbushHits, Is.Zero);
            typeof(SiegeRun).GetField("_frostTicks", Private).SetValue(_run, 0);
            Set(_king, "Cooldown", 0d);
            Call("Act", _king, false);
            Assert.That(near.Hp, Is.LessThan(near.MaxHp));
            Assert.That(_casts, Is.Empty);
            Set(_king, "Cooldown", 0d);
            Call("Act", _king, false);
            Assert.That(_run.RearAmbush, Is.False);
            Assert.That(_run.BossTelegraph, Is.EqualTo("lance"));
        }

        [Test]
        public void NoMarkedTargetsMeansNoHitEvenWhenTheWholeLineMovesInside()
        {
            Arrange(30);
            var ally = Spawn(166.1, 68);
            _run.Fight();
            Set(ally, "PosX", 110d);
            for (int i = 0; i < 72; i++) Call("AdvanceBoss");
            Assert.That(_casts.Count, Is.EqualTo(1));
            Assert.That(_run.AmbushHits, Is.Zero);
            Assert.That(ally.Hp, Is.EqualTo(ally.MaxHp));
        }

        [Test]
        public void DeathRevivalAndWipeClearTargetsWithoutTransferringMarks()
        {
            Arrange(30);
            var lost = Spawn(92, 68);
            var revived = Spawn(120, 68, "c9");
            _run.Fight();
            Assert.That(_run.IsAmbushTarget(lost), Is.True);
            Assert.That(_run.IsAmbushTarget(revived), Is.True);
            Set(lost, "Hp", 0);
            Set(revived, "Revived", true);
            Assert.That(_run.IsAmbushTarget(lost), Is.False);
            Assert.That(_run.IsAmbushTarget(revived), Is.False);
            Set(revived, "Hp", 0);
            _run.Tick(.02f);
            Assert.That(_run.RearAmbush, Is.False);
            Assert.That(_run.BossTelegraph, Is.Null);
            Assert.That(_casts, Is.Empty);
        }

        [Test]
        public void AmbushStopsWithTheCaster()
        {
            Arrange(30);
            var ally = Spawn(92, 68);
            _run.Fight();
            Assert.That(_run.RearAmbush, Is.True);
            Assert.That(_run.IsAmbushTarget(ally), Is.True);
            _run.Tick(.1f);
            float progress = _run.BossProgress;
            Assert.That(progress, Is.Positive);
            _run.Tick(0);
            Assert.That(_run.BossProgress, Is.EqualTo(progress));
            Set(_king, "Hp", 0);
            Call("Fallen", null, _king);
            Assert.That(_run.IsAmbushTarget(ally), Is.False);
            Assert.That(_run.RearAmbush, Is.False);
            Assert.That(_run.BossTelegraph, Is.Null);
            _run.Tick(2);
            Assert.That(_casts, Is.Empty);
            Assert.That(_run.AmbushHits, Is.Zero);
        }

        [TestCase(20)]
        [TestCase(30)]
        [TestCase(40)]
        [TestCase(10, true)]
        [TestCase(20, true)]
        [TestCase(30, true)]
        [TestCase(40, true)]
        public void RetryRestoresTheOpeningOnceAndAllowsASecondPlacement(int wave, bool percent = false)
        {
            Arrange(wave, percent: percent);
            _run.EnableMobileRewards();
            var ally = Spawn(92, 68);
            Set(ally, "Hp", 1);
            _run.Fight();
            _run.Tick(4);
            Assert.That(_run.CanMobileRevive, Is.True);
            Assert.That(_run.LastBattle.DangerHits, Is.EqualTo(1));
            Assert.That(_run.TryMobileRevive(), Is.True);
            Assert.That(_run.Phase, Is.EqualTo("prepare"));
            Assert.That(_run.EliteStrikeState, Is.Zero);
            Assert.That(_run.RearAmbush, Is.False);
            Assert.That(_run.PlaceUnit(ally.Id, 48, 12), Is.True);
            _run.Fight();
            Assert.That(_run.IsAmbushTarget(ally), Is.False);
            Assert.That(_run.AmbushHits, Is.Zero);
            Assert.That(_run.RearAmbush, Is.EqualTo(wave == 30));
            _run.Tick(1.05f);
            Assert.That(_run.AmbushHits, Is.Zero);
            Assert.That(_run.LastBattle.DangerHits, Is.Zero);
            Assert.That(ally.Hp, Is.EqualTo(1));
            Assert.That(_run.OpeningMissed, Is.EqualTo(percent));
            Assert.That(_casts.Count, Is.EqualTo(wave == 30 ? 2 : 0));
        }

        [TestCase(10, true)]
        [TestCase(20, false)]
        [TestCase(30, false)]
        [TestCase(40, false)]
        [TestCase(50, true)]
        public void LegacyKingsAndUnchangedWavesKeepTheirTargets(int wave, bool veterans)
        {
            Arrange(wave, veterans);
            Spawn(196, 33);
            Assert.That(_run.VeteranPattern, Is.Zero);
            Assert.That(_run.InOpeningAttack(44, 68), Is.EqualTo(wave is 10 or 40));
            Assert.That(_run.InOpeningAttack(44, 36), Is.EqualTo(wave == 20));
            Assert.That(_run.InOpeningAttack(196, 10), Is.EqualTo(wave == 40));
            _run.Fight();
            Assert.That(_run.RearAmbush, Is.False);
            if (wave == 30 || wave == 50) Assert.That(_run.BossTargetY, Is.EqualTo(33));
        }
    }
}
