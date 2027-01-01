using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeBattleReviewTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly DateTime End = new DateTime(2027, 1, 1);
        private string _json;

        [OneTimeSetUp]
        public void Load() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private static void Set(object target, string name, object value) =>
            target.GetType().GetProperty(name, Private | BindingFlags.Public).SetValue(target, value);

        private static List<T> ListOf<T>(SiegeRun run, string name) =>
            (List<T>)typeof(SiegeRun).GetField(name, Private).GetValue(run);

        private SiegeRun Prepare(int wave)
        {
            var run = SiegeRun.Create(11, _json);
            run.Choose(run.Offer[0]);
            Set(run, "Wave", wave);
            typeof(SiegeRun).GetMethod("BeginWave", Private).Invoke(run, null);
            if (run.IsMarket) run.Choose(-1);
            run.Reveal(-1);
            ListOf<int>(run, "_relics").Clear();
            return run;
        }

        private static SiegeHistory Read(byte[] bytes)
        {
            using var input = new MemoryStream(bytes);
            return (SiegeHistory)new DataContractJsonSerializer(typeof(SiegeHistory)).ReadObject(input);
        }

        private static SiegeHistory RoundTrip(SiegeHistory history)
        {
            using var stream = new MemoryStream();
            new DataContractJsonSerializer(typeof(SiegeHistory)).WriteObject(stream, history);
            var result = Read(stream.ToArray());
            Assert.That(result.IsValid(), Is.True);
            return result;
        }

        [Test]
        public void FiftyLegacyRowsKeepUnknownFieldsAndAcceptNewCosmetics()
        {
            const string old = "{\"EndedTicks\":1,\"Difficulty\":0,\"Won\":false,\"Wave\":2,\"CastleHp\":0," +
                "\"PotionDamage\":0,\"Relics\":[],\"Fighters\":[]}";
            var json = "{\"Version\":1,\"Records\":[" + string.Join(",", Enumerable.Repeat(old, 50)) + "]}";
            var history = RoundTrip(Read(Encoding.UTF8.GetBytes(json)));
            Assert.That(history.Records.Count, Is.EqualTo(50));
            Assert.That(history.Records.All(x => x.LastBattle == null && x.TitleId == -1 && x.BackId == -1), Is.True);

            var run = Prepare(10);
            foreach (var u in run.Units.Where(u => u.Ally)) Set(u, "Hp", 1);
            run.Fight();
            run.Tick(240);
            Assert.That(run.Phase, Is.EqualTo("lost"));
            Assert.That(history.Add(run, End, -2, 1), Is.False);
            Assert.That(history.Add(run, End, 1, SiegeAchievements.Count), Is.False);
            Assert.That(history.Add(run, End, 0, 11), Is.True);
            Assert.That(history.Add(run, End), Is.False);
            history = RoundTrip(history);
            Assert.That(history.Records.Count, Is.EqualTo(50));
            var row = history.Records[0];
            Assert.That(row.TitleId, Is.Zero);
            Assert.That(row.BackId, Is.EqualTo(11));
            Assert.That(row.LastBattle.Wave, Is.EqualTo(10));
            Assert.That(row.LastBattle.FirstDeathId, Is.EqualTo(run.LastBattle.FirstDeathId));
            Assert.That(row.LastBattle.AttackerKey, Is.EqualTo("king"));
            Assert.That(history.Records.Skip(1).All(x => x.LastBattle == null), Is.True);
        }

        [TestCase(10)]
        [TestCase(15)]
        public void OpeningCountsOnlyRealDamageAndKeepsTheStartingPosition(int wave)
        {
            var run = Prepare(wave);
            var hero = run.Units.First(u => u.Ally);
            Set(hero, "PosX", 96.125);
            Set(hero, "PosY", 68d);
            Set(hero, "Hp", hero.MaxHp - 1);
            run.Fight();
            var review = run.LastBattle;
            int expected = review.Allies.Count(u => u.InDanger);
            Assert.That(expected, Is.Positive);
            Assert.That(review.CanHeal, Is.True);
            Assert.That(review.VolleyActive, Is.EqualTo(wave == 15));
            run.Tick(.02f);
            Assert.That(review.DangerHits, Is.EqualTo(expected));
            run.Tick(240);
            var entry = review.Allies.Single(u => u.Id == hero.Id);
            Assert.That(entry.X, Is.EqualTo(96.125));
            Assert.That(entry.Y, Is.EqualTo(68));
            Assert.That(entry.Key, Is.EqualTo(hero.Key));
            Assert.That(entry.Hp, Is.EqualTo(entry.MaxHp - 1));
            Assert.That(review.DangerHits, Is.EqualTo(expected));
            Assert.That(review.Enemies.Length, Is.Positive);
        }

        [TestCase(10)]
        [TestCase(15)]
        public void FrozenOpeningDoesNotInventHits(int wave)
        {
            var run = Prepare(wave);
            var hero = run.Units.First(u => u.Ally);
            Set(hero, "PosX", 96d);
            Set(hero, "PosY", 68d);
            var belt = (SiegePotion[])typeof(SiegeRun).GetField("_potions", Private).GetValue(run);
            belt[0] = SiegePotion.Frost;
            Assert.That(run.TogglePotionReservation(0), Is.True);
            run.Fight();
            run.Tick(240);
            Assert.That(run.LastBattle.OpeningFrozen, Is.True);
            Assert.That(run.LastBattle.Allies.Any(u => u.InDanger), Is.True);
            Assert.That(run.LastBattle.DangerHits, Is.Zero);
            Assert.That(run.LastBattle.StartPotions, Is.EqualTo(1));
            Assert.That(run.LastBattle.Potions, Is.Zero);
        }

        [Test]
        public void VictoryKeepsTheFinalFormationAndNoInventedDeath()
        {
            var run = Prepare(50);
            foreach (var enemy in run.Units.Where(u => !u.Ally)) Set(enemy, "Hp", 1);
            var belt = (SiegePotion[])typeof(SiegeRun).GetField("_potions", Private).GetValue(run);
            belt[0] = SiegePotion.Acid;
            run.TogglePotionReservation(0);
            run.Fight();
            run.Tick(240);
            Assert.That(run.Phase, Is.EqualTo("won"));
            var history = new SiegeHistory();
            Assert.That(history.Add(run, End, 11, 0), Is.True);
            var row = RoundTrip(history).Records.Single();
            Assert.That(row.LastBattle.Won, Is.True);
            Assert.That(row.LastBattle.Wave, Is.EqualTo(50));
            Assert.That(row.LastBattle.Mana, Is.EqualTo(run.Mana));
            Assert.That(row.LastBattle.Enemies.Any(e => e.Key == "king"), Is.True);
            Assert.That(row.LastBattle.FirstDeathId, Is.Zero);
            Assert.That(row.LastBattle.AttackerKey, Is.Null);
            Assert.That(row.BackId, Is.Zero);
        }

        [Test]
        public void FatalHitProtectionDoesNotCountAsDamageOrDeath()
        {
            var run = Prepare(10);
            ListOf<int>(run, "_relics").Add(4);
            var allies = run.Units.Where(u => u.Ally).ToArray();
            foreach (var u in allies) Set(u, "PosY", 12d);
            Set(allies[0], "PosY", 68d);
            Set(allies[0], "Hp", 1);
            run.Fight();
            run.Tick(.02f);
            Assert.That(run.LastBattle.Allies[0].InDanger, Is.True);
            Assert.That(run.LastBattle.DangerHits, Is.Zero);
            Assert.That(run.LastBattle.FirstDeathId, Is.Zero);
        }

        [Test]
        public void FeatherAndMobileRetryKeepEachDefeatButSettleOnlyTheFinalAttempt()
        {
            var run = Prepare(10);
            ListOf<int>(run, "_relics").Add(39);
            run.EnableMobileRewards();
            foreach (var ally in run.Units.Where(u => u.Ally)) Set(ally, "Hp", 1);
            var history = new SiegeHistory();
            run.Fight();
            run.Tick(240);
            var feather = run.LastBattle;
            Assert.That(run.PhoenixUsed && run.Phase == "prepare", Is.True);
            Assert.That(feather.FirstDeathId, Is.Positive);
            Assert.That(run.Units.Where(u => u.Ally).Sum(u => u.DamageTaken), Is.Zero);
            run.Fight();
            Assert.That(run.LastBattle, Is.Not.SameAs(feather));
            Assert.That(run.LastBattle.FirstDeathId, Is.Zero);
            run.Tick(240);
            var failed = run.LastBattle;
            Assert.That(run.CanMobileRevive, Is.True);
            Assert.That(history.Add(run, End), Is.False);
            Assert.That(run.TryMobileRevive(), Is.True);
            Assert.That(run.LastBattle, Is.SameAs(failed));
            Assert.That(run.Units.Where(u => u.Ally).Sum(u => u.DamageTaken), Is.Zero);
            run.Fight();
            run.Tick(240);
            Assert.That(run.LastBattle, Is.Not.SameAs(failed));
            Assert.That(run.Phase, Is.EqualTo("lost"));
            Assert.That(history.Add(run, End), Is.True);
            var row = RoundTrip(history).Records.Single();
            Assert.That(row.Fighters.Sum(x => x.Taken), Is.EqualTo(row.LastBattle.Allies.Length));
            Assert.That(row.LastBattle.FirstDeathId, Is.EqualTo(feather.FirstDeathId));
            Assert.That(row.LastBattle.AttackerId, Is.EqualTo(feather.AttackerId));
        }

        [Test]
        public void RetryPreparationRoundTripsAfterChangingFormation()
        {
            var run = SiegeRun.Create(11, _json);
            run.EnableMobileRewards();
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            foreach (var unit in run.Units)
            {
                if (unit.Ally) Set(unit, "Hp", 1);
                else Set(unit, "Damage", 5000d);
            }
            var before = run.CaptureProgress();
            run.Fight();
            run.Tick(240);
            Assert.That(run.CanMobileRevive, Is.True);
            var original = run.LastBattle;
            Assert.That(SiegeRun.TryRestoreProgress(_json, before, out var replay), Is.True);
            replay.EnableMobileRewards();
            replay.Fight();
            Assert.That(replay.ResumeDefeat(run.BattleSteps), Is.True);
            Assert.That(replay.LastBattle.FirstDeathId, Is.EqualTo(original.FirstDeathId));
            Assert.That(replay.LastBattle.AttackerId, Is.EqualTo(original.AttackerId));
            Assert.That(replay.LastBattle.Mana, Is.EqualTo(original.Mana));
            Assert.That(replay.LastBattle.Potions, Is.EqualTo(original.Potions));
            run = replay;
            Assert.That(run.TryMobileRevive(), Is.True);
            var old = run.LastBattle.Allies[0];
            Assert.That(run.PlaceUnit(old.Id, 52.25, 12.5), Is.True);
            var bytes = run.CaptureProgress();
            Assert.That(SiegeRun.TryRestoreProgress(_json, bytes, out var restored), Is.True);
            Assert.That(restored.LastBattle, Is.Not.Null);
            Assert.That(restored.LastBattle.Allies[0].X, Is.EqualTo(old.X));
            Assert.That(restored.Units.Single(u => u.Id == old.Id).X, Is.EqualTo(52.25));
            Assert.That(restored.CaptureProgress(), Is.EqualTo(bytes));
            restored.Fight();
            Assert.That(restored.LastBattle.Allies[0].X, Is.EqualTo(52.25));
        }
    }
}
