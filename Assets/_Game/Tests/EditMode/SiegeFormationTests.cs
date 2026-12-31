using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeFormationTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private string _json;

        [OneTimeSetUp]
        public void LoadBalance() => _json = File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json");

        private SiegeRun Prepare(int seed = 0)
        {
            var run = SiegeRun.Create(seed, _json);
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            return run;
        }

        private static SiegeUnit[] Allies(SiegeRun run) =>
            run.Units.Where(u => u.Ally && u.Hp > 0).ToArray();

        private static (double X, double Y) Feet(SiegeUnit unit) =>
            ((double)typeof(SiegeUnit).GetProperty("PosX", Private).GetValue(unit),
             (double)typeof(SiegeUnit).GetProperty("PosY", Private).GetValue(unit));

        private static void Deploy(SiegeRun run) =>
            typeof(SiegeRun).GetMethod("Deploy", Private).Invoke(run, null);

        private static void Fill(SiegeRun run, int total)
        {
            var spawn = typeof(SiegeRun).GetMethod("Spawn", Private);
            for (int i = Allies(run).Length; i < total; i++)
                spawn.Invoke(run, new object[] { "h0", -1 });
            Deploy(run);
        }

        private static void Kill(SiegeUnit unit) => typeof(SiegeUnit).GetProperty("Hp").SetValue(unit, 0);

        [Test]
        public void DropsPreserveFractionalCoordinatesAndLeaveEveryOtherUnitUntouched()
        {
            var run = Prepare();
            Fill(run, 20);
            var ally = Allies(run).First();
            var others = run.Units.Where(u => u != ally).ToArray();
            var before = others.Select(Feet).ToArray();
            Assert.That(run.PlaceUnit(ally.Id, 44, 10), Is.True);
            Assert.That(Feet(ally), Is.EqualTo((44d, 10d)));
            Assert.That(run.PlaceUnit(ally.Id, 240, 126), Is.True);
            Assert.That(Feet(ally), Is.EqualTo((240d, 126d)));
            Assert.That(run.PlaceUnit(ally.Id, 52.123456789, 88.987654321), Is.True);
            Assert.That(Feet(ally), Is.EqualTo((52.123456789, 88.987654321)));
            Assert.That(run.PlaceUnit(ally.Id, 52.123456789, 88.987654321), Is.False);
            Assert.That(others.Select(Feet), Is.EqualTo(before));
            Assert.That(Allies(run).Count(u => run.IsPlaced(u.Id)), Is.EqualTo(1));
            Assert.That(run.IsPlaced(ally.Id), Is.True);
        }

        [Test]
        public void InvalidCoordinatesAndTargetsDoNotCreatePlacements()
        {
            var run = Prepare();
            var ally = Allies(run).First();
            var before = State(run);
            Assert.That(run.ResetFormation(), Is.False);
            foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                Assert.That(run.PlaceUnit(ally.Id, invalid, 60), Is.False);
                Assert.That(run.PlaceUnit(ally.Id, 100, invalid), Is.False);
            }
            Assert.That(run.PlaceUnit(ally.Id, 43.999, 50), Is.False);
            Assert.That(run.PlaceUnit(ally.Id, 240.001, 50), Is.False);
            Assert.That(run.PlaceUnit(ally.Id, 70, 9.999), Is.False);
            Assert.That(run.PlaceUnit(ally.Id, 70, 126.001), Is.False);
            Assert.That(run.PlaceUnit(run.Units.First(u => !u.Ally).Id, 50, 60), Is.False);
            Assert.That(run.PlaceUnit(-1, 50, 60), Is.False);
            Assert.That(State(run), Is.EqualTo(before));
            Kill(ally);
            Assert.That(run.PlaceUnit(ally.Id, 50, 60), Is.False);
            Assert.That(run.HasPlacements, Is.False);
        }

        [Test]
        public void AutomaticAllyBlocksDropsThroughRadiusEightWithoutPinningEitherUnit()
        {
            var run = Prepare();
            var a = Allies(run)[0];
            var b = Allies(run)[1];
            var from = Feet(a);
            var to = Feet(b);
            foreach (double dx in new[] { 0d, 7.999, 8 })
            {
                Assert.That(run.CanPlaceUnit(a.Id, to.X + dx, to.Y), Is.False);
                Assert.That(run.PlaceUnit(a.Id, to.X + dx, to.Y), Is.False);
                Assert.That(Feet(a), Is.EqualTo(from));
                Assert.That(Feet(b), Is.EqualTo(to));
                Assert.That(run.HasPlacements, Is.False);
            }
            Deploy(run);
            Assert.That(Feet(a), Is.EqualTo(from));
            Assert.That(Feet(b), Is.EqualTo(to));
            Kill(b);
            Assert.That(run.CanPlaceUnit(a.Id, to.X, to.Y), Is.True);
            Assert.That(run.PlaceUnit(a.Id, to.X, to.Y), Is.True);
            Assert.That(Feet(a), Is.EqualTo(to));
        }

        [Test]
        public void OutsideRadiusMovesFreelyButTwoNearbyAlliesBothKeepTheirPositions()
        {
            var run = Prepare();
            Fill(run, 12);
            var units = Allies(run);
            var a = units[0];
            var b = units[1];
            var c = units[2];
            var start = Feet(c);
            Assert.That(run.PlaceUnit(a.Id, 50, 20), Is.True);
            Assert.That(run.PlaceUnit(b.Id, 58.001, 20), Is.True);
            Assert.That(Feet(a), Is.EqualTo((50d, 20d)));
            Assert.That(Feet(b), Is.EqualTo((58.001, 20d)));
            Assert.That(run.CanPlaceUnit(c.Id, 56, 21), Is.False);
            Assert.That(run.PlaceUnit(c.Id, 56, 21), Is.False);
            Assert.That(Feet(a), Is.EqualTo((50d, 20d)));
            Assert.That(Feet(b), Is.EqualTo((58.001, 20d)));
            Assert.That(Feet(c), Is.EqualTo(start));
            Assert.That(run.IsPlaced(c.Id), Is.False);
        }

        [Test]
        public void SameSpeciesCollisionKeepsPinsAndDeathReleasesOnlyTheFallenUnit()
        {
            var run = Prepare();
            Fill(run, 20);
            var pair = Allies(run).Where(u => u.Key == "h0").Take(2).ToArray();
            int a = pair[0].Id, b = pair[1].Id;
            Assert.That(run.PlaceUnit(a, 49.25, 20.125), Is.True);
            Assert.That(run.PlaceUnit(b, 60.5, 54.75), Is.True);
            Assert.That(run.CanPlaceUnit(a, 62, 55), Is.False);
            Assert.That(run.PlaceUnit(a, 62, 55), Is.False);
            Assert.That(Feet(pair[0]), Is.EqualTo((49.25, 20.125)));
            Assert.That(Feet(pair[1]), Is.EqualTo((60.5, 54.75)));
            run.Fight();
            Kill(pair[0]);
            run.Tick(.02f);
            Assert.That(run.Units.Contains(pair[0]), Is.False);
            Assert.That(run.IsPlaced(a), Is.False);
            run.Tick(120f);
            run.Reveal(-1);
            Assert.That(run.Phase, Is.EqualTo("prepare"));
            Assert.That(run.PlaceUnit(a, 100, 100), Is.False);
            Assert.That(Feet(pair[1]), Is.EqualTo((60.5, 54.75)));
            Assert.That(run.IsPlaced(b), Is.True);
            Assert.That(Prepare().HasPlacements, Is.False);
        }

        [Test]
        public void MovementInTwoBattlesDoesNotOverwriteTheSurvivorsStartingPoint()
        {
            var run = Prepare();
            var unit = Allies(run).First();
            Assert.That(run.PlaceUnit(unit.Id, 52.125, 18.375), Is.True);
            for (int wave = 1; wave <= 2; wave++)
            {
                run.Fight();
                run.Tick(.15f);
                Assert.That(unit.X, Is.GreaterThan(52.125f));
                Assert.That(run.PlaceUnit(unit.Id, 70, 35) || run.ResetFormation(), Is.False);
                run.Tick(120f);
                Assert.That(run.Phase, Is.EqualTo("draw"));
                Assert.That(run.PlaceUnit(unit.Id, 70, 35) || run.ResetFormation(), Is.False);
                Assert.That(Feet(unit), Is.EqualTo((52.125, 18.375)));
                run.Reveal(-1);
                Assert.That(run.IsPlaced(unit.Id), Is.True);
                Assert.That(Feet(unit), Is.EqualTo((52.125, 18.375)));
            }
        }

        [Test]
        public void NewAutomaticSummonYieldsToThePinnedSurvivorWithoutMovingUnrelatedAllies()
        {
            var reference = Prepare();
            Fill(reference, 16);
            var goal = Feet(Allies(reference).Last());
            var run = Prepare();
            var pinned = Allies(run).First();
            Assert.That(run.PlaceUnit(pinned.Id, goal.X, goal.Y), Is.True);
            Fill(run, 16);
            Assert.That(Feet(pinned), Is.EqualTo(goal));
            var units = Allies(run);
            var displaced = Feet(units.Last());
            double dx = displaced.X - goal.X, dy = displaced.Y - goal.Y;
            Assert.That(dx * dx + dy * dy, Is.GreaterThan(64d));
            Assert.That(units.Count(u => run.IsPlaced(u.Id)), Is.EqualTo(1));
            Assert.That(units.Skip(1).Take(14).Select(Feet),
                Is.EqualTo(Allies(reference).Skip(1).Take(14).Select(Feet)));
        }

        [Test]
        public void DenseArmyKeepsAllAlliesAndLosingTheLastPinRestoresAutomaticDeployment()
        {
            var run = Prepare();
            var pinned = Allies(run).First();
            Assert.That(run.PlaceUnit(pinned.Id, 210.75, 35.125), Is.True);
            Fill(run, 123);
            var units = Allies(run);
            Assert.That(units.Length, Is.EqualTo(123));
            Assert.That(Feet(pinned), Is.EqualTo((210.75, 35.125)));
            Assert.That(units.Select(Feet).Distinct().Count(), Is.EqualTo(units.Length));
            Assert.That(units.All(u => u.X >= 44 && u.X <= 240 && u.Y >= 10 && u.Y <= 126), Is.True);
            Kill(pinned);
            Assert.That(run.HasPlacements, Is.False);
            Deploy(run);
            var control = Prepare();
            Fill(control, 123);
            Kill(Allies(control).First());
            Deploy(control);
            Assert.That(State(run), Is.EqualTo(State(control)));
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(678)]
        public void ResetReproducesAutomaticPositionsAndCombat(int seed)
        {
            var auto = Prepare(seed);
            var reset = Prepare(seed);
            Assert.That(reset.PlaceUnit(Allies(reset).First().Id, 44.125, 10.5), Is.True);
            Assert.That(reset.ResetFormation(), Is.True);
            Assert.That(reset.HasPlacements, Is.False);
            Assert.That(reset.ResetFormation(), Is.False);
            Assert.That(State(reset), Is.EqualTo(State(auto)));
            auto.Fight();
            reset.Fight();
            for (int i = 0; i < 120 && auto.Phase == "battle"; i++)
            {
                auto.Tick(.5f);
                reset.Tick(.5f);
                Assert.That(State(reset), Is.EqualTo(State(auto)));
                Assert.That((reset.Wave, reset.Phase, reset.Survivors, reset.Mana),
                    Is.EqualTo((auto.Wave, auto.Phase, auto.Survivors, auto.Mana)));
            }
            Assert.That(auto.Phase, Is.Not.EqualTo("battle"));
        }

        private static object State(SiegeRun run) =>
            run.Units.Select(u => (u.Id, u.Key, u.Hp, u.X, u.Y, u.AttackTime)).ToArray();
    }
}
