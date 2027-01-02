using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegePlacementPrecisionTests
    {
        private static SiegeRun Prepare()
        {
            var run = SiegeRun.Create(0, File.ReadAllText("Assets/_Game/Resources/SiegeBalance.json"));
            run.Choose(run.Offer[0]);
            run.Reveal(-1);
            return run;
        }

        [Test]
        public void CrowdedFeetRejectEveryOccupiedDropButAllowMovingIntoOpenSpace()
        {
            var run = Prepare();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var spawn = typeof(SiegeRun).GetMethod("Spawn", flags);
            for (int i = 0; i < 86; i++) spawn.Invoke(run, new object[] { "s2", -1 });
            typeof(SiegeRun).GetMethod("Deploy", flags).Invoke(run, null);
            var allies = run.Units.Where(u => u.Ally).ToArray();
            var start = allies.Select(u => (u.X, u.Y)).ToArray();
            int close = 0;
            foreach (var a in allies)
            {
                var b = allies.Where(u => u != a).OrderBy(u => Distance(a, u)).First();
                if (Distance(a, b) > 64) continue;
                close++;
                Assert.That(run.CanPlaceUnit(a.Id, a.X, a.Y), Is.False);
                Assert.That(run.PlaceUnit(a.Id, a.X, a.Y), Is.False);
                Assert.That(run.PlaceUnit(a.Id, a.X + .0001, a.Y), Is.False);
                Assert.That(run.HasPlacements, Is.False);
                Assert.That(run.CanPlaceUnit(a.Id, b.X, b.Y), Is.False);
                var here = (a.X, a.Y);
                var there = (b.X, b.Y);
                Assert.That(run.PlaceUnit(a.Id, b.X, b.Y), Is.False);
                Assert.That((a.X, a.Y), Is.EqualTo(here));
                Assert.That((b.X, b.Y), Is.EqualTo(there));
                Assert.That(run.ResetFormation(), Is.False);
            }
            Assert.That(close, Is.GreaterThan(70));
            Assert.That(allies.Select(u => (u.X, u.Y)), Is.EqualTo(start));
            var mover = allies.First(a => allies.Any(b => b != a && Distance(a, b) <= 64));
            var empty = (from x in Enumerable.Range(44, 197)
                         from y in Enumerable.Range(10, 117)
                         where allies.All(u => Math.Pow(x - u.X, 2) + Math.Pow(y - u.Y, 2) > 65)
                         select (x, y)).First();
            Assert.That(run.CanPlaceUnit(mover.Id, empty.x, empty.y), Is.True);
            Assert.That(run.PlaceUnit(mover.Id, empty.x, empty.y), Is.True);
            Assert.That((mover.X, mover.Y), Is.EqualTo(((float)empty.x, (float)empty.y)));
            Assert.That(run.ResetFormation(), Is.True);
            Assert.That(allies.Select(u => (u.X, u.Y)), Is.EqualTo(start));
        }

        private static double Distance(SiegeUnit a, SiegeUnit b) =>
            Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2);

        [Test]
        public void OwnSideAndMidpointKeepPositionsAndOpenSpaceAllowsFineMoves()
        {
            var run = Prepare();
            var a = run.Units.First(u => u.Ally);
            var b = run.Units.Last(u => u.Ally);
            Assert.That(run.PlaceUnit(a.Id, 48, 58), Is.True);
            Assert.That(run.PlaceUnit(b.Id, 48, 70), Is.True);
            foreach (double y in new[] { 62d, 63, 64, 64.001, 70, 78 })
            {
                Assert.That(run.CanPlaceUnit(a.Id, 48, y), Is.False);
                Assert.That(run.PlaceUnit(a.Id, 48, y), Is.False);
                Assert.That((a.Y, b.Y), Is.EqualTo((58f, 70f)));
            }
            Assert.That(run.CanPlaceUnit(a.Id, 48, 57.999), Is.True);
            Assert.That(run.PlaceUnit(a.Id, 48, 57.999), Is.True);
            Assert.That(a.Y, Is.EqualTo(57.999f));
        }
    }
}
