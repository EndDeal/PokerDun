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
    public sealed class SiegeTacticFightTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<SiegeCue> _cues = new List<SiegeCue>();
        private SiegeRun _run;
        private string _json;
        private SiegeBalance _balance;

        [OneTimeSetUp]
        public void Load()
        {
            _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");
            _balance = SiegeBalance.Parse(_json);
        }

        private SiegeRun Start(int seed, bool tactics = true)
        {
            var run = SiegeRun.CreateForProfile(seed, _json, null, null, difficulty: 0).EnableAdventures().EnableVeterans();
            if (tactics) run.EnableTactics();
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            return run;
        }

        private void Prepare(bool tactics = true, int wave = 1)
        {
            _run = Start(11, tactics);
            Assert.That(_run.Phase, Is.EqualTo("prepare"));
            Set(_run, "Wave", wave);
            ((List<int>)_run.Relics).Clear();
            ((List<SiegeUnit>)_run.Units).Clear();
            ((List<SiegeUnit>)_run.Participants).Clear();
            _cues.Clear();
            _run.Cue += _cues.Add;
        }

        private static void Set(object obj, string name, object value) =>
            obj.GetType().GetProperty(name, Private | BindingFlags.Public).SetValue(obj, value);

        private object Call(string name, params object[] args) =>
            typeof(SiegeRun).GetMethod(name, Private).Invoke(_run, args);

        private SiegeUnit Spawn(string key, double x, double y = 66)
        {
            var unit = (SiegeUnit)Call("Spawn", key, -1);
            Set(unit, "PosX", x);
            Set(unit, "PosY", y);
            Set(unit, "Cooldown", 10d);
            if (!unit.Ally)
            {
                Set(unit, "MaxHp", 10000);
                Set(unit, "Hp", 10000);
            }
            return unit;
        }

        private SiegeTactic Preview(SiegeUnit actor)
        {
            var plan = new SiegeTactic();
            Assert.That(_run.PreviewTactic(actor, actor.X, actor.Y, plan), Is.True);
            return plan;
        }

        [TestCase("h7", 1)]
        [TestCase("h8", 2)]
        [TestCase("h9", 3)]
        [TestCase("c7", 4)]
        [TestCase("c8", 1)]
        [TestCase("d8", 3)]
        [TestCase("s7", 4)]
        [TestCase("s8", 1)]
        [TestCase("s9", 1)]
        public void FirstAttackUsesExactlyThePreviewedFighters(string key, int expected)
        {
            Prepare();
            var actor = Spawn(key, 185);
            var enemies = new[] { Spawn("guard", 205), Spawn("mage", 221), Spawn("knight", 237),
                Spawn("guard", 250), Spawn("guard", 252), Spawn("knight", 201, 108) };
            Set(enemies[0], "Hp", 8500);
            Set(enemies[2], "Hp", 7400);
            if (key == "c8") Set(actor, "Hp", 100);
            var plan = Preview(actor);
            Assert.That(plan.Count, Is.EqualTo(expected));
            var marks = Enumerable.Range(0, plan.Count).Select(plan.Target).ToArray();
            _run.Fight();
            // Change the nearest enemy, area overlap and HP ranking after the plan has been locked.
            Set(enemies[5], "PosX", 186d);
            Set(enemies[5], "PosY", 66d);
            Set(enemies[1], "Hp", 5000);
            Set(enemies[2], "Hp", 9800);
            foreach (var secondary in marks.Skip(1)) Set(secondary, "PosY", 125d);
            var before = enemies.Select(u => u.Hp).ToArray();
            Set(actor, "Cooldown", 0d);
            _run.Tick(1f / 60);
            Assert.That(enemies.Where((u, i) => u.Hp < before[i]), Is.EquivalentTo(marks));
            Assert.That(actor.DamageDealt, Is.EqualTo(before.Sum() - enemies.Sum(e => e.Hp)));
            var cue = _cues.Single(c => c.Kind == "signature");
            Assert.That(cue.TargetId, Is.EqualTo(key == "c8" ? actor.Id : plan.Primary.Id));
            if (plan.Moves)
            {
                var movement = _cues.Single(c => c.Kind == (key == "h7" ? "leap" : "charge"));
                Assert.That(movement.TargetId, Is.EqualTo(plan.Primary.Id));
                Assert.That((movement.X, movement.Y, movement.TargetX, movement.TargetY),
                    Is.EqualTo((plan.X, plan.Y, plan.EndX, plan.EndY)));
                Assert.That((cue.X, cue.Y), Is.EqualTo((plan.EndX, plan.EndY)));
            }
            if (key == "c8")
                Assert.That(actor.Hp, Is.EqualTo(100 + (int)Math.Ceiling(actor.MaxHp * _balance[key].FirstHealPercent / 100d)));
            if (key == "h8") Assert.That(_cues.Single(c => c.Kind == "chain").TargetId, Is.EqualTo(marks[1].Id));
            if (key is "h9" or "c7")
                foreach (var marked in marks)
                    Assert.That((double)typeof(SiegeUnit).GetProperty("Cooldown", Private).GetValue(marked),
                        Is.GreaterThan(10d));
            Call("Strike", actor, enemies[5]);
            Assert.That(_cues.Count(c => c.Kind == "signature"), Is.EqualTo(1));
            Assert.That(_cues.Count(c => c.Kind is "leap" or "charge"), Is.EqualTo(plan.Moves ? 1 : 0));
        }

        [TestCase("h8")]
        [TestCase("h9")]
        [TestCase("d8")]
        public void GroundMeleeMustApproachItsMarkBeforeAttacking(string key)
        {
            Prepare();
            var actor = Spawn(key, 52);
            var enemy = Spawn("knight", 402);
            Set(actor, "Cooldown", 0d);
            _run.Fight();
            _run.Tick(.3f);
            Assert.That(actor.DamageDealt, Is.Zero);
            Assert.That(actor.X, Is.GreaterThan(52));
            Assert.That(_cues.Any(c => c.Kind == "signature"), Is.False);
            for (int i = 0; i < 600 && actor.DamageDealt == 0; i++) _run.Tick(1f / 60);
            Assert.That(_cues.Single(c => c.Kind == "signature").TargetId, Is.EqualTo(enemy.Id));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ADeadMarkIsReplacedWithoutHittingTheSurvivorTwice(bool primaryDies)
        {
            Prepare();
            var actor = Spawn("h8", 195);
            var front = Spawn("knight", 210);
            var second = Spawn("knight", 230);
            var reserve = Spawn("knight", 242);
            _run.Fight();
            var dead = primaryDies ? front : second;
            var live = primaryDies ? second : front;
            Set(dead, "Hp", 0);
            Set(actor, "Cooldown", 0d);
            _run.Tick(1f / 60);
            Assert.That(_cues.Single(c => c.Kind == "signature").TargetId, Is.EqualTo(live.Id));
            Assert.That(_cues.Single(c => c.Kind == "chain").TargetId, Is.EqualTo(reserve.Id));
            Assert.That(dead.Hp, Is.Zero);
            Assert.That(actor.DamageDealt, Is.EqualTo(20000 - live.Hp - reserve.Hp));
        }

        [TestCase("c9")]
        [TestCase("d9")]
        public void RecoveryStaysWithMarkedAlliesAndOccursOnce(string key)
        {
            Prepare();
            var actor = Spawn(key, 190);
            var patient = Spawn("h0", 155);
            var other = Spawn("c0", 100);
            var enemy = Spawn("knight", 220);
            Set(patient, "Hp", 2);
            Set(actor, "Hp", actor.MaxHp / 2);
            var plan = Preview(actor);
            Assert.That(plan.Count, Is.EqualTo(key == "c9" ? 1 : 3));
            _run.Fight();
            Set(other, "Hp", 1);
            int actorHp = actor.Hp;
            Call("Strike", actor, enemy);
            Assert.That(patient.Hp, Is.GreaterThan(2));
            Assert.That(other.Hp > 1, Is.EqualTo(key == "d9"));
            Assert.That(actor.Hp > actorHp, Is.EqualTo(key == "d9"));
            var after = (actor.Hp, patient.Hp, other.Hp);
            Call("Strike", actor, enemy);
            Assert.That((actor.Hp, patient.Hp, other.Hp), Is.EqualTo(after));
            Assert.That(_cues.Count(c => c.Kind == "signature"), Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LordFindsAnInjuredAllyWhenMarkWasEmptyOrDied(bool died)
        {
            Prepare();
            var lord = Spawn("c9", 190);
            var patient = Spawn("h0", 155);
            var reserve = Spawn("s0", 105);
            var enemy = Spawn("knight", 222);
            if (died) Set(patient, "Hp", 1);
            Assert.That(Preview(lord).Count, Is.EqualTo(died ? 1 : 0));
            _run.Fight();
            if (died) Set(patient, "Hp", 0);
            Set(reserve, "Hp", 1);
            Call("Strike", lord, enemy);
            Assert.That(_cues.Single(c => c.Kind == "signature").TargetId, Is.EqualTo(reserve.Id));
            Assert.That(reserve.Hp, Is.GreaterThan(1));
        }

        [Test]
        public void OverlappingGiantsSplitOnlyOncePerProtectedAllyAndNeverCascade()
        {
            Prepare();
            var first = Spawn("d7", 170);
            var second = Spawn("d7", 185);
            var left = Spawn("s8", 162);
            var right = Spawn("s7", 196);
            var outside = Spawn("s7", 60);
            Spawn("guard", 300);
            _run.Fight();
            Set(right, "PosX", 50d);
            Set(outside, "PosX", 191d);
            Call("Receive", left, 100d);
            Call("Receive", left, 100d);
            Call("Receive", right, 100d);
            Call("Receive", outside, 100d);
            int share = _balance.GuardSharePercent;
            Assert.That(first.DamageTaken, Is.EqualTo(share * 2));
            Assert.That(second.DamageTaken, Is.Zero);
            Assert.That(left.DamageTaken, Is.EqualTo(200 - share));
            Assert.That(right.DamageTaken, Is.EqualTo(100 - share));
            Assert.That(outside.DamageTaken, Is.EqualTo(100));
            Assert.That(_run.Participants.Sum(u => u.DamageTaken + u.DamageBlocked), Is.EqualTo(400));
            Assert.That(_cues.Where(c => c.Kind == "protect").Select(c => c.TargetId),
                Is.EqualTo(new[] { left.Id, right.Id }));
        }

        [TestCase(4)]
        [TestCase(32)]
        [TestCase(0)]
        [TestCase(-1)]
        public void GiantReceivesOneFatalHitWithNormalProtectionRevivalAndAttribution(int relic)
        {
            Prepare();
            if (relic >= 0) ((List<int>)_run.Relics).Add(relic);
            if (relic == 0) ((List<int>)_run.Relics).Add(2);
            var giant = Spawn("d7", 184);
            var ally = Spawn("s7", 190);
            var enemy = Spawn(relic is 4 or 32 ? "knight" : "bomber", 210);
            Set(giant, "Hp", 4);
            Set(enemy, "Damage", 100d);
            _run.Fight();
            Call("Strike", enemy, ally);
            Assert.That(_cues.Count(c => c.Kind == "protect"), Is.EqualTo(1));
            Assert.That(giant.DamageTaken + giant.DamageBlocked, Is.EqualTo(4));
            Assert.That(ally.DamageTaken, Is.EqualTo(100 - _balance.GuardSharePercent));
            Assert.That(_run.LastBattle.FirstDeathId, Is.EqualTo(relic < 0 ? giant.Id : 0));
            if (relic < 0)
            {
                Assert.That(_run.LastBattle.AttackerId, Is.EqualTo(enemy.Id));
                Assert.That(_run.LastBattle.AttackerKey, Is.EqualTo(enemy.Key));
            }
            else if (relic == 0)
            {
                Assert.That(_cues.Count(c => c.Kind == "revive"), Is.EqualTo(1));
                Assert.That(giant.Hp, Is.EqualTo((int)Math.Ceiling(giant.MaxHp * _balance.TimeHeal[0])));
            }
            else Assert.That(giant.Hp, Is.EqualTo(relic == 4 ? 4 : 1));
        }

        [Test]
        public void CandleCannotHealBetweenTheTwoHalvesOfOneHit()
        {
            Prepare();
            ((List<int>)_run.Relics).Add(23);
            var giant = Spawn("d7", 160);
            var ally = Spawn("s7", 170);
            var bystander = Spawn("h0", 55);
            var enemy = Spawn("knight", 210);
            Set(giant, "Hp", 2);
            Set(ally, "Hp", 4);
            Set(bystander, "Hp", 1);
            Set(enemy, "Damage", 100d);
            _run.Fight();
            typeof(SiegeRun).GetField("_losses", Private).SetValue(_run, _balance.CandleLosses - 1);
            Call("Strike", enemy, ally);
            Assert.That(ally.DamageBlocked, Is.Zero);
            Assert.That(ally.DamageTaken, Is.EqualTo(4));
            Assert.That(giant.DamageTaken, Is.EqualTo(2));
            Assert.That(bystander.Hp, Is.GreaterThan(1));
        }

        [Test]
        public void RevivedGuardianCannotTakeTheSameEliteBlastAgain()
        {
            Prepare(wave: 10);
            ((List<int>)_run.Relics).AddRange(new[] { 0, 2 });
            var ally = Spawn("s7", 170, 68);
            var giant = Spawn("d7", 184, 68);
            Set(giant, "Hp", 1);
            var king = Spawn("king", 330, 66);
            Set(king, "Damage", 250d);
            _run.Fight();
            _run.Tick(1f / 60);
            Assert.That(ally.DamageTaken, Is.Positive);
            Assert.That(giant.DamageTaken, Is.EqualTo(1));
            Assert.That(giant.Hp, Is.EqualTo((int)Math.Ceiling(giant.MaxHp * _balance.TimeHeal[0])));
            Assert.That(_cues.Count(c => c.Kind == "revive"), Is.EqualTo(1));
            Assert.That(_run.LastBattle.DangerHits, Is.EqualTo(1));
            Assert.That(_run.LastBattle.FirstDeathId, Is.Zero);
        }

        [Test]
        public void InvulnerableAllyKeepsTheMarkUntilFirstDamage()
        {
            Prepare();
            var giant = Spawn("d7", 154);
            var ally = Spawn("s7", 163);
            Spawn("knight", 240);
            _run.Fight();
            Set(ally, "ShieldUntil", 3d);
            Call("Receive", ally, 100d);
            Assert.That(giant.DamageTaken, Is.Zero);
            Assert.That(ally.DamageBlocked, Is.EqualTo(100));
            Set(ally, "ShieldUntil", 0d);
            Call("Receive", ally, 100d);
            Assert.That(giant.DamageTaken, Is.EqualTo(_balance.GuardSharePercent));
        }

        [TestCase(10)]
        [TestCase(15)]
        public void OpeningHitBeforeLeapKeepsSingleDangerHitAndCorrectKiller(int wave)
        {
            Prepare(wave: wave);
            var giant = Spawn("d7", 125, 32);
            Set(giant, "Hp", 1);
            var hound = Spawn("h7", 130, 68);
            Set(hound, "Cooldown", 0d);
            Spawn("guard", 290, 66);
            var attacker = Spawn(wave == 10 ? "king" : "mage", 336, 66);
            Set(attacker, "Damage", 250d);
            if (wave == 15) Call("AssignVolley");
            _run.Fight();
            _run.Tick(1f / 60);
            Assert.That(_run.LastBattle.DangerHits, Is.EqualTo(1));
            Assert.That(_run.LastBattle.FirstDeathId, Is.EqualTo(giant.Id));
            Assert.That(_run.LastBattle.AttackerId, Is.EqualTo(attacker.Id));
            Assert.That(_cues.Where(c => c.Kind is "protect" or "leap").Select(c => c.Kind),
                Is.EqualTo(new[] { "protect", "leap" }));
            Assert.That(_run.LastBattle.Allies.Single(u => u.Id == hound.Id).X, Is.EqualTo(130));
            Assert.That(hound.X, Is.GreaterThan(300));
        }

        [Test]
        public void RetryRestoresTheMarkAndARepositionReplacesThePlan()
        {
            Prepare();
            _run.EnableMobileRewards();
            var giant = Spawn("d7", 150);
            var ally = Spawn("s7", 170);
            Spawn("knight", 300);
            _run.Fight();
            Call("Receive", ally, 100d);
            Assert.That(giant.DamageTaken, Is.EqualTo(_balance.GuardSharePercent));
            Set(giant, "Hp", 0);
            Set(ally, "Hp", 0);
            _run.Tick(4f);
            Assert.That(_run.TryMobileRevive(), Is.True);
            Assert.That(giant.DamageTaken + ally.DamageTaken, Is.Zero);
            Set(giant, "PosX", 65d);
            _run.Fight();
            Call("Receive", ally, 100d);
            Assert.That(giant.DamageTaken, Is.Zero);
            Assert.That(ally.DamageTaken, Is.EqualTo(100));
        }

        [Test]
        public void LegacyAndPracticeKeepTheOldFirstAttack()
        {
            Prepare(tactics: false);
            var hound = Spawn("h7", 175);
            var giant = Spawn("d7", 165);
            var mage = Spawn("mage", 405);
            Set(hound, "Cooldown", 0d);
            _run.Fight();
            Call("Receive", hound, 100d);
            _run.Tick(.5f);
            Assert.That(giant.DamageTaken, Is.Zero);
            Assert.That(mage.Hp, Is.EqualTo(mage.MaxHp));
            Assert.That(_cues.Any(c => c.Kind is "protect" or "leap"), Is.False);
            Assert.That(SiegeRun.CreatePractice(_json).EnableAdventures().EnableVeterans().EnableTactics().TacticsEnabled,
                Is.False);
        }

        [TestCase(793, 11, "h7")]
        [TestCase(793, 2, "c7")]
        [TestCase(793, 31, "d7")]
        [TestCase(793, 3, "s7")]
        [TestCase(882, 11, "h8")]
        [TestCase(882, 2, "c8")]
        [TestCase(882, 31, "d8")]
        [TestCase(882, 3, "s8")]
        [TestCase(902, 11, "h9")]
        [TestCase(902, 2, "c9")]
        [TestCase(902, 31, "d9")]
        [TestCase(902, 3, "s9")]
        public void CheckpointAndStepReplayReproduceTheSameFirstAttack(int seed, int openingSeed, string key)
        {
            var run = SiegeRun.Create(seed, _json, null, openingSeed).EnableAdventures().EnableVeterans().EnableTactics();
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            run.Fight();
            run.Tick(60f);
            Assert.That(run.Wave, Is.EqualTo(2));
            run.Reveal(-1);
            var actor = run.Units.First(u => u.Key == key);
            Assert.That(run.PlaceUnit(actor.Id, key == "d7" ? 211 : 233, 66), Is.True, "Formation");
            if (key == "d7")
                Assert.That(run.PlaceUnit(run.Units.First(u => u.Key == "d2").Id, 239, 66), Is.True, "Protected ally");
            var checkpoint = run.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(_json, checkpoint, out var copy), Is.True, "Restore");
            Assert.That(copy.TacticsEnabled, Is.True);
            var first = new List<SiegeCue>();
            var replay = new List<SiegeCue>();
            run.Cue += first.Add;
            copy.Cue += replay.Add;
            run.Fight();
            copy.Fight();
            string kind = key == "d7" ? "protect" : "signature";
            for (int i = 0; i < 650 && !first.Any(c => c.Kind == kind); i++) run.Tick(1f / 60);
            Assert.That(first.Any(c => c.Kind == kind), Is.True, kind);
            Assert.That(copy.ResumeSteps(run.BattleSteps, run.BattleRemainder), Is.True);
            Assert.That(replay, Is.EqualTo(first));
            Assert.That(copy.Units.Select(u => (u.Id, u.Hp, u.X, u.Y, u.DamageTaken, u.DamageBlocked, u.DamageDealt)),
                Is.EqualTo(run.Units.Select(u => (u.Id, u.Hp, u.X, u.Y, u.DamageTaken, u.DamageBlocked, u.DamageDealt))));
        }
    }
}
